namespace Quake;

internal struct IntermissionView
{
	private CameraComponent filtered;

	internal void SetCamera( CameraComponent camera )
	{
		if ( filtered == camera ) return;
		if ( filtered.IsValid() ) filtered.RenderExcludeTags.Remove( "viewmodel" );
		filtered = null;
		if ( !camera.IsValid() || camera.RenderExcludeTags.Has( "viewmodel" ) ) return;
		camera.RenderExcludeTags.Add( "viewmodel" );
		filtered = camera;
	}
}
