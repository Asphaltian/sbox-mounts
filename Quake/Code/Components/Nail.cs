namespace Quake;

[Hide]
public sealed class Nail : Component
{
	private GameObject source;
	private GameObject weapon;
	private int damage;
	private float speed;
	private float lifetime;
	private string impactSound;

	internal static void Launch( GameObject source, GameObject weapon, Model model, Transform transform,
		int damage, float speed = 1000f, float lifetime = 6f, string impactSound = null )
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
		if ( Networking.IsActive ) go.NetworkSpawn();
	}
	private TimeSince age = 0;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( age >= lifetime ) { GameObject.Destroy(); return; }
		var start = WorldPosition;
		var trace = Scene.Trace.Ray( start, start + WorldRotation.Forward * (speed * Time.Delta) ).WithoutTags( "trigger" ).UseHitboxes();
		if ( source.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( source );
		var hit = trace.Run();
		WorldPosition = hit.EndPosition;
		if ( !hit.Hit && !hit.StartedSolid ) return;
		if ( impactSound is not null ) MapAudio.Play( impactSound, hit.EndPosition );
		hit.GameObject?.GetComponentInParent<IDamageable>()?.OnDamage( new DamageInfo
		{
			Damage = damage, Attacker = source.IsValid() ? source : GameObject, Weapon = weapon.IsValid() ? weapon : GameObject,
			Origin = start, Position = hit.HitPosition, Hitbox = hit.Hitbox, Tags = ["bullet"]
		} );
		GameObject.Destroy();
	}
}
