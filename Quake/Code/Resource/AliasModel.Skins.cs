namespace Quake;

partial class AliasModel
{
	private static int SkinFrames( BinaryReader reader )
	{
		if ( reader.ReadInt32() == 0 ) return 1;
		int count = reader.ReadInt32();
		if ( count <= 0 ) throw new InvalidDataException( "Empty Quake skin group" );
		reader.BaseStream.Position += 4L * count;
		return count;
	}

	private static void SkipSkin( BinaryReader reader, int pixels )
	{
		int frames = SkinFrames( reader );
		reader.BaseStream.Position += (long)frames * pixels;
	}

	private sealed class SkinMaterial( int skin, bool translucent = false ) : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			var texture = Texture.Load( $"{Parent.Path}/{skin}.vtex" );
			var material = Material.Create( Path, translucent ? "shaders/standard.shader" : "simple_color" );
			if ( translucent ) material.SetFeature( "F_TRANSLUCENT", 1 );
			material.Attributes.Set( "NeedsLightProbe", true );
			material.Attributes.Set( "UsesBakedLightingFromProbe", true );
			if ( texture is not { IsError: false } || !material.Set( "g_tColor", texture ) )
				throw new InvalidDataException( $"Could not bind the Quake skin texture for {Path}" );
			return material;
		}
	}

	private sealed class SkinTexture( string game, string file, int skin ) : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			using var reader = new BinaryReader( Host.GetFileStream( game, file ) );
			reader.BaseStream.Position = 48;
			int skins = reader.ReadInt32(), width = reader.ReadInt32(), height = reader.ReadInt32();
			if ( skin >= skins || width <= 0 || height <= 0 ) throw new InvalidDataException( $"Invalid Quake skin {Path}" );
			int size = checked(width * height);
			reader.BaseStream.Position = 84;
			for ( int i = 0; i < skin; i++ ) SkipSkin( reader, size );
			SkinFrames( reader );
			if ( size > reader.BaseStream.Length - reader.BaseStream.Position ) throw new InvalidDataException( $"Truncated Quake skin {Path}" );
			var pixels = reader.ReadBytes( size );
			var palette = Host.GetPalette( game );
			if ( pixels.Length != width * height || palette is not { Length: >= 768 } )
				throw new InvalidDataException( $"Incomplete skin or palette for {Path}" );
			PadSkin( pixels, width );
			var rgba = new Color32[pixels.Length];
			for ( int i = 0; i < pixels.Length; i++ )
			{
				int p = pixels[i] * 3;
				rgba[i] = new( palette[p], palette[p + 1], palette[p + 2], 255 );
			}
			return Texture.Create( width, height ).WithName( Path ).WithData( rgba ).WithMips().Finish();
		}
	}

	// Alias skins use the top-left texel as padding. Extend painted edges into that
	// connected region before filtering or the padding color bleeds through at UV seams.
	private static void PadSkin( byte[] skin, int width )
	{
		byte background = skin[0];
		var padding = new bool[skin.Length];
		var queue = new Queue<int>();
		var edges = new Queue<int>();
		padding[0] = true;
		queue.Enqueue( 0 );
		while ( queue.TryDequeue( out int i ) )
			Visit( i, true );
		while ( edges.TryDequeue( out int i ) )
			Visit( i, false );

		void Visit( int i, bool findBorder )
		{
			if ( i % width != 0 ) Neighbor( i - 1 );
			if ( i % width != width - 1 ) Neighbor( i + 1 );
			if ( i >= width ) Neighbor( i - width );
			if ( i < skin.Length - width ) Neighbor( i + width );

			void Neighbor( int n )
			{
				if ( findBorder )
				{
					if ( padding[n] ) return;
					if ( skin[n] == background )
					{
						padding[n] = true;
						queue.Enqueue( n );
					}
					else if ( skin[i] == background )
					{
						skin[i] = skin[n];
						edges.Enqueue( i );
					}
				}
				else if ( padding[n] && skin[n] == background )
				{
					skin[n] = skin[i];
					edges.Enqueue( n );
				}
			}
		}
	}
}
