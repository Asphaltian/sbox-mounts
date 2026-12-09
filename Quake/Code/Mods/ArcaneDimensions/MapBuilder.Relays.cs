namespace Quake;

partial class MapBuilder
{
	private void AddRepeatingRelay( GameObject go, BSP.File.ObjectEntry entity )
	{
		var relay = go.AddComponent<Mods.ArcaneDimensions.RepeatingRelay>();
		const string methods = "Quake.Mods.ArcaneDimensions.RepeatingRelay";
		relay.Locked = (entity.GetValue<int>( "spawnflags" ) & 32) != 0;
		relay.AutoStart = string.IsNullOrEmpty( entity.TargetName );
		relay.NextIsSecond = entity.GetValue<int>( "state" ) == 2;
		relay.EndState = System.Math.Clamp( entity.GetValue<int>( "endstate" ), 0, 2 );
		relay.FirstWait = System.MathF.Max( 0, entity.GetValue<float>( "wait" ) );
		float wait = entity.GetValue<float>( "wait2" );
		relay.SecondWait = wait > 0 ? wait : relay.FirstWait;
		float delay = System.MathF.Max( 0, entity.GetValue<float>( "delay" ) );
		float variation = entity.GetValue<float>( "cnt" );
		relay.FirstDelay = variation > 0 ? delay + Game.Random.Float( 0, variation ) : delay;
		float delay2 = entity.GetValue<float>( "delay2" );
		relay.SecondDelay = delay2 > 0 ? delay2 : relay.FirstDelay;
		string Sample( string key ) => entity.GetString( key ) is { Length: > 0 } file
			? Host.AssetPath( PakDir, $"sound/{file}", "vsnd" ) : null;
		relay.FirstSound = Sample( "noise1" );
		relay.SecondSound = Sample( "noise2" );
		float volume = entity.GetValue<float>( "volume" );
		relay.Volume = volume is > 0 and <= 1 ? volume : 1;
		string first = entity.GetString( "target" );
		Wire( first, null, 0, action => relay.First = action );
		Wire( entity.GetString( "target2" ) ?? first, null, 0, action => relay.Second = action );
		RegisterStateTarget( entity.TargetName, relay, methods );
		RegisterReset( entity.TargetName, relay, methods + ".ResetCycle" );
		RegisterInput( entity.TargetName, relay, methods + ".Activate" );
		RegisterRemoval( entity.TargetName, relay );
	}

	private void WireArcaneRelay( MapTrigger trigger, BSP.File.ObjectEntry entity )
	{
		int flags = entity.GetValue<int>( "spawnflags" );
		// A named relay can receive an explicit state command from elsewhere in the map.
		trigger.Locked = (flags & 32) != 0;
		RegisterStateTarget( entity.TargetName, trigger, "Quake.MapTrigger" );
		RegisterReset( entity.TargetName, trigger, "Quake.MapTrigger.ResetRelay" );
		string first = entity.GetString( "target" );
		string second = entity.GetString( "target2" );
		string kill = entity.GetString( "killtarget" );
		float delay = System.MathF.Max( 0, entity.GetValue<float>( "delay" ) );
		float variation = entity.GetValue<float>( "cnt" );
		if ( variation > 0 ) delay += Game.Random.Float( 0, variation );

		if ( (flags & 6) == 0 )
		{
			Wire( first, kill, delay, action => trigger.OnTriggered = action, extra: second is null ? null : [second] );
			return;
		}

		var choice = trigger.GameObject.AddComponent<Mods.ArcaneDimensions.RelayChoice>();
		choice.Random = (flags & 2) != 0;
		float chance = entity.GetValue<float>( "waitmin" );
		choice.FirstChance = chance is > 0 and < 1 ? chance : 0.5f;
		choice.StartWithSecond = entity.GetValue<int>( "state" ) == 2;
		RegisterReset( entity.TargetName, choice, "Quake.Mods.ArcaneDimensions.RelayChoice.ResetCycle" );
		Wire( first, kill, delay, action => choice.First = action );
		Wire( second ?? first, kill, delay, action => choice.Second = action );
		trigger.OnTriggered = new Doo { Body = [Invoke( choice, "Quake.Mods.ArcaneDimensions.RelayChoice.Activate", true )] };
	}
}
