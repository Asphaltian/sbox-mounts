using Sandbox.Animation;

namespace Quake;

internal sealed class GunPrefab( string game, Gun definition ) : ResourceLoader<GameMount>
{
	protected override ResourceLoader ResolveChild( string name, out ResourceType type )
	{
		if ( definition == Gun.Axe && name == "axe.vmdl" )
		{
			type = ResourceType.Model;
			var baseGame = game.StartsWith( "rerelease/", System.StringComparison.OrdinalIgnoreCase ) ? "rerelease/id1" : "id1";
			// Pick the blade on the Ranger's first pose. Its shaft and blade form one mesh island.
			return new AliasModel( baseGame, "progs/player.mdl", new Vector3( 24.3f, 6, 19.1f ) );
		}
		type = ResourceType.PrefabFile;
		return name == "view.prefab" || name == "held.prefab" ? new Presentation( game, definition, name == "view.prefab" ) : null;
	}

	protected override object Load()
	{
		string title = definition.Title;
		var path = Host.AssetPath( game, definition.WorldModel, "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
		var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
			.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", path );
		using ( builder.Scope() )
		{
			Game.ActiveScene.Enabled = false;
			var go = new GameObject( true, title ) { NetworkMode = NetworkMode.Object };
			go.Tags.Add( "nocollide_props" );
			var pickup = new GameObject( go, true, "Pickup model" ).AddComponent<ModelRenderer>();
			pickup.Model = model;
			var solid = go.AddComponent<BoxCollider>();
			solid.Center = model.Bounds.Center;
			solid.Scale = model.Bounds.Size;
			var touch = go.AddComponent<BoxCollider>();
			touch.IsTrigger = true;
			touch.Center = Vector3.Up * 28;
			touch.Scale = new Vector3( 32, 32, 56 );
			go.AddComponent<Rigidbody>();
			Weapon gun;
			if ( definition.IsNailgun )
			{
				var nailgun = go.AddComponent<Nailgun>();
				nailgun.Super = definition == Gun.SuperNail || definition == Gun.SuperLavaNail;
				nailgun.Lava = definition.IsLavaNail;
				nailgun.Ricochets = Nail.RicochetSounds( Host, game );
				nailgun.Spike = LoadModel( nailgun.Lava ? "lspike" : "spike" );
				if ( nailgun.Super ) nailgun.SuperSpike = nailgun.Lava ? nailgun.Spike : LoadModel( "s_spike" );
				nailgun.HoldType = WeaponHolds.Rifle;
				gun = nailgun;
			}
			else if ( definition == Gun.Grenade || definition == Gun.Rocket || definition == Gun.MultiRocket || definition == Gun.MultiGrenade || definition == Gun.Proximity )
			{
				var launcher = definition == Gun.MultiRocket ? go.AddComponent<Mods.Rogue.MultiRocketLauncher>() : definition == Gun.MultiGrenade ? go.AddComponent<Mods.Rogue.MultiGrenadeLauncher>() : definition == Gun.Proximity ? go.AddComponent<Mods.Hipnotic.ProximityGun>() : go.AddComponent<Launcher>();
				launcher.Grenade = definition == Gun.Grenade || definition == Gun.MultiGrenade || definition == Gun.Proximity;
				launcher.Missile = LoadModel( definition == Gun.MultiRocket ? "rockup" : definition == Gun.MultiGrenade ? "mervup" : definition == Gun.Proximity ? "proxbomb" : launcher.Grenade ? "grenade" : "missile" );
				if ( launcher is Mods.Hipnotic.ProximityGun prox ) prox.Warning = Host.AssetPath( game, "sound/hipweap/proxwarn.wav", "vsnd" );
				if ( launcher is Mods.Rogue.MultiGrenadeLauncher cluster ) cluster.Colors = PaletteBurst.Colors( Host.GetPalette( game ), 230, 5 );
				if ( launcher is Mods.Rogue.MultiRocketLauncher multi ) multi.MultiplayerMissile = LoadModel( "rockup_d" );
				launcher.ExplosionSound = Host.AssetPath( game, "sound/weapons/r_exp3.wav", "vsnd" );
				launcher.ExplosionSprite = Host.AssetPath( game, "progs/s_explod.spr", "sprite" );
				if ( launcher.Grenade ) launcher.BounceSound = Host.AssetPath( game, "sound/weapons/bounce.wav", "vsnd" );
				launcher.HoldType = WeaponHolds.Shoulder;
				gun = launcher;
			}
			else if ( definition == Gun.Laser )
			{
				var laser = go.AddComponent<Mods.Hipnotic.LaserCannon>();
				laser.Bolt = LoadModel( "lasrspik" );
				laser.Ricochet = Host.AssetPath( game, "sound/hipweap/laserric.wav", "vsnd" );
				laser.Impact = Host.AssetPath( game, "sound/enforcer/enfstop.wav", "vsnd" );
				laser.HoldType = WeaponHolds.Rifle;
				gun = laser;
			}
			else if ( definition == Gun.Plasma )
			{
				var plasma = go.AddComponent<Mods.Rogue.PlasmaGun>();
				plasma.Bolt = Model.Load( Host.AssetPath( game, definition.ProjectileModel, "vmdl" ) );
				plasma.Colors = PaletteBurst.Colors( Host.GetPalette( game ), 244, 4 );
				plasma.Impact = Host.AssetPath( game, "sound/plasma/explode.wav", "vsnd" );
				plasma.Arc = LoadModel( "bolt2" );
				plasma.ArcSound = Host.AssetPath( game, "sound/weapons/lhit.wav", "vsnd" );
				plasma.Flight = Host.AssetPath( game, "sound/plasma/flight.wav", "vsnd" );
				plasma.HoldType = WeaponHolds.Rifle;
				gun = plasma;
			}
			else if ( definition == Gun.Lightning )
			{
				var lightning = go.AddComponent<Thunderbolt>();
				lightning.Bolt = LoadModel( "bolt2" );
				lightning.PulseSound = Host.AssetPath( game, "sound/weapons/lhit.wav", "vsnd" );
				lightning.HoldType = WeaponHolds.Rifle;
				gun = lightning;
			}
			else if ( definition == Gun.Mjolnir )
			{
				var hammer = go.AddComponent<Mods.Hipnotic.Mjolnir>();
				hammer.HoldType = WeaponHolds.Melee;
				hammer.Handedness = BaseCombatWeapon.WeaponHandedness.Right;
				hammer.WallSound = Host.AssetPath( game, definition.AttackSample, "vsnd" );
				hammer.MissSound = Host.AssetPath( game, "sound/knight/sword1.wav", "vsnd" );
				hammer.StrikeSound = Host.AssetPath( game, "sound/hipweap/mjolslap.wav", "vsnd" );
				hammer.ShockSound = Host.AssetPath( game, "sound/hipweap/mjolhit.wav", "vsnd" );
				hammer.Bolt = LoadModel( "bolt2" );
				gun = hammer;
			}
			else if ( definition == Gun.Axe )
			{
				var axe = go.AddComponent<Axe>();
				axe.HoldType = WeaponHolds.Melee;
				axe.Handedness = BaseCombatWeapon.WeaponHandedness.Right;
				axe.WallSound = Host.AssetPath( game, "sound/player/axhit2.wav", "vsnd" );
				gun = axe;
			}
			else
			{
				var shotgun = go.AddComponent<Shotgun>();
				shotgun.DoubleBarreled = definition == Gun.Double;
				shotgun.SingleShot = Host.SoundEvent( game, Gun.Shotgun.AttackSample );
				if ( shotgun.DoubleBarreled ) shotgun.DoubleShot = Host.SoundEvent( game, definition.AttackSample );
				shotgun.HoldType = WeaponHolds.Shotgun;
				gun = shotgun;
			}
			gun.PickupRenderer = pickup;
			gun.Charset = Host.HudPicture( game, "conchars" );
			gun.DisplayName = title;
			gun.PreferredSlot = (int)definition.Bucket;
			gun.DisplayIcon = LoadIcon();
			gun.ViewModelPrefab = GameObject.GetPrefab( $"{Path}/view.prefab" );
			gun.WorldModelPrefab = GameObject.GetPrefab( $"{Path}/held.prefab" );
			gun.UsesAmmo = definition.Ammo is not null;
			if ( gun.UsesAmmo ) gun.PrimaryAmmoType = GameResource.Load<BaseAmmoResource>( $"mount://{Host.Ident}/ammo/{definition.Ammo}.ammo" );
			gun.UsesClips = false;
			gun.StartingAmmo = definition.Rounds;
			gun.DeployTime = 0;
			gun.PrimaryDelay = definition.Delay;
			if ( gun is not Shotgun && definition != Gun.Mjolnir ) gun.AttackSound = Host.SoundEvent( game, definition.AttackSample );
		}
		return builder.Create();
	}

	private Texture LoadIcon()
	{
		var wheel = $"gfx/weapons/{definition.WheelIcon}_2.lmp";
		var path = Host.AssetPath( game, wheel, "vtex" ) ?? Host.AssetPath( $"rerelease/{System.IO.Path.GetFileName( game )}", wheel, "vtex" );
		if ( path is not null && Texture.Load( path, false ) is { IsError: false } texture ) return texture;
		return definition.Icon is { } icon ? Host.HudPicture( game, icon.StartsWith( "r_" ) ? icon : $"inv2_{icon}" ) : null;
	}

	private Model LoadModel( string name ) => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) is { } path ? Model.Load( path ) : null;

