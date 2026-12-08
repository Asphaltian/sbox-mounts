namespace Quake;

[Hide]
public sealed class SpinningOrb : Component
{
	protected override void OnUpdate()
	{
		if ( Application.IsHeadless ) return;
		float t = Time.Now;
		LocalRotation = Rotation.From( new Angles( t * 100, t * 200, t * 300 ) );
	}
}
