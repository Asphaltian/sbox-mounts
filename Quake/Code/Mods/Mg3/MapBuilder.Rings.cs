using Quake.Mods.MachineGames;
using Quake.Mods.Mg3;

namespace Quake;

partial class MapBuilder
{
	private void AddRing( BSP.File.ObjectEntry entity, GameObject world )
	{
		bool gold = entity.TypeName == "item_draught_insight";
		string file = gold ? "progs/gold_ring.mdl" : "progs/onyx_ring.mdl";
		if ( Host.AssetPath( PakDir, file, "vmdl" ) is not { } path || Model.Load( path ) is not { IsError: false } model ) return;
		int flags = entity.GetValue<int>( "spawnflags" );
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldTransform = entity.Transform, NetworkMode = NetworkMode.Object };
		var ring = go.AddComponent<Ring>();
		var pickup = ring.Pickup = new GameObject( go, true, "Ring" );
		pickup.AddComponent<ModelRenderer>().Model = model;
		var hull = pickup.AddComponent<BoxCollider>();
		hull.Scale = new Vector3( 32, 32, 56 );
		hull.Center = Vector3.Up * 4;
		hull.IsTrigger = true;
		if ( (flags & 1) != 0 && entity.GetString( "target" ) is { Length: > 0 } target )
		{
			var portal = pickup.AddComponent<Teleporter>();
			portal.PlayersOnly = true;
			portal.Colors = TeleportColors();
			portal.Sounds = TeleportSounds();
			portals.Add( (portal, target) );
			Wire( entity, action => portal.OnTeleport = action );
		}
		else
		{
			var portal = pickup.AddComponent<OffsetTeleport>();
			float height = entity.GetValue<float>( "height" );
			portal.Height = height == 0 ? (gold ? -2048 : 2048) : height;
			portal.Colors = TeleportColors();
			portal.Sounds = TeleportSounds();
		}
		var fx = new GameObject( pickup, true, "Ring effects" ) { LocalPosition = Vector3.Up * 8 };
		var shell = fx.AddComponent<AmbientParticles>();
		shell.Pattern = AmbientParticles.Shape.Shell;
		shell.Radius = 48;
		shell.Jitter = 0.1f;
		shell.Colors = PaletteBurst.Colors( Host.GetPalette( PakDir ), 0, 8 );
		if ( (flags & 4) != 0 )
		{
			pickup.Enabled = false;
			ring.RevealSound = Host.AssetPath( PakDir, "sound/items/itembk2.wav", "vsnd" );
			RegisterInput( entity.TargetName, ring, "Quake.Mods.Mg3.Ring.Reveal" );
		}
		else AddAmbientSound( fx, "sound/ambience/hum1.wav", 0.7f, 3 );
		RegisterRemoval( entity.TargetName, ring );
	}
}
