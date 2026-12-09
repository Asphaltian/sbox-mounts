namespace Quake.Mods.Rogue;

internal static class Ammunition
{
	internal static readonly Ammo LavaNails = new( "item_lava_spikes", "Lava nails", "lnail", 25, 200, "r_ammolava" );
	internal static readonly Ammo MultiRockets = new( "item_multi_rockets", "Multi-rockets", "mrock", 5, 100, "r_ammomulti" );
	internal static readonly Ammo Plasma = new( "item_plasma", "Plasma", "plas", 6, 100, "r_ammoplasma" );
	internal static readonly Ammo[] Types =
	[
		LavaNails,
		MultiRockets,
		Plasma
	];
}
