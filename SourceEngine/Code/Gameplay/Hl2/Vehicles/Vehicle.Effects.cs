using System;

namespace Source1.Hl2;

public abstract partial class Vehicle
{
	SpotLight _lamp;
	bool _started;
	SoundHandle _transition;

	protected abstract string HeadlightAttachment { get; }
	protected abstract string EngineSound( bool started );
	protected abstract void UpdateSounds( float speed );
	protected abstract void StopSounds();
	protected abstract string ImpactSound( float speed );

	void UpdateEffects()
	{
		if ( Headlights && !_lamp.IsValid() && Renderer.GetAttachmentObject( HeadlightAttachment ) is { IsValid: true } anchor )
		{
			_lamp = anchor.AddComponent<SpotLight>();
			_lamp.LightColor = new Color( 1, 0.94f, 0.84f ) * 14;
			_lamp.Radius = 1800;
			_lamp.ConeOuter = 31;
			_lamp.ConeInner = 24;
			_lamp.Shadows = false;
		}
		if ( _lamp.IsValid() ) _lamp.Enabled = Headlights;

		if ( Running != _started )
		{
			_started = Running;
			Stop( ref _transition );
			if ( EngineSound( Running ) is { } cue ) _transition = PlaySound( cue );
			if ( !Running ) StopSounds();
		}
		if ( Running ) UpdateSounds( Body.Velocity.Dot( WorldRotation.Forward ) / Mph );
	}

	void StopEffects()
	{
		_started = false;
		Stop( ref _transition );
		StopSounds();
		if ( _lamp.IsValid() ) _lamp.Enabled = false;
	}

	protected void Loop( ref SoundHandle loop, string name, float volume, float pitch = 1 )
	{
		if ( volume < 0.01f )
		{
			Stop( ref loop );
			return;
		}
		if ( !loop.IsValid() ) loop = PlaySound( name );
		if ( !loop.IsValid() ) return;
		loop.Volume = volume;
		loop.Pitch = pitch;
	}

	protected static void Stop( ref SoundHandle loop )
	{
		loop?.Stop( 0.08f );
		loop = null;
	}

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Unreliable )]
	void Impact( float speed )
	{
		if ( !Application.IsDedicatedServer ) PlaySound( ImpactSound( speed ) );
	}
}

public sealed partial class Buggy
{
	protected override string HeadlightAttachment => "headlight";
	SoundHandle _engine, _charge, _skid;
	string _engineCue;
	TimeUntil _starting;
	TimeSince _windUp;

	protected override string ImpactSound( float speed ) => speed > 300 ? "ATV_impact_heavy" : "ATV_impact_medium";

	protected override string EngineSound( bool started )
	{
		if ( !started ) return CanRun() ? "ATV_engine_stop" : "ATV_stall_in_water";
		_starting = 4;
		return null;
	}

	// jeep_test.txt assigns one looping sound to each engine state, including startup and turbo.
	string EngineCue( float speed )
	{
		if ( Throttle == 0 )
		{
			if ( _starting > 0 ) return "ATV_engine_start";
			if ( speed > 20 ) return "ATV_throttleoff_fastspeed";
			if ( speed > 4 ) return "ATV_throttleoff_slowspeed";
			return "ATV_engine_idle";
		}
		_starting = 0;
		if ( Boosting ) return "ATV_turbo_on";
		if ( Throttle < 0 ) return "ATV_reverse";
		return (speed / 35) switch
		{
			< 0.05f => "ATV_rev",
			< 0.27f => "ATV_firstgear",
			< 0.5f => "ATV_secondgear",
			< 0.75f => "ATV_thirdgear",
			_ => "ATV_fourthgear"
		};
	}

	protected override void UpdateSounds( float speed )
	{
		var cue = EngineCue( speed );
		if ( cue != _engineCue )
		{
			Stop( ref _engine );
			_engineCue = cue;
		}
		Loop( ref _engine, cue, 0.72f );
		var slip = MathF.Abs( Body.Velocity.Dot( WorldRotation.Left ) );
		Loop( ref _skid, "ATV_skid_normalfriction", ((slip - 100) / 250).Clamp( 0, 1 ) );
		if ( Charging && _charge is null ) _windUp = 0;
		Loop( ref _charge, "Jeep.GaussCharge", Charging ? 1 : 0, 0.5f + 2 * MathF.Min( _windUp / 3, 1 ) );
	}

	protected override void StopSounds()
	{
		Stop( ref _engine );
		Stop( ref _skid );
		Stop( ref _charge );
	}
}

public sealed partial class Airboat
{
	protected override string HeadlightAttachment => "vehicle_headlight";
	SoundHandle _idle, _engine, _fan, _fanFast, _water, _gun;

	protected override string ImpactSound( float speed ) => "Airboat_impact_hard";
	protected override string EngineSound( bool started ) => started ? "Airboat_engine_start" : "Airboat_engine_stop";

	protected override void UpdateSounds( float speed )
	{
		var blend = (MathF.Abs( speed ) / 34).Clamp( 0, 1 );
		Loop( ref _idle, "Airboat_engine_idle", 1 - blend, 1 + blend * 0.5f );
		Loop( ref _engine, "Airboat_engine_fullthrottle", blend, 0.8f + blend * 0.2f );
		Loop( ref _fan, "Airboat_fan_idle", 1 - blend );
		Loop( ref _fanFast, "Airboat_fan_fullthrottle", blend );
		Loop( ref _water, "Airboat_water_fast", InWater ? blend : 0 );
		if ( _gun is not null && !Firing ) PlaySound( "Airboat.FireGunRevDown" );
		Loop( ref _gun, "Airboat.FireGunLoop", Firing ? 1 : 0 );
	}

	protected override void StopSounds()
	{
		Stop( ref _idle );
		Stop( ref _engine );
		Stop( ref _fan );
		Stop( ref _fanFast );
		Stop( ref _water );
		Stop( ref _gun );
	}
}
