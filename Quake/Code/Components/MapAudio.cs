namespace Quake;

[Library]
internal static class MapAudio
{
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void Play( string path, Vector3 position, float volume = 1, float delay = 0 )
		=> PlayLocal( path, position, volume, delay );

	internal static SoundHandle PlayLocal( string path, Vector3 position, float volume, float delay = 0 )
	{
		if ( Application.IsHeadless || path is null || SoundFile.Load( path ) is not { } sample ) return null;
		var sound = Sound.PlayFile( sample, volume, delay: delay );
		if ( sound.IsValid() ) sound.Position = position;
		return sound;
	}
}
