using Sandbox.Animation;

namespace Quake;

internal sealed class OgrePrefab( string game ) : MonsterPrefab( game, "progs/ogre.mdl", "Ogre", 135, 26.875f, 32, 88 )
{
	internal const string Backpack = "items/ogre_backpack.prefab";

	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		var npc = go.AddComponent<Ogre>();
		npc.Renderer = renderer;
		npc.Health = npc.MaxHealth = 200;
		npc.DisplayName = "Ogre";
		npc.EyeHeight = 49;
		npc.Idle = renderer.Animation.Graph = Clip( "stand.loop" );
		npc.Run = Clip( "run.loop" );
		npc.Swing = Clip( "swing" );
		npc.Smash = Clip( "smash" );
		npc.Shoot = Clip( "shoot.frames" );
		npc.Pain = [Clip( "pain" ), Clip( "painb" ), Clip( "painc" ), Clip( "paind" ), Clip( "paine" )];
		npc.Death = Clip( "death" );
		npc.DeathC = Clip( "bdeath" );
		npc.Gibs = new[] { "h_ogre", "gib3", "gib3", "gib3" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
		npc.Backpack = Host.PrefabPath( game, GruntPrefab.BackpackModel, Backpack );
		npc.DeathSound = Sound( "ogre/ogdth" );
		npc.GibSound = Sound( "player/udeath" );
		npc.PainSound = Sound( "ogre/ogpain1" );
		npc.SawSound = Sound( "ogre/ogsawatk" );
		npc.FireSound = Sound( "weapons/grenade" );
		var gun = new GameObject( go, true, "Grenade launcher" ).AddComponent<OgreWeapon>();
		gun.UsesAmmo = gun.UsesClips = false;
		gun.Grenade = true;
		gun.PrimaryDelay = 0.7f;
		gun.Npc = new() { MaxRange = 1000, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 1 };
		if ( Host.AssetPath( game, "progs/grenade.mdl", "vmdl" ) is { } model ) gun.Missile = Model.Load( model );
		gun.BounceSound = Sound( "weapons/bounce" );
		gun.ExplosionSound = Sound( "weapons/r_exp3" );
		gun.ExplosionSprite = Host.AssetPath( game, "progs/s_explod.spr", "sprite" );
		npc.Weapon = gun;
	}
}
