namespace Quake;

partial class MapBuilder
{
	private readonly List<(string Group, Vector3 Center, float Speed)> tossWaves = [];

	private void AddTossBrush( GameObject go, BSP.File.ObjectEntry entity, Vector3 center, Vector3 size, int flags )
	{
		go.NetworkMode = NetworkMode.Object;
		var toss = go.AddComponent<Mods.MachineGames.TossBrush>();
		var direction = entity.GetValue<Vector3>( "movedir" );
		toss.Velocity = direction == Vector3.Zero ? Vector3.Up * 200 : direction;
		toss.Variation = entity.GetValue<Vector3>( "dest" );
		toss.Hull = Vector3.Max( size - new Vector3( 8, 8, 0 ), Vector3.One );
		toss.Delay = entity.GetValue<float>( "delay" );
		toss.Bounce = (flags & 4) == 0;
		toss.RemoveAtRest = (flags & 2) != 0;
		toss.MinimumTravel = (flags & 8) != 0 ? 64 : 0;
		if ( entity.GetString( "noise" ) is { Length: > 0 } noise )
			toss.SoundPath = Host.AssetPath( PakDir, $"sound/{noise}", "vsnd" );

		if ( (flags & 1) != 0 )
		{
			var speed = entity.GetValue<float>( "speed" );
			tossWaves.Add( (entity.TargetName, center, speed == 0 ? 200 : speed) );
		}
		else if ( toss.Delay == 0 )
		{
			wiring.Add( () =>
			{
				float earliest = float.PositiveInfinity;
				foreach ( var wave in tossWaves )
					if ( wave.Group == entity.TargetName )
						earliest = System.MathF.Min( earliest, wave.Center.Distance( center ) / wave.Speed );
				if ( float.IsFinite( earliest ) ) toss.Delay = earliest;
			} );
		}
		RegisterInput( entity.TargetName, toss, "Quake.Mods.MachineGames.TossBrush.Activate" );
	}
}
