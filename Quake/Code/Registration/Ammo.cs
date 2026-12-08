namespace Quake;

internal sealed record Ammo( string Entity, string Title, string Box, int Small, int Capacity, string Icon )
{
	internal static readonly Ammo[] Types =
	[
		new( "item_shells", "Shells", "shell", 20, 100, "sb_shells" ),
		new( "item_spikes", "Nails", "nail", 25, 200, "sb_nails" ),
		new( "item_rockets", "Rockets", "rock", 5, 100, "sb_rocket" ),
		new( "item_cells", "Cells", "batt", 6, 100, "sb_cells" )
	];

	internal static readonly Ammo[] All = [.. Types, .. Mods.Rogue.Ammunition.Types];

	internal string Pool => $"ammo/{Box}.ammo";
	internal string Model( bool large ) => $"maps/b_{Box}{(large ? 1 : 0)}.bsp";
	internal string Prefab( bool large ) => $"items/{Box}{(large ? 1 : 0)}.prefab";

	internal void Register( MountContext context, string game, bool large )
	{
		var model = Model( large );
		int amount = Small * (large ? 2 : 1);
		var pickup = new AmmoPrefab( this, game, model, amount, $"{Title} ({amount})" );
		pickup.Tags.Add( "entity" );
		context.Add( ResourceType.PrefabFile, $"{game}/{Prefab( large )}", pickup );
	}
}

internal sealed class AmmoPool( Ammo ammo, string game ) : ResourceLoader<GameMount>
{
	protected override object Load() => new BaseAmmoResource
	{
		Title = ammo.Title,
		MaxReserve = ammo.Capacity,
		Icon = Host.HudPicture( game, ammo.Icon )
	};
}
