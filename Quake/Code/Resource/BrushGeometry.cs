using System;
using System.Runtime.InteropServices;

namespace Quake;

internal sealed partial class BrushGeometry( GameMount host, string pakDir, string fileName, bool hasSkybox, int maxPageSize = 4096, string variant = null )
{
	internal PhysicsGroupDescription WorldPhysics { get; private set; }
	private Texture[] Textures;
	private Texture[] FullbrightTextures;
	private readonly Dictionary<(int Tex, int Page), Material> _materials = [];

	private readonly List<Texture[]> _lightmapPages = [];
	private Texture _lightstyleTex;
	private FaceSurface[] Surfaces;

	internal void ReleaseFaceSurfaces() => Surfaces = null;

	private float _waterAlpha = 1.0f;
	private float _lavaAlpha = 1.0f;
	private float _slimeAlpha = 1.0f;
	private float _teleAlpha = 1.0f;

	private const int WaterPage = -1;
	private const int SkyPage = -2;

	private readonly Dictionary<int, (Texture Solid, Texture Alpha)> _skyLayers = [];
	private readonly Dictionary<string, int> alternateFrames = new( StringComparer.OrdinalIgnoreCase );
	private readonly Dictionary<int, int> frameCounts = [];

	struct FaceSurface
	{
		public float umin;
		public float vmin;
		public Vector2 offset;
		public Vector2 size;
		public int page;
	}

	internal readonly record struct Part( BSP.Model Model, Vector3 Offset, bool Solid );

