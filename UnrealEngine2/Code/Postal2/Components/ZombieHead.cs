using Sandbox;

namespace UnrealEngine2.Postal2.Npcs;

public sealed partial class MountedPawn
{
	[Property] public bool SurvivesMacheteHits { get; set; }
	[Property] public ModelRenderer ZombieFace { get; set; }
	[Property] public GameObject ZombieNeck { get; set; }
	[Property] public float HeadRadius { get; set; }
	[Property] public ZombieHead.DissolveSettings HeadDissolve { get; set; }
	[Property] public string HeadFetchAnimalClass { get; set; }
	[Property] public float HeadMass { get; set; }
	[Property] public float HeadLaunchSpeed { get; set; }
	[Sync( SyncFlags.FromHost ), Change( nameof( UpdateZombieFace ) )] bool HeadSevered { get; set; }

	void UpdateZombieFace( bool before, bool severed )
	{
		if ( ZombieFace.IsValid() ) ZombieFace.GameObject.Enabled = !severed;
	}

	static bool IsMacheteHit( DamageInfo hit ) => hit.Weapon.IsValid()
		&& (hit.Weapon.GetComponent<Weapons.Machete>() is not null || hit.Weapon.GetComponent<Weapons.ThrownMachete>() is not null);

	bool TrySeverZombieHead( DamageInfo hit )
	{
		if ( !Networking.IsHost || HeadSevered || !ZombieFace.IsValid() || !ZombieNeck.IsValid() ) return false;
		if ( hit.Position.z <= ZombieNeck.WorldPosition.z - 10 * Units.InchesPerUnit ) return false;

		var head = new GameObject( false, "Zombie head" ) { NetworkMode = NetworkMode.Object, WorldTransform = ZombieFace.WorldTransform };
		var visual = ZombieFace.GameObject.Clone( global::Transform.Zero, head );
		head.AddComponent<SphereCollider>().Radius = HeadRadius / head.WorldScale.x;
		var body = head.AddComponent<Rigidbody>();
		body.MassOverride = HeadMass;
		var detached = head.AddComponent<ZombieHead>();
		detached.Zombie = this;
		detached.Visual = visual;
		detached.FetchAnimalClass = HeadFetchAnimalClass;
		detached.Dissolve = HeadDissolve;
		head.Enabled = true;
		body.Velocity = (Vector3.Up + Vector3.Random.Normal * 0.05f) * HeadLaunchSpeed;
		head.NetworkSpawn( true, null );
		HeadSevered = true;
		return true;
	}
}

public sealed class ZombieHead : Component, Component.IDamageable
{
	internal string FetchAnimalClass { get; set; }
	GameObject fetchPartner;
	internal MountedPawn Zombie { get; set; }
	[RequireComponent] public DeadBodyMarker BodyMarker { get; set; }
	public record struct DissolveSettings( float Delay, float Duration, float Rate, float MinScale, string Effect, string Sound );
	[Property] public DissolveSettings Dissolve { get; set; }
	[Property] public GameObject Visual { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Dissolving { get; private set; }
	[Sync( SyncFlags.FromHost )] TimeUntil expires { get; set; }
	TimeSince severed = 0;
	TimeUntil undisturbed;
	GameObject puddle;
	GameObject lastAttacker;
	SoundHandle boil;
	bool presented;

	protected override void OnStart() => undisturbed = Dissolve.Delay;

	protected override void OnUpdate()
	{
		if ( Networking.IsHost && fetchPartner.IsValid() && !Dissolving && GameObject.Parent == Scene && HasSettled() )
		{
			MountedPawn.CallDogs( this, FetchAnimalClass, fetchPartner );
			fetchPartner = null;
		}
		if ( !Dissolving )
		{
			if ( !Networking.IsHost || Dissolve.Duration <= 0 || undisturbed > 0 || GameObject.Parent != Scene ) return;
			expires = Dissolve.Duration;
			Dissolving = true;
		}
		if ( Networking.IsHost && expires <= 0 ) { DestroyHead( lastAttacker ); return; }
		if ( Application.IsDedicatedServer ) return;

		Visual.LocalScale = Vector3.One * System.MathF.Max( Dissolve.MinScale, 1 - (Dissolve.Duration - expires).Clamp( 0, Dissolve.Duration ) * Dissolve.Rate );
		if ( presented ) return;
		presented = true;
		if ( Dissolve.Sound is { } path && SoundFile.Load( path ) is { } sound )
		{
			boil = Sound.PlayFile( sound, pitch: 0.75f );
			if ( boil.IsValid() ) boil.Position = WorldPosition;
		}
		if ( Dissolve.Effect is { } effect && GameObject.GetPrefab( effect ) is { } prefab )
		{
			var radius = GetComponent<SphereCollider>().Radius * WorldScale.x;
			var start = WorldPosition + Vector3.Down * radius * 0.5f;
			var ground = Scene.Trace.Ray( start, start + Vector3.Down * radius * 2 ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger" ).Run();
			var point = ground.Hit && ground.Body?.BodyType == PhysicsBodyType.Static ? ground.HitPosition : start;
			puddle = prefab.Clone( point );
		}
	}

	protected override void OnDestroy()
	{
		boil?.Stop();
		if ( puddle.IsValid() ) puddle.Destroy();
	}

	bool HasSettled()
	{
		const float stopSpeed = 50 * Units.InchesPerUnit;
		if ( GetComponent<Rigidbody>().Velocity.LengthSquared >= stopSpeed * stopSpeed ) return false;
		var radius = GetComponent<SphereCollider>().Radius * WorldScale.x;
		var floor = Scene.Trace.Ray( WorldPosition, WorldPosition + Vector3.Down * (radius + 1) )
			.IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger" ).Run();
		return floor.Hit && floor.Normal.z > 0.7f && !floor.GameObject.GetComponentInParent<MountedPawn>().IsValid();
	}

	internal void SetCarried( bool carried )
	{
		GetComponent<Rigidbody>( true ).Enabled = !carried;
		GetComponent<SphereCollider>( true ).Enabled = !carried;
		fetchPartner = null;
		undisturbed = Dissolve.Delay;
	}

	void IDamageable.OnDamage( in DamageInfo hit )
	{
		if ( !Networking.IsHost || GameObject.IsDestroyed || Dissolving || hit.Damage <= 0 || (Zombie.IsValid() && hit.Attacker == Zombie.GameObject) ) return;
		undisturbed = Dissolve.Delay;
		lastAttacker = hit.Attacker;
		BodyMarker.Kicker = hit.Attacker;
		if ( (hit.Tags.Has( "blunt" ) || hit.Tags.Has( "kick" )) && hit.Attacker.IsValid() && hit.Attacker.GetComponent<PlayerController>().IsValid() )
			fetchPartner = hit.Attacker;
		if ( hit.Tags.Has( "bullet" ) || hit.Tags.Has( "buckshot" ) || hit.Tags.Has( "blast" ) || hit.Tags.Has( "explosion" )
			|| hit.Tags.Has( "crush" ) || hit.Tags.Has( "chainsaw" ) || (hit.Tags.Has( "sever" ) && severed > 2) )
			DestroyHead( hit.Attacker );
	}

	internal void DestroyHead( GameObject attacker )
	{
		if ( Zombie.IsValid() && Zombie.Health > 0 )
			((IDamageable)Zombie).OnDamage( new DamageInfo( Zombie.Health, attacker, GameObject ) { Position = Zombie.WorldPosition } );
		GameObject.Destroy();
	}
}
