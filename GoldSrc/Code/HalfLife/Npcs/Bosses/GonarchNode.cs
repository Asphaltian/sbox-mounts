using GoldSrc.Bsp;
using GoldSrc.Maps;
using Sandbox.Npcs.Layers;

namespace GoldSrc.HalfLife;

public sealed class GonarchNode : MapEntity
{
	[Property] public float Radius { get; set; }
	[Property] public float StageHealth { get; set; }
	[Property] public float Delay { get; set; }
	[Property] public bool Run { get; set; }
	[Property] public bool Wait { get; set; }
	[Property] public string BeforeMove { get; set; }
	[Property] public string OnArrival { get; set; }
	[Property] public string ReachTarget { get; set; }

	internal static GonarchNode Create( Entity entity )
	{
		var node = MapBuilder.CreatePoint( entity ).AddComponent<GonarchNode>();
		node.Radius = entity.GetFloat( "radius" );
		node.StageHealth = entity.GetFloat( "health" );
		node.Delay = entity.GetFloat( "reachdelay" );
		node.Run = (entity.SpawnFlags & 1) != 0;
		node.Wait = (entity.SpawnFlags & 2) != 0;
		node.BeforeMove = entity.GetString( "presequence" );
		node.OnArrival = entity.GetString( "reachsequence" );
		node.ReachTarget = entity.GetString( "reachtarget" );
		return node;
	}
}

public sealed partial class Gonarch
{
	// Persist the name through landmark transfers. The next BSP supplies its own node objects.
	[Property] public string PathNode { get; set; }
	[Property] public bool HoldingNode { get; set; }
	enum Step { Approach, Wait, Finish }
	Step _step;
	GonarchNode _node;
	TimeUntil _wait;
	bool _fired;

	static float HealthFactor => SuitItem.Skill switch { <= 1 => 1, 2 => 1.5f, _ => 2 };

	internal override void ConfigureMapEntity( Entity entity )
	{
		PathNode = entity.GetString( "netname" );
		Health = MaxHealth = 150 * HealthFactor;
	}

	protected override void Think()
	{
		if ( string.IsNullOrEmpty( PathNode ) || HoldingNode || RestSequence is null )
		{
			base.Think();
			return;
		}
		if ( AdvanceAction() ) return;
		if ( !_node.IsValid() )
		{
			var marker = GetComponent<Monster>();
			if ( !marker.IsValid() || !marker.Map.IsValid() ) return;
			_node = marker.Map.Find( PathNode ) as GonarchNode;
			if ( !_node.IsValid() )
			{
				PathNode = null;
				return;
			}
			Movement?.Stop();
			_step = Step.Approach;
			_fired = false;
			if ( PlayAnimation( _node.BeforeMove ) ) return;
		}
		if ( _step == Step.Approach )
		{
			var radius = System.Math.Max( 2, _node.Radius );
			if ( (_node.WorldPosition - WorldPosition).WithZ( 0 ).Length > radius )
			{
				if ( !Movement.IsValid() ) return;
				if ( Movement is NavigationLayer mover && IsOnGround && GetComponent<NavMeshAgent>() is { IsNavigating: true } agent )
				{
					// Coarse nav polygons can pass below the BSP floor at a ledge. Let physics
					// support the hull there; on level stretches the route can drive it directly.
					var ahead = agent.GetLookAhead( Definition.Radius );
					var ground = Scene.Trace.Ray( ahead + Vector3.Up * Definition.Height, ahead - Vector3.Up * Definition.Height )
						.IgnoreGameObjectHierarchy( GameObject ).WithTag( "world" ).Run();
					mover.MovementMode = ground.Hit && System.MathF.Abs( ground.EndPosition.z - ahead.z ) <= 6
						&& System.MathF.Abs( agent.AgentPosition.z - WorldPosition.z ) <= 6
						? NavigationLayer.MovementModes.Kinematic : NavigationLayer.MovementModes.Physics;
				}
				if ( Movement.Status == MovementLayer.MovementStatus.Moving ) return;
				var gait = Activity( _node.Run ? Run : Walk );
				MoveToward( _node.WorldPosition, radius * 0.75f, gait is { GroundSpeed: > 0 } ? gait.GroundSpeed / Definition.Speed : 1 );
				return;
			}
			Movement?.Stop();
			if ( Movement is NavigationLayer routeMover ) routeMover.MovementMode = NavigationLayer.MovementModes.Physics;
			if ( _node.WorldRotation.Yaw() != 0 ) WorldRotation = _node.WorldRotation;
			_wait = _node.Delay;
			_step = Step.Wait;
		}
		if ( _step == Step.Wait )
		{
			if ( _node.Wait || _wait > 0 ) return;
			_step = Step.Finish;
			if ( PlayAnimation( _node.OnArrival ) ) return;
		}
		PathNode = _node.Target;
		HoldingNode = _node.StageHealth > 0;
		if ( HoldingNode ) Health = MaxHealth = _node.StageHealth * HealthFactor;
		FireReachTarget();
		_node = null;
	}

	void FireReachTarget()
	{
		if ( _fired || !_node.IsValid() ) return;
		_fired = true;
		if ( !string.IsNullOrEmpty( _node.ReachTarget ) ) GetComponent<Monster>()?.FireAnimationTarget( _node.ReachTarget );
	}
}
