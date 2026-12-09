using Sandbox.Animation;
using Sandbox.Npcs;
using Sandbox.Npcs.Layers;

namespace Quake;

internal abstract class MonsterPrefab( string game, string modelFile, string title, float speed, float walkSpeed, int radius = 16, int height = 64, string walkSequence = "walk", FlyingLayer.FlyingBounds? flight = null ) : ResourceLoader<GameMount>
{
	internal static readonly Dictionary<string, (string Model, string Path, System.Func<string, ResourceLoader<GameMount>> Create)> Types = new()
	{
		["monster_armagon"] = ("progs/armalegs.mdl", "npcs/armagon.prefab", game => new Mods.Hipnotic.ArmagonPrefab( game )),
		["monster_scourge"] = ("progs/scor.mdl", "npcs/scourge.prefab", game => new Mods.Hipnotic.ScourgePrefab( game )),
		["monster_gremlin"] = ("progs/grem.mdl", "npcs/gremlin.prefab", game => new Mods.Hipnotic.GremlinPrefab( game )),
		["monster_shambler"] = ("progs/shambler.mdl", "npcs/shambler.prefab", game => new ShamblerPrefab( game )),
		["monster_super_shambler"] = ("progs/shambler_blood.mdl", "npcs/super_shambler.prefab", game => new ShamblerPrefab( game, super: true )),
		["monster_boss"] = ("progs/boss.mdl", "npcs/chthon.prefab", game => new ChthonPrefab( game )),
		["monster_oldone"] = ("progs/oldone.mdl", "npcs/shub_niggurath.prefab", game => new OldOnePrefab( game )),
		["monster_army"] = (GruntPrefab.ModelFile, GruntPrefab.Prefab, game => new GruntPrefab( game )),
		["monster_ranged_knight"] = ("progs/rknight.mdl", "npcs/ranged_knight.prefab", game => new Mods.Mg3.RangedKnightPrefab( game )),
		["monster_hell_knight"] = ("progs/hknight.mdl", "npcs/death_knight.prefab", game => new DeathKnightPrefab( game )),
		["monster_knight"] = (KnightPrefab.ModelFile, KnightPrefab.Prefab, game => new KnightPrefab( game )),
		["monster_dragon"] = ("progs/dragon.mdl", "npcs/dragon.prefab", game => new Mods.Rogue.DragonPrefab( game )),
		["monster_super_wrath"] = ("progs/s_wrath.mdl", "npcs/overlord.prefab", game => new Mods.Rogue.WrathPrefab( game, true )),
		["monster_wrath"] = ("progs/wrath.mdl", "npcs/wrath.prefab", game => new Mods.Rogue.WrathPrefab( game )),
		["monster_lava_man"] = ("progs/lavaman.mdl", "npcs/lava_man.prefab", game => new Mods.Rogue.LavaManPrefab( game )),
		["monster_sword"] = ("progs/sword.mdl", "npcs/phantom_swordsman.prefab", game => new Mods.Rogue.PhantomSwordsmanPrefab( game )),
		["monster_eel"] = ("progs/eel2.mdl", "npcs/eel.prefab", game => new Mods.Rogue.EelPrefab( game )),
		["monster_fish"] = ("progs/fish.mdl", "npcs/rotfish.prefab", game => new RotfishPrefab( game )),
		["monster_tarbaby"] = ("progs/tarbaby.mdl", "npcs/spawn.prefab", game => new SpawnPrefab( game )),
		["monster_shalrath"] = ("progs/shalrath.mdl", "npcs/vore.prefab", game => new VorePrefab( game )),
		["monster_orb"] = ("progs/teleporter_eye_blink.mdl", "npcs/orb.prefab", game => new Mods.Mg3.OrbPrefab( game )),
		["monster_wizard"] = ("progs/wizard.mdl", "npcs/scrag.prefab", game => new ScragPrefab( game )),
		["monster_demon1"] = ("progs/demon.mdl", "npcs/fiend.prefab", game => new FiendPrefab( game )),
		["monster_zombie"] = ("progs/zombie.mdl", "npcs/zombie.prefab", game => new ZombiePrefab( game )),
		["monster_mummy"] = ("progs/mummy.mdl", "npcs/mummy.prefab", game => new Mods.Rogue.MummyPrefab( game )),
		["monster_ogre"] = ("progs/ogre.mdl", "npcs/ogre.prefab", game => new OgrePrefab( game )),
		["monster_ogre_rocket"] = ("progs/ogre_rocket.mdl", "npcs/rocket_ogre.prefab", game => new Mods.Mg3.RocketOgrePrefab( game )),
		["monster_enforcer"] = ("progs/enforcer.mdl", "npcs/enforcer.prefab", game => new EnforcerPrefab( game )),
		["monster_demodog"] = ("progs/dog_explosive.mdl", "npcs/demodog.prefab", game => new Mods.Mg3.DemodogPrefab( game )),
		["monster_dog"] = ("progs/dog.mdl", "npcs/dog.prefab", game => new DogPrefab( game ))
	};

	protected override object Load()
	{
		var path = Host.AssetPath( game, modelFile, "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
		var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
			.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", path );
		using ( builder.Scope() )
		{
			Game.ActiveScene.Enabled = false;
			var go = new GameObject( true, title ) { NetworkMode = NetworkMode.Object };
			go.Tags.Add( "passaudio" );
			var hull = go.AddComponent<BoxCollider>();
			hull.Center = Vector3.Up * (height * 0.5f);
			hull.Scale = new Vector3( radius * 2, radius * 2, height );
			var body = go.AddComponent<Rigidbody>();
			body.Locking = new() { Roll = true, Pitch = true };
			body.EnableImpactDamage = false;
			if ( flight is { } bounds )
			{
				var movement = bounds == FlyingLayer.FlyingBounds.WaterOnly ? go.AddComponent<SwimLayer>() : go.AddComponent<FlyingLayer>();
				movement.Bounds = bounds;
				movement.RunSpeed = speed;
				movement.HoverHeight = bounds == FlyingLayer.FlyingBounds.WaterOnly ? 0 : height;
			}
			else
			{
				var agent = go.AddComponent<NavMeshAgent>();
				agent.Height = height;
				agent.Radius = radius;
				go.AddComponent<NavigationLayer>().RunSpeed = speed;
			}
			var eyes = go.AddComponent<SensesLayer>();
			eyes.SightRange = 2048;
			eyes.FieldOfView = 180;
			var visual = new GameObject( go, true, "Body" ) { LocalPosition = Vector3.Up * 24 };
			var renderer = visual.AddComponent<SkinnedModelRenderer>();
			renderer.Model = model;
			renderer.UseAnimGraph = true;
			Configure( go, renderer, path, game );
			if ( go.GetComponent<BaseInventoryComponent>( true ) is null ) go.AddComponent<BaseNpcInventory>();
			go.GetComponent<Monster>( true ).Walk ??= Graph.Load( $"{path}/{walkSequence}.loop.ag" );
			go.GetComponent<MovementLayer>( true ).WalkSpeed = walkSpeed;
		}
		return builder.Create();
	}

	protected abstract void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game );
}
