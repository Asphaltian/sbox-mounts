using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private void AddParticleField( BSP.File.ObjectEntry entity, BBox bounds )
	{
		var go = new GameObject( true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = bounds.Center, NetworkMode = NetworkMode.Object };
		var field = go.AddComponent<ParticleField>();
		field.Size = bounds.Size;
		int color = entity.GetValue<int>( "color" );
		int band = (color == 0 ? 192 : color) & 248;
		if ( Host.GetPalette( PakDir ) is { Length: >= 768 } palette )
			field.Colors = Enumerable.Range( band, 8 ).Select( i => new Color32( palette[i * 3], palette[i * 3 + 1], palette[i * 3 + 2] ) ).ToArray();
		int count = entity.GetValue<int>( "count" );
		field.Count = count == 0 ? 2 : count;
		if ( (entity.GetValue<int>( "spawnflags" ) & 1) != 0 ) field.RequiredCount = entity.GetValue<int>( "cnt" );
		if ( entity.GetString( "noise" ) is { Length: > 0 } noise ) field.Sound = Host.AssetPath( PakDir, $"sound/{noise}", "vsnd" );
		RegisterInput( entity.TargetName, field, "Quake.Mods.Hipnotic.ParticleField.Activate", passUser: true );
		RegisterRemoval( entity.TargetName, field );
	}
}
