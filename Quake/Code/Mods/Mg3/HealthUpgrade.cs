namespace Quake.Mods.Mg3;

[Hide]
public sealed class HealthUpgrades : Component
{
	[Sync( SyncFlags.FromHost )] public int Flags { get; set; }
	internal static float Limit( IDamageable target ) => (target as Component)?.GetComponent<HealthUpgrades>() is { } upgrades
		? 50 + 10 * System.Numerics.BitOperations.PopCount( (uint)upgrades.Flags ) : target.MaxHealth;
}

[Hide]
public sealed class CapacityPickup : Component, Component.ITriggerListener
{
	[Property] public BaseAmmoResource Pool { get; set; }
	[Property] public int Flag { get; set; }
	[Property] public string Sound { get; set; }
	[Property] public Doo OnPickup { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || GameObject.IsDestroyed || !other.IsValid() || other.GetComponentInParent<PlayerController>() is not { } player
			|| CampaignLoadout.Vitals( player ) is not { Health: > 0 } health ) return;
		bool acquired;
		float limit;
		if ( Pool is not null )
		{
			var inventory = player.GetComponentInChildren<BaseInventoryComponent>();
			if ( !inventory.IsValid() ) return;
			var upgrades = inventory.GetOrAddComponent<AmmoUpgrades>();
			int flags = upgrades.Flags.GetValueOrDefault( Pool.ResourcePath );
			acquired = (flags & Flag) == 0;
			upgrades.Flags[Pool.ResourcePath] = flags | Flag;
			limit = AmmoUpgrades.Limit( inventory, Pool );
			if ( acquired ) inventory.SetAmmo( Pool, (int)limit );
		}
		else
		{
			var upgrades = player.GetOrAddComponent<HealthUpgrades>();
			acquired = (upgrades.Flags & Flag) == 0;
			upgrades.Flags |= Flag;
			limit = HealthUpgrades.Limit( health );
			if ( acquired ) health.Health = System.Math.Max( health.Health, limit );
		}
		var title = Pool?.Title ?? "health";
		MapSecrets.ShowMessage( acquired ? $"Maximum {title} increased to {limit:0}" : $"{title} upgrade already collected", player.Network.Owner );
		if ( Sound is not null ) MapAudio.Play( Sound, player.WorldPosition );
		player.RunDoo( OnPickup, c => c.SetArgument( "user", player.GameObject ) );
		GameObject.Destroy();
	}
}
