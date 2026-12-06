using Sandbox;
using Sandbox.Animation;

namespace UnrealEngine2.Postal2.Weapons;

internal sealed record BucketSetup( string Mesh, float Draw, float Prep, float End, string Ammo, string[] Sounds ) : WeaponSetup
{
	public override Weapon Create( GameObject root, string mount )
	{
		float Duration( string clip ) => Clip.Load( $"mount://{mount}/{Mesh}/{clip}.anim" ).Duration;
		var bucket = root.AddComponent<Bucket>();
		bucket.DeployTime = Duration( "Load" ) / Draw;
		bucket.PrepareTime = Weapon.FireTweenDuration + Duration( "Holster" ) / Prep;
		bucket.PrimaryDelay = Weapon.FireTweenDuration + Duration( "Load" ) / End;
		bucket.PrimaryAmmoType = GameResource.Load<BaseAmmoResource>( $"mount://{mount}/{Ammo}" );
		bucket.MilkingSounds = System.Array.ConvertAll( Sounds, path => $"mount://{mount}/sounds/{path}.vsnd" );
		bucket.StartingAmmo = 0;
		bucket.UsesAmmo = false;
		bucket.UsesClips = false;
		return bucket;
	}
}
