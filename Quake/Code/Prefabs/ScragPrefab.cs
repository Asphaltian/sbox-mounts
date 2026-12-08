using Sandbox.Animation;
using Sandbox.Npcs.Layers;

namespace Quake;

internal sealed class ScragPrefab( string game ) : MonsterPrefab( game, "progs/wizard.mdl", "Scrag", 160, 80, walkSequence: "hover", flight: FlyingLayer.FlyingBounds.Anywhere )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		var npc = go.AddComponent<Scrag>();
		npc.Renderer = renderer;
		npc.DisplayName = "Scrag";
		npc.Health = npc.MaxHealth = 80;
		npc.Idle = renderer.Animation.Graph = Clip( "hover.loop" );
		npc.Run = Clip( "fly.loop" );
		npc.Attack = Clip( "magatt.frames" );
		npc.Pain = Clip( "pain" );
		npc.Death = npc.DeathC = Clip( "death" );
		npc.Gibs = new[] { "h_wizard", "gib2", "gib2", "gib2" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
		npc.GibSound = Sound( "player/udeath" );
		npc.DeathSound = Sound( "wizard/wdeath" );
		npc.PainSound = Sound( "wizard/wpain" );
		npc.AttackSound = Sound( "wizard/wattack" );
		npc.HitSound = Sound( "wizard/hit" );
		if ( Host.AssetPath( game, "progs/w_spike.mdl", "vmdl" ) is { } spike ) npc.Spike = Model.Load( spike );
		var attack = new GameObject( go, true, "Spikes" ).AddComponent<ScragSpikes>();
		attack.UsesAmmo = attack.UsesClips = false;
		attack.PrimaryDelay = 2.9f;
		attack.Npc = new() { MaxRange = 1000, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		npc.Weapon = attack;
	}
}
