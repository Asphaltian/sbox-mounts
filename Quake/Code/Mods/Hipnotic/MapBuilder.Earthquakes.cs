namespace Quake;

partial class MapBuilder
{
	private Mods.Hipnotic.Earthquake shaking;

	private void AddHipnoticEarthquake( BSP.File.ObjectEntry entity, GameObject world )
	{
		if ( !shaking.IsValid() )
		{
			var controller = new GameObject( world, true, "Earthquake" ) { NetworkMode = NetworkMode.Object };
			shaking = controller.AddComponent<Mods.Hipnotic.Earthquake>();
			shaking.Rumble = Host.AssetPath( PakDir, "sound/misc/quake.wav", "vsnd" );
			shaking.EndSound = Host.AssetPath( PakDir, "sound/misc/quakeend.wav", "vsnd" );
		}
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		var trigger = go.AddComponent<Mods.Hipnotic.EarthquakeTrigger>();
		trigger.Controller = shaking;
		float duration = entity.GetValue<float>( "dmg" );
		trigger.Duration = duration == 0 ? 0.8f : duration;
		RegisterInput( entity.TargetName, trigger, "Quake.Mods.Hipnotic.EarthquakeTrigger.Activate" );
		RegisterRemoval( entity.TargetName, trigger );
	}
}
