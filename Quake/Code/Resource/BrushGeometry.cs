using System;
using System.Runtime.InteropServices;

namespace Quake;

internal sealed partial class BrushGeometry( GameMount host, string pakDir, string fileName, bool hasSkybox, int maxPageSize = 4096 )
{
	private Texture[] Textures;
	private Texture[] FullbrightTextures;
	private readonly Dictionary<(int Tex, int Page), Material> _materials = [];

	private readonly List<Texture[]> _lightmapPages = [];
	private Texture _lightstyleTex;
	private FaceSurface[] Surfaces;
	private int pageSize;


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

	internal Model BuildWorldModel( Quake.BSP.File file, GameObject world = null, string resourcePath = null )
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

		var worldModel = CreateModel( file, file.Models[0], resourcePath ?? WorldModelName );
		return worldModel;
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
		pageSize = size;
		bool hasLit = HasColoredLighting( file, litData );

		int atlasX = 0, atlasY = 0, rowHeight = 0;

		var lightmapData1 = new byte[size * size * 4];
		var lightmapData2 = hasLit ? new byte[size * size * 4] : null;
		var lightmapData3 = hasLit ? new byte[size * size * 4] : null;
		var page = 0;

		void FinishPage()
		{
			Texture Upload( byte[] data ) => Texture.Create( size, size, ImageFormat.RGBA8888 ).WithData( data ).Finish();
			var red = Upload( lightmapData1 );
			_lightmapPages.Add( [red, hasLit ? Upload( lightmapData2 ) : red, hasLit ? Upload( lightmapData3 ) : red] );
		}

		// Pack tall faces first so shorter faces in the same row cannot extend it.
		foreach ( int faceIndex in Enumerable.Range( 0, faceCount ).OrderByDescending( i => Surfaces[i].size.y ).ThenByDescending( i => Surfaces[i].size.x ) )
		{
			var lwidth = (int)Surfaces[faceIndex].size.x;
			var lheight = (int)Surfaces[faceIndex].size.y;

			if ( lwidth > size || lheight > size )
			{
				Surfaces[faceIndex].page = page;
				Surfaces[faceIndex].offset = Vector2.Zero;
				continue;
			}

			if ( atlasX + lwidth > size )
			{
				atlasY += rowHeight;
				atlasX = rowHeight = 0;
			}

			if ( atlasY + lheight > size )
			{
				FinishPage();
				page++;
				atlasX = atlasY = rowHeight = 0;
				lightmapData1 = new byte[size * size * 4];
				lightmapData2 = hasLit ? new byte[size * size * 4] : null;
				lightmapData3 = hasLit ? new byte[size * size * 4] : null;
			}

			int left = atlasX;
			Surfaces[faceIndex].page = page;
			Surfaces[faceIndex].offset = new Vector2( left, atlasY );
			atlasX += lwidth;
			rowHeight = Math.Max( rowHeight, lheight );

			var bspFace = file.Faces[faceIndex];
			if ( bspFace.LightmapOffset != -1 )
			{
				int[] styles = { bspFace.Style0, bspFace.Style1, bspFace.Style2, bspFace.Style3 };

				// Each lightstyle has its own (lwidth * lheight) block stored consecutively for this
				// face. styleBlock counts how many valid styles we've consumed so we index the right one.
				var faceLuxels = lwidth * lheight;
				var styleBlock = 0;

				for ( int s = 0; s < styles.Length; s++ )
				{
					if ( styles[s] == 255 )
						continue;

					for ( var x = 0; x < lwidth; ++x )
					{
						for ( var y = 0; y < lheight; ++y )
						{
							var dstPixel = ((atlasY + y) * size) + left + x;
							var luxel = (y * lwidth) + x;

							if ( hasLit )
							{
								var srcPixel = (bspFace.LightmapOffset * 3) + 8 + ((styleBlock * faceLuxels + luxel) * 3);
								if ( srcPixel + 2 >= litData.Length )
									continue;

								lightmapData1[(dstPixel * 4) + s] = litData[srcPixel + 0];
								lightmapData2[(dstPixel * 4) + s] = litData[srcPixel + 1];
								lightmapData3[(dstPixel * 4) + s] = litData[srcPixel + 2];
							}
							else
							{
								var srcPixel = bspFace.LightmapOffset + (styleBlock * faceLuxels) + luxel;
								if ( srcPixel >= file.LightmapData.Length )
									continue;

								byte light = file.LightmapData[srcPixel];

								lightmapData1[(dstPixel * 4) + s] = light;
							}
						}
					}

					styleBlock++;
				}
			}
		}

