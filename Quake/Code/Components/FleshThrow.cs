namespace Quake;

public sealed class FleshThrow : BaseCombatWeapon
{
	[Property] public Model Chunk { get; set; }
	[Property] public string ThrowSound { get; set; }
	[Property] public string HitSound { get; set; }
	[Property] public string MissSound { get; set; }

	public override void PrimaryAttack() => (Holder as Zombie)?.BeginThrow();

	internal void Release( Zombie zombie, GameObject enemy, int variant )
	{
		if ( !Networking.IsHost || Chunk is not { IsError: false } ) return;
		var offset = variant switch { 0 => new Vector3( -10, -22, 30 ), 1 => new Vector3( -10, -24, 29 ), _ => new Vector3( -12, -19, 29 ) };
		var rotation = zombie.WorldRotation;
		var origin = zombie.WorldPosition + rotation.Forward * offset.x + rotation.Right * offset.y + Vector3.Up * offset.z;
		var go = new GameObject( false, "Flesh" ) { WorldPosition = origin };
		go.Tags.Add( "projectile" );
		go.AddComponent<TrailModelRenderer>().Model = Chunk;
		go.AddComponent<SphereCollider>().Radius = 1;
		go.AddComponent<PhysicsFilter>().Body = zombie.GameObject;
		var body = go.AddComponent<Rigidbody>();
		body.EnhancedCcd = true;
		body.EnableImpactDamage = false;
		body.LinearDamping = body.AngularDamping = 0;
		if ( Scene.PhysicsWorld.Gravity.z < 0 ) body.GravityScale = -800 / Scene.PhysicsWorld.Gravity.z;
		body.Velocity = ((enemy.WorldPosition + Vector3.Up * 24 - origin).Normal * 600).WithZ( 200 );
		body.AngularVelocity = new Vector3( 3000, 1000, 2000 ) * (System.MathF.PI / 180);
		var impact = go.AddComponent<FleshImpact>();
		impact.Thrower = zombie.GameObject;
		impact.HitSound = HitSound;
		impact.MissSound = MissSound;
		go.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 2.5f;
		go.Enabled = true;
		if ( Networking.IsActive ) go.NetworkSpawn();
		if ( ThrowSound is not null ) MapAudio.Play( ThrowSound, zombie.WorldPosition );
	}
}

[Hide]
public sealed class FleshImpact : Component, Component.ICollisionListener
{
	internal GameObject Thrower;
	internal string HitSound, MissSound;
	private bool hit;

	void ICollisionListener.OnCollisionStart( Collision collision )
	{
		if ( !Networking.IsHost || hit || !collision.Other.GameObject.IsValid() ) return;
		hit = true;
		if ( collision.Other.GameObject.GetComponentInParent<IDamageable>() is { } target )
		{
			target.OnDamage( new DamageInfo( 10, Thrower.IsValid() ? Thrower : GameObject, GameObject )
				{ Origin = WorldPosition, Position = WorldPosition } );
			if ( HitSound is not null ) MapAudio.Play( HitSound, WorldPosition );
			GameObject.Destroy();
		}
		else
		{
			if ( MissSound is not null ) MapAudio.Play( MissSound, WorldPosition );
			var body = GetComponent<Rigidbody>();
			if ( body.IsValid() ) body.Velocity = body.AngularVelocity = Vector3.Zero;
		}
	}
}
