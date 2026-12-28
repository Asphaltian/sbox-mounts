using System;

namespace Source1.Hl2;

/// <summary>Four-wheel drive with independent suspension. Axle, engine and steering settings from jeep_test.txt.</summary>
public sealed partial class Buggy : Vehicle
{
	protected override (float PitchZero, float PitchLinear, float RollZero, float RollLinear) ViewCurve => (10, 45, 20, 90);

	protected override string SteeringBone => "Rig_Buggy.Steer_Wheel";
	protected override Vector3 LeftGrip => new( 7.5f, -0.8f, 1 );
	protected override Vector3 LeftPedal => new( 21, 6, 13 );

	internal static void Build( EntityPrefab prefab )
	{
		var buggy = Create<Buggy>( prefab, "Drive Buggy", 1000, new( -30, 0, 12 ), new( -37, 9, 10 ), new( -42.43f, 9.48f, 54.74f ) );
		buggy.Body.GravityScale = 1.5f;
	}

	static readonly Vector3[] Wheels = [new( 43.36f, 41.29f, 19.14f ), new( 43.36f, -41.29f, 19.14f ), new( -92.36f, 42.32f, 20.62f ), new( -92.36f, -42.32f, 20.62f )];
	static readonly string[] Heights = ["vehicle_wheel_fl_height", "vehicle_wheel_fr_height", "vehicle_wheel_rl_height", "vehicle_wheel_rr_height"];
	static readonly string[] Spins = ["vehicle_wheel_fl_spin", "vehicle_wheel_fr_spin", "vehicle_wheel_rl_spin", "vehicle_wheel_rr_spin"];
	static readonly float[] Gears = [3.2f, 2.4f, 1.5f, 1, 0.84f];

	[Sync( SyncFlags.FromHost )] bool Boosting { get; set; }
	[Sync( SyncFlags.FromHost | SyncFlags.Interpolate )] Vector4 Suspension { get; set; }

	TimeUntil _boostEnd, _boostReady, _stalled;
	float _turn;
	int _gear;
	Vector4 _spin;

	public override void OnDamage( in DamageInfo damage )
	{
		if ( Networking.IsHost && damage.Tags.Has( "shock" ) && damage.Damage <= 10 )
		{
			_stalled = 2;
			base.OnDamage( new DamageInfo( damage.Damage * 0.1f, damage.Attacker, damage.Weapon )
			{
				Position = damage.Position, Origin = damage.Origin, Tags = new( damage.Tags )
			} );
			return;
		}
		base.OnDamage( damage );
	}

	protected override bool CanRun() => _stalled <= 0 && !SourceWaterMap.IsUnderwater( Scene, WorldTransform.PointToWorld( new( -75, 0, 34 ) ) );

	protected override void Simulate()
	{
		var brake = !Running || Held( Controls.Brake );
		var throttle = brake ? 0 : Throttle;
		if ( throttle > 0 && Held( Controls.Boost ) && _boostReady <= 0 )
		{
			_boostEnd = 3;
			_boostReady = 6;
		}
		if ( throttle <= 0 ) _boostEnd = 0;
		Boosting = _boostEnd > 0;

		var speed = MathF.Abs( Body.Velocity.Dot( WorldRotation.Forward ) );
		var fast = ((speed / Mph - 14) / 6).Clamp( 0, 1 );
		var rate = (4 - 2 * fast) * (Boosting ? 1.7f : 1);
		_turn = _turn.Approach( Turn, rate * Time.Delta );
		var input = MathF.CopySign( MathF.Pow( MathF.Abs( _turn ), 1.4f ), _turn );
		var angle = input * (Boosting ? 11 : 50 - 32 * fast);
		Steering = angle / 50;
		var front = WorldRotation * Rotation.FromYaw( angle );
		var acceleration = EngineAcceleration( speed );
		var travel = new Vector4();
		for ( int i = 0; i < Wheels.Length; i++ )
			travel[i] = SimulateWheel( i, i < 2 ? front.Forward : WorldRotation.Forward, throttle, brake, acceleration );
		Suspension = travel;
	}

