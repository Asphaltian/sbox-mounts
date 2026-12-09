namespace Quake;

internal sealed record Gun( string Name, string Title, string View, string World, string Ammo, int Rounds, float Delay, string Sound, string Icon, Vector3 Grip )
{
	internal static readonly Gun Shotgun = new( "shotgun", "Shotgun", "v_shot", "g_shot", "shell", 25, 0.5f, "weapons/guncock", "shotgun", new( -18, 0, 28 ) );
	internal static readonly Gun Double = new( "supershotgun", "Double-barreled Shotgun", "v_shot2", "g_shot", "shell", 5, 0.7f, "weapons/shotgn2", "sshotgun", new( -18, 0, 28 ) );
	internal static readonly Gun Nail = new( "nailgun", "Nailgun", "v_nail", "g_nail", "nail", 30, 0.1f, "weapons/rocket1i", "nailgun", new( -8, 0, 27 ) );
	internal static readonly Gun SuperNail = new( "supernailgun", "Super Nailgun", "v_nail2", "g_nail2", "nail", 30, 0.1f, "weapons/spike2", "snailgun", new( -12, 0, 27 ) );
	internal static readonly Gun Axe = new( "axe", "Axe", "v_axe", "backpack", null, 0, 0.5f, "weapons/ax1", null, new( 13.8f, -7.5f, 6.5f ) );
	internal static readonly Gun Lightning = new( "lightning", "Thunderbolt", "v_light", "g_light", "batt", 15, 0.1f, "weapons/lstart", "lightng", new( -12, 0, 27 ) );
	internal static readonly Gun Grenade = new( "grenadelauncher", "Grenade Launcher", "v_rock", "g_rock", "rock", 5, 0.6f, "weapons/grenade", "rlaunch", new( -8, 0, 26 ) );
	internal static readonly Gun Rocket = new( "rocketlauncher", "Rocket Launcher", "v_rock2", "g_rock2", "rock", 5, 0.8f, "weapons/sgun1", "srlaunch", new( -12, 0, 27 ) );
	internal static readonly Gun Laser = new( "laser_gun", "Laser Cannon", "v_laserg", "g_laserg", "batt", 30, 0.1f, "hipweap/laserg", "laser", new( -10, 0, 24 ) );
	internal static readonly Gun[] Types = [Axe, Shotgun, Double, Nail, SuperNail, Grenade, Rocket, Lightning, Laser];
	internal string AttackSample => $"sound/{Sound}.wav";
	internal bool HasLocalAssets( Dictionary<string, GameFiles.Entry> files ) =>
		files.ContainsKey( ViewModel ) || files.ContainsKey( WorldModel ) || files.ContainsKey( AttackSample )
		|| (Icon is not null && files.ContainsKey( $"wad/inv2_{Icon}.lmp" ));

	internal string Item => $"weapons/{Name}.prefab";
	internal string ViewModel => $"progs/{View}.mdl";
	internal string WorldModel => $"progs/{World}.mdl";
}
