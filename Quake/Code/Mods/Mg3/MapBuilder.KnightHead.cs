namespace Quake;

partial class MapBuilder
{
	private void AddKnightHead( BSP.File.ObjectEntry entity, GameObject world )
	{
		Model ItemModel( string name ) => Host.AssetPath( PakDir, $"progs/{name}.mdl", "vmdl" ) is { } path ? Model.Load( path ) : null;
		if ( ItemModel( "item_h_hellkn" ) is not { IsError: false } model ) return;
		var go = new GameObject( world, true, entity.TypeName ) { WorldTransform = entity.Transform, NetworkMode = NetworkMode.Object };
		go.AddComponent<ModelRenderer>().Model = model;
		var hull = go.AddComponent<BoxCollider>();
		hull.IsTrigger = true;
		hull.Center = Vector3.Up * 12;
		hull.Scale = new Vector3( 32, 32, 56 );
		var pickup = go.AddComponent<Mods.Mg3.KnightHead>();
		pickup.Progress = runes;
		pickup.Level = transition;
		pickup.Bunny = ItemModel( "g_bunny" );
		var mega = HealthBox.FromFlags( 2 );
		pickup.Megahealth = Host.PrefabPath( PakDir, mega.Model, mega.Prefab );
		pickup.HeadSound = Host.AssetPath( PakDir, "sound/player/tornoff2.wav", "vsnd" );
		pickup.BunnySound = Host.AssetPath( PakDir, "sound/misc/secret.wav", "vsnd" );
		Wire( entity, action => pickup.OnPickup = action );
		RegisterRemoval( entity.TargetName, pickup );
	}
}
