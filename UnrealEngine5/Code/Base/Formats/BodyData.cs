namespace UnrealEngine5;

/// <summary>BodySetup's authored simple collision. Triangle collision comes from the specified render LOD.</summary>
internal sealed class BodyData
{
	internal sealed class Shape
	{
		public Vector3 Center, Size = Vector3.Zero;
		public Rotation Rotation = Rotation.Identity;
		public Vector3[] Points = [];
		public int Kind;
	}

	public string Bone, PhysicalMaterial, MaterialOverride;
	public bool Complex, Disabled, Kinematic;
	public float Mass;
	public readonly List<Shape> Shapes = [];

	public BodyData( PackageData data, int index, bool skeletal )
	{
		var r = data.Open( index );
		foreach ( int property in r.Properties() )
		{
			int field = property - (skeletal ? 2 : 0);
			switch ( field )
			{
				case 0:
					foreach ( int kind in r.Properties() )
					{
						int count = r.Count( 2 );
						for ( int i = 0; i < count; i++ ) ReadShape( r, kind );
					}
					break;
				case 15: Kinematic = r.Byte() == 1; break;
				case >= 1 and <= 9 or 17: r.Byte(); break;
				case 10: PhysicalMaterial = data.Reference( r.Int32() ); break;
				case 11:
					foreach ( int slope in r.Properties() ) r.Take( slope == 0 ? 1 : 4 );
					break;
				case 12: ReadInstance( r, data ); break;
				case 13: r.Take( 24 ); break; // Build scale already applied to the aggregate
				case 14: Bone = data.Name( r ); break;
				case 16: Complex = r.Byte() == 3; break;
				default: throw new NotSupportedException( $"BodySetup property {property}." );
			}
		}
	}

	void ReadInstance( UnrealReader r, PackageData data )
	{
		bool useMass = false;
		foreach ( int field in r.Properties() )
		{
			switch ( field )
			{
				case 1: Disabled = r.Byte() == 0; break;
				case <= 20: r.Byte(); break;
				case 21: r.Take( 8 ); break;
				case 24:
					foreach ( int _ in r.Properties() )
					{
						int count = r.Count( 2 );
						for ( int i = 0; i < count; i++ )
							foreach ( int channel in r.Properties() ) r.Take( channel == 0 ? 8 : 1 );
					}
					break;
				case 26: Mass = r.Float(); break;
				case 34: MaterialOverride = data.Reference( r.Int32() ); break;
				case 31 or 35: r.Take( 4 ); break;
				case 40: useMass = r.Byte() != 0; break;
				default: throw new NotSupportedException( $"BodyInstance property {field}." );
			}
		}
		if ( !useMass ) Mass = 0;
	}

	void ReadShape( UnrealReader r, int kind )
	{
		var shape = new Shape { Kind = kind };
		bool enabled = true;
		int common = kind switch { 0 => 2, 1 => 5, 2 or 3 => 4, _ => throw new NotSupportedException( $"Collision shape {kind}." ) };
		foreach ( int field in r.Properties() )
		{
			if ( field >= common )
			{
				switch ( field - common )
				{
					case 0: r.Float(); break;
					case 1: r.Take( 8 ); break;
					case 2: r.Byte(); break;
					case 3: enabled = r.Byte() != 0; break;
				}
			}
			else if ( kind == 3 )
			{
				switch ( field )
				{
					case 0:
						shape.Points = new Vector3[r.Count( 24 )];
						for ( int i = 0; i < shape.Points.Length; i++ ) shape.Points[i] = r.Position3();
						break;
					case 1: r.SkipArray( 4 ); break;
					case 2: r.Take( 49 ); break; // Bounding box
					case 3:
						foreach ( int part in r.Properties() )
						{
							if ( part == 0 ) shape.Rotation = r.Quaternion();
							if ( part == 1 ) shape.Center = r.Position3();
							if ( part == 2 )
							{
								var scale = new Vector3( r.Double(), r.Double(), r.Double() );
								for ( int i = 0; i < shape.Points.Length; i++ ) shape.Points[i] *= scale;
							}
						}
						break;
				}
			}
			else if ( field == 0 ) shape.Center = r.Position3();
			else if ( field == 1 && kind != 0 ) shape.Rotation = r.Rotator();
			else shape.Size[field - (kind == 0 ? 1 : 2)] = r.Float() / 2.54f;
		}
		if ( enabled && (kind != 3 || shape.Points.Length >= 4) ) Shapes.Add( shape );
	}
}
