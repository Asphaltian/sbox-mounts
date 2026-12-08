namespace Quake;

public sealed class Shotgun : PelletWeapon
{
	[Property] public bool DoubleBarreled { get; set; }

	public override bool CanSecondaryAttack() => false;

	public override void PrimaryAttack()
	{
		bool both = DoubleBarreled && (!IsHeld || Ammo1 >= 2);
		if ( IsHeld && !TakePrimaryAmmo( both ? 2 : 1 ) ) return;

		FirePellets( both ? 14 : 6, both ? new Vector2( 0.14f, 0.08f ) : new Vector2( 0.04f, 0.04f ) );
	}
}
