namespace Quake;

internal static class TeleportSplash
{
	private static Sprite dot;

	internal static void Draw( Vector3 center, Color32[] colors )
	{
		var go = new GameObject( true, "Teleport splash" ) { WorldPosition = center, NetworkMode = NetworkMode.Never };
		var effect = go.AddComponent<ParticleEffect>();
		effect.Force = true;
		effect.ForceDirection = Vector3.Down * 40;
		var sprite = go.AddComponent<ParticleSpriteRenderer>();
		sprite.Sprite = dot ??= Sprite.FromTexture( Texture.White );
		sprite.Opaque = true;
		for ( int x = -16; x < 16; x += 4 )
		for ( int y = -16; y < 16; y += 4 )
		for ( int z = -24; z < 32; z += 4 )
		{
			var jitter = new Vector3( Game.Random.Int( 0, 3 ), Game.Random.Int( 0, 3 ), Game.Random.Int( 0, 3 ) );
			var particle = effect.Emit( center + new Vector3( x, y, z ) + jitter, 0 );
			particle.Velocity = new Vector3( y, x, z ).Normal * Game.Random.Int( 50, 113 );
			particle.Color = Game.Random.FromArray( colors );
			particle.Size = Vector3.One * 1.5f;
			particle.DeathTime = particle.BornTime + 0.2f + Game.Random.Int( 0, 7 ) * 0.02f;
		}
		go.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 0.4f;
	}
}
