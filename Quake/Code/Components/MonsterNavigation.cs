using Sandbox.Npcs.Layers;

namespace Quake;

[Hide]
public sealed class MonsterNavigation : NavigationLayer
{
	public override void MoveTo( Vector3 target, float stopDistance = 10f, float? speed = null, GameObject faceTarget = null )
	{
		// MoveToTask aims for the nearest point on the bounds, but attack range is origin to origin.
		if ( faceTarget.IsValid() && faceTarget.GetBounds().Contains( target ) )
			target = faceTarget.WorldPosition;

		base.MoveTo( target, stopDistance, speed, faceTarget );
	}
}
