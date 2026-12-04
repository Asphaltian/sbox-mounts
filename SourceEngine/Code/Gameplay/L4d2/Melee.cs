namespace Source1.L4d2;

public sealed class Melee : MeleeWeapon
{
	internal static string FindAction( ModelSequences sequences, string activity ) =>
		sequences.FindActivity( activity ) ?? sequences.FindGesture( activity );

	public override bool CanSecondaryAttack() => !IsDeploying && NextSecondaryFire <= 0;
	public override void SecondaryAttack() => GetComponent<L4d.SurvivorShove>().Swing();
}
