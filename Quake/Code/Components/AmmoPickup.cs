namespace Quake;

public sealed class AmmoPickup : BaseAmmoPickup
{
	[Property] public bool ConsumeWhenFull { get; set; }
	[Property] public string PickupSound { get; set; }
	[Property] public Doo OnPickup { get; set; }

	protected override bool OnCanPickup( BaseInventoryComponent inventory ) =>
		ConsumeWhenFull || base.OnCanPickup( inventory );

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		var added = base.OnAdding( inventory );
		if ( ConsumeWhenFull && !GameObject.IsDestroyed ) GameObject.Destroy();
		if ( GameObject.IsDestroyed )
		{
			if ( PickupSound is { } sound ) MapAudio.Play( sound, inventory.WorldPosition );
			inventory.RunDoo( OnPickup, c => c.SetArgument( "user", inventory.GameObject ) );
		}
		return added;
	}
}
