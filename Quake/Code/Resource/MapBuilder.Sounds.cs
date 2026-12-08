namespace Quake;

partial class MapBuilder
{
	private static readonly Dictionary<string, (string Path, float Volume)> AmbientSounds = new()
	{
		["light_fluoro"] = ("sound/ambience/fl_hum1.wav", 0.5f),
		["light_fluorospark"] = ("sound/ambience/buzz1.wav", 0.5f),
		["ambient_drone"] = ("sound/ambience/drone6.wav", 0.5f),
		["ambient_drip"] = ("sound/ambience/drip1.wav", 0.5f),
		["ambient_comp_hum"] = ("sound/ambience/comp1.wav", 1.0f),
		["ambient_flouro_buzz"] = ("sound/ambience/buzz1.wav", 1.0f),
		["ambient_light_buzz"] = ("sound/ambience/fl_hum1.wav", 0.5f),
		["ambient_suck_wind"] = ("sound/ambience/suck1.wav", 1.0f),
		["ambient_swamp1"] = ("sound/ambience/swamp1.wav", 0.5f),
		["ambient_swamp2"] = ("sound/ambience/swamp2.wav", 0.5f),
		["ambient_thunder"] = ("sound/ambience/thunder1.wav", 0.5f),
	};

	private void SpawnAmbientSound( Quake.BSP.File.ObjectEntry entity, string wavPath, float volume )
	{
		var go = new GameObject( true, entity.TypeName );
		go.WorldPosition = entity.Position;

		AddAmbientSound( go, wavPath, volume );
	}

	private void AddAmbientSound( GameObject go, string wavPath, float volume )
	{
		if ( Host.AssetPath( PakDir, wavPath, "vsnd" ) is not { } path
			|| GameResource.Load<SoundEvent>( $"{path}/ambient.sound" ) is not { } soundEvent ) return;
		var component = go.AddComponent<SoundPointComponent>();
		component.SoundEvent = soundEvent;
		component.SoundOverride = volume != 1;
		component.Volume = volume;
		component.PlayOnStart = true;
		component.Repeat = false;
	}

	private SoundEvent BuildSoundEvent( string wavPath ) => Host.SoundEvent( PakDir, wavPath );
}
