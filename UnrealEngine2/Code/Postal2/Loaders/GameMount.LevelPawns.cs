using Sandbox;
using System.IO;
using UnrealEngine2.Formats;

namespace UnrealEngine2.Postal2;

public sealed partial class GameMount
{
	void AddPawn( Stream stream, UnrealPackage package, UnrealPackage.Export actor, (string Path, float Scale) pawn )
	{
		float? health = null;
		var placed = new UnrealPlacedActor( stream, package, actor, pawn.Scale, (reader, tag) =>
		{
			if ( tag.Name == "HealthMax" ) health = reader.ReadSingle();
		} );
		if ( placed.Hidden || pawn.Scale <= 0 ) return;
		var prefab = GameObject.GetPrefab( pawn.Path );
		if ( !prefab.IsValid() ) return;
		var scale = placed.Scale / pawn.Scale;
		var position = placed.Location.WithY( -placed.Location.y ) * UnitsToInches;
		// Unreal places the pawn by its cylinder center. The prefab origin is at its feet.
		if ( prefab.GetComponent<NavMeshAgent>( true ) is { } agent )
			position.z -= agent.Height * 0.5f * scale.z;
		var transform = new Transform( position, placed.Rotation, scale );
		var obj = prefab.Clone( new CloneConfig( transform, startEnabled: false, name: package.Names[actor.Object.Name] ) );
		if ( health is > 0 && obj.GetComponent<Npcs.MountedPawn>( true ) is { } npc )
			npc.MaxHealth = npc.Health = health.Value;
		obj.Enabled = true;
	}
}
