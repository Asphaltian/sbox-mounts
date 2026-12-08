using Sandbox.Animation;

namespace Quake;

public sealed class DeathKnight : Monster
{
	public enum Activity { Stand, Run, Slice, Smash, Sweeps, Charge, Volley, Pain }
	[Sync( SyncFlags.FromHost )] public Activity Action { get; private set; }
	[Property] public Graph Slice { get; set; }
	[Property] public Graph Smash { get; set; }
	[Property] public Graph Sweeps { get; set; }
	[Property] public Graph Charge { get; set; }
	[Property] public Graph Volley { get; set; }
	[Property] public Graph Pain { get; set; }
	[Property] public Model Spike { get; set; }
	[Property] public string SlashSound { get; set; }
	[Property] public string ShotSound { get; set; }
	[Property] public string ImpactSound { get; set; }
	[Property] public string PainSound { get; set; }
	protected override float GibThreshold => -40;
	private GameObject enemy;
	private TimeSince elapsed;
	private TimeUntil finish, nextCharge, nextPain;
	private int nextFrame, combo;

	internal void BeginAttack()
	{
		if ( !Networking.IsHost || finish > 0 || !Senses.IsValid() ) return;
		enemy = Senses.FindBestTarget();
		if ( !enemy.IsValid() ) return;
		var delta = enemy.WorldPosition - WorldPosition;
		if ( delta.LengthSquared < 80 * 80 )
		{
			Action = Activity.Slice + combo;
			combo = (combo + 1) % 3;
			PlayVoice( SlashSound );
		}
		else if ( nextCharge <= 0 && System.MathF.Abs( delta.z ) <= 20 )
		{
			Action = Activity.Charge;
			nextCharge = 2;
		}
		else Action = Activity.Volley;

		if ( Action != Activity.Volley ) Movement?.MoveTo( enemy.WorldPosition, 30, 190, enemy );
		finish = Action switch { Activity.Slice => 1f, Activity.Sweeps => 2.2f, Activity.Charge => 1.6f, _ => 1.1f };
		elapsed = 0;
		nextFrame = 1;
	}

	internal static bool Strikes( Activity action, int frame ) => action switch
	{
		Activity.Slice or Activity.Smash => frame is >= 5 and <= 9,
		Activity.Sweeps => frame is >= 4 and <= 6 or >= 10 and <= 12 or >= 17 and <= 19,
		Activity.Charge => frame is >= 6 and <= 11,
		_ => false
	};

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Networking.IsHost && Health > 0 )
		{
			while ( enemy.IsValid() && nextFrame <= 22 && elapsed >= (nextFrame - 1) * 0.1f )
			{
				int frame = nextFrame++;
				if ( Action == Activity.Volley && frame is >= 6 and <= 11 ) Shoot( frame - 8 );
				else if ( Strikes( Action, frame ) && WorldPosition.DistanceSquared( enemy.WorldPosition ) <= 60 * 60 )
					Hit( enemy, (Game.Random.Float() + Game.Random.Float() + Game.Random.Float()) * 3 );
			}
			if ( finish <= 0 )
			{
				enemy = null;
				Action = IsTravelling ? Activity.Run : Activity.Stand;
			}
		}
		if ( !Renderer.IsValid() ) return;
		var graph = Action switch { Activity.Run => TravelGraph, Activity.Slice => Slice, Activity.Smash => Smash, Activity.Sweeps => Sweeps,
			Activity.Charge => Charge, Activity.Volley => Volley, Activity.Pain => Pain, _ => Idle };
		if ( Renderer.Animation.Graph != graph ) Renderer.Animation.Graph = graph;
	}

	private void Shoot( int offset )
	{
		var aim = Rotation.FromYaw( 6 * offset ) * (enemy.WorldPosition - WorldPosition).Normal;
		var start = WorldPosition + Vector3.Up * 32 + aim.WithZ( -aim.z ) * 20;
		var velocity = aim.WithZ( aim.z + Game.Random.Float( -0.05f, 0.05f ) ) * 300;
		if ( velocity.IsNearlyZero() ) return;
		PlayVoice( ShotSound );
		Nail.Launch( GameObject, GameObject, Spike, new Transform( start, Rotation.LookAt( velocity ) ), 9, velocity.Length, 6, ImpactSound );
	}

	protected override void OnDamaged( IDamageable.DamageEvent hit )
	{
		base.OnDamaged( hit );
		if ( Health <= 0 || hit.AcceptedDamage <= 0 || nextPain > 0 ) return;
		PlayVoice( PainSound );
		if ( nextPain >= -5 && Game.Random.Float( 0, 30 ) > hit.AcceptedDamage ) return;
		enemy = null;
		Action = Activity.Pain;
		finish = 0.5f;
		nextPain = 1;
	}
}

public sealed class DeathKnightSword : BaseCombatWeapon
{
	public override void PrimaryAttack() => (Holder as DeathKnight)?.BeginAttack();
}
