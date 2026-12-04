using System;

namespace Source1.L4d2;

public sealed class ExplosiveAmmoPile : Component, Component.IPressable
{
	readonly HashSet<Guid> _collected = [];

	bool IPressable.Press( IPressable.Event e )
	{
		Collect( e.Source?.GetComponentInParent<PlayerController>( true ) );
		return true;
	}

	[Rpc.Host]
	void Collect( PlayerController player )
	{
		if ( !player.IsValid() || Rpc.Caller is { } caller && caller != (player.Network.Owner ?? Connection.Local) ) return;
		var survivor = player.Network.Owner?.Id ?? player.GameObject.Id;
		if ( _collected.Contains( survivor ) ) return;
		var ray = player.EyeTransform.ForwardRay;
		var hit = Scene.Trace.Ray( ray, player.ReachLength ).IgnoreGameObjectHierarchy( player.GameObject ).HitTriggers().Run();
		if ( hit.GameObject?.GetComponentInParent<ExplosiveAmmoPile>() != this ) return;
		var inventory = player.GetComponent<BaseInventoryComponent>();
		if ( !inventory.IsValid() ) return;
		var weapon = inventory.ActiveItem as Weapon;
		if ( weapon?.GetComponent<ExplosiveRounds>( true ) is null )
			weapon = inventory.Items.OfType<Weapon>().FirstOrDefault( w => w.GetComponent<ExplosiveRounds>( true ) is not null );
		if ( !weapon.IsValid() || weapon.ClipMaxSize <= 0 || weapon.IsReloading ) return;

		weapon.GetComponent<ExplosiveRounds>( true ).Fill( weapon );
		_collected.Add( survivor );
	}
}

public sealed class ExplosiveRounds : Component
{
	[Sync( SyncFlags.FromHost )] public int Remaining { get; private set; }

	internal void Fill( Weapon weapon )
	{
		var ordinary = Math.Max( 0, weapon.Clip1 - Remaining );
		if ( ordinary > 0 && weapon.Ammo1 != int.MaxValue )
			weapon.Inventory.SetAmmo( weapon.PrimaryAmmoType, weapon.Ammo1 + ordinary );
		Remaining = weapon.Clip1 = weapon.ClipMaxSize;
	}

	protected override void OnStart() => GetComponent<Weapon>().ShotFired += Spend;

	protected override void OnDestroy()
	{
		if ( GetComponent<Weapon>( true ) is { } weapon ) weapon.ShotFired -= Spend;
	}

	void Spend( BaseCombatWeapon.ShotEffect shot )
	{
		if ( !Networking.IsHost || Remaining <= 0 ) return;
		Remaining--;
		if ( !shot.Hit || shot.HitObject?.GetComponentInParent<PlayerController>() is not null
			|| shot.HitObject?.GetComponentInParent<Sandbox.Npcs.BaseNpc>() is not null ) return;
		WorldImpact( shot.HitPosition, shot.Normal );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void WorldImpact( Vector3 position, Vector3 normal )
	{
		if ( Application.IsDedicatedServer ) return;
		MountedEffects.Spawn( "impact_explosive_ammo_world", new Transform( position, Rotation.LookAt( normal ) ), "l4d2" );
	}
}
