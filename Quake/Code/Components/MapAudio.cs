namespace Quake;

[Library]
internal static class MapAudio
{
	internal static readonly Curve Falloff = new( new( 0, 1, 1, -1 ), new( 1, 0, 1, -1 ) );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void Play( string path, Vector3 position, float volume = 1, float delay = 0, float attenuation = 1 )
		=> PlayLocal( path, position, volume, delay, attenuation );

	internal static SoundHandle PlayLocal( string path, Vector3 position, float volume, float delay = 0, float attenuation = 1 )
	{
		if ( Application.IsHeadless || path is null || SoundFile.Load( path ) is not { } sample ) return null;
		var sound = Sound.PlayFile( sample, volume, delay: delay );
		if ( sound.IsValid() )
		{
			sound.Position = position;
			sound.Falloff = Falloff;
			sound.FalloffMode = SoundFalloffMode.Curve;
			sound.DistanceAttenuation = attenuation > 0;
			if ( attenuation > 0 ) sound.Distance = 1000 / attenuation;
		}
		return sound;
	}
}
