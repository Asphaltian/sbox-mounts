namespace Quake;

[Hide]
public sealed class ExplosiveBox : Component, Component.IDamageable
{
	[Property] public string Sound { get; set; }
	[Property] public string Sprite { get; set; }
	[Sync] public float Health { get; set; } = 20;

	protected override void OnStart()
	{
		if ( !Networking.IsHost || GetComponent<ModelRenderer>()?.Model is not { } model ) return;
		var start = WorldPosition + Vector3.Up * 2;
		var ground = Scene.Trace.Box( model.Bounds, start, start + Vector3.Down * 256 )
			.IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger" ).Run();
		if ( ground.Hit && !ground.StartedSolid )
		{
			if ( start.z - ground.EndPosition.z > 250 ) GameObject.Destroy();
			else WorldPosition = ground.EndPosition;
		}
	}

	void IDamageable.OnDamage( in DamageInfo hit )
	{
		if ( !Networking.IsHost || Health <= 0 || hit.Damage <= 0 ) return;
		Health -= DamageRules.FromAttacker( hit.Damage, hit.Attacker );
		if ( Health > 0 ) return;

		Blast.Damage( this, GameObject, WorldPosition, 160, this );
		if ( Sound is not null ) MapAudio.Play( Sound, WorldPosition );
		if ( Sprite is not null ) Blast.Show( Sprite, WorldPosition + Vector3.Up * 32 );
		GameObject.Destroy();
	}
}
