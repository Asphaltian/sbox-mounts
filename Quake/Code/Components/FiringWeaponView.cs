namespace Quake;

public class FiringWeaponView : BaseWeaponModel
{
	[Property] public int FrameCount { get; set; } = 6;
	protected virtual int StartFrame => 1;
	private int firstFrame;
	private TimeSince swing;

	public override void OnAttack( Vector3? hitPoint = null, Vector3? origin = null )
	{
		base.OnAttack( hitPoint, origin );
		firstFrame = StartFrame;
		swing = 0;
		Renderer.Animation.Parameters.TrySet( "frame", (float)firstFrame );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( firstFrame == 0 ) return;
		int step = (int)(swing.Relative * 10);
		if ( step >= FrameCount ) firstFrame = 0;
		Renderer.Animation.Parameters.TrySet( "frame", firstFrame == 0 ? 0f : firstFrame + step );
	}
}

public sealed class AxeView : FiringWeaponView
{
	protected override int StartFrame => Game.Random.Int( 0, 1 ) * 4 + 1;
}
