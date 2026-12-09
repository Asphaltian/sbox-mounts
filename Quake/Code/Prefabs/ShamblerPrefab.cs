using Sandbox.Animation;

namespace Quake;

internal sealed class ShamblerPrefab( string game, bool super = false )
	: MonsterPrefab( game, super ? "progs/shambler_blood.mdl" : "progs/shambler.mdl", super ? "Super Shambler" : "Shambler", 213, 98 / 1.2f, 32, 88 )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string sequence, string frames ) => Graph.Load( $"{path}/{(super ? frames : sequence)}.ag" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		var npc = super ? go.AddComponent<Mods.Mg3.SuperShambler>() : go.AddComponent<Shambler>();
		if ( super ) go.Tags.Add( "quake_orb_immune" );
		npc.Renderer = renderer;
		npc.DisplayName = go.Name;
		npc.Health = npc.MaxHealth = super ? 2000 : 600;
		npc.Idle = renderer.Animation.Graph = Clip( "stand.loop", "0-16.loop" );
		npc.Walk = Clip( "walk.loop", "17-28.loop" );
		npc.Run = Clip( "run.loop", "29-34.loop" );
		npc.Smash = Clip( "smash", "35-46" );
		npc.Left = Clip( "swingl", "56-64" );
		npc.Right = Clip( "swingr", "47-55" );
		npc.Magic = Clip( "magic.frames", "65-76.frames" );
		npc.Pain = Clip( "pain", "77-82" );
		npc.Death = npc.DeathC = Clip( "death", "83-93" );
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
		attack.MaxReach = super ? 1000 : 600;
		attack.Npc = new() { MaxRange = attack.MaxReach, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		npc.Weapon = attack;
	}
}
