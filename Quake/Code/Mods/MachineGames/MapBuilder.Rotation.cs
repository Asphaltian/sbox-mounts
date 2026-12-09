namespace Quake;

partial class MapBuilder
{
	private void AddContinuousRotator( BSP.File.ObjectEntry entity, GameObject pivot, Model model, Vector3 center )
	{
		var origin = entity.GetValue<Vector3>( "pos2" );
		pivot.WorldPosition = origin == Vector3.Zero ? entity.Position : origin;
		pivot.NetworkMode = NetworkMode.Object;
		var mesh = new GameObject( pivot, true, "Brush" ) { LocalPosition = center };
		mesh.AddComponent<ModelRenderer>().Model = model;
		int flags = entity.GetValue<int>( "spawnflags" );
		if ( (flags & 4) != 0 )
		{
			mesh.Tags.Add( "world" );
			mesh.AddComponent<ModelCollider>().Model = model;
		}

		var motor = pivot.AddComponent<Mods.Hipnotic.Rotator>();
		var velocity = entity.GetValue<Angles>( "avelocity" );
		motor.DegreesPerSecond = velocity == default ? new Angles( 0, 30, 0 ) : velocity;
		motor.RampSeconds = entity.GetValue<float>( "delay" );
		motor.StartOn = (flags & 1) == 0;
		motor.CanStop = true;
		RegisterInput( entity.TargetName, motor, "Quake.Mods.Hipnotic.Rotator.Activate" );
		RegisterRemoval( entity.TargetName, motor );
	}
}
