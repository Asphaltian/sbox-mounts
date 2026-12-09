namespace Quake.Mods.Hipnotic;

[Hide]
public sealed class WallContact : Component
{
	[Property] public float Damage { get; set; }
	[Property] public RotatingBrush Controller { get; set; }
	[Property] public Collider Field { get; set; }
	private TimeUntil nextDamage;
	private readonly List<Collider> touching = [];

	internal static WallContact Create( GameObject wall, Model model, float damage )
	{
		var touch = new GameObject( wall, true, "Contact" );
		touch.Tags.Add( "trigger" );
		// Allow two units per side for the controller hull and its clearance above the floor.
		var size = model.Bounds.Size;
		touch.LocalScale = Vector3.One + new Vector3( 4 / System.MathF.Max( size.x, 1 ), 4 / System.MathF.Max( size.y, 1 ), 4 / System.MathF.Max( size.z, 1 ) );
		var field = touch.AddComponent<ModelCollider>();
		field.Model = model;
		field.IsTrigger = true;
		var hazard = wall.AddComponent<WallContact>();
		hazard.Field = field;
		hazard.Damage = damage;
		return hazard;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Field.IsValid() ) return;
		var owner = Controller.IsValid() ? Controller : null;
		if ( (owner?.NextDamage ?? nextDamage) > 0 ) return;
		float amount = Damage != 0 ? Damage : owner?.ContactDamage ?? 0;
		if ( amount <= 0 ) return;
		touching.Clear();
		Field.GetTouching( touching );
		foreach ( var other in touching )
		{
			if ( !other.IsValid() || other.IsTrigger || other.GetComponentInParent<IDamageable>() is not { } target ) continue;
			if ( owner is null ) nextDamage = 0.5f;
			else owner.NextDamage = 0.5f;
			target.OnDamage( new DamageInfo( amount, owner?.GameObject ?? GameObject, GameObject )
				{ Position = other.FindClosestPoint( WorldPosition ), Origin = WorldPosition, Tags = ["crush"] } );
			break;
		}
	}
}
