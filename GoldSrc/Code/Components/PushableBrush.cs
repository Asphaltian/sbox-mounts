namespace GoldSrc.Maps;

public sealed class PushableBrush : Component, Component.IPressable
{
	[Property] public MapState Map { get; set; }
	[Property] public float Buoyancy { get; set; }
	[Property] public float MaxSpeed { get; set; } = 400;
	private Rigidbody _body;
	private BoxCollider _collider;
	private PlayerController _puller;

	protected override void OnStart()
	{
		_body = GetComponent<Rigidbody>();
		_collider = GetComponent<BoxCollider>();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !_body.IsValid() ) return;
		var velocity = _body.Velocity;
		var depth = SubmergedDepth( out var height );
		if ( depth > 0 )
		{
			var level = depth >= height ? 3 : depth >= height * 0.5f ? 2 : 1;
			velocity *= System.MathF.Max( 0, 1 - 0.8f * level * Time.Delta );
			velocity.z += depth * Buoyancy * Time.Delta;
		}
		var horizontal = velocity.WithZ( 0 );
		if ( _puller.IsValid() )
		{
			if ( !InReach( _puller ) ) _puller = null;
			else if ( _puller.IsOnGround && _puller.Body.IsValid() )
				horizontal = _puller.Body.Velocity.WithZ( 0 );
		}
		var next = horizontal.ClampLength( MaxSpeed ).WithZ( velocity.z );
		if ( next != _body.Velocity ) _body.Velocity = next;
	}

	private float SubmergedDepth( out float height )
	{
		height = 0;
		if ( !Map.IsValid() || string.IsNullOrEmpty( Map.LiquidMapPath ) || !_collider.IsValid() ) return 0;
		var bounds = _collider.GetWorldBounds();
		var bottom = bounds.Center.WithZ( bounds.Mins.z );
		if ( !Map.IsSubmerged( bottom + Vector3.Up ) ) return 0;
		height = bounds.Size.z;
		if ( Map.IsSubmerged( bottom + Vector3.Up * height ) ) return height;

		var low = 0f;
		var high = height;
		for ( var i = 0; i < 6; i++ )
		{
			var mid = (low + high) * 0.5f;
			if ( Map.IsSubmerged( bottom + Vector3.Up * mid ) ) low = mid;
			else high = mid;
		}
		return (low + high) * 0.5f;
	}

	private bool InReach( PlayerController player ) =>
		_collider.IsValid() && player.GroundObject != GameObject &&
		_collider.FindClosestPoint( player.EyePosition ).Distance( player.EyePosition ) <= player.ReachLength;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( e.Source is not PlayerController player || !InReach( player ) ) return false;
		SetPulling( player, true );
		return true;
	}

	void IPressable.Release( IPressable.Event e )
	{
		if ( e.Source is PlayerController player ) SetPulling( player, false );
	}

	[Rpc.Host]
	private void SetPulling( PlayerController player, bool pulling )
	{
		if ( !player.IsValid() || (Rpc.Caller != Connection.Local && player.Network.Owner != Rpc.Caller) ) return;
		if ( pulling && InReach( player ) ) _puller = player;
		else if ( _puller == player ) _puller = null;
	}
}
