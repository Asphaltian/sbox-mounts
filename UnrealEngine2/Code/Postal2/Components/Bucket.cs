using Sandbox;

namespace UnrealEngine2.Postal2.Weapons;

public sealed class Bucket : Weapon
{
	[Property] public float PrepareTime { get; set; }
	TimeUntil? preparing;
	[Sync] bool drawing { get; set; }
	internal Npcs.MountedPawn ActiveCow { get; private set; }
	float collected;
	TimeUntil nextSearch;

	public override bool CanPrimaryAttack() => preparing is null && Holder is PlayerController { Velocity.LengthSquared: 0 } && base.CanPrimaryAttack();
	public override bool CanSecondaryAttack() => false;

	public override void PrimaryAttack()
	{
		preparing = PrepareTime;
		WeaponModel?.Renderer?.Animation.Parameters.TryTrigger( "b_attack" );
		PostWeaponEvent( WeaponEvents.Attack );
	}

	protected override void Think()
	{
		if ( preparing is not { } remaining || remaining > 0 ) return;
		drawing = Input.Down( "attack1" );
		if ( drawing ) return;
		preparing = null;
		WeaponModel?.Renderer?.Animation.Parameters.TryTrigger( "end_cut" );
		SetNextFire( PrimaryDelay );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( !Networking.IsHost ) return;
		if ( !drawing || !IsActive || Holder is not PlayerController player || !Inventory.IsValid() )
		{
			ActiveCow = null;
			return;
		}

		if ( !CanMilk( ActiveCow, player ) )
		{
			ActiveCow = null;
			if ( nextSearch > 0 ) return;
			nextSearch = 0.15f;
			foreach ( var obj in Scene.FindInPhysics( new Sphere( player.WorldPosition, Reach ) ) )
			{
				var cow = obj.GetComponent<Npcs.MountedPawn>();
				if ( !CanMilk( cow, player ) ) continue;
				if ( Scene.Trace.Ray( player.EyeTransform.Position, cow.CollisionCenter ).IgnoreGameObjectHierarchy( player.GameObject )
					.IgnoreGameObjectHierarchy( obj ).WithoutTags( "trigger" ).Run().Hit ) continue;
				ActiveCow = cow;
				break;
			}
		}
		if ( !ActiveCow.IsValid() ) return;
		collected += ActiveCow.DrawMilk( this, Time.Delta );
		int units = (int)(collected + 0.01f);
		if ( units <= 0 ) return;
		Inventory.GiveAmmo( PrimaryAmmoType, units );
		collected -= units;
	}

	const float Reach = 224 * Units.InchesPerUnit;

	static bool CanMilk( Npcs.MountedPawn cow, PlayerController player )
	{
		if ( !cow.IsValid() || cow.Health <= 0 || cow.MilkRemaining <= 0 ) return false;
		var offset = player.WorldPosition - cow.WorldPosition;
		return offset.LengthSquared < Reach * Reach && Vector3.Dot( cow.WorldRotation.Forward, offset.WithZ( 0 ).Normal ) <= -0.5f;
	}

	protected override void OnHolstered()
	{
		drawing = false;
		preparing = null;
		base.OnHolstered();
	}
}