	internal Model BuildWorldModel( Quake.BSP.File file, GameObject world = null, string resourcePath = null, List<Part> parts = null )
	{
		ParseLiquidAlphas( file );

		const int MaxLength = 64;
		int styleCount = DefaultLightstyles.Length;
		var byteData = new byte[MaxLength * 3 * 4];
		for ( int styleIndex = 0; styleIndex < styleCount; styleIndex++ )
		{
			int row = styleIndex / 4;
			int channel = styleIndex % 4;

			var style = DefaultLightstyles[styleIndex];

			int start = row * MaxLength * 4 + channel;
			for ( int frame = 0; frame < style.Length; frame++ )
				byteData[start + frame * 4] = (byte)style[frame];
			// The final column stores each pattern's period in 10 Hz ticks.
			byteData[start + (MaxLength - 1) * 4] = (byte)style.Length;
		}

		var lightstyleTex = Texture.Create( MaxLength, 3, ImageFormat.RGBA8888 )
			.WithData( byteData )
			.Finish();

		_lightstyleTex = lightstyleTex;

		var litPath = System.IO.Path.ChangeExtension( fileName, ".lit" );
		var litData = host.GetFileBytes( pakDir, litPath );
		var palette = host.GetPalette( pakDir );

		var textureCount = file.Textures.Length;
		if ( palette is null && textureCount > 0 )
			throw new Exception( "Missing palette.lmp" );

		var faceUvs = resourcePath is null ? null : new BBox[file.Faces.Length];
		CreateSurfaces( file, litData, faceUvs );
		if ( faceUvs is not null ) PadBrushTextures( file, faceUvs );
		if ( world.IsValid() ) AddLightProbes( world, file, litData );

		var decoded = new byte[textureCount][];
		var masks = new byte[textureCount][];
		var dims = new (int Width, int Height)[textureCount];

		Sandbox.Utility.Parallel.For( 0, textureCount, i =>
		{
			var t = file.Textures[i];
			int w = t.Width;
			int h = t.Height;
			var pixelCount = w * h;
			var textureData = new byte[pixelCount * 4];
			byte[] maskData = null;
			var textureIndices = file.Textures[i].Pixels;
			bool cutout = t.Name.StartsWith( '{' );

			for ( int j = 0; j < pixelCount; ++j )
			{
				var index = textureIndices[j];
				if ( cutout && index == 255 )
					continue;

				textureData[(j * 4) + 0] = palette[(index * 3) + 0];
				textureData[(j * 4) + 1] = palette[(index * 3) + 1];
				textureData[(j * 4) + 2] = palette[(index * 3) + 2];
				textureData[(j * 4) + 3] = 255;

				if ( index >= 224 )
				{
					maskData ??= new byte[pixelCount];
					maskData[j] = 255;
				}
			}

			decoded[i] = textureData;
			masks[i] = maskData;
			dims[i] = (w, h);
		} );

		var names = file.Textures.Select( t => t.Name ).ToArray();
		var sequences = Enumerable.Range( 0, textureCount ).Where( i => names[i].Length > 2 && names[i][0] == '+' )
			.GroupBy( i => (char.IsAsciiDigit( names[i][1] ), names[i][2..].ToUpperInvariant()) );
		Textures = new Texture[textureCount];
		FullbrightTextures = new Texture[textureCount];
		void Upload( int index, byte[] color, byte[] mask, int frames )
		{
			var (w, h) = dims[index];
			int mips = (int)Math.Log2( Math.Max( 1, Math.Min( w, h ) ) ) + 1;
			Textures[index] = Texture.Create( w, h * frames, ImageFormat.RGBA8888 ).WithData( color ).WithMips( mips ).Finish();
			FullbrightTextures[index] = mask is null ? Texture.Black : Texture.Create( w, h * frames, ImageFormat.A8 ).WithData( mask ).WithMips( mips ).Finish();
		}
		foreach ( var sequence in sequences )
		{
			var ordered = sequence.OrderBy( i => char.ToUpperInvariant( names[i][1] ) ).ToArray();
			int first = ordered[0];
			char start = sequence.Key.Item1 ? '0' : 'A';
			if ( ordered.Length is < 2 or > 10 || ordered.Where( (i, n) =>
				char.ToUpperInvariant( names[i][1] ) != start + n || dims[i] != dims[first] ).Any() ) continue;
			var (width, height) = dims[first];
			if ( (long)height * ordered.Length > 16384 || (long)decoded[first].Length * ordered.Length > Array.MaxLength ) continue;
			int pixels = width * height;
			var color = new byte[pixels * 4 * ordered.Length];
			var mask = ordered.Any( i => masks[i] is not null ) ? new byte[pixels * ordered.Length] : null;
			for ( int n = 0; n < ordered.Length; n++ )
			{
				int i = ordered[n];
				decoded[i].CopyTo( color, n * pixels * 4 );
				masks[i]?.CopyTo( mask, n * pixels );
			}
			Upload( first, color, mask, ordered.Length );
			foreach ( var i in ordered )
			{
				Textures[i] = Textures[first];
				FullbrightTextures[i] = FullbrightTextures[first];
				frameCounts[i] = ordered.Length;
			}
		}
		for ( int i = 0; i < textureCount; ++i )
		{
			if ( Textures[i] is null ) Upload( i, decoded[i], masks[i], 1 );
			var (w, h) = dims[i];

			var name = names[i];
			if ( name.StartsWith( "+a", StringComparison.OrdinalIgnoreCase ) ) alternateFrames[name[2..]] = i;
			if ( IsSkyTexture( name ) )
				_skyLayers[i] = CreateSkyLayers( file.Textures[i].Pixels, palette, w, h );
		}

		return CreateModel( file, file.Models[0], resourcePath ?? WorldModelName, world: world, parts: parts );
	}

	private Material GetMaterial( Quake.BSP.File file, int texIndex, int page )
	{
		var key = (texIndex, page);
		if ( _materials.TryGetValue( key, out var material ) )
			return material;

		var name = file.Textures[texIndex].Name;
		material = Material.Create( $"{name}_{texIndex}_{page}", "shaders/quake/generic.shader" );
		material.Set( "Color", Textures[texIndex] );
		material.Set( "Fullbright", FullbrightTextures[texIndex] );
		if ( frameCounts.TryGetValue( texIndex, out var count ) ) material.Set( "g_flFrames", (float)count );

		var lightmaps = _lightmapPages[page];
		material.Attributes.Set( "NeedsLightProbe", false );
		material.Set( "LightmapR", lightmaps[0] );
		material.Set( "LightmapG", lightmaps[1] );
		material.Set( "LightmapB", lightmaps[2] );
		material.Set( "LightstyleTex", _lightstyleTex );

		_materials[key] = material;
		return material;
	}

	private static bool IsSkyTexture( string name ) => name.StartsWith( "sky", StringComparison.OrdinalIgnoreCase );

