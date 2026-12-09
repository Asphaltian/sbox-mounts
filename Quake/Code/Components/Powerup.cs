namespace Quake;

[Hide]
public abstract class Powerup : Component
{
	[Sync( SyncFlags.FromHost )] public TimeUntil Expires { get; private set; }
	internal bool Effective => Expires > 0;
	private string warning;

	protected virtual float Duration => 30;

	protected override void OnStart()
	{
		if ( Networking.IsHost && Network.Active ) Network.Refresh( this );
	}

	internal void Remove()
	{
		var owner = GameObject;
		Destroy();
		if ( owner.Network.Active ) owner.Network.Refresh( this );
	}

	internal void Equip( string sound )
	{
		Expires = Duration;
		warning = sound;
	}

	internal static void Grant( PlayerController player, Artifact kind, string warningSound, string hitSound, string eyesPath, string shieldPath = null )
	{
		Powerup effect = kind switch
		{
			Artifact.LavaSuit => player.GetOrAddComponent<Mods.Mg3.LavaSuit>(),
			Artifact.AntiGravBelt => player.GetOrAddComponent<Mods.Rogue.AntiGravBelt>(),
			Artifact.PowerShield => player.GetOrAddComponent<Mods.Rogue.PowerShield>(),
			Artifact.Wetsuit => player.GetOrAddComponent<Mods.Hipnotic.Wetsuit>(),
			Artifact.EmpathyShield => player.GetOrAddComponent<Mods.Hipnotic.EmpathyShield>(),
			Artifact.Ring => player.GetOrAddComponent<RingOfShadows>(),
			Artifact.QuadDamage => player.GetOrAddComponent<QuadDamage>(),
			Artifact.Pentagram => player.GetOrAddComponent<Pentagram>(),
			_ => player.GetOrAddComponent<Biosuit>()
		};
		effect.Equip( warningSound );
		if ( effect is RingOfShadows ring )
		{
			ring.EyesPath = eyesPath;
			ring.IdleSound = hitSound;
		}
		if ( effect is Mods.Rogue.AntiGravBelt belt ) belt.UseSound = hitSound;
		if ( effect is Mods.Rogue.PowerShield powerShield )
		{
			powerShield.ModelPath = shieldPath;
			powerShield.HitSound = hitSound;
		}
		if ( effect is Mods.Hipnotic.Wetsuit wetsuit ) wetsuit.BreathSound = hitSound;
		if ( effect is Mods.Hipnotic.EmpathyShield shield ) shield.HitSound = hitSound;
		if ( effect is Pentagram protection ) protection.HitSound = hitSound;
		if ( effect is QuadDamage quad ) quad.AttackSound = hitSound;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Expires <= 0 ) Remove();
		else if ( Expires <= 3 && warning is not null )
		{
			MapAudio.Play( warning, WorldPosition );
			warning = null;
		}
	}
}

[Hide]
public sealed class Biosuit : Powerup { }

[Hide]
public sealed class QuadDamage : Powerup, BaseCombatWeapon.IEvents
{
	internal string AttackSound { get; set; }
	private TimeUntil nextSound;

	void BaseCombatWeapon.IEvents.OnWeaponEvent( BaseCombatWeapon weapon, string name )
	{
		if ( !Networking.IsHost || name != WeaponEvents.Attack || !Effective || nextSound > 0 || AttackSound is null ) return;
		nextSound = 1;
		MapAudio.Play( AttackSound, WorldPosition );
	}
}

[Hide]
public sealed class Pentagram : Powerup
{
	internal string HitSound { get; set; }
	private TimeUntil nextSound;

	internal void Block( IDamageable.DamageEvent hit )
	{
		hit.Cancelled = true;
		if ( HitSound is null || nextSound > 0 ) return;
		MapAudio.Play( HitSound, WorldPosition );
		nextSound = 2;
	}
}

public enum Artifact { Biosuit, QuadDamage, Pentagram, Ring, EmpathyShield, Wetsuit, PowerShield, AntiGravBelt, LavaSuit }

public sealed class PowerupPickup : BaseInventoryItem
{
	[Property] public Artifact Kind { get; set; }
	[Property] public string HitSound { get; set; }
	[Property] public string ShieldPath { get; set; }
	[Property] public string EyesPath { get; set; }
	[Property] public string PickupSound { get; set; }
	[Property] public string WarningSound { get; set; }
	[Property] public Doo OnPickup { get; set; }

	protected override bool OnCanPickup( BaseInventoryComponent inventory ) => inventory.GetComponentInParent<PlayerController>().IsValid();

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		if ( !Networking.IsHost || inventory.GetComponentInParent<PlayerController>() is not { } player ) return false;
		Powerup.Grant( player, Kind, WarningSound, HitSound, EyesPath, ShieldPath );
		GetComponent<SupplyOrigin>()?.Collected( inventory );
		if ( PickupSound is not null ) MapAudio.Play( PickupSound, player.WorldPosition );
		inventory.RunDoo( OnPickup, c => c.SetArgument( "user", player.GameObject ) );
		GameObject.Destroy();
		return false;
	}
}
