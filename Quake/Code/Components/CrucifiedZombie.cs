namespace Quake;

[Hide]
public sealed class CrucifiedZombie : Component
{
	[Property] public SkinnedModelRenderer Renderer { get; set; }
	[Property] public string Moan { get; set; }

	private int frame;
	private TimeUntil next;

	protected override void OnUpdate()
	{
		if ( next > 0 || !Renderer.IsValid() ) return;

		if ( !Application.IsHeadless ) Renderer.Animation.Parameters.TrySet( "frame", (float)frame );
		if ( frame == 0 && Networking.IsHost && Moan is not null && Game.Random.Float() < 0.1f )
			MapAudio.Play( Moan, WorldPosition );
		next = frame == 0 ? 0.1f : Game.Random.Float( 0.1f, 0.2f );
		frame = (frame + 1) % 6;
	}
}
