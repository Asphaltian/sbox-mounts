using System;

namespace Quake;

internal sealed class LightningBeam
{
	private Model bolt;
	private TimeUntil beamUntil;
	private SceneCustomObject beam;
	private Transform[] segments;
	private int count;

	internal void Show( SceneWorld world, Model model, Vector3 start, Vector3 end )
	{
		bolt = model;
		beamUntil = 0.2f;
		var delta = end - start;
		float length = delta.Length;
		if ( !bolt.IsValid() || length < 0.01f ) { count = 0; return; }
		int needed = (int)MathF.Ceiling( length / 30 );
		if ( segments is null || segments.Length < needed ) segments = new Transform[needed];
		if ( !beam.IsValid() )
		{
			beam = new SceneCustomObject( world ) { RenderOverride = Draw };
			beam.Flags.CastShadows = false;
		}
		var rotation = Rotation.LookAt( delta / length );
		count = needed;
		for ( int i = 0; i < count; i++ )
		{
			float offset = i * 30;
			var roll = rotation * Rotation.FromRoll( Game.Random.Float( 0, 360 ) );
			segments[i] = new Transform( start + rotation.Forward * offset, roll, new Vector3( MathF.Min( 1, (length - offset) / 30 ), 1, 1 ) );
		}
		beam.Bounds = new BBox( start, start ).AddPoint( end ).Grow( 8 );
	}

	private void Draw( SceneObject obj )
	{
		if ( beamUntil > 0 && count > 0 ) Graphics.DrawModelInstanced( bolt, segments.AsSpan( 0, count ), obj.Attributes );
	}

	internal void Clear()
	{
		beam?.Delete();
		beam = null;
	}
}
