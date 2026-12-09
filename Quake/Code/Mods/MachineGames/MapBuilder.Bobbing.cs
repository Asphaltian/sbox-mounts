namespace Quake;

partial class MapBuilder
{
	private void AddBobbingBrush( BSP.File.ObjectEntry entity, GameObject go, Model model, Vector3 center )
	{
		go.NetworkMode = NetworkMode.Object;
		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = model;
		float alpha = entity.GetValue<float>( "alpha" );
		if ( alpha > 0 ) renderer.Tint = Color.White.WithAlpha( alpha );
		int flags = entity.GetValue<int>( "spawnflags" );
		if ( (flags & 1) == 0 )
		{
			go.Tags.Add( "world" );
			go.AddComponent<ModelCollider>().Model = model;
		}

		var bob = go.AddComponent<BobbingBrush>();
		bob.Center = center;
		var offset = entity.GetValue<Vector3>( "dest" );
		bob.SineOffset = offset == Vector3.Zero ? Vector3.Up * 64 : offset;
		bob.CosineOffset = entity.GetValue<Vector3>( "dest2" );
		float period = entity.GetValue<float>( "wait" );
		bob.Period = period == 0 ? 10 : period;
		bob.StartPhase = entity.GetValue<float>( "delay" );
		bob.StartOn = (flags & 2) != 0;
		RegisterInput( entity.TargetName, bob, "Quake.BobbingBrush.Toggle" );
		RegisterRemoval( entity.TargetName, bob );
	}
}
