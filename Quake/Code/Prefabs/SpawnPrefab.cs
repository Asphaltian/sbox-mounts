using Sandbox.Animation;

namespace Quake;

internal sealed class SpawnPrefab( string game, bool slime = false ) : MonsterPrefab( game, "progs/tarbaby.mdl", slime ? "Slime" : "Spawn", 12, 20 )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/blob/{name}.wav", "vsnd" );
		var spawn = slime ? go.AddComponent<Mods.Mg3.Slime>() : go.AddComponent<Spawn>();
		spawn.Renderer = renderer;
		spawn.DisplayName = go.Name;
		if ( spawn is Mods.Mg3.Slime variant && Host.AssetPath( game, "progs/v_spike.mdl", "vmdl" ) is { } spike )
		{
			variant.Spike = Model.Load( spike );
			variant.ChildPrefab = Path;
		}
		spawn.Health = spawn.MaxHealth = 80;
		spawn.Idle = renderer.Animation.Graph = Clip( "walk.frames" );
		spawn.Run = Clip( "run.loop" );
		spawn.Jump = Clip( "jump" );
		spawn.Fly = Clip( "fly.loop" );
		spawn.Death = spawn.DeathC = Clip( "exp" );
		spawn.HitSound = Sound( "hit1" );
		spawn.LandSound = Sound( "land1" );
		spawn.ExplosionSound = Sound( "death1" );
		spawn.ExplosionSprite = Host.AssetPath( game, "progs/s_explod.spr", "sprite" );
		go.GetComponent<BoxCollider>( includeDisabled: true ).Elasticity = 0.5f;
		go.AddComponent<BounceContact>().Monster = spawn;
		var bounce = new GameObject( go, true, "Bounce" ).AddComponent<BounceAttack>();
		bounce.UsesAmmo = bounce.UsesClips = false;
		bounce.PrimaryDelay = 0.1f;
		bounce.Npc = new() { MaxRange = 1000, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		spawn.Weapon = bounce;
	}
}
