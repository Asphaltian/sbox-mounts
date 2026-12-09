namespace Quake;

partial class MapBuilder
{
	private void AddCopperCounter( GameObject world, BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		var counter = go.AddComponent<Mods.Copper.TriggerCounter>();
		counter.Map = runes;
		counter.Cooperative = mode == MatchMode.Cooperative;
		int flags = entity.GetValue<int>( "spawnflags" );
		counter.Silent = (flags & 1) != 0;
		counter.EagerReset = (flags & 4) != 0;
		int count = entity.GetValue<int>( "count" );
		counter.Required = count == 0 ? 2 : count;
		counter.Wait = entity.GetValue<float>( "wait" );
		if ( counter.Wait == 0 ) counter.Wait = (flags & 6) != 0 ? 1 : -1;
		counter.Message = entity.GetString( "message" ) ?? (counter.Silent ? null : "Sequence completed!");
		counter.Talk = Host.AssetPath( PakDir, "sound/misc/talk.wav", "vsnd" );
		counter.UseTalkOnCompletion = string.IsNullOrEmpty( entity.GetString( "noise" ) );
		Wire( entity, output => counter.Output = output );
		RegisterInput( entity.TargetName, counter, "Quake.Mods.Copper.TriggerCounter.Activate", true );
		RegisterRemoval( entity.TargetName, counter );
	}

	private void AddCopperPlayerCount( GameObject world, BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		var selector = go.AddComponent<Mods.Copper.PlayerCountTarget>();
		selector.Map = runes;
		selector.Multiplayer = mode != MatchMode.Campaign;
		int flags = entity.GetValue<int>( "spawnflags" );
		selector.Cumulative = (flags & 1) != 0;
		selector.PlayersPerTarget = (flags & 2) != 0 ? 2 : 1;
		selector.Delay = entity.GetValue<float>( "delay" );
		selector.Outputs = new Doo[CopperTargetKeys.Length];
		for ( int i = 0; i < CopperTargetKeys.Length; i++ )
		{
			int index = i;
			Wire( entity.GetString( CopperTargetKeys[i] ), null, 0, output => selector.Outputs[index] = output );
		}
		Wire( null, entity.GetString( "killtarget" ), 0, output => selector.RemoveTargets = output );
		RegisterInput( entity.TargetName, selector, "Quake.Mods.Copper.PlayerCountTarget.Activate", true );
		RegisterRemoval( entity.TargetName, selector );
	}
}
