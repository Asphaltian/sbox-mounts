using Sandbox.Animation;

namespace Quake.Mods.Rogue;

internal sealed class DragonPrefab( string game ) : ResourceLoader<GameMount>
{
	protected override object Load()
	{
		var path = Host.AssetPath( game, "progs/dragon.mdl", "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
		var prefab = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", "Dragon" )
			.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", path );
		using ( prefab.Scope() )
		{
			Game.ActiveScene.Enabled = false;
			var go = new GameObject( true, "Dragon" ) { NetworkMode = NetworkMode.Object };
			go.Tags.Add( "npc" );
			var hull = go.AddComponent<BoxCollider>();
			hull.Static = true;
			hull.Center = Vector3.Up * 44;
			hull.Scale = new Vector3( 64, 64, 88 );
			var dragon = go.AddComponent<Dragon>();
			var body = new GameObject( go, true, "Body" ) { LocalPosition = Vector3.Up * 24 };
			dragon.Renderer = body.AddComponent<SkinnedModelRenderer>();
			dragon.Renderer.Model = model;
			dragon.Renderer.UseAnimGraph = true;
			Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
			dragon.Rest = dragon.Renderer.Animation.Graph = Clip( "dragon.loop" );
			dragon.Flight = Clip( "drgfly.loop" );
			dragon.Tail = Clip( "drgslh" );
			dragon.BreathFrames = Enumerable.Range( 0, 19 ).Select( i =>
				Clip( $"drgfix{System.Math.Min( i / 3 + 1, 6 )}{(char)('a' + (i == 18 ? 3 : i % 3))}" ) ).ToArray();
			Model Projectile( string name ) => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) is { } modelPath ? Model.Load( modelPath ) : null;
			dragon.Fireball = Projectile( "fireball" );
			dragon.Plasma = Projectile( "plasma" );
			string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
			dragon.AttackSound = Sound( "dragon/attack" );
			dragon.FireImpact = Sound( "weapons/r_exp3" );
			dragon.PlasmaImpact = Sound( "plasma/explode" );
			dragon.Arc = Projectile( "bolt2" );
			dragon.ArcSound = Sound( "weapons/lhit" );
			dragon.PlasmaFlight = Sound( "plasma/flight" );
			var palette = Host.GetPalette( game );
			dragon.FireColors = PaletteBurst.Colors( palette, 228, 5 );
			dragon.PlasmaColors = PaletteBurst.Colors( palette, 244, 4 );
			dragon.Death = Clip( "drgdth" );
			dragon.DeathSound = Host.AssetPath( game, "sound/dragon/death.wav", "vsnd" );
		}
		return prefab.Create();
	}
}
