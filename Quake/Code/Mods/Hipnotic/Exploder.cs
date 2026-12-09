namespace Quake.Mods.Hipnotic;

[Hide]
public class Exploder : Component
{
	[Property] public float Damage { get; set; }
	[Property] public float Delay { get; set; }
	[Property] public Vector3 HalfSize { get; set; }
	[Property] public float Duration { get; set; }
	[Property] public float Interval { get; set; }
	[Property] public string Sprite { get; set; }
	[Property] public string Sound { get; set; }
	[Property] public float Volume { get; set; }
	[Property] public float Attenuation { get; set; }
	[Property] public bool Particles { get; set; }
	[Property] public Doo OnExplode { get; set; }

	private bool activated;

	public virtual async void Activate( GameObject user = null )
	{
		if ( !Networking.IsHost || activated ) return;
		activated = true;
		if ( Delay > 0 ) await GameTask.DelaySeconds( Delay );
		if ( !this.IsValid() || GameObject.IsDestroyed ) return;
		RunDoo( OnExplode, c => c.SetArgument( "user", user.IsValid() ? user : GameObject ) );
		TimeUntil end = Duration;
		do
		{
			var position = WorldPosition;
			if ( HalfSize != Vector3.Zero ) position += new Vector3( Game.Random.Float( -HalfSize.x, HalfSize.x ),
				Game.Random.Float( -HalfSize.y, HalfSize.y ), Game.Random.Float( -HalfSize.z, HalfSize.z ) );
			ExplodeAt( position );
			if ( Interval <= 0 || end <= Interval ) break;
			await GameTask.DelaySeconds( Interval );
			if ( !this.IsValid() || GameObject.IsDestroyed ) return;
		} while ( end > 0 );
		GameObject.Destroy();
	}

	protected void ExplodeAt( Vector3 position )
	{
		if ( Damage > 0 ) Blast.Damage( this, GameObject, position, Damage );
		if ( Sprite is not null ) Blast.Show( Sprite, position );
		PlayEffects( position, Sound, Volume, Attenuation, Particles );
	}

	private static Sprite dot;

	[Rpc.Broadcast( NetFlags.HostOnly )]
	private static void PlayEffects( Vector3 position, string path, float volume, float attenuation, bool particles )
	{
		if ( Application.IsHeadless ) return;
		var sound = MapAudio.PlayLocal( path, position, volume );
		if ( sound.IsValid() )
		{
			sound.DistanceAttenuation = attenuation > 0;
			if ( attenuation > 0 ) sound.Distance = 1000 / attenuation;
		}
		if ( !particles ) return;
		var go = new GameObject( true, "Explosion particles" ) { NetworkMode = NetworkMode.Never, WorldPosition = position };
		var effect = go.AddComponent<ParticleEffect>();
		effect.Force = true;
		effect.ForceDirection = Vector3.Down * 40;
		var renderer = go.AddComponent<ParticleSpriteRenderer>();
		renderer.Sprite = dot ??= Sandbox.Sprite.FromTexture( Texture.White );
		for ( int i = 0; i < 1024; i++ )
		{
			var p = effect.Emit( position + Vector3.Random * 16, 0 );
			p.Velocity = Vector3.Random * Game.Random.Float( 0, 256 );
			p.Color = Color.Lerp( Color.Yellow, Color.Red, Game.Random.Float() );
			p.Size = Vector3.One * 1.5f;
			p.DeathTime = p.BornTime + Game.Random.Float( 0.2f, 0.8f );
		}
		go.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 0.8f;
	}
}
