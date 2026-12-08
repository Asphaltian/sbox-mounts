namespace Quake.Mods.Rogue;

internal static class Scenery
{
	internal static bool TrySpawn( GameMount mount, string game, BSP.File.ObjectEntry entity )
	{
		var file = entity.TypeName switch
		{
			"light_candle" => "progs/candle.mdl",
			"light_lantern" => "progs/lantern.mdl",
			_ => null
		};
		if ( file is null || mount.AssetPath( game, file, "vmdl" ) is not { } path ) return false;
		if ( Model.Load( path ) is { IsError: false } model )
		{
			var go = new GameObject( true, entity.TypeName ) { WorldTransform = entity.Transform };
			go.AddComponent<ModelRenderer>().Model = model;
		}
		return true;
	}
}
