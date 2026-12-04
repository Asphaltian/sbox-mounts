using Sandbox;
using Sandbox.Mounting;
using System.Threading.Tasks;

namespace Dota2;

public sealed class DotaMount : BaseGameMount
{
	const string PackagePath = "game/dota/pak01_dir.vpk";
	public override string Ident => "dota2";
	public override string Title => "Dota 2";
	public override long? SteamAppId => 570;
	BaseFileSystem files;
	VpkArchive package;

	protected override void Initialize( InitializeContext context )
	{
		files = context.GetFileSystem( SteamAppId.Value );
		IsInstalled = files?.FileExists( PackagePath ) == true;
	}

	protected override Task Mount( MountContext context )
	{
		package = new VpkArchive( files, PackagePath );
		foreach ( var path in package.Files )
		{
			var type = System.IO.Path.GetExtension( path ) switch
			{
				".vtex_c" => ResourceType.Texture,
				".vmat_c" => ResourceType.Material,
				".vmdl_c" => ResourceType.Model,
				_ => (ResourceType?)null
			};
			if ( type.HasValue ) context.Add( type.Value, path[..^2], new Asset( package ) );
		}
		IsMounted = true;
		return Task.CompletedTask;
	}

	protected override void Shutdown()
	{
		package?.Dispose();
		package = null;
	}

	sealed class Asset( VpkArchive package ) : ResourceLoader
	{
		byte[] Read( string path ) => package.Read( path + "_c" );
		static Texture ResolveTexture( string path ) => Texture.Load( $"mount://dota2/{path}", false );
		static Material ResolveMaterial( string path ) => Material.Load( $"mount://dota2/{path}" );

		protected override object Load()
		{
			var bytes = Read( RelativePath );
			return Type switch
			{
				ResourceType.Texture => Texture.FromVtex( bytes ),
				ResourceType.Material => Material.FromVmat( Path, bytes, ResolveShader, ResolveTexture ),
				ResourceType.Model => Model.FromVmdl( Path, bytes, Read, ResolveMaterial ),
				_ => null
			};
		}

		// Use engine shaders until the Dota equivalents are available.
		static string ResolveShader( string shader ) => shader switch
		{
			"ui.vfx" => "shaders/unlit.shader",
			_ => "shaders/standard.shader"
		};
	}
}
