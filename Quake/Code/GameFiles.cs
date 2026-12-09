using System;
using System.Globalization;

namespace Quake;

internal sealed class GameFiles : IDisposable
{
	internal readonly record struct Entry( Stream Archive, string LoosePath, int Offset = 0, int Length = 0 )
	{
		internal byte[] ReadArchiveBytes( int maxLength = -1 )
		{
			var bytes = new byte[maxLength < 0 ? Length : Math.Min( Length, maxLength )];
			lock ( Archive )
			{
				Archive.Position = Offset;
				Archive.ReadExactly( bytes );
			}
			return bytes;
		}
	}

	private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
	private readonly List<Stream> archives = [];
	internal Dictionary<string, Dictionary<string, Entry>> Games { get; } = new( Comparer );

	internal void Index( BaseFileSystem fs, MountContext context )
	{
		var paths = fs.FindFile( "", "*", true ).Select( p => p.Replace( '\\', '/' ) ).ToArray();
		var packs = paths.Where( p => p.EndsWith( ".pak", StringComparison.OrdinalIgnoreCase ) )
			.OrderByDescending( PackNumber ).ThenByDescending( p => p, Comparer );
		foreach ( var path in packs )
		{
			int slash = path.LastIndexOf( '/' );
			if ( slash < 0 ) continue;
			IndexArchive( fs, context, path, path[..slash] );
		}

		foreach ( var path in paths )
		{
			int root = path.IndexOf( '/' );
			if ( path.StartsWith( "rerelease/", StringComparison.OrdinalIgnoreCase ) ) root = path.IndexOf( '/', root + 1 );
			if ( root < 0 || path.EndsWith( ".pak", StringComparison.OrdinalIgnoreCase ) ) continue;
			int end = path.LastIndexOf( '/' );
			while ( end > root && !Games.ContainsKey( path[..end] ) ) end = path.LastIndexOf( '/', end - 1 );
			var game = path[..end];
			var file = path[(end + 1)..];
			if ( Directory( game ).TryAdd( file, new( null, path ) ) && file.Equals( "gfx.wad", StringComparison.OrdinalIgnoreCase ) )
				IndexArchive( fs, context, path, game );
		}
	}

	private void IndexArchive( BaseFileSystem fs, MountContext context, string path, string game )
	{
		Stream stream = null;
		try
		{
			stream = fs.OpenRead( path );
			var entries = Pack.ReadDirectory( stream, path );
			var files = Directory( game );
			foreach ( var (name, entry) in entries ) files.TryAdd( name, entry );
			archives.Add( stream );
			stream = null;
		}
		catch ( Exception ex ) when ( ex is IOException or InvalidDataException )
		{
			context.AddError( $"Failed to index {path}: {ex.Message}" );
		}
		finally
		{
			stream?.Dispose();
		}
	}

	private static int PackNumber( string path )
	{
		var stem = Path.GetFileNameWithoutExtension( path.AsSpan() );
		return stem.StartsWith( "pak", StringComparison.OrdinalIgnoreCase )
			&& int.TryParse( stem[3..], NumberStyles.None, CultureInfo.InvariantCulture, out int number ) ? number : -1;
	}

	private Dictionary<string, Entry> Directory( string name )
	{
		if ( !Games.TryGetValue( name, out var files ) ) Games[name] = files = new( Comparer );
		return files;
	}

	internal string Resolve( string game, string file, out Entry entry )
	{
		if ( Games.TryGetValue( game, out var files ) && files.TryGetValue( file, out entry ) ) return game;
		var id1 = game.StartsWith( "rerelease/", StringComparison.OrdinalIgnoreCase ) ? "rerelease/id1" : "id1";
		if ( Games.TryGetValue( id1, out files ) && files.TryGetValue( file, out entry ) ) return id1;
		entry = default;
		return null;
	}

	public void Dispose()
	{
		foreach ( var pack in archives ) pack.Dispose();
		archives.Clear();
		Games.Clear();
	}
}
