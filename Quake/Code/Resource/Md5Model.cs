using System;
using System.Globalization;
using Sandbox.Animation;
using System.Runtime.InteropServices;

namespace Quake;

internal sealed class Md5Model( string pakDir, string fileName ) : ResourceLoader<GameMount>
{
	private Transform[][] viewFrames;

	protected override object Load()
	{
		using var reader = new StreamReader( Host.GetFileStream( pakDir, fileName ) );
		var builder = Model.Builder;
		var text = reader.ReadToEnd();
		var mesh = ParseMd5Mesh( text, builder );

		var animFile = System.IO.Path.ChangeExtension( fileName, ".md5anim" );
		if ( Host.FileExists( pakDir, animFile ) )
		{
			using var animReader = new StreamReader( Host.GetFileStream( pakDir, animFile ) );
			var animText = animReader.ReadToEnd();
			var frames = ParseMd5Anim( animText, out int frameRate );
			var animation = builder.AddAnimation( "default", frameRate );
			foreach ( var frame in frames ) animation.AddFrame( frame );
			if ( System.IO.Path.GetFileName( fileName ).StartsWith( "v_", StringComparison.OrdinalIgnoreCase ) )
				viewFrames = frames;
		}

		return builder.WithName( Path ).AddMesh( mesh ).Create();
	}

	protected override ResourceLoader ResolveChild( string name, out ResourceType type )
	{
		if ( name.EndsWith( ".vmat", StringComparison.OrdinalIgnoreCase ) )
		{
			type = ResourceType.Material;
			return new Skin( pakDir, System.IO.Path.GetDirectoryName( fileName )?.Replace( '\\', '/' ), name[..^5] );
		}
		type = ResourceType.AnimationGraph;
		return name == "frames.ag" ? new FramePlayback() : null;
	}

