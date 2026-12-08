using Sandbox.Animation;
using Sandbox.Npcs.Layers;

namespace Quake;

internal sealed class RotfishPrefab( string game ) : MonsterPrefab( game, "progs/fish.mdl", "Rotfish", 120, 80, height: 48, walkSequence: "swim", flight: FlyingLayer.FlyingBounds.WaterOnly )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string sequence ) => Graph.Load( $"{path}/{sequence}.ag" );
		string Sound( string sound ) => Host.AssetPath( game, $"sound/fish/{sound}.wav", "vsnd" );
		var fish = go.AddComponent<Rotfish>();
		fish.DisplayName = "Rotfish";
		fish.Health = fish.MaxHealth = 25;
		fish.EyeHeight = 24;
		fish.Renderer = renderer;
		fish.Idle = renderer.Animation.Graph = Clip( "swim.loop" );
		fish.Run = Clip( "swim.frames" );
		fish.Bite = Clip( "attack" );
		fish.Pain = Clip( "pain" );
		fish.Death = fish.DeathC = Clip( "death" );
		fish.DeathSound = Sound( "death" );
		fish.BiteSound = Sound( "bite" );
		fish.IdleSound = Sound( "idle" );
		var teeth = new GameObject( go, true, "Teeth" ).AddComponent<FishTeeth>();
		teeth.UsesAmmo = teeth.UsesClips = false;
		teeth.PrimaryDelay = 1.8f;
		teeth.Npc = new() { MaxRange = 60, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		fish.Weapon = teeth;
	}
}
