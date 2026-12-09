using System;

namespace Quake;

partial class MapBuilder
{
	private readonly Dictionary<string, MapTrigger> platformFields = new( StringComparer.Ordinal );

	private void AddMapTrigger( GameObject go, Quake.BSP.File.ObjectEntry entity )
	{
		if ( arcaneDimensions && entity.TypeName == "trigger_relay" && (entity.GetValue<int>( "spawnflags" ) & 8) != 0 )
		{
			AddRepeatingRelay( go, entity );
			return;
		}
		var trigger = go.AddComponent<MapTrigger>();
		if ( copperCampaign && entity.TypeName is ("trigger_once" or "trigger_multiple" or "trigger_multiple_box")
			&& !string.IsNullOrEmpty( entity.TargetName ) )
			platformFields.TryAdd( entity.TargetName, trigger );
		bool timed = entity.TypeName == "trigger_counter_timed";
		if ( timed || entity.TypeName == "trigger_counter" )
		{
			int count = entity.GetValue<int>( "count" );
			trigger.Count = count == 0 ? 2 : count;
			trigger.AnnounceCount = (entity.GetValue<int>( "spawnflags" ) & 1) == 0;
			if ( timed )
			{
				float delay = entity.GetValue<float>( "delay" );
				trigger.ResetAfter = delay == 0 ? 2 : delay;
			}
		}
		float wait = entity.GetValue<float>( "wait" );
		trigger.Wait = entity.TypeName switch
		{
			"trigger_counter" or "trigger_counter_timed" or "trigger_once" or "trigger_once_box" or "trigger_secret" => -1,
			"trigger_relay" when arcaneDimensions && wait < 0 => -1,
			"trigger_multiple" or "trigger_multiple_box" => wait == 0 ? 0.2f : wait,
			_ => 0
		};
		trigger.ShootHealth = entity.GetValue<float>( "health" );
		if ( trigger.ShootHealth > 0 && trigger.Wait < 0 ) go.NetworkMode = NetworkMode.Object;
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
		if ( entity.Angles != default ) trigger.TouchDirection = MoveDirection( entity );
		trigger.FireOnStart = entity.TypeName is "trigger_always" or "info_notnull";
		bool arcaneTouch = arcaneDimensions && entity.TypeName is ("trigger_once" or "trigger_multiple");
		bool copperTouch = copperCampaign && entity.TypeName is ("trigger_once" or "trigger_multiple" or "trigger_once_box" or "trigger_multiple_box");
		if ( copperTouch )
		{
			trigger.CopperTouch = true;
			int flags = entity.GetValue<int>( "spawnflags" );
			trigger.MonstersOnly = (flags & 8) != 0;
			trigger.AllClients = (flags & 16) != 0 && trigger.Wait > 0 && trigger.ShootHealth == 0;
			trigger.MinimumFacingDot = entity.GetValue<float>( "distance" );
			if ( entity.GetString( "noise" ) is { Length: > 0 } sample )
				trigger.Sound = Host.AssetPath( PakDir, $"sound/{sample}", "vsnd" );
			trigger.AwaitingUse = (flags & 4) != 0;
			if ( trigger.AwaitingUse && go.GetComponent<Collider>() is { Enabled: true } field )
			{
				go.NetworkMode = NetworkMode.Object;
				trigger.ArmField = field;
				field.Enabled = false;
			}
		}
		if ( arcaneTouch )
		{
			int flags = entity.GetValue<int>( "spawnflags" );
			trigger.AwaitingUse = trigger.Locked = (flags & 64) != 0;
			trigger.AllowMonsters = (flags & 32) != 0;
			RegisterStateTarget( entity.TargetName, trigger, "Quake.MapTrigger" );
		}
		RegisterInput( entity.TargetName, trigger, arcaneTouch || trigger.AwaitingUse ? "Quake.MapTrigger.Use" : "Quake.MapTrigger.Activate", passUser: true );
		RegisterRemoval( entity.TargetName, trigger );
		if ( arcaneDimensions && entity.TypeName == "trigger_relay" )
			WireArcaneRelay( trigger, entity );
		else if ( timed ) Wire( entity.GetString( "target" ), entity.GetString( "killtarget" ), 0, action => trigger.OnTriggered = action );
		else Wire( entity, action => trigger.OnTriggered = action, entity.TypeName == "info_notnull" ? entity.GetValue<float>( "nextthink" ) : trigger.FireOnStart ? 0.1f : 0 );
	}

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

