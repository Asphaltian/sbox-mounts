namespace Quake;

public sealed class Thunderbolt : LightningWeapon
{
	[Property] public string PulseSound { get; set; }

	private TimeUntil nextShot, nextSound;

	public override bool CanSecondaryAttack() => false;
	public override void PrimaryAttack() => FireBeam( AimRay.Forward );

	[Rpc.Host( NetFlags.OwnerOnly )]
	private void FireBeam( Vector3 direction )
	{
		if ( !IsActive || !Attacker.IsValid() || nextShot > 0 || !(direction.LengthSquared is > 0.99f and < 1.01f) ) return;
		var player = Holder as PlayerController;
		var origin = player.IsValid() ? player.WorldPosition + Vector3.Up * 24 : AimRay.Position - Vector3.Up * 16;
		bool underwater = player.IsValid() && IsSubmerged( player, origin + Vector3.Up * 4 );
		int cells = underwater ? Ammo1 : 1;
		if ( cells <= 0 || !TakePrimaryAmmo( cells ) ) return;
		nextShot = PrimaryDelay;
		if ( underwater )
		{
			PostWeaponEvent( WeaponEvents.Attack );
			Blast.Damage( this, Attacker, origin, cells * 35 );
			return;
		}

		var start = origin + Vector3.Up * 16;
		Strike( start, start + direction * 600, origin, direction * 4, 30 );
	}

	private static bool IsSubmerged( PlayerController player, Vector3 waist )
	{
		foreach ( var map in player.Scene.GetAll<LiquidMap>() )
			if ( map.Active && map.Sample( waist ) != LiquidMap.Liquid.Dry ) return true;
		if ( !player.Body.IsValid() ) return false;
		foreach ( var collider in player.Body.Touching )
		{
			if ( !collider.IsValid() || !collider.Tags.Has( "water" ) ) continue;
			if ( collider.GetComponentInParent<WaterBody>() is { } water ? water.Contains( waist )
				: collider.FindClosestPoint( waist ).DistanceSquared( waist ) < 0.01f ) return true;
		}
		return false;
	}

	protected override void OnPulse( Vector3 start, bool first )
	{
		PostWeaponEvent( WeaponEvents.Attack );
		if ( Application.IsHeadless ) return;
		if ( first ) PlayAttackSound();
		if ( nextSound <= 0 && PulseSound is not null && SoundFile.Load( PulseSound ) is { } sample )
		{
			var sound = Sound.PlayFile( sample );
			if ( sound.IsValid() ) sound.Position = start;
			nextSound = 0.6f;
		}
		WeaponModel?.OnAttack();
	}
}