	/// <summary>
	/// Sky textures are twice as wide as they are tall: the right half is the opaque background
	/// layer and the left half scrolls over it at double speed, with palette index 0 acting as
	/// the transparent colour. Same split as R_InitSky.
	/// </summary>
	private static (Texture Solid, Texture Alpha) CreateSkyLayers( byte[] indices, byte[] palette, int width, int height )
	{
		var half = width / 2;
		var background = new byte[half * height * 4];
		var clouds = new byte[half * height * 4];

		for ( var y = 0; y < height; ++y )
		{
			var src = y * width;
			var dst = y * half * 4;

			for ( var x = 0; x < half; ++x, dst += 4 )
			{
				WritePixel( background, dst, indices[src + half + x], 255 );

				var index = indices[src + x];
				WritePixel( clouds, dst, index, index == 0 ? (byte)0 : (byte)255 );
			}
		}

		return (CreateLayer( background ), CreateLayer( clouds ));

		void WritePixel( byte[] data, int offset, byte index, byte alpha )
		{
			data[offset + 0] = palette[(index * 3) + 0];
			data[offset + 1] = palette[(index * 3) + 1];
			data[offset + 2] = palette[(index * 3) + 2];
			data[offset + 3] = alpha;
		}

		Texture CreateLayer( byte[] data ) => Texture
			.Create( half, height, ImageFormat.RGBA8888 )
			.WithData( data )
			.Finish();
	}

	private Material GetSkyMaterial( Quake.BSP.File file, int texIndex )
	{
		var key = (texIndex, SkyPage);
		if ( _materials.TryGetValue( key, out var material ) )
			return material;

		var name = file.Textures[texIndex].Name;
		var layers = _skyLayers[texIndex];

		material = Material.Create( $"{name}_{texIndex}_sky", "shaders/quake/sky.shader" );
		material.Set( "SolidLayer", layers.Solid );
		material.Set( "AlphaLayer", layers.Alpha );

		_materials[key] = material;
		return material;
	}

	private Material GetWaterMaterial( Quake.BSP.File file, int texIndex )
	{
		var key = (texIndex, WaterPage);
		if ( _materials.TryGetValue( key, out var material ) )
			return material;

		var name = file.Textures[texIndex].Name;
		material = Material.Create( $"{name}_{texIndex}_water", "shaders/quake/water.shader" );
		material.Set( "Color", Textures[texIndex] );
		var alpha = Math.Clamp( LiquidAlpha( name ), 0f, 1f );
		material.SetFeature( "F_TRANSLUCENT", alpha < 1f ? 1 : 0 );
		material.Set( "g_flAlpha", alpha );

		_materials[key] = material;
		return material;
	}

	private float LiquidAlpha( string name )
	{
		if ( name.Contains( "lava", StringComparison.OrdinalIgnoreCase ) )
			return _lavaAlpha;
		if ( name.Contains( "slime", StringComparison.OrdinalIgnoreCase ) )
			return _slimeAlpha;
		if ( name.Contains( "tele", StringComparison.OrdinalIgnoreCase ) )
			return _teleAlpha;
		return _waterAlpha;
	}

	private void ParseLiquidAlphas( Quake.BSP.File file )
	{
		foreach ( var entity in file.Entities )
		{
			if ( entity.TypeName != "worldspawn" )
				continue;

			bool stock = string.Equals( pakDir, "id1", StringComparison.OrdinalIgnoreCase )
				|| string.Equals( pakDir, "rerelease/id1", StringComparison.OrdinalIgnoreCase );
			float Alpha( string key, float stockDefault ) => entity.TryGetValue<float>( $"_{key}", out var alpha )
				? alpha : entity.GetValue( key, stock ? stockDefault : 1f );

			_waterAlpha = Alpha( "wateralpha", 0.666f );
			_lavaAlpha = Alpha( "lavaalpha", 0.85f );
			_slimeAlpha = Alpha( "slimealpha", 0.75f );
			_teleAlpha = Alpha( "telealpha", 0.666f );
			return;
		}
	}

