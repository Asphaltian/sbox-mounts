using Sandbox.Animation;

namespace Quake;

internal sealed class ShamblerPrefab( string game ) : MonsterPrefab( game, "progs/shambler.mdl", "Shambler", 213, 98 / 1.2f, 32, 88 )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		var npc = go.AddComponent<Shambler>();
		npc.Renderer = renderer;
		npc.DisplayName = "Shambler";
		npc.Health = npc.MaxHealth = 600;
		npc.Idle = renderer.Animation.Graph = Clip( "stand.loop" );
		npc.Run = Clip( "run.loop" );
		npc.Smash = Clip( "smash" );
		npc.Left = Clip( "swingl" );
		npc.Right = Clip( "swingr" );
		npc.Magic = Clip( "magic.frames" );
		npc.Pain = Clip( "pain" );
		npc.Death = npc.DeathC = Clip( "death" );
		npc.Gibs = new[] { "h_shams", "gib1", "gib2", "gib3" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
		npc.GibSound = Sound( "player/udeath" );
		npc.DeathSound = Sound( "shambler/sdeath" );
		npc.SwingSound = Sound( "shambler/melee1" );
		npc.LeftSound = Sound( "shambler/melee2" );
		npc.ContactSound = Sound( "shambler/smack" );
		npc.ChargeSound = Sound( "shambler/sattck1" );
		npc.DischargeSound = Sound( "shambler/sboom" );
		npc.PainSound = Sound( "shambler/shurt2" );

		if ( Host.AssetPath( game, "progs/s_light.mdl", "vmdl" ) is { } chargePath && Model.Load( chargePath ) is { IsError: false } chargeModel )
		{
			var charge = new GameObject( renderer.GameObject, true, "Lightning charge" ).AddComponent<SkinnedModelRenderer>();
			charge.Model = chargeModel;
			charge.UseAnimGraph = true;
			charge.Animation.Graph = Graph.Load( $"{chargePath}/frame.frames.ag" );
			charge.Enabled = false;
			npc.Charge = charge;
		}

		var attack = new GameObject( go, true, "Attack" ).AddComponent<ShamblerAttack>();
		if ( Host.AssetPath( game, "progs/bolt.mdl", "vmdl" ) is { } bolt ) attack.Bolt = Model.Load( bolt );
		attack.UsesAmmo = attack.UsesClips = false;
		attack.PrimaryDelay = 0.1f;
		attack.Npc = new() { MaxRange = 600, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		npc.Weapon = attack;
	}
}
