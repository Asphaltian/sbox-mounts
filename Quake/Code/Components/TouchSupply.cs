namespace Quake;

public sealed class TouchSupply : Component, Component.ITriggerListener
{
	internal static PlayerController LivingPlayer( BaseInventoryComponent inventory )
	{
		var player = inventory.GetComponentInParent<PlayerController>();
		return player.IsValid() && !player.GetComponents<IDamageable>().Any( target => target.MaxHealth > 0 && target.Health <= 0 ) ? player : null;
	}

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || GameObject.IsDestroyed || !other.IsValid() ) return;
		var player = other.GetComponentInParent<PlayerController>();
		if ( !player.IsValid() || player.GetComponentInChildren<BaseInventoryComponent>() is not { } inventory ) return;
		if ( GetComponent<BaseInventoryItem>() is { Inventory: null } item && item.CanPickup( inventory ) )
			inventory.Add( item );
	}
}
