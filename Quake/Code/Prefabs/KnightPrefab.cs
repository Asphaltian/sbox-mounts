using Sandbox.Animation;

namespace Quake;

internal sealed class KnightPrefab( string game ) : MonsterPrefab( game, ModelFile, "Knight", 140, 43 / 1.4f )
{
	internal const string ModelFile = "progs/knight.mdl";
	internal const string Prefab = "npcs/knight.prefab";

	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		var knight = go.AddComponent<Knight>();
		knight.Renderer = renderer;
		knight.Health = knight.MaxHealth = 75;
		knight.DisplayName = "Knight";
		knight.EyeHeight = 49;
		knight.Idle = renderer.Animation.Graph = Graph.Load( $"{path}/stand.loop.ag" );
		knight.Run = Graph.Load( $"{path}/runb.loop.ag" );
		knight.Attack = Graph.Load( $"{path}/attackb.ag" );
		knight.Charge = Graph.Load( $"{path}/runattack.ag" );
		knight.Pain = Graph.Load( $"{path}/pain.ag" );
		knight.LongPain = Graph.Load( $"{path}/painb.ag" );
		knight.Death = Graph.Load( $"{path}/death.ag" );
		knight.DeathC = Graph.Load( $"{path}/deathb.ag" );
		knight.Gibs = new[] { "h_knight", "gib1", "gib2", "gib3" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		knight.SwordSound = Sound( "knight/sword1" );
		knight.SwordSound2 = Sound( "knight/sword2" );
		knight.DeathSound = Sound( "knight/kdeath" );
		knight.PainSound = Sound( "knight/khurt" );
		knight.GibSound = Sound( "player/udeath" );
		var sword = new GameObject( go, true, "Sword" ).AddComponent<KnightSword>();
		sword.UsesAmmo = sword.UsesClips = false;
		sword.PrimaryDelay = 1;
		sword.Npc = new() { MaxRange = 110, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		knight.Weapon = sword;
	}
}
