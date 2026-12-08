namespace Quake;

public sealed class CyclingWeaponView : BaseWeaponModel
{
	[Property] public int Frames { get; set; } = 8;
	private int frame;
	private TimeSince lastShot;

	public override void OnAttack( Vector3? hitPoint = null, Vector3? origin = null )
	{
		base.OnAttack( hitPoint, origin );
		frame = frame % Frames + 1;
		lastShot = 0;
		Renderer.Animation.Parameters.TrySet( "frame", (float)frame );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( frame == 0 || lastShot < 0.15f ) return;
		frame = 0;
		Renderer.Animation.Parameters.TrySet( "frame", 0f );
	}
}
