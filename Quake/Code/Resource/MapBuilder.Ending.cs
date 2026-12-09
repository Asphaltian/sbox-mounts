using System;

namespace Quake;

partial class MapBuilder
{
	private void SetEpisodeEnding( LevelTransition exit, BSP.File file )
	{
		if ( file.Entities.Any( entity => entity.TypeName == "monster_oldone" ) )
		{
			exit.CutsceneText = ReadFinaleText( "Congratulations and well done!"u8 ) ?? CampaignText( "qc_finale_end" );
			exit.FinaleArt = Host.AssetPath( PakDir, "gfx/finale.lmp", "vtex" );
			if ( Host.MusicPath( PakDir, 3 ) is { } finalTrack )
				campaign.GetOrAddComponent<MapMusic>().EpisodeTrack = finalTrack;
		}
		if ( PakDir.ToLowerInvariant() is "hipnotic" or "rerelease/hipnotic" )
		{
			SetHipnoticEnding( exit );
			return;
		}
		if ( !stockProgram && !copperCampaign ) return;
		var key = FileName.ToLowerInvariant() switch
		{
			"maps/e1m7.bsp" => Host.FileExists( PakDir, "gfx/pop.lmp" ) ? "qc_finale_e1" : "qc_finale_e1_shareware",
			"maps/e2m6.bsp" => "qc_finale_e2",
			"maps/e3m6.bsp" => "qc_finale_e3",
			"maps/e4m7.bsp" => "qc_finale_e4",
			_ => null
		};
		bool customEnding = copperCampaign && file.Entities.Any( entity => entity.TypeName is "trigger_changelevel" or "target_changelevel"
			&& !string.IsNullOrEmpty( entity.GetString( "message" ) ) );
		if ( key is null && !customEnding ) return;
		if ( key is not null )
		{
			ReadOnlySpan<byte> marker = key switch
			{
				"qc_finale_e1" => "totality of the four Runes!"u8,
				"qc_finale_e1_shareware" => "what awaits you in the Realm of"u8,
				"qc_finale_e2" => "The Rune of Black Magic throbs"u8,
				"qc_finale_e3" => "The charred viscera"u8,
				_ => "Despite the awful might of the Elder"u8
			};
			exit.EpisodeText = ReadFinaleText( marker, wholeString: true ) ?? CampaignText( key );
		}
		exit.RuneText = ReadFinaleText( "Now, you have all four Runes."u8 ) ?? CampaignText( "qc_finale_all_runes" );
		exit.FinaleArt = Host.AssetPath( PakDir, "gfx/finale.lmp", "vtex" );
		if ( Host.MusicPath( PakDir, 2 ) is { } track )
			exit.GameObject.GetOrAddComponent<MapMusic>().EpisodeTrack = track;
	}

	private Dictionary<string, string> campaignText;

	private string MapMessage( BSP.File.ObjectEntry entity )
	{
		var message = entity.GetString( "message" );
		return message is { Length: > 1 } && message[0] == '$' ? CampaignText( message[1..] ) ?? message : message;
	}

	private string CampaignText( string key )
	{
		if ( campaignText is null )
		{
			campaignText = new( StringComparer.OrdinalIgnoreCase );
			const string english = "localization/loc_english.txt";
			var game = Host.FileExists( PakDir, english ) ? PakDir : "rerelease/id1";
			ReadTable( game, english );
			ReadTable( PakDir, "localization/loc_english_mod.txt" );
		}
		return campaignText.GetValueOrDefault( key );

		void ReadTable( string game, string path )
		{
			using var reader = new StreamReader( Host.GetFileStream( game, path ) );
			while ( reader.ReadLine() is { } line )
			{
				int split = line.IndexOf( '=' );
				if ( split < 1 ) continue;
				var name = line[..split].Trim();
				if ( name.StartsWith( "//", StringComparison.Ordinal ) ) continue;
				var value = line[(split + 1)..].Trim();
				int end = value.LastIndexOf( '"' );
				if ( end > 0 && value[0] == '"' )
					campaignText[name] = value[1..end].Replace( "\\n", "\n" );
			}
		}
	}

	private byte[] finaleStrings;

	private byte[] LoadFinaleStrings()
	{
		using var stream = Host.GetFileStream( PakDir, "progs.dat" );
		if ( stream.Length < 48 ) return [];
		using var reader = new BinaryReader( stream );
		stream.Position = 40;
		int offset = reader.ReadInt32(), length = reader.ReadInt32();
		if ( offset < 0 || length <= 0 || length > stream.Length - offset ) return [];
		stream.Position = offset;
		return reader.ReadBytes( length );
	}

	private string ReadFinaleText( ReadOnlySpan<byte> marker, bool wholeString = false )
	{
		var strings = (finaleStrings ??= LoadFinaleStrings()).AsSpan();
		int start = strings.IndexOf( marker );
		if ( start < 0 ) return null;
		if ( wholeString ) start = strings[..start].LastIndexOf( (byte)0 ) + 1;
		var story = strings[start..];
		int end = story.IndexOf( (byte)0 );
		return end > 0 ? System.Text.Encoding.ASCII.GetString( story[..end] ) : null;
	}
}
