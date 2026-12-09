namespace Quake;

public abstract partial class Weapon : BaseCombatWeapon
{
	[Property] public ModelRenderer PickupRenderer { get; set; }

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