	float EngineAcceleration( float speed )
	{
		// Wheel speed in inches/s, average driven radius 20 inches, final drive 4.56.
		const float axle = 4.56f;
		var rpm = speed / 20 * (60 / MathF.Tau) * axle * Gears[_gear];
		if ( rpm > 3800 && _gear < Gears.Length - 1 ) ++_gear;
		else if ( rpm < 1600 && _gear > 0 ) --_gear;

		const float torque = 350 * 745.7f / (4200 * MathF.Tau / 60);
		var force = torque * axle * Gears[_gear] / (20 * 0.0254f);
		return force / Body.Mass / 0.0254f * (Boosting ? 1.5f : 1);
	}

	float SimulateWheel( int index, Vector3 heading, int throttle, bool brake, float acceleration )
	{
		var front = index < 2;
		var radius = front ? 18 : 22;
		var center = WorldTransform.PointToWorld( Wheels[index] );
		var up = WorldRotation.Up;
		var hit = TraceGround( center + up * Travel, center - up * (radius + Travel) );
		if ( !hit.Hit || hit.StartedSolid || hit.Normal.Dot( up ) < 0.25f ) return 1;

		var distance = (center - hit.EndPosition).Dot( up );
		var velocity = ContactVelocity( hit );
		var gravity = Scene.PhysicsWorld.Gravity.Length * Body.GravityScale;
		var load = (gravity + 100 * (radius - distance) - 14 * velocity.Dot( hit.Normal )).Clamp( 0, gravity * 5 );
		var traction = TyreForce( front, heading, hit.Normal, velocity, load, throttle, brake, acceleration );
		ApplyContact( hit, hit.Normal * load + traction );

		// The tread touches z=0 in the bind pose, so the visual radius is the rest height.
		// The script's 18/22 inch physics radii differ from the model's 19.14/20.62.
		var groundZ = Wheels[index].z - distance;
		var z = groundZ + Wheels[index].z;
		var compressed = front ? 25.44f : 27.05f;
		return ((compressed - z) / (front ? 14.6f : 13.85f)).Clamp( 0, 1 );
	}

	Vector3 TyreForce( bool front, Vector3 heading, Vector3 normal, Vector3 velocity, float load, int throttle, bool handbrake, float acceleration )
	{
		var lateral = normal.Cross( heading ).Normal;
		var longitudinal = lateral.Cross( normal );
		var speed = velocity.Dot( longitudinal );
		var limit = (throttle < 0 ? 14 : Boosting ? 50 : 35) * Mph;
		var braking = throttle * speed < -30 || handbrake;
		var drive = 0f;
		if ( braking )
			drive = (-speed * 12).Clamp( -650, 650 ) * (front ? 0.8f : 1.2f);
		else if ( throttle != 0 )
		{
			var accel = acceleration * (front ? 0.6f : 1.4f);
			drive = (throttle * limit - speed).Clamp( -accel / 4, accel / 4 ) * 4;
		}
		else
			drive = -speed * 0.35f;

		var grip = handbrake && !front ? 2 : 12;
		return (longitudinal * drive - lateral * velocity.Dot( lateral ) * grip).ClampLength( load * 1.25f );
	}

	protected override void Animate()
	{
		AnimateCannon();
		AnimateLid();
		var speed = Body.Velocity.Dot( WorldRotation.Forward );
		Animation.SetPoseParameter( "vehicle_guage", (MathF.Abs( speed ) / (50 * Mph)).Clamp( 0, 1 ) );
		for ( int i = 0; i < Wheels.Length; i++ )
		{
			var radius = Wheels[i].z;
			var velocity = speed - Body.AngularVelocity.Dot( WorldRotation.Up ) * Wheels[i].y;
			_spin[i] = Angles.NormalizeAngle( _spin[i] + velocity / radius * Time.Delta * (360 / MathF.Tau) );
			Animation.SetPoseParameter( Heights[i], Suspension[i] );
			Animation.SetPoseParameter( Spins[i], _spin[i] );
		}
	}
}
