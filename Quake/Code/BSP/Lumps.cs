using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Quake.BSP;

[Flags]
internal enum SurfaceFlags
{
	PlaneBack = 2,
	DrawSky = 4,
	DrawSprite = 8,
	DrawTurb = 0x10,
	DrawTiled = 0x20,
	DrawBackground = 0x40,
	Underwater = 0x80,
	NoTexture = 0x100,
	DrawFence = 0x200,
	DrawLava = 0x400,
	DrawSlime = 0x800,
	DrawTele = 0x1000,
	DrawWater = 0x2000
}

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct Plane
{
	public readonly Vector3 Normal;
	public readonly float Distance;
	public readonly int Type;
}

internal readonly record struct MipTexture( string Name, int Width, int Height, byte[] Pixels );

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct TexInfo
{
	public readonly Vector3 S;
	public readonly float OffsetS;
	public readonly Vector3 T;
	public readonly float OffsetT;
	public readonly uint MipTex;
	public readonly uint Flags;
}

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct Face
{
	public readonly uint Plane;
	public readonly uint PlaneSide;
	public readonly uint FirstEdge;
	public readonly uint EdgeCount;
	public readonly uint TextureInfo;

	public readonly byte Style0;
	public readonly byte Style1;
	public readonly byte Style2;
	public readonly byte Style3;

	public readonly int LightmapOffset;

	public Face( uint plane, uint planeSide, uint firstEdge, uint edgeCount, uint textureInfo, byte style0, byte style1, byte style2, byte style3, int lightmapOffset )
	{
		Plane = plane;
		PlaneSide = planeSide;
		FirstEdge = firstEdge;
		EdgeCount = edgeCount;
		TextureInfo = textureInfo;
		Style0 = style0;
		Style1 = style1;
		Style2 = style2;
		Style3 = style3;
		LightmapOffset = lightmapOffset;
	}
}

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct Edge
{
	public readonly uint Vertex0;
	public readonly uint Vertex1;

	public Edge( uint vertex0, uint vertex1 )
	{
		Vertex0 = vertex0;
		Vertex1 = vertex1;
	}
}

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct Model
{
	public readonly Vector3 Mins;
	public readonly Vector3 Maxs;
	public readonly Vector3 Origin;

	public readonly uint HeadNode0;
	public readonly uint HeadNode1;
	public readonly uint HeadNode2;
	public readonly uint HeadNode3;

	public readonly int VisLeafCount;
	public readonly int FirstFace;
	public readonly int FaceCount;
}

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct Lump
{
	public readonly int Offset;
	public readonly int Length;

	public Lump( int offset, int length )
	{
		Offset = offset;
		Length = length;
	}

	public int Count( int stride )
	{
		if ( Length % stride != 0 ) throw new InvalidDataException( $"Incomplete {stride}-byte BSP record at lump offset {Offset}." );
		return Length / stride;
	}

	public static Lump ReadFromStream( BinaryReader reader )
	{
		int offset = reader.ReadInt32();
		int length = reader.ReadInt32();
		if ( offset < 0 || length < 0 || (long)offset + length > reader.BaseStream.Length )
			throw new InvalidDataException( $"BSP lump at {offset} with length {length} exceeds the file." );
		return new Lump( offset, length );
	}
}

