using Sandbox.Mounting;

namespace Dota2;

public sealed class DotaMount : Source2BaseMount
{
	public override string Ident => "dota2";
	public override string Title => "Dota 2";
	public override long? SteamAppId => 570;
	protected override string PackagePath => "game/dota/pak01_dir.vpk";

	protected override string ResolveShader( string shader ) => shader switch
	{
		"hero.vfx" => "shaders/dota/hero.shader",
		"ui.vfx" => "shaders/unlit.shader",
		_ => "shaders/standard.shader"
	};
}
