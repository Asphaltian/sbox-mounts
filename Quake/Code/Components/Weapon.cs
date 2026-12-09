using Sandbox.Rendering;

namespace Quake;

public abstract partial class Weapon : BaseCombatWeapon
{
	[Property] public ModelRenderer PickupRenderer { get; set; }

	[ConVar( "quake.crosshair", ConVarFlags.Saved, Help = "Draw the original Quake crosshair." )]
	private static bool ShowCrosshair { get; set; }
	[Property] public Texture Charset { get; set; }

	public override void DrawCrosshair( Painter painter, Vector2 center )
	{
		if ( !ShowCrosshair ) return;
		float scale = System.MathF.Min( painter.Bounds.Width / 320, painter.Bounds.Height / 200 );
		float half = 4 * scale;
		using var scope = painter.Scope();
		Glyphs.Draw( painter, Charset, "+", new Rect( center.x - half, center.y - half, 2 * half, 2 * half ), scale );
	}

	protected override void ModifyCamera( CameraComponent camera, ref CameraView view )
	{
		base.ModifyCamera( camera, ref view );
		if ( Owner is not { ThirdPerson: false } player ) return;
		var speed = player.Velocity.WithZ( 0 ).Length;
		var cycle = (Time.Now % 0.6f) * (2 * System.MathF.PI / 0.6f);
		viewBob = System.Math.Clamp( speed * 0.02f * (0.3f + 0.7f * System.MathF.Sin( cycle )), -7f, 4f );
		view.Position += Vector3.Up * viewBob;
	}

	private float viewBob;

	protected override void PlaceViewModel( CameraComponent camera, in CameraView view )
	{
		base.PlaceViewModel( camera, view );
		if ( ViewModel.IsValid() && Owner is { ThirdPerson: false } )
			ViewModel.WorldPosition += view.Rotation.Forward * (0.4f * viewBob);
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		UpdatePickupRenderer();
	}

	protected override void OnParentChanged( GameObject oldParent, GameObject newParent )
	{
		base.OnParentChanged( oldParent, newParent );
		UpdatePickupRenderer();
	}

	private void UpdatePickupRenderer()
	{
		if ( PickupRenderer.IsValid() ) PickupRenderer.Enabled = !IsHeld;
	}

	protected override bool OnDrop()
	{
		var player = Owner;
		if ( !player.IsValid() ) return base.OnDrop();

		var eye = player.EyeTransform;
		var velocity = player.Velocity + eye.Forward * 200f + Vector3.Up * 100f;
		if ( !base.OnDrop() ) return false;

		WorldPosition = eye.Position;
		WorldRotation = Rotation.FromYaw( eye.Rotation.Yaw() );
		if ( GetComponent<Rigidbody>( true ) is { } body ) body.Velocity = velocity;
		return true;
	}

	public override void DryFire()
	{
		var inventory = Inventory;
		if ( UsesAmmo && !HasPrimaryAmmo() && inventory.IsValid() && inventory.GetComponent<StockArsenal>().IsValid()
			&& StockArsenal.BestWeapon( inventory ) is { } replacement && replacement != this )
		{
			inventory.Switch( replacement );
			return;
		}
		base.DryFire();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	protected void ReportShot() => OnShootEffects( new ShotEffect() );
}
