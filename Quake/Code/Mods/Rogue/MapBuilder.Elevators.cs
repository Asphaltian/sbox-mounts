using Quake.Mods.Rogue;
using Sandbox.Mapping;

namespace Quake;

partial class MapBuilder
{
	private readonly Dictionary<string, List<Elevator>> elevators = [];

	private void AddElevator( GameObject go, BSP.File.ObjectEntry entity, float spacing, bool startAtTop )
	{
		int floors = entity.GetValue<int>( "cnt" );
		if ( floors < 2 || string.IsNullOrEmpty( entity.TargetName ) ) return;
		go.NetworkMode = NetworkMode.Object;
		var bottom = startAtTop ? go.WorldPosition - Vector3.Up * spacing * (floors - 1) : go.WorldPosition;
		var car = go.AddComponent<Train>();
		car.Resumable = true;
		car.Route = Enumerable.Range( 0, floors ).Select( i => new Train.Stop( bottom + Vector3.Up * spacing * i, -1 ) ).ToArray();
		car.Speed = entity.GetValue<float>( "speed" );
		if ( car.Speed <= 0 ) car.Speed = 150;
		int sound = entity.GetValue<int>( "sounds" );
		if ( sound is 0 or 1 or 2 )
		{
			var prefix = sound == 1 ? "plat" : "medplat";
			car.MoveSound = BuildSoundEvent( $"sound/plats/{prefix}1.wav" );
			car.StopSound = BuildSoundEvent( $"sound/plats/{prefix}2.wav" );
		}
		var elevator = go.AddComponent<Elevator>();
		elevator.Car = car;
		if ( !elevators.TryGetValue( entity.TargetName, out var group ) ) elevators[entity.TargetName] = group = [];
		group.Add( elevator );
	}

	private void WireElevatorButton( Button button, BSP.File.ObjectEntry entity, float height )
	{
		if ( entity.GetString( "target" ) is not { Length: > 0 } target ) return;
		int direction = (entity.GetValue<int>( "spawnflags" ) & 1) == 0 ? 1 : -1;
		wiring.Add( () =>
		{
			if ( !elevators.TryGetValue( target, out var group ) ) return;
			button.OnTurnedOn ??= new Doo();
			foreach ( var elevator in group )
			{
				var route = elevator.Car.Route;
				int landing = (int)System.MathF.Floor( (height - route[0].Position.z) / (route[1].Position.z - route[0].Position.z) );
				var call = Invoke( elevator, "Quake.Mods.Rogue.Elevator.Call" );
				call.Arguments = [new Doo.LiteralExpression { LiteralValue = landing }, new Doo.LiteralExpression { LiteralValue = direction }];
				button.OnTurnedOn.Body.Add( call );
			}
		} );
	}
}
