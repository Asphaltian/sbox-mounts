namespace Quake;

public abstract class PelletWeapon : Weapon
{
	private static Sprite dot;
	private ParticleEffect impacts;
	private byte[] palette;

	protected void FirePellets( int count, Vector2 spread )
	{
		var aim = AimRay;
		var rotation = Rotation.LookAt( aim.Forward );
		var origin = Holder switch
		{
			PlayerController player => player.WorldPosition + Vector3.Up * (System.MathF.Min( 56, player.CurrentHeight ) * 0.7f),
			Grunt grunt when grunt.GetComponent<BoxCollider>() is { } hull => grunt.WorldPosition.WithZ( hull.GetWorldBounds().Mins.z + hull.GetWorldBounds().Size.z * 0.7f ),
			_ => aim.Position
		};
		origin += (aim.Forward * 10).WithZ( 0 );
		var right = rotation.Right * spread.x;
		var up = rotation.Up * spread.y;
		var volley = new ShotEffect[count];
		SceneTraceResult pending = default;
		int pellets = 0;
		for ( int i = 0; i < volley.Length; i++ )
		{
			var direction = aim.Forward + right * Game.Random.Float( -1f, 1f ) + up * Game.Random.Float( -1f, 1f );
			var trace = BulletTrace( new Ray( origin, direction.Normal ), direction.Length * 2048f, 0 ).Run();
			if ( trace.GameObject.IsValid() && trace.GameObject.GetComponentInParent<IDamageable>() is not null )
			{
				if ( pellets > 0 && (pending.GameObject != trace.GameObject || pending.Hitbox != trace.Hitbox) )
				{
					ShootBullet( pending, pellets * 4, pellets * Ballistics.Force );
					pellets = 0;
				}
				pending = trace;
				pellets++;
			}
			else if ( trace.Hit ) ShootBullet( trace, 4, Ballistics.Force );
			volley[i] = new( trace.EndPosition, trace.Hit, trace.Normal, trace.GameObject, trace.Surface, Origin: origin, NoEvents: i > 0 );
		}
		TimeSinceShoot = 0;
		ShootEffects( volley );
		if ( pellets > 0 ) ShootBullet( pending, pellets * 4, pellets * Ballistics.Force );
	}

	protected override void OnShootImpact( in ShotEffect shot )
	{
		if ( !shot.Hit || Application.IsHeadless ) return;
		if ( palette is null )
		{
			var renderer = GetComponent<ModelRenderer>( true ) ?? HolderRenderer;
			if ( renderer?.Model?.ResourcePath is not { } path || Sandbox.Mounting.Directory.Get( "quake" )?.GetByPath( path ) is not AliasModel model ) return;
			palette = model.Palette;
		}

		var direction = GetShotDirection( shot );
		var position = shot.HitPosition - direction * 4;
		if ( !impacts.IsValid() )
		{
			var go = new GameObject( true, "Pellet impacts" ) { NetworkMode = NetworkMode.Never, WorldPosition = position };
			impacts = go.AddComponent<ParticleEffect>();
			impacts.Lifetime = new ParticleFloat( 0.1f, 0.5f );
			impacts.Force = true;
			impacts.ForceDirection = Vector3.Down * 40;
			var renderer = go.AddComponent<ParticleSpriteRenderer>();
			renderer.Sprite = dot ??= Sprite.FromTexture( Texture.White );
			renderer.Opaque = true;
			go.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 0.5f;
		}

		bool blood = shot.HitObject.IsValid() && shot.HitObject.GetComponentInParent<IDamageable>() is not null;
		var rotation = Rotation.LookAt( direction );
		var velocity = blood ? ((direction + rotation.Up * Game.Random.Float( -1, 1 ) + rotation.Right * Game.Random.Float( -1, 1 )).Normal + shot.Normal * 2) * 60 : Vector3.Zero;
		for ( int i = 0; i < (blood ? 8 : 20); i++ )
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
