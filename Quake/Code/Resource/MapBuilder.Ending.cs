namespace Quake;

partial class MapBuilder
{
	private void SetEpisodeEnding( LevelTransition exit )
	{
		if ( PakDir.ToLowerInvariant() is not ("id1" or "rerelease/id1") ) return;
		var key = FileName.ToLowerInvariant() switch
		{
			"maps/e1m7.bsp" => Host.FileExists( PakDir, "gfx/pop.lmp" ) ? "qc_finale_e1" : "qc_finale_e1_shareware",
			"maps/e2m6.bsp" => "qc_finale_e2",
			"maps/e3m6.bsp" => "qc_finale_e3",
			"maps/e4m7.bsp" => "qc_finale_e4",
			_ => null
		};
		if ( key is null ) return;
		using var stream = Host.GetFileStream( "rerelease/id1", "localization/loc_english.txt" );
		using var reader = new StreamReader( stream );
		while ( reader.ReadLine() is { } line )
		{
			int split = line.IndexOf( '=' );
			if ( split < 0 ) continue;
			var name = line[..split].Trim();
			if ( name != key && name != "qc_finale_all_runes" ) continue;
			var text = line[(split + 1)..].Trim().Trim( '"' ).Replace( "\\n", "\n" );
			if ( name == key ) exit.EpisodeText = text;
			else exit.RuneText = text;
			if ( exit.EpisodeText is not null && exit.RuneText is not null ) break;
		}
		exit.FinaleArt = Host.AssetPath( PakDir, "gfx/finale.lmp", "vtex" );
		if ( exit.EpisodeText is not null && Host.MusicPath( PakDir, 2 ) is { } track )
			exit.GameObject.GetOrAddComponent<MapMusic>().EpisodeTrack = track;
	}
}
