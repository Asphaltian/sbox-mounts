namespace Quake;

internal sealed class TextureLoader( string game, string file ) : ResourceLoader<GameMount>
{
	protected override object Load()
	{
		if ( Host.GetPalette( game ) is not { Length: >= 768 } palette ) return null;
		using var br = new BinaryReader( Host.GetFileStream( game, file ) );
		if ( br.BaseStream.Length < 8 ) return null;
		bool charset = file.Equals( "wad/conchars.lmp", System.StringComparison.OrdinalIgnoreCase ) && br.BaseStream.Length == 128 * 128;
		// The registration marks are raw 16x16 indexed pictures, like the headerless console atlas.
		bool mark = br.BaseStream.Length == 256 && (file.Equals( "gfx/pop.lmp", System.StringComparison.OrdinalIgnoreCase )
			|| file.Equals( "gfx/community.lmp", System.StringComparison.OrdinalIgnoreCase ));
		int rawSize = charset ? 128 : mark ? 16 : 0;
		var width = rawSize == 0 ? br.ReadInt32() : rawSize;
		var height = rawSize == 0 ? br.ReadInt32() : rawSize;
		int transparent = charset ? 0 : 255;
		long pixels = (long)width * height;
		if ( width <= 0 || height <= 0 || pixels > 4096 * 4096 || pixels > br.BaseStream.Length - br.BaseStream.Position ) return null;
		var data = br.ReadBytes( (int)pixels );

		var imageData = new byte[data.Length * 4];
		int offset = 0;

		foreach ( var index in data )
		{
			var paletteOffset = index * 3;

			imageData[offset++] = palette[paletteOffset];
			imageData[offset++] = palette[paletteOffset + 1];
			imageData[offset++] = palette[paletteOffset + 2];
			imageData[offset++] = (index == transparent) ? (byte)0 : (byte)255;
		}

		return Texture.Create( width, height )
			.WithName( Path )
			.WithData( imageData )
			.WithMips()
			.Finish();
	}
}
