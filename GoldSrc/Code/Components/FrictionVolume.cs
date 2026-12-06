using System.Runtime.CompilerServices;
using Sandbox.Movement;

namespace GoldSrc.Maps;

public sealed class FrictionVolume : MapEntity, Component.ITriggerListener
{
	[Property] public float Multiplier { get; set; }

	private sealed class ContactState( MoveModeWalk walk )
	{
		readonly float _friction = walk.Friction, _ground = walk.GroundAcceleration, _air = walk.AirAcceleration;
		internal readonly List<FrictionVolume> Volumes = [];

		internal void Apply()
		{
			var scale = Volumes.Count > 0 ? Volumes[^1].Multiplier : 1;
			walk.Friction = _friction * scale;
			walk.GroundAcceleration = _ground * scale;
			walk.AirAcceleration = _air * scale;
		}
	}

	static readonly ConditionalWeakTable<MoveModeWalk, ContactState> States = new();
	readonly Dictionary<GameObject, MoveModeWalk> _contacts = [];

	void ITriggerListener.OnTriggerEnter( GameObject other )
	{
		if ( !other.IsValid() || other.GetComponentInParent<PlayerController>() is not { IsProxy: false } player ) return;
		var walk = player.GetComponent<MoveModeWalk>();
		if ( !walk.IsValid() || !_contacts.TryAdd( other, walk ) ) return;
		var state = States.GetValue( walk, static mode => new ContactState( mode ) );
		if ( state.Volumes.Contains( this ) ) return;
		state.Volumes.Add( this );
		state.Apply();
	}

	void ITriggerListener.OnTriggerExit( GameObject other )
	{
		if ( other is not null && _contacts.Remove( other, out var walk ) && !_contacts.ContainsValue( walk ) ) Leave( walk );
	}

	void Leave( MoveModeWalk walk )
	{
		if ( !States.TryGetValue( walk, out var state ) || !state.Volumes.Remove( this ) ) return;
		if ( walk.IsValid() ) state.Apply();
		if ( state.Volumes.Count == 0 ) States.Remove( walk );
	}

	protected override void OnDisabled()
	{
		foreach ( var walk in _contacts.Values ) Leave( walk );
		_contacts.Clear();
	}
}
