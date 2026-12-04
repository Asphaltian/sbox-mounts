using Sandbox.Animation;

namespace Source1.L4d2;

[WeaponHoldPose( "smg", "rifle", "pistol", "pumpshotgun", "shotgun", "gren", "firstaidkit", "pills", "adrenaline" )]
public sealed class HumanWeaponPose : WeaponHoldPoseBuilder<Valve.Left4Dead2>
{
	protected override Graph Build( string hold ) => L4d.HumanWeaponPose.Build( Host, hold, "survivor_coach", ReloadSoundEvent.Bake,
		hold == "adrenaline" ? "ACT_TERROR_USE_ADRENALINE" : null );
}
