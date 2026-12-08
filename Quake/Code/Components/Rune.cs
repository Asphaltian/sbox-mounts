using System;

namespace Quake;

[Hide]
public sealed class RuneProgress : Component
{
	private const string CarrySetting = "quake.rune_arrival";
	[ConVar( CarrySetting )] private static string Arrival { get; set; } = "";
	[Property] public RuneGate[] Gates { get; set; } = [];
	[Property] public SpawnPoint ReturnSpawn { get; set; }
	[Sync( SyncFlags.FromHost ), Change( nameof( ApplyGates ) )] private int AtEntry { get; set; }
	internal int Collected { get; set; }

	protected override void OnAwake()
	{
		if ( Networking.IsHost && GetComponentInParent<MapInstance>() is { UseMapFromLaunch: true } )
		{
			var arrival = LaunchArguments.GameSettings?.GetValueOrDefault( CarrySetting ) ?? Arrival;
			Collected = AtEntry = ReadArrival( arrival, LaunchArguments.Map );
			LaunchArguments.GameSettings?.Remove( CarrySetting );
			Arrival = "";
		}
		ApplyGates( 0, AtEntry );
	}

	internal static int ReadArrival( string arrival, string destination )
	{
		int split = arrival?.IndexOf( '|' ) ?? -1;
		return split > 0 && arrival.AsSpan( split + 1 ).Equals( destination, StringComparison.OrdinalIgnoreCase )
			&& int.TryParse( arrival.AsSpan( 0, split ), out int mask ) && mask is >= 0 and <= 15 ? mask : 0;
	}

	internal void CarryTo( string destination )
	{
		if ( Collected == 0 ) return;
		LaunchArguments.GameSettings ??= new();
		LaunchArguments.GameSettings[CarrySetting] = $"{Collected}|{destination}";
	}

	private void ApplyGates( int previous, int current )
	{
		foreach ( var gate in Gates )
			if ( gate.IsValid() ) gate.GameObject.Enabled = RuneGate.IsPresent( gate.Final, gate.Mask, current );
		if ( ReturnSpawn.IsValid() ) ReturnSpawn.Priority = current == 0 ? 1 : 4;
	}
}

[Hide]
public sealed class RuneGate : Component
{
	[Property] public int Mask { get; set; }
	[Property] public bool Final { get; set; }

	internal static bool IsPresent( bool final, int mask, int runes ) => final ? runes != 15 : (runes & mask) != 0;
}

[Hide]
public sealed class Rune : Component, Component.ITriggerListener
{
	[Property] public RuneProgress Progress { get; set; }
	[Property] public int Mask { get; set; }
	[Property] public string Sound { get; set; }
	[Property] public Doo OnPickup { get; set; }
	private bool taken;

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || taken || !Progress.IsValid() || !other.IsValid()
			|| other.GetComponentInParent<PlayerController>() is not { } player ) return;
		if ( player.GetComponents<IDamageable>().Any( target => target.Health <= 0 ) ) return;
		taken = true;
		Progress.Collected |= Mask;
		MapSecrets.ShowMessage( "You got the rune!", player.Network.Owner );
		if ( Sound is not null ) MapAudio.Play( Sound, player.WorldPosition );
		player.RunDoo( OnPickup, c => c.SetArgument( "user", player.GameObject ) );
		GameObject.Destroy();
	}
}