[StructLayout( LayoutKind.Sequential, Pack = 1 )]
internal readonly struct Header
{
	public readonly int Version;

	public readonly Lump Entities;
	public readonly Lump Planes;
	public readonly Lump Textures;
	public readonly Lump Vertices;
	public readonly Lump Visibility;
	public readonly Lump Nodes;
	public readonly Lump TexInfo;
	public readonly Lump Faces;
	public readonly Lump Lighting;
	public readonly Lump ClipNodes;
	public readonly Lump Leafs;
	public readonly Lump MarkSurfaces;
	public readonly Lump Edges;
	public readonly Lump SurfEdges;
	public readonly Lump Models;

	public Header(
		int version,
		Lump entities,
		Lump planes,
		Lump textures,
		Lump vertices,
		Lump visibility,
		Lump nodes,
		Lump texInfo,
		Lump faces,
		Lump lighting,
		Lump clipNodes,
		Lump leafs,
		Lump markSurfaces,
		Lump edges,
		Lump surfEdges,
		Lump models )
	{
		Version = version;
		Entities = entities;
		Planes = planes;
		Textures = textures;
		Vertices = vertices;
		Visibility = visibility;
		Nodes = nodes;
		TexInfo = texInfo;
		Faces = faces;
		Lighting = lighting;
		ClipNodes = clipNodes;
		Leafs = leafs;
		MarkSurfaces = markSurfaces;
		Edges = edges;
		SurfEdges = surfEdges;
		Models = models;
	}

	public static Header ReadFromStream( BinaryReader reader )
	{
		int version = reader.ReadInt32();

		var entities = Lump.ReadFromStream( reader );
		var planes = Lump.ReadFromStream( reader );
		var textures = Lump.ReadFromStream( reader );
		var vertices = Lump.ReadFromStream( reader );
		var visibility = Lump.ReadFromStream( reader );
		var nodes = Lump.ReadFromStream( reader );
		var texInfo = Lump.ReadFromStream( reader );
		var faces = Lump.ReadFromStream( reader );
		var lighting = Lump.ReadFromStream( reader );
		var clipNodes = Lump.ReadFromStream( reader );
		var leafs = Lump.ReadFromStream( reader );
		var markSurfaces = Lump.ReadFromStream( reader );
		var edges = Lump.ReadFromStream( reader );
		var surfEdges = Lump.ReadFromStream( reader );
		var models = Lump.ReadFromStream( reader );

		return new Header(
			version,
			entities,
			planes,
			textures,
			vertices,
			visibility,
			nodes,
			texInfo,
			faces,
			lighting,
			clipNodes,
			leafs,
			markSurfaces,
			edges,
			surfEdges,
			models );
	}
}

internal partial class File
{
	public Header Header { get; private set; }
	public Plane[] Planes { get; private set; }
	public MipTexture[] Textures { get; private set; }
	public Vector3[] Vertices { get; private set; }
	public TexInfo[] TexInfos { get; private set; }
	public Face[] Faces { get; private set; }
	public Edge[] Edges { get; private set; }
	public int[] SurfEdges { get; private set; }
	public Model[] Models { get; private set; }
	public byte[] LightmapData { get; private set; }
	public List<ObjectEntry> Entities { get; private set; } = [];

	public File( Stream stream, bool readLiquids = false )
	{
		stream.Seek( 0, SeekOrigin.Begin );
		using var reader = new BinaryReader( stream );

		Header = Header.ReadFromStream( reader );

		bool bsp2;
		switch ( Header.Version )
		{
			case 29:
				bsp2 = false;
				break;
			case Bsp2Magic:
			case Bsp2psbMagic:
				bsp2 = true;
				break;
			default:
				throw new ArgumentException( "Not a Quake 1 BSP file" );
		}

		Planes = ReadLump<Plane>( stream, Header.Planes );
		Vertices = ReadLump<Vector3>( stream, Header.Vertices );
		TexInfos = ReadLump<TexInfo>( stream, Header.TexInfo );
		Faces = ReadFaces( stream, bsp2 );
		Edges = ReadEdges( stream, bsp2 );
		SurfEdges = ReadLump<int>( stream, Header.SurfEdges );
		Models = ReadLump<Model>( stream, Header.Models );
		if ( readLiquids && Models.Length > 0 ) ReadLiquids( reader );

		LoadTextures( reader );
		LoadLightmaps( stream );

		var entityData = new byte[Header.Entities.Length];
		stream.Seek( Header.Entities.Offset, SeekOrigin.Begin );
		stream.ReadExactly( entityData );
		ParseEntities( Encoding.UTF8.GetString( entityData ) );
	}

	private void LoadLightmaps( Stream stream )
	{
		var lumpInfo = Header.Lighting;
		LightmapData = new byte[lumpInfo.Length];
		stream.Seek( lumpInfo.Offset, SeekOrigin.Begin );
		stream.ReadExactly( LightmapData, 0, lumpInfo.Length );
	}

