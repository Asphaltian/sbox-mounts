using System;

namespace Quake;

[Hide]
public sealed class CampaignLoadout : Component
{
	private const string Setting = "quake.player_arrival";
	[ConVar( Setting )] private static string Arrival { get; set; } = "";
	[Property] public string[] Weapons { get; set; }
	[Property] public BaseAmmoResource[] AmmoPools { get; set; }

	private sealed record PlayerState( float Health, ArmorGrade Grade, int Armor, int Guns, int Equipped, int[] Ammo );
	private sealed record Handoff( string Destination, Dictionary<Guid, PlayerState> Players );
	private Dictionary<Guid, PlayerState> arrivals;
	private readonly HashSet<BaseInventoryComponent> equipped = [];
	private TimeUntil nextCheck;

	protected override void OnStart()
	{
		if ( !Networking.IsHost || GetComponentInParent<MapInstance>() is not { UseMapFromLaunch: true } ) return;
		var json = LaunchArguments.GameSettings?.GetValueOrDefault( Setting ) ?? Arrival;
		LaunchArguments.GameSettings?.Remove( Setting );
		Arrival = "";
		if ( string.IsNullOrEmpty( json ) ) return;
		if ( Json.TryDeserialize<Handoff>( json, out var handoff ) && handoff is not null
			&& string.Equals( handoff.Destination, LaunchArguments.Map, StringComparison.OrdinalIgnoreCase ) )
			arrivals = handoff.Players;
	}

	internal void CarryTo( string destination )
	{
		var states = new Dictionary<Guid, PlayerState>();
		foreach ( var player in Scene.GetAllComponents<PlayerController>() )
		{
			var inventory = player.GetComponentInChildren<BaseInventoryComponent>();
			if ( !inventory.IsValid() || Vitals( player ) is not { Health: > 0 } vitals ) continue;
			var armor = player.GetComponent<Armor>();
			int guns = 0, selected = -1;
			foreach ( var item in inventory.Items.OfType<Weapon>() )
			{
				int index = Array.FindIndex( Weapons, path => Matches( item, path ) );
				if ( index < 0 ) continue;
				guns |= 1 << index;
				if ( item == inventory.ActiveItem ) selected = index;
			}
			states[Owner( player )] = new( Math.Clamp( vitals.Health, 50, 100 ), armor?.Grade ?? default,
				armor?.Points ?? 0, guns, selected, AmmoPools.Select( inventory.GetAmmo ).ToArray() );
		}
		if ( states.Count == 0 ) return;
		LaunchArguments.GameSettings ??= new();
		LaunchArguments.GameSettings[Setting] = Json.Serialize( new Handoff( destination, states ) );
	}

	private static Guid Owner( PlayerController player ) => player.Network.Owner?.Id ?? Guid.Empty;
	internal static IDamageable Vitals( PlayerController player ) =>
		player.GetComponents<IDamageable>().FirstOrDefault( target => target.MaxHealth > 0 );

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || nextCheck > 0 ) return;
		nextCheck = 0.25f;
		if ( GetComponentInParent<MapInstance>() is not { UseMapFromLaunch: true, IsLoaded: true } ) return;
		equipped.RemoveWhere( inventory => !inventory.IsValid() );
		foreach ( var player in Scene.GetAllComponents<PlayerController>() )
		{
			var inventory = player.GetComponentInChildren<BaseInventoryComponent>();
			if ( !inventory.IsValid() || !equipped.Add( inventory ) ) continue;
			PlayerState state = null;
			arrivals?.Remove( Owner( player ), out state );
			Equip( player, inventory, state );
		}
	}

	private void Equip( PlayerController player, BaseInventoryComponent inventory, PlayerState state )
	{
		// The first two entries in the Quake arsenal are the axe and shotgun.
		int guns = state?.Guns ?? 3;
		BaseInventoryItem selected = null;
		for ( int i = 0; i < Weapons.Length; i++ )
		{
			if ( (guns & (1 << i)) == 0 || Weapons[i] is not { } path ) continue;
			var item = inventory.Items.FirstOrDefault( item => Matches( item, path ) ) ?? inventory.Pickup( path );
			if ( i == (state?.Equipped ?? 1) ) selected = item;
		}
		for ( int i = 0; i < AmmoPools.Length; i++ )
		{
			var pool = AmmoPools[i];
			if ( pool is null ) continue;
			int reserve = state?.Ammo is { } ammo && i < ammo.Length ? ammo[i] : inventory.GetAmmo( pool );
			inventory.SetAmmo( pool, Math.Clamp( reserve, i == 0 ? 25 : 0, pool.MaxReserve ) );
		}
		if ( state is not null && Vitals( player ) is { } vitals )
		{
			vitals.Health = Math.Clamp( state.Health, 50, 100 );
			if ( state.Armor > 0 ) player.GetOrAddComponent<Armor>().Equip( state.Grade, state.Armor );
		}
		if ( selected.IsValid() ) inventory.Switch( selected );
	}

	private static bool Matches( BaseInventoryItem item, string path ) =>
		path is not null && string.Equals( item.GameObject.PrefabInstanceSource, path, StringComparison.OrdinalIgnoreCase );
}
