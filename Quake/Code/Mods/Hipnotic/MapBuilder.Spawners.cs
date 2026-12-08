namespace Quake;

partial class MapBuilder
{
	private void AddHipnoticSpawner( BSP.File.ObjectEntry entity, GameObject world )
	{
		string MonsterPath( string name ) => MonsterPrefab.Types.TryGetValue( name, out var type )
			? Host.PrefabPath( PakDir, type.Model, type.Path ) : null;

		var flags = entity.GetValue<int>( "spawnflags" );
		var name = entity.GetString( "spawnfunction" );
		string prefab = null;
		string[] randomMonsters = null;
		if ( string.IsNullOrEmpty( name ) )
			randomMonsters = [MonsterPath( "monster_dog" ), MonsterPath( "monster_ogre" ), MonsterPath( "monster_demon1" ),
				MonsterPath( "monster_zombie" ), MonsterPath( "monster_shambler" )];
		else if ( name == "item_health" )
		{
			var box = HealthBox.FromFlags( flags );
			prefab = Host.PrefabPath( PakDir, box.Model, box.Prefab );
		}
		else if ( Ammo.All.FirstOrDefault( a => a.Entity == name ) is { } ammo )
		{
			bool large = (flags & 1) != 0;
			prefab = Host.PrefabPath( PakDir, ammo.Model( large ), ammo.Prefab( large ) );
		}
		else prefab = MonsterPath( name );
		if ( prefab is null && randomMonsters is null ) return;

		var go = new GameObject( world, true, entity.TargetName ?? "Spawner" ) { WorldTransform = entity.Transform, NetworkMode = NetworkMode.Object };
		var spawner = go.AddComponent<Mods.Hipnotic.Spawner>();
		spawner.Prefab = prefab;
		spawner.RandomMonsters = randomMonsters;
		spawner.Repeat = entity.GetValue<int>( "spawnmulti" ) == 1;
		spawner.Level = transition;
		if ( string.IsNullOrEmpty( name ) || MonsterPrefab.Types.ContainsKey( name ) )
		{
			Game.ActiveScene.NavMesh.IsEnabled = true;
			if ( !spawner.Repeat && transition.IsValid() ) transition.TotalMonsters++;
		}
		if ( entity.GetValue<int>( "spawnsilent" ) == 0 )
		{
			spawner.Colors = TeleportColors();
			spawner.Sounds = TeleportSounds();
		}
		RegisterInput( entity.TargetName, spawner, "Quake.Mods.Hipnotic.Spawner.Activate" );
		RegisterRemoval( entity.TargetName, spawner );
		Wire( entity, action => spawner.OnUsed = action );
	}
}
