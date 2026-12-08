namespace Quake;

internal sealed class SpriteLoader( string game, string file ) : ResourceLoader<GameMount>
{
	protected override object Load()
	{
		using var reader = new BinaryReader( Host.GetFileStream( game, file ) );
		if ( reader.BaseStream.Length < 36 || reader.ReadInt32() != 0x50534449 || reader.ReadInt32() != 1 ) return null;
		reader.BaseStream.Position = 16;
		int width = reader.ReadInt32(), height = reader.ReadInt32(), count = reader.ReadInt32();
		reader.BaseStream.Position = 36;
		if ( width <= 0 || height <= 0 || count <= 0 || count > (reader.BaseStream.Length - 36) / 21 || (long)width * height > 4096 * 4096 || Host.GetPalette( game ) is not { Length: >= 768 } palette ) return null;
		var frames = new (int Left, int Top, int Width, int Height, byte[] Indices)[count];
		int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
		for ( int i = 0; i < count; i++ )
		{
			if ( reader.BaseStream.Length - reader.BaseStream.Position < 20 || reader.ReadInt32() != 0 ) return null;
			int left = reader.ReadInt32(), top = checked(-reader.ReadInt32());
			int w = reader.ReadInt32(), h = reader.ReadInt32();
			if ( w <= 0 || h <= 0 || w > width || h > height || (long)w * h > reader.BaseStream.Length - reader.BaseStream.Position ) return null;
			minX = System.Math.Min( minX, left );
			minY = System.Math.Min( minY, top );
			maxX = System.Math.Max( maxX, checked(left + w) );
			maxY = System.Math.Max( maxY, checked(top + h) );
			frames[i] = (left, top, w, h, reader.ReadBytes( w * h ));
		}
		width = checked(maxX - minX);
		height = checked(maxY - minY);
		if ( (long)width * height > 4096 * 4096 ) return null;
		var animation = new Sprite.Animation { Name = "default", FrameRate = 10, LoopMode = Sprite.LoopMode.None,
			Origin = new Vector2( -(float)minX / width, -(float)minY / height ) };
		foreach ( var (left, top, w, h, indices) in frames )
		{
			var pixels = new Color32[width * height];
			for ( int y = 0; y < h; y++ )
				for ( int x = 0; x < w; x++ )
				{
					int index = indices[y * w + x];
					if ( index == 255 ) continue;
					int p = index * 3;
					pixels[(top - minY + y) * width + left - minX + x] = new( palette[p], palette[p + 1], palette[p + 2], 255 );
				}
			var texture = Texture.Create( width, height ).WithData( pixels ).WithStaticUsage().Finish();
			animation.Frames.Add( new Sprite.Frame { Texture = texture } );
		}
		var sprite = new Sprite();
		sprite.Animations.Clear();
		sprite.Animations.Add( animation );
		return sprite;
	}
}
