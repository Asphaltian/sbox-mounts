using Sandbox.Animation;

namespace Quake;

public sealed class Grunt : Monster
{
	[Property] public Graph Attack { get; set; }
	[Property] public Graph Pain { get; set; }
	[Property] public Graph PainB { get; set; }
	[Property] public Graph PainC { get; set; }
	[Property] public string PainSound { get; set; }
	[Property] public string PainSound2 { get; set; }
	public enum Activity { Idle, Run, Attack, Pain, PainB, PainC }
	[Sync( SyncFlags.FromHost )] public Activity Action { get; private set; }

	private TimeUntil finish;
	private TimeUntil fire;
	private bool pending;

	internal void BeginAttack()
	{
		if ( finish > 0 ) return;
		Action = Activity.Attack;
		finish = 0.9f;
		fire = 0.4f;
		pending = true;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Networking.IsHost && Health > 0 )
		{
			if ( pending && fire <= 0 )
			{
				pending = false;
				if ( Weapon is GruntGun gun ) gun.Discharge();
			}
			if ( finish <= 0 )
				Action = IsTravelling ? Activity.Run : Activity.Idle;
		}
		if ( !Renderer.IsValid() ) return;
		var graph = Action switch { Activity.Run => TravelGraph, Activity.Attack => Attack, Activity.Pain => Pain, Activity.PainB => PainB, Activity.PainC => PainC, _ => Idle };
		if ( Renderer.Animation.Graph != graph ) Renderer.Animation.Graph = graph;
	}

	private TimeUntil nextPain;
	protected override float GibThreshold => -35;

	protected override void OnDamaged( IDamageable.DamageEvent hit )
	{
		base.OnDamaged( hit );
		if ( Health <= 0 || hit.AcceptedDamage <= 0 || nextPain > 0 ) return;
		pending = false;
		float roll = Game.Random.Float();
		Action = roll < 0.2f ? Activity.Pain : roll < 0.6f ? Activity.PainB : Activity.PainC;
		nextPain = Action == Activity.Pain ? 0.6f : 1.1f;
		finish = Action switch { Activity.Pain => 0.6f, Activity.PainB => 1.4f, _ => 1.3f };
		PlayVoice( Action == Activity.Pain ? PainSound : PainSound2 );
	}


}

public sealed class GruntGun : PelletWeapon
{
	public override void PrimaryAttack() => (Holder as Grunt)?.BeginAttack();

	public override Transform GetMuzzleTransform() => Holder is Grunt grunt ? new Transform( grunt.EyePosition, grunt.WorldRotation ) : WorldTransform;

	internal void Discharge() => FirePellets( 4, new Vector2( 0.1f, 0.1f ) );
}
