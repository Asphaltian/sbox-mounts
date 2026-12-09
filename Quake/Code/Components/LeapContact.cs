namespace Quake;

[Hide]
public class LeapContact : Component, Component.ICollisionListener
{
	[Property] public Monster Monster { get; set; }
	[Property] public float Speed { get; set; }
	[Property] public float Damage { get; set; }
	internal bool InFlight { get; set; }

	void ICollisionListener.OnCollisionStart( Collision hit )
	{
		if ( Networking.IsHost && InFlight && Monster.IsValid() && Monster.Health > 0
			&& hit.Contact.Speed.LengthSquared > Speed * Speed && hit.Other.GameObject.IsValid() )
			OnContact( hit.Other.GameObject );
	}

	protected virtual void OnContact( GameObject target ) => Monster.Hit( target, Game.Random.Float( Damage, Damage + 10 ) );
}
