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
			var pickup = go.AddComponent<ModelRenderer>();
			pickup.Model = model;
			var hull = go.AddComponent<BoxCollider>();
			hull.Center = model.Bounds.Center;
			hull.Scale = model.Bounds.Size;
			go.AddComponent<Rigidbody>();
			Weapon gun;
			if ( definition == Gun.Nail || definition == Gun.SuperNail )
			{
				var nailgun = go.AddComponent<Nailgun>();
				nailgun.Super = definition == Gun.SuperNail;
				nailgun.Spike = LoadModel( "spike" );
				if ( nailgun.Super ) nailgun.SuperSpike = LoadModel( "s_spike" );
				nailgun.HoldType = WeaponHolds.Rifle;
				gun = nailgun;
			}
			else if ( definition == Gun.Grenade || definition == Gun.Rocket )
			{
				var launcher = go.AddComponent<Launcher>();
				launcher.Grenade = definition == Gun.Grenade;
				launcher.Missile = LoadModel( launcher.Grenade ? "grenade" : "missile" );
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
			else if ( definition == Gun.Lightning )
			{
				var lightning = go.AddComponent<Thunderbolt>();
				lightning.Bolt = LoadModel( "bolt2" );
				lightning.PulseSound = Host.AssetPath( game, "sound/weapons/lhit.wav", "vsnd" );
				lightning.HoldType = WeaponHolds.Rifle;
				gun = lightning;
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
				shotgun.HoldType = WeaponHolds.Shotgun;
				gun = shotgun;
			}
			gun.PickupRenderer = pickup;
			gun.DisplayName = title;
			if ( definition.Icon is { } icon ) gun.DisplayIcon = Host.HudPicture( game, $"inv2_{icon}" );
			gun.ViewModelPrefab = GameObject.GetPrefab( $"{Path}/view.prefab" );
			gun.WorldModelPrefab = GameObject.GetPrefab( $"{Path}/held.prefab" );
			gun.UsesAmmo = definition.Ammo is not null;
			if ( gun.UsesAmmo ) gun.PrimaryAmmoType = GameResource.Load<BaseAmmoResource>( $"mount://{Host.Ident}/ammo/{definition.Ammo}.ammo" );
			gun.UsesClips = false;
			gun.StartingAmmo = definition.Rounds;
			gun.DeployTime = 0;
			gun.PrimaryDelay = definition.Delay;
			gun.AttackSound = Host.SoundEvent( game, definition.AttackSample );
		}
		return builder.Create();
	}

	private Model LoadModel( string name ) => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) is { } path ? Model.Load( path ) : null;

	private sealed class Presentation( string game, Gun definition, bool view ) : ResourceLoader<GameMount>
	{
		protected override object Load()
		{
			bool axe = definition == Gun.Axe;
			bool cycling = view && (definition == Gun.Nail || definition == Gun.SuperNail || definition == Gun.Lightning || definition == Gun.Laser);
			var path = !view && axe ? $"{Parent.Path}/axe.vmdl" : Host.AssetPath( game, view ? definition.ViewModel : definition.WorldModel, "vmdl" );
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
					var sequence = axe ? "frame.frames" : definition == Gun.Laser ? "fire.frames" : cycling ? "shot.frames" : "shot.weapon";
					renderer.Animation.Graph = Graph.Load( $"{path}/{sequence}.ag" );
				}
				BaseWeaponModel presentation = view && axe ? go.AddComponent<AxeView>() : cycling ? go.AddComponent<CyclingWeaponView>() : go.AddComponent<BaseWeaponModel>();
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
