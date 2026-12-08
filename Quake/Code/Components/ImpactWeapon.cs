namespace Quake;

public abstract class ImpactWeapon : Weapon
{
	private static Sprite dot;
	private ParticleEffect impacts;
	private byte[] palette;

	protected void EmitImpact( Vector3 position, Vector3 velocity, bool blood, int count )
	{
		if ( Application.IsHeadless ) return;
		if ( palette is null )
		{
			var renderer = GetComponent<ModelRenderer>( true ) ?? HolderRenderer;
			if ( renderer?.Model?.ResourcePath is not { } path || Sandbox.Mounting.Directory.Get( "quake" )?.GetByPath( path ) is not AliasModel model ) return;
			palette = model.Palette;
		}

		if ( !impacts.IsValid() )
		{
			var go = new GameObject( true, "Weapon impacts" ) { NetworkMode = NetworkMode.Never, WorldPosition = position };
			impacts = go.AddComponent<ParticleEffect>();
			impacts.Lifetime = new ParticleFloat( 0.1f, 0.5f );
			impacts.Force = true;
			impacts.ForceDirection = Vector3.Down * 40;
			var renderer = go.AddComponent<ParticleSpriteRenderer>();
			renderer.Sprite = dot ??= Sprite.FromTexture( Texture.White );
			renderer.Opaque = true;
			go.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 0.5f;
		}

		for ( int i = 0; i < count; i++ )
		{
			var jitter = new Vector3( Game.Random.Int( -8, 7 ), Game.Random.Int( -8, 7 ), Game.Random.Int( -8, 7 ) );
			if ( impacts.Emit( position + jitter, 0 ) is not { } particle ) break;
			int p = ((blood ? 72 : 0) + Game.Random.Int( 0, 7 )) * 3;
			particle.Color = new Color32( palette[p], palette[p + 1], palette[p + 2], 255 );
			particle.Velocity = velocity;
			particle.Size = Vector3.One * 1.5f;
		}
	}
}
