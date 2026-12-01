using System;

namespace GoldSrc.HalfLife;

internal static class PersonnelRagdoll
{
	[ConVar( "hl1_ragdolls" )] public static bool Enabled { get; set; } = true;

	record struct Shape( float Mass, Vector3 Center, Vector3 HalfSize, float Radius );
	record struct Limit( bool Hinge, float A, float B );
	record struct Part( string Bone, bool Paired, Shape Scientist, Shape Barney, Limit Joint );

	// Bone-local inches and kilograms. Capsules run along the bone's X axis.
	static Shape Box( float kg, Vector3 center, float x, float y, float z ) => new( kg, center, new( x, y, z ), 0 );
	static Shape Limb( float kg, float x, float y, float length, float radius ) => new( kg, new( x, y, 0 ), Vector3.Forward * (length / 2 - radius), radius );
	static Limit Ball( float swing, float twist ) => new( false, swing, twist );
	static Limit Hinge( float min, float max ) => new( true, min, max );

	static Part[] Parts( bool hd, bool guard ) => [
		// Bone                  Paired   Scientist shape and mass                     Barney shape and mass                        Joint limits in degrees
		new( "Pelvis",            false, Box( 13.5f, new( 1, 0, 0 ), 6.5f, 4.2f, 6 ), Box( 13.8f, new( 0, 1, 0 ), 8.5f, 5.5f, 6.5f ), default ),
		new( guard && !hd ? "Spine2" : "Spine1", false,
			Box( 25.1f, new( hd ? 6.5f : 7, 1, 0 ), hd ? 6.3f : 7, 4.3f, hd ? 5.8f : 6.5f ),
			Box( 32.5f, new( hd ? 6.5f : 6, 1, 0 ), hd ? 7 : 6, 6, 8 ), Ball( 28, 60 ) ),
		new( "Head",              false, Box( 10.6f, new( hd ? 3.5f : 5, 0.7f, 0 ), hd ? 4.3f : 4.8f, 4.2f, hd ? 3.8f : 4.3f ),
			Box( 9.2f, new( 5, 1.5f, 0 ), 5.4f, 4.8f, 4.4f ), Ball( 25, 20 ) ),
		new( hd ? "Thigh" : "Leg",    true, Limb( 11.4f, 9, -1, 18, 3.4f ),       Limb( 12.3f, 9, -1, 18, 3.8f ),               Ball( 50, 23 ) ),
		new( hd ? "Calf" : "Leg1",    true, Limb( 9.4f, 8, -0.8f, 16, 2.6f ),     Limb( 7.2f, 8.5f, -1, 17, 3.2f ),             Hinge( -4, 95 ) ),
		new( "Foot",                  true, Box( 2.2f, new( 1.8f, 2.8f, -1 ), 1.7f, 4.8f, 2 ),
			Box( 3.2f, new( 3, 2.8f, -1 ), 2.8f, 5.3f, 2.5f ), Hinge( -35, 15 ) ),
		new( hd ? "UpperArm" : "Arm1", true, Limb( 5.7f, 6, -0.5f, 12, 2.3f ),     Limb( 3.5f, hd ? 5.5f : 4, -1, hd ? 12 : 10, 3 ), Ball( 55, 0 ) ),
		new( hd ? "Forearm" : "Arm2", true, Limb( 3.4f, 5.5f, -0.5f, 11, 2 ),     Limb( 2.5f, 5.4f, 0, 10.8f, 2.4f ),           Hinge( -4, 120 ) ),
		new( "Hand",                  true, Box( 1, new( hd ? 3 : 2.4f, 0, 0 ), hd ? 2.8f : 2.2f, 1.4f, 1.6f ),
			Box( 1, new( 2.4f, 0, 0 ), 2.2f, 1.4f, 1.6f ), Ball( 60, 60 ) )
	];

	internal static bool Build( string path, ModelBuilder builder, Mdl.Bone[] bones, Transform[] poses, Surface surface )
	{
		if ( path is not ("valve/models/scientist.mdl" or "valve/models/barney.mdl" or "valve_hd/models/scientist.mdl" or "valve_hd/models/barney.mdl") )
			return false;

		bool hd = path.StartsWith( "valve_hd/" );
		bool guard = path.EndsWith( "/barney.mdl" );
		var prefix = !hd && !guard ? "Bip02 " : "Bip01 ";
		var parts = Parts( hd, guard ).SelectMany( part => (part.Paired ? new[] { "L ", "R " } : new[] { "" })
			.Select( side => (Bone: Array.FindIndex( bones, b => b.Name == prefix + side + part.Bone ), Right: side == "R ", Shape: guard ? part.Barney : part.Scientist, part.Joint) ) ).ToArray();
		if ( parts.Any( part => part.Bone < 0 ) ) return false;

		for ( int i = 0; i < parts.Length; i++ )
		{
			var (bone, right, shape, joint) = parts[i];
			var pose = poses[bone];
			var body = builder.AddBody( shape.Mass, surface, bones[bone].Name ).SetBindPose( pose ).SetDamping( 0.1f, 0.6f );
			var center = right ? shape.Center.WithZ( -shape.Center.z ) : shape.Center;
			if ( shape.Radius > 0 ) body.AddCapsule( new Capsule( center - shape.HalfSize, center + shape.HalfSize, shape.Radius ) );
			else body.AddBox( shape.HalfSize, new Transform( center ) );

			if ( i == 0 ) continue;
			var parentBone = bones[bone].Parent;
			int parent;
			while ( (parent = Array.FindIndex( parts, p => p.Bone == parentBone )) < 0 && parentBone >= 0 )
				parentBone = bones[parentBone].Parent;
			if ( parent < 0 ) continue;
			// Hinges bend about local Z. Ball joints twist about the limb's X axis.
			var frame = new Transform( Vector3.Zero, joint.Hinge ? Rotation.Identity : Rotation.LookAt( Vector3.Up, Vector3.Forward ) );
			var anchor = poses[parentBone].ToLocal( pose.ToWorld( frame ) );
			if ( joint.Hinge )
				builder.AddHingeJoint( i, parent, frame, anchor, false ).WithTwistLimit( joint.A, joint.B );
			else
				builder.AddBallJoint( i, parent, frame, anchor, false ).WithSwingLimit( joint.A ).WithTwistLimit( -joint.B, joint.B );
		}
		builder.WithMass( parts.Sum( part => part.Shape.Mass ) );
		return true;
	}
}
