namespace Quake;

partial class MapBuilder
{
	private static float CopperAttenuation( BSP.File.ObjectEntry entity ) => entity.GetValue<float>( "distance" ) switch
	{
		0 => 3, 1 => 2, 2 => 1, 3 => 0, var distance => distance
	};

	private void AddCopperAmbience( BSP.File.ObjectEntry entity, string path, float defaultVolume )
	{
		float volume = entity.GetValue<float>( "volume" );
		if ( volume == 0 ) volume = entity.TypeName switch
		{
			"ambient_drone" => 0.55f, "ambient_drip" or "ambient_swamp1" => 0.75f,
			"ambient_light_buzz" => 0.85f, _ => defaultVolume
		};
		float attenuation = CopperAttenuation( entity );
		SpawnAmbientSound( entity, path, volume, attenuation == 0 ? -1 : attenuation );
	}

	private void AddCopperSound( GameObject world, BSP.File.ObjectEntry entity )
	{
		if ( string.IsNullOrEmpty( entity.TargetName ) ) return;
		var go = new GameObject( world, true, entity.TargetName ) { WorldPosition = entity.Position };
		var sound = go.AddComponent<Mods.Copper.SoundTarget>();
		var samples = new List<string>();
		for ( int i = 0; i <= 4; i++ )
		{
			var file = entity.GetString( i == 0 ? "noise" : $"noise{i}" );
			if ( string.IsNullOrEmpty( file ) && i > 0 ) break;
			samples.Add( string.IsNullOrEmpty( file ) ? null : Host.AssetPath( PakDir, $"sound/{file}", "vsnd" ) );
		}
		sound.Samples = samples.ToArray();
		float volume = entity.GetValue<float>( "volume" );
		sound.Volume = volume == 0 ? 1 : volume;
		sound.Attenuation = CopperAttenuation( entity );
		sound.Delay = entity.GetValue<float>( "delay" );
		sound.Count = entity.GetValue<int>( "count" );
		sound.Cooperative = mode == MatchMode.Cooperative;
		int flags = entity.GetValue<int>( "spawnflags" );
		sound.Shuffle = (flags & 1) != 0;
		sound.OnPlayer = (flags & 2) != 0;
		RegisterInput( entity.TargetName, sound, "Quake.Mods.Copper.SoundTarget.Activate", true );
		RegisterRemoval( entity.TargetName, sound );
	}
}
