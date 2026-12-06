using GoldSrc.Bsp;
using GoldSrc.HalfLife;
using GoldSrc.Maps;
using static GoldSrc.Maps.MapBuilder;

namespace GoldSrc;

public partial class HalfLifeMount
{
	internal override bool TrySpawnPickup( MapBuilder map, Entity entity )
	{
		var name = entity.ClassName.ToLowerInvariant();
		GameObject go;
		var transform = new Transform( entity.Origin, entity.Rotation );
		if ( name == "world_items" )
		{
			name = entity.GetInt( "type" ) switch
			{
				42 => "item_antidote",
				43 => "item_security",
				44 => "item_battery",
				45 => "item_suit",
				_ => null
			};
			if ( name is null ) return true;
		}
		var itemPath = $"mount://{Ident}/entities/items/{name}.prefab";
		if ( name == "weaponbox" || GetByPath( itemPath ) is SuitItemLoader )
		{
			if ( name == "weaponbox" )
			{
				go = SuitItemLoader.Create( EntityName( entity ), name, map.LoadMountedModel( "models/w_weaponbox.mdl" ) );
				go.WorldTransform = transform;
			}
			else
			{
				if ( PrefabFile.Load( itemPath ) is not { } prefab ) return false;
				go = GameObject.Clone( prefab, transform, startEnabled: false );
				go.Name = EntityName( entity );
			}
			var item = go.GetComponent<MapEntity>( includeDisabled: true );
			if ( item is SuitItem pickupItem ) pickupItem.ShortLogon = (entity.SpawnFlags & 1) != 0;
			if ( name == "weaponbox" && item is SuitItem box )
			{
				foreach ( var (key, value) in entity.KeyValues )
				{
					if ( !int.TryParse( value, out var count ) || count <= 0 || EntityFields.Contains( key ) ) continue;
					var pool = key.ToLowerInvariant() switch { "trip mine" => "tripmines", "satchel charge" => "satchels", _ => key.ToLowerInvariant() };
					var ammoPath = $"mount://{Ident}/ammo/{pool}.ammo";
					if ( GetByPath( ammoPath ) is not null ) box.Ammo[ammoPath] = count;
				}
			}
			item.TargetName = entity.TargetName;
			map.RegisterTarget( entity, item, null, null, null, nameof( MapEntity.Kill ) );
			map.WireTrigger( entity, item );
			go.Enabled = true;
			return true;
		}
		if ( name == "cycler_weapon" )
		{
			go = WeaponCycler.Create( this, entity );
			if ( !go.IsValid() ) return false;
		}
		else
		{
			var path = $"mount://{Ident}/entities/items/{PickupClass( name )}.prefab";
			if ( GetByPath( path ) is not (WeaponPickupLoader or AmmoPickupLoader) || PrefabFile.Load( path ) is not { } pickup ) return false;
			go = GameObject.Clone( pickup, transform, startEnabled: false );
			go.Name = EntityName( entity );
		}
		var marker = go.AddComponent<Relay>();
		marker.TargetName = entity.TargetName;
		map.RegisterTarget( entity, marker, null, null, null, nameof( MapEntity.Kill ) );
		map.WireTrigger( entity, marker );
		go.Enabled = true;
		return true;
	}

	internal static string PickupClass( string name ) => name switch
	{
		"weapon_glock" => "weapon_9mmhandgun",
		"weapon_mp5" => "weapon_9mmar",
		"weapon_python" => "weapon_357",
		"ammo_glockclip" => "ammo_9mmclip",
		"ammo_mp5clip" => "ammo_9mmar",
		"ammo_mp5grenades" => "ammo_argrenades",
		_ => name
	};
}
