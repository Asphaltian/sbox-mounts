namespace Quake;

[Hide]
public sealed class MapSecrets : Component
{
	[Property] public int Total { get; set; }
	[Sync] public int Found { get; private set; }

	internal void Discover() => Found++;

	internal static void ShowMessage( string message, Connection finder )
	{
		if ( string.IsNullOrEmpty( message ) ) return;
		using var recipient = finder is null ? null : Rpc.FilterInclude( finder );
		Announce( message.Replace( "\\n", "\n" ) );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	private static void Announce( string message )
	{
		if ( !Application.IsHeadless ) Sandbox.Platform.Chat.AddText( message );
	}
}
