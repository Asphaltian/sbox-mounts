namespace Quake;

public class Launcher : Weapon
{
	[Property] public bool Grenade { get; set; }
	[Property] public Model Missile { get; set; }
	[Property] public string ExplosionSound { get; set; }
	[Property] public string ExplosionSprite { get; set; }
	[Property] public string BounceSound { get; set; }
	private TimeUntil nextShot;

	public override bool CanSecondaryAttack() => false;
	public override void PrimaryAttack() => Launch( AimRay.Forward );

	[Rpc.Host( NetFlags.OwnerOnly )]
	private void Launch( Vector3 direction )
	{
		if ( !IsActive || !Attacker.IsValid() || nextShot > 0 || !(direction.LengthSquared is > 0.99f and < 1.01f) ) return;
		if ( Missile is not { IsError: false } || !TakePrimaryAmmo( 1 ) ) return;
		nextShot = PrimaryDelay;
		var rotation = Rotation.LookAt( direction );
		var origin = Holder is PlayerController player ? player.WorldPosition + Vector3.Up * 24 : AimRay.Position - Vector3.Up * 16;
		var velocity = direction * 600 + rotation.Up * 200;
		if ( Grenade && direction.z != 0 )
			velocity += rotation.Right * Game.Random.Float( -10, 10 ) + rotation.Up * Game.Random.Float( -10, 10 );
		SpawnProjectile( Attacker, Grenade ? origin : origin + Vector3.Up * 16 + direction * 8, rotation, velocity, 120 );
		ReportShot();
	}

	protected void SpawnProjectile( GameObject attacker, Vector3 position, Rotation rotation, Vector3 velocity, float damage )
	{
		var go = new GameObject( false, Grenade ? "Grenade" : "Rocket" )
		{
			WorldPosition = position,
			WorldRotation = rotation
		};
		go.Tags.Add( "projectile" );
		go.AddComponent<TrailModelRenderer>().Model = Missile;
		var shot = go.AddComponent<LauncherProjectile>();
		shot.Attacker = attacker;
		shot.BlastDamage = damage;
		shot.Launcher = this;
		shot.Grenade = Grenade;
		shot.ExplosionSound = ExplosionSound;
		shot.ExplosionSprite = ExplosionSprite;
		shot.BounceSound = BounceSound;
		if ( Grenade )
		{
			var hull = go.AddComponent<SphereCollider>();
			hull.Radius = 1;
			hull.Elasticity = 0.5f;
			var body = go.AddComponent<Rigidbody>();
			body.EnhancedCcd = true;
			body.EnableImpactDamage = false;
			body.CollisionEventsEnabled = true;
			body.LinearDamping = 0;
			body.AngularDamping = 0;
			if ( Scene.PhysicsWorld.Gravity.z < 0 ) body.GravityScale = -800 / Scene.PhysicsWorld.Gravity.z;
			body.Velocity = velocity;
			body.AngularVelocity = new Vector3( 300 ) * (System.MathF.PI / 180);
			go.AddComponent<PhysicsFilter>().Body = attacker;
		}
		go.Enabled = true;
		if ( Networking.IsActive ) go.NetworkSpawn();
	}

}

[Hide]
public sealed class LauncherProjectile : Component, Component.ICollisionListener
{
	internal GameObject Attacker;
	internal Launcher Launcher;
	internal bool Grenade;
	internal float BlastDamage;
	internal float Speed = 1000, Lifetime = 5;
	internal string ExplosionSound, ExplosionSprite, BounceSound;
	private TimeSince age = 0;
	private bool exploded;


	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || exploded ) return;
		if ( Grenade )
		{
			if ( age >= 2.5f ) Explode( WorldPosition );
			return;
		}
		if ( age >= Lifetime ) { GameObject.Destroy(); return; }
		var trace = Scene.Trace.Ray( WorldPosition, WorldPosition + WorldRotation.Forward * (Speed * Time.Delta) )
			.WithoutTags( "projectile", "trigger" ).UseHitboxes();
		if ( Attacker.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( Attacker );
		var hit = trace.Run();
		WorldPosition = hit.EndPosition;
		if ( !hit.Hit && !hit.StartedSolid ) return;
		var target = hit.GameObject?.GetComponentInParent<IDamageable>();
		var position = WorldPosition - WorldRotation.Forward * 0.5f;
		if ( target is Component actor )
		{
			float damage = Game.Random.Float( 100, 120 );
			Blast.PushPlayer( actor.GetComponent<PlayerController>(), position, DamageRules.FromAttacker( damage, Attacker ) );
			target.OnDamage( new DamageInfo( damage, Attacker.IsValid() ? Attacker : GameObject,
				Launcher.IsValid() ? Launcher.GameObject : GameObject ) { Origin = position, Position = hit.HitPosition, Tags = ["explosion"] } );
		}
		Explode( position, target );
	}

	void ICollisionListener.OnCollisionStart( Collision hit )
	{
		if ( !Networking.IsHost || !Grenade || exploded ) return;
		if ( hit.Other.GameObject.GetComponentInParent<IDamageable>() is { Health: > 0 } )
			Explode( WorldPosition );
		else if ( BounceSound is not null && hit.Contact.Speed.LengthSquared > 1 )
			MapAudio.Play( BounceSound, WorldPosition );
	}

	private void Explode( Vector3 position, IDamageable ignore = null )
	{
		exploded = true;
		Blast.Damage( Launcher.IsValid() ? Launcher : this, Attacker.IsValid() ? Attacker : GameObject, position, BlastDamage, ignore );
		var effectOrigin = Grenade ? position : WorldPosition - WorldRotation.Forward * 8;
		if ( ExplosionSound is not null ) MapAudio.Play( ExplosionSound, effectOrigin );
		if ( ExplosionSprite is not null ) Blast.Show( ExplosionSprite, effectOrigin );
		GameObject.Destroy();
	}
}
