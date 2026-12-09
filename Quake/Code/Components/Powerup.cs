namespace Quake;

[Hide]
public abstract class Powerup : Component
{
	[Sync( SyncFlags.FromHost )] public TimeUntil Expires { get; private set; }
	internal bool Effective => Expires > 0;
	private string warning;
	private bool warned;
	private TimeUntil nextWarning;

	protected virtual float Duration => 30;
	protected virtual string WarningMessage => null;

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
		warned = false;
		nextWarning = 0;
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
		else if ( Expires <= 3 && nextWarning <= 0 && (!warned || WarningMessage is not null) )
		{
			if ( !warned && warning is not null ) MapAudio.Play( warning, WorldPosition );
			if ( WarningMessage is not null && GetComponent<PlayerController>() is { } player )
				PickupFeedback.Show( player, warned ? null : WarningMessage );
			warned = true;
			nextWarning = 1;
		}
	}
}

[Hide]
public sealed class Biosuit : Powerup
{
	protected override string WarningMessage => "Air supply in Biosuit expiring";
}

[Hide]
public sealed class QuadDamage : Powerup, BaseCombatWeapon.IEvents
{
	protected override string WarningMessage => "Quad Damage is wearing off";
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
	protected override string WarningMessage => "Protection is almost burned out";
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

	private static PlayerController Recipient( BaseInventoryComponent inventory )
	{
		var player = inventory.GetComponentInParent<PlayerController>();
		return player.IsValid() && !player.GetComponents<IDamageable>().Any( target => target.MaxHealth > 0 && target.Health <= 0 ) ? player : null;
	}

	protected override bool OnCanPickup( BaseInventoryComponent inventory ) => Recipient( inventory ).IsValid();

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		if ( !Networking.IsHost || Recipient( inventory ) is not { } player ) return false;
		Powerup.Grant( player, Kind, WarningSound, HitSound, EyesPath, ShieldPath );
		GetComponent<SupplyOrigin>()?.Collected( inventory );
		if ( PickupSound is not null ) MapAudio.Play( PickupSound, player.WorldPosition );
		if ( Kind is Artifact.Biosuit or Artifact.QuadDamage or Artifact.Pentagram or Artifact.Ring )
			PickupFeedback.Show( player, $"You got the {DisplayName}" );
		inventory.RunDoo( OnPickup, c => c.SetArgument( "user", player.GameObject ) );
		GameObject.Destroy();
		return false;
	}
}
