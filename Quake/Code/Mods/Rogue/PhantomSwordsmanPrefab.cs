using Sandbox.Animation;

namespace Quake.Mods.Rogue;

internal sealed class PhantomSwordsmanPrefab( string game ) : MonsterPrefab( game, "progs/sword.mdl", "Phantom Swordsman", 140, 0, walkSequence: "stand" )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		var sword = go.AddComponent<PhantomSwordsman>();
		sword.DisplayName = "Phantom Swordsman";
		sword.Renderer = renderer;
		sword.Health = sword.MaxHealth = 150;
		sword.EyeHeight = 49;
		sword.Idle = renderer.Animation.Graph = Graph.Load( $"{path}/stand.loop.ag" );
		sword.Run = Graph.Load( $"{path}/runb.loop.ag" );
		sword.Slash = Graph.Load( $"{path}/attackb.ag" );
		sword.Death = Graph.Load( $"{path}/death.ag" );
		sword.DeathC = Graph.Load( $"{path}/deathb.ag" );
		sword.SwingSound = Host.AssetPath( game, "sound/knight/sword1.wav", "vsnd" );
		sword.FallSound = Host.AssetPath( game, "sound/player/axhit2.wav", "vsnd" );

		var slash = new GameObject( go, true, "Slash" ).AddComponent<PhantomSlash>();
		slash.UsesAmmo = slash.UsesClips = false;
		slash.PrimaryDelay = 1;
		slash.Npc = new() { MaxRange = 80, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		sword.Weapon = slash;
	}
}
