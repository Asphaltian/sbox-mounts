namespace Quake;

public sealed class TouchSupply : Component, Component.ITriggerListener
{
	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || GameObject.IsDestroyed || !other.IsValid() ) return;
		var player = other.GetComponentInParent<PlayerController>();
		if ( !player.IsValid() || player.GetComponentInChildren<BaseInventoryComponent>() is not { } inventory ) return;
		if ( GetComponent<BaseInventoryItem>() is { Inventory: null } item && item.CanPickup( inventory ) )
			inventory.Add( item );
	}
}