	private static void PadBrushTextures( Quake.BSP.File file, BBox[] faceUvs )
	{
		// Some brush skins pack unrelated artwork immediately outside the UVs used by the mesh.
		// Extend the sampled texels through that gutter before generating mips.
		foreach ( var faces in Enumerable.Range( 0, file.Faces.Length ).GroupBy( i => file.TexInfos[file.Faces[i].TextureInfo].MipTex ) )
		{
			var tex = file.Textures[faces.Key];
			if ( tex.Name.StartsWith( '+' ) ) continue;
			var bounds = faces.Select( i => faceUvs[i] ).Aggregate( (a, b) => a.AddBBox( b ) );
			var xs = Border( bounds.Mins.x, bounds.Maxs.x, tex.Width );
			var ys = Border( bounds.Mins.y, bounds.Maxs.y, tex.Height );
			if ( xs is null && ys is null ) continue;
			for ( int y = 0; y < tex.Height; y++ )
				for ( int x = 0; x < tex.Width; x++ )
					tex.Pixels[y * tex.Width + x] = tex.Pixels[(ys?[y] ?? y) * tex.Width + (xs?[x] ?? x)];
		}

		static int[] Border( float min, float max, int size )
		{
			int first = (int)MathF.Floor( min ), count = (int)MathF.Ceiling( max ) - first;
			if ( count <= 0 || count >= size ) return null;
			first = (first % size + size) % size;
			var source = new int[size];
			for ( int i = 0; i < size; i++ )
			{
				int offset = (i - first + size) % size;
				source[i] = offset < count ? i : offset - count + 1 < size - offset ? (first + count - 1) % size : first;
			}
			return source;
		}
	}

