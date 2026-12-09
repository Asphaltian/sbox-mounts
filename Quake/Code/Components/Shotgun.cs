namespace Quake;

public sealed class Shotgun : PelletWeapon
{
	[Property] public bool DoubleBarreled { get; set; }

	[Property] public SoundEvent SingleShot { get; set; }
	[Property] public SoundEvent DoubleShot { get; set; }

	public override bool CanSecondaryAttack() => false;

	public override void PrimaryAttack()
	{
		bool both = DoubleBarreled && (!IsHeld || Ammo1 >= 2);
		if ( IsHeld && !TakePrimaryAmmo( both ? 2 : 1 ) ) return;

		PlayDischarge( both );
		FirePellets( both ? 14 : 6, both ? new Vector2( 0.14f, 0.08f ) : new Vector2( 0.04f, 0.04f ) );
	}

	[Rpc.Broadcast( NetFlags.OwnerOnly )]
	private void PlayDischarge( bool both )
	{
		if ( Application.IsHeadless ) return;
		var sample = both ? DoubleShot : SingleShot;
		if ( sample is not null )
		{
			var sound = GameObject.PlaySound( sample );
			if ( sound.IsValid() && Owner.IsValid() && !IsProxy ) sound.SpacialBlend = 0;
		}
		KickView( both ? 4 : 2 );
	}
}
