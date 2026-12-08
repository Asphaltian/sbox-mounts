using Door = Sandbox.Mapping.Door;

namespace Quake;

[System.Flags]
public enum KeyColor { None = 0, Silver = 1, Gold = 2 }

[Hide]
public sealed class KeyRing : Component
{
	[Sync( SyncFlags.FromHost )] public KeyColor Keys { get; set; }
}

[Hide]
public sealed class MapKey : Component, Component.ITriggerListener
{
	[Property] public KeyColor Color { get; set; }
	[Property] public SoundEvent PickupSound { get; set; }
	[Property] public Doo OnPickup { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || GameObject.IsDestroyed || !other.IsValid() ) return;
		if ( other.GetComponentInParent<PlayerController>() is not { } player ) return;
		var ring = player.GetOrAddComponent<KeyRing>();
		if ( (ring.Keys & Color) == Color ) return;
		ring.Keys |= Color;
		if ( PickupSound is not null ) PlayPickup( PickupSound, WorldPosition );
		player.RunDoo( OnPickup, c => c.SetArgument( "user", player.GameObject ) );
		GameObject.Destroy();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	private static void PlayPickup( SoundEvent sound, Vector3 position ) => Sound.Play( sound, position );
}

[Hide]
public sealed class KeyDoor : Component, Component.ITriggerListener
{
	[Property] public KeyColor Requires { get; set; }
	[Property] public Door Door { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || !Door.IsValid() || !Door.IsLocked || !other.IsValid() ) return;
		var player = other.GetComponentInParent<PlayerController>();
		if ( player?.GetComponent<KeyRing>() is not { } ring || (ring.Keys & Requires) != Requires ) return;
		ring.Keys &= ~Requires;
		var leaf = Door;
		while ( leaf.IsValid() && leaf.IsLocked )
		{
			leaf.IsLocked = false;
			leaf = leaf.LinkedDoor;
		}
		Door.Open( player.GameObject );
	}
}
