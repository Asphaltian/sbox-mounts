namespace Source1.L4d2;

public sealed class SubmachineGun : MagazineFirearm, Component.IPressable
{
	int _packedReserve;

	bool IPressable.CanPress( IPressable.Event e )
	{
		var inventory = e.Source?.GetComponentInParent<BaseInventoryComponent>( true );
		return !Inventory.IsValid() && inventory.IsValid() && CanPickup( inventory )
			&& (inventory.PickupMode == BaseInventoryComponent.PickupBehaviour.Use || CanExchange( inventory ));
	}

	bool CanExchange( BaseInventoryComponent inventory ) =>
		inventory.PickupMode != BaseInventoryComponent.PickupBehaviour.None && inventory.ActiveItem is SubmachineGun held
		&& held.GameObject.PrefabInstanceSource != GameObject.PrefabInstanceSource;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		((IPressable)this).CanPress( e ) ? new IPressable.Tooltip( DisplayName, "touch_app", "Pick up" ) : null;

	bool IPressable.Press( IPressable.Event e )
	{
		var player = e.Source?.GetComponentInParent<PlayerController>( true );
		if ( !player.IsValid() ) return false;
		PickUpOrExchange( player );
		return true;
	}

	[Rpc.Host]
	void PickUpOrExchange( PlayerController player )
	{
		if ( !player.IsValid() ) return;
		if ( Rpc.Caller is { } caller && caller != (player.Network.Owner ?? Connection.Local) ) return;
		var inventory = player.GetComponent<BaseInventoryComponent>();
		if ( !inventory.IsValid() || Inventory.IsValid() || !CanPickup( inventory ) ) return;
		var ray = player.EyeTransform.ForwardRay;
		var hit = Scene.Trace.Ray( ray.Position, ray.Project( player.ReachLength ) )
			.IgnoreGameObjectHierarchy( player.GameObject ).HitTriggers().Run();
		if ( hit.GameObject?.GetComponentInParent<SubmachineGun>( true ) != this ) return;

		if ( !CanExchange( inventory ) )
		{
			if ( inventory.PickupMode == BaseInventoryComponent.PickupBehaviour.Use ) inventory.PickupWorldItem( this );
			return;
		}

		// A second copy in a sandbox loadout would consume the pickup as a donation.
		if ( inventory.Items.Any( item => item.GameObject.PrefabInstanceSource == GameObject.PrefabInstanceSource ) ) return;
		var held = inventory.ActiveItem;
		var slot = held.Slot;
		inventory.Drop( held );
		if ( held.Inventory == inventory ) return;
		inventory.PickupWorldItem( this );
		if ( Inventory == inventory ) inventory.Switch( this );
		else if ( inventory.Add( held, slot ) ) inventory.Switch( held );
	}

	protected override bool OnDrop()
	{
		var inventory = Inventory;
		if ( !base.OnDrop() ) return false;
		if ( !inventory.IsValid() || PrimaryAmmoType is null ) return true;

		// Sandbox can hold several guns sharing one reserve. Pack it with the last one dropped.
		if ( inventory.Items.OfType<BaseCombatWeapon>().Any( w => w != this &&
			(w.PrimaryAmmoType == PrimaryAmmoType || w.SecondaryAmmoType == PrimaryAmmoType) ) ) return true;

		var reserve = inventory.GetAmmo( PrimaryAmmoType );
		if ( reserve == int.MaxValue ) return true;
		_packedReserve = inventory.TakeAmmo( PrimaryAmmoType, reserve );
		return true;
	}

	protected override void OnAdded( BaseInventoryComponent inventory )
	{
		base.OnAdded( inventory );
		if ( _packedReserve <= 0 ) return;

		if ( !inventory.HasAmmo( PrimaryAmmoType ) )
			inventory.SetAmmo( PrimaryAmmoType, _packedReserve );
		else
			inventory.GiveAmmo( PrimaryAmmoType, _packedReserve );
		_packedReserve = 0;
	}
}