		if ( entity.TypeName == "func_particlefield" )
		{
			AddParticleField( entity, new BBox( bspModel.Mins, bspModel.Maxs ) );
			return;
		}

		if ( entity.TypeName == "func_multi_exploder" )
		{
			var blast = AddHipnoticExploder( entity, null );
			blast.WorldPosition = entity.Position + center;
			blast.HalfSize = (bspModel.Maxs - bspModel.Mins) * 0.5f;
			blast.Duration = entity.GetValue( "duration", 1f );
			blast.Interval = entity.GetValue( "wait", 0.25f );
			blast.Volume = entity.GetValue( "volume", 0.5f );
			blast.Sound = Host.AssetPath( PakDir, "sound/misc/shortexp.wav", "vsnd" );
			return;
		}

		// A damage threshold is a solid, shootable brush despite its trigger prefix.
		if ( entity.TypeName == "hub_trigger_changelevel" || (entity.TypeName is not null and not "trigger_damagethreshold" && entity.TypeName.StartsWith( "trigger", StringComparison.OrdinalIgnoreCase )) )
		{
			if ( entity.TypeName == "trigger_rune" )
			{
				AddRuneCheck( entity, TriggerBox( entity, bspModel, center ) );
				return;
			}
			if ( entity.TypeName == "trigger_setskill" )
			{
				AddSkillGate( TriggerBox( entity, bspModel, center ), entity );
			}
			else if ( entity.TypeName is "trigger_earthquake" or "trigger_earthquake_kill" )
				AddRogueEarthquakeField( entity, TriggerBox( entity, bspModel, center ) );
			else if ( entity.TypeName == "trigger_decoy_use" )
			{
				var gate = TriggerBox( entity, bspModel, center ).AddComponent<Mods.Hipnotic.DecoyTrigger>();
				Wire( entity.GetString( "target" ), entity.GetString( "killtarget" ), entity.GetValue<float>( "delay" ), action => gate.OnEnter = action );
			}
			else if ( entity.TypeName == "trigger_lore" && mg3Campaign )
				AddLore( TriggerBox( entity, bspModel, center ), entity );
			else if ( entity.TypeName == "trigger_heal" && arcaneDimensions )
				AddHealingPool( TriggerBox( entity, bspModel, center ), entity );
			else if ( entity.TypeName == "trigger_heal" && mg3Campaign )
			{
				var volume = TriggerBox( entity, bspModel, center );
				var pool = volume.AddComponent<Mods.Mg3.HealingPool>();
				pool.Field = volume.GetComponent<BoxCollider>();
				float amount = entity.GetValue<float>( "dmg" ), wait = entity.GetValue<float>( "wait" );
				pool.Amount = amount == 0 ? 1 : MathF.Ceiling( amount );
				pool.Interval = wait == 0 ? 0.1f : wait;
			}
			else if ( entity.TypeName is "trigger_hurt" )
				AddTriggerHurt( entity, bspModel, center );
			else if ( entity.TypeName == "trigger_usekey" )
				AddHipnoticKeyTrigger( TriggerBox( entity, bspModel, center ), entity, file.Entities[0].GetValue<int>( "worldtype" ) );
			else if ( entity.TypeName == "trigger_setgravity" )
			{
				var gate = TriggerBox( entity, bspModel, center ).AddComponent<Mods.Hipnotic.GravityTrigger>();
				gate.Gravity = entity.GetValue<float>( "gravity" );
				RegisterRemoval( entity.TargetName, gate );
			}
			else if ( entity.TypeName is "trigger_changelevel" or "hub_trigger_changelevel" && entity.GetString( "map" ) is { Length: > 0 } nextMap )
			{
				var destination = Host.AssetPath( PakDir, $"maps/{nextMap}.bsp", "scene" );
				if ( destination is null ) return;
				var exit = TriggerBox( entity, bspModel, center ).AddComponent<LevelExit>();
				exit.Transition = transition;
				if ( arcaneDimensions )
				{
					int exitFlags = entity.GetValue<int>( "spawnflags" );
					exit.ResetInventory = (exitFlags & 2) != 0;
					AddEntitySwitch( entity, (exitFlags & 64) == 0, true, exit.GetComponent<Collider>() );
				}
				exit.Destination = destination;
				if ( nextMap == "secret2" && FileName.Equals( "maps/hub.bsp", StringComparison.OrdinalIgnoreCase )
					&& mg3Campaign )
				{
					exit.AlternateDestination = Host.AssetPath( PakDir, "maps/boss2.bsp", "scene" );
					exit.RequiredFlags = Mods.Mg3.KnightHead.NewGamePlus | Mods.Mg3.KnightHead.Active;
				}
				if ( entity.TypeName == "hub_trigger_changelevel" ) AddRuneGate( exit.GameObject, 31, true, true );
				RegisterRemoval( entity.TargetName, exit );
				exit.Immediate = (entity.GetValue<int>( "spawnflags" ) & 1) != 0 && (!copperCampaign || !deathmatch);
				if ( copperCampaign )
				{
					exit.IntermissionText = entity.GetString( "message" )?.Replace( "\\n", "\n" );
					exit.CopperField = exit.GetComponent<Collider>();
					exit.AwaitingUse = (entity.GetValue<int>( "spawnflags" ) & 4) != 0;
					exit.CopperField.Enabled = !exit.AwaitingUse;
					RegisterInput( entity.TargetName, exit, "Quake.LevelExit.Arm" );
				}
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
			else if ( entity.TypeName == "trigger_multitouch" )
			{
				var trigger = TriggerBox( entity, bspModel, center ).AddComponent<Mods.MachineGames.MultiTouch>();
				int touchFlags = entity.GetValue<int>( "spawnflags" );
				trigger.OnEntry = (touchFlags & 16) == 0;
				trigger.OnExit = (touchFlags & 32) == 0;
				trigger.GroundedOnly = (touchFlags & 64) != 0;
				RegisterRemoval( entity.TargetName, trigger );
				Wire( entity, action => trigger.Targets = action );
			}
			else if ( entity.TypeName == "trigger_waterfall" )
			{
				var volume = TriggerBox( entity, bspModel, center );
				var waterfall = volume.AddComponent<Mods.Hipnotic.Waterfall>();
				waterfall.Field = volume.GetComponent<BoxCollider>();
				float speed = entity.GetValue<float>( "speed" ), count = entity.GetValue<float>( "count" );
				waterfall.Current = entity.Angles == default ? Vector3.Zero : MoveDirection( entity ) * (speed == 0 ? 50 : speed);
				waterfall.Turbulence = count == 0 ? 100 : count;
				RegisterRemoval( entity.TargetName, waterfall );
			}
			else if ( entity.TypeName == "trigger_push" )
			{
				var volume = TriggerBox( entity, bspModel, center );
				var push = volume.AddComponent<PushVolume>();
				push.Field = volume.GetComponent<BoxCollider>();
				float speed = entity.GetValue<float>( "speed" );
				push.Velocity = entity.Angles == default ? Vector3.Zero : MoveDirection( entity ) * (speed == 0 ? 1000 : speed) * 10;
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
			else if ( entity.TypeName == "trigger_teleport_silent" )
			{
				var portal = TriggerBox( entity, bspModel, center ).AddComponent<Mods.Mg3.OffsetTeleport>();
				float height = entity.GetValue<float>( "height" );
				portal.Height = height == 0 ? -2048 : height;
			}
			else if ( entity.TypeName == "trigger_teleport" && entity.GetString( "target" ) is { Length: > 0 } target )
			{
				var goTrigger = TriggerBox( entity, bspModel, center );
				var portal = goTrigger.AddComponent<Teleporter>();
				portal.Sounds = TeleportSounds();
				portal.Colors = TeleportColors();
				int portalFlags = entity.GetValue<int>( "spawnflags" );
				portal.PlayersOnly = (portalFlags & 1) != 0;
				portals.Add( (portal, target) );
				Wire( entity, action => portal.OnTeleport = action );
				if ( arcaneDimensions ) ConfigureArcanePortal( entity, portal, portalFlags );
				else
				{
					if ( (portalFlags & 2) == 0 ) AddAmbientSound( goTrigger, "sound/ambience/hum1.wav", 0.5f );
					bool alwaysOn = (portalFlags & 4) != 0
						&& (machineCampaign || mg3Campaign || PakDir.Equals( "rerelease/dopa", StringComparison.OrdinalIgnoreCase ));
					portal.NeedsActivation = !string.IsNullOrEmpty( entity.TargetName ) && !alwaysOn;
					RegisterInput( entity.TargetName, portal, "Quake.Teleporter.Activate" );
				}
			}

			return;
		}

		var model = GetBrushModel( file, bspModel, modelIndex, center );
		if ( model is null )
			return;

		var go = new GameObject( true, entity.TypeName ?? $"*{modelIndex}" );
		go.WorldPosition = entity.Position + center;
		if ( entity.TypeName == "rotate_object_continuously" )
		{
			AddContinuousRotator( entity, go, model, center );
			return;
		}
		if ( entity.TypeName == "func_bobbingwater" )
		{
			go.NetworkMode = NetworkMode.Object;
			go.AddComponent<ModelRenderer>().Model = model;
			var bob = go.AddComponent<BobbingBrush>();
			bob.Center = go.LocalPosition;
			bob.SineOffset = Vector3.Down * ((bspModel.Maxs.z - bspModel.Mins.z) * 0.5f + 1);
			float period = entity.GetValue<float>( "speed" );
			bob.Period = period == 0 ? 4 : period;
			bob.StartOn = true;
			RegisterRemoval( entity.TargetName, bob );
			return;
		}
		if ( entity.TypeName == "func_bob" )
		{
			AddBobbingBrush( entity, go, model, center );
			return;
		}
		if ( copperCampaign && entity.TypeName == "func_bobbing" )
		{
			AddCopperPlatform( entity, go, model, center );
			return;
		}
		if ( entity.TypeName == "func_togglewall" )
		{
			AddHipnoticBlocker( go, entity, model );
			return;
		}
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
			if ( arcaneDimensions && entity.TypeName == "func_illusionary" ) AddArcaneWall( entity, brush );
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
			case "func_breakable":
				go.NetworkMode = NetworkMode.Object;
				go.AddComponent<Mods.Mg3.Breakable>();
				break;
			case "func_hurt":
				var contact = go.AddComponent<Mods.MachineGames.HurtBrush>();
				contact.Field = BrushContactField( go, model );
				var contactDamage = entity.GetValue<float>( "dmg" );
				var interval = entity.GetValue<float>( "wait" );
				contact.Damage = contactDamage == 0 ? 10 : contactDamage;
				contact.Interval = interval == 0 ? 0.2f : interval;
				contact.Active = (flags & 1) != 0;
				RegisterInput( entity.TargetName, contact, "Quake.Mods.MachineGames.HurtBrush.Toggle" );
				break;
			case "func_explode":
				go.NetworkMode = NetworkMode.Object;
				var explosive = go.AddComponent<ExplosiveBox>();
				explosive.Brush = true;
				explosive.Sound = Host.AssetPath( PakDir, "sound/weapons/r_exp3.wav", "vsnd" );
				explosive.Sprite = Host.AssetPath( PakDir, "progs/s_explod.spr", "sprite" );
				explosive.TargetHost = runes;
				Wire( entity, action => explosive.OnExplode = action );
				break;
			case "func_toss":
				AddTossBrush( go, entity, center, bspModel.Maxs - bspModel.Mins, flags );
				break;
			case "trigger_damagethreshold":
				go.NetworkMode = NetworkMode.Object;
				brush.Enabled = (flags & 2) == 0;
				var threshold = go.AddComponent<Mods.Hipnotic.DamageThreshold>();
				float health = entity.GetValue<float>( "health" );
				threshold.Minimum = health == 0 ? 60 : health;
				threshold.Reusable = (flags & 1) != 0;
				// Host the output on worldspawn so delayed targets survive removal of the brush.
				threshold.TargetHost = runes;
				Wire( entity, action => threshold.OnTriggered = action );
				break;

			case "func_breakawaywall":
				go.NetworkMode = NetworkMode.Object;
				RegisterInput( entity.TargetName, collider, "Sandbox.Component.DestroyGameObject" );
				break;

			case "func_wall" when arcaneDimensions:
				AddArcaneWall( entity, brush, collider );
				break;

			case "func_wall" when model.MaterialGroupCount >= 2:
				var alternate = entity.GetValue<int>( "frame" ) != 0;
				if ( string.IsNullOrEmpty( entity.TargetName ) )
				{
					if ( alternate ) brush.MaterialGroup = "Alternate";
					break;
				}
				go.NetworkMode = NetworkMode.Object;
				var wall = go.AddComponent<SwitchableWall>();
				wall.Alternate = alternate;
				RegisterInput( entity.TargetName, wall, "Quake.SwitchableWall.Toggle" );
				break;

			case "func_episodegate" or "func_bossgate":
				bool final = entity.TypeName == "func_bossgate";
				int mask = copperCampaign ? flags : flags & (machineCampaign ? 31 : 15);
				if ( final && (!machineCampaign || mask == 0) ) mask = 15;
				var gate = AddRuneGate( go, mask, final, machineCampaign && final && (flags & 64) != 0 );
				if ( copperCampaign || (machineCampaign && final) ) Wire( entity, action => gate.OnPresent = action, 0.2f );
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
				if ( machineCampaign && entity.GetValue<Vector3>( "dest2" ) is var offset && offset != Vector3.Zero )
					AddRuneShellMotion( file, go, entity.TargetName, offset );
				break;

			case "func_button" or "func_axe_button" or "func_elvtr_button" or "mge2m2_electrode_button":
				AddButton( go, entity, bspModel );
				break;
		}
	}

