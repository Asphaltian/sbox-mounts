using Sandbox;

namespace UnrealEngine2.Postal2;

public sealed class FoodPickup : BaseInventoryItem, Component.ICollisionListener
{
	[Property] public float NoticeRadius { get; set; }
	[Property] public bool CanBeKicked { get; set; }
	internal bool Tainted { get; set; }
	[Property] public int NoticeInterval { get; set; }
	[Property] public bool AttractsBystanders { get; set; }
	GameObject thrower;
	bool landed;
	TimeUntil nextNotice;

	protected override bool OnDrop()
	{
		var owner = Inventory?.GameObject;
		var player = owner?.GetComponent<PlayerController>();
		if ( player.IsValid() ) WorldRotation = player.EyeTransform.Rotation;
		if ( !base.OnDrop() ) return false;
		CanBeKicked = true;
		thrower = player.IsValid() || owner?.GetComponent<Sandbox.Npcs.BaseNpc>().IsValid() == true ? owner : null;
		if ( player.IsValid() ) WorldPosition = player.EyeTransform.Position + player.EyeTransform.Rotation.Forward * player.BodyRadius;
		return true;
	}

	protected override void OnAdded( BaseInventoryComponent inventory )
	{
		thrower = null;
		landed = false;
		nextNotice = 0;
	}

	void ICollisionListener.OnCollisionStart( Collision collision )
	{
		if ( Networking.IsHost && !Inventory.IsValid() && !collision.Other.IsTrigger && collision.Contact.Point.z < collision.Self.Collider.GetWorldBounds().Center.z
			&& System.MathF.Abs( collision.Contact.Normal.z ) >= 0.7f ) landed = true;
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( !Networking.IsHost || !landed || NoticeInterval <= 0 || nextNotice > 0 || Inventory.IsValid() ) return;
		nextNotice = NoticeInterval;
		foreach ( var pawn in Scene.GetAllComponents<Npcs.MountedPawn>() )
		{
			if ( pawn.WorldPosition.DistanceSquared( WorldPosition ) > NoticeRadius * NoticeRadius ) continue;
			if ( pawn.Mouth.IsValid() && pawn.Health > 0 && thrower.IsValid() ) pawn.ConsiderPickup( this, thrower );
			if ( AttractsBystanders && pawn.DonutLove > 0 ) pawn.NoticeDonut( this );
		}
	}
}
