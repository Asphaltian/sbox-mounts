using Sandbox.Animation;
using Sandbox.Npcs.Layers;

namespace Quake.Mods.Rogue;

internal sealed class WrathPrefab( string game, bool overlord = false ) : MonsterPrefab( game, overlord ? "progs/s_wrath.mdl" : "progs/wrath.mdl", overlord ? "Overlord" : "Wrath", 120, 80, height: overlord ? 56 : 64, walkSequence: overlord ? "s_wtwk" : "wrthwk", flight: FlyingLayer.FlyingBounds.Anywhere )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Wrath npc = overlord ? go.AddComponent<Overlord>() : go.AddComponent<Wrath>();
		npc.DisplayName = overlord ? "Overlord" : "Wrath";
		npc.Health = npc.MaxHealth = overlord ? 1000 : 400;
		npc.Renderer = renderer;
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		string prefix = overlord ? "s_wt" : "wrth";
		npc.Idle = renderer.Animation.Graph = Clip( overlord ? "s_wrtfrm.loop" : "wrthfrme.loop" );
		npc.Run = Clip( prefix + "wk.loop" );
		npc.Casts = [Clip( prefix + "aa" ), Clip( prefix + "ab" ), Clip( prefix + "ac" )];
		npc.Pains = [Clip( prefix + "pa" ), Clip( prefix + "pb" )];
		npc.Death = npc.DeathC = Clip( prefix + "dt.frames" );
		string[] gibs = overlord ? ["s_wrtgb2", "s_wrtgb3", "wrthgib1", "wrthgib2", "wrthgib3"] : ["wrthgib1", "wrthgib2", "wrthgib3"];
		npc.Gibs = gibs.Select( n => Host.AssetPath( game, $"progs/{n}.mdl", "vmdl" ) ).ToArray();
		if ( npc is Overlord boss )
		{
			boss.FleshGibs = new[] { "gib1", "gib2", "gib3" }.Select( n => Host.AssetPath( game, $"progs/{n}.mdl", "vmdl" ) ).ToArray();
			boss.Missile = Clip( "s_wtba" );
			boss.SmashSound = Sound( "s_wrath/smash" );
		}
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		npc.CastSound = Sound( "wrath/watt" );
		npc.PainSound = Sound( "wrath/wpain" );
		npc.DeathSound = Sound( "wrath/wdthc" );
		npc.ImpactSound = Sound( "weapons/r_exp3" );
		if ( Host.GetPalette( game ) is { Length: >= 12 } colors )
			npc.BurstColors = Enumerable.Range( 0, 4 ).Select( i => new Color32( colors[i * 3], colors[i * 3 + 1], colors[i * 3 + 2] ) ).ToArray();
		npc.Explosion = Host.AssetPath( game, "progs/s_explod.spr", "sprite" );
		if ( Host.AssetPath( game, "progs/w_ball.mdl", "vmdl" ) is { } ball ) npc.Ball = Model.Load( ball );
		var cast = new GameObject( go, true, "Energy ball" ).AddComponent<WrathCast>();
		cast.UsesAmmo = cast.UsesClips = false;
		cast.PrimaryDelay = 0.1f;
		cast.Npc = new() { MaxRange = 1000, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		npc.Weapon = cast;
	}
}
