namespace Quake;

[Hide]
public sealed class MapTrigger : Component, Component.ITriggerListener, Component.IDamageable
{
	[Property] public Doo OnTriggered { get; set; }
	[Property] public int Count { get; set; } = 1;
	[Property] public bool AnnounceCount { get; set; }
	[Property] public float Wait { get; set; }
	[Property] public float ShootHealth { get; set; }
	[Property] public Vector3 TouchDirection { get; set; }
	[Property] public MapSecrets Secrets { get; set; }
	[Property] public string Message { get; set; }
	[Property] public string Sound { get; set; }

	private float damage;
	private TimeUntil next;
	private bool spent;

	public void Activate( GameObject user = null )
	{
		if ( !Networking.IsHost || spent || next > 0 || Count <= 0 ) return;
		Count--;
		if ( AnnounceCount && user.IsValid() && user.GetComponent<PlayerController>().IsValid() )
		{
			var progress = Count switch
			{
				0 => "Sequence completed!",
				< 4 => $"Only {Count} more to go...",
				_ => "There are more to go..."
			};
			MapSecrets.ShowMessage( progress, user.Network.Owner );
		}
		if ( Count > 0 ) return;
		spent = Wait < 0;
		next = Wait;
		damage = 0;
		Count = 1;
		if ( Sound is not null ) MapAudio.Play( Sound, WorldPosition );
		if ( Secrets.IsValid() ) Secrets.Discover();
		MapSecrets.ShowMessage( Message, user.IsValid() ? user.Network.Owner : null );
		RunDoo( OnTriggered, c => c.SetArgument( "user", user ) );
	}

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( ShootHealth > 0 || !other.IsValid() || other.GetComponentInParent<PlayerController>() is not { } player ) return;
		if ( TouchDirection != Vector3.Zero && Vector3.Dot( player.EyeAngles.Forward, TouchDirection ) < 0 ) return;
		Activate( player.GameObject );
	}

	void IDamageable.OnDamage( in DamageInfo hit )
	{
		if ( !Networking.IsHost || ShootHealth <= 0 || spent || next > 0 ) return;
		damage += DamageRules.FromAttacker( hit.Damage, hit.Attacker );
		if ( damage >= ShootHealth ) Activate( hit.Attacker );
	}
}
