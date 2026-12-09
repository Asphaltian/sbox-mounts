namespace Quake.Mods.Hipnotic;

[Hide]
public sealed class Wetsuit : Powerup
{
	internal static readonly ArtifactItem Item = new( Artifact.Wetsuit, "Wetsuit", "progs/wetsuit.mdl",
		"items/wetsuit.prefab", "misc/weton", "items/suit2", "misc/wetsuit" );
	internal string BreathSound { get; set; }
	private TimeUntil nextBreath;

	internal void Breathe()
	{
		if ( BreathSound is null || nextBreath > 0 ) return;
		nextBreath = 7;
		MapAudio.Play( BreathSound, WorldPosition );
	}
}
