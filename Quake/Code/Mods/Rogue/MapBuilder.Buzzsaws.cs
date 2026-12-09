namespace Quake;

partial class MapBuilder
{
	private void AddBuzzsaw( BSP.File.ObjectEntry entity, GameObject world )
	{
		if ( Host.AssetPath( PakDir, "progs/buzzsaw.mdl", "vmdl" ) is not { } path || Model.Load( path ) is not { IsError: false } model ) return;
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
		{ WorldTransform = entity.Transform, NetworkMode = NetworkMode.Object };
		var blade = new GameObject( go, true, "Blade" ).AddComponent<SkinnedModelRenderer>();
		blade.Model = model;
		blade.UseAnimGraph = false;
		var hull = go.AddComponent<BoxCollider>();
		hull.IsTrigger = true;
		hull.Scale = new Vector3( 36, 1, 36 );
		var saw = go.AddComponent<Mods.Rogue.Buzzsaw>();
		saw.Blade = blade;
		saw.Field = hull;
		saw.Route = ReadRoute( entity, corner => corner.Position, out int loopTo );
		saw.LoopTo = loopTo;
		saw.Automatic = string.IsNullOrEmpty( entity.TargetName );
		saw.Step = entity.GetValue<float>( "speed", 10 );
		saw.Damage = entity.GetValue<float>( "currentammo", 10 );
		saw.MotorSound = Host.AssetPath( PakDir, "sound/buzz/buzz1.wav", "vsnd" );
		saw.HitSound = Host.AssetPath( PakDir, "sound/buzz/buzz.wav", "vsnd" );
		if ( Host.AssetPath( PakDir, "progs/zom_gib.mdl", "vmdl" ) is { } debris ) saw.Debris = Model.Load( debris );
		RegisterInput( entity.TargetName, saw, "Quake.Mods.Rogue.Buzzsaw.Activate" );
		RegisterRemoval( entity.TargetName, saw );
	}
}
