using Sandbox.Rendering;

namespace Quake;

[Hide]
public sealed class LevelExit : Component, Component.ITriggerListener
{
	[Property] public LevelTransition Transition { get; set; }
	[Property] public string Destination { get; set; }
	[Property] public bool Immediate { get; set; }
	[Property] public Doo OnExit { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || !Transition.IsValid() || !other.IsValid() || !other.GetComponentInParent<PlayerController>().IsValid() ) return;
		Transition.Begin( this );
	}
}

[Hide]
public sealed class LevelTransition : Component, ICameraModifier
{
	[Property] public Skill Skill { get; set; } = Skill.Normal;
	[Property] public RuneProgress Runes { get; set; }
	[Property] public MapSecrets Secrets { get; set; }
	[Property, Sync( SyncFlags.FromHost )] public int TotalMonsters { get; set; }
	[Sync( SyncFlags.FromHost )] public int KilledMonsters { get; private set; }
	[Property] public string CompletionArt { get; set; }
	[Property] public Texture Charset { get; set; }
	[Property] public string FinaleArt { get; set; }
	[Property] public string EpisodeText { get; set; }
	[Property] public string RuneText { get; set; }
	private enum Stage { Playing, Score, Episode, Runes }
	[Sync( SyncFlags.FromHost ), Change( nameof( OnStageChanged ) )] private Stage Phase { get; set; }
	internal bool Intermission => Phase != Stage.Playing;
	internal bool ShowingStory => Phase is Stage.Episode or Stage.Runes;
	private float InputDelay => Phase == Stage.Score ? 2 : 1;
	[Sync( SyncFlags.FromHost )] private TimeSince SinceExit { get; set; }
	[Sync( SyncFlags.FromHost )] private GameObject Viewpoint { get; set; }
	[Sync( SyncFlags.FromHost )] private int ElapsedSeconds { get; set; }
	private TimeSince levelAge;
	private string destination;
	private bool resetLoadout;
	private Texture title, finale;
	private IntermissionView presentation;
	private System.IDisposable inputHook;

	protected override void OnStart() => levelAge = 0;

	internal void MonsterKilled() => KilledMonsters++;

	private void OnStageChanged( Stage previous, Stage current )
	{
		if ( current is Stage.Score or Stage.Episode && GetComponent<MapMusic>() is { } music )
			music.Play( current == Stage.Score ? music.IntermissionTrack : music.EpisodeTrack );
	}

	internal void Begin( LevelExit exit )
	{
		if ( destination is not null || exit.Destination is null
			|| GetComponentInParent<MapInstance>() is not { IsLoaded: true, UseMapFromLaunch: true } map ) return;
		resetLoadout = Runes.IsValid() && Runes.Collected != 0 && exit.Destination.EndsWith( "/start.bsp.scene", System.StringComparison.OrdinalIgnoreCase );
		destination = Difficulty.Destination( exit.Destination, Skill );
		exit.RunDoo( exit.OnExit );
		if ( exit.Immediate ) LoadDestination();
		else
		{
			var views = map.GameObject.GetAllObjects( false ).Where( go => go.Tags.Has( "map_preview" ) ).ToArray();
			Viewpoint = views.Length > 0 ? views[Game.Random.Int( 0, views.Length - 1 )]
				: map.GetComponentsInChildren<SpawnPoint>().FirstOrDefault( spawn => spawn.GameObject.Name == "info_player_start" )?.GameObject;
			ElapsedSeconds = (int)levelAge.Relative;
			SinceExit = 0;
			Phase = Stage.Score;
			DamageRules.Get( Scene ).Intermission = this;
		}
	}

	int ICameraModifier.CameraOrder => 300;
	void ICameraModifier.ModifyCamera( CameraComponent camera, ref CameraView view )
	{
		if ( camera != Scene.Camera ) return;
		presentation.SetCamera( Intermission ? camera : null );
		if ( !Intermission || !Viewpoint.IsValid() ) return;
		view.Position = Viewpoint.WorldPosition;
		view.Rotation = Viewpoint.WorldRotation;
	}

