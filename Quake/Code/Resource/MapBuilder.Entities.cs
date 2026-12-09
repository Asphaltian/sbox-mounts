using System;
using Door = Sandbox.Mapping.Door;
using Button = Sandbox.Mapping.Button;

namespace Quake;

partial class MapBuilder
{
	private static readonly Dictionary<int, (string Move, string Stop)> DoorSounds = new()
	{
		[1] = ("sound/doors/doormv1.wav", "sound/doors/drclos4.wav"),
		[2] = ("sound/doors/hydro1.wav", "sound/doors/hydro2.wav"),
		[3] = ("sound/doors/stndr1.wav", "sound/doors/stndr2.wav"),
		[4] = ("sound/doors/ddoor1.wav", "sound/doors/ddoor2.wav"),
	};

	private static readonly Dictionary<int, string> ButtonSounds = new()
	{
		[0] = "sound/buttons/airbut1.wav",
		[1] = "sound/buttons/switch21.wav",
		[2] = "sound/buttons/switch02.wav",
		[3] = "sound/buttons/switch04.wav",
	};

	private readonly record struct PendingDoor( Door Door, BBox Bounds, bool DontLink, KeyColor Key, bool Automatic, bool Toggle );

	private readonly Dictionary<string, GameObject> destinations = new( StringComparer.Ordinal );
	private readonly List<(Teleporter Portal, string Target)> portals = [];
	private string[] teleportSounds;
	private Color32[] teleportColors;

	private string[] TeleportSounds() => teleportSounds ??= Enumerable.Range( 1, 5 )
		.Select( n => Host.AssetPath( PakDir, $"sound/misc/r_tele{n}.wav", "vsnd" ) ).Where( path => path is not null ).ToArray();

	private Color32[] TeleportColors() => teleportColors ??= Host.GetPalette( PakDir ) is { Length: >= 45 } palette
		? Enumerable.Range( 7, 8 ).Select( i => new Color32( palette[i * 3], palette[i * 3 + 1], palette[i * 3 + 2] ) ).ToArray() : [];

	private readonly HashSet<int> lightSwitches = [];

	private GameObject finaleView, teleportTrain;
	private readonly List<Door> electrodes = [];
	private Chthon lavaBoss;
	private MapSecrets secrets;
	private LevelTransition transition;
	private RuneProgress runes;

	private void SpawnEntities( Quake.BSP.File file, GameObject world )
	{
		runes = world.AddComponent<RuneProgress>();
		if ( file.Entities.Any( e => e.TypeName == "info_player_start" ) )
		{
			var loadout = world.AddComponent<CampaignLoadout>();
			loadout.Weapons = Gun.Types.Select( gun => Host.WeaponPath( PakDir, gun ) ).ToArray();
			loadout.AmmoPools = Ammo.All.Select( ammo => $"mount://{Host.Ident}/{ammo.Pool}" )
				.Where( path => Host.GetByPath( path ) is AmmoPool ).Select( path => GameResource.Load<BaseAmmoResource>( path ) ).ToArray();
		}
		if ( file.Entities.Any( e => e.TypeName == "trigger_secret" ) )
			secrets = world.AddComponent<MapSecrets>();
		if ( file.Entities.Any( e => e.TypeName == "trigger_changelevel" ) )
		{
			transition = world.AddComponent<LevelTransition>();
			transition.Charset = Host.HudPicture( PakDir, "conchars" );
			transition.CompletionArt = Host.AssetPath( PakDir, "gfx/complete.lmp", "vtex" );
			SetEpisodeEnding( transition );
			if ( Host.MusicPath( PakDir, 3 ) is { } track )
				world.GetOrAddComponent<MapMusic>().IntermissionTrack = track;
			transition.Skill = skill;
			transition.Secrets = secrets;
			transition.Runes = runes;
		}
		foreach ( var corner in file.Entities )
			if ( corner.TypeName == "path_corner" && !string.IsNullOrEmpty( corner.TargetName ) && Difficulty.Includes( skill, corner.GetValue<int>( "spawnflags" ) ) )
				corners.TryAdd( corner.TargetName, corner );

		foreach ( var entity in file.Entities )
			SpawnEntity( file, entity, world );

		foreach ( var (portal, target) in portals )
			portal.Destination = destinations.GetValueOrDefault( target );

		LinkDoors( _doors );
		foreach ( var wire in wiring ) wire();
		wiring.Clear();
	}

