using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private void AddHipnoticCounter( BSP.File.ObjectEntry entity, GameObject world )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldTransform = entity.Transform };
		int count = (int)System.MathF.Floor( entity.GetValue<float>( "count" ) );
		if ( entity.TypeName == "func_oncount" )
		{
			var relay = go.AddComponent<OnCount>();
			relay.Count = System.Math.Max( count, 1 );
			RegisterInput( entity.TargetName, relay, "Quake.Mods.Hipnotic.OnCount.Activate", passUser: true );
			RegisterRemoval( entity.TargetName, relay );
			Wire( entity, action => relay.OnMatch = action );
			return;
		}
		var counter = go.AddComponent<Counter>();
		counter.Limit = count > 0 ? count : 10;
		float wait = entity.GetValue<float>( "wait" );
		counter.Interval = wait == 0 ? 1 : wait;
		counter.StartDelay = entity.GetValue<float>( "delay" );
		counter.Behavior = (Counter.Options)(entity.GetValue<int>( "spawnflags" ) & 127);
		RegisterInput( entity.TargetName, counter, "Quake.Mods.Hipnotic.Counter.Activate" );
		RegisterRemoval( entity.TargetName, counter );
		Wire( entity, action => counter.OnCount = action );
	}
}
