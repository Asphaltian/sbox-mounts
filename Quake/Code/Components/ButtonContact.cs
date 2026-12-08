using Button = Sandbox.Mapping.Button;

namespace Quake;

[Hide]
public sealed class ButtonContact : Component, Component.ITriggerListener
{
	[Property] public Button Button { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( Networking.IsHost && Button.IsValid() && other.IsValid() && other.GetComponentInParent<PlayerController>() is { } player )
			Button.TurnOn( player.GameObject );
	}
}

[Hide]
public sealed class ShootableButton : Component, Component.IDamageable
{
	[Property] public Button Button { get; set; }
	[Property] public float Threshold { get; set; }
	private float damage;

	void IDamageable.OnDamage( in DamageInfo hit )
	{
		if ( !Networking.IsHost || !Button.IsValid() || Button.IsOn || Button.IsAnimating || hit.Damage <= 0 ) return;
		damage += DamageRules.FromAttacker( hit.Damage, hit.Attacker );
		if ( damage < Threshold ) return;
		damage = 0;
		Button.TurnOn( hit.Attacker );
	}
}
