using Door = Sandbox.Mapping.Door;

namespace Quake;

[Hide]
public sealed class KeyRing : Component
{
	[System.Flags]
	public enum KeyColor { None = 0, Silver = 1, Gold = 2 }

	[Sync( SyncFlags.FromHost )] public KeyColor Keys { get; set; }

	protected override void OnStart()
	{
		if ( Networking.IsHost && Network.Active ) Network.Refresh( this );
	}
}

[Hide]
public sealed class MapKey : Component, Component.ITriggerListener
{
	[Property] public KeyRing.KeyColor Color { get; set; }
	[Property] public Mods.MachineGames.Horde Horde { get; set; }
	[Property] public SoundEvent PickupSound { get; set; }
	[Property] public Doo OnPickup { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || GameObject.IsDestroyed || !other.IsValid() ) return;
		if ( other.GetComponentInParent<PlayerController>() is not { } player ) return;
		if ( Horde.IsValid() )
		{
			if ( player.GetComponents<IDamageable>().Any( x => x.MaxHealth > 0 && x.Health <= 0 ) ) return;
			Horde.CollectKey( Color );
		}
		else
		{
			var ring = player.GetOrAddComponent<KeyRing>();
			if ( (ring.Keys & Color) == Color ) return;
			ring.Keys |= Color;
		}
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
	[Property] public KeyRing.KeyColor Requires { get; set; }
	[Property] public Mods.MachineGames.Horde Horde { get; set; }
	[Property] public Door Door { get; set; }
	[Property] public string Message { get; set; }
	[Property] public string LockedSound { get; set; }
	[Property] public string UnlockSound { get; set; }
	private TimeUntil nextMessage;

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || !Door.IsValid() || !Door.IsLocked || !other.IsValid() ) return;
		var player = other.GetComponentInParent<PlayerController>();
		if ( !player.IsValid() ) return;
		var ring = player.GetComponent<KeyRing>();
		if ( Horde.IsValid() ? !Horde.SpendKeys( Requires ) : !ring.IsValid() || (ring.Keys & Requires) != Requires )
		{
			if ( nextMessage > 0 ) return;
			nextMessage = 2;
			MapSecrets.ShowMessage( Message, player.Network.Owner );
			if ( LockedSound is not null ) MapAudio.Play( LockedSound, WorldPosition );
			return;
		}
		if ( !Horde.IsValid() ) ring.Keys &= ~Requires;
		if ( UnlockSound is not null ) MapAudio.Play( UnlockSound, WorldPosition );
		var leaf = Door;
		while ( leaf.IsValid() && leaf.IsLocked )
		{
			leaf.IsLocked = false;
			leaf = leaf.LinkedDoor;
		}
		Door.Open( player.GameObject );
	}
}
