namespace Quake.Mods.Mg3;

[Hide]
public sealed class AmmoUpgrades : Component
{
	[Sync( SyncFlags.FromHost )] public NetDictionary<string, int> Flags { get; set; } = new();

	[Sync( SyncFlags.FromHost )] private NetDictionary<string, int> BaseLimits { get; set; } = new();

	internal void Configure( BaseAmmoResource[] pools )
	{
		foreach ( var pool in pools )
		{
			int index = System.Array.FindIndex( Ammo.Types, a => pool.ResourcePath.EndsWith( "/" + a.Pool, System.StringComparison.Ordinal ) );
			if ( index >= 0 ) BaseLimits[pool.ResourcePath] = index switch { 0 => 50, 1 => 100, 2 => 20, _ => 100 };
		}
	}

	internal static int Limit( BaseInventoryComponent inventory, BaseAmmoResource pool )
	{
		var upgrades = inventory.GetComponent<AmmoUpgrades>();
		if ( !upgrades.IsValid() ) return pool.MaxReserve;
		int flags = upgrades.Flags.GetValueOrDefault( pool.ResourcePath );
		return upgrades.BaseLimits.GetValueOrDefault( pool.ResourcePath, pool.MaxReserve ) + 10 * System.Numerics.BitOperations.PopCount( (uint)flags );
	}

	internal static bool Give( BaseInventoryComponent inventory, BaseAmmoResource pool, int amount )
	{
		if ( pool is null || amount <= 0 ) return false;
		int have = inventory.GetAmmo( pool );
		int grant = System.Math.Min( amount, Limit( inventory, pool ) - have );
		if ( grant <= 0 ) return false;
		inventory.SetAmmo( pool, have + grant );
		return true;
	}
}
