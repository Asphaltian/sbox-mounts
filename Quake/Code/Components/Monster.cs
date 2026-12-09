using Sandbox.Animation;
using Sandbox.Npcs;
using Sandbox.Npcs.Schedules;
using Sandbox.Npcs.Layers;
using Sandbox.Npcs.Tasks;

namespace Quake;

public abstract class Monster : BaseCombatNpc
{
	[Property] public Graph Idle { get; set; }
	[Property] public Graph Walk { get; set; }
	[Sync( SyncFlags.FromHost )] private bool Patrolling { get; set; }
	protected bool IsTravelling => Patrolling || Movement?.IsMoving == true;
	protected Graph TravelGraph => Patrolling ? Walk ?? Run : Run;
	[Property] public Graph Run { get; set; }
	[Property] public Graph Death { get; set; }
	[Property] public Graph DeathC { get; set; }
	[Property] public string Backpack { get; set; }
	[Property] public string DeathReplacement { get; set; }
	[Property] public string[] Gibs { get; set; }
	[Property] public string DeathSound { get; set; }
	[Property] public string GibSound { get; set; }
	[Property] public Doo OnKilled { get; set; }
	[Property] public Mods.Mg3.HealthRelay[] HealthRelays { get; set; }
	[Property] public LevelTransition Level { get; set; }
	protected abstract float GibThreshold { get; }
	public override Relationship GetRelationship( GameObject other )
	{
		var relationship = base.GetRelationship( other );
		if ( relationship.Disposition == Disposition.Hostile && other.GetComponent<RingOfShadows>() is { Effective: true }
			&& !(ActiveSchedule is Sandbox.Npcs.Schedules.CombatEngageSchedule fight && fight.Target == other) )
			return new( Disposition.Neutral );
		return relationship;
	}

	[Property] public Vector3[] Patrol { get; set; }
	[Property] public int LoopTo { get; set; } = -1;
	private int patrolIndex;
	private GameObject awakenedBy;

	private sealed class FollowRoute : BaseSchedule
	{
		protected override void OnStart()
		{
			var monster = (Monster)Npc;
			if ( monster.Movement is NavigationLayer nav )
			{
				previousMode = nav.MovementMode;
				nav.MovementMode = NavigationLayer.MovementModes.Kinematic;
			}
			var corner = monster.Patrol[monster.patrolIndex];
			var destination = corner;
			if ( monster.Movement is FlyingLayer flyer )
				destination.z -= flyer.HoverHeight + (monster.Renderer.IsValid() ? monster.Renderer.LocalPosition.z : 0);
			AddTask( new WalkToCorner( monster, corner, destination ) { Speed = monster.Movement.WalkSpeed } );
		}

		private NavigationLayer.MovementModes previousMode;

		protected override void OnEnd()
		{
			((Monster)Npc).Patrolling = false;
			if ( Npc.Movement is NavigationLayer nav ) nav.MovementMode = previousMode;
		}
	}

	private sealed class WalkToCorner( Monster monster, Vector3 point, Vector3 destination ) : MoveToTask( destination, 16 )
	{
		private readonly NavMeshAgent agent = monster.GetComponent<NavMeshAgent>();
		private readonly BoxCollider hull = monster.GetComponent<BoxCollider>();
		private readonly BBox corner = BBox.FromPositionAndSize( point, 16 );

		protected override TaskResult OnUpdate()
		{
			var velocity = agent.IsValid() ? agent.Velocity.WithZ( 0 ) : Vector3.Zero;
			monster.Patrolling = monster.Movement.IsMoving || velocity.LengthSquared > 1;
			if ( !monster.Movement.IsMoving && velocity.LengthSquared > 1 )
				monster.WorldRotation = Rotation.Slerp( monster.WorldRotation, Rotation.LookAt( velocity.Normal ), monster.Movement.TurnSpeed * Time.Delta );
			// A path_corner fires when the monster hull touches its 16-unit trigger.
			var result = hull.IsValid() && hull.GetWorldBounds().Overlaps( corner ) ? TaskResult.Success : base.OnUpdate();
			if ( result == TaskResult.Success )
				monster.patrolIndex = monster.patrolIndex + 1 < monster.Patrol.Length ? monster.patrolIndex + 1 : monster.LoopTo;
			return result;
		}
	}

	public void Wake( GameObject user )
	{
		if ( !Networking.IsHost || Health <= 0 || ActiveSchedule is CombatEngageSchedule || awakenedBy.IsValid() ) return;
		if ( !user.IsValid() || user.GetComponentInParent<PlayerController>() is not { } player
			|| GetDisposition( player.GameObject ) != Disposition.Hostile
			|| player.GetComponent<RingOfShadows>() is { Effective: true } ) return;
		awakenedBy = player.GameObject;
		EndCurrentSchedule();
	}

