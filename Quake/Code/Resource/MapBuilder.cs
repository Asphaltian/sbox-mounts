namespace Quake;

internal sealed partial class MapBuilder( GameMount Host, string PakDir, string FileName, Skill skill, MatchMode mode )
{
	private bool deathmatch => mode.IsDeathmatch();
	private BrushGeometry geometry;
	private GameObject campaign;
	private Model _worldModel;
	private readonly Dictionary<int, Model> _brushModels = [];

	private readonly List<PendingDoor> _doors = [];

	private bool IncludesEntity( BSP.File.ObjectEntry entity )
	{
		int flags = entity.GetValue<int>( "spawnflags" );
		if ( copperCampaign && (flags & (mode == MatchMode.Cooperative ? 8192 : 4096)) != 0 ) return false;
		if ( arcaneDimensions && (flags & 16) != 0 && entity.TypeName is ("func_wall" or "trigger_once" or "trigger_multiple") ) return false;
		if ( !deathmatch ) return Difficulty.Includes( skill, flags ) && entity.TypeName != "func_dm_only";
		if ( stockProgram && entity.TypeName == "air_bubbles" ) return false;
		return (flags & 2048) == 0 && entity.TypeName?.StartsWith( "monster_", System.StringComparison.Ordinal ) != true;
	}

	internal void Build()
	{
		var file = new Quake.BSP.File( Host.GetFileStream( PakDir, FileName ), readLiquids: true );

		// Filter once so target lookups and auxiliary passes see the same entities as spawning.
		file.Entities.RemoveAll( entity => entity.TypeName != "worldspawn" && !IncludesEntity( entity ) );

		var world = new GameObject( true, "worldspawn" );
		campaign = new GameObject( world, true, "Campaign" ) { NetworkMode = NetworkMode.Object };
		var worldspawn = file.Entities.First();
		AddMapFog( world, file );
		if ( Host.MusicPath( PakDir, worldspawn.GetValue<int>( "sounds" ) ) is { } music )
			campaign.AddComponent<MapMusic>().Track = music;
		var skyName = worldspawn.GetString( "sky" );
		if ( string.IsNullOrWhiteSpace( skyName ) ) skyName = worldspawn.GetString( "_sky" );
		var skyMaterial = Host.SkyPath( PakDir, skyName ) is { } path ? Material.Load( path ) : null;
		var hasSky = skyMaterial is not null && !skyMaterial.IsError;
		if ( hasSky )
		{
			var sky = new GameObject( world, false, "Sky" );
			var skybox = sky.AddComponent<SkyBox2D>();
			skybox.SkyIndirectLighting = false;
			skybox.SkyMaterial = skyMaterial;
			sky.Enabled = true;
		}

		geometry = new BrushGeometry( Host, PakDir, FileName, hasSky );
		_worldModel = geometry.BuildWorldModel( file, world );
		if ( _worldModel is null )
			return;

		world.AddComponent<ModelRenderer>().Model = _worldModel;

		world.Tags.Add( "world" );
		var collider = world.AddComponent<ModelCollider>();
		collider.Model = _worldModel;
		collider.Static = true;

		if ( file.LiquidRoot != -1 )
		{
			var liquids = world.AddComponent<LiquidMap>();
			string Sound( string name ) => Host.AssetPath( PakDir, $"sound/{name}.wav", "vsnd" );
			liquids.EnterWater = Sound( "player/inh2o" );
			liquids.EnterLava = Sound( "player/inlava" );
			liquids.EnterSlime = Sound( "player/slimbrn2" );
			liquids.LeaveWater = Sound( "misc/outwater" );
			liquids.Gasp = Sound( "player/gasp1" );
			liquids.GaspUrgent = Sound( "player/gasp2" );
			liquids.Nodes = file.LiquidNodes;
			liquids.Root = file.LiquidRoot;
			liquids.Bounds = new BBox( file.Models[0].Mins, file.Models[0].Maxs ).Grow( 1 );
			LiquidHulls.Build( liquids.Nodes, liquids.Root, liquids.Bounds, (kind, bounds, points) =>
			{
				var volume = new GameObject( world, false, kind.ToString() );
				volume.Tags.Add( "water" );
				if ( kind == LiquidMap.Liquid.Slime ) volume.Tags.Add( "slime" );
				if ( kind == LiquidMap.Liquid.Lava ) volume.Tags.Add( "lava" );
				Collider trigger;
				if ( points is null )
				{
					volume.LocalPosition = bounds.Center;
					var box = volume.AddComponent<BoxCollider>();
					box.Scale = bounds.Size;
					trigger = box;
				}
				else
				{
					var origin = points[0];
					volume.LocalPosition = origin;
					for ( int i = 0; i < points.Count; i++ ) points[i] -= origin;
					var hull = volume.AddComponent<HullCollider>();
					hull.Type = HullCollider.PrimitiveType.Points;
					hull.Points = points;
					trigger = hull;
				}
				trigger.IsTrigger = true;
				trigger.Static = true;
				volume.Enabled = true;
			} );
		}

		SpawnEntities( file, world );
	}
}
