namespace Quake;

partial class MapBuilder
{
	private static void AddDynamicLight( BSP.File file, BSP.File.ObjectEntry entity, GameObject world )
	{
		float radius = entity.GetValue<float>( "_shadowlightradius" );
		if ( radius <= 0 || entity.GetValue<int>( "_shadowlight" ) == 0 ) return;

		var go = new GameObject( world, true, "Dynamic light" ) { WorldTransform = entity.Transform };
		float cone = entity.GetValue<float>( "_shadowlightconeangle" );
		Light light;
		if ( cone > 0 && cone < 180 )
		{
			if ( entity.GetString( "target" ) is { Length: > 0 } name )
			{
				var target = file.Entities.FirstOrDefault( e => e.TargetName == name );
				var direction = target.Position - entity.Position;
				if ( target.TargetName is not null && direction.LengthSquared > 0 )
					go.WorldRotation = Rotation.LookAt( direction );
			}
			var spot = go.AddComponent<SpotLight>();
			spot.Radius = radius;
			spot.ConeOuter = cone * 0.5f;
			spot.ConeInner = 0;
			light = spot;
		}
		else
		{
			var point = go.AddComponent<PointLight>();
			point.Radius = radius;
			light = point;
		}

		var tint = entity.GetValue( "_color", Vector3.One );
		light.LightColor = new Color( tint.x, tint.y, tint.z );
		light.Intensity = entity.GetValue( "_shadowlightintensity", 1f );
		light.Shadows = true;
		light.AnimationEnabled = entity.GetValue<int>( "_shadowlightstyle" ) == 1;

		float end = entity.GetValue<float>( "_shadowlightendfadedistance" );
		if ( end > 0 )
		{
			var fade = go.AddComponent<Mods.MachineGames.LightFade>();
			fade.Light = light;
			fade.Intensity = light.Intensity;
			fade.Start = entity.GetValue<float>( "_shadowlightstartfadedistance" ).Clamp( 0, end );
			fade.End = end;
		}
	}
}
