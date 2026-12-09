using System;

namespace Quake;

[Hide]
public sealed class RuneProgress : Component
{
	private const string CarrySetting = "quake.rune_arrival";
	[ConVar( CarrySetting )] private static string Arrival { get; set; } = "";
	[Property] public RuneGate[] Gates { get; set; } = [];
	[Property] public SpawnPoint[] HubSpawns { get; set; } = [];
	[Property] public SpawnPoint ReturnSpawn { get; set; }
	[Sync( SyncFlags.FromHost ), Change( nameof( ApplyGates ) )] internal int AtEntry { get; set; }
	internal int Collected { get; private set; }
	private int lastPickup;

	protected override void OnAwake()
	{
		if ( Networking.IsHost && GetComponentInParent<MapInstance>() is { UseMapFromLaunch: true } )
		{
			var arrival = LaunchArguments.GameSettings?.GetValueOrDefault( CarrySetting ) ?? Arrival;
			int flags = ReadArrival( arrival, LaunchArguments.Map );
			AtEntry = flags & 63;
			Collected = AtEntry | ((flags >> 5) & 960);
			lastPickup = (flags >> 6) & 31;
			for ( int i = 0; i < HubSpawns.Length; i++ )
			{
				if ( (lastPickup & (1 << i)) == 0 || !HubSpawns[i].IsValid() ) continue;
				HubSpawns[i].Priority = 5;
				lastPickup = 0;
				break;
			}
			LaunchArguments.GameSettings?.Remove( CarrySetting );
			Arrival = "";
		}
		if ( Networking.IsHost ) GetComponent<Mods.Mg3.MonsterFilter>()?.Apply( AtEntry );
		ApplyGates( 0, AtEntry );
	}

	internal static int ReadArrival( string arrival, string destination )
	{
		int split = arrival?.IndexOf( '|' ) ?? -1;
		return split > 0 && arrival.AsSpan( split + 1 ).Equals( destination, StringComparison.OrdinalIgnoreCase )
			&& int.TryParse( arrival.AsSpan( 0, split ), out int mask ) && mask is >= 0 and <= 32767 ? mask : 0;
	}

	internal void Collect( int mask, bool remember )
	{
		Collected |= mask;
		if ( remember ) lastPickup |= mask & 31;
	}

	internal void Restart( int flags )
	{
		Collected = flags;
		lastPickup = 0;
	}

	internal void Clear( int mask ) => Collected &= ~mask;

	internal void CarryTo( string destination )
	{
		if ( Collected == 0 ) return;
		LaunchArguments.GameSettings ??= new();
		LaunchArguments.GameSettings[CarrySetting] = $"{(Collected & 63) | (lastPickup << 6) | ((Collected & 960) << 5)}|{destination}";
	}

	private void ApplyGates( int previous, int current )
	{
		foreach ( var gate in Gates )
			if ( gate.IsValid() ) gate.GameObject.Enabled = gate.IsPresent( current );
		if ( ReturnSpawn.IsValid() ) ReturnSpawn.Priority = current == 0 ? 1 : 4;
	}
}

[Hide]
public sealed class RuneGate : Component
{
	[Property] public int Mask { get; set; }
	[Property] public bool Final { get; set; }

	[Property] public bool Inverse { get; set; }
	[Property] public Doo OnPresent { get; set; }

	internal bool IsPresent( int runes ) => Final ? ((runes & Mask) != Mask) != Inverse : (runes & Mask) != 0;

	protected override void OnStart()
	{
		if ( Networking.IsHost && OnPresent is not null ) this.RunDoo( OnPresent );
	}
}

[Hide]
public sealed class Rune : Component, Component.ITriggerListener
{
	[Property] public RuneProgress Progress { get; set; }
	[Property] public int Mask { get; set; }
	[Property] public string Sound { get; set; }
	[Property] public bool RememberPickup { get; set; }
	[Property] public Doo OnPickup { get; set; }
	private bool taken;

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Networking.IsHost || taken || !Progress.IsValid() || !other.IsValid()
			|| other.GetComponentInParent<PlayerController>() is not { } player ) return;
		if ( player.GetComponents<IDamageable>().Any( target => target.Health <= 0 ) ) return;
		taken = true;
		Progress.Collect( Mask, RememberPickup );
		MapSecrets.ShowMessage( "You got the rune!", player.Network.Owner );
		if ( Sound is not null ) MapAudio.Play( Sound, player.WorldPosition );
		player.RunDoo( OnPickup, c => c.SetArgument( "user", player.GameObject ) );
		GameObject.Destroy();
	}
}
