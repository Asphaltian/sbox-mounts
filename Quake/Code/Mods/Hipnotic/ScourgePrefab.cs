using Sandbox.Animation;

namespace Quake.Mods.Hipnotic;

internal sealed class ScourgePrefab( string game ) : MonsterPrefab( game, "progs/scor.mdl", "Scourge", 88 / 0.6f, 80, 32, 88 )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string sequence ) => Graph.Load( $"{path}/{sequence}.ag" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		var npc = go.AddComponent<Scourge>();
		npc.Renderer = renderer;
		npc.Health = npc.MaxHealth = 300;
		npc.DisplayName = "Scourge";
		npc.EyeHeight = 49;
		npc.Idle = renderer.Animation.Graph = Clip( "stand.loop" );
		npc.Run = Clip( "walk.loop" );
		npc.Shoot = Clip( "shoot.loop" );
		npc.Sting = Clip( "sting" );
		npc.Pain = Clip( "pain" );
		npc.Death = npc.DeathC = Clip( "death" );
		npc.Gibs = new[] { "h_scourg", "gib1", "gib2", "gib3" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
		npc.GibSound = Sound( "player/udeath" );
		npc.DeathSound = Sound( "scourge/pain2" );
		npc.PainSound = Sound( "scourge/pain" );
		npc.SwingSound = Sound( "scourge/tailswng" );
		npc.HitSound = Sound( "shambler/smack" );
		npc.FireSound = Sound( "weapons/rocket1i" );
		if ( Host.AssetPath( game, "progs/spike.mdl", "vmdl" ) is { } spike ) npc.Spike = Model.Load( spike );
		var attack = new GameObject( go, true, "Claws and tail" ).AddComponent<ScourgeAttack>();
		attack.UsesAmmo = attack.UsesClips = false;
		attack.PrimaryDelay = 0.8f;
		attack.Npc = new() { MaxRange = 2048, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 4 };
		npc.Weapon = attack;
	}
}
