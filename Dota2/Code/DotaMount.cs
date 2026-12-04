using System;
using Sandbox;
using Sandbox.Mounting;
using System.Collections.Generic;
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
			var type = System.IO.Path.GetExtension( path.AsSpan() ) switch
			{
				".vtex_c" => ResourceType.Texture,
				".vmat_c" => ResourceType.Material,
				".vmdl_c" => ResourceType.Model,
				_ => (ResourceType?)null
			};
			if ( type.HasValue ) context.Add( type.Value, path[..^2], new Asset() );
		}
		IsMounted = true;
		return Task.CompletedTask;
	}

	protected override void Shutdown()
	{
		package?.Dispose();
		package = null;
	}

	static readonly Dictionary<string, string> shaderOverrides = new()
	{
		["ui.vfx"] = "shaders/unlit.shader"
	};

	sealed class Asset : ResourceLoader<DotaMount>
	{
		const string Root = "mount://dota2/";

		protected override object Load() => Type switch
		{
			ResourceType.Texture => Texture.FromVtex( Host.package.Read( RelativePath + "_c" ) ),
			ResourceType.Material => Host.package.LoadMaterial( RelativePath, Root, "shaders/standard.shader", shaderOverrides ),
			ResourceType.Model => Host.package.LoadModel( RelativePath, Root ),
			_ => null
		};
	}
}
