using System;
using System.Buffers.Binary;

namespace Quake;

internal sealed class SoundLoader( string game, string file ) : ResourceLoader<GameMount>
{
	protected override ResourceLoader ResolveChild( string name, out ResourceType type )
	{
		type = ResourceType.GameResource;
		return name switch
		{
			"play.sound" => new PlaybackEvent( false ),
			"ambient.sound" => new PlaybackEvent( true ),
			_ => null
		};
	}

	private sealed class PlaybackEvent( bool ambient ) : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			var sound = new SoundEvent { DistanceAttenuation = true, Distance = 1500f, OcclusionEnabled = false, ReverbEnabled = false };
			if ( ambient )
			{
				// Static ambience uses a nominal clip distance of 1000 and attenuation of 3.
				sound.Distance = 1000f / 3;
				sound.FalloffMode = SoundFalloffMode.Curve;
				sound.Falloff = new Curve( new( 0, 1, 1, -1 ), new( 1, 0, 1, -1 ) );
			}
			if ( Application.IsHeadless ) return sound;
			if ( SoundFile.Load( Parent.Path ) is not { } sample ) return null;
			sound.Sounds = [sample];
			return sound;
		}
	}
	protected override object Load()
	{
		var data = Host.GetFileBytes( game, file );
		if ( data is null ) return null;
		if ( file.EndsWith( ".ogg", StringComparison.OrdinalIgnoreCase ) )
			return SoundFile.FromOgg( Path, data, new SoundFile.LoadOptions { Loop = true } );
		RepairInfoLength( data );
		return SoundFile.FromWav( Path, data );
	}

	internal static void RepairInfoLength( Span<byte> wav )
	{
		if ( wav.Length < 12 || !wav[..4].SequenceEqual( "RIFF"u8 ) || !wav[8..12].SequenceEqual( "WAVE"u8 ) ) return;
		var chunks = wav[12..];
		while ( chunks.Length >= 8 )
		{
			uint length = BinaryPrimitives.ReadUInt32LittleEndian( chunks[4..] );
			int available = chunks.Length - 8;
			if ( length > available )
			{
				// Several retail sounds end in an INFO list whose size extends past the end of the RIFF.
				if ( chunks.StartsWith( "LIST"u8 ) && chunks[8..].StartsWith( "INFO"u8 ) )
					BinaryPrimitives.WriteUInt32LittleEndian( chunks[4..], (uint)available );
				return;
			}
			if ( length == available ) return;
			chunks = chunks[(8 + (int)length + (int)(length & 1))..];
		}
	}
}

public partial class GameMount
{
	internal SoundEvent SoundEvent( string game, string wavPath ) =>
		AssetPath( game, wavPath, "vsnd" ) is { } path ? GameResource.Load<SoundEvent>( $"{path}/play.sound" ) : null;
}
