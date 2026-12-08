using Sandbox.Animation;

namespace Quake;

public sealed class Knight : Monster
{
	public enum Activity { Stand, Run, Attack, Charge, Pain, LongPain }
	[Sync( SyncFlags.FromHost )] public Activity Action { get; private set; }
	[Property] public Graph Attack { get; set; }
	[Property] public Graph Charge { get; set; }
	[Property] public Graph Pain { get; set; }
	[Property] public Graph LongPain { get; set; }
	[Property] public string SwordSound { get; set; }
	[Property] public string SwordSound2 { get; set; }
	[Property] public string PainSound { get; set; }
	protected override float GibThreshold => -40;

	private GameObject enemy;
	private TimeUntil finish, nextPain;
	private TimeSince attackTime;
	private int nextFrame;

	internal void Swing()
	{
		if ( !Networking.IsHost || finish > 0 || !Senses.IsValid() ) return;
		enemy = Senses.FindBestTarget();
		if ( !enemy.IsValid() ) return;
		bool charge = WorldPosition.DistanceSquared( enemy.WorldPosition ) >= 80 * 80;
		Action = charge ? Activity.Charge : Activity.Attack;
		nextFrame = charge ? 4 : 5;
		finish = charge ? 1.1f : 1f;
		attackTime = 0;
		Movement?.MoveTo( enemy.WorldPosition, 35, charge ? 140 : 40, enemy );
		PlayVoice( charge && Game.Random.Float() < 0.5f ? SwordSound2 : SwordSound );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Networking.IsHost && Health > 0 )
		{
			if ( enemy.IsValid() )
			{
				int last = Action == Activity.Charge ? 8 : 7;
				while ( nextFrame <= last && attackTime >= nextFrame * 0.1f )
				{
					nextFrame++;
					if ( !enemy.IsValid() || WorldPosition.DistanceSquared( enemy.WorldPosition ) > 60 * 60 ) continue;
					if ( Action == Activity.Charge && Scene.Trace.Ray( EyePosition, enemy.WorldPosition + Vector3.Up * 24 )
						.IgnoreGameObjectHierarchy( GameObject ).IgnoreGameObjectHierarchy( enemy ).WithoutTags( "trigger" ).Run().Hit ) continue;
					float damage = (Game.Random.Float() + Game.Random.Float() + Game.Random.Float()) * 3;
					enemy.GetComponentInParent<IDamageable>()?.OnDamage( new DamageInfo( damage, GameObject, GameObject )
						{ Position = enemy.WorldPosition, Origin = WorldPosition, Tags = ["melee"] } );
				}
			}
			if ( finish <= 0 )
			{
				enemy = null;
				Action = IsTravelling ? Activity.Run : Activity.Stand;
			}
		}
		if ( !Renderer.IsValid() ) return;
		var graph = Action switch { Activity.Run => TravelGraph, Activity.Attack => Attack, Activity.Charge => Charge,
			Activity.Pain => Pain, Activity.LongPain => LongPain, _ => Idle };
		if ( Renderer.Animation.Graph != graph ) Renderer.Animation.Graph = graph;
	}

	protected override void OnDamaged( IDamageable.DamageEvent hit )
	{
		base.OnDamaged( hit );
		if ( Health <= 0 || hit.AcceptedDamage <= 0 || nextPain > 0 ) return;
		enemy = null;
		Action = Game.Random.Float() < 0.85f ? Activity.Pain : Activity.LongPain;
		finish = Action == Activity.Pain ? 0.3f : 1.1f;
		nextPain = 1;
		PlayVoice( PainSound );
	}
}

public sealed class KnightSword : BaseCombatWeapon
{
	public override void PrimaryAttack() => (Holder as Knight)?.Swing();
}
