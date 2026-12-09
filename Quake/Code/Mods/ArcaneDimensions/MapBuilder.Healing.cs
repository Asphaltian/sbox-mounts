namespace Quake;

partial class MapBuilder
{
	private void AddHealingPool( GameObject go, BSP.File.ObjectEntry entity )
	{
		var pool = go.AddComponent<Mods.ArcaneDimensions.HealingPool>();
		const string methods = "Quake.Mods.ArcaneDimensions.HealingPool";
		pool.Field = go.GetComponent<BoxCollider>();
		float capacity = entity.GetValue<float>( "max_health" );
		pool.Capacity = capacity == 0 ? 50 : capacity;
		pool.Remaining = pool.Capacity;
		float amount = entity.GetValue<float>( "healamount" );
		pool.Amount = amount < 1 ? 10 : amount;
		if ( pool.Capacity > 0 ) pool.Amount = System.MathF.Min( pool.Amount, pool.Capacity );
		float wait = entity.GetValue<float>( "wait" );
		pool.Interval = wait == 0 ? 1 : wait;
		int flags = entity.GetValue<int>( "spawnflags" );
		pool.Active = (flags & 64) == 0;
		if ( (flags & 2) != 0 ) AddPoolBubbles( go, entity, pool );
		float lip = entity.GetValue<float>( "lip" );
		if ( lip == 0 ) pool.HealMessage = entity.GetString( "message" ) ?? "You feel the effects of the healing pool";
		if ( lip < 2 ) pool.EmptyMessage = entity.GetString( "message2" ) ?? "The Healing Pool has expired!";
		string sample = entity.GetValue<int>( "sounds" ) switch
		{
			2 => "items/health1.wav", 3 => "items/r_item2.wav", 4 => "items/itembk2.wav",
			_ => "items/r_item1.wav"
		};
		pool.Sound = Host.AssetPath( PakDir, $"sound/{sample}", "vsnd" );
		float volume = entity.GetValue<float>( "volume" );
		pool.Volume = volume is > 0 and <= 1 ? volume : 1;
		Wire( entity.GetString( "target" ), null, 0, action => pool.OnFirstHeal = action );
		Wire( entity.GetString( "target2" ), null, 0, action => pool.OnEmpty = action );
		RegisterInput( entity.TargetName, pool, methods + ".Toggle" );
		RegisterReset( entity.TargetName, pool, methods + ".Refill" );
		RegisterStateTarget( entity.TargetName, pool, methods );
		RegisterRemoval( entity.TargetName, pool );
	}

	private void AddPoolBubbles( GameObject go, BSP.File.ObjectEntry entity, Mods.ArcaneDimensions.HealingPool pool )
	{
		string style = entity.GetValue<int>( "style" ) switch
		{
			1 => "grey", 2 => "brnd1", 4 => "grn1", 5 => "red1", 6 => "brnd2",
			7 => "pinkyel", 8 => "brnl1", 9 => "purp1", 10 => "purp2", 11 => "brnl2",
			12 => "grn2", 13 => "yellow", 14 => "blue2", 15 => "red2", _ => "blue1"
		};
		var path = Host.AssetPath( PakDir, $"progs/s_bubble_{style}.spr", "sprite" );
		if ( path is null && style == "yellow" ) path = Host.AssetPath( PakDir, "progs/s_bubble_yell.spr", "sprite" );
		if ( path is null ) return;
		go.NetworkMode = NetworkMode.Object;
		var bubbles = go.AddComponent<Mods.ArcaneDimensions.PoolBubbles>();
		bubbles.Pool = pool;
		bubbles.Sprite = GameResource.Load<Sprite>( path );
		bubbles.Size = go.GetComponent<BoxCollider>().Scale;
		float height = entity.GetValue<float>( "height" );
		bubbles.Height = System.MathF.Max( 64, height == 0 ? bubbles.Size.z : height );
		int count = entity.GetValue<int>( "count" );
		bubbles.Limit = count == 0 ? 5 : count;
		float rate = entity.GetValue<float>( "yaw_speed" );
		bubbles.Interval = rate > 0 ? rate : 0.5f;
	}
}