	private sealed class Skin( string game, string directory, string shader ) : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			var texture = Host.AssetPath( game, $"{directory}/{shader}.lmp", "vtex" )
				?? Host.AssetPath( game, $"{directory}/{shader}_00_00.lmp", "vtex" );
			if ( texture is null ) return null;
			var material = Material.Create( Path, "simple_color" );
			material.Attributes.Set( "NeedsLightProbe", true );
			material.Attributes.Set( "UsesBakedLightingFromProbe", true );
			material.Set( "g_tColor", Texture.Load( texture ) );
			return material;
		}
	}

	private sealed class FramePlayback : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			var parent = (Md5Model)Parent;
			if ( Model.Load( parent.Path ) is not { IsError: false } model || parent.viewFrames is not { Length: > 0 } frames ) return null;
			var bones = new SkeletonBuilder();
			foreach ( var bone in model.Bones.AllBones )
			{
				var bind = bone.LocalTransform;
				if ( bone.Parent is { } ancestor ) bind = ancestor.LocalTransform.ToLocal( bind );
				bones.AddBone( bone.Name, bind, bone.Parent?.Name );
			}
			var skeleton = bones.Create( $"{parent.Path}/skeleton.skel" );
			var clip = new ClipBuilder { Skeleton = skeleton, FrameRate = 10 };
			foreach ( var frame in frames ) clip.AddFrame( frame );
			return FrameInterpolation.BuildGraph( clip.Create( $"{parent.Path}/frames.anim" ), Path );
		}
	}

	private static Transform[][] ParseMd5Anim( string text, out int frameRate )
	{
		frameRate = 24;
		int numFrames = 0, numJoints = 0, numAnimatedComponents = 0;
		var hierarchy = new List<(int parent, int flags, int startIndex)>();
		var baseFrames = new List<(Vector3 pos, Vector3 rot)>();
		var frameData = new List<float[]>();

		var lines = text.Split( '\n' );
		bool inHierarchy = false, inBaseframe = false, inFrame = false;
		int currentFrame = -1;
		int writeCursor = 0;

		foreach ( var raw in lines )
		{
			var t = raw.Trim();
			if ( string.IsNullOrWhiteSpace( t ) ) continue;

			if ( t.StartsWith( "numFrames" ) ) numFrames = int.Parse( t.Split()[1] );
			else if ( t.StartsWith( "numJoints" ) ) numJoints = int.Parse( t.Split()[1] );
			else if ( t.StartsWith( "frameRate" ) ) frameRate = int.Parse( t.Split()[1] );
			else if ( t.StartsWith( "numAnimatedComponents" ) ) numAnimatedComponents = int.Parse( t.Split()[1] );
			else if ( t.StartsWith( "hierarchy" ) ) { inHierarchy = true; continue; }
			else if ( t.StartsWith( "baseframe" ) ) { inBaseframe = true; continue; }
			else if ( t.StartsWith( "frame" ) )
			{
				inFrame = true;
				currentFrame = int.Parse( t.Split()[1] );
				frameData.Insert( currentFrame, new float[numAnimatedComponents] );
				writeCursor = 0;
				continue;
			}
			else if ( t.StartsWith( "}" ) )
			{
				inHierarchy = false;
				inBaseframe = false;
				inFrame = false;
				continue;
			}

			if ( inHierarchy )
			{
				var p = t.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
				hierarchy.Add( (int.Parse( p[1] ), int.Parse( p[2] ), int.Parse( p[3] )) );
			}
			else if ( inBaseframe )
			{
				int s0 = t.IndexOf( '(' ); int e0 = t.IndexOf( ')', s0 + 1 );
				var pos = t.Substring( s0 + 1, e0 - s0 - 1 ).Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
				int s1 = t.IndexOf( '(', e0 + 1 ); int e1 = t.IndexOf( ')', s1 + 1 );
				var rot = t.Substring( s1 + 1, e1 - s1 - 1 ).Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );

				var pVec = new Vector3(
					float.Parse( pos[0], CultureInfo.InvariantCulture ),
					float.Parse( pos[1], CultureInfo.InvariantCulture ),
					float.Parse( pos[2], CultureInfo.InvariantCulture ) );

				var rQuat = new Vector3(
					float.Parse( rot[0], CultureInfo.InvariantCulture ),
					float.Parse( rot[1], CultureInfo.InvariantCulture ),
					float.Parse( rot[2], CultureInfo.InvariantCulture ) );

				baseFrames.Add( (pVec, rQuat) );
			}
			else if ( inFrame && currentFrame >= 0 )
			{
				var values = t.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
				for ( int i = 0; i < values.Length; i++ )
					frameData[currentFrame][writeCursor++] = float.Parse( values[i], CultureInfo.InvariantCulture );
			}
		}

		var frames = new Transform[numFrames][];

		for ( int frameIndex = 0; frameIndex < numFrames; frameIndex++ )
		{
			var transforms = new Transform[numJoints];

			for ( int i = 0; i < numJoints; i++ )
			{
				var (parent, flags, startIndex) = hierarchy[i];
				var pos = baseFrames[i].pos;
				var rot = baseFrames[i].rot;

				int index = startIndex;
				if ( (flags & 1) != 0 ) pos.x = frameData[frameIndex][index++];
				if ( (flags & 2) != 0 ) pos.y = frameData[frameIndex][index++];
				if ( (flags & 4) != 0 ) pos.z = frameData[frameIndex][index++];
				if ( (flags & 8) != 0 ) rot.x = frameData[frameIndex][index++];
				if ( (flags & 16) != 0 ) rot.y = frameData[frameIndex][index++];
				if ( (flags & 32) != 0 ) rot.z = frameData[frameIndex][index++];

				transforms[i] = new Transform( pos, ParseOrientation( rot.x, rot.y, rot.z ) );
			}

			frames[frameIndex] = transforms;
		}
		return frames;
	}

	private Mesh ParseMd5Mesh( string text, ModelBuilder builder )
	{
		var joints = new List<Md5Joint>();
		var vertices = new List<Md5Vertex>();
		var weights = new List<Md5Weight>();
		var triangles = new List<Md5Triangle>();
		var inJoints = false;
		var inMesh = false;
		var shaderName = string.Empty;

		foreach ( var raw in text.Split( '\n' ) )
		{
			var t = raw.Trim();
			if ( string.IsNullOrWhiteSpace( t ) ) continue;
			if ( t.StartsWith( "joints" ) ) { inJoints = true; continue; }
			if ( t.StartsWith( "mesh" ) ) { inMesh = true; continue; }
			if ( t.StartsWith( "}" ) ) { inJoints = false; inMesh = false; continue; }

			if ( inJoints )
			{
				var p = t.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
				if ( p.Length < 11 ) continue;

				var pos = new Vector3(
					float.Parse( p[3], CultureInfo.InvariantCulture ),
					float.Parse( p[4], CultureInfo.InvariantCulture ),
					float.Parse( p[5], CultureInfo.InvariantCulture ) );

				var orient = ParseOrientation(
					float.Parse( p[8], CultureInfo.InvariantCulture ),
					float.Parse( p[9], CultureInfo.InvariantCulture ),
					float.Parse( p[10], CultureInfo.InvariantCulture ) );

				joints.Add( new Md5Joint
				{
					Name = p[0].Trim( '"' ),
					Parent = int.Parse( p[1] ),
					Position = pos,
					Orientation = orient.Normal
				} );
			}
			else if ( inMesh )
			{
				if ( t.StartsWith( "shader" ) )
				{
					int start = t.IndexOf( '"' ) + 1;
					int end = t.LastIndexOf( '"' );
					shaderName = t[start..end];
				}
				else if ( t.StartsWith( "vert" ) )
				{
					var s = t.IndexOf( '(' );
					var e = t.IndexOf( ')' );
					var uv = t.Substring( s + 1, e - s - 1 )
							   .Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
					var parts = t.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );

					vertices.Add( new Md5Vertex
					{
						UV = new Vector2(
							float.Parse( uv[0], CultureInfo.InvariantCulture ),
							float.Parse( uv[1], CultureInfo.InvariantCulture ) ),
						StartWeight = int.Parse( parts[^2] ),
						WeightCount = int.Parse( parts[^1] )
					} );
				}
				else if ( t.StartsWith( "tri" ) )
				{
					var p = t.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
					triangles.Add( new Md5Triangle
					{
						Index0 = int.Parse( p[2] ),
						Index1 = int.Parse( p[3] ),
						Index2 = int.Parse( p[4] )
					} );
				}
				else if ( t.StartsWith( "weight" ) )
				{
					var p = t.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
					var s = t.IndexOf( '(' );
					var e = t.IndexOf( ')' );
					var posTokens = t.Substring( s + 1, e - s - 1 )
									 .Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );

					var pos = new Vector3(
						float.Parse( posTokens[0], CultureInfo.InvariantCulture ),
						float.Parse( posTokens[1], CultureInfo.InvariantCulture ),
						float.Parse( posTokens[2], CultureInfo.InvariantCulture ) );

					weights.Add( new Md5Weight
					{
						Joint = int.Parse( p[2] ),
						Bias = float.Parse( p[3], CultureInfo.InvariantCulture ),
						Position = pos
					} );
				}
			}
		}

		var positions = new Vector3[vertices.Count];
		for ( int i = 0; i < vertices.Count; i++ )
		{
			var v = vertices[i];
			var pos = Vector3.Zero;
			for ( int j = 0; j < v.WeightCount; j++ )
			{
				var w = weights[v.StartWeight + j];
				var joint = joints[w.Joint];
				pos += (joint.Position + joint.Orientation * w.Position) * w.Bias;
			}
			positions[i] = pos;
		}

		var normals = new Vector3[vertices.Count];
		foreach ( var tri in triangles )
		{
			var n = Vector3.Cross(
				positions[tri.Index2] - positions[tri.Index0],
				positions[tri.Index1] - positions[tri.Index0] ).Normal;
			normals[tri.Index0] += n;
			normals[tri.Index1] += n;
			normals[tri.Index2] += n;
		}
		for ( int i = 0; i < normals.Length; i++ ) normals[i] = normals[i].Normal;

		var verts = new SkinnedVertex[vertices.Count];
		Span<byte> bones = stackalloc byte[4];
		Span<int> fractions = stackalloc int[4];
		for ( int i = 0; i < vertices.Count; i++ )
		{
			var vertex = vertices[i];
			bones.Clear();
			fractions.Clear();
			int sum = 0, strongest = 0;
			for ( int j = 0; j < Math.Min( 4, vertex.WeightCount ); j++ )
			{
				var weight = weights[vertex.StartWeight + j];
				bones[j] = (byte)weight.Joint;
				fractions[j] = (int)(weight.Bias * 255f + 0.5f);
				sum += fractions[j];
				if ( fractions[j] > fractions[strongest] ) strongest = j;
			}
			fractions[strongest] += 255 - sum;

			var blendIndices = new Color32( bones[0], bones[1], bones[2], bones[3] );
			var blendWeights = new Color32( (byte)fractions[0], (byte)fractions[1], (byte)fractions[2], (byte)fractions[3] );
			verts[i] = new SkinnedVertex( positions[i], normals[i], Vector3.Zero, vertex.UV, blendIndices, blendWeights );
		}

		var indices = new int[triangles.Count * 3];
		for ( int i = 0; i < triangles.Count; i++ )
		{
			var tri = triangles[i];
			indices[i * 3] = tri.Index2;
			indices[i * 3 + 1] = tri.Index1;
			indices[i * 3 + 2] = tri.Index0;
		}

		var boneBounds = new BBox[joints.Count];
		foreach ( var weight in weights )
			if ( weight.Bias > 0 ) boneBounds[weight.Joint] = boneBounds[weight.Joint].AddPoint( weight.Position );

		for ( int i = 0; i < joints.Count; i++ )
		{
			var j = joints[i];
			builder.AddBone( j.Name, j.Position, j.Orientation, boneBounds[i], j.Parent >= 0 ? joints[j.Parent].Name : null );
		}

		var material = Material.Load( $"{Path}/{shaderName}.vmat" );

		var mesh = new Mesh( material );
		mesh.CreateVertexBuffer<SkinnedVertex>( verts.Length, verts );
		mesh.CreateIndexBuffer( indices.Length, indices );
		mesh.Bounds = BBox.FromPoints( positions );
		return mesh;
	}

	private static Rotation ParseOrientation( float x, float y, float z )
	{
		var w = MathF.Sqrt( MathF.Max( 0, 1.0f - (x * x + y * y + z * z) ) );
		return new Rotation( x, y, z, -w );
	}

	private struct Md5Joint { public string Name; public int Parent; public Vector3 Position; public Rotation Orientation; }
	private struct Md5Weight { public int Joint; public float Bias; public Vector3 Position; }
	private struct Md5Vertex { public Vector2 UV; public int StartWeight; public int WeightCount; }
	private struct Md5Triangle { public int Index0, Index1, Index2; }
}

[StructLayout( LayoutKind.Sequential )]
file struct SkinnedVertex( Vector3 position, Vector3 normal, Vector3 tangent, Vector2 texcoord, Color32 blendIndices, Color32 blendWeights )
{
	[VertexLayout.Position]
	public Vector3 position = position;

	[VertexLayout.Normal]
	public Vector3 normal = normal;

	[VertexLayout.Tangent]
	public Vector3 tangent = tangent;

	[VertexLayout.TexCoord]
	public Vector2 texcoord = texcoord;

	[VertexLayout.BlendIndices]
	public Color32 blendIndices = blendIndices;

	[VertexLayout.BlendWeight]
	public Color32 blendWeights = blendWeights;
}
