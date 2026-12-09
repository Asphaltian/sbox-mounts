namespace Quake;

[Hide]
public sealed class Nail : Component
{
	internal const string LavaDamageTag = "quake_lava_nail";

	private GameObject source;
	private GameObject weapon;
	private int damage;
	private float speed;
	private float lifetime;
	private string impactSound;
	private bool lava;
	private string immuneTag;

	internal static void Launch( GameObject source, GameObject weapon, Model model, Transform transform,
		int damage, float speed = 1000f, float lifetime = 6f, string impactSound = null, bool lava = false, string immuneTag = null )
	{
		if ( !Networking.IsHost || model is not { IsError: false } ) return;
		var go = new GameObject( true, "Nail" ) { WorldTransform = transform };
		go.AddComponent<TrailModelRenderer>().Model = model;
		var nail = go.AddComponent<Nail>();
		nail.source = source;
		nail.weapon = weapon;
		nail.damage = damage;
		nail.speed = speed;
		nail.lifetime = lifetime;
		nail.impactSound = impactSound;
		nail.lava = lava;
		nail.immuneTag = immuneTag;
		if ( Networking.IsActive ) go.NetworkSpawn();
	}
	private TimeSince age = 0;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( age >= lifetime ) { GameObject.Destroy(); return; }
		var start = WorldPosition;
		var hit = ProjectileTrace.Move( this, WorldRotation.Forward, speed * Time.Delta, source );
		if ( !hit.Hit && !hit.StartedSolid ) return;
		if ( hit.Surface?.HasTag( "sky" ) == true ) { GameObject.Destroy(); return; }
		if ( impactSound is not null ) MapAudio.Play( impactSound, hit.EndPosition );
		if ( hit.GameObject?.GetComponentInParent<IDamageable>() is Component actor && (immuneTag is null || !actor.GameObject.Tags.Has( immuneTag )) )
		{
			bool pierceArmor = lava && hit.GameObject.GetComponentInParent<PlayerController>().IsValid();
			((IDamageable)actor).OnDamage( new DamageInfo
			{
				Damage = lava && !pierceArmor ? damage * 5 / 3 : damage,
				Attacker = source.IsValid() ? source : GameObject, Weapon = weapon.IsValid() ? weapon : GameObject,
				Origin = start, Position = hit.HitPosition, Hitbox = hit.Hitbox, Tags = pierceArmor ? ["bullet", LavaDamageTag] : ["bullet"]
			} );
		}
		GameObject.Destroy();
	}
}
