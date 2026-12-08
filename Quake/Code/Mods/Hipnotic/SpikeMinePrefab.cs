using Sandbox.Animation;

namespace Quake.Mods.Hipnotic;

internal sealed class SpikeMinePrefab( string game ) : ResourceLoader<GameMount>
{
	internal const string ModelFile = "progs/spikmine.mdl";
	internal const string Item = "entities/spike_mine.prefab";

	protected override object Load()
	{
		var path = Host.AssetPath( game, ModelFile, "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
		var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", "Spike Mine" )
			.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", path );
		using ( builder.Scope() )
		{
			Game.ActiveScene.Enabled = false;
			var go = new GameObject( true, "Spike Mine" ) { NetworkMode = NetworkMode.Object };
			go.Tags.Add( "spike_mine" );
			var hull = go.AddComponent<BoxCollider>();
			hull.Center = model.Bounds.Center;
			hull.Scale = model.Bounds.Size;
			var mine = go.AddComponent<SpikeMine>();
			mine.Visual = new GameObject( go, true, "Model" ).AddComponent<SkinnedModelRenderer>();
			mine.Visual.Model = model;
			mine.Visual.Animation.Graph = Graph.Load( $"{path}/spike.frames.ag" );
			mine.SeekSound = Host.AssetPath( game, "sound/hipitems/spikmine.wav", "vsnd" );
			mine.ExplosionSound = Host.AssetPath( game, "sound/weapons/r_exp3.wav", "vsnd" );
			mine.ExplosionSprite = Host.AssetPath( game, "progs/s_explod.spr", "sprite" );
		}
		return builder.Create();
	}
}
