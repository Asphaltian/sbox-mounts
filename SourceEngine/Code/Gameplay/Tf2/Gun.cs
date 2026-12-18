using System;

namespace Source1.Tf2;

[Category( "Team Fortress 2" )]
public class Gun : BulletWeapon
{
	internal override bool UseDefaultMuzzleFlash => !string.IsNullOrEmpty( MuzzleFlashParticle );
	internal override string WorldMuzzleAttachment => "muzzle";
	internal override bool PerPelletTracers => true;

	// Pump, bolt and scattergun actions eject brass at the animation event.
	internal override string BrassForEvent( SourceModelSequenceData.Event e ) =>
		e.Id == 6002 ? (Setup.Data as WeaponData)?.Brass : null;

	protected override void OnShootImpact( in ShotEffect shot )
	{
		if ( !shot.Hit || Application.IsDedicatedServer ) return;
		if ( !Character.TryImpact( shot, GetShotDirection( shot ), Ballistics.Damage ) ) base.OnShootImpact( shot );
	}

	protected override void DrawTracer( Vector3 start, Vector3 end )
	{
		if ( Setup.Data is not WeaponData { Tracer: { Length: > 0 } tracer } ) return;
		if ( WeaponModel is ViewModel view ) view.QueueParticle( tracer, view.MuzzleAttachment, end );
		else if ( WeaponModel?.MuzzleGameObject is { } muzzle )
			MountedEffects.Spawn( tracer, muzzle.WorldTransform, "tf2", end );
	}
}

/// <summary>The Widowmaker spends metal directly and recovers it on damage.</summary>
[Category( "Team Fortress 2" )]
public sealed class Widowmaker : Gun, Component.IDamageable.IEvents
{
	protected override int PrimaryAmmoPerShot => 30;
	public override bool HasPrimaryAmmo() => !IsHeld || Ammo1 >= PrimaryAmmoPerShot;

	void IDamageable.IEvents.OnDamaged( IDamageable.DamageEvent hit )
	{
		if ( !Networking.IsHost || hit.DamageInfo.Weapon != GameObject || hit.AcceptedDamage <= 0 ) return;
		Holder?.GameObject?.GetComponent<BaseInventoryComponent>()?.GiveAmmo( PrimaryAmmoType, (int)MathF.Round( hit.AcceptedDamage ) );
	}
}