	private void LoadTextures( BinaryReader reader )
	{
		var lumpInfo = Header.Textures;

		reader.BaseStream.Seek( lumpInfo.Offset, SeekOrigin.Begin );
		if ( lumpInfo.Length == 0 ) { Textures = []; return; }
		var textureCount = reader.ReadInt32();
		if ( textureCount < 0 || textureCount > (lumpInfo.Length - 4) / 4 )
			throw new InvalidDataException( "Invalid BSP texture directory." );

		var offsets = new int[textureCount];
		for ( int i = 0; i < offsets.Length; i++ ) offsets[i] = reader.ReadInt32();

		Textures = new MipTexture[textureCount];
		for ( int i = 0; i < offsets.Length; i++ )
		{
			var offset = offsets[i];
			if ( offset < 0 )
			{
				Textures[i] = new( $"__missing_{i}", 1, 1, [0] );
				continue;
			}
			if ( offset > lumpInfo.Length - 40 )
				throw new InvalidDataException( "BSP texture header exceeds texture lump." );

			reader.BaseStream.Position = (long)lumpInfo.Offset + offset;
			var bytes = reader.ReadBytes( 16 );
			var end = Array.IndexOf( bytes, (byte)0 );
			var name = Encoding.Latin1.GetString( bytes, 0, end < 0 ? bytes.Length : end );
			var width = reader.ReadInt32();
			var height = reader.ReadInt32();
			var pixelOffset = reader.ReadUInt32();
			long count = (long)width * height;
			if ( width <= 0 || height <= 0 || count > int.MaxValue / 4 || (long)offset + pixelOffset + count > lumpInfo.Length )
				throw new InvalidDataException( $"Invalid BSP texture dimensions or offset for '{name}'." );

			reader.BaseStream.Position = (long)lumpInfo.Offset + offset + pixelOffset;
			var pixels = new byte[(int)count];
			reader.BaseStream.ReadExactly( pixels );
			Textures[i] = new( name, width, height, pixels );
		}
	}

	private const int Bsp2Magic = 0x32505342;   // "BSP2"
	private const int Bsp2psbMagic = 0x42535032; // "2PSB"

	private Edge[] ReadEdges( Stream stream, bool bsp2 )
	{
		var lump = Header.Edges;
		var stride = bsp2 ? 8 : 4;
		var count = lump.Count( stride );
		var edges = new Edge[count];

		var buffer = new byte[lump.Length];
		stream.Seek( lump.Offset, SeekOrigin.Begin );
		stream.ReadExactly( buffer );
		using var bs = ByteStream.CreateReader( buffer );

		for ( var i = 0; i < count; ++i )
		{
			edges[i] = bsp2
				? new Edge( bs.Read<uint>(), bs.Read<uint>() )
				: new Edge( bs.Read<ushort>(), bs.Read<ushort>() );
		}

		return edges;
	}

	private Face[] ReadFaces( Stream stream, bool bsp2 )
	{
		var lump = Header.Faces;
		var stride = bsp2 ? 28 : 20;
		var count = lump.Count( stride );
		var faces = new Face[count];

		var buffer = new byte[lump.Length];
		stream.Seek( lump.Offset, SeekOrigin.Begin );
		stream.ReadExactly( buffer );
		using var bs = ByteStream.CreateReader( buffer );

		for ( var i = 0; i < count; ++i )
		{
			uint plane, side, firstEdge, edgeCount, texInfo;

			if ( bsp2 )
			{
				plane = bs.Read<uint>();
				side = bs.Read<uint>();
				firstEdge = bs.Read<uint>();
				edgeCount = bs.Read<uint>();
				texInfo = bs.Read<uint>();
			}
			else
			{
				plane = bs.Read<ushort>();
				side = bs.Read<ushort>();
				firstEdge = bs.Read<uint>();
				edgeCount = bs.Read<ushort>();
				texInfo = bs.Read<ushort>();
			}

			var style0 = bs.Read<byte>();
			var style1 = bs.Read<byte>();
			var style2 = bs.Read<byte>();
			var style3 = bs.Read<byte>();
			var lightmapOffset = bs.Read<int>();

			faces[i] = new Face( plane, side, firstEdge, edgeCount, texInfo, style0, style1, style2, style3, lightmapOffset );
		}

		return faces;
	}

