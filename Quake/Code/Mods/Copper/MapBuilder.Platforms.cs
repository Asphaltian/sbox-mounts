namespace Quake;

partial class MapBuilder
{
	private void AddCopperPlatform( BSP.File.ObjectEntry entity, GameObject go, Model model, Vector3 modelCenter )
	{
		go.NetworkMode = NetworkMode.Object;
		go.AddComponent<ModelRenderer>().Model = model;
		if ( entity.GetValue<int>( "solid" ) != -1 )
		{
			go.Tags.Add( "world" );
			go.AddComponent<ModelCollider>().Model = model;
			var body = go.AddComponent<Rigidbody>();
			body.MotionEnabled = false;
			body.CollisionEventsEnabled = body.CollisionUpdateEventsEnabled = true;
		}

		var platform = go.AddComponent<Mods.Copper.BobbingPlatform>();
		Vector3 first = entity.GetValue<Vector3>( "pos1" ), second = entity.GetValue<Vector3>( "pos2" );
		if ( first == Vector3.Zero && second == Vector3.Zero )
		{
			float distance = entity.GetValue<float>( "distance" );
			var offset = MoveDirection( entity ) * ((distance == 0 ? 64 : distance) * 0.5f);
			first = entity.Position + offset;
			second = entity.Position - offset;
		}
		platform.First = modelCenter + first;
		platform.Second = modelCenter + second;
		float period = entity.GetValue<float>( "wait" );
		platform.Period = period > 0 ? period : 4;
		platform.StartPhase = entity.GetValue<float>( "delay" );
		int flags = entity.GetValue<int>( "spawnflags" );
		platform.StartsOff = (flags & 1) != 0;
		platform.Crusher = (flags & 2) != 0;
		float damage = entity.GetValue<float>( "dmg" );
		platform.Damage = damage switch { 0 => 2, -1 => 0, _ => damage };
		int sounds = entity.GetValue<int>( "sounds" );
		string Sample( string key, int index )
		{
			var sample = sounds switch
			{
				1 => $"plats/train{index}.wav", 2 => $"plats/plat{index}.wav", _ => entity.GetString( key )
			};
			return string.IsNullOrEmpty( sample ) ? null : Host.AssetPath( PakDir, $"sound/{sample}", "vsnd" );
		}
		platform.MoveSound = Sample( "noise1", 1 );
		platform.StopSound = Sample( "noise", 2 );
		go.LocalPosition = platform.PositionAt( platform.StartPhase );
		RegisterInput( entity.TargetName, platform, "Quake.Mods.Copper.BobbingPlatform.Toggle" );
		RegisterRemoval( entity.TargetName, platform );
	}
}
