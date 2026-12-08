namespace Quake;

[Library]
internal static class MapAudio
{
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void Play( string path, Vector3 position, float volume = 1, float delay = 0 )
	{
		if ( Application.IsHeadless || SoundFile.Load( path ) is not { } sample ) return;
		var sound = Sound.PlayFile( sample, volume, delay: delay );
		if ( !sound.IsValid() ) return;
		sound.Position = position;
	}
}
