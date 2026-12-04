namespace Source1.L4d2;

[Alias( "Source1.L4d2.ExplosiveAmmoPack" )]
public sealed class AmmoUpgradePack : Weapon
{
	[Property] public bool Incendiary { get; set; }
	TimeUntil? _placeAt;
	bool _holding;

	public override void PrimaryAttack() => Hold( true );
	public override bool CanSecondaryAttack() => !IsDeploying && NextSecondaryFire <= 0;
	public override void SecondaryAttack()
	{
		Hold( false );
		GetComponent<L4d.SurvivorShove>().Swing();
	}

	protected override void Think()
	{
		base.Think();
		if ( !Input.Down( "attack1" ) ) Hold( false );
	}

	void Hold( bool down )
	{
		if ( _holding == down ) return;
		_holding = down;
		SetPlacing( down );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	void SetPlacing( bool placing )
	{
		if ( !placing ) _placeAt = null;
		else if ( Inventory.IsValid() && Inventory.ActiveItem == this && Owner.IsValid() && Owner.IsOnGround )
			_placeAt ??= (TimeUntil)2f;
	}

	protected override void OnHolstered()
	{
		_holding = false;
		_placeAt = null;
		base.OnHolstered();
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !_placeAt.HasValue ) return;
		if ( !Inventory.IsValid() || Inventory.ActiveItem != this || !Owner.IsValid() || !Owner.IsOnGround )
		{
			_placeAt = null;
			return;
		}
		if ( _placeAt.Value > 0 ) return;
		_placeAt = null;
		var facing = Rotation.FromYaw( Owner.EyeTransform.Rotation.Yaw() );
		var eye = Owner.EyeTransform.Position;
		var trace = Scene.Trace.IgnoreGameObjectHierarchy( Owner.GameObject ).WithoutTags( "trigger" );
		var forward = trace.Ray( eye, eye + facing.Forward * 30 ).Run();
		if ( forward.Hit ) return;
		var floor = trace.Ray( forward.EndPosition, forward.EndPosition.WithZ( Owner.WorldPosition.z - 18 ) ).Run();
		if ( !floor.Hit || floor.Normal.z <= 0 ) return;

		var modelName = Incendiary ? "incendiary_ammo" : "exploding_ammo";
		var model = Model.Load( $"mount://{MountContent.OfWeapon( this )}/models/props/terror/{modelName}.mdl.vmdl" );
		if ( !model.IsValid() || model.IsError ) return;
		var pile = new GameObject( false, Incendiary ? "Incendiary Ammo" : "Explosive Ammo" );
		pile.WorldPosition = floor.EndPosition;
		pile.WorldRotation = facing;
		var prop = pile.AddComponent<Prop>();
		prop.IsStatic = true;
		prop.Model = model;
		var useBounds = pile.AddComponent<BoxCollider>();
		useBounds.Center = model.Bounds.Center;
		useBounds.Scale = model.Bounds.Size;
		useBounds.IsTrigger = true;
		pile.AddComponent<AmmoUpgradePile>().Incendiary = Incendiary;
		pile.Enabled = true;
		pile.NetworkSpawn();
		Inventory.Remove( this );
	}
}
