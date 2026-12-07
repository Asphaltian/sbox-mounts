using Sandbox;
using Sandbox.Rendering;
using UnrealEngine2.Formats;

namespace UnrealEngine2.Base;

public abstract partial class GameMount
{
	sealed partial class LevelScene
	{
		void AddEnvironment( GameObject world, UnrealZone zone )
		{
			if ( zone.Ambient != Color.Black ) world.AddComponent<AmbientLight>().Color = zone.Ambient;
			if ( !zone.DistanceFog || zone.FogRange.y <= zone.FogRange.x ) return;

			var fog = world.AddComponent<Fog>();
			fog.Mode = FogMode.Distance;
			fog.DistanceMetric = FogDistanceMetric.ViewDepth;
			fog.DistanceRange = zone.FogRange * Host.UnitsToInches;
			fog.ColorSource = FogColorSource.Constant;
			fog.Color = zone.FogColor;
			fog.SunLightingEnabled = false;
		}
	}
}
