using Button = Sandbox.Mapping.Button;
using Door = Sandbox.Mapping.Door;

namespace Quake;

partial class MapBuilder
{
	private void AddDoorRelay( BSP.File.ObjectEntry entity, GameObject world )
	{
		var target = entity.GetString( "target" );
		if ( string.IsNullOrEmpty( target ) ) return;
		var relay = new GameObject( world, true, entity.TargetName ?? entity.TypeName ).AddComponent<MapTrigger>();
		RegisterInput( entity.TargetName, relay, "Quake.MapTrigger.Activate", passUser: true );
		RegisterRemoval( entity.TargetName, relay );

		int flags = entity.GetValue<int>( "spawnflags" ) & 3;
		wiring.Add( () =>
		{
			if ( !inputs.TryGetValue( target, out var targets ) ) return;
			var blocks = new List<Doo.Block>();
			foreach ( var (component, _, _) in targets )
			{
				var method = (component, flags) switch
				{
					(Door, 0) => "Sandbox.Mapping.Door.Toggle",
					(Door, 1) => "Sandbox.Mapping.Door.Open",
					(Door, 2) => "Sandbox.Mapping.Door.Close",
					(Button, 0) => "Sandbox.Mapping.Button.Toggle",
					(Button, 1) => "Sandbox.Mapping.Button.TurnOn",
					(Button, 2) => "Sandbox.Mapping.Button.TurnOff",
					_ => null
				};
				if ( method is not null ) blocks.Add( Invoke( component, method, passUser: flags != 2 ) );
			}
			if ( blocks.Count > 0 ) relay.OnTriggered = new Doo { Body = blocks };
		} );
	}
}
