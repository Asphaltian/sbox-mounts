namespace Quake.Mods.Hipnotic;

public sealed class LaserCannon : Weapon
{
	[Property] public Model Bolt { get; set; }
	[Property] public string Ricochet { get; set; }
	[Property] public string Impact { get; set; }
	private TimeSince lastShot;
	private TimeUntil nextShot;
	private bool single;

	public override bool CanSecondaryAttack() => false;
	public override void PrimaryAttack() => Fire( AimRay.Forward );

	[Rpc.Host( NetFlags.OwnerOnly )]
	private void Fire( Vector3 direction )
	{
		if ( !IsActive || !Attacker.IsValid() || nextShot > 0 || !(direction.LengthSquared is > 0.99f and < 1.01f)
			|| Bolt is not { IsError: false } || !TakePrimaryAmmo( 1 ) ) return;
		if ( lastShot > 0.15f ) single = false;
		lastShot = 0;
		nextShot = PrimaryDelay;
		var rotation = Rotation.LookAt( direction );
		var origin = Holder is PlayerController p ? p.WorldPosition + Vector3.Up * 24 : AimRay.Position - Vector3.Up * 16;
		origin += direction.WithZ( 0 ).Normal * 12 + rotation.Up * 6;
		if ( single )
			Launch( origin + rotation.Up * 6, rotation, Game.Random.Float() < 0.1f ? 25 : 18 );
		else
		{
			origin -= rotation.Up * 4.242f;
			Launch( origin + rotation.Right * 4.242f, rotation, 18 );
			Launch( origin - rotation.Right * 4.242f, rotation, 18 );
		}
		single = !single;
		ReportShot();
	}

	private void Launch( Vector3 position, Rotation rotation, float damage )
	{
		var go = new GameObject( true, "Laser bolt" ) { WorldPosition = position, WorldRotation = rotation };
		go.AddComponent<TrailModelRenderer>().Model = Bolt;
		go.AddComponent<LaserBolt>().Launch( this, Attacker, damage );
		if ( Networking.IsActive ) go.NetworkSpawn();
	}
}

[Hide]
public sealed class LaserBolt : Component
{
	private LaserCannon weapon;
	private GameObject shooter;
	private float damage;
	private int contacts;
	private TimeSince age = 0;

	internal void Launch( LaserCannon cannon, GameObject owner, float amount )
	{
		weapon = cannon;
		shooter = owner;
		damage = amount;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( age >= 5 ) { GameObject.Destroy(); return; }
		float travel = 1000 * Time.Delta;
		while ( travel > 0 )
		{
			var direction = WorldRotation.Forward;
			var start = WorldPosition;
			var hit = ProjectileTrace.Move( this, direction, travel, contacts == 0 ? shooter : null );
			if ( !hit.Hit && !hit.StartedSolid ) return;
			if ( hit.Surface?.HasTag( "sky" ) == true ) { GameObject.Destroy(); return; }
			contacts++;
			var target = hit.GameObject?.GetComponentInParent<IDamageable>();
			if ( target is not null )
			{
				if ( hit.GameObject.GetComponentInParent<PlayerController>()?.GameObject == shooter ) damage *= 0.5f;
				target.OnDamage( new DamageInfo( damage, shooter.IsValid() ? shooter : GameObject, weapon.IsValid() ? weapon.GameObject : GameObject )
					{ Origin = start, Position = hit.HitPosition, Hitbox = hit.Hitbox, Tags = ["bullet"] } );
			}
			if ( target is not null || contacts >= 3 || hit.StartedSolid || Game.Random.Float() < 0.15f )
			{
				if ( weapon.IsValid() && weapon.Impact is { } sound ) MapAudio.Play( sound, WorldPosition );
				GameObject.Destroy();
				return;
			}
			var bounce = (direction + hit.Normal * 2).Normal;
			WorldPosition += hit.Normal * 0.1f;
			WorldRotation = Rotation.LookAt( bounce );
			travel -= start.Distance( hit.EndPosition );
			damage *= 0.9f;
			if ( weapon.IsValid() && weapon.Ricochet is { } ricochet ) MapAudio.Play( ricochet, WorldPosition );
		}
	}
}
