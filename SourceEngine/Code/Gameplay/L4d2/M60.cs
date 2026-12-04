namespace Source1.L4d2;

public sealed class M60 : MagazineFirearm
{
	public override void PrimaryAttack()
	{
		var lastRound = Clip1 == 1;
		base.PrimaryAttack();
		if ( lastRound && Clip1 == 0 && Inventory.IsValid() ) Inventory.Drop( this );
	}

	protected override bool OnCanPickup( BaseInventoryComponent inventory ) =>
		Clip1 != 0 && base.OnCanPickup( inventory );

	protected override bool OnDrop()
	{
		if ( !base.OnDrop() ) return false;
		if ( Clip1 == 0 ) GameObject.AddComponent<TemporaryEffect>().DestroyAfterSeconds = 3;
		return true;
	}
}