	private Model GetBrushModel( Quake.BSP.File file, Quake.BSP.Model bspModel, int modelIndex, Vector3 center )
	{
		if ( _brushModels.TryGetValue( modelIndex, out var model ) )
			return model;

		model = geometry.CreateModel( file, bspModel, BrushModelName( modelIndex ), center, switchable: true );
		_brushModels[modelIndex] = model;
		return model;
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

	internal static ModelCollider BrushContactField( GameObject wall, Model model )
	{
		var touch = new GameObject( wall, true, "Contact" );
		touch.Tags.Add( "trigger" );
		// Allow two units per side for the controller hull and its clearance above the floor.
		var size = model.Bounds.Size;
		touch.LocalScale = Vector3.One + new Vector3( 4 / MathF.Max( size.x, 1 ), 4 / MathF.Max( size.y, 1 ), 4 / MathF.Max( size.z, 1 ) );
		var field = touch.AddComponent<ModelCollider>();
		field.Model = model;
		field.IsTrigger = true;
		return field;
	}

	private void AddTriggerHurt( Quake.BSP.File.ObjectEntry entity, Quake.BSP.Model model, Vector3 center )
	{
		var go = TriggerBox( entity, model, center );
		if ( copperCampaign )
		{
			AddCopperHurt( go, entity );
			return;
		}
		var dmg = entity.GetValue<float>( "dmg", 0f );

		var hurt = go.AddComponent<TriggerHurt>();
		hurt.Damage = dmg != 0f ? dmg : 5f;
		hurt.Rate = 1f;
	}

	private string BrushModelName( int modelIndex ) => $"{geometry.WorldModelName}*{modelIndex}";
}
