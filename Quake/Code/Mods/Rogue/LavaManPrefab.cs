using Sandbox.Animation;

namespace Quake.Mods.Rogue;

internal sealed class LavaManPrefab( string game ) : MonsterPrefab( game, "progs/lavaman.mdl", "Lava Man", 20, 20, 32, 88 )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		go.Tags.Add( "quake_orb_immune" );
		go.Tags.Add( "quake_lava_man" );
		var npc = go.AddComponent<LavaMan>();
		npc.DisplayName = "Lava Man";
		npc.Renderer = renderer;
		npc.Health = npc.MaxHealth = 1500;
		npc.EyeHeight = 72;
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		npc.Rise = renderer.Animation.Graph = Clip( "rise" );
		npc.Run = Clip( "walk.loop" );
		npc.Idle = Clip( "walk.frames" );
		npc.Cast = Clip( "attack" );
		npc.Pain = Clip( "shocka" );
		npc.Death = npc.DeathC = Clip( "death" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/boss1/{name}.wav", "vsnd" );
		npc.EmergeSound = Sound( "out1" );
		npc.SightSound = Sound( "sight1" );
		npc.ThrowSound = Sound( "throw" );
		npc.DeathSound = Sound( "death" );
		npc.Colors = Splash.LavaColors( Host.GetPalette( game ) );
		npc.Explosion = Host.AssetPath( game, "progs/s_explod.spr", "sprite" );
		if ( Host.AssetPath( game, "progs/lavaball.mdl", "vmdl" ) is { } ball ) npc.Ball = Model.Load( ball );
		var attack = new GameObject( go, true, "Lava throw" ).AddComponent<LavaThrow>();
		attack.UsesAmmo = attack.UsesClips = false;
		attack.PrimaryDelay = 0.1f;
		attack.Npc = new() { MaxRange = 2048, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		npc.Weapon = attack;
	}
}
