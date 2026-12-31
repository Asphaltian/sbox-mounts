using System;
using Source1.Portals;

namespace Source1.Valve;

public sealed partial class Portal
{
	// A floor-to-wall fling turns falling speed into horizontal speed in
	// one tick. Let weapon bob reach full strength over 0.2 seconds.
	protected internal override ViewModelMotion.Settings ViewModelMovement { get; } = new( BobAcceleration: 1600 );

	internal override bool UseMapEventQueue => true;

	// Single-player Source chooses the first master start, falling back
	// to the first start in entity order. Some chambers have multiple masters.
	internal override MapEntity PreferredPlayerStart( BspFile bsp )
	{
		MapEntity first = null;
		foreach ( var entity in bsp.Entities )
		{
			if ( entity.Get( "classname" ) != "info_player_start" ) continue;
			if ( (entity.Integer( "spawnflags" ) & 1) != 0 ) return entity;
			first ??= entity;
		}
		return first;
	}

	// The original viewmodel includes an unused HL2 arm mesh with no
	// matching material in Portal. Skip it at every level of detail.
	internal override bool IncludeModelMesh( string path, MdlFile model, int material ) =>
		!path.Equals( "models/weapons/v_portalgun.mdl", StringComparison.OrdinalIgnoreCase )
			|| !string.Equals( model.GetMaterialName( model.GetSkinMaterial( material, 0 ) ), "v_hands.vmt", StringComparison.OrdinalIgnoreCase );

	internal override Action<BspFile, GameObject, IReadOnlySet<int>> ConfigureBrush => PortalSurfaceFlags.Build;

	internal override string KinematicPropModel( string className ) =>
		className == "prop_portal_stats_display" ? "models/props/round_elevator_body.mdl" : null;

	internal override Func<MapEntity, string> MapClassFilter( string className ) =>
		className == "filter_combineball_type"
			? static entity => entity.Integer( "balltype" ) == 3 ? "prop_energy_ball" : "prop_combine_ball"
			: base.MapClassFilter( className );

	static GameObject CreatePoint( MapEntity entity, GameObject world ) => new GameObject( true, entity.Get( "targetname", entity.Get( "classname" ) ) )
	{
		Parent = world.Scene,
		NetworkMode = NetworkMode.Object,
		LocalPosition = entity.Vector( "origin" ),
		LocalRotation = Rotation.From( entity.Angles )
	};

	internal override Component CreateMapPoint( MapEntity entity, GameObject world, BspFile bsp, string contentRoot )
	{
		var type = entity.Get( "classname" );
		switch ( type )
		{
			case "env_physexplosion":
				var blast = CreatePoint( entity, world ).AddComponent<MapPhysicsExplosion>();
				blast.Magnitude = entity.Number( "magnitude" );
				blast.Radius = entity.Number( "radius" );
				blast.InnerRadius = entity.Number( "inner_radius" );
				blast.SpawnFlags = (MapPhysicsExplosion.Options)entity.Integer( "spawnflags" );
				return blast;

			case "point_template":
			case "env_entity_maker":
				return CreatePoint( entity, world ).AddComponent<MapTemplate>();

			case "prop_portal":
				var portal = CreatePoint( entity, world ).AddComponent<MapPortal>();
				portal.MountName = Ident;
				portal.Orange = entity.Integer( "PortalTwo" ) != 0;
				portal.Open = entity.Integer( "Activated" ) != 0;
				return portal;

			case "weapon_portalgun":
				var point = CreatePoint( entity, world );
				var trigger = point.AddComponent<SphereCollider>();
				trigger.IsTrigger = true;
				trigger.Radius = 16;
				point.AddComponent<SkinnedModelRenderer>().Model = Model.Load( $"mount://{Ident}/models/weapons/w_portalgun.mdl.vmdl" );
				var pickup = point.AddComponent<PortalGunPickup>();
				pickup.Prefab = $"mount://{Ident}/entities/weapons/portalgun.prefab";
				pickup.Blue = entity.Integer( "CanFirePortal1" ) != 0;
				pickup.Orange = entity.Integer( "CanFirePortal2" ) != 0;
				return pickup;

			case "point_energy_ball_launcher":
				var launcher = CreatePoint( entity, world ).AddComponent<EnergyBallLauncher>();
				launcher.MountName = Ident;
				launcher.Speed = entity.Number( "maxspeed" );
				launcher.Radius = entity.Number( "ballradius" );
				launcher.Lifetime = entity.Number( "BallLifetime" );
				launcher.MinLifeAfterPortal = entity.Number( "MinLifeAfterPortal" );
				launcher.RespawnTime = entity.Number( "ballrespawntime" );
				launcher.Automatic = entity.Integer( "ballcount" ) > 0;
				launcher.Disabled = (entity.Integer( "spawnflags" ) & 4096) != 0;
				return launcher;
		}
		return null;
	}
}
