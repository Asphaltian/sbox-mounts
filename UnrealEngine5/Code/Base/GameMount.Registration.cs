namespace UnrealEngine5;

public abstract partial class GameMount
{
	void RegisterPackages( MountContext context, Dictionary<string, int> directory, AssetRegistry registry )
	{
		if ( directory.TryGetValue( Project + "/Config/DefaultEngine.ini", out int config ) )
			surfaceTypes = new( () => PhysicalMaterialData.ReadSurfaceTypes( Pak.Read( config ) ) );

		var root = Project + "/Content/";
		var sounds = new Wwise.SoundIndex( registry );
		var blends = new List<(int Skeleton, string Name, Package Package)>();
		int skeletonKey = registry.Key( "Skeleton" );
		int srgbKey = registry.Key( "SRGB" );
		int additiveKey = registry.Key( "AdditiveAnimType" );

		foreach ( var (path, type, asset, tags) in registry.Read() )
		{
			// Only look up files for classes we mount. Wwise uses its own bank index.
			(string Name, Package File)? Resolve()
			{
				bool local = path.StartsWith( "/Game/", StringComparison.Ordinal );
				var name = local ? path[6..] : path[1..];
				var file = local ? root + name : SharedPackage( path, type );
				return file is not null && Package.TryFind( directory, file, out var package ) ? (name, package) : null;
			}

			switch ( type )
			{
				case "StaticMesh" or "SkeletalMesh" when Resolve() is { } mesh:
					var name = mesh.Name[..(mesh.Name.LastIndexOf( '/' ) + 1)] + asset;
					bool skeletal = type == "SkeletalMesh";
					int rig = skeletal ? registry.Tag( tags, skeletonKey ) : -1;
					context.Add( ResourceType.Model, $"models/{name}", new ModelLoader( mesh.File, skeletal, asset, rig ) );
					break;

				case "PhysicalMaterial" when Resolve() is { } surface:
					context.Add( ResourceType.GameResource, $"surfaces/{surface.Name}.surface", new SurfaceLoader( surface.File ) );
					break;

				case "PhysicsAsset" when Resolve() is { } physics:
					dependencies[path] = physics.File;
					break;

				case "Material" or "MaterialInstanceConstant" when Resolve() is { } material:
					dependencies[path] = material.File;
					context.Add( ResourceType.Material, $"materials/{material.Name}", new MaterialLoader( path ) );
					break;

				case "Texture2D" when Resolve() is { } texture:
					if ( registry.Text( tags, srgbKey ) == "False" ) linearTextures.Add( path );
					context.Add( ResourceType.Texture, $"textures/{texture.Name}", new TextureLoader( texture.File ) );
					break;

				case "Skeleton" when Resolve() is { } skeleton:
					dependencies[path] = skeleton.File;
					context.Add( ResourceType.AnimationSkeleton, $"skeletons/{skeleton.Name}", new SkeletonLoader( path ) );
					break;

				case "AnimSequence" when Resolve() is { } clip:
					dependencies[path] = clip.File;
					if ( registry.Text( tags, additiveKey ) == "AAT_RotationOffsetMeshSpace" ) meshSpace.Add( path );
					IndexClip( registry.Tag( tags, skeletonKey ), asset, path );
					context.Add( ResourceType.AnimationClip, $"animations/{clip.Name}", new AnimationLoader( path ) );
					break;

				case "AnimMontage" when Resolve() is { } montage:
					context.Add( ResourceType.AnimationGraph, $"animations/{montage.Name}", new MontageLoader( montage.File ) );
					break;

				case "BlendSpace" or "BlendSpace1D" or "AimOffsetBlendSpace" when Resolve() is { } blend:
					blends.Add( (registry.Tag( tags, skeletonKey ), blend.Name, blend.File) );
					break;

				case "AkAudioEvent":
					sounds.AddEvent( path, tags );
					break;

				case "AkSwitchValue":
					sounds.AddSwitch( path, tags );
					break;
			}
		}

		// A blend space can precede its sequences. Skip rigs with no shipped clips.
		foreach ( var blend in blends )
			if ( blend.Skeleton < 0 || clips.ContainsKey( blend.Skeleton ) )
				context.Add( ResourceType.AnimationGraph, $"animations/{blend.Name}", new BlendSpaceLoader( blend.Package ) );

		foreach ( var (name, media) in sounds.Read( Pak, directory ) )
			context.Add( ResourceType.Sound, $"sounds/{name}", new SoundLoader( media ) );
	}
}
