namespace Quake;

partial class MapBuilder
{
	private readonly Dictionary<string, List<(Component Target, string Methods)>> stateTargets = new( System.StringComparer.Ordinal );

	private readonly Dictionary<string, List<SwitchableWall>> frameTargets = new( System.StringComparer.Ordinal );
	private readonly Dictionary<string, List<(Component Target, string Method)>> resetTargets = new( System.StringComparer.Ordinal );
	private readonly HashSet<string> resetNames = new( System.StringComparer.Ordinal );

	private void AddDoorReset( BSP.File.ObjectEntry entity, Sandbox.Mapping.Door door )
	{
		var reset = door.GameObject.AddComponent<Mods.ArcaneDimensions.DoorReset>();
		reset.Door = door;
		reset.RestPosition = door.LocalPosition;
		const string methods = "Quake.Mods.ArcaneDimensions.DoorReset";
		RegisterReset( entity.TargetName, reset, methods + ".Activate" );
		wiring.Add( () =>
		{
			reset.RequiresKey = door.IsLocked;
			door.OnOpen ??= new Doo();
			door.OnOpen.Body.Insert( 0, Invoke( reset, methods + ".RestoreMotion" ) );
		} );
	}

	private void RegisterReset( string name, Component target, string method )
	{
		if ( string.IsNullOrEmpty( name ) ) return;
		if ( !resetTargets.TryGetValue( name, out var targets ) ) resetTargets[name] = targets = [];
		targets.Add( (target, method) );
	}

	private Mods.ArcaneDimensions.EntitySwitch AddEntitySwitch( BSP.File.ObjectEntry entity, bool on, bool toggleOnUse, params Component[] controls )
	{
		foreach ( var component in controls ) component.Enabled = on;
		if ( string.IsNullOrEmpty( entity.TargetName ) ) return null;

		var go = controls[0].GameObject;
		go.NetworkMode = NetworkMode.Object;
		var state = go.AddComponent<Mods.ArcaneDimensions.EntitySwitch>();
		state.Controls = controls;
		state.IsOn = on;
		RegisterStateTarget( entity.TargetName, state, "Quake.Mods.ArcaneDimensions.EntitySwitch" );
		if ( toggleOnUse ) RegisterInput( entity.TargetName, state, "Quake.Mods.ArcaneDimensions.EntitySwitch.Toggle" );
		return state;
	}

	private void RegisterStateTarget( string name, Component target, string methods )
	{
		if ( string.IsNullOrEmpty( name ) ) return;
		if ( !stateTargets.TryGetValue( name, out var targets ) ) stateTargets[name] = targets = [];
		targets.Add( (target, methods) );
	}

	private void AddStateRelay( GameObject world, BSP.File.ObjectEntry entity )
	{
		var relay = new GameObject( world, true, entity.TargetName ?? entity.TypeName ).AddComponent<MapTrigger>();
		relay.Wait = entity.GetValue<float>( "wait" );
		RegisterRemoval( entity.TargetName, relay );
		RegisterInput( entity.TargetName, relay, "Quake.MapTrigger.Activate", passUser: true );
		wiring.Add( () =>
		{
			var blocks = new List<Doo.Block>();
			var method = entity.TypeName == "trigger_entitystate_on"
				? ".TurnOn" : ".TurnOff";
			void Add( string name )
			{
				if ( name is null ) return;
				if ( entity.TypeName == "trigger_entitystate_reset" )
				{
					if ( resetTargets.TryGetValue( name, out var resets ) )
						foreach ( var reset in resets ) blocks.Add( Invoke( reset.Target, reset.Method ) );
					return;
				}
				if ( entity.TypeName == "trigger_entitystate_aframe" )
				{
					if ( !frameTargets.TryGetValue( name, out var frames ) ) return;
					string frameMethod = entity.GetValue<float>( "state" ) == 0 ? "Quake.SwitchableWall.SetNormal" : "Quake.SwitchableWall.SetAlternate";
					foreach ( var frame in frames ) blocks.Add( Invoke( frame, frameMethod ) );
					return;
				}
				if ( !stateTargets.TryGetValue( name, out var targets ) ) return;
				foreach ( var state in targets ) blocks.Add( Invoke( state.Target, state.Methods + method ) );
			}
			Add( entity.GetString( "target" ) );
			Add( entity.GetString( "target2" ) );
			if ( blocks.Count == 0 ) return;
			float delay = entity.GetValue<float>( "delay" );
			if ( delay > 0 ) blocks.Insert( 0, new Doo.DelayBlock { Seconds = new Doo.LiteralExpression { LiteralValue = delay } } );
			relay.OnTriggered = new Doo { Body = blocks };
		} );
	}

}