	private void CreateSurfaces( Quake.BSP.File file, byte[] litData, BBox[] faceUvs )
	{
		Surfaces = new FaceSurface[file.Faces.Length];
		var faceCount = file.Faces.Length;

		Sandbox.Utility.Parallel.For( 0, faceCount, faceIndex =>
		{
			var bspFace = file.Faces[faceIndex];
			if ( bspFace.LightmapOffset < 0 && faceUvs is null ) return;
			var bspTexInfo = file.TexInfos[bspFace.TextureInfo];

			var umin = float.MaxValue;
			var vmin = float.MaxValue;
			var umax = float.MinValue;
			var vmax = float.MinValue;

			for ( var edgeIndex = 0; edgeIndex < bspFace.EdgeCount; ++edgeIndex )
			{
				var bspSurfEdge = file.SurfEdges[(int)(bspFace.FirstEdge + edgeIndex)];
				var vertex = file.Vertices[bspSurfEdge > 0 ? file.Edges[bspSurfEdge].Vertex0 : file.Edges[-bspSurfEdge].Vertex1];

				var u = (vertex.x * bspTexInfo.S.x) + (vertex.y * bspTexInfo.S.y) + (vertex.z * bspTexInfo.S.z) + bspTexInfo.OffsetS;
				var v = (vertex.x * bspTexInfo.T.x) + (vertex.y * bspTexInfo.T.y) + (vertex.z * bspTexInfo.T.z) + bspTexInfo.OffsetT;

				umin = MathF.Min( u, umin );
				vmin = MathF.Min( v, vmin );
				umax = MathF.Max( u, umax );
				vmax = MathF.Max( v, vmax );
			}

			if ( faceUvs is not null ) faceUvs[faceIndex] = new BBox( new Vector3( umin, vmin, 0 ), new Vector3( umax, vmax, 0 ) );

			if ( bspFace.LightmapOffset < 0 ) return;
			var minu = MathF.Floor( umin / 16.0f );
			var maxu = MathF.Ceiling( umax / 16.0f );
			var minv = MathF.Floor( vmin / 16.0f );
			var maxv = MathF.Ceiling( vmax / 16.0f );
			var lwidth = (int)(maxu - minu + 1);
			var lheight = (int)(maxv - minv + 1);

			Surfaces[faceIndex] = new FaceSurface
			{
				umin = minu * 16,
				vmin = minv * 16,
				size = new Vector2( lwidth, lheight ),
			};
		} );

		long luxels = 0;
		int longest = 1;
		foreach ( var surface in Surfaces )
		{
			int w = (int)surface.size.x, h = (int)surface.size.y;
			if ( w > maxPageSize || h > maxPageSize ) continue;
			luxels += (long)w * h;
			longest = Math.Max( longest, Math.Max( w, h ) );
		}

		int size = 1;
		while ( size < maxPageSize && (size < longest || (long)size * size < luxels) ) size *= 2;
		bool hasLit = HasColoredLighting( file, litData );
		var layeredTextures = new bool[file.Textures.Length];
		foreach ( var face in file.Faces )
			if ( face.LightmapOffset >= 0 && (face.Style1 != 255 || face.Style2 != 255 || face.Style3 != 255) )
				layeredTextures[file.TexInfos[face.TextureInfo].MipTex] = true;
		int Channels( int i ) => layeredTextures[file.TexInfos[file.Faces[i].TextureInfo].MipTex] ? 4 : 1;
		var faces = Enumerable.Range( 0, faceCount ).Where( i => file.Faces[i].LightmapOffset >= 0 ).OrderBy( Channels ).ThenByDescending( i => Surfaces[i].size.y ).ThenByDescending( i => Surfaces[i].size.x ).ToArray();
		if ( faces.Length == 0 ) _lightmapPages.Add( [Texture.Black, Texture.Black, Texture.Black] );
		for ( int first = 0; first < faces.Length; )
		{
			int channels = Channels( faces[first] );
			int x = 0, y = 0, rowHeight = 0, end = first;
			for ( ; end < faces.Length && Channels( faces[end] ) == channels; end++ )
			{
				ref var surface = ref Surfaces[faces[end]];
				int width = (int)surface.size.x, height = (int)surface.size.y;
				surface.page = _lightmapPages.Count;
				if ( width > size || height > size ) continue;
				if ( x + width > size ) { y += rowHeight; x = rowHeight = 0; }
				if ( y + height > size ) break;
				surface.offset = new Vector2( x, y );
				x += width;
				rowHeight = Math.Max( rowHeight, height );
			}

			int rows = Math.Max( 1, y + rowHeight );
			var lightmapData1 = new byte[size * rows * channels];
			var lightmapData2 = hasLit ? new byte[lightmapData1.Length] : null;
			var lightmapData3 = hasLit ? new byte[lightmapData1.Length] : null;
			for ( ; first < end; first++ )
			{
				int faceIndex = faces[first];
				var surface = Surfaces[faceIndex];
				int lwidth = (int)surface.size.x, lheight = (int)surface.size.y;
				if ( lwidth > size || lheight > size ) continue;
				int left = (int)surface.offset.x, atlasY = (int)surface.offset.y;
				var bspFace = file.Faces[faceIndex];
				long source = bspFace.LightmapOffset;
				for ( int slot = 0; slot < channels; slot++ )
				{
					if ( bspFace.Style( slot ) == 255 ) continue;
					for ( int row = 0; row < lheight; row++, source += lwidth )
					{
						int count = (int)Math.Clamp( file.LightmapData.Length - source, 0, lwidth );
						int dest = ((atlasY + row) * size + left) * channels + slot;
						if ( count == 0 ) continue;
						if ( !hasLit && channels == 1 )
						{
							file.LightmapData.AsSpan( (int)source, count ).CopyTo( lightmapData1.AsSpan( dest ) );
							continue;
						}
						for ( int col = 0; col < count; col++, dest += channels )
						{
							int sample = (int)source + col;
							if ( !hasLit ) { lightmapData1[dest] = file.LightmapData[sample]; continue; }
							int rgb = 8 + sample * 3;
							lightmapData1[dest] = litData[rgb];
							lightmapData2[dest] = litData[rgb + 1];
							lightmapData3[dest] = litData[rgb + 2];
						}
					}
				}
			}
			Texture Upload( byte[] data ) => Texture.Create( size, rows, channels == 1 ? ImageFormat.I8 : ImageFormat.RGBA8888 ).WithData( data ).Finish();
			var red = Upload( lightmapData1 );
			_lightmapPages.Add( [red, hasLit ? Upload( lightmapData2 ) : red, hasLit ? Upload( lightmapData3 ) : red] );
		}
	}

	internal static Vector3Int Cell( Vector3 point, int size ) => new( (int)MathF.Floor( point.x / size ), (int)MathF.Floor( point.y / size ), (int)MathF.Floor( point.z / size ) );

	private sealed class Fragment
	{
		internal readonly List<MapVertex> Vertices = [];
		internal readonly List<int> Indices = [];
		internal BBox Bounds = new() { Mins = float.MaxValue, Maxs = float.MinValue };
	}

