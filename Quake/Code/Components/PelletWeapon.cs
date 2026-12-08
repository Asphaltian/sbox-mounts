namespace Quake;

public abstract class PelletWeapon : ImpactWeapon
{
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
		bool blood = shot.HitObject.IsValid() && shot.HitObject.GetComponentInParent<IDamageable>() is not null;
		var direction = GetShotDirection( shot );
		var rotation = Rotation.LookAt( direction );
		var velocity = blood ? ((direction + rotation.Up * Game.Random.Float( -1, 1 ) + rotation.Right * Game.Random.Float( -1, 1 )).Normal + shot.Normal * 2) * 60 : Vector3.Zero;
		EmitImpact( shot.HitPosition - direction * 4, velocity, blood, blood ? 8 : 20 );
	}
}
