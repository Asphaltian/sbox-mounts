using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private void AddHipnoticSound( BSP.File.ObjectEntry entity, GameObject world )
	{
		bool thunder = entity.TypeName == "random_thunder_triggered";
		var noise = thunder ? "ambience/thunder1.wav" : entity.GetString( "noise" );
		var sound = AddTriggeredSound( entity, world, noise );
		if ( !sound.IsValid() ) return;
		var volume = entity.GetValue<float>( "volume" );
		sound.Volume = volume == 0 ? 1 : volume;
		var speed = entity.GetValue<float>( "speed" );
		sound.Attenuation = speed == -1 ? 0 : speed == 0 ? 1 : speed;
		sound.Toggle = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
		sound.Replace = thunder || sound.Toggle || entity.GetValue<int>( "impulse" ) != 0;
	}
}
