namespace Quake;

public sealed class Thunderbolt : LightningWeapon
{
	[Property] public string PulseSound { get; set; }

	private TimeUntil nextShot, nextSound;

	public override bool CanSecondaryAttack() => false;
	public override void PrimaryAttack() => FireBeam( AimRay.Forward );

	internal static bool IsInWater( PlayerController player )
	{
		if ( player.GetComponent<Mods.Copper.PlayerHealth>()?.Difficulty?.Liquids is { IsValid: true } map )
			return !(player.Body.IsValid() && player.Body.Tags.Has( "noclip" ))
				&& Mods.Copper.PlayerHealth.SampleWater( map, player.WorldPosition, player.CurrentHeight ).Depth >= 2;
		return LiquidMap.ContainsLiquid( player, player.WorldPosition + Vector3.Up * 28 );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	private void FireBeam( Vector3 direction )
	{
		if ( !IsActive || !Attacker.IsValid() || nextShot > 0 || !(direction.LengthSquared is > 0.99f and < 1.01f) ) return;
		var player = Holder as PlayerController;
		var origin = player.IsValid() ? player.WorldPosition + Vector3.Up * 24 : AimRay.Position - Vector3.Up * 16;
		bool underwater = player.IsValid() && IsInWater( player );
		int cells = underwater ? Ammo1 : 1;
		if ( cells <= 0 || !TakePrimaryAmmo( cells ) ) return;
		nextShot = PrimaryDelay;
		if ( underwater )
		{
			PostWeaponEvent( WeaponEvents.Attack );
			Blast.Damage( this, Attacker, origin, cells * 35, discharge: true );
			return;
		}

		var start = origin + Vector3.Up * 16;
		Strike( start, start + direction * 600, origin, direction * 4, 30 );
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
