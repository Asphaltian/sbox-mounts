namespace Quake;

partial class MapBuilder
{
	private void AddTeslaCoil( BSP.File.ObjectEntry entity, GameObject world )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
		var coil = go.AddComponent<Mods.Hipnotic.TeslaCoil>();
		coil.Triggered = entity.TypeName == "trap_gods_wrath";
		coil.StartsOn = entity.GetValue<int>( "state" ) != 0;
		coil.Monsters = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
		float Value( string key, float fallback ) { var n = entity.GetValue<float>( key ); return n == 0 ? fallback : n; }
		coil.Radius = Value( "distance", 600 );
		coil.Damage = Value( "dmg", 2 + 5 * (int)skill );
		coil.Duration = Value( "duration", -1 );
		coil.Wait = coil.Triggered ? 0 : Value( "wait", 2 );
		coil.SearchTime = Value( "delay", coil.Triggered ? 5 : -1 );
		coil.Limit = entity.GetValue<int>( "count" );
		coil.ChargeSound = Host.AssetPath( PakDir, "sound/misc/tesla.wav", "vsnd" );
		coil.FireSound = Host.AssetPath( PakDir, "sound/hipweap/mjolhit.wav", "vsnd" );
		if ( Host.AssetPath( PakDir, "progs/bolt2.mdl", "vmdl" ) is { } bolt ) coil.Bolt = Model.Load( bolt );
		RegisterInput( entity.TargetName, coil, "Quake.Mods.Hipnotic.TeslaCoil.Activate", passUser: coil.Triggered );
		RegisterRemoval( entity.TargetName, coil );
	}
}
