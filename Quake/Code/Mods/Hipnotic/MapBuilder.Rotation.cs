using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private readonly List<(string Name, GameObject Part, bool Wall)> rotatingParts = [];

	private void AddHipnoticRotator( BSP.File.ObjectEntry entity, GameObject world )
	{
		if ( entity.GetString( "target" ) is not { Length: > 0 } target ) return;
		var pivot = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
		RotatingBrush controller;
		if ( entity.TypeName == "func_rotate_door" )
		{
			var door = pivot.AddComponent<RotatingDoor>();
			door.OpenAngles = entity.GetValue<Angles>( "angles", new Angles( 0, entity.Angle, 0 ) );
			float seconds = entity.GetValue<float>( "speed" );
			door.Duration = seconds > 0 ? seconds : 2;
			door.StayOpen = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
			var sounds = entity.GetValue<int>( "sounds" ) switch
			{
				0 or 1 => ("winch2", "drclos4"),
				2 => ("airdoor1", "airdoor2"),
				3 => ("basesec1", "basesec2"),
				_ => (null, null)
			};
			if ( sounds.Item1 is not null )
			{
				door.MoveSound = BuildSoundEvent( $"sound/doors/{sounds.Item1}.wav" );
				door.StopSound = BuildSoundEvent( $"sound/doors/{sounds.Item2}.wav" );
			}
			RegisterInput( entity.TargetName, door, "Quake.Mods.Hipnotic.RotatingDoor.Activate" );
			controller = door;
		}
		else
		{
			var motor = pivot.AddComponent<Rotator>();
			motor.DegreesPerSecond = entity.GetValue<Angles>( "rotate" );
			motor.RampSeconds = entity.GetValue<float>( "speed" );
			int flags = entity.GetValue<int>( "spawnflags" );
			motor.StartOn = (flags & 2) != 0;
			motor.CanStop = (flags & 1) != 0;
			RegisterInput( entity.TargetName, motor, "Quake.Mods.Hipnotic.Rotator.Activate" );
			controller = motor;
		}
		float damage = entity.GetValue<float>( "dmg" );
		controller.ContactDamage = controller is RotatingDoor && damage == 0 ? 2 : System.Math.Max( damage, 0 );
		RegisterRemoval( entity.TargetName, controller );
		wiring.Add( () =>
		{
			foreach ( var (name, part, wall) in rotatingParts )
			{
				if ( name != target || !part.IsValid() ) continue;
				if ( wall )
				{
					part.NetworkMode = NetworkMode.Object;
					controller.Walls.Add( part );
					if ( part.GetComponent<WallContact>() is { } contact ) contact.Controller = controller;
				}
				else part.SetParent( pivot, true );
			}
		} );
	}
}
