using Quake.Mods.Hipnotic;

namespace Quake;

partial class MapBuilder
{
	private Exploder AddHipnoticExploder( BSP.File.ObjectEntry entity, GameObject world )
	{
		var blast = CreateExploder<Exploder>( entity, world );
		float damage = entity.GetValue<float>( "dmg" );
		blast.Damage = damage == 0 ? 120 : System.MathF.Max( 0, damage );
		blast.Sound = Host.AssetPath( PakDir, blast.Damage < 120 ? "sound/misc/shortexp.wav" : "sound/misc/longexpl.wav", "vsnd" );
		float volume = entity.GetValue<float>( "volume" );
		blast.Volume = volume == 0 ? 1 : volume;
		float attenuation = entity.GetValue<float>( "speed" );
		blast.Attenuation = attenuation == 0 ? 1 : attenuation;
		blast.Particles = (entity.GetValue<int>( "spawnflags" ) & 1) != 0;
		return blast;
	}

	private T CreateExploder<T>( BSP.File.ObjectEntry entity, GameObject world, bool fireTargets = true ) where T : Exploder, new()
	{
		var go = new GameObject( world, true, entity.TargetName ?? entity.TypeName )
			{ WorldPosition = entity.Position, NetworkMode = NetworkMode.Object };
		var blast = go.AddComponent<T>();
		blast.Delay = entity.GetValue<float>( "delay" );
		blast.Sprite = Host.AssetPath( PakDir, "progs/s_explod.spr", "sprite" );
		RegisterInput( entity.TargetName, blast, "Quake.Mods.Hipnotic.Exploder.Activate", passUser: true );
		RegisterRemoval( entity.TargetName, blast );
		if ( fireTargets ) Wire( entity.GetString( "target" ), entity.GetString( "killtarget" ), 0, action => blast.OnExplode = action );
		return blast;
	}
}
