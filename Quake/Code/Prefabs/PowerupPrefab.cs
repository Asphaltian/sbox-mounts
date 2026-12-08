namespace Quake;

internal sealed record ArtifactItem( Artifact Kind, string Title, string Model, string Item, string Sound )
{
	internal static readonly Dictionary<string, ArtifactItem> Types = new()
	{
		["item_artifact_invisibility"] = new( Artifact.Ring, "Ring of Shadows", "progs/invisibl.mdl", "items/ring.prefab", "inv" ),
		["item_artifact_envirosuit"] = new( Artifact.Biosuit, "Biosuit", "progs/suit.mdl", "items/biosuit.prefab", "suit" ),
		["item_artifact_super_damage"] = new( Artifact.QuadDamage, "Quad Damage", "progs/quaddama.mdl", "items/quad_damage.prefab", "damage" ),
		["item_artifact_invulnerability"] = new( Artifact.Pentagram, "Pentagram of Protection", "progs/invulner.mdl", "items/pentagram.prefab", "protect" )
	};
}

internal sealed class PowerupPrefab( string game, ArtifactItem item ) : BoxPickupPrefab( game, item.Model, item.Title, Vector3.Up * 4 )
{
	protected override bool Configure( GameObject go, string directory )
	{
		var pickup = go.AddComponent<PowerupPickup>();
		pickup.Kind = item.Kind;
		pickup.DisplayName = go.Name;
		string Sound( string suffix ) => Host.AssetPath( directory, $"sound/items/{item.Sound}{suffix}.wav", "vsnd" );
		pickup.PickupSound = Sound( item.Kind == Artifact.Ring ? "1" : "" );
		pickup.WarningSound = Sound( "2" );
		if ( item.Kind is Artifact.Pentagram or Artifact.Ring or Artifact.QuadDamage ) pickup.HitSound = Sound( "3" );
		if ( item.Kind == Artifact.Ring ) pickup.EyesPath = Host.AssetPath( directory, "progs/eyes.mdl", "vmdl" );
		return true;
	}
}
