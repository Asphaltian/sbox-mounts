namespace Quake;

partial class MapBuilder
{
	private void AddCopperEffect( GameObject world, BSP.File.ObjectEntry entity )
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName ) { WorldPosition = entity.Position };
		var effect = go.AddComponent<Mods.Copper.PointEffect>();
		effect.Map = runes;
		int count = entity.GetValue<int>( "count" );
		effect.Count = count switch { 0 => 1, -1 => 0, _ => count };
		effect.Cooperative = mode == MatchMode.Cooperative;
		effect.Delay = entity.GetValue<float>( "delay" );
		float wait = entity.GetValue<float>( "wait" );
		effect.Interval = wait == 0 ? 1 : wait;
		effect.Variation = entity.GetValue<float>( "rand" );
		if ( entity.TypeName == "target_telefog" )
		{
			effect.TeleportSounds = TeleportSounds();
			effect.Colors = TeleportColors();
		}
		else
		{
			effect.Damage = entity.GetValue<float>( "dmg" );
			effect.SpritePath = Host.AssetPath( PakDir, "progs/s_explod.spr", "sprite" );
			effect.Sound = Host.AssetPath( PakDir, "sound/weapons/r_exp3.wav", "vsnd" );
		}
		RegisterInput( entity.TargetName, effect, "Quake.Mods.Copper.PointEffect.Activate" );
		RegisterRemoval( entity.TargetName, effect );
	}
}
