namespace Quake;

public abstract class Weapon : BaseCombatWeapon
{
	[Property] public ModelRenderer PickupRenderer { get; set; }
	[Property] public string PickupSound { get; set; }
	[Property] public bool CampaignPickup { get; set; }
	[Property] public bool StaysInCoop { get; set; }
	[Property] public Doo OnPickup { get; set; }

	protected override void OnEnabled()
	{
		base.OnEnabled();
		UpdatePickupRenderer();
	}

	protected override void OnParentChanged( GameObject oldParent, GameObject newParent )
	{
		base.OnParentChanged( oldParent, newParent );
		UpdatePickupRenderer();
	}

	private void UpdatePickupRenderer()
	{
		if ( PickupRenderer.IsValid() ) PickupRenderer.Enabled = !IsHeld;
	}

	protected override bool OnDrop()
	{
		var player = Owner;
		if ( !player.IsValid() ) return base.OnDrop();

		var eye = player.EyeTransform;
		var velocity = player.Velocity + eye.Forward * 200f + Vector3.Up * 100f;
		if ( !base.OnDrop() ) return false;

		WorldPosition = eye.Position;
		WorldRotation = Rotation.FromYaw( eye.Rotation.Yaw() );
		if ( GetComponent<Rigidbody>( true ) is { } body ) body.Velocity = velocity;
		return true;
	}

	private bool AlreadyOwned( BaseInventoryComponent inventory ) => inventory.Items.Any( item =>
		item != this && item.Inventory == inventory && item.GetType() == GetType()
		&& item.GameObject.PrefabInstanceSource == GameObject.PrefabInstanceSource );

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		if ( StaysInCoop && Mods.MachineGames.CoopSpawns.IsMultiplayer )
		{
			if ( AlreadyOwned( inventory ) ) return false;
			bool hadAmmo = PrimaryAmmoType is { } poolBefore && inventory.HasAmmo( poolBefore );
			if ( inventory.Pickup( GameObject.PrefabInstanceSource ) is Weapon copy )
			{
				if ( hadAmmo ) Mods.Mg3.AmmoUpgrades.Give( inventory, PrimaryAmmoType, StartingAmmo );
				if ( PickupSound is not null ) MapAudio.Play( PickupSound, inventory.WorldPosition );
				inventory.Switch( copy );
			}
			return false;
		}

		if ( UsesAmmo && PrimaryAmmoType is { } pool && Mods.Mg3.AmmoUpgrades.Limit( inventory, pool ) != pool.MaxReserve
			&& AlreadyOwned( inventory ) )
		{
			if ( Mods.Mg3.AmmoUpgrades.Give( inventory, pool, StartingAmmo ) )
			{
				Collected( inventory );
				GameObject.Destroy();
			}
			return false;
		}

		var added = base.OnAdding( inventory );
		if ( GameObject.IsDestroyed ) Collected( inventory );
		return added;
	}

	protected override void OnAdded( BaseInventoryComponent inventory )
	{
		if ( CampaignPickup && PrimaryAmmoType is { } ammo && inventory.HasAmmo( ammo ) )
			Mods.Mg3.AmmoUpgrades.Give( inventory, ammo, StartingAmmo );

		CampaignPickup = false;
		StaysInCoop = false;
		base.OnAdded( inventory );
		inventory.GetComponent<Mods.Rogue.AlternateLoadout>()?.Unlock( inventory, this );
		Collected( inventory );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	protected void ReportShot() => OnShootEffects( new ShotEffect() );

	private void Collected( BaseInventoryComponent inventory )
	{
		GetComponent<SupplyOrigin>( true )?.Collected( inventory );
		if ( PickupSound is { } sound ) MapAudio.Play( sound, inventory.WorldPosition );
		PickupSound = null;
		var action = OnPickup;
		OnPickup = null;
		inventory.RunDoo( action, c => c.SetArgument( "user", inventory.GameObject ) );
	}
}
