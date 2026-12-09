namespace Quake;

partial class MapBuilder
{
	private void AddHipnoticKeyTrigger( GameObject go, BSP.File.ObjectEntry entity, int worldType )
	{
		go.NetworkMode = NetworkMode.Object;
		var gate = go.AddComponent<Mods.Hipnotic.KeyTrigger>();
		gate.Key = (entity.GetValue<int>( "spawnflags" ) & 1) != 0 ? KeyRing.KeyColor.Gold : KeyRing.KeyColor.Silver;
		(gate.Message, gate.LockedSound, gate.UnlockSound) = KeyFeedback( worldType, gate.Key );
		if ( entity.GetString( "message" ) is { Length: > 0 } message ) gate.Message = message;
		RegisterInput( entity.TargetName, gate, "Quake.Mods.Hipnotic.KeyTrigger.Activate", passUser: true );
		RegisterRemoval( entity.TargetName, gate );
		Wire( entity, action => gate.OnUnlock = action );
	}
}
