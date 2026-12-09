namespace Quake;

[Hide]
public sealed class SwitchableLight : Component
{
	[Property] public int Style { get; set; }
	[Property] public bool StartsOff { get; set; }
	[Property] public LightLevels Levels { get; set; }
	[Sync( SyncFlags.FromHost ), Change( nameof( OnLevelChanged ) )] internal int Level { get; set; } = -1;
	[Sync( SyncFlags.FromHost ), Change( nameof( OnToggled ) )] private bool Toggled { get; set; }

	protected override void OnStart() => Restore();
	protected override void OnEnabled() => Restore();

	private void Restore()
	{
		Apply( StartsOff ^ Toggled );
		OnLevelChanged( -1, Level );
	}
	private void OnLevelChanged( int previous, int current )
	{
		if ( Levels.IsValid() && Style is >= 32 and < 64 ) Levels.Set( Style - 32, current );
	}
	protected override void OnDisabled()
	{
		Apply( Style == 63 );
		OnLevelChanged( Level, -1 );
	}
	private void OnToggled( bool previous, bool current ) => Apply( StartsOff ^ current );

	public void Toggle()
	{
		if ( !Networking.IsHost ) return;
		Level = -1;
		Toggled = !Toggled;
	}

	private void Apply( bool off )
	{
		if ( Application.IsDedicatedServer || Style is < 32 or >= 64 ) return;
		const string attribute = "QuakeLightOverrides";
		uint bit = 1u << (Style - 32);
		var attributes = Scene.RenderAttributes;
		uint mask = attributes.GetUInt( attribute );
		// Quake initializes style 63 to black and the other switchable styles to normal.
		attributes.Set( attribute, off != (Style == 63) ? mask | bit : mask & ~bit );
	}
}
