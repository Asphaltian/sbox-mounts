namespace Quake;

/// <summary>
/// A mounting implementation for Quake
/// </summary>
public partial class GameMount : BaseGameMount
{
	public override string Ident => "quake";
	public override string Title => "Quake";

	const long AppId = 2310;

	public override long? SteamAppId => AppId;

	readonly GameFiles content = new();
	readonly CaseInsensitiveDictionary<byte[]> _palettes = [];
	static readonly HashSet<string> PickupModels = Ammo.All.Select( a => a.Model( false ) )
		.Concat( Ammo.All.Select( a => a.Model( true ) ) )
		.Concat( HealthBox.Types.Select( box => box.Model ) )
		.Concat( ExplosiveBoxPrefab.Types.Select( box => box.Model ) )
		.ToHashSet( System.StringComparer.OrdinalIgnoreCase );

	BaseFileSystem _fileSystem;

	protected override void Initialize( InitializeContext context )
	{
		if ( !context.IsAppInstalled( AppId ) )
			return;

		_fileSystem = context.GetFileSystem( AppId );
		IsInstalled = _fileSystem is not null;
	}

	protected override void Shutdown()
	{
		content.Dispose();
		_palettes.Clear();
	}

	internal BSP.File ReadBsp( string game, string file, bool readLiquids = false )
	{
		if ( content.Resolve( game, file, out var entry ) is null )
			throw new FileNotFoundException( file );
		if ( entry.Archive is null ) return new( _fileSystem.OpenRead( entry.LoosePath ), readLiquids );
		lock ( entry.Archive ) return new( entry.Archive, readLiquids, entry.Offset, entry.Length );
	}

	public Stream GetFileStream( string game, string file )
	{
		var dir = content.Resolve( game, file, out var entry );
		if ( dir is null ) return Stream.Null;
		return entry.Archive is null ? _fileSystem.OpenRead( entry.LoosePath ) : new MemoryStream( entry.ReadArchiveBytes(), false );
	}

	public byte[] GetFileBytes( string game, string file, int maxLength = -1 )
	{
		var dir = content.Resolve( game, file, out var entry );
		if ( dir is null ) return null;
		if ( entry.Archive is not null ) return entry.ReadArchiveBytes( maxLength );
		using var stream = _fileSystem.OpenRead( entry.LoosePath );
		var data = new byte[maxLength < 0 ? stream.Length : System.Math.Min( maxLength, stream.Length )];
		stream.ReadExactly( data );
		return data;
	}

	internal string AssetPath( string game, string file, string extension )
		=> content.Resolve( game, file, out _ ) is { } dir ? $"mount://{Ident}/{dir}/{file}.{extension}" : null;

	internal string SkyPath( string game, string name )
	{
		if ( string.IsNullOrWhiteSpace( name ) ) return null;
		var prefix = $"gfx/env/{name.Trim().TrimEnd( '_' )}";
		var dir = content.Resolve( game, prefix + "_bk.tga", out _ ) ?? content.Resolve( game, prefix + "bk.tga", out _ );
		return dir is null ? null : $"mount://{Ident}/{dir}/{prefix}.vmat";
	}

	internal string MusicPath( string game, int track )
	{
		if ( track < 2 ) return null;
		var file = $"music/track{track:00}.ogg";
		var path = AssetPath( game, file, "vsnd" );
		return path ?? (game.StartsWith( "rerelease/", System.StringComparison.OrdinalIgnoreCase )
			? null : AssetPath( $"rerelease/{game}", file, "vsnd" ));
	}

	internal string PrefabPath( string game, string model, string prefab )
		=> content.Resolve( game, model, out _ ) is { } dir ? $"mount://{Ident}/{dir}/{prefab}" : null;

	internal string WeaponPath( string game, Gun gun )
	{
		var path = $"mount://{Ident}/{game}/{gun.Item}";
		if ( GetByPath( path ) is GunPrefab ) return path;
		return PrefabPath( game, gun.ViewModel, gun.Item );
	}

	internal void AddPickupModel( GameObject owner, Model model )
	{
		var visual = new GameObject( owner, true, "Pickup model" );
		var renderer = visual.AddComponent<ModelRenderer>();
		renderer.Model = model;
		ApplyPickupSpin( renderer );
	}

	internal void ApplyPickupSpin( ModelRenderer renderer )
	{
		if ( GetByPath( renderer.Model.ResourcePath ) is AliasModel { Rotates: true } )
			renderer.GameObject.AddComponent<SpinningOrb>().Rate = new Angles( 0, 100, 0 );
	}

	internal string ProgramDirectory( string game ) => content.Resolve( game, "progs.dat", out _ )?.ToLowerInvariant();

	public bool FileExists( string game, string file ) => content.Resolve( game, file, out _ ) is not null;

	private static int SpawnMenuPriority( string game ) =>
		game.Equals( "id1", System.StringComparison.OrdinalIgnoreCase ) ? 0 :
		game.Equals( "rerelease/id1", System.StringComparison.OrdinalIgnoreCase ) ? 1 : 2;

