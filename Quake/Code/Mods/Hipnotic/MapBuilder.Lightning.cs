using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private void AddHipnoticLightning( BSP.File file, BSP.File.ObjectEntry entity, GameObject world )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = entity.Position, WorldRotation = entity.Rotation, NetworkMode = NetworkMode.Object };
		var trap = go.AddComponent<LightningTrap>();
		if ( entity.GetString( "target" ) is { Length: > 0 } name )
			trap.Endpoint = file.Entities.FirstOrDefault( e => e.TargetName == name && Difficulty.Includes( skill, e.GetValue<int>( "spawnflags" ) ) ).Position;
		int flags = entity.GetValue<int>( "spawnflags" );
		trap.RandomInterval = (flags & 1) != 0;
		trap.Sound = Host.AssetPath( PakDir, (flags & 2) != 0 ? "sound/weapons/lstart.wav" : "sound/weapons/lhit.wav", "vsnd" );
		if ( Host.AssetPath( PakDir, "progs/bolt2.mdl", "vmdl" ) is { } path ) trap.Bolt = Model.Load( path );
		float damage = entity.GetValue<float>( "dmg" ), duration = entity.GetValue<float>( "duration" ), wait = entity.GetValue<float>( "wait" );
		trap.Damage = damage == 0 ? 30 : damage;
		trap.Duration = duration == 0 ? 0.1f : duration;
		trap.Interval = wait == 0 ? 1 : wait;
		trap.StartOffset = entity.GetValue<float>( "nextthink" );
		trap.Automatic = entity.TypeName != "trap_lightning_triggered";
		trap.StartsOn = entity.TypeName == "trap_lightning" || entity.GetValue<int>( "state" ) != 0;
		RegisterInput( entity.TargetName, trap, entity.TypeName == "trap_lightning_switched"
			? "Quake.Mods.Hipnotic.LightningTrap.Toggle" : "Quake.Mods.Hipnotic.LightningTrap.Fire" );
		RegisterRemoval( entity.TargetName, trap );
	}
}
