namespace Quake;

[Hide]
public sealed class SwitchableLight : Component
{
	[Property] public int Style { get; set; }
	[Property] public bool StartsOff { get; set; }
	[Sync( SyncFlags.FromHost ), Change( nameof( OnToggled ) )] private bool Toggled { get; set; }

	protected override void OnStart() => Apply( StartsOff ^ Toggled );
	protected override void OnDisabled() => Apply( false );
	protected override void OnEnabled() => Apply( StartsOff ^ Toggled );
	private void OnToggled( bool previous, bool current ) => Apply( StartsOff ^ current );

	public void Toggle()
	{
		if ( Networking.IsHost ) Toggled = !Toggled;
	}

	private void Apply( bool off )
	{
		if ( Application.IsDedicatedServer || Style is < 32 or >= 64 ) return;
		const string attribute = "QuakeLightsOff";
		uint bit = 1u << (Style - 32);
		var attributes = Scene.RenderAttributes;
		uint mask = attributes.GetUInt( attribute );
		attributes.Set( attribute, off ? mask | bit : mask & ~bit );
	}
}
