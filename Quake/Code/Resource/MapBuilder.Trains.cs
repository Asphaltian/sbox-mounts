using System;

namespace Quake;

partial class MapBuilder
{
	private readonly Dictionary<string, Quake.BSP.File.ObjectEntry> corners = new( StringComparer.Ordinal );

	private void AddTeleportTrain( BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		teleportTrain ??= go;
		// Quake aligns a train's model minimum to each path corner. Alias models use a 16-unit half extent.
		AddTrain( go, entity, Vector3.One * 16, silent: true );
		if ( !string.IsNullOrEmpty( entity.TargetName ) )
		{
			var arrival = new GameObject( go, true, "Arrival" ) { LocalPosition = Vector3.Down * 24 };
			destinations.TryAdd( entity.TargetName, arrival );
		}
		if ( Host.AssetPath( PakDir, "progs/teleport.mdl", "vmdl" ) is not { } path || Model.Load( path ) is not { IsError: false } model ) return;
		var orb = new GameObject( go, true, "Orb" );
		orb.AddComponent<ModelRenderer>().Model = model;
		orb.AddComponent<SpinningOrb>();
	}

	private void AddTrain( GameObject go, Quake.BSP.File.ObjectEntry entity, Vector3 originOffset, bool silent = false )
	{
		if ( copperCampaign && entity.TypeName == "func_train" )
		{
			AddCopperTrain( go, entity, originOffset );
			return;
		}
		bool extended = entity.TypeName == "func_train2";
		var stops = ReadRoute( entity, corner =>
		{
			var stop = new Train.Stop( corner.Position + originOffset, corner.GetValue<float>( "wait" ),
				extended ? corner.GetValue<float>( "speed" ) : 0 );
			if ( extended && corner.GetString( "event" ) is { Length: > 0 } target )
				Wire( target, entity.GetString( "killtarget" ), entity.GetValue<float>( "delay" ), action => stop.OnDepart = action );
			return stop;
		}, out var loopTo );
		if ( stops.Length == 0 ) return;
		go.WorldPosition = stops[0].Position;
		go.NetworkMode = NetworkMode.Object;
		var train = go.AddComponent<Train>();
		train.Route = stops;
		train.Resumable = extended;
		train.LoopTo = loopTo;
		train.Automatic = string.IsNullOrEmpty( entity.TargetName );
		var speed = entity.GetValue<float>( "speed" );
		train.Speed = speed > 0 ? speed : 100;
		if ( !silent && entity.GetValue<int>( "sounds" ) == 1 )
		{
			train.MoveSound = BuildSoundEvent( "sound/plats/train1.wav" );
			train.StopSound = BuildSoundEvent( "sound/plats/train2.wav" );
		}
		if ( extended )
		{
			if ( entity.GetString( "noise" ) is { Length: > 0 } stop ) train.StopSound = BuildSoundEvent( $"sound/{stop}" );
			if ( entity.GetString( "noise1" ) is { Length: > 0 } move ) train.MoveSound = BuildSoundEvent( $"sound/{move}" );
		}
		RegisterInput( entity.TargetName, train, "Quake.Train.Activate" );
	}

	private T[] ReadRoute<T>( BSP.File.ObjectEntry entity, Func<BSP.File.ObjectEntry, T> stop, out int loopTo )
		=> ReadRoute( entity.GetString( "target" ), stop, out loopTo );

	private T[] ReadRoute<T>( string name, Func<BSP.File.ObjectEntry, T> stop, out int loopTo )
	{
		loopTo = -1;
		if ( string.IsNullOrEmpty( name ) || !corners.ContainsKey( name ) ) return [];
		var indices = new Dictionary<string, int>( StringComparer.Ordinal );
		var stops = new List<T>();
		while ( name is not null && corners.TryGetValue( name, out var corner ) && indices.TryAdd( name, stops.Count ) )
		{
			stops.Add( stop( corner ) );
			name = corner.GetString( "target" );
		}
		if ( name is not null ) loopTo = indices.GetValueOrDefault( name, -1 );
		return stops.ToArray();
	}
}
