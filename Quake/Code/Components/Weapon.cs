namespace Quake;

public abstract class Weapon : BaseCombatWeapon
{
	[Property] public ModelRenderer PickupRenderer { get; set; }
	[Property] public string PickupSound { get; set; }
	[Property] public bool CampaignPickup { get; set; }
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

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		var added = base.OnAdding( inventory );
		if ( GameObject.IsDestroyed ) Collected( inventory );
		return added;
	}

	protected override void OnAdded( BaseInventoryComponent inventory )
	{
		if ( CampaignPickup && PrimaryAmmoType is { } ammo && inventory.HasAmmo( ammo ) )
			inventory.GiveAmmo( ammo, StartingAmmo );

		CampaignPickup = false;
		base.OnAdded( inventory );
		Collected( inventory );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	protected void ReportShot() => OnShootEffects( new ShotEffect() );

	private void Collected( BaseInventoryComponent inventory )
	{
		if ( PickupSound is { } sound ) MapAudio.Play( sound, inventory.WorldPosition );
		PickupSound = null;
		var action = OnPickup;
		OnPickup = null;
		inventory.RunDoo( action, c => c.SetArgument( "user", inventory.GameObject ) );
	}
}