	protected override void OnUpdate()
	{
		if ( !Intermission || Application.IsHeadless || Scene.Camera is not { } camera ) return;
		inputHook ??= Scene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, 0, ReadInput, nameof( LevelTransition ), "Intermission input" );
		using var painter = camera.BeginOverlay();
		var bounds = painter.Bounds;
		var scale = System.MathF.Min( bounds.Width / 320, bounds.Height / 200 );
		if ( ShowingStory )
		{
			var text = Phase == Stage.Episode ? EpisodeText : RuneText;
			if ( string.IsNullOrEmpty( text ) ) return;
			if ( FinaleArt is not null ) finale ??= Texture.Load( FinaleArt, false );
			if ( finale is { IsError: false } )
				painter.Texture( finale, new Rect( bounds.Center.x - finale.Width * scale / 2, bounds.Top + 16 * scale, finale.Width * scale, finale.Height * scale ), Color.White, FilterMode.Point );

			int visible = System.Math.Clamp( (int)(SinceExit * 8), 0, text.Length );
			Glyphs.Draw( painter, Charset, text[..visible], new Rect( bounds.Center.x - 156 * scale, bounds.Top + 48 * scale, 312 * scale, 152 * scale ), scale );
			return;
		}
		if ( CompletionArt is not null ) title ??= Texture.Load( CompletionArt, false );
		if ( title is { IsError: false } )
			painter.Texture( title, new Rect( bounds.Center.x - 96 * scale, bounds.Top + 24 * scale, 192 * scale, 24 * scale ), Color.White, FilterMode.Point );

		Glyphs.Draw( painter, Charset, $"Time  {ElapsedSeconds / 60}:{ElapsedSeconds % 60:00}", new Rect( bounds.Left, bounds.Center.y - 18 * scale, bounds.Width, 16 * scale ), scale, centered: true );
		if ( Secrets.IsValid() )
			Glyphs.Draw( painter, Charset, $"Secrets  {Secrets.Found} / {Secrets.Total}", new Rect( bounds.Left, bounds.Center.y, bounds.Width, 16 * scale ), scale, centered: true );
		Glyphs.Draw( painter, Charset, $"Monsters  {KilledMonsters} / {TotalMonsters}", new Rect( bounds.Left, bounds.Center.y + 18 * scale, bounds.Width, 16 * scale ), scale, centered: true );
		if ( SinceExit < 2 ) return;
		Glyphs.Draw( painter, Charset, "Press jump or fire to continue", new Rect( bounds.Left, bounds.Bottom - 34 * scale, bounds.Width, 16 * scale ), scale, centered: true );
	}

	private void ReadInput()
	{
		if ( !Intermission ) return;
		if ( SinceExit >= InputDelay && (Input.Pressed( "jump" ) || Input.Pressed( "attack1" ) || Input.Pressed( "use" )) ) Continue();
		Input.AnalogMove = Vector3.Zero;
		Input.Clear( "attack1" );
		Input.Clear( "attack2" );
		Input.Clear( "use" );
		Input.Clear( "jump" );
	}

	protected override void OnDisabled()
	{
		presentation.SetCamera( null );
		inputHook?.Dispose();
		inputHook = null;
	}

	[Rpc.Host]
	private void Continue()
	{
		if ( !Intermission || SinceExit < InputDelay ) return;
		SinceExit = 0;
		if ( Phase == Stage.Score && !string.IsNullOrEmpty( EpisodeText ) ) Phase = Stage.Episode;
		else if ( Phase == Stage.Episode && Runes.IsValid() && Runes.Collected == 15 && !string.IsNullOrEmpty( RuneText ) ) Phase = Stage.Runes;
		else
		{
			Phase = Stage.Playing;
			LoadDestination();
		}
	}

	private void LoadDestination()
	{
		if ( !resetLoadout ) GetComponent<CampaignLoadout>()?.CarryTo( destination );
		if ( Runes.IsValid() ) Runes.CarryTo( destination );
		LaunchArguments.Map = destination;
		Game.Load( Game.Ident, keepClients: true );
	}
}
