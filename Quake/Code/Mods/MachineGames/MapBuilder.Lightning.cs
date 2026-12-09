using Quake.Mods.MachineGames;

namespace Quake;

partial class MapBuilder
{
	private readonly List<(int Circuit, LightningEndpoint Endpoint)> electrodeTargets = [];

	private void WireElectrodeButton( Sandbox.Mapping.Button button, int circuit )
	{
		wiring.Add( () =>
		{
			button.OnTurnedOn ??= new Doo();
			foreach ( var target in electrodeTargets )
				if ( target.Circuit == circuit ) button.OnTurnedOn.Body.Insert( 0, Invoke( target.Endpoint, "Sandbox.Component.DestroyGameObject" ) );
		} );
	}

	private void AddRepeater( BSP.File.ObjectEntry entity, GameObject world )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		var timer = go.AddComponent<Repeater>();
		float wait = entity.GetValue<float>( "wait" );
		timer.Interval = wait == 0 ? 1 : wait;
		timer.Variation = entity.GetValue<float>( "pausetime" );
		timer.StartsOn = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
		Wire( entity, action => timer.OnPulse = action );
		RegisterInput( entity.TargetName, timer, "Quake.Mods.MachineGames.Repeater.Toggle" );
		RegisterRemoval( entity.TargetName, timer );
	}

	private void AddLightning( BSP.File file, BSP.File.ObjectEntry entity, GameObject world )
	{
		if ( entity.GetString( "target" ) is not { Length: > 0 } name ) return;
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
		var bolt = go.AddComponent<Lightning>();
		var model = entity.GetValue<int>( "style" ) switch { 1 => "bolt", 2 => "bolt2", _ => "bolt3" };
		if ( Host.AssetPath( PakDir, $"progs/{model}.mdl", "vmdl" ) is { } path ) bolt.Bolt = Model.Load( path );
		var noise = entity.GetString( "noise" );
		bolt.SoundPath = Host.AssetPath( PakDir, $"sound/{(string.IsNullOrEmpty( noise ) ? "misc/power.wav" : noise)}", "vsnd" );
		float volume = entity.GetValue<float>( "volume" );
		bolt.Volume = volume == 0 ? 1 : volume;
		bolt.Damage = entity.GetValue<float>( "dmg" );
		int flags = entity.GetValue<int>( "spawnflags" );
		bolt.PickOne = (flags & 1) != 0;
		bolt.Reverse = (flags & 2) != 0;
		var endpoints = new List<LightningEndpoint>();
		foreach ( var target in file.Entities )
		{
			if ( target.TargetName != name || !Difficulty.Includes( skill, target.GetValue<int>( "spawnflags" ) ) ) continue;
			var point = new GameObject( go, true, name ) { WorldPosition = target.Position };
			var endpoint = point.AddComponent<LightningEndpoint>();
			if ( (flags & 4) == 0 && target.GetString( "target" ) is { Length: > 0 } )
			{
				Wire( target, action => endpoint.OnStrike = action );
				if ( (flags & 8) == 0 ) Wire( target, action => endpoint.OnSecondStrike = action, 0.2f );
			}
			if ( target.TypeName == "mge2m2_electrode_target" ) electrodeTargets.Add( (target.GetValue<int>( "cnt" ), endpoint) );
			endpoints.Add( endpoint );
		}
		bolt.Endpoints = endpoints.ToArray();
		RegisterInput( entity.TargetName, bolt, "Quake.Mods.MachineGames.Lightning.Fire" );
		RegisterRemoval( entity.TargetName, bolt );
	}
}
