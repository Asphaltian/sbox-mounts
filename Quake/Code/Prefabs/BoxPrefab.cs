namespace Quake;

internal abstract class BoxPrefab( string game, string box, string title ) : ResourceLoader<GameMount>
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
			go.AddComponent<ModelRenderer>().Model = model;
			var collider = go.AddComponent<BoxCollider>();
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
