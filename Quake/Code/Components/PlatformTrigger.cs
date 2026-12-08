using Sandbox.Mapping;

namespace Quake;

[Hide]
public sealed class PlatformTrigger : Component
{
	[Property] public Door Lift { get; set; }
	[Property] public BoxCollider Field { get; set; }
	[Property] public bool AwaitActivation { get; set; }

	private readonly List<Collider> touching = [];
	private TimeUntil descend;
	private bool atTop;

	public void Activate()
	{
		if ( !Networking.IsHost || !AwaitActivation || !Lift.IsValid() ) return;
		AwaitActivation = false;
		Lift.Close();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || AwaitActivation || !Lift.IsValid() || !Field.IsValid() ) return;
		if ( Lift.State is Door.DoorState.Opening or Door.DoorState.Closing )
		{
			atTop = false;
			return;
		}

		touching.Clear();
		Field.GetTouching( touching );
		var occupied = touching.Exists( static c => c.IsValid() && c.GetComponentInParent<PlayerController>().IsValid() );
		if ( Lift.State == Door.DoorState.Closed )
		{
			if ( occupied ) Lift.Open();
			return;
		}

		if ( !atTop ) descend = 3;
		atTop = true;
		if ( occupied ) descend = 1;
		else if ( descend <= 0 ) Lift.Close();
	}
}