	public byte[] GetPalette( string game ) => _palettes.GetValueOrDefault( game );

	internal Texture HudPicture( string game, string name ) =>
		AssetPath( game, $"wad/{name}.lmp", "vtex" ) is { } path && Texture.Load( path, false ) is { IsError: false } texture ? texture : null;

	protected override Task Mount( MountContext context )
	{
		Shutdown();
		content.Index( _fileSystem, context );
		context.Add( ResourceType.GameResource, SkySurface.Asset, new SkySurface() );

		var pools = new HashSet<Ammo>( Ammo.Types );
		var baseGame = content.Games.ContainsKey( "id1" ) ? "id1" : "rerelease/id1";
		foreach ( var ammo in Ammo.Types ) context.Add( ResourceType.GameResource, ammo.Pool, new AmmoPool( ammo, baseGame ) );
		var menuPrefabs = new HashSet<string>( System.StringComparer.OrdinalIgnoreCase );
		foreach ( var (game, files) in content.Games.OrderBy( entry => SpawnMenuPriority( entry.Key ) ) )
		{
			void AddPrefab( MountContext registry, string path, ResourceLoader<GameMount> loader, string tag = "entity" )
			{
				if ( menuPrefabs.Add( path ) ) loader.Tags.Add( tag );
				registry.Add( ResourceType.PrefabFile, $"{game}/{path}", loader );
			}

			_palettes[game] = GetFileBytes( game, "gfx/palette.lmp" );
			foreach ( var ammo in Ammo.All )
			{
				bool small = files.ContainsKey( ammo.Model( false ) ), large = files.ContainsKey( ammo.Model( true ) );
				if ( !small && !large ) continue;
				if ( pools.Add( ammo ) ) context.Add( ResourceType.GameResource, ammo.Pool, new AmmoPool( ammo, game ) );
				if ( small ) AddPrefab( context, ammo.Prefab( false ), ammo.CreatePickup( game, false ) );
				if ( large ) AddPrefab( context, ammo.Prefab( true ), ammo.CreatePickup( game, true ) );
			}
			foreach ( var definition in Gun.Types )
			{
				if ( !definition.HasLocalAssets( files ) || !FileExists( game, definition.ViewModel ) || !FileExists( game, definition.WorldModel ) ) continue;
				if ( definition.ProjectileModel is { } projectile && !FileExists( game, projectile ) ) continue;
				var gun = new GunPrefab( game, definition );
				AddPrefab( context, definition.Item, gun, "weapon" );
			}
			if ( files.ContainsKey( GruntPrefab.BackpackModel ) )
			{
				context.Add( ResourceType.PrefabFile, $"{game}/{PlayerBackpackPrefab.Item}", new PlayerBackpackPrefab( game ) );
				var pack = new AmmoPrefab( Ammo.Types[0], game, GruntPrefab.BackpackModel, 5, "Grunt backpack", backpack: true );
				AddPrefab( context, GruntPrefab.Backpack, pack );
				if ( files.ContainsKey( "progs/ogre.mdl" ) )
					AddPrefab( context, OgrePrefab.Backpack, new AmmoPrefab( Ammo.Types[2], game, GruntPrefab.BackpackModel, 2, "Ogre backpack", backpack: true ) );
				if ( files.ContainsKey( "progs/enforcer.mdl" ) )
					AddPrefab( context, EnforcerPrefab.Backpack, new AmmoPrefab( Ammo.Types[3], game, GruntPrefab.BackpackModel, 5, "Enforcer backpack", backpack: true ) );
			}
			if ( files.ContainsKey( Mods.Hipnotic.SpikeMinePrefab.ModelFile ) )
			{
				var mine = new Mods.Hipnotic.SpikeMinePrefab( game );
				AddPrefab( context, Mods.Hipnotic.SpikeMinePrefab.Item, mine );
			}
			foreach ( var (_, variant, title) in Mods.Rogue.GuardianPrefab.Types )
			{
				if ( files.ContainsKey( $"progs/morph_{variant}.mdl" ) )
					AddPrefab( context, $"npcs/guardian_{variant}.prefab", new Mods.Rogue.GuardianPrefab( game, variant, title ), "npc" );
			}
			foreach ( var npc in MonsterPrefab.Types.Values )
			{
				if ( !files.ContainsKey( npc.Model ) ) continue;
				var loader = npc.Create( game );
				AddPrefab( context, npc.Path, loader, "npc" );
			}
			if ( System.IO.Path.GetFileName( game ).Equals( "mg3", System.StringComparison.OrdinalIgnoreCase ) )
			{
				AddPrefab( context, Mods.Mg3.GhostPrefab.Item, new Mods.Mg3.GhostPrefab( game ), "npc" );
				AddPrefab( context, Mods.Mg3.Slime.Item, new SpawnPrefab( game, slime: true ), "npc" );
				foreach ( var (name, variant) in Mods.Mg3.InfectedPrefab.Types )
					AddPrefab( context, Mods.Mg3.InfectedPrefab.Item( name ), new Mods.Mg3.InfectedPrefab( game, variant.First, variant.Second, variant.Title ), "npc" );
			}
			foreach ( var style in KeyStyle.Types )
			{
				if ( files.ContainsKey( style.Model( true ) ) ) AddPrefab( context, style.Item( true ), new KeyPrefab( game, style, true ) );
				if ( files.ContainsKey( style.Model( false ) ) ) AddPrefab( context, style.Item( false ), new KeyPrefab( game, style, false ) );
			}
			for ( int episode = 1; episode <= 4; episode++ )
			{
				if ( files.ContainsKey( RunePrefab.ModelFile( episode ) ) )
					AddPrefab( context, $"items/rune{episode}.prefab", new RunePrefab( game, episode ) );
			}
			foreach ( var item in ArtifactItem.Types.Values )
			{
				if ( !files.ContainsKey( item.Model ) ) continue;
				var prefab = new PowerupPrefab( game, item );
				AddPrefab( context, item.Item, prefab );
			}
			if ( files.ContainsKey( Mods.Hipnotic.HornPrefab.ModelFile ) )
				context.Add( ResourceType.PrefabFile, $"{game}/{Mods.Hipnotic.HornPrefab.Item}", new Mods.Hipnotic.HornPrefab( game ) );
			if ( files.ContainsKey( ArmorGrades.Model ) )
			{
				foreach ( var grade in System.Enum.GetValues<Armor.Tier>() )
				{
					var armor = new ArmorPrefab( game, grade );
					AddPrefab( context, grade.Item(), armor );
				}
			}
			if ( files.ContainsKey( Mods.Mg3.ArmorShardPrefab.ModelFile ) )
			{
				var shard = new Mods.Mg3.ArmorShardPrefab( game );
				AddPrefab( context, Mods.Mg3.ArmorShardPrefab.Item, shard );
			}
			foreach ( var box in ExplosiveBoxPrefab.Types )
			{
				if ( !files.ContainsKey( box.Model ) ) continue;
				var prefab = new ExplosiveBoxPrefab( game, box.Model, box.Title );
				AddPrefab( context, box.Prefab, prefab );
			}
			foreach ( var box in HealthBox.Types )
			{
				if ( !files.ContainsKey( box.Model ) ) continue;
				var pickup = new HealthPrefab( box, game );
				AddPrefab( context, box.Prefab, pickup );
			}
			foreach ( var file in files.Keys ) Register( context, game, file );
		}
		IsMounted = content.Games.Count > 0;
		return Task.CompletedTask;
	}

