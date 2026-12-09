namespace Quake;

partial class MapBuilder
{
	private void AddCopperTimer( GameObject world, BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		var timer = go.AddComponent<Mods.Copper.TriggerTimer>();
		timer.Map = runes;
		timer.StartsOn = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
		float wait = entity.GetValue<float>( "wait" );
		timer.Interval = wait == 0 ? 1 : wait;
		timer.Variation = System.MathF.Max( 0, entity.GetValue<float>( "rand" ) );
		timer.Delay = entity.GetValue<float>( "delay" );
		int count = entity.GetValue<int>( "count" );
		timer.Limit = count == 0 ? -1 : count;
		timer.Cooperative = mode == MatchMode.Cooperative;
		timer.Message = entity.GetString( "message" );
		if ( timer.Message is not null && entity.GetString( "noise" ) is null )
			timer.MessageSound = Host.AssetPath( PakDir, "sound/misc/talk.wav", "vsnd" );
		Wire( entity, action => timer.Output = action, includeDelay: false );
		RegisterInput( entity.TargetName, timer, "Quake.Mods.Copper.TriggerTimer.Activate", true );
		RegisterRemoval( entity.TargetName, timer );
	}
}