	protected override BaseSchedule SelectSchedule()
	{
		var target = awakenedBy;
		awakenedBy = null;
		if ( target.IsValid() && Weapon.IsValid() && Weapon.IsActive && Weapon.Holder == this )
		{
			var fight = GetSchedule<CombatEngageSchedule>();
			fight.Target = target;
			fight.Weapon = Weapon;
			if ( Movement.IsValid() ) fight.EngageSpeed = Movement.RunSpeed;
			return fight;
		}
		var schedule = base.SelectSchedule();
		if ( schedule is CombatIdleSchedule idle && Patrol is { Length: > 0 } )
		{
			if ( patrolIndex >= 0 ) return GetSchedule<FollowRoute>();
			idle.Post = Patrol[^1];
		}
		return schedule;
	}

	[Property] public string MapTarget { get; set; }
	private float healthBeforeHit;
	private float deathHealth;

	protected override void OnDamaging( IDamageable.DamageEvent hit )
	{
		base.OnDamaging( hit );
		healthBeforeHit = Health;
	}

	protected TimeUntil NextPain { get; set; }

	protected virtual void OnPain( float damage ) { }

	protected sealed override void OnDamaged( IDamageable.DamageEvent hit )
	{
		base.OnDamaged( hit );
		deathHealth = healthBeforeHit - hit.AcceptedDamage;
		if ( Networking.IsHost && hit.AcceptedDamage > 0 && HealthRelays is not null )
			foreach ( var relay in HealthRelays )
				if ( relay.IsValid() ) relay.Check( healthBeforeHit, MaxHealth, hit.Instigator );
		if ( Health <= 0 || hit.AcceptedDamage <= 0 ) return;
		OnPain( hit.AcceptedDamage );
		if ( Level.IsValid() && Level.Skill == Skill.Nightmare ) NextPain = 5;
	}

	protected override void OnDeath( IDamageable.DeathEvent death )
	{
		if ( Networking.IsHost )
		{
			if ( DeathReplacement is not null && PrefabFile.Load( DeathReplacement ) is { } prefab )
			{
				var actor = GameObject.Clone( prefab, WorldTransform );
				var successor = actor.GetComponent<Monster>();
				successor.Level = Level;
				successor.OnKilled = OnKilled;
				if ( successor is Zombie && successor.Weapon.IsValid() ) successor.Weapon.Npc = successor.Weapon.Npc with { MaxRange = 100 };
				if ( Networking.IsActive ) actor.NetworkSpawn();
			}
			else if ( Level.IsValid() ) Level.MonsterKilled();
		}
		RunDoo( OnKilled );
		base.OnDeath( death );
	}

	protected override GameObject CreateRagdoll()
	{
		if ( !Renderer.IsValid() ) return null;
		if ( DeathReplacement is not null || deathHealth < GibThreshold )
		{
			PlayVoice( GibSound );
			return ThrowGibs();
		}
		PlayVoice( DeathSound );
		var corpse = new GameObject( true, $"{DisplayName} corpse" ) { WorldTransform = Renderer.WorldTransform };
		var remains = corpse.AddComponent<MonsterCorpse>();
		remains.Health = deathHealth;
		remains.MapTarget = MapTarget;
		remains.Head = Gibs?.FirstOrDefault();
		var skin = corpse.AddComponent<SkinnedModelRenderer>();
		skin.Model = Renderer.Model;
		skin.UseAnimGraph = true;
		skin.Animation.Graph = Game.Random.Float() < 0.5f ? Death : DeathC;
		ConfigureCorpse( corpse );
		if ( Networking.IsActive ) corpse.NetworkSpawn();
		if ( Backpack is not null ) _ = DropBackpack( corpse, Backpack, WorldPosition );
		return corpse;
	}

	protected virtual void ConfigureCorpse( GameObject corpse ) { }

	internal void Hit( GameObject victim, float damage ) =>
		victim.GetComponentInParent<IDamageable>()?.OnDamage( new DamageInfo( damage, GameObject, GameObject )
			{ Origin = WorldPosition, Position = victim.WorldPosition, Tags = ["melee"] } );

	protected void PlayVoice( string path )
	{
		if ( path is not null ) MapAudio.Play( path, WorldPosition );
	}

	private static async Task DropBackpack( GameObject corpse, string path, Vector3 feet )
	{
		await GameTask.DelaySeconds( 0.2f );
		if ( !corpse.IsValid() || path is null || PrefabFile.Load( path ) is not { } prefab ) return;
		var pack = GameObject.Clone( prefab, new Transform( feet ) );
		pack.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 120;
		if ( pack.GetComponent<Rigidbody>() is { } body )
			body.Velocity = new Vector3( Game.Random.Float( -100, 100 ), Game.Random.Float( -100, 100 ), 300 );
		if ( Networking.IsActive ) pack.NetworkSpawn();
	}

	private GameObject ThrowGibs()
	{
		GameObject head = null;
		foreach ( var path in Gibs ?? [] )
		{
			if ( path is null || Model.Load( path ) is not { IsError: false } model ) continue;
			var part = Gib.Throw( model, Renderer.WorldTransform, deathHealth, NetworkMode.Object );
			if ( head.IsValid() ) part.AddComponent<TemporaryEffect>().DestroyAfterSeconds = Game.Random.Float( 10, 20 );
			head ??= part;
			if ( Networking.IsActive ) part.NetworkSpawn();
		}
		return head;
	}
}