	static void Register( MountContext context, string pakDir, string path )
	{
		var ext = Path.GetExtension( path )?.ToLowerInvariant();
		if ( string.IsNullOrWhiteSpace( ext ) ) return;

		if ( ext == ".lmp" )
		{
			var fileName = Path.GetFileName( path );
			if ( fileName.Equals( "palette.lmp", System.StringComparison.OrdinalIgnoreCase ) ) return;
			if ( fileName.Equals( "colormap.lmp", System.StringComparison.OrdinalIgnoreCase ) ) return;
		}

		var fullpath = Path.Combine( pakDir, path ).Replace( '\\', '/' );

		if ( path.StartsWith( "gfx/env/", System.StringComparison.OrdinalIgnoreCase ) && path.EndsWith( "bk.tga", System.StringComparison.OrdinalIgnoreCase ) )
		{
			// skybox
			context.Add( ResourceType.Material, fullpath[..^6].TrimEnd( '_' ), new SkyboxLoader( pakDir, path[..^6] ) );
			return;
		}

		switch ( ext )
		{
			case ".spr":
				context.Add( ResourceType.GameResource, fullpath + ".sprite", new SpriteLoader( pakDir, path ) );
				break;
			case ".mdl": context.Add( ResourceType.Model, fullpath, new AliasModel( pakDir, path ) ); break;
			case ".md5mesh": context.Add( ResourceType.Model, fullpath, new Md5Model( pakDir, path ) ); break;
			case ".lmp": context.Add( ResourceType.Texture, fullpath, new TextureLoader( pakDir, path ) ); break;
			case ".ogg" when path.StartsWith( "music/", System.StringComparison.OrdinalIgnoreCase ):
			case ".wav": context.Add( ResourceType.Sound, fullpath, new SoundLoader( pakDir, path ) ); break;
			case ".bsp" when PickupModels.Contains( path ) || path.StartsWith( "maps/bmodel/", System.StringComparison.OrdinalIgnoreCase )
				|| path.StartsWith( "maps/bmodels/", System.StringComparison.OrdinalIgnoreCase ): context.Add( ResourceType.Model, fullpath, new BrushModel( pakDir, path ) ); break;
			case ".bsp": context.Add( ResourceType.Scene, fullpath, new MapLoader( pakDir, path ) ); break;
		}
	}
}
