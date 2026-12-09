using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private void AddHipnoticSound( BSP.File.ObjectEntry entity, GameObject world )
	{
		if ( entity.GetString( "noise" ) is not { Length: > 0 } noise ||
			Host.AssetPath( PakDir, $"sound/{noise}", "vsnd" ) is not { } path ||
			GameResource.Load<SoundEvent>( $"{path}/ambient.sound" ) is not { } sample ) return;

		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
		var sound = go.AddComponent<TriggeredSound>();
		sound.Sample = sample;
		var volume = entity.GetValue<float>( "volume" );
		sound.Volume = volume == 0 ? 1 : volume;
		var speed = entity.GetValue<float>( "speed" );
		sound.Attenuation = speed == 0 ? 1 : speed;
		sound.Toggle = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
		sound.Replace = sound.Toggle || entity.GetValue<int>( "impulse" ) != 0;
		RegisterInput( entity.TargetName, sound, "Quake.Mods.Hipnotic.TriggeredSound.Activate" );
		RegisterRemoval( entity.TargetName, sound );
	}
}
