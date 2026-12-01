using System;

namespace GoldSrc.HalfLife;

internal static partial class PersonnelRagdoll
{
	[ConVar( "hl1_ragdolls" )] public static bool Enabled { get; set; } = true;

	record struct Shape( float Mass, Vector3 Center, Vector3 HalfSize, float Radius );
	record struct Limit( Transform Frame, float? Swing, float MinTwist, float MaxTwist );
	record struct Part( string Bone, bool Right, int Parent, Shape Shape, Limit Joint );

	// The solver measures twist about frame Z. The model's hinge axis is Z and its limb twist axis is X.
	static readonly Transform HingeFrame = Transform.Zero;
	static readonly Transform LimbFrame = new( Vector3.Zero, Rotation.LookAt( Vector3.Up, Vector3.Forward ) );
	static Limit Ball( float swing, float twist ) => new( LimbFrame, swing, -twist, twist );
	static Limit Hinge( float min, float max ) => new( HingeFrame, null, min, max );

	static Shape Box( float mass, Vector3 center, Vector3 halfExtents ) => new( mass, center, halfExtents, 0 );
	static Shape Limb( float mass, float x, float y, float length, float radius ) => new( mass, new( x, y, 0 ), Vector3.Forward * (length / 2 - radius), radius );

	static List<Part> Parts( Anatomy shape, bool hd, string chestBone )
	{
		var parts = new List<Part>( 15 );
		int Add( string bone, int parent, Shape body, Limit joint, bool right = false )
		{
			parts.Add( new( bone, right, parent, body, joint ) );
			return parts.Count - 1;
		}

		(int Left, int Right) Pair( string bone, (int Left, int Right) parent, Shape body, Limit joint ) =>
			(Add( "L " + bone, parent.Left, body, joint ), Add( "R " + bone, parent.Right, body, joint, right: true ));

		// Connect the simulated limbs explicitly. For example, the upper arm joins the chest across the clavicle, which has no physics body.
		// The limits below set how far each joint can bend or twist, in degrees.
		var pelvis = Add( "Pelvis", -1, shape.Pelvis, default );
		var chest = Add( chestBone, pelvis, shape.Chest, Ball( 28, 60 ) );
		Add( "Head", chest, shape.Head, Ball( 25, 20 ) );

		var thighs = Pair( hd ? "Thigh" : "Leg", (pelvis, pelvis), shape.Thigh, Ball( 50, 23 ) );
		var calves = Pair( hd ? "Calf" : "Leg1", thighs, shape.Calf, Hinge( -4, 95 ) );
		Pair( "Foot", calves, shape.Foot, Hinge( -35, 15 ) );

		var arms = Pair( hd ? "UpperArm" : "Arm1", (chest, chest), shape.UpperArm, Ball( 55, 0 ) );
		var forearms = Pair( hd ? "Forearm" : "Arm2", arms, shape.Forearm, Hinge( -4, 120 ) );
		Pair( "Hand", forearms, shape.Hand, Ball( 60, 60 ) );
		return parts;
	}

	internal static bool Build( string path, ModelBuilder builder, Mdl.Bone[] bones, Transform[] poses, Surface surface )
	{
		var rig = path switch
		{
			"valve/models/scientist.mdl"    => (Scientist,   "Bip02 ", "Spine1", false),
			"valve_hd/models/scientist.mdl" => (ScientistHd, "Bip01 ", "Spine1", true),
			"valve/models/barney.mdl"       => (Barney,      "Bip01 ", "Spine2", false),
			"valve_hd/models/barney.mdl"    => (BarneyHd,    "Bip01 ", "Spine1", true),
			_ => default
		};
		var (anatomy, prefix, chest, hd) = rig;
		if ( prefix is null ) return false;

		var parts = Parts( anatomy, hd, chest );
		var indices = parts.Select( p => Array.FindIndex( bones, b => b.Name == prefix + p.Bone ) ).ToArray();
		if ( indices.Contains( -1 ) ) return false;

		for ( int i = 0; i < parts.Count; i++ )
		{
			var (_, right, parent, shape, joint) = parts[i];
			int bone = indices[i];
			var pose = poses[bone];
			var body = builder.AddBody( shape.Mass, surface, bones[bone].Name ).SetBindPose( pose ).SetDamping( 0.1f, 0.6f );
			var center = right ? shape.Center.WithZ( -shape.Center.z ) : shape.Center;
			if ( shape.Radius > 0 ) body.AddCapsule( new Capsule( center - shape.HalfSize, center + shape.HalfSize, shape.Radius ) );
			else body.AddBox( shape.HalfSize, new Transform( center ) );

			if ( parent < 0 ) continue;
			// Both bodies need the same pivot. The child bone origin locates it on this model, and the authored frame sets its axes.
			// Express that pivot and orientation in the parent body's coordinates for the solver.
			var anchor = poses[indices[parent]].ToLocal( pose.ToWorld( joint.Frame ) );
			if ( joint.Swing is { } swing )
				builder.AddBallJoint( i, parent, joint.Frame, anchor, false ).WithSwingLimit( swing ).WithTwistLimit( joint.MinTwist, joint.MaxTwist );
			else
				builder.AddHingeJoint( i, parent, joint.Frame, anchor, false ).WithTwistLimit( joint.MinTwist, joint.MaxTwist );
		}
		builder.WithMass( parts.Sum( part => part.Shape.Mass ) );
		return true;
	}
}
