namespace Quake;

partial class MapBuilder
{
	private void AddRoguePlatform( GameObject go, BSP.File.ObjectEntry entity, BSP.Model model )
	{
		int flags = entity.GetValue<int>( "spawnflags" );
		var bounds = new BBox( entity.Position + model.Mins, entity.Position + model.Maxs ).Grow( 1 );
		float travel = entity.GetValue<float>( "height" );
		float height = travel == 0 ? bounds.Size.z - 8 : System.MathF.Abs( travel );
		if ( height <= 0 ) return;
		if ( (flags & 4) != 0 )
		{
			AddElevator( go, entity, height, (flags & 8) != 0 );
			return;
		}
		if ( (flags & 18) == 0 ) return;

		var lift = CreatePlatform( go, entity, Vector3.Up * height, travel > 0 );
		if ( (flags & 2) != 0 )
		{
			RegisterInput( entity.TargetName, lift, "Sandbox.Mapping.Door.Toggle", passUser: true );
			return;
		}
		var field = CreatePlatformField( bounds, height );
		var control = field.GameObject.AddComponent<Mods.Rogue.Platform>();
		control.Lift = lift;
		control.Field = field;
		control.ReturnDelay = entity.GetValue<float>( "delay" );
		if ( control.ReturnDelay == 0 ) control.ReturnDelay = 3;
		control.AwaitActivation = !string.IsNullOrEmpty( entity.TargetName );
		RegisterInput( entity.TargetName, control, "Quake.Mods.Rogue.Platform.Activate" );
	}
}
