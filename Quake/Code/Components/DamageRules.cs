namespace Quake;

internal sealed class DamageRules( Scene scene ) : GameObjectSystem<DamageRules>( scene ), Component.IDamageable.IEvents
{
	internal LevelTransition Intermission { get; set; }

	internal static float FromAttacker( float damage, GameObject attacker ) =>
		attacker.IsValid() && attacker.GetComponent<QuadDamage>()?.Effective == true ? damage * 4 : damage;

	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent hit )
	{
		if ( !Networking.IsHost || hit.Cancelled || hit.AcceptedDamage <= 0 || !hit.Victim.IsValid() ) return;
		// The receiving rigidbody can apply impact damage in addition to the bounce attack.
		if ( hit.DamageInfo.Tags.Has( "impact" ) && hit.DamageInfo.Weapon.IsValid()
			&& hit.DamageInfo.Weapon.GetComponent<Spawn>() is { IsLeaping: true } )
		{
			hit.Cancelled = true;
			return;
		}
		if ( Intermission.IsValid() && Intermission.Active && hit.Victim.GetComponent<PlayerController>().IsValid() )
		{
			hit.Cancelled = true;
			return;
		}
		bool shielded = hit.Victim.GetComponent<Mods.Rogue.PowerShield>() is { Effective: true } powerShield && powerShield.Protect( hit );
		hit.AcceptedDamage = FromAttacker( hit.AcceptedDamage, hit.Instigator );
		if ( hit.Victim.GetComponent<Mods.Hipnotic.EmpathyShield>() is { Effective: true } shield ) shield.Reflect( hit );
		hit.Victim.GetComponent<Armor>()?.Absorb( hit );
		if ( shielded || hit.DamageInfo.Tags.Has( "quake_blast" ) ) hit.AcceptedDamage = System.MathF.Ceiling( hit.AcceptedDamage );
		if ( hit.Victim.GetComponent<Pentagram>() is { Effective: true } protection ) protection.Block( hit );
	}

	void Component.IDamageable.IEvents.OnDied( Component.IDamageable.DeathEvent death )
	{
		if ( !Networking.IsHost || !death.Victim.IsValid() ) return;
		if ( death.Victim.GetComponent<PlayerController>().IsValid() )
		{
			var match = Scene.GetAllComponents<LevelTransition>().FirstOrDefault( level => level.Deathmatch && level.GetComponentInParent<MapInstance>() is { UseMapFromLaunch: true } );
			match?.ScoreDeath( death.Victim, death.Instigator );
		}
		foreach ( var effect in death.Victim.GetComponents<Powerup>() ) effect.Remove();
	}
}
