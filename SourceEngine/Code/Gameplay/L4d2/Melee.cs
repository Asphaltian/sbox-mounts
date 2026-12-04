namespace Source1.L4d2;

public sealed class Melee : MeleeWeapon
{
	protected override float DamageToProp( Prop prop )
	{
		const float propDamage = 175;
		return Setup.Data is L4d.WeaponData { DealsClubDamage: true }
			? propDamage * (prop.Model?.GetData<PropDamageModifiers>()?.Club ?? 1)
			: propDamage;
	}

	internal static string FindAction( ModelSequences sequences, string activity ) =>
		sequences.FindActivity( activity ) ?? sequences.FindGesture( activity );

	public override bool CanSecondaryAttack() => !IsDeploying && NextSecondaryFire <= 0;
	public override void SecondaryAttack() => GetComponent<L4d.SurvivorShove>().Swing();
}