		FinishPage();
	}

	internal Model CreateModel( Quake.BSP.File file, Quake.BSP.Model bspModel, string modelName, Vector3 origin = default, bool switchable = false )
	{
		var meshes = new Dictionary<(int Tex, int Page), (Mesh, List<MapVertex>, List<int>)>();
		var collisionVertices = new List<Vector3>();
		var collisionIndices = new List<int>();
		List<byte> collisionMaterials = null;

		var bounds = new BBox
		{
			Mins = float.MaxValue,
			Maxs = float.MinValue
		};

		for ( var faceIndex = 0; faceIndex < bspModel.FaceCount; ++faceIndex )
		{
			var bspFace = file.Faces[bspModel.FirstFace + faceIndex];
			var bspTexInfo = file.TexInfos[bspFace.TextureInfo];
			var tex = file.Textures[bspTexInfo.MipTex];

			var texIndex = (int)bspTexInfo.MipTex;
			var texName = tex.Name;
			var isSky = _skyLayers.ContainsKey( texIndex );
			var isLiquid = texName.Length > 0 && texName[0] == '*';

			if ( !isSky && !isLiquid && (bspTexInfo.Flags & 1) != 0 )
				continue;

			var faceVertices = new Vector3[bspFace.EdgeCount];
			for ( int i = 0; i < faceVertices.Length; i++ )
			{
				int edge = file.SurfEdges[(int)bspFace.FirstEdge + i];
				faceVertices[i] = file.Vertices[edge > 0 ? file.Edges[edge].Vertex0 : file.Edges[-edge].Vertex1] - origin;
			}
			var faceIndices = Mesh.TriangulatePolygon( faceVertices );
			if ( !isLiquid )
			{
				if ( isSky && collisionMaterials is null )
					collisionMaterials = new List<byte>( new byte[collisionIndices.Count / 3] );
				int start = collisionVertices.Count;
				collisionVertices.AddRange( faceVertices );
				for ( int i = faceIndices.Length - 1; i >= 0; i-- )
					collisionIndices.Add( start + faceIndices[i] );
				if ( collisionMaterials is not null )
					for ( int i = 0; i < faceIndices.Length; i += 3 ) collisionMaterials.Add( isSky ? (byte)1 : (byte)0 );
			}

			if ( isSky && hasSkybox ) continue;

			var surface = Surfaces[bspModel.FirstFace + faceIndex];
			var page = isLiquid ? WaterPage : isSky ? SkyPage : surface.page;
			var key = (texIndex, page);
			if ( !meshes.TryGetValue( key, out var meshGroup ) )
			{
				var material = page switch
				{
					WaterPage => GetWaterMaterial( file, texIndex ),
					SkyPage => GetSkyMaterial( file, texIndex ),
					_ => GetMaterial( file, texIndex, surface.page )
				};

				meshGroup = (new Mesh( material ), [], []);
				meshes[key] = meshGroup;
			}

			var vertices = meshGroup.Item2;
			var indices = meshGroup.Item3;

			var bspPlane = file.Planes[bspFace.Plane];
			var indexOffset = vertices.Count;

			var umin = surface.umin;
			var vmin = surface.vmin;
			var lx = surface.offset.x;
			var ly = surface.offset.y;
			var lwidth = surface.size.x;
			var lheight = surface.size.y;

			for ( var edgeIndex = 0; edgeIndex < faceVertices.Length; ++edgeIndex )
			{
				var position = faceVertices[edgeIndex];
				var vertex = position + origin;

				var u = (vertex.x * bspTexInfo.S.x) + (vertex.y * bspTexInfo.S.y) + (vertex.z * bspTexInfo.S.z) + bspTexInfo.OffsetS;
				var v = (vertex.x * bspTexInfo.T.x) + (vertex.y * bspTexInfo.T.y) + (vertex.z * bspTexInfo.T.z) + bspTexInfo.OffsetT;

				var uv = new Vector2( u, v );
				var uv2 = uv;
				var normal = (bspPlane.Normal * (bspFace.PlaneSide == 0 ? 1 : -1)).Normal;
				var tangent = bspTexInfo.S;

				uv = isLiquid ? (uv - new Vector2( bspTexInfo.OffsetS, bspTexInfo.OffsetT )) / 64f : uv / new Vector2( tex.Width, tex.Height );

				double ucoord = uv2.x;
				ucoord -= umin;
				ucoord += 8.0;
				ucoord /= lwidth * 16.0;

				double vcoord = uv2.y;
				vcoord -= vmin;
				vcoord += 8.0;
				vcoord /= lheight * 16.0;

				ucoord = ((ucoord * lwidth) + lx) / pageSize;
				vcoord = ((vcoord * lheight) + ly) / pageSize;

				uv2 = new Vector2( (float)ucoord, (float)vcoord );

				vertices.Add( new MapVertex
				{
					position = position,
					normal = normal,
					tangent = tangent,
					texcoord = uv,
					texcoord2 = uv2,
					LightStyles = new Color32( bspFace.Style0, bspFace.Style1, bspFace.Style2, bspFace.Style3 ),
				} );

				bounds = bounds.AddPoint( position );
			}

			for ( int i = faceIndices.Length - 1; i >= 0; i-- )
				indices.Add( indexOffset + faceIndices[i] );
		}

		var builder = Model.Builder.WithName( modelName );
		Dictionary<(int Tex, int Page), Material> alternates = null;

		foreach ( var (key, m) in meshes )
		{
			var mesh = m.Item1;
			var vertices = m.Item2;
			var indices = m.Item3;

			if ( vertices.Count == 0 || indices.Count == 0 )
				continue;

#pragma warning disable CS0618
			mesh.CreateVertexBuffer( vertices.Count, MapVertex.Layout, vertices );
#pragma warning restore CS0618
			mesh.CreateIndexBuffer( indices.Count, indices );
			mesh.Bounds = bounds;

			builder.AddMesh( mesh );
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
			foreach ( var (key, batch) in meshes )
			{
				if ( batch.Item3.Count == 0 ) continue;
				var material = _materials[key];
				normal.AddMaterial( material );
				pressed.AddMaterial( alternates.GetValueOrDefault( key, material ) );
			}
		}
		if ( collisionVertices.Count > 0 && collisionIndices.Count > 0 )
		{
			if ( collisionMaterials is not null )
			{
				builder.AddSurface( null ).AddSurface( GameResource.Load<Surface>( SkySurface.MountedPath ) );
				builder.AddCollisionMesh( collisionVertices, collisionIndices, collisionMaterials );
			}
			else builder.AddCollisionMesh( collisionVertices, collisionIndices );
			builder.AddTraceMesh( collisionVertices, collisionIndices );
		}

		return builder.Create();
	}

	/// <summary>
	/// Stable, deterministic name the world model is registered under so the serialized scene's
	/// ModelRenderer can resolve it again via <see cref="Model.Load(string)"/>.
	/// </summary>
	internal string WorldModelName => $"quakemap/{pakDir}/{fileName}".Replace( '\\', '/' );

	[StructLayout( LayoutKind.Sequential )]
	public struct MapVertex
	{
		public MapVertex( Vector3 position, Vector3 normal, Vector3 tangent, Vector2 texcoord, Vector2 texcoord2 )
		{
			this.position = position;
			this.normal = normal;
			this.tangent = tangent;
			this.texcoord = texcoord;
			this.texcoord2 = texcoord2;
		}

		public Vector3 position;
		public Vector3 normal;
		public Vector3 tangent;
		public Vector2 texcoord;
		public Vector2 texcoord2;

		public Color32 LightStyles;

		public static readonly VertexAttribute[] Layout =
		{
			new ( VertexAttributeType.Position, VertexAttributeFormat.Float32, 3 ),
			new ( VertexAttributeType.Normal, VertexAttributeFormat.Float32, 3 ),
			new ( VertexAttributeType.Tangent, VertexAttributeFormat.Float32, 3 ),
			new ( VertexAttributeType.TexCoord, VertexAttributeFormat.Float32, 2, 0 ),
			new ( VertexAttributeType.TexCoord, VertexAttributeFormat.Float32, 2, 1 ),
			new ( VertexAttributeType.Color, VertexAttributeFormat.UInt8, 4 ),
		};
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
