namespace Quake;

internal static class Difficulty
{
	internal static bool Includes( Skill skill, int flags ) =>
		(flags & (skill switch { Skill.Easy => 256, Skill.Normal => 512, _ => 1024 })) == 0;

	internal static string Destination( string map, Skill skill ) => skill switch
	{
		Skill.Easy => map + "/easy.scene",
		Skill.Hard => map + "/hard.scene",
		Skill.Nightmare => map + "/nightmare.scene",
		_ => map
	};
}

[Hide]
public sealed class SkillGate : Component, Component.ITriggerListener
{
	public enum Skill { Easy, Normal, Hard, Nightmare }

	[Property] public LevelTransition Exit { get; set; }
	[Property] public Skill Selection { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( Networking.IsHost && Exit.IsValid() && other.IsValid() && other.GetComponentInParent<PlayerController>().IsValid() )
			Exit.Skill = Selection;
	}
}
