using System;

namespace Source1.Bgt;

[Title( "Bloody Good Time Character" )]
public sealed class Character : CreatureNpc
{
	bool Contestant => Voice is not null and not "Guard";
	private protected override (string Idle, string Walk, string Run) LocomotionClips( ModelSequences sequences )
	{
		Renderer.BodyGroups = Renderer.Model.Parts.DefaultMask;
		if ( Contestant ) return (Idle, Move, "Run_BARE_HANDS");
		return Voice is null ? (Idle, Idle, Idle) : base.LocomotionClips( sequences );
	}

	bool? _hurt;
	TimeUntil _nextPain, _nextStep;
	bool _left;

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( !Networking.IsHost || !Contestant || Health <= 0 ) return;
		var hurt = Health < MaxHealth * 0.25f;
		if ( _hurt == hurt ) return;
		_hurt = hurt;
		GetComponent<ActorFace>()?.SetExpression( ScenePath( hurt ? "pain_loop02" : "idle_loop01" ) );
	}

	string ScenePath( string name ) => $"scenes/player/{Voice}/{name}.vcd";

	protected override void PlayPainSound( Component.IDamageable.DamageEvent damage )
	{
		if ( Voice is null || _nextPain > 0 ) return;
		var scene = Contestant ? ScenePath( "pain01" ) : null;
		_nextPain = scene is null ? 0 : (Sandbox.Mounting.Directory.Get( "bgt" ) as SourceGameMount)?.FacialScene( scene )?.Duration ?? 0;
		PlayPain( Voice + (Contestant ? ".Pain" : ".Hit"), scene );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void PlayPain( string name, string scene )
	{
		if ( !Application.IsHeadless && Sounds.Sound( name, "bgt" ) is { } sound )
			SentencePlayer.PlayResponse( this, sound, scene );
	}

	private protected override void PlayLocomotion( AnimationPlayer player, SourceModelSequenceData sequence, string clip, Vector3 velocity, float rate )
	{
		var moving = Contestant && velocity.WithZ( 0 ).Length > GroundMoveThreshold && (clip == Move || clip == "Run_BARE_HANDS");
		if ( moving && sequence?.BlendAxes.Length == 2 )
		{
			var local = WorldRotation.Inverse * velocity.WithZ( 0 );
			var edge = Math.Max( Math.Abs( local.x ), Math.Abs( local.y ) );
			player.SetPoseParameter( "move_x", local.x / edge );
			player.SetPoseParameter( "move_y", -local.y / edge );
		}
		if ( moving && sequence?.BlendGridSpeeds is { Length: > 0 } )
		{
			var stride = sequence.BlendGridSpeeds.Max();
			if ( stride > 1 ) rate = Math.Clamp( velocity.WithZ( 0 ).Length / stride, 0.3f, 2.5f );
		}
		player.Play( clip, rate, blend: true );
		if ( !Application.IsHeadless && moving && Animation.IsGrounded && _nextStep <= 0 )
		{
			Step( _left = !_left, clip == "Run_BARE_HANDS" );
			_nextStep = player.Duration / (2 * Math.Max( rate, 0.1f ));
		}
	}

	internal void Step( bool left, bool running )
	{
		if ( Application.IsHeadless || !Animation.IsGrounded ) return;
		var hit = Scene.Trace.Ray( WorldPosition + Vector3.Up * 16, WorldPosition + Vector3.Down * 24 )
			.IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger" ).Run();
		if ( !hit.Hit ) return;
		var suffix = $"Step{(left ? "Left" : "Right")}.{(running ? "run" : "walk")}";
		var surface = hit.Surface?.ResourceName;
		if ( hit.Surface?.ResourcePath is { } path && Sandbox.Mounting.MountUtility.TryParse( path, out string mount )
			&& surface?.StartsWith( mount + "_", StringComparison.OrdinalIgnoreCase ) == true )
			surface = surface[(mount.Length + 1)..];
		var sound = Voice == "Guard" ? Sounds.Sound( $"Guard.{(running ? "Run" : "")}Footstep{(left ? "Left" : "Right")}", "bgt" )
			: Sounds.Sound( $"{Voice}.{surface}.{suffix}", "bgt" ) ?? Sounds.Sound( $"{Voice}.Default.{suffix}", "bgt" );
		if ( sound is not null ) Sound.Play( sound, hit.EndPosition );
	}
}
