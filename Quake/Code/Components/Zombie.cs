using Sandbox.Animation;

namespace Quake;

public sealed class Zombie : Monster
{
	public enum Activity { Stand, Run, ThrowA, ThrowB, ThrowC, PainA, PainB, PainC, PainD, Fall, Down, Rise }
	[Property] public Graph[] Throws { get; set; }
	[Property] public Graph[] Flinches { get; set; }
	[Property] public Graph Fall { get; set; }
	[Property] public string PainSound { get; set; }
	[Property] public string PainSound2 { get; set; }
	[Property] public string FallSound { get; set; }
	[Property] public string RiseSound { get; set; }
	[Sync( SyncFlags.FromHost )] public Activity Action { get; private set; }
	[Sync( SyncFlags.FromHost )] public TimeSince ActionTime { get; private set; }
	protected override float GibThreshold => float.PositiveInfinity;

	private GameObject enemy;
	private TimeUntil finish, painWindow;
	private bool playedFall;

	internal void BeginThrow()
	{
		if ( !Networking.IsHost || Action is not (Activity.Stand or Activity.Run) || !Senses.IsValid() ) return;
		enemy = Senses.FindBestTarget();
		if ( !enemy.IsValid() ) return;
		float roll = Game.Random.Float();
		Begin( roll < 0.3f ? Activity.ThrowA : roll < 0.6f ? Activity.ThrowB : Activity.ThrowC );
		finish = Action switch { Activity.ThrowA => 1.3f, Activity.ThrowB => 1.4f, _ => 1.2f };
	}

	private void Begin( Activity activity )
	{
		Action = activity;
		ActionTime = 0;
		playedFall = false;
	}

	protected override void OnDamaged( IDamageable.DamageEvent hit )
	{
		base.OnDamaged( hit );
		if ( Health <= 0 || hit.AcceptedDamage <= 0 ) return;
		Health = MaxHealth;
		if ( hit.AcceptedDamage < 9 || Action >= Activity.Fall ) return;
		if ( hit.AcceptedDamage < 25 && Action is >= Activity.PainA and <= Activity.PainD )
		{
			painWindow = 3;
			return;
		}
		enemy = null;
		if ( hit.AcceptedDamage >= 25 || painWindow > 0 )
		{
			Begin( Activity.Fall );
			finish = 1;
		}
		else
		{
			Begin( Activity.PainA + Game.Random.Int( 0, 3 ) );
			finish = Action switch { Activity.PainA => 1.2f, Activity.PainB => 2.8f, Activity.PainC => 1.8f, _ => 1.3f };
		}
		PlayVoice( Action is Activity.PainB or Activity.PainC ? PainSound2 : PainSound );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Networking.IsHost && Health > 0 ) UpdateAction();
		if ( !Renderer.IsValid() ) return;
		var graph = Action switch { Activity.Run => TravelGraph, >= Activity.Fall => Fall,
			>= Activity.PainA => Flinches?.ElementAtOrDefault( (int)Action - (int)Activity.PainA ),
			>= Activity.ThrowA => Throws?.ElementAtOrDefault( (int)Action - (int)Activity.ThrowA ), _ => Idle };
		if ( Renderer.Animation.Graph != graph ) Renderer.Animation.Graph = graph;
		if ( Action >= Activity.Fall )
		{
			float frame = Action switch { Activity.Down => 10, Activity.Rise => 11 + ActionTime * 10, _ => ActionTime * 10 };
			Renderer.Animation.Parameters.TrySet( "frame", System.Math.Clamp( frame, 0, 29 ) );
		}
	}

	private void UpdateAction()
	{
		if ( Action >= Activity.Fall ) Movement?.Stop();
		if ( Action is Activity.PainB or Activity.Fall && !playedFall && ActionTime >= (Action == Activity.Fall ? 0.9f : 0.8f) )
		{
			playedFall = true;
			PlayVoice( FallSound );
		}
		if ( Action is >= Activity.ThrowA and <= Activity.ThrowC && enemy.IsValid() && finish <= 0.1f )
		{
			if ( Weapon is FleshThrow hand ) hand.Release( this, enemy, (int)Action - (int)Activity.ThrowA );
			enemy = null;
		}
		if ( finish > 0 ) return;
		if ( Action == Activity.Fall )
		{
			SetHeight( 8 );
			Begin( Activity.Down );
			finish = 5.1f;
		}
		else if ( Action == Activity.Down )
		{
			var bounds = new BBox( new Vector3( -16, -16, 1 ), new Vector3( 16, 16, 64 ) );
			if ( Scene.Trace.Box( bounds, WorldPosition, WorldPosition ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger" ).Run().StartedSolid )
			{
				finish = 5.1f;
				return;
			}
			SetHeight( 64 );
			PlayVoice( RiseSound );
			Begin( Activity.Rise );
			finish = 1.9f;
		}
		else Action = IsTravelling ? Activity.Run : Activity.Stand;
	}

	private void SetHeight( float height )
	{
		if ( GetComponent<BoxCollider>() is not { } hull ) return;
		hull.Center = Vector3.Up * (height * 0.5f);
		hull.Scale = hull.Scale.WithZ( height );
	}
}
