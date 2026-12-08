namespace Quake;

internal abstract class BoxPickupPrefab( string game, string box, string title, Vector3? touchCenter = null ) : BoxPrefab( game, box, title, pickup: true )
{
	protected sealed override bool ConfigureBox( GameObject go, string directory )
	{
		go.AddComponent<Rigidbody>();
		var touch = go.AddComponent<BoxCollider>();
		touch.IsTrigger = true;
		touch.Center = touchCenter ?? new Vector3( 16, 16, 28 );
		touch.Scale = new Vector3( 32, 32, 56 );
		go.AddComponent<TouchSupply>();
		return Configure( go, directory );
	}

	protected abstract bool Configure( GameObject go, string directory );
}
