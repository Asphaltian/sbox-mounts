namespace Quake;

internal sealed class RunePrefab( string game, int episode )
	: BoxPrefab( game, ModelFile( episode ), $"Episode {episode} rune", pickup: true )
{
	internal static string ModelFile( int episode ) => $"progs/end{episode}.mdl";

	protected override bool ConfigureBox( GameObject go, string directory )
	{
		go.AddComponent<Rigidbody>();
		AddPickup( go, Host, directory, 1 << (episode - 1), 28 );
		return true;
	}

	internal static Rune AddPickup( GameObject go, GameMount host, string game, int mask, float touchHeight )
	{
		var hull = go.AddComponent<BoxCollider>();
		hull.IsTrigger = true;
		hull.Center = Vector3.Up * touchHeight;
		hull.Scale = new Vector3( 32, 32, 56 );
		var rune = go.AddComponent<Rune>();
		rune.Mask = mask;
		rune.Sound = host.AssetPath( game, "sound/misc/runekey.wav", "vsnd" );
		return rune;
	}
}
