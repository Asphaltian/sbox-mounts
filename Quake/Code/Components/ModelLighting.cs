using System;

namespace Quake;

[Hide]
public sealed class ModelLighting : Component, Component.ExecuteInEditor, Component.DontExecuteOnServer
{
	[Property] public BBox Bounds { get; set; }
	[Property] public Vector3Int Grid { get; set; }
	[Property] public byte[] Samples { get; set; }

	private Texture texture;
	private GameObject helper;

	protected override void OnStart()
	{
		if ( Grid.x is < 1 or > 48 || Grid.y is < 1 or > 48 || Grid.z is < 1 or > 48 ) return;
		int count = Grid.x * Grid.y * Grid.z;
		if ( Samples?.Length != count * 3 ) return;

		var pixels = new byte[count * 6 * 8];
		for ( int i = 0; i < count; ++i )
		{
			for ( int c = 0; c < 3; ++c ) BitConverter.TryWriteBytes( pixels.AsSpan( i * 8 + c * 2 ), (Half)(Samples[i * 3 + c] / 128f) );
			BitConverter.TryWriteBytes( pixels.AsSpan( i * 8 + 6 ), (Half)1 );
		}
		for ( int face = 1; face < 6; face++ ) Array.Copy( pixels, 0, pixels, face * count * 8, count * 8 );
		texture = Texture.CreateVolume( Grid.x, Grid.y, Grid.z * 6, ImageFormat.RGBA16161616F ).WithData( pixels ).Finish();
		helper = new GameObject( GameObject, false, "Baked model lighting" ) { Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked };
		var volume = helper.AddComponent<LightProbeVolume>();
		volume.Bounds = Bounds;
		volume.Texture = texture;
		helper.Enabled = true;
	}

	protected override void OnDestroy()
	{
		helper?.Destroy();
		texture?.Dispose();
	}
}
