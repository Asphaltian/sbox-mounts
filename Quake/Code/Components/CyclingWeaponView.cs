namespace Quake;

public sealed class CyclingWeaponView : BaseWeaponModel
{
	[Property] public int Frames { get; set; } = 8;
	[Property] public int FrameStride { get; set; } = 1;
	private int frame;
	private TimeSince lastShot;

	public override void OnAttack( Vector3? hitPoint = null, Vector3? origin = null )
	{
		base.OnAttack( hitPoint, origin );
		frame = frame % Frames + 1;
		lastShot = 0;
		Renderer.Animation.Parameters.TrySet( "frame", (float)(1 + (frame - 1) * FrameStride) );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( frame == 0 || lastShot < 0.15f ) return;
		frame = 0;
		Renderer.Animation.Parameters.TrySet( "frame", 0f );
	}
}
