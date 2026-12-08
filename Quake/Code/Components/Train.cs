namespace Quake;

[Hide]
public sealed class Train : Component
{
	public readonly record struct Stop( Vector3 Position, float Wait );

	[Property] public Stop[] Route { get; set; }
	[Property] public int LoopTo { get; set; } = -1;
	[Property] public float Speed { get; set; } = 100;
	[Property] public bool RestartAtEnd { get; set; }
	[Property] public bool Automatic { get; set; }
	[Property] public SoundEvent MoveSound { get; set; }
	[Property] public SoundEvent StopSound { get; set; }

	private bool running;
	private bool moving;
	private int index;
	private TimeUntil depart;
	private SoundHandle sound;

	protected override void OnStart()
	{
		if ( Automatic ) Activate();
	}

	public void Activate() => TryStart();

	internal bool TryStart()
	{
		if ( !Networking.IsHost || running || !Enabled || Route is not { Length: > 0 } ) return false;
		running = true;
		depart = Automatic ? 0.1f : 0;
		return true;
	}

	protected override void OnFixedUpdate()
	{
		if ( !running || depart > 0 ) return;
		if ( !moving )
		{
			index = index + 1 < Route.Length ? index + 1 : LoopTo;
			if ( (uint)index >= Route.Length )
			{
				Enabled = false;
				return;
			}
			moving = true;
			if ( MoveSound is not null ) Play( true );
		}

		var stop = Route[index];
		var delta = stop.Position - WorldPosition;
		var step = Speed * Time.Delta;
		if ( delta.LengthSquared > step * step )
		{
			WorldPosition += delta.Normal * step;
			return;
		}
		WorldPosition = stop.Position;
		moving = false;
		depart = stop.Wait == 0 ? 0.1f : stop.Wait;
		if ( stop.Wait != 0 && StopSound is not null ) Play( false );
		if ( RestartAtEnd && index == Route.Length - 1 )
		{
			index = 0;
			running = false;
		}
		else if ( stop.Wait < 0 ) Enabled = false;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	private void Play( bool move )
	{
		if ( Application.IsHeadless ) return;
		sound?.Stop();
		sound = GameObject.PlaySound( move ? MoveSound : StopSound );
	}

	protected override void OnDestroy() => sound?.Stop();
}
