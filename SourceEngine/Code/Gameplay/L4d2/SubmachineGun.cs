namespace Source1.L4d2;

public sealed class SubmachineGun : MagazineFirearm
{
	int _packedReserve;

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
