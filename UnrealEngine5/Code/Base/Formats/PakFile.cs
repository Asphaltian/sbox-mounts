using System.Text;

namespace UnrealEngine5;

/// <summary>UE Pak v11. Keep the compact index and resolve records only when a loader requests them.</summary>
internal sealed class PakFile( Stream stream ) : IDisposable
{
	readonly Kraken decoder = new();
	readonly byte[] block = new byte[65538];
	byte[] index;
	int entries;
	int oodle;

	public Dictionary<string, int> ReadDirectory()
	{
		// FPakInfo ends with the index SHA-1 and five 32-byte compression method names.
		using var footer = new BinaryReader( stream, Encoding.UTF8, leaveOpen: true );
		const int footerSize = 1 + 4 + 4 + 8 + 8 + 20 + 5 * 32;
		if ( stream.Length < footerSize ) throw new InvalidDataException( "Truncated Pak footer." );
		stream.Position = stream.Length - footerSize;
		if ( footer.ReadBoolean() ) throw new NotSupportedException( "Encrypted Pak index." );
		if ( footer.ReadUInt32() != 0x5A6F12E1 || footer.ReadInt32() != 11 )
			throw new InvalidDataException( "Expected an Unreal v11 Pak." );

		long offset = footer.ReadInt64();
		int size = checked((int)footer.ReadInt64());
		stream.Position += 20;
		for ( int i = 1; i <= 5; i++ )
		{
			if ( Encoding.ASCII.GetString( footer.ReadBytes( 32 ) ).TrimEnd( '\0' ) == "Oodle" )
				oodle = i;
		}

		index = ReadRange( offset, size );
		var reader = new UnrealReader( index );
		reader.String(); // Mount point
		int count = reader.Int32();
		reader.Int64(); // Path hash seed
		if ( reader.Int32() != 0 ) reader.Take( 36 ); // Path hash index
		if ( reader.Int32() == 0 ) throw new InvalidDataException( "Pak has no full directory index." );

		var paths = new UnrealReader( ReadRange( reader.Int64(), checked((int)reader.Int64()) ) );
		reader.Take( 20 );
		int length = reader.Int32();
		entries = reader.Position;
		reader.Take( length );

		var files = new Dictionary<string, int>( count, StringComparer.OrdinalIgnoreCase );
		int folders = paths.Int32();
		for ( int i = 0; i < folders; i++ )
		{
			var folder = paths.String();
			int fileCount = paths.Int32();
			for ( int j = 0; j < fileCount; j++ )
			{
				var name = paths.String();
				int location = paths.Int32();
				if ( (uint)location < length ) files.Add( folder + name, location );
			}
		}

		return files;
	}

	// A bank can have a large media chunk between its two indexes. Read only
	// the compression blocks intersecting the requested range.
	public byte[] Read( int location, int start = 0, int limit = int.MaxValue )
	{
		var record = new UnrealReader( index, checked(entries + location) );
		uint flags = (uint)record.Int32();
		int method = (int)(flags >> 23) & 63;
		int count = (int)(flags >> 6) & 0xffff;
		if ( (flags & (1 << 22)) != 0 ) throw new NotSupportedException( "Encrypted Pak entry." );
		int blockSize = (flags & 63) == 63 ? record.Int32() : (int)(flags & 63) << 11;
		long offset = (flags & (1u << 31)) != 0 ? (uint)record.Int32() : record.Int64();
		int size = (flags & (1 << 30)) != 0 ? record.Int32() : checked((int)record.Int64());

		if ( start < 0 || start > size || limit < 0 ) throw new InvalidDataException( "Invalid Pak range." );
		int length = Math.Min( limit, size - start );
		if ( length == 0 ) return [];

		// The index points at an FPakEntry header followed by the optional block table.
		offset = checked(offset + 53);
		lock ( stream )
		{
			if ( method == 0 ) return ReadRange( checked(offset + start), length );
			if ( method != oodle ) throw new NotSupportedException( $"Pak compression method {method}." );

			long packed = (flags & (1 << 29)) != 0 ? (uint)record.Int32() : record.Int64();
			offset = checked(offset + 4 + 16 * count);
			if ( count == 1 ) blockSize = size;
			if ( blockSize is <= 0 or > 65536 || size <= 0 || (size - 1) / blockSize + 1 != count ||
				packed <= 0 || offset < 0 || offset > stream.Length - packed )
				throw new InvalidDataException( "Invalid Pak compression blocks." );

			int end = start + length;
			int first = start / blockSize * blockSize;
			int last = (int)Math.Min( size, ((end - 1) / blockSize + 1L) * blockSize );
			var data = new byte[last - first];
			for ( int pos = 0; pos < last; )
			{
				int bytes = count == 1 ? checked((int)packed) : record.Int32();
				if ( bytes <= 0 || bytes > block.Length || bytes > packed ) throw new InvalidDataException( "Invalid Pak block size." );
				int decoded = Math.Min( blockSize, size - pos );
				if ( pos >= first )
				{
					if ( pos == first ) stream.Position = offset;
					stream.ReadExactly( block, 0, bytes );
					decoder.Decode( block.AsSpan( 0, bytes ), data.AsSpan( pos - first, decoded ) );
				}
				offset += bytes;
				packed -= bytes;
				pos += decoded;
			}
			if ( last == size && packed != 0 ) throw new InvalidDataException( "Incorrect compressed size." );
			return length == data.Length ? data : data.AsSpan( start - first, length ).ToArray();
		}
	}

	byte[] ReadRange( long offset, int size )
	{
		if ( offset < 0 || size < 0 || offset > stream.Length - size )
			throw new InvalidDataException( "Invalid Pak range." );
		stream.Position = offset;
		var data = new byte[size];
		stream.ReadExactly( data );
		return data;
	}

	public void Dispose()
	{
		lock ( stream )
			stream.Dispose();
	}
}