	private readonly List<Model> aggregateModels = [];

	internal Model CreateModel( Quake.BSP.File file, Quake.BSP.Model bspModel, string modelName, Vector3 origin = default, bool switchable = false, GameObject world = null, List<Part> parts = null )
	{
		var meshes = new Dictionary<(int Tex, int Page), Dictionary<Vector3Int, Fragment>>();
		var collisionVertices = world.IsValid() ? null : new List<Vector3>();
		var collisionIndices = new List<int>();
		List<byte> collisionMaterials = null;

		var bounds = new BBox( bspModel.Mins - origin, bspModel.Maxs - origin );

		var faceBuffer = new Vector3[16];
		var vertexIds = new int[faceBuffer.Length];
		List<Vector3> translatedVertices = null;
		foreach ( var part in parts ?? [new( bspModel, default, true )] )
		for ( int faceIndex = part.Model.FirstFace; faceIndex < part.Model.FirstFace + part.Model.FaceCount; faceIndex++ )
		{
			var bspFace = file.Faces[faceIndex];
			var bspTexInfo = file.TexInfos[bspFace.TextureInfo];
			var tex = file.Textures[bspTexInfo.MipTex];

			var texIndex = (int)bspTexInfo.MipTex;
			var texName = tex.Name;
			var isSky = _skyLayers.ContainsKey( texIndex );
			var isLiquid = texName.Length > 0 && texName[0] == '*';

			if ( !isSky && !isLiquid && (bspTexInfo.Flags & 1) != 0 )
				continue;

			if ( bspFace.EdgeCount > faceBuffer.Length )
			{
				faceBuffer = new Vector3[bspFace.EdgeCount];
				vertexIds = new int[faceBuffer.Length];
			}
			var faceVertices = faceBuffer.AsSpan( 0, (int)bspFace.EdgeCount );
			for ( int i = 0; i < faceVertices.Length; i++ )
			{
				int edge = file.SurfEdges[(int)bspFace.FirstEdge + i];
				vertexIds[i] = (int)(edge > 0 ? file.Edges[edge].Vertex0 : file.Edges[-edge].Vertex1);
				faceVertices[i] = file.Vertices[vertexIds[i]] - origin;
			}
			var faceIndices = Mesh.TriangulatePolygon( faceVertices );
			if ( !isLiquid && part.Solid )
			{
				if ( isSky && collisionMaterials is null )
					collisionMaterials = new List<byte>( new byte[collisionIndices.Count / 3] );
				var positions = collisionVertices;
				if ( part.Offset != Vector3.Zero ) positions = translatedVertices ??= new( file.Vertices );
				int start = positions?.Count ?? 0;
				if ( part.Offset == Vector3.Zero ) positions?.AddRange( faceVertices );
				else foreach ( var point in faceVertices ) positions.Add( point + part.Offset );
				for ( int i = faceIndices.Length - 1; i >= 0; i-- )
					collisionIndices.Add( positions is null ? vertexIds[faceIndices[i]] : start + faceIndices[i] );
				if ( collisionMaterials is not null )
					for ( int i = 0; i < faceIndices.Length; i += 3 ) collisionMaterials.Add( isSky ? (byte)1 : (byte)0 );
			}

			if ( isSky && hasSkybox ) continue;

			var surface = Surfaces[faceIndex];
			var page = isLiquid ? WaterPage : isSky ? SkyPage : surface.page;
			var key = (texIndex, page);
			if ( faceIndices.Length == 0 ) continue;
			if ( !meshes.TryGetValue( key, out var cells ) ) meshes[key] = cells = [];
			var cell = world.IsValid() && (!isLiquid || LiquidAlpha( texName ) >= 1)
				? Cell( faceVertices[0] + part.Offset, 2048 ) : default;
			if ( !cells.TryGetValue( cell, out var fragment ) ) cells[cell] = fragment = new();
			var vertices = fragment.Vertices;
			var indices = fragment.Indices;

			var bspPlane = file.Planes[bspFace.Plane];
			var indexOffset = vertices.Count;

			var umin = surface.umin;
			var vmin = surface.vmin;
			var lx = surface.offset.x;
			var ly = surface.offset.y;
			var lightmap = _lightmapPages[surface.page][0];
			int atlasWidth = lightmap.Width, atlasHeight = lightmap.Height;
			var normal = (bspPlane.Normal * (bspFace.PlaneSide == 0 ? 1 : -1)).Normal;

			for ( var edgeIndex = 0; edgeIndex < faceVertices.Length; ++edgeIndex )
			{
				var position = faceVertices[edgeIndex];
				var vertex = position + origin;
				position += part.Offset;

				var u = (vertex.x * bspTexInfo.S.x) + (vertex.y * bspTexInfo.S.y) + (vertex.z * bspTexInfo.S.z) + bspTexInfo.OffsetS;
				var v = (vertex.x * bspTexInfo.T.x) + (vertex.y * bspTexInfo.T.y) + (vertex.z * bspTexInfo.T.z) + bspTexInfo.OffsetT;

				var uv = new Vector2( u, v );
				var tangent = bspTexInfo.S;

				uv = isLiquid ? (uv - new Vector2( bspTexInfo.OffsetS, bspTexInfo.OffsetT )) / 64f : uv / new Vector2( tex.Width, tex.Height );

				var uv2 = new Vector2( (float)(((double)u - umin + 8) / 16 + lx) / atlasWidth,
					(float)(((double)v - vmin + 8) / 16 + ly) / atlasHeight );

				vertices.Add( new MapVertex
				{
					position = position,
					normal = normal,
					tangent = tangent,
					texcoord = uv,
					texcoord2 = uv2,
					LightStyles = bspFace.LightmapOffset < 0 ? new Color32( 255, 255, 255, 255 ) : new Color32( bspFace.Style0, bspFace.Style1, bspFace.Style2, bspFace.Style3 ),
				} );

				fragment.Bounds = fragment.Bounds.AddPoint( position );
			}

			for ( int i = faceIndices.Length - 1; i >= 0; i-- )
				indices.Add( indexOffset + faceIndices[i] );
		}

		var builder = Model.Builder.WithName( modelName );
		Dictionary<(int Tex, int Page), Material> alternates = null;

		foreach ( var (key, cells) in meshes )
		{
			var material = key.Page switch
			{
				WaterPage => GetWaterMaterial( file, key.Tex ),
				SkyPage => GetSkyMaterial( file, key.Tex ),
				_ => GetMaterial( file, key.Tex, key.Page )
			};
			bool aggregate = world.IsValid() && (key.Page != WaterPage || LiquidAlpha( file.Textures[key.Tex].Name ) >= 1);
			foreach ( var batch in cells.Values.Chunk( AggregateRenderer.MaxFragments ) )
			{
				var mesh = new Mesh( material );
				int vertexCount = batch.Sum( f => f.Vertices.Count ), indexCount = batch.Sum( f => f.Indices.Count );
				mesh.CreateVertexBuffer<MapVertex>( vertexCount );
				mesh.CreateIndexBuffer( indexCount );
				mesh.LockVertexBuffer<MapVertex>( data =>
				{
					foreach ( var f in batch )
					{
						CollectionsMarshal.AsSpan( f.Vertices ).CopyTo( data );
						data = data[f.Vertices.Count..];
					}
				} );
				mesh.LockIndexBuffer( data =>
				{
					foreach ( var f in batch )
					{
						CollectionsMarshal.AsSpan( f.Indices ).CopyTo( data );
						data = data[f.Indices.Count..];
					}
				} );
				int vertex = 0, index = 0;
				var batchBounds = batch[0].Bounds;
				foreach ( var fragment in batch )
				{
					if ( index == 0 )
					{
						mesh.SetVertexRange( 0, fragment.Vertices.Count );
						mesh.SetIndexRange( 0, fragment.Indices.Count );
					}
					else mesh.AddSubMesh( material, index, fragment.Indices.Count, vertex, fragment.Vertices.Count );
					vertex += fragment.Vertices.Count;
					index += fragment.Indices.Count;
					batchBounds = batchBounds.AddBBox( fragment.Bounds );
				}
				mesh.Bounds = batchBounds;
				bounds = bounds.AddBBox( batchBounds );
				if ( aggregate )
				{
					var model = Model.Builder.WithName( $"{modelName}/aggregate{aggregateModels.Count}" ).WithViewBounds( batchBounds ).AddMesh( mesh ).Create();
					aggregateModels.Add( model );
					var child = new GameObject( world, false, material.Name ) { IsStatic = true };
					var renderer = child.AddComponent<AggregateRenderer>();
					renderer.Model = model;
					renderer.Fragments = batch.Select( f => new AggregateFragmentInfo( f.Bounds ) ).ToList();
					child.Enabled = true;
				}
				else builder.AddMesh( mesh );
			}
			if ( switchable && key.Page >= 0 )
			{
				var name = file.Textures[key.Tex].Name;
				if ( name.Length > 2 && name[0] == '+' && char.IsAsciiDigit( name[1] ) && alternateFrames.TryGetValue( name[2..], out var frame ) )
					(alternates ??= [])[key] = GetMaterial( file, frame, key.Page );
			}
		}

		if ( alternates is not null )
		{
			var normal = builder.AddMaterialGroup( "Normal" );
			var pressed = builder.AddMaterialGroup( "Alternate" );
			foreach ( var key in meshes.Keys )
			{
				var material = _materials[key];
				normal.AddMaterial( material );
				pressed.AddMaterial( alternates.GetValueOrDefault( key, material ) );
			}
		}
		if ( collisionIndices.Count > 0 )
		{
			var points = translatedVertices ?? collisionVertices;
			Span<Vector3> positions = points is null ? file.Vertices : CollectionsMarshal.AsSpan( points );
			if ( world.IsValid() )
			{
				var materials = CollectionsMarshal.AsSpan( collisionMaterials );
				var body = new PhysicsBodyBuilder().AddMesh( positions,
					collisionIndices.Select( index => (uint)index ).ToArray(), materials );
				WorldPhysics = PhysicsGroupDescription.Create( $"{modelName}.vphys", [body],
					collisionMaterials is null ? null : [null, GameResource.Load<Surface>( SkySurface.MountedPath )] );
			}
			else if ( collisionMaterials is not null )
			{
				builder.AddSurface( null ).AddSurface( GameResource.Load<Surface>( SkySurface.MountedPath ) );
				builder.AddCollisionMesh( collisionVertices, collisionIndices, collisionMaterials );
			}
			else builder.AddCollisionMesh( collisionVertices, collisionIndices );
			builder.AddTraceMesh( positions, CollectionsMarshal.AsSpan( collisionIndices ) );
		}

		return builder.WithViewBounds( bounds ).Create();
	}

