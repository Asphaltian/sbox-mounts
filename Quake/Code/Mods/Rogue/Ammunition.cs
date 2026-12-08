namespace Quake.Mods.Rogue;

internal static class Ammunition
{
	internal static readonly Ammo[] Types =
	[
		new( "item_lava_spikes", "Lava nails", "lnail", 25, 200, "r_ammolava" ),
		new( "item_multi_rockets", "Multi-rockets", "mrock", 5, 100, "r_ammomulti" ),
		new( "item_plasma", "Plasma", "plas", 6, 100, "r_ammoplasma" )
	];
}
