using Sandbox;
using System.Linq;

namespace UnrealEngine2.Postal2.Npcs;

public sealed partial class MountedPawn
{
	[Property] public bool CanBeBackstabbed { get; set; }
	[Property] public string ThroatSpout { get; set; }
	bool throatCut, throatCrawl;
	Vector3? punctureDirection;
	public record struct PunctureEffects( string Mist, string Spout, float ImpactRatio );
	[Property] public PunctureEffects Puncture { get; set; }

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void PlayPunctureMist( string effect, Vector3 position, Vector3 velocity, Vector3 ownerVelocity )
	{
		if ( Application.IsDedicatedServer || GameObject.GetPrefab( effect ) is not { } prefab ) return;
		var layers = prefab.Clone( position ).GetComponentsInChildren<ParticleEffect>().ToArray();
		if ( layers.Length == 0 ) return;
		for ( int i = 0; i < layers.Length - 1; i++ )
		{
			var layer = layers[i];
			var ranges = layer.InitialVelocity;
			layer.InitialVelocity = new()
			{
				X = new( ranges.X.Constants.x, ranges.X.Constants.y + ownerVelocity.x ),
				Y = new( ranges.Y.Constants.x, ranges.Y.Constants.y + ownerVelocity.y ),
				Z = new( ranges.Z.Constants.x, ranges.Z.Constants.y + ownerVelocity.z )
			};
		}
		layers[^1].InitialVelocity = new() { X = new( 0, velocity.x ), Y = new( 0, velocity.y ), Z = new( 0, velocity.z ) };
	}

	void CutThroat( DamageInfo hit )
	{
		throatCut = true;
		var fleeing = Health > 0 && Animation.IsGrounded && CrawlHull.IsValid();
		BloodSpout.Attach( Neck, ThroatSpout, this, hit.Attacker, fleeing );
		if ( fleeing )
		{
			GetComponent<CarriedAccessories>()?.Drop();
			TossWeapon();
			FleeFromThreat( hit.Attacker );
		}
	}

	internal void CrawlFromWound( GameObject attacker )
	{
		throatCrawl = true;
		GetSchedule<WoundedCrawlSchedule>().Attacker = attacker;
		EndCurrentSchedule();
	}
}

public sealed class BloodSpout : Component
{
	const float Duration = 12;

	internal static void Attach( GameObject bone, string path, MountedPawn victim = null, GameObject attacker = null, bool fleeing = false, Vector3 direction = default )
	{
		var obj = new GameObject( bone, false, "Blood spout" ) { NetworkMode = NetworkMode.Object };
		var spout = obj.AddComponent<BloodSpout>();
		spout.DirectionOffset = direction;
		spout.Victim = victim;
		spout.Attacker = attacker;
		spout.Fleeing = fleeing;
		spout.Effect = GameObject.GetPrefab( path );
		spout.Expires = Duration;
		obj.Enabled = true;
		obj.NetworkSpawn( true, null );
	}

	[Property] public Vector3 DirectionOffset { get; set; }
	[Property] public MountedPawn Victim { get; set; }
	[Property] public GameObject Attacker { get; set; }
	[Property] public GameObject Effect { get; set; }
	[Sync( SyncFlags.FromHost )] public TimeUntil Expires { get; set; }
	internal bool Fleeing { get; set; }
	ParticleEffect[] layers;

	protected override void OnStart()
	{
		if ( Application.IsDedicatedServer || !Effect.IsValid() ) return;
		var stream = Effect.Clone( global::Transform.Zero, GameObject );
		stream.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		layers = stream.GetComponentsInChildren<ParticleEffect>().ToArray();
	}

	protected override void OnUpdate()
	{
		if ( Networking.IsHost )
		{
			if ( Expires <= 0 )
			{
				if ( Victim.IsValid() && Victim.Health > 0 )
				{
					var hit = new DamageInfo( Victim.Health, Attacker, GameObject ) { Position = WorldPosition };
					hit.Tags.Add( "slash" );
					((IDamageable)Victim).OnDamage( hit );
				}
				GameObject.Destroy();
				return;
			}
			if ( Fleeing && Expires <= Duration - 5 && Victim.IsValid() && Victim.Health > 0 )
			{
				Fleeing = false;
				Victim.CrawlFromWound( Attacker );
			}
		}
		if ( layers is null ) return;
		float elapsed = (Duration - (float)Expires).Clamp( 0, Duration );
		var speed = (100 + elapsed % 0.8f * (300 - 10 * elapsed)) * Units.InchesPerUnit;
		var direction = (WorldRotation.Forward + DirectionOffset).Normal;
		Weapons.FluidPour.SetVelocity( layers, (direction.WithZ( -direction.z ) + Vector3.Up) * speed, 0 );
	}
}
