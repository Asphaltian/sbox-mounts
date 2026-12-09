using System;

namespace Quake;

partial class MapBuilder
{
	private void SetEpisodeEnding( LevelTransition exit )
	{
		if ( PakDir.ToLowerInvariant() is "hipnotic" or "rerelease/hipnotic" )
		{
			SetHipnoticEnding( exit );
			return;
		}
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
		exit.EpisodeText = CampaignText( key );
		exit.RuneText = CampaignText( "qc_finale_all_runes" );
		exit.FinaleArt = Host.AssetPath( PakDir, "gfx/finale.lmp", "vtex" );
		if ( exit.EpisodeText is not null && Host.MusicPath( PakDir, 2 ) is { } track )
			exit.GameObject.GetOrAddComponent<MapMusic>().EpisodeTrack = track;
	}

	private Dictionary<string, string> campaignText;

	private string CampaignText( string key )
	{
		if ( campaignText is null )
		{
			campaignText = [];
			using var reader = new StreamReader( Host.GetFileStream( "rerelease/id1", "localization/loc_english.txt" ) );
			while ( reader.ReadLine() is { } line )
			{
				if ( !line.StartsWith( "mg3_", StringComparison.Ordinal ) && !line.StartsWith( "map_", StringComparison.Ordinal )
					&& !line.StartsWith( "qc_horde_", StringComparison.Ordinal ) && !line.StartsWith( "qc_finale_", StringComparison.Ordinal ) ) continue;
				int split = line.IndexOf( '=' );
				if ( split > 0 ) campaignText[line[..split].TrimEnd()] = line[(split + 1)..].Trim().Trim( '"' ).Replace( "\\n", "\n" );
			}
		}
		return campaignText.GetValueOrDefault( key );
	}

	private string ReadFinaleText( System.ReadOnlySpan<byte> prefix )
	{
		using var stream = Host.GetFileStream( PakDir, "progs.dat" );
		if ( stream.Length < 48 ) return null;
		using var reader = new BinaryReader( stream );
		stream.Position = 40;
		int offset = reader.ReadInt32(), length = reader.ReadInt32();
		if ( offset < 0 || length <= 0 || length > stream.Length - offset ) return null;
		stream.Position = offset;
		var strings = reader.ReadBytes( length ).AsSpan();
		int start = strings.IndexOf( prefix );
		if ( start < 0 ) return null;
		var story = strings[start..];
		int end = story.IndexOf( (byte)0 );
		return end > 0 ? System.Text.Encoding.ASCII.GetString( story[..end] ) : null;
	}
}
