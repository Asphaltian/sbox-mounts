namespace Quake;

public class AmmoPickup : BaseAmmoPickup
{
	[Property] public bool ShareWithPlayers { get; set; }
	[Property] public bool SelectStockWeapon { get; set; }
	[Property] public bool ConsumeWhenFull { get; set; }
	[Property] public string PickupSound { get; set; }
	[Property] public string PickupMessage { get; set; }
	[Property] public Doo OnPickup { get; set; }

	protected override bool OnCanPickup( BaseInventoryComponent inventory ) =>
		TouchSupply.LivingPlayer( inventory ).IsValid() && (ConsumeWhenFull ||
			(AmmoType is not null && Amount > 0 && inventory.GetAmmo( AmmoType ) < Mods.Mg3.AmmoUpgrades.Limit( inventory, AmmoType )));

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		if ( !Networking.IsHost || TouchSupply.LivingPlayer( inventory ) is not { } recipient ) return false;
		bool updateWeapon = SelectStockWeapon && AmmoType is not null && inventory.GetAmmo( AmmoType ) < 2
			&& inventory.ActiveItem is Weapon current && current == StockArsenal.BestWeapon( inventory );
		if ( Mods.Mg3.AmmoUpgrades.Give( inventory, AmmoType, Amount ) || ConsumeWhenFull )
		{
			if ( updateWeapon && StockArsenal.BestWeapon( inventory ) is { } best && inventory.ActiveItem != best )
				inventory.Switch( best );
			if ( ShareWithPlayers )
				foreach ( var player in Scene.GetAllComponents<PlayerController>() )
					if ( player.GetComponentInChildren<BaseInventoryComponent>() is { } ally && ally != inventory
						&& !player.GetComponents<IDamageable>().Any( x => x.MaxHealth > 0 && x.Health <= 0 ) )
						Mods.Mg3.AmmoUpgrades.Give( ally, AmmoType, Amount );
			GetComponent<SupplyOrigin>()?.Collected( inventory );
			if ( PickupMessage is not null ) PickupFeedback.Show( recipient, PickupMessage );
			GameObject.Destroy();
			if ( PickupSound is { } sound ) MapAudio.Play( sound, inventory.WorldPosition );
			inventory.RunDoo( OnPickup, c => c.SetArgument( "user", inventory.GameObject ) );
		}
		return false;
	}
}