	private void SpawnEntity( Quake.BSP.File file, Quake.BSP.File.ObjectEntry entity, GameObject world )
	{
		if ( !Difficulty.Includes( skill, entity.GetValue<int>( "spawnflags" ) ) ) return;

		if ( Ammo.All.FirstOrDefault( a => a.Entity == entity.TypeName ) is { } ammo )
		{
			var large = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
			SpawnAmmo( entity, ammo, large );
			return;
		}

		if ( entity.TypeName is "light" or "light_fluoro" or "light_fluorospark" && !string.IsNullOrEmpty( entity.TargetName ) )
		{
			int style = entity.GetValue<int>( "style" );
			if ( style is >= 32 and < 64 && lightSwitches.Add( style ) )
			{
				var go = new GameObject( world, true, entity.TargetName ) { NetworkMode = NetworkMode.Object };
				var light = go.AddComponent<SwitchableLight>();
				light.Style = style;
				light.StartsOff = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
				RegisterInput( entity.TargetName, light, "Quake.SwitchableLight.Toggle" );
			}
		}

		switch ( entity.TypeName == "monster_ogre_marksman" ? "monster_ogre" : entity.TypeName )
		{
			case "func_rotate_entity" or "func_rotate_door":
				AddHipnoticRotator( entity, world );
				return;
			case "play_sound_triggered":
				AddHipnoticSound( entity, world );
				return;
			case "func_ctf_wall":
				// Rogue only spawns these solid brushes in capture-the-flag modes.
				return;
			case "func_counter" or "func_oncount":
				AddHipnoticCounter( entity, world );
				return;
			case "trap_spike_mine":
				var mine = SpawnPrefab( entity.Position, Mods.Hipnotic.SpikeMinePrefab.ModelFile, Mods.Hipnotic.SpikeMinePrefab.Item )?.GetComponent<Mods.Hipnotic.SpikeMine>();
				if ( mine.IsValid() )
				{
					mine.WorldRotation = entity.Transform.Rotation;
					mine.Level = transition;
					if ( transition.IsValid() ) transition.TotalMonsters++;
					RegisterRemoval( entity.TargetName, mine );
					Wire( entity, action => mine.OnKilled = action );
				}
				return;
			case "func_spawn" or "func_spawn_small":
				AddHipnoticSpawner( entity, world );
				return;
			case "info_player_start" or "info_player_start2" or "info_player_deathmatch" or "info_player_coop":
				SpawnPlayerStart( entity );
				return;
			case "light_torch_small_walltorch" or "light_flame_small_yellow" or "light_flame_large_yellow" or "light_flame_small_white":
				SpawnFlame( entity );
				return;
			case "air_bubbles":
				if ( Host.AssetPath( PakDir, "progs/s_bubble.spr", "sprite" ) is { } bubblePath && GameResource.Load<Sprite>( bubblePath ) is { } bubbles )
				{
					var source = new GameObject( world, true, "Air bubbles" ) { WorldPosition = entity.Position };
					var emitter = source.AddComponent<BubbleEmitter>();
					emitter.Sprite = bubbles;
					RegisterRemoval( entity.TargetName, emitter );
				}
				return;
			case "light_globe":
				if ( Host.AssetPath( PakDir, "progs/s_light.spr", "sprite" ) is { } spritePath && GameResource.Load<Sprite>( spritePath ) is { } sprite
					&& sprite.Animations.FirstOrDefault()?.Frames.FirstOrDefault()?.Texture is { } texture )
				{
					var globe = new GameObject( true, "Light globe" ) { WorldPosition = entity.Position };
					var renderer = globe.AddComponent<SpriteRenderer>();
					renderer.Sprite = sprite;
					renderer.Size = new Vector2( Math.Max( texture.Width, texture.Height ) );
					renderer.Shadows = false;
				}
				return;
			case "misc_fireball":
				if ( Host.AssetPath( PakDir, "progs/lavaball.mdl", "vmdl" ) is { } ballPath && Model.Load( ballPath ) is { IsError: false } modelBall )
				{
					var vent = new GameObject( true, "Lava vent" ) { WorldPosition = entity.Position };
					var emitter = vent.AddComponent<LavaVent>();
					emitter.Ball = modelBall;
					emitter.Speed = entity.GetValue<float>( "speed" );
				}
				return;
			case "item_weapon":
				SpawnLegacyAmmo( entity );
				return;
			case "trap_shooter" or "trap_spikeshooter":
				SpawnSpikeTrap( entity );
				return;
			case "monster_zombie" when (entity.GetValue<int>( "spawnflags" ) & 1) != 0:
				if ( Host.AssetPath( PakDir, "progs/zombie.mdl", "vmdl" ) is { } zombiePath && Model.Load( zombiePath ) is { IsError: false } zombieModel )
				{
					var captive = new GameObject( true, "Crucified zombie" ) { WorldTransform = entity.Transform };
					var hull = captive.AddComponent<BoxCollider>();
					hull.Center = Vector3.Up * 8;
					hull.Scale = new Vector3( 32, 32, 64 );
					hull.Static = true;
					var renderer = captive.AddComponent<SkinnedModelRenderer>();
					renderer.Model = zombieModel;
					renderer.UseAnimGraph = true;
					renderer.Animation.Graph = Sandbox.Animation.Graph.Load( $"{zombiePath}/cruc.loop.ag" );
				}
				return;
			case { } monsterClass when MonsterPrefab.Types.TryGetValue( monsterClass, out var definition ):
				if ( Host.PrefabPath( PakDir, definition.Model, definition.Path ) is { } npcPath && PrefabFile.Load( npcPath ) is { } npc )
				{
					var instance = GameObject.Clone( npc, new Transform( entity.Position - Vector3.Up * 24, Rotation.FromYaw( entity.Angle ) ) );
					if ( instance.GetComponent<Chthon>() is { } chthon )
					{
						chthon.Level = transition;
						if ( transition.IsValid() ) transition.TotalMonsters++;
						lavaBoss ??= chthon;
						chthon.Skill = skill;
						chthon.Triggered = true;
						RegisterInput( entity.TargetName, chthon, "Quake.Chthon.Activate" );
						Wire( entity, action => chthon.OnKilled = action );
					}
					if ( instance.GetComponent<Shambler>() is { } shambler ) shambler.Nightmare = skill == Skill.Nightmare;
					if ( instance.GetComponent<OldOne>() is { Renderer: { } body } boss )
					{
						instance.WorldRotation = Rotation.Identity;
						body.WorldRotation = Rotation.FromYaw( entity.Angle );
						wiring.Add( () => { boss.Viewpoint = finaleView; boss.Orb = teleportTrain; } );
					}
					if ( instance.GetComponent<NavMeshAgent>().IsValid() ) Game.ActiveScene.NavMesh.IsEnabled = true;
					if ( instance.GetComponent<Monster>() is { } monster )
					{
						monster.Level = transition;
						monster.Patrol = ReadRoute( entity, corner => corner.Position, out var loopTo );
						monster.LoopTo = loopTo;
						RegisterInput( entity.TargetName, monster, "Quake.Monster.Wake", passUser: true );
						RegisterRemoval( entity.TargetName, monster );
						if ( transition.IsValid() ) transition.TotalMonsters++;
						Wire( entity, action => monster.OnKilled = action );
					}
				}
				return;
			case { } name when name.StartsWith( "weapon_", StringComparison.Ordinal ) && Gun.Types.FirstOrDefault( gun => name.AsSpan( 7 ).SequenceEqual( gun.Name ) ) is { } weapon:
				var gun = SpawnPrefab( entity.Position, Host.WeaponPath( PakDir, weapon ) )?.GetComponent<Weapon>();
				if ( gun.IsValid() )
				{
					gun.CampaignPickup = true;
					gun.PickupSound = Host.AssetPath( PakDir, "sound/weapons/pkup.wav", "vsnd" );
					RegisterRemoval( entity.TargetName, gun );
					Wire( entity, action => gun.OnPickup = action );
				}
				return;
			case "item_sigil":
				SpawnRune( entity );
				return;
			case "item_key1" or "item_key2":
				SpawnKey( entity, file.Entities[0].GetValue<int>( "worldtype" ) );
				return;
			case "item_armor_shard" or "item_armor1" or "item_armor2" or "item_armorInv":
				var (armorModel, armorItem) = entity.TypeName switch
				{
					"item_armor_shard" => (Mods.Mg3.ArmorShardPrefab.ModelFile, Mods.Mg3.ArmorShardPrefab.Item),
					"item_armor2" => (ArmorGrades.Model, ArmorGrade.Yellow.Item()),
					"item_armorInv" => (ArmorGrades.Model, ArmorGrade.Red.Item()),
					_ => (ArmorGrades.Model, ArmorGrade.Green.Item())
				};
				var armor = SpawnPrefab( entity.Position, armorModel, armorItem )?.GetComponent<ArmorPickup>();
				if ( armor.IsValid() )
				{
					RegisterRemoval( entity.TargetName, armor );
					Wire( entity, action => armor.OnPickup = action );
				}
				return;
			case "misc_explobox" or "misc_explobox2":
				var crate = ExplosiveBoxPrefab.Types[entity.TypeName == "misc_explobox" ? 0 : 1];
				SpawnPrefab( entity.Position, crate.Model, crate.Prefab );
				return;
			case { } artifactClass when ArtifactItem.Types.TryGetValue( artifactClass, out var item ):
				var powerup = SpawnPrefab( entity.Position, item.Model, item.Item )?.GetComponent<PowerupPickup>();
				if ( powerup.IsValid() ) Wire( entity, action => powerup.OnPickup = action );
				return;
			case "item_health":
				var box = HealthBox.FromFlags( entity.GetValue<int>( "spawnflags" ) );
				var health = SpawnPrefab( entity.Position, box.Model, box.Prefab )?.GetComponent<HealthPickup>();
				if ( health.IsValid() )
				{
					RegisterRemoval( entity.TargetName, health );
					Wire( entity, action => health.OnPickup = action );
				}
				return;
			case "event_lightning":
				var discharge = new GameObject( true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
				var controller = discharge.AddComponent<Electrodes>();
				controller.PowerSound = Host.AssetPath( PakDir, "sound/misc/power.wav", "vsnd" );
				if ( Host.AssetPath( PakDir, "progs/bolt3.mdl", "vmdl" ) is { } bolt ) controller.Bolt = Model.Load( bolt );
				RegisterInput( entity.TargetName, controller, "Quake.Electrodes.Activate" );
				wiring.Add( () =>
				{
					controller.First = electrodes.ElementAtOrDefault( 0 );
					controller.Second = electrodes.ElementAtOrDefault( 1 );
					controller.Boss = lavaBoss;
				} );
				return;
			case "misc_teleporttrain":
				AddTeleportTrain( entity );
				return;
			case "info_teleport_destination" when !string.IsNullOrEmpty( entity.TargetName ):
				var marker = new GameObject( true, entity.TargetName );
				// Marker origins are raised 27 units by Quake; our player transform is at the feet.
				marker.WorldPosition = entity.Position + Vector3.Up * 3;
				marker.WorldRotation = entity.TryGetValue( "angles", out Angles angles ) ? Rotation.From( angles ) : entity.Rotation;
				destinations.TryAdd( entity.TargetName, marker );
				return;
			case "trigger_relay" or "trigger_counter":
				AddMapTrigger( new GameObject( true, entity.TargetName ?? entity.TypeName ), entity );
				return;
			case "info_intermission":
				var view = SpawnPreview( entity );
				finaleView ??= view;
				return;
		}

		if ( entity.TypeName is not null && AmbientSounds.TryGetValue( entity.TypeName, out var ambient ) )
		{
			SpawnAmbientSound( entity, ambient.Path, ambient.Volume );
			return;
		}

		if ( Mods.Hipnotic.Ambience.Sound( entity.TypeName ) is { } sound )
		{
			var volume = entity.GetValue<float>( "volume" );
			SpawnAmbientSound( entity, sound, volume == 0 ? 0.5f : volume );
			return;
		}

		if ( !Mods.Rogue.Scenery.TrySpawn( Host, PakDir, entity ) ) SpawnBrushModel( file, entity );
	}

	private void SpawnLegacyAmmo( BSP.File.ObjectEntry entity )
	{
		var flags = entity.GetValue<int>( "spawnflags" );
		int type = (flags & 2) != 0 ? 2 : (flags & 4) != 0 ? 1 : (flags & 1) != 0 ? 0 : -1;
		if ( type < 0 ) return;
		var ammo = Ammo.Types[type];
		bool large = (flags & 8) != 0;
		var pickup = SpawnAmmo( entity, ammo, large );
		if ( pickup.IsValid() ) pickup.Amount = (type == 2 ? 5 : 20) * (large ? 2 : 1);
	}

	private AmmoPickup SpawnAmmo( BSP.File.ObjectEntry entity, Ammo ammo, bool large )
	{
		var pickup = SpawnPrefab( entity.Position, ammo.Model( large ), ammo.Prefab( large ) )?.GetComponent<AmmoPickup>();
		if ( pickup.IsValid() )
		{
			RegisterRemoval( entity.TargetName, pickup );
			Wire( entity, action => pickup.OnPickup = action );
		}
		return pickup;
	}

	private void SpawnRune( BSP.File.ObjectEntry entity )
	{
		int mask = entity.GetValue<int>( "spawnflags" ) & 15;
		if ( mask == 0 ) return;
		int number = mask >= 8 ? 4 : mask >= 4 ? 3 : mask >= 2 ? 2 : 1;
		var path = Host.AssetPath( PakDir, $"progs/end{number}.mdl", "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return;
		var go = new GameObject( true, "Rune" ) { WorldTransform = entity.Transform, NetworkMode = NetworkMode.Object };
		go.AddComponent<ModelRenderer>().Model = model;
		var hull = go.AddComponent<BoxCollider>();
		hull.IsTrigger = true;
		hull.Center = Vector3.Up * 4;
		hull.Scale = new Vector3( 32, 32, 56 );
		var rune = go.AddComponent<Rune>();
		rune.Progress = runes;
		rune.Mask = mask;
		rune.Sound = Host.AssetPath( PakDir, "sound/misc/runekey.wav", "vsnd" );
		Wire( entity, action => rune.OnPickup = action );
	}

	private void SpawnKey( Quake.BSP.File.ObjectEntry entity, int theme )
	{
		var (prefix, sound) = theme switch { 1 => ("m", "runekey"), 2 => ("b", "basekey"), _ => ("w", "medkey") };
		bool silver = entity.TypeName == "item_key1";
		var path = Host.AssetPath( PakDir, $"progs/{prefix}_{(silver ? 's' : 'g')}_key.mdl", "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return;
		var go = new GameObject( true, entity.TypeName ) { WorldTransform = entity.Transform };
		go.AddComponent<ModelRenderer>().Model = model;
		var hull = go.AddComponent<BoxCollider>();
		hull.IsTrigger = true;
		hull.Scale = new Vector3( 32, 32, 56 );
		hull.Center = Vector3.Up * 28;
		var pickup = go.AddComponent<MapKey>();
		pickup.Color = silver ? KeyColor.Silver : KeyColor.Gold;
		pickup.PickupSound = BuildSoundEvent( $"sound/misc/{sound}.wav" );
		Wire( entity, action => pickup.OnPickup = action );
		RegisterRemoval( entity.TargetName, pickup );
	}

	private void SpawnSpikeTrap( Quake.BSP.File.ObjectEntry entity )
	{
		int flags = entity.GetValue<int>( "spawnflags" );
		bool laser = (flags & 2) != 0;
		var path = Host.AssetPath( PakDir, laser ? "progs/laser.mdl" : "progs/spike.mdl", "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return;
		var go = new GameObject( true, entity.TargetName ?? entity.TypeName )
		{
			WorldPosition = entity.Position,
			WorldRotation = Rotation.LookAt( MoveDirection( entity ) )
		};
		var trap = go.AddComponent<SpikeTrap>();
		trap.Projectile = model;
		trap.Kind = laser ? SpikeTrap.ProjectileKind.Laser : (flags & 1) != 0 ? SpikeTrap.ProjectileKind.SuperSpike : SpikeTrap.ProjectileKind.Spike;
		trap.FireSound = Host.AssetPath( PakDir, laser ? "sound/enforcer/enfire.wav" : "sound/weapons/spike2.wav", "vsnd" );
		if ( laser ) trap.ImpactSound = Host.AssetPath( PakDir, "sound/enforcer/enfstop.wav", "vsnd" );
		Mods.Hipnotic.Shooters.Configure( PakDir, trap, flags );
		if ( entity.TypeName == "trap_shooter" )
		{
			var wait = entity.GetValue<float>( "wait" );
			trap.Interval = wait > 0 ? wait : 1f;
			trap.InitialDelay = MathF.Max( 0, trap.Interval + entity.GetValue<float>( "ltime" ) + entity.GetValue<float>( "nextthink" ) );
		}
		RegisterInput( entity.TargetName, trap, "Quake.SpikeTrap.Activate" );
		RegisterRemoval( entity.TargetName, trap );
	}

	private void SpawnFlame( Quake.BSP.File.ObjectEntry entity )
	{
		var file = entity.TypeName == "light_torch_small_walltorch" ? "progs/flame.mdl" : "progs/flame2.mdl";
		var path = Host.AssetPath( PakDir, file, "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return;
		var go = new GameObject( true, entity.TypeName ) { WorldTransform = entity.Transform };
		var renderer = go.AddComponent<SkinnedModelRenderer>();
		renderer.Model = model;
		var sequence = entity.TypeName == "light_flame_large_yellow" ? "flameb" : "flame";
		renderer.UseAnimGraph = true;
		renderer.Animation.Graph = Sandbox.Animation.Graph.Load( $"{path}/{sequence}.loop.ag" );
		AddAmbientSound( go, "sound/ambience/fire1.wav", 0.5f );
	}

	private GameObject SpawnPrefab( Vector3 position, string model, string item ) => SpawnPrefab( position, Host.PrefabPath( PakDir, model, item ) );

	private static GameObject SpawnPrefab( Vector3 position, string path )
	{
		if ( path is not null && PrefabFile.Load( path ) is { } prefab )
			return GameObject.Clone( prefab, new Transform( position ) );
		return null;
	}

	private void SpawnPlayerStart( Quake.BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( true, entity.TypeName );
		go.WorldPosition = entity.Position;
		go.WorldRotation = Rotation.FromYaw( entity.Angle );
		var spawn = go.AddComponent<SpawnPoint>();
		if ( entity.TypeName == "info_player_start2" ) runes.ReturnSpawn = spawn;
		spawn.Priority = entity.TypeName switch
		{
			"info_player_start" => 3,
			"info_player_coop" => 2,
			"info_player_start2" => 1,
			_ => 0
		};
	}

	private static GameObject SpawnPreview( Quake.BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( true, entity.TypeName );
		go.WorldTransform = entity.Transform;

		if ( entity.TryGetValue( "mangle", out Angles angles ) )
			go.WorldRotation = Rotation.From( angles );

		go.Tags.Add( "map_preview" );
		return go;
	}

	private static void LinkDoors( List<PendingDoor> doors )
	{

		var visited = new bool[doors.Count];
		var queue = new Queue<int>();
		var group = new List<PendingDoor>();

		for ( var i = 0; i < doors.Count; i++ )
		{
			if ( visited[i] )
				continue;

			group.Clear();
			queue.Enqueue( i );
			visited[i] = true;

			while ( queue.Count > 0 )
			{
				var current = queue.Dequeue();
				group.Add( doors[current] );
				if ( doors[current].DontLink ) continue;

				for ( var j = 0; j < doors.Count; j++ )
				{
					if ( visited[j] || doors[j].DontLink || !BoundsTouch( doors[current].Bounds, doors[j].Bounds ) )
						continue;

					visited[j] = true;
					queue.Enqueue( j );
				}
			}

			var master = group[0];
			if ( group.All( member => member.Automatic ) )
			{
				var bounds = master.Bounds;
				foreach ( var member in group )
				{
					bounds = bounds.AddBBox( member.Bounds );
					member.Door.AutoClose = false;
				}
				var zone = new GameObject( true, "Door approach" ) { WorldPosition = bounds.Center };
				var hull = zone.AddComponent<BoxCollider>();
				hull.IsTrigger = true;
				hull.Scale = bounds.Size + new Vector3( 120, 120, 16 );
				var field = zone.AddComponent<DoorField>();
				field.Door = master.Door;
				field.Field = hull;
				field.Wait = master.Door.AutoCloseDelay;
				field.Toggle = master.Toggle;
			}
			var required = KeyColor.None;
			foreach ( var member in group ) required |= member.Key;
			for ( var j = 0; j < group.Count; j++ )
			{
				var member = group[j];
				if ( group.Count > 1 ) member.Door.LinkedDoor = group[(j + 1) % group.Count].Door;
				if ( required == KeyColor.None ) continue;
				member.Door.IsLocked = true;
				member.Door.AutoClose = false;
				var contact = new GameObject( member.Door.GameObject, true, "Key contact" );
				var hull = contact.AddComponent<BoxCollider>();
				hull.IsTrigger = true;
				hull.Scale = member.Bounds.Size;
				var gate = contact.AddComponent<KeyDoor>();
				gate.Door = member.Door;
				gate.Requires = required;
			}
		}
	}

	private static bool BoundsTouch( BBox a, BBox b )
	{
		return a.Mins.x <= b.Maxs.x && a.Maxs.x >= b.Mins.x
			&& a.Mins.y <= b.Maxs.y && a.Maxs.y >= b.Mins.y
			&& a.Mins.z <= b.Maxs.z && a.Maxs.z >= b.Mins.z;
	}

	private readonly List<Action> wiring = [];
	private readonly Dictionary<string, List<Component>> removals = new( StringComparer.Ordinal );

	private void RegisterRemoval( string name, Component target )
	{
		if ( string.IsNullOrEmpty( name ) || !target.IsValid() ) return;
		if ( !removals.TryGetValue( name, out var list ) ) removals[name] = list = [];
		list.Add( target );
	}
	private readonly Dictionary<string, List<(Component Target, string Method, bool PassUser)>> inputs = new( StringComparer.Ordinal );

	private void RegisterInput( string name, Component target, string method, bool passUser = false )
	{
		if ( string.IsNullOrEmpty( name ) ) return;
		if ( !inputs.TryGetValue( name, out var list ) ) inputs[name] = list = [];
		list.Add( (target, method, passUser) );
	}

	private void Wire( Quake.BSP.File.ObjectEntry entity, Action<Doo> assign )
	{
		Wire( entity.GetString( "target" ), entity.GetString( "killtarget" ), entity.GetValue<float>( "delay" ), assign );
	}

	private void Wire( string name, string kill, float delay, Action<Doo> assign )
	{
		if ( string.IsNullOrEmpty( name ) && string.IsNullOrEmpty( kill ) ) return;
		wiring.Add( () =>
		{
			var blocks = new List<Doo.Block>();
			if ( kill is not null && removals.TryGetValue( kill, out var victims ) )
				blocks.AddRange( victims.Select( t => Invoke( t, "Sandbox.Component.DestroyGameObject" ) ) );
			if ( string.IsNullOrEmpty( kill ) && name is not null && inputs.TryGetValue( name, out var targets ) )
				blocks.AddRange( targets.Select( t => Invoke( t.Target, t.Method, t.PassUser ) ) );
			if ( blocks.Count == 0 ) return;
			if ( delay > 0 ) blocks.Insert( 0, new Doo.DelayBlock { Seconds = new Doo.LiteralExpression { LiteralValue = delay } } );
			assign( new Doo { Body = blocks } );
		} );
	}

	private void AddMapTrigger( GameObject go, Quake.BSP.File.ObjectEntry entity )
	{
		var trigger = go.AddComponent<MapTrigger>();
		if ( entity.TypeName == "trigger_counter" )
		{
			int count = entity.GetValue<int>( "count" );
			trigger.Count = count == 0 ? 2 : count;
			trigger.AnnounceCount = (entity.GetValue<int>( "spawnflags" ) & 1) == 0;
		}
		float wait = entity.GetValue<float>( "wait" );
		trigger.Wait = entity.TypeName switch
		{
			"trigger_counter" or "trigger_once" or "trigger_secret" => -1,
			"trigger_multiple" => wait == 0 ? 0.2f : wait,
			_ => 0
		};
		trigger.ShootHealth = entity.GetValue<float>( "health" );
		trigger.Message = entity.GetString( "message" );
		if ( entity.TypeName == "trigger_secret" )
		{
			trigger.Secrets = secrets;
			secrets.Total++;
			trigger.Message ??= "You found a secret area!";
		}
		var sound = entity.GetValue<int>( "sounds" ) switch
		{
			0 when trigger.Secrets.IsValid() => "misc/secret",
			1 => "misc/secret",
			2 => "misc/talk",
			3 => "misc/trigger1",
			_ => null
		};
		if ( sound is not null ) trigger.Sound = Host.AssetPath( PakDir, $"sound/{sound}.wav", "vsnd" );
		if ( entity.Angle != 0 ) trigger.TouchDirection = MoveDirection( entity );
		RegisterInput( entity.TargetName, trigger, "Quake.MapTrigger.Activate", passUser: true );
		RegisterRemoval( entity.TargetName, trigger );
		Wire( entity, action => trigger.OnTriggered = action );
	}

	private static Doo.InvokeBlock Invoke( Component component, string member, bool passUser = false ) => new Doo.InvokeBlock
	{
		InvokeType = Doo.InvokeType.Member,
		TargetComponent = new Doo.TargetComponent
		{
			Type = Doo.TargetComponent.TargetType.Direct,
			ComponentValue = component
		},
		Member = member,
		Arguments = passUser ? [new Doo.VariableExpression { VariableName = "user" }] : null
	};

	private void SpawnBrushModel( Quake.BSP.File file, Quake.BSP.File.ObjectEntry entity )
	{
		var modelRef = entity.GetString( "model" );
		if ( string.IsNullOrEmpty( modelRef ) || modelRef[0] != '*' )
			return;

		if ( !int.TryParse( modelRef.AsSpan( 1 ), out var modelIndex ) )
			return;

		if ( modelIndex <= 0 || modelIndex >= file.Models.Length )
			return;

		var bspModel = file.Models[modelIndex];
		var center = (bspModel.Mins + bspModel.Maxs) * 0.5f;

		if ( entity.TypeName is not null && entity.TypeName.StartsWith( "trigger", StringComparison.OrdinalIgnoreCase ) )
		{
			if ( entity.TypeName == "trigger_setskill" )
			{
				if ( !int.TryParse( entity.GetString( "message" ), out var selection ) || selection is < 0 or > 3 ) return;
				var gate = TriggerBox( entity, bspModel, center ).AddComponent<SkillGate>();
				gate.Selection = (Skill)selection;
				gate.Exit = transition;
			}
			else if ( entity.TypeName is "trigger_hurt" )
				AddTriggerHurt( entity, bspModel, center );
			else if ( entity.TypeName == "trigger_changelevel" && entity.GetString( "map" ) is { Length: > 0 } nextMap )
			{
				var destination = Host.AssetPath( PakDir, $"maps/{nextMap}.bsp", "scene" );
				if ( destination is null ) return;
				var exit = TriggerBox( entity, bspModel, center ).AddComponent<LevelExit>();
				exit.Transition = transition;
				exit.Destination = destination;
				exit.Immediate = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
				Wire( entity, action => exit.OnExit = action );
			}
			else if ( entity.TypeName == "trigger_onlyregistered" )
			{
				var gate = TriggerBox( entity, bspModel, center ).AddComponent<MapTrigger>();
				RegisterRemoval( entity.TargetName, gate );
				if ( Host.FileExists( PakDir, "gfx/pop.lmp" ) )
				{
					gate.Wait = -1;
					Wire( entity, action => gate.OnTriggered = action );
				}
				else
				{
					gate.Wait = 2;
					gate.Message = entity.GetString( "message" );
					if ( !string.IsNullOrEmpty( gate.Message ) )
						gate.Sound = Host.AssetPath( PakDir, "sound/misc/talk.wav", "vsnd" );
				}
			}
			else if ( entity.TypeName == "trigger_monsterjump" )
			{
				var volume = TriggerBox( entity, bspModel, center );
				var jump = volume.AddComponent<MonsterJump>();
				jump.Field = volume.GetComponent<BoxCollider>();
				float speed = entity.GetValue<float>( "speed" ), height = entity.GetValue<float>( "height" );
				jump.Velocity = (MoveDirection( entity ) * (speed == 0 ? 200 : speed)).WithZ( height == 0 ? 200 : height );
				RegisterRemoval( entity.TargetName, jump );
			}
			else if ( entity.TypeName == "trigger_push" )
			{
				var volume = TriggerBox( entity, bspModel, center );
				var push = volume.AddComponent<PushVolume>();
				push.Field = volume.GetComponent<BoxCollider>();
				float speed = entity.GetValue<float>( "speed" );
				push.Velocity = entity.Angle == 0 ? Vector3.Zero : MoveDirection( entity ) * (speed == 0 ? 1000 : speed) * 10;
				push.Once = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
				push.WindSound = Host.AssetPath( PakDir, "sound/ambience/windfly.wav", "vsnd" );
			}
			else if ( entity.TypeName is "trigger_multiple" or "trigger_once" or "trigger_secret" )
			{
				var volume = TriggerBox( entity, bspModel, center );
				var box = volume.GetComponent<BoxCollider>();
				if ( entity.GetValue<float>( "health" ) > 0 ) box.IsTrigger = false;
				else if ( (entity.GetValue<int>( "spawnflags" ) & 1) != 0 ) box.Enabled = false;
				AddMapTrigger( volume, entity );
			}
			else if ( entity.TypeName == "trigger_teleport" && entity.GetString( "target" ) is { Length: > 0 } target )
			{
				var goTrigger = TriggerBox( entity, bspModel, center );
				var portal = goTrigger.AddComponent<Teleporter>();
				portal.Sounds = TeleportSounds();
				portal.Colors = TeleportColors();
				if ( (entity.GetValue<int>( "spawnflags" ) & 2) == 0 )
					AddAmbientSound( goTrigger, "sound/ambience/hum1.wav", 0.5f );
				portal.NeedsActivation = !string.IsNullOrEmpty( entity.TargetName );
				portal.PlayersOnly = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
				portals.Add( (portal, target) );
				Wire( entity, action => portal.OnTeleport = action );
				RegisterInput( entity.TargetName, portal, "Quake.Teleporter.Activate" );
			}

			return;
		}

		var model = GetBrushModel( file, bspModel, modelIndex, center );
		if ( model is null )
			return;

		var go = new GameObject( true, entity.TypeName ?? $"*{modelIndex}" );
		go.WorldPosition = entity.Position + center;
		var moveWall = entity.TypeName == "func_movewall";
		if ( (moveWall || entity.TypeName == "rotate_object") && !string.IsNullOrEmpty( entity.TargetName ) )
			rotatingParts.Add( (entity.TargetName, go, moveWall) );
		var flags = entity.GetValue<int>( "spawnflags" );
		ModelRenderer brush = null;
		if ( !moveWall || (flags & 1) != 0 )
		{
			brush = go.AddComponent<ModelRenderer>();
			brush.Model = model;
		}
		var hazard = moveWall && (flags & 2) != 0 ? Mods.Hipnotic.WallContact.Create( go, model, entity.GetValue<float>( "dmg" ) ) : null;
		if ( entity.TypeName is "func_illusionary" or "rotate_object" || (moveWall && (flags & 4) != 0) )
		{
			if ( hazard.IsValid() ) RegisterRemoval( entity.TargetName, hazard );
			else if ( brush.IsValid() ) RegisterRemoval( entity.TargetName, brush );
			else go.Destroy();
			return;
		}
		go.Tags.Add( "world" );
		var collider = go.AddComponent<ModelCollider>();
		collider.Model = model;
		RegisterRemoval( entity.TargetName, collider );

		switch ( entity.TypeName )
		{
			case "func_wall" when model.MaterialGroupCount >= 2:
				var alternate = entity.GetValue<int>( "frame" ) != 0;
				if ( string.IsNullOrEmpty( entity.TargetName ) )
				{
					if ( alternate ) brush.MaterialGroup = "Alternate";
					break;
				}
				var wall = go.AddComponent<SwitchableWall>();
				wall.Alternate = alternate;
				RegisterInput( entity.TargetName, wall, "Quake.SwitchableWall.Toggle" );
				break;

			case "func_episodegate" or "func_bossgate":
				var gate = go.AddComponent<RuneGate>();
				gate.Mask = entity.TypeName == "func_bossgate" ? 15 : entity.GetValue<int>( "spawnflags" ) & 15;
				gate.Final = entity.TypeName == "func_bossgate";
				runes.Gates = [.. runes.Gates, gate];
				break;

			case "func_new_plat":
				AddRoguePlatform( go, entity, bspModel );
				break;

			case "func_plat":
				AddPlatform( go, entity, bspModel );
				break;

			case "func_train" or "func_train2":
				AddTrain( go, entity, center - bspModel.Mins + Vector3.One );
				break;

			case "func_door_secret":
				AddSecretDoor( go, entity, bspModel );
				break;

			case "func_door":
				AddDoor( go, entity, bspModel );
				break;

			case "func_button" or "func_elvtr_button":
				AddButton( go, entity, bspModel );
				break;
		}
	}

	private void AddPlatform( GameObject go, Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model )
	{
		var bounds = new BBox( entity.Position + model.Mins, entity.Position + model.Maxs ).Grow( 1 );
		var height = entity.GetValue<float>( "height" );
		if ( height == 0 ) height = bounds.Size.z - 8;
		if ( height <= 0 ) return;

		var lift = CreatePlatform( go, entity, height, !string.IsNullOrEmpty( entity.TargetName ) );
		var field = CreatePlatformField( bounds, height, (entity.GetValue<int>( "spawnflags" ) & 1) != 0 );
		var control = field.GameObject.AddComponent<PlatformTrigger>();
		control.Lift = lift;
		control.Field = field;
		control.AwaitActivation = lift.StartOpen;
		RegisterInput( entity.TargetName, control, "Quake.PlatformTrigger.Activate" );
	}

	private Door CreatePlatform( GameObject go, BSP.File.ObjectEntry entity, float height, bool startAtTop )
	{
		var lift = go.AddComponent<Door>();
		lift.Mode = Door.DoorMode.Sliding;
		lift.IsUsable = false;
		lift.StartOpen = startAtTop;
		lift.SlideOffset = Vector3.Up * height;
		go.WorldPosition -= lift.SlideOffset;
		var speed = entity.GetValue<float>( "speed" );
		lift.Speed = speed > 0 ? speed : 150;
		var sound = entity.GetValue<int>( "sounds" );
		if ( sound is 0 or 1 or 2 )
		{
			var prefix = sound == 1 ? "plat" : "medplat";
			lift.OpenSound = lift.CloseSound = BuildSoundEvent( $"sound/plats/{prefix}1.wav" );
			lift.OpenFinishedSound = lift.CloseFinishedSound = BuildSoundEvent( $"sound/plats/{prefix}2.wav" );
		}
		return lift;
	}

	private static BoxCollider CreatePlatformField( BBox bounds, float height, bool lowTrigger = false )
	{
		var size = new Vector3( MathF.Max( 1, bounds.Size.x - 50 ), MathF.Max( 1, bounds.Size.y - 50 ), lowTrigger ? 8 : height + 8 );
		var trigger = new GameObject( true, "Platform trigger" );
		trigger.WorldPosition = bounds.Center.WithZ( bounds.Maxs.z - height + size.z * 0.5f );
		var field = trigger.AddComponent<BoxCollider>();
		field.IsTrigger = true;
		field.Scale = size;
		return field;
	}

	private Model GetBrushModel( Quake.BSP.File file, Quake.BSP.Model bspModel, int modelIndex, Vector3 center )
	{
		if ( _brushModels.TryGetValue( modelIndex, out var model ) )
			return model;

		model = geometry.CreateModel( file, bspModel, BrushModelName( modelIndex ), center, switchable: true );
		_brushModels[modelIndex] = model;
		return model;
	}

	private void AddDoor( GameObject go, Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model )
	{
		var door = go.AddComponent<Door>();
		door.Mode = Door.DoorMode.Sliding;
		door.SlideOffset = MoveDistance( entity, model, 8f );
		door.Speed = entity.GetValue<float>( "speed", 100f );
		door.IsUsable = false;

		var wait = entity.GetValue<float>( "wait", 3f );
		door.AutoClose = wait >= 0f;
		door.AutoCloseDelay = wait;

		var spawnflags = entity.GetValue<int>( "spawnflags", 0 );
		// Quake swaps both endpoints, so the displaced position becomes the door's resting position.
		if ( (spawnflags & 1) != 0 )
		{
			go.LocalPosition += door.SlideOffset;
			door.SlideOffset = -door.SlideOffset;
		}
		if ( entity.GetString( "target" ) == "lightning" ) electrodes.Add( door );

		if ( DoorSounds.TryGetValue( entity.GetValue<int>( "sounds", 0 ), out var sounds ) )
		{
			var move = BuildSoundEvent( sounds.Move );
			var stop = BuildSoundEvent( sounds.Stop );

			door.OpenSound = move;
			door.CloseSound = move;
			door.OpenFinishedSound = stop;
			door.CloseFinishedSound = stop;
		}

		// BSP submodel bounds are inset one unit on each side.
		var bounds = new BBox( entity.Position + model.Mins, entity.Position + model.Maxs ).Grow( 1f );
		var key = (spawnflags & 8) != 0 ? KeyColor.Gold : (spawnflags & 16) != 0 ? KeyColor.Silver : KeyColor.None;
		bool dontLink = (spawnflags & 4) != 0;
		bool toggle = (spawnflags & 32) != 0;
		if ( toggle ) door.AutoClose = false;
		var health = entity.GetValue<float>( "health" );
		if ( health > 0 )
		{
			var target = go.AddComponent<ShootableDoor>();
			target.Door = door;
			target.Threshold = health;
		}
		bool automatic = key == KeyColor.None && !dontLink && string.IsNullOrEmpty( entity.TargetName ) && health <= 0;
		_doors.Add( new PendingDoor( door, bounds, dontLink, key, automatic, toggle ) );
		Wire( entity, action => door.OnOpen = action );
		RegisterInput( entity.TargetName, door, "Sandbox.Mapping.Door.Toggle", passUser: true );
	}

	private void AddButton( GameObject go, Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model )
	{
		var health = entity.GetValue<float>( "health" );
		// A shootable button keeps its pressable motor off the collision hierarchy.
		var motor = health > 0 ? new GameObject( go, true, "Motor" ) : go;
		var button = motor.AddComponent<Button>();
		button.MoveTarget = go;
		if ( health > 0 )
		{
			var target = go.AddComponent<ShootableButton>();
			target.Button = button;
			target.Threshold = health;
		}
		else
		{
			var field = new GameObject( go, true, "Contact" );
			var trigger = field.AddComponent<BoxCollider>();
			trigger.IsTrigger = true;
			trigger.Scale = model.Maxs - model.Mins + Vector3.One * 4;
			field.AddComponent<ButtonContact>().Button = button;
		}
		RegisterInput( entity.TargetName, button, "Sandbox.Mapping.Button.TurnOn", passUser: true );
		button.Mode = Button.ButtonMode.Toggle;
		button.Move = true;
		button.MoveDelta = MoveDistance( entity, model, 4f );
		if ( go.GetComponent<ModelRenderer>() is { Model.MaterialGroupCount: >= 2 } renderer )
		{
			var appearance = go.AddComponent<ButtonAppearance>();
			appearance.Button = button;
			appearance.Renderer = renderer;
			appearance.PressedPosition = go.LocalPosition + go.LocalRotation * button.MoveDelta;
		}

		var speed = entity.GetValue<float>( "speed", 40f );
		button.AnimationTime = MathF.Max( button.MoveDelta.Length / MathF.Max( speed, 1f ), 0.05f );

		var wait = entity.GetValue<float>( "wait", 1f );
		button.AutoReset = wait >= 0f;
		if ( button.AutoReset )
			button.ResetTime = wait;

		if ( ButtonSounds.TryGetValue( entity.GetValue<int>( "sounds", 0 ), out var wav ) )
			button.OnSound = BuildSoundEvent( wav );

		Wire( entity, action => button.OnTurnedOn = action );
		if ( entity.TypeName == "func_elvtr_button" ) WireElevatorButton( button, entity, go.WorldPosition.z + button.MoveDelta.z );
	}

	private static GameObject TriggerBox( Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model, Vector3 center )
	{
		var go = new GameObject( true, entity.TypeName );
		go.WorldPosition = entity.Position + center;

		var box = go.AddComponent<BoxCollider>();
		box.Scale = model.Maxs - model.Mins;
		box.IsTrigger = true;
		return go;
	}

	private static void AddTriggerHurt( Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model, Vector3 center )
	{
		var go = TriggerBox( entity, model, center );
		var dmg = entity.GetValue<float>( "dmg", 0f );

		var hurt = go.AddComponent<TriggerHurt>();
		hurt.Damage = dmg != 0f ? dmg : 5f;
		hurt.Rate = 1f;
	}

	private static Vector3 MoveDistance( Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model, float lipDefault )
	{
		var dir = MoveDirection( entity );
		var size = model.Maxs - model.Mins;
		var lip = entity.GetValue<float>( "lip", lipDefault );
		var distance = MathF.Max( MathF.Abs( Vector3.Dot( dir, size ) ) - lip, 0f );
		return dir * distance;
	}

	private static Vector3 MoveDirection( Quake.BSP.File.ObjectEntry entity ) => entity.Angle switch
	{
		-1f => Vector3.Up,
		-2f => Vector3.Down,
		_ => entity.Rotation.Forward
	};

	private string BrushModelName( int modelIndex ) => $"{geometry.WorldModelName}*{modelIndex}";
}