	internal string WorldModelName => $"quakemap/{pakDir}/{fileName}{variant}".Replace( '\\', '/' );

	[StructLayout( LayoutKind.Sequential )]
	public struct MapVertex
	{
		[VertexLayout.Position] public Vector3 position;
		[VertexLayout.Normal] public Vector3 normal;
		[VertexLayout.Tangent] public Vector3 tangent;
		[VertexLayout.TexCoord] public Vector2 texcoord;
		[VertexLayout.TexCoord( 1 )] public Vector2 texcoord2;
		[VertexLayout.Color] public Color32 LightStyles;
	}

	public static readonly string[] DefaultLightstyles =
	[
		// 0 normal
		"m",
		// 1 FLICKER (first variety)
		"mmnmmommommnonmmonqnmmo",
		// 2 SLOW STRONG PULSE
		"abcdefghijklmnopqrstuvwxyzyxwvutsrqponmlkjihgfedcba",
		// 3 CANDLE (first variety)
		"mmmmmaaaaammmmmaaaaaabcdefgabcdefg",
		// 4 FAST STROBE
		"mamamamamama",
		// 5 GENTLE PULSE 1
		"jklmnopqrstuvwxyzyxwvutsrqponmlkj",
		// 6 FLICKER (second variety)
		"nmonqnmomnmomomno",
		// 7 CANDLE (second variety)
		"mmmaaaabcdefgmmmmaaaammmaamm",
		// 8 CANDLE (third variety)
		"mmmaaammmaaammmabcdefaaaammmmabcdefmmmaaaa",
		// 9 SLOW STROBE (fourth variety)
		"aaaaaaaazzzzzzzz",
		// 10 FLUORESCENT FLICKER
		"mmamammmmammamamaaamammma",
		// 11 SLOW PULSE NOT FADE TO BLACK
		"abcdefghijklmnopqrrqponmlkjihgfedcba",
	];
}
