using System;
using System.Buffers.Binary;
using System.Text;

namespace Quake;

internal sealed class Pack : IDisposable
{
	private readonly record struct Entry( int Offset, int Length );

	private readonly Stream stream;
	private readonly Dictionary<string, Entry> entries = new( StringComparer.OrdinalIgnoreCase );
	public IEnumerable<string> Files => entries.Keys;

	public Pack( BaseFileSystem fs, string path )
	{
		stream = fs.OpenRead( path );
		try
		{
			if ( path.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase ) )
			{
				if ( stream.Length <= int.MaxValue ) ReadPictures( new( 0, (int)stream.Length ) );
				return;
			}
			Span<byte> header = stackalloc byte[12];
			stream.ReadExactly( header );
			int offset = Int( header[4..] ), length = Int( header[8..] );
			if ( !header[..4].SequenceEqual( "PACK"u8 ) || !Fits( offset, length, stream.Length ) || length % 64 != 0 )
				throw new InvalidDataException( $"Invalid PAK directory in {path}" );

			stream.Position = offset;
			var directory = new byte[length];
			stream.ReadExactly( directory );
			for ( int i = 0; i < length; i += 64 )
			{
				var row = directory.AsSpan( i, 64 );
				var name = Name( row[..56] );
				var entry = new Entry( Int( row[56..] ), Int( row[60..] ) );
				if ( !Fits( entry.Offset, entry.Length, stream.Length ) ) continue;

				entries[name] = entry;
				if ( name.EndsWith( ".wad", StringComparison.OrdinalIgnoreCase ) )
					ReadPictures( entry );
			}
		}
		catch
		{
			stream.Dispose();
			throw;
		}
	}

	private void ReadPictures( Entry wad )
	{
		if ( wad.Length < 12 ) return;
		stream.Position = wad.Offset;
		Span<byte> header = stackalloc byte[12];
		stream.ReadExactly( header );
		int count = Int( header[4..] ), directory = Int( header[8..] );
		if ( !header[..4].SequenceEqual( "WAD2"u8 ) || count < 0 || !Fits( directory, count * 32L, wad.Length ) ) return;

		stream.Position = (long)wad.Offset + directory;
		Span<byte> row = stackalloc byte[32];
		for ( int i = 0; i < count; i++ )
		{
			stream.ReadExactly( row );
			int offset = Int( row ), size = Int( row[4..] );
			if ( row[13] != 0 || !Fits( offset, size, wad.Length ) || offset > int.MaxValue - wad.Offset ) continue;
			var name = Name( row[16..] );
			if ( row[12] == 0x42 || (row[12] == 0x44 && size == 128 * 128 && name.Equals( "conchars", StringComparison.OrdinalIgnoreCase )) )
				entries[$"wad/{name}.lmp"] = new( wad.Offset + offset, size );
		}
	}

	private static bool Fits( int offset, long length, long total ) => offset >= 0 && length >= 0 && length <= total - offset;
	private static int Int( ReadOnlySpan<byte> bytes ) => BinaryPrimitives.ReadInt32LittleEndian( bytes );

	private static string Name( ReadOnlySpan<byte> bytes )
	{
		var end = bytes.IndexOf( (byte)0 );
		return Encoding.ASCII.GetString( end < 0 ? bytes : bytes[..end] );
	}

	public bool FileExists( string name ) => entries.ContainsKey( name );

	public byte[] GetFileBytes( string name, int maxLength = -1 )
	{
		if ( !entries.TryGetValue( name, out var entry ) ) return null;

		var bytes = new byte[maxLength < 0 ? entry.Length : Math.Min( entry.Length, maxLength )];
		lock ( stream )
		{
			stream.Position = entry.Offset;
			stream.ReadExactly( bytes );
		}
		return bytes;
	}

	public void Dispose() => stream.Dispose();
}
