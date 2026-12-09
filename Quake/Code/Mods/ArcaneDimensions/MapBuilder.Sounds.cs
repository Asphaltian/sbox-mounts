namespace Quake;

partial class MapBuilder
{
	private void AddCustomSound( BSP.File.ObjectEntry entity, GameObject world )
	{
		string Sample( string key ) => entity.GetString( key ) is { Length: > 0 } file
			? Host.AssetPath( PakDir, $"sound/{file}", "vsnd" ) : null;
		if ( Sample( "noise" ) is not { } primary ) return;

		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
		var sound = go.AddComponent<Mods.ArcaneDimensions.AmbientSound>();
		sound.Primary = primary;
		sound.Alternate = Sample( "noise2" );
		sound.StopSample = Sample( "noise1" );
		float volume = entity.GetValue<float>( "volume" );
		sound.Volume = volume is > 0 and <= 1 ? volume : 1;
		float speed = entity.GetValue<float>( "speed" );
		sound.Attenuation = speed switch { < 0 => 0, 2 or 3 => speed, 4 => 3.99f, _ => 1 };
		float delay = entity.GetValue<float>( "delay" );
		sound.Interval = delay > 0 ? delay : 2;
		float wait = entity.GetValue<float>( "wait" );
		sound.Variation = wait == 0 ? 20 : System.MathF.Max( 0, wait );
		float first = entity.GetValue<float>( "waitmin" );
		sound.StartDelay = first == 0 ? 4 : first;
		int flags = entity.GetValue<int>( "spawnflags" );
		sound.StartsOff = (flags & 64) != 0;
		sound.PlayOnce = (flags & 2) != 0;
		sound.Retrigger = (flags & 4) != 0;
		sound.FinishOnStop = entity.GetValue<float>( "waitmin2" ) != 0;
		RegisterStateTarget( entity.TargetName, sound, "Quake.Mods.ArcaneDimensions.AmbientSound" );
		RegisterInput( entity.TargetName, sound, "Quake.Mods.ArcaneDimensions.AmbientSound.Activate" );
		RegisterRemoval( entity.TargetName, sound );
		Wire( entity.GetString( "target" ), null, 0, action => sound.OnPlay = action );
	}
}
