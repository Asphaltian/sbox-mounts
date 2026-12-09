namespace Quake;

internal abstract class BoxPrefab( string game, string box, string title, bool pickup = false ) : ResourceLoader<GameMount>
{
	protected abstract bool ConfigureBox( GameObject go, string directory );

	protected override object Load()
	{
		var path = Host.AssetPath( game, box, "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
		var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
			.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", path );
		using ( builder.Scope() )
		{
			Game.ActiveScene.Enabled = false;
			var go = new GameObject( true, title ) { NetworkMode = NetworkMode.Object };
			if ( pickup ) Host.AddPickupModel( go, model );
			else go.AddComponent<ModelRenderer>().Model = model;
			// The floor-contact hull ignores players. Keep the pickup's touch trigger on the root.
			var solid = pickup ? new GameObject( go, true, "Floor contact" ) : go;
			if ( pickup ) solid.Tags.Add( "nocollide_props" );
			var collider = solid.AddComponent<BoxCollider>();
			collider.Center = model.Bounds.Center;
			collider.Scale = model.Bounds.Size;
			if ( !ConfigureBox( go, game ) )
			{
				go.Destroy();
			}
		}
		return builder.Create();
	}
}
