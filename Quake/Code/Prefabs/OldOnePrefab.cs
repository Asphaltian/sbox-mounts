using Sandbox.Animation;

namespace Quake;

internal sealed class OldOnePrefab( string game ) : ResourceLoader<GameMount>
{
	protected override object Load()
	{
		var path = Host.AssetPath( game, "progs/oldone.mdl", "vmdl" );
		if ( path is null || Model.Load( path ) is not { IsError: false } model ) return null;
		var prefab = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", "Shub-Niggurath" )
			.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", path );
		using ( prefab.Scope() )
		{
			Game.ActiveScene.Enabled = false;
			var go = new GameObject( true, "Shub-Niggurath" ) { NetworkMode = NetworkMode.Object };
			go.Tags.Add( "npc" );
			var hull = go.AddComponent<BoxCollider>();
			hull.Static = true;
			hull.Scale = new Vector3( 320, 256, 280 );
			hull.Center = Vector3.Up * 140;
			var body = new GameObject( go, true, "Body" ) { LocalPosition = Vector3.Up * 24 };
			var renderer = body.AddComponent<SkinnedModelRenderer>();
			renderer.Model = model;
			renderer.UseAnimGraph = true;
			renderer.Animation.Graph = Graph.Load( $"{path}/old.loop.ag" );
			var boss = go.AddComponent<OldOne>();
			boss.Renderer = renderer;
			boss.Thrash = Graph.Load( $"{path}/shake.frames.ag" );
			boss.TeleportSound = Host.AssetPath( game, "sound/misc/r_tele1.wav", "vsnd" );
			boss.DeathSound = Host.AssetPath( game, "sound/boss2/death.wav", "vsnd" );
			boss.Charset = Host.HudPicture( game, "conchars" );
			boss.FinaleArt = Host.AssetPath( game, "gfx/finale.lmp", "vtex" );
			boss.Gibs = new[] { "gib1", "gib2", "gib3" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
			if ( Host.AssetPath( game, "progs/player.mdl", "vmdl" ) is { } playerPath && Model.Load( playerPath ) is { IsError: false } modelPlayer )
			{
				var ranger = new GameObject( go, true, "Ranger" );
				ranger.LocalPosition = new Vector3( -32, -264, 24 );
				ranger.LocalRotation = Rotation.FromYaw( 290 );
				boss.Ranger = ranger.AddComponent<SkinnedModelRenderer>();
				boss.Ranger.Model = modelPlayer;
				boss.Ranger.UseAnimGraph = true;
				boss.Ranger.Animation.Graph = Graph.Load( $"{playerPath}/axrun.frames.ag" );
				boss.Ranger.Enabled = false;
			}
			boss.PopSound = Host.AssetPath( game, "sound/boss2/pop2.wav", "vsnd" );
		}
		return prefab.Create();
	}
}
