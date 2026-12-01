using Sandbox.Animation;

namespace Source1.Hl2;

[WeaponHoldPose( "shotgun", "pistol", "smg1", "ar2", "crossbow", "rpg", "melee", "grenade", "physgun" )]
public sealed class HumanWeaponPose : WeaponHoldPoseBuilder<Valve.HalfLife2Deathmatch>
{
	protected override Graph Build( string hold )
	{
		var donor = Model.Load( $"mount://{Host.Ident}/models/humans/group03/male_07.mdl.vmdl" );
		if ( donor is null || donor.IsError ) return null;
		var human = Skeleton.Load( "models/citizen_human/animgraphs/human.skel" );
		var activities = ActTable.PlayerHoldActivities( hold.ToUpperInvariant() );
		var sequences = ModelSequences.Of( donor );
		var clips = donor.AnimationClips();
		var idleName = sequences.FindActivity( activities.Idle );
		if ( !clips.TryGetValue( idleName, out var idle ) ) return null;

		var retarget = new HumanHoldRetarget( clips.Skeleton, human );
		var builder = Graph.Builder.WithSkeleton( human );
		var attack = builder.BoolParameter( "b_attack" );
		var reload = builder.BoolParameter( "b_reload" );
		var duck = builder.FloatParameter( "duck", 0, 1 );
		var yaw = builder.FloatParameter( "aim_body_yaw", -180, 180 );
		var pitch = builder.FloatParameter( "aim_body_pitch", -90, 90 );
		var machine = builder.StateMachine();
		var neutral = retarget.BakePose( idle );

		GraphBuilder.Node Hold( string name )
		{
			var raw = clips.TryGetValue( SourceAnimations.UnlayeredClip( name ), out var unlayered ) ? unlayered : clips[name];
			var held = retarget.BakePose( raw );
			var layers = builder.Layers( builder.Clip( held, new() { Looping = true, SampleRootMotion = false } ) );
			foreach ( var companion in sequences.Get( name ).AdditiveLayers )
			{
				var grid = sequences.Get( companion );
				if ( grid is not { Delta: true, BlendGrid.Length: > 0 } || grid.BlendAxes.Any( axis => axis.Parameter is not ("aim_pitch" or "aim_yaw") ) )
					continue;
				var aim = SourceBlendGrid.Build( builder, grid, axis => axis.Parameter == "aim_pitch" ? pitch : yaw,
					cell => builder.Pose( retarget.BakePose( clips[cell], raw, held ), new GraphBuilder.PoseSettings() ) );
				layers.AddLayer( aim, new() { BlendMode = GraphBuilder.LayerBlendMode.Additive } );
			}
			return layers;
		}

		var standing = Hold( idleName );
		var crouch = sequences.FindActivity( activities.Idle.Replace( "IDLE_", "IDLE_CROUCH_" ) );
		var pose = clips.ContainsKey( crouch ) ? builder.Blend( standing, Hold( crouch ), duck ) : standing;
		if ( hold is not ("melee" or "grenade") )
		{
			// Source world models attach by the wrist. Express the neutral aim in hold_R's frame.
			var rotation = Rotation.Identity;
			for ( int bone = human.Bones.First( b => b.Name == "hold_R" ).Index; bone >= 0; bone = human.Bones[bone].ParentIndex )
				rotation = neutral.GetLocalTransform( 0, bone ).Rotation * rotation;
			pose = builder.LookAt( pose, pitch, yaw, new()
			{
				ReferenceBone = "hold_R", ReferenceRotation = rotation.Inverse, PitchLimit = 90, YawLimit = 180,
				Bones = [new( "spine_2", 1 ), new( "spine_1", 0.6f ), new( "spine_0", 0.3f )]
			} );
		}
		var off = machine.AddOffState();
		var fade = new GraphBuilder.TransitionSettings { Duration = 0.08f, CanBeForced = true };

		GraphBuilder.StateMachineBuilder.State Gesture( string activity, GraphBuilder.Node trigger )
		{
			var sequence = sequences.FindGesture( activity ) ?? sequences.FindActivity( activity );
			if ( !clips.TryGetValue( sequence, out var clip ) ) return off;
			var state = machine.AddState( builder.Clip( retarget.BakePose( clip, idle, neutral ), new() { ResetTime = trigger, SampleRootMotion = false } ) );
			machine.AddTransition( off, state, trigger, fade );
			machine.AddTransition( state, off, machine.Completed( state, fade.Duration ), fade );
			return state;
		}

		var firing = Gesture( activities.Attack, attack );
		var loading = Gesture( hold == "crossbow" ? activities.Attack : activities.Reload, reload );
		if ( firing != off && loading != off )
		{
			machine.AddTransition( firing, loading, reload, fade );
			machine.AddTransition( loading, firing, attack, fade );
		}
		// Blend gestures within the hold so their transitions leave the player's locomotion mask intact.
		var layers = builder.Layers( pose ).AddLayer( machine, new() { BlendMode = GraphBuilder.LayerBlendMode.Additive } );
		var grip = builder.TwoBoneIK( layers, "hand_L", builder.BoneTarget( "hand_L_to_R_ikrule" ),
			new() { WorldSpace = false, BlendTime = 0 } );
		return builder.Create( grip );
	}
}