	private sealed class Presentation( string game, Gun definition, bool view ) : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			bool axe = definition == Gun.Axe;
			bool cycling = view && (definition.IsNailgun || definition == Gun.Lightning || definition == Gun.Laser);
			int attackFrames = definition == Gun.Mjolnir || definition == Gun.Plasma ? 4 : 6;
			var path = !view && axe ? $"{Parent.Path}/axe.vmdl" : Host.AssetPath( game, view ? definition.ViewModel : definition.WorldModel, "vmdl" );
			Graph enhanced = null;
			if ( view && game.Equals( "rerelease/id1", System.StringComparison.OrdinalIgnoreCase ) )
			{
				var mesh = Host.AssetPath( game, $"progs/{definition.View}.md5mesh", "vmdl" );
				if ( mesh is not null && Graph.Load( $"{mesh}/frames.ag" ) is { IsValid: true } graph )
				{
					enhanced = graph;
					path = mesh;
				}
			}
			if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
			var builder = new PrefabBuilder().WithName( Path );
			using ( builder.Scope() )
			{
				Game.ActiveScene.Enabled = false;
				var go = new GameObject( true, view ? "View model" : "Held model" );
				var visual = go;
				if ( !view )
				{
					var rotation = axe ? Rotation.LookAt( new Vector3( 0.29f, 0.62f, 0.73f ) ).Inverse : Rotation.Identity;
					visual = new GameObject( go, true, "Model" ) { LocalPosition = rotation * -definition.Grip, LocalRotation = rotation };
				}
				var renderer = visual.AddComponent<SkinnedModelRenderer>();
				renderer.Model = model;
				if ( view )
				{
					renderer.RenderOptions.Game = false;
					renderer.RenderOptions.Overlay = true;
					renderer.UseAnimGraph = true;
					var sequence = definition switch
					{
						_ when axe => "0-8.frames",
						_ when definition == Gun.Lightning => "0-4.frames",
						_ when definition == Gun.Laser => "0-5.frames",
						_ when definition.IsNailgun => "0-8.frames",
						_ => $"0-{attackFrames}.frames"
					};
					renderer.Animation.Graph = enhanced ?? Graph.Load( $"{path}/{sequence}.ag" );
				}
				BaseWeaponModel presentation = view && axe ? go.AddComponent<AxeView>() : cycling ? go.AddComponent<CyclingWeaponView>() : view ? go.AddComponent<FiringWeaponView>() : go.AddComponent<BaseWeaponModel>();
				if ( presentation is FiringWeaponView swing ) swing.FrameCount = axe ? 4 : attackFrames;
				if ( presentation is CyclingWeaponView cycle )
				{
					cycle.Frames = definition == Gun.Lightning ? 4 : definition == Gun.Laser ? 2 : 8;
					if ( definition == Gun.Laser ) cycle.FrameStride = 3;
				}
				presentation.Renderer = renderer;
				presentation.TracerEffect = null;
			}
			return builder.Create();
		}
	}
}
