namespace Quake;

internal sealed class AmmoPrefab( Ammo ammo, string game, string model, int amount, string title, bool backpack = false )
	: BoxPickupPrefab( game, model, title, backpack ? Vector3.Up * 28 : null )
{
	protected override bool Configure( GameObject go, string directory )
	{
		var pool = GameResource.Load<BaseAmmoResource>( $"mount://{Host.Ident}/{ammo.Pool}" );
		if ( pool is null ) return false;
		AmmoPickup pickup;
		if ( ammo == Mods.Rogue.Ammunition.LavaNails )
		{
			var lava = go.AddComponent<Mods.Rogue.AlternateAmmoPickup>();
			lava.Nailgun = Host.WeaponPath( game, Gun.LavaNail );
			lava.SuperNailgun = Host.WeaponPath( game, Gun.SuperLavaNail );
			pickup = lava;
		}
		else if ( ammo == Mods.Rogue.Ammunition.MultiRockets )
		{
			var multi = go.AddComponent<Mods.Rogue.AlternateAmmoPickup>();
			multi.GrenadeLauncher = Host.WeaponPath( game, Gun.MultiGrenade );
			multi.RocketLauncher = Host.WeaponPath( game, Gun.MultiRocket );
			pickup = multi;
		}
		else if ( ammo == Mods.Rogue.Ammunition.Plasma )
		{
			var plasma = go.AddComponent<Mods.Rogue.AlternateAmmoPickup>();
			plasma.PlasmaGun = Host.WeaponPath( game, Gun.Plasma );
			pickup = plasma;
		}
		else pickup = go.AddComponent<AmmoPickup>();
		pickup.DisplayName = go.Name;
		pickup.AmmoType = pool;
		pickup.Amount = amount;
		pickup.ConsumeWhenFull = backpack;
		if ( !backpack && System.Array.IndexOf( Ammo.Types, ammo ) >= 0 )
		{
			pickup.PickupMessage = $"You got the {ammo.Title.ToLowerInvariant()}";
			pickup.SelectStockWeapon = directory.Equals( "id1", System.StringComparison.OrdinalIgnoreCase )
				|| directory.Equals( "rerelease/id1", System.StringComparison.OrdinalIgnoreCase );
		}
		pickup.PickupSound = Host.AssetPath( game, "sound/weapons/lock4.wav", "vsnd" );
		return true;
	}
}
