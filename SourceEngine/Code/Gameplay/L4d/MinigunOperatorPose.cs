using Sandbox.Animation;

namespace Source1.L4d;

[WeaponHoldPose( "minigun" )]
public sealed class MinigunOperatorPose : WeaponHoldPoseBuilder<Valve.Left4Dead>
{
	protected override Graph Build( string name )
	{
		var donor = Model.Load( $"mount://{Host.Ident}/models/survivors/survivor_namvet.mdl.vmdl" );
		var sequences = ModelSequences.Of( donor );
		var idle = sequences.FindActivity( "ACT_IDLE_MINIGUN" );
		var grid = sequences.Get( idle )?.AdditiveLayers.Select( sequences.Get ).FirstOrDefault( s => s?.BlendAxes.Length == 2 );
		if ( grid is null ) return null;

		var source = Host.BuiltAnimations( donor.ResourcePath );
		var skeleton = ModelClips.Of( donor ).Skeleton;
		var human = Skeleton.Load( "models/citizen_human/animgraphs/human.skel" );
		var retarget = new HumanHoldRetarget( skeleton, human, null, false, fullBody: true );
		var builder = Graph.Builder.WithSkeleton( human );
		var pitch = builder.FloatParameter( "aim_body_pitch", -90, 90 );
		var yaw = builder.FloatParameter( "aim_body_yaw", -180, 180 );
		var left = builder.TargetParameter( "ik.hand_left" );
		var right = builder.TargetParameter( "ik.hand_right" );
		var height = builder.FloatParameter( "scale_height", 0, 2 );
		var heel = builder.FloatParameter( "scale_heel", -1, 1 );

		var idleClip = source.Clips[idle];
		var rest = ClipLoader.BuildClip( skeleton, source, source.BakeStack( [idle], [], idleClip.FrameCount ), idleClip.FrameRate, false );
		var neutral = retarget.BakePose( rest );

		GraphBuilder.Node Sample( string cell )
		{
			var index = System.Array.IndexOf( grid.BlendGrid, cell );
			var angles = new Dictionary<string, float>();
			foreach ( var axis in grid.BlendAxes )
			{
				angles[axis.Parameter] = axis.Positions[index % axis.Positions.Length];
				index /= axis.Positions.Length;
			}
			var clip = source.BakeStack( [idle], angles, 1 );
			return builder.Pose( retarget.BakePose( ClipLoader.BuildClip( skeleton, source, clip, idleClip.FrameRate, false ), rest, neutral ), new GraphBuilder.PoseSettings() );
		}

		var aim = SourceBlendGrid.Build( builder, grid, axis => axis.Parameter == "body_pitch" ? pitch : yaw, Sample );
		// Keep the human's dressed proportions before solving the wrists onto the gun.
		GraphBuilder.Node Appearance( string clip, float time = 0 ) => builder.Pose(
			Clip.Load( $"models/citizen_human/animations/clips/{clip}.anim" ), new GraphBuilder.PoseSettings { FixedTime = time } );
		var stature = builder.BlendSpace( builder.Switch( builder.Compare( height, GraphBuilder.FloatComparison.GreaterThan, 0f ), height, builder.Constant( 1f ) ), looping: false );
		stature.Add( 0.5f, Appearance( "scale_half_delta" ) ).Add( 1, builder.ZeroPose() ).Add( 2, Appearance( "scale_twice_delta" ) );
		var shoes = builder.BlendSpace( heel, looping: false );
		shoes.Add( -1, Appearance( "heellayer_delta", 1 ) ).Add( 0, builder.ZeroPose() ).Add( 1, Appearance( "heellayer_delta", 0.5f ) );
		var layered = builder.Layers( builder.Clip( neutral, new() { Looping = true, SampleRootMotion = false } ) );
		layered.AddLayer( aim, new() { BlendMode = GraphBuilder.LayerBlendMode.Additive } );
		layered.AddLayer( shoes, new() { BlendMode = GraphBuilder.LayerBlendMode.Additive } );
		layered.AddLayer( stature, new() { BlendMode = GraphBuilder.LayerBlendMode.Additive } );
		GraphBuilder.Node pose = layered;

		foreach ( var (hand, target) in new[] { ("hand_L", left), ("hand_R", right) } )
		{
			var grip = builder.TargetOffset( target, Vector3.Zero, retarget.BoneRotationOffset( hand ),
				boneSpace: true, translation: null, followTargetRotation: true );
			pose = builder.TwoBoneIK( pose, hand, grip, new() { WorldSpace = false, BlendTime = 0 } );
		}
		return builder.Create( pose );
	}
}