	private static T[] ReadLump<T>( Stream stream, Lump lumpInfo ) where T : unmanaged
	{
		var count = lumpInfo.Count( Unsafe.SizeOf<T>() );
		var items = new T[count];

		var buffer = new byte[lumpInfo.Length];
		stream.Seek( lumpInfo.Offset, SeekOrigin.Begin );
		stream.ReadExactly( buffer );
		using var bs = ByteStream.CreateReader( buffer );

		for ( var i = 0; i < count; ++i )
		{
			items[i] = bs.Read<T>();
		}

		return items;
	}

	private void ParseEntities( string content )
	{
		var text = content.AsSpan();
		var end = text.IndexOf( '\0' );
		if ( end >= 0 ) text = text[..end];

		Dictionary<string, string> fields = null;
		string key = null;
		while ( !(text = text.TrimStart()).IsEmpty )
		{
			switch ( text[0] )
			{
				case '{':
					fields = [];
					key = null;
					break;
				case '}':
					if ( fields is not null ) Entities.Add( new ObjectEntry( fields ) );
					fields = null;
					break;
				case '"':
					text = text[1..];
					var quote = text.IndexOf( '"' );
					if ( quote < 0 ) return;
					if ( fields is not null )
					{
						if ( key is null ) key = text[..quote].Trim().ToString();
						else
						{
							// Both spellings assign the same Quake entity field in file order.
							if ( key == "angle" ) fields.Remove( "angles" );
							else if ( key == "angles" ) fields.Remove( "angle" );
							fields[key] = text[..quote].ToString();
							key = null;
						}
					}
					text = text[quote..];
					break;
				case '/' when text.StartsWith( "//" ):
					var newline = text.IndexOfAny( '\r', '\n' );
					if ( newline < 0 ) return;
					text = text[newline..];
					continue;
			}
			text = text[1..];
		}
	}
	internal readonly struct ObjectEntry
	{
		public string TypeName { get; init; }
		public string TargetName { get; init; }
		public string ParentName { get; init; }
		public Vector3 Position { get; init; }
		public Angles Angles { get; init; }
		public Rotation Rotation { get; init; }
		public Vector3 Scales { get; init; }
		public Transform Transform { get; init; }

		private readonly Dictionary<string, string> KeyValues;

		internal ObjectEntry( Dictionary<string, string> keyValues )
		{
			KeyValues = keyValues;
			TypeName = GetValueString( "classname", null );
			TargetName = GetValueString( "targetname", null );
			ParentName = GetValueString( "parentname", null );
			Position = GetValue<Vector3>( "origin" );
			Angles = TryGetValue<Angles>( "angles", out var angles ) ? angles : new Angles( 0, GetValue<float>( "angle" ), 0 );
			Scales = GetValue( "scales", Vector3.One );
			Rotation = Rotation.From( Angles );
			Transform = new( Position, Rotation, Scales );
		}

		private string GetValueString( string key, string defaultValue )
		{
			if ( KeyValues.TryGetValue( key, out var value ) )
			{
				return value;
			}

			return defaultValue;
		}

		private static T ParseValue<T>( string value )
		{
			if ( typeof( T ) != typeof( int ) ) return (T)value.ToType( typeof( T ) );

			// Map fields may have trailing text after their numeric value.
			var text = value.AsSpan().TrimStart();
			int end = text[0] is '+' or '-' ? 1 : 0;
			while ( end < text.Length && char.IsAsciiDigit( text[end] ) ) end++;
			int.TryParse( text[..end], System.Globalization.NumberStyles.AllowLeadingSign,
				System.Globalization.CultureInfo.InvariantCulture, out int number );
			return (T)(object)number;
		}

		public readonly T GetValue<T>( string key, T defaultValue = default )
		{
			var value = GetValueString( key, null );
			if ( string.IsNullOrWhiteSpace( value ) )
				return defaultValue;

			return ParseValue<T>( value );
		}

		public readonly bool TryGetValue<T>( string key, out T outValue )
		{
			var value = GetValueString( key, null );
			if ( string.IsNullOrWhiteSpace( value ) )
			{
				outValue = default;
				return false;
			}

			outValue = ParseValue<T>( value );
			return true;
		}

		public readonly string GetString( string key, string defaultValue = default )
		{
			return GetValueString( key, defaultValue );
		}
	}
}

