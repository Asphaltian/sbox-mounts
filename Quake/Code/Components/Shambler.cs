using Sandbox.Animation;

namespace Quake;

public sealed class Shambler : Monster
{
	public enum Activity { Stand, Run, Smash, Left, Right, Lightning, Pain }
	[Sync( SyncFlags.FromHost )] public Activity Action { get; private set; }
	[Property] public bool Nightmare { get; set; }
	[Property] public Graph Smash { get; set; }
	[Property] public Graph Left { get; set; }
	[Property] public Graph Right { get; set; }
	[Property] public Graph Magic { get; set; }
	[Property] public Graph Pain { get; set; }
	[Property] public string SwingSound { get; set; }
	[Property] public string LeftSound { get; set; }
	[Property] public string ContactSound { get; set; }
	[Property] public string ChargeSound { get; set; }
	[Property] public string DischargeSound { get; set; }
	[Property] public string PainSound { get; set; }
	protected override float GibThreshold => -60;
	private GameObject enemy;
	[Sync( SyncFlags.FromHost )] public TimeSince AttackTime { get; private set; }
	[Property] public SkinnedModelRenderer Charge { get; set; }
	private TimeUntil finish, nextPain;
	private int hits;

	internal void BeginAttack()
	{
		if ( !Networking.IsHost || finish > 0 || !Senses.IsValid() ) return;
		enemy = Senses.FindBestTarget();
		if ( !enemy.IsValid() ) return;
		var chance = Game.Random.Float();
		var action = WorldPosition.DistanceSquared( enemy.WorldPosition ) >= 100 * 100 ? Activity.Lightning
			: Health == MaxHealth || chance > 0.6f ? Activity.Smash : chance > 0.3f ? Activity.Right : Activity.Left;
		Attack( action );
	}

	private void Attack( Activity action )
	{
		Action = action;
		AttackTime = 0;
		hits = 0;
		finish = action is Activity.Left or Activity.Right ? 0.9f : 1.2f;
		PlayVoice( action switch { Activity.Lightning => ChargeSound, Activity.Left => LeftSound, _ => SwingSound } );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Networking.IsHost && Health > 0 ) Advance();
		if ( !Renderer.IsValid() ) return;
		var graph = Action switch { Activity.Run => TravelGraph, Activity.Smash => Smash, Activity.Left => Left,
			Activity.Right => Right, Activity.Lightning => Magic, Activity.Pain => Pain, _ => Idle };
		if ( Renderer.Animation.Graph != graph ) Renderer.Animation.Graph = graph;
		int tick = System.Math.Clamp( (int)(AttackTime * 10), 0, 11 );
		if ( Action == Activity.Lightning )
			Renderer.Animation.Parameters.TrySet( "frame", (float)MagicFrame( tick ) );
		if ( Charge.IsValid() )
		{
			Charge.Enabled = Action == Activity.Lightning && tick is >= 2 and <= 6;
			if ( Charge.Enabled ) Charge.Animation.Parameters.TrySet( "frame", (float)System.Math.Max( 0, tick - 4 ) );
		}
	}

	internal static int MagicFrame( int tick ) => tick switch { 3 or 4 => 2, >= 5 and <= 7 => tick - 2, _ => tick };

	private void Advance()
	{
		if ( enemy.IsValid() )
		{
			if ( Action == Activity.Lightning )
			{
				while ( hits < (Nightmare ? 4 : 3) && AttackTime >= (7 + hits) * 0.1f )
				{
					if ( hits++ == 0 ) PlayVoice( DischargeSound );
					if ( Weapon is ShamblerAttack attack ) attack.Pulse( WorldPosition, enemy.WorldPosition );
				}
			}
			else if ( hits == 0 && AttackTime >= (Action == Activity.Smash ? 0.9f : 0.6f) )
			{
				hits++;
				if ( WorldPosition.DistanceSquared( enemy.WorldPosition ) <= 100 * 100 )
				{
					Hit( enemy, (Game.Random.Float() + Game.Random.Float() + Game.Random.Float()) * (Action == Activity.Smash ? 40 : 20) );
					PlayVoice( ContactSound );
				}
			}
		}
		if ( finish > 0 ) return;
		if ( enemy.IsValid() && Action is (Activity.Left or Activity.Right) && Game.Random.Float() < 0.5f )
		{
			Attack( Action == Activity.Left ? Activity.Right : Activity.Left );
			return;
		}
		enemy = null;
		Action = IsTravelling ? Activity.Run : Activity.Stand;
	}

	protected override void OnDamaged( IDamageable.DamageEvent hit )
	{
		base.OnDamaged( hit );
		if ( Health <= 0 || hit.AcceptedDamage <= 0 ) return;
		PlayVoice( PainSound );
		if ( nextPain > 0 || Game.Random.Float( 0, 400 ) > hit.AcceptedDamage ) return;
		enemy = null;
		Action = Activity.Pain;
		finish = 0.6f;
		nextPain = 2;
	}
}

public sealed class ShamblerAttack : LightningWeapon
{
	public override void PrimaryAttack() => (Holder as Shambler)?.BeginAttack();

	internal void Pulse( Vector3 feet, Vector3 target )
	{
		var start = feet + Vector3.Up * 64;
		var direction = (target + Vector3.Up * 40 - start).Normal;
		Strike( start, feet + Vector3.Up * 24 + direction * 600, start, Vector3.Zero, 10 );
	}
}
