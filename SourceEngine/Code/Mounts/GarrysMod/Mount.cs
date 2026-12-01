using System;

namespace Source1.GarrysMod;

public sealed partial class Mount : SourceGameMount
{
	protected internal override string FallbackCubemap => "materials/engine/defaultcubemap.vtf";
	protected override string ContentDirectory => "garrysmod";
	protected override string WeaponScriptPrefix => "scripts/weapons/";
	public override string Ident => "gmod";
	public override string Title => "Garry's Mod";
	public override long AppId => SteamId;

	public override Source1.GameRules GameRules { get; } = new GameRules();
	protected internal override BaseAmmoResource CreateAmmoResource() => new Ammo();

	private protected override (string Title, int? Capacity) AmmoDefaults( string ammo ) => (Hl2.Mount.AmmoTitle( ammo ), null);

	internal const long SteamId = 4000;

	private const string WorkshopCache = "garrysmod/cache/workshop/";

	private protected override IEnumerable<ContentSource> FindContent( InitializeContext context )
	{
		if ( context.GetFileSystem( SteamId ) is not { } game ) return null;

		// Cache entries can outlive the Workshop install. Add them only for matching installed legacy items.
		var gameContent = ScanContent( game ).Where( source => !source.Path.StartsWith( WorkshopCache, StringComparison.OrdinalIgnoreCase ) );
		return gameContent.Concat( WorkshopContent( game, context.GetInstalledWorkshopItems() ) );
	}

	static IEnumerable<ContentSource> WorkshopContent( BaseFileSystem game, IReadOnlyDictionary<ulong, BaseFileSystem> items )
	{
		foreach ( var (id, files) in items.OrderBy( item => item.Key ) )
		{
			var packages = files.FindFile( "", "*.gma" ).Order( StringComparer.OrdinalIgnoreCase ).ToArray();
			foreach ( var package in packages )
				yield return new( files, package, true );

			// GMod unpacks legacy Workshop downloads into a seekable GMA named after the published file ID.
			var cached = $"{WorkshopCache}{id}.gma";
			if ( packages.Length == 0 && game.FileExists( cached ) && files.FindFile( "", "*_legacy.bin" ).Any() )
				yield return new( game, cached, true );
		}
	}

	// Garry's Mod's copy of the archives in a standalone game's shared hl2 folder.
	internal static IEnumerable<ContentSource> SharedArchives( BaseFileSystem garrysMod ) =>
		garrysMod.FindFile( "sourceengine", "hl2_*_dir.vpk" )
			.Order( StringComparer.OrdinalIgnoreCase ).Select( name => new ContentSource( garrysMod, $"sourceengine/{name}", true ) );

	// Added after every other source, so standalone files win on path conflicts, except the ones it replaces.
	internal static ContentSource? Archive( BaseFileSystem garrysMod, Func<string, bool> include, Func<string, bool> replaces = null )
	{
		const string path = "garrysmod/garrysmod_dir.vpk";
		return garrysMod is not null && garrysMod.FileExists( path ) ? new ContentSource( garrysMod, path, true, Include: include, Replaces: replaces ) : null;
	}
}
