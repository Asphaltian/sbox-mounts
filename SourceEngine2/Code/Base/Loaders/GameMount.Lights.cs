using Sandbox;
using System;

namespace SourceEngine2.Base;

abstract partial class GameMount
{
	static void CreateLocalLight( GameObject world, MapLoader.ObjectEntry entity, MapObjects objects )
	{
		var range = entity.GetValue( "range", 1024f );
		if ( range <= 0 ) return;
		var go = Create( world, entity );
		objects.Register( entity, go );
		if ( entity.TypeName is "light_omni" or "light_omni2" )
		{
			var point = go.AddComponent<PointLight>();
			point.Radius = range;
			ConfigureLocalLight( point, entity );
			return;
		}

		// A spot covers the emitting hemisphere of a rectangle. For an orthographic
		// light, frame its footprint at the far plane, without adding another sun.
		var spot = go.AddComponent<SpotLight>();
		spot.Radius = range;
		if ( entity.TypeName == "light_barn" )
		{
			// Fit a circular spot to the sheared barn doors at the far plane.
			var size = entity.GetValue( "size_params", new Vector3( 16, 16, 0.0625f ) );
			var shear = entity.GetValue<Vector2>( "shear" );
			var axis = new Vector3( range, shear.x, shear.y );
			go.LocalRotation *= Rotation.LookAt( axis );
			spot.Radius = axis.Length;
			var extent = new Vector2( size.x, size.y ) * (1 + range * size.z);
			var soft = new Vector2( entity.GetValue( "soft_x", 0.25f ), entity.GetValue( "soft_y", 0.25f ) );
			spot.ConeOuter = Cone( extent );
			spot.ConeInner = Cone( extent * (Vector2.One - soft) );

			// Preserve the projected area of the elliptical aperture.
			float Cone( Vector2 width ) => MathF.Atan2( 0.5f * MathF.Sqrt( width.x * width.y ), spot.Radius ).RadianToDegree();
		}
		else if ( entity.TypeName == "light_rect" )
		{
			spot.ConeInner = 80;
			spot.ConeOuter = 89;
		}
		else if ( entity.TypeName == "light_ortho" )
		{
			var size = new Vector2( entity.GetValue( "orthowidth", range ), entity.GetValue( "orthoheight", range ) );
			spot.ConeOuter = MathF.Atan2( size.Length * 0.5f, range ).RadianToDegree();
			spot.ConeInner = spot.ConeOuter;
		}
		else
		{
			spot.ConeInner = entity.GetValue( "innerconeangle", 45f );
			spot.ConeOuter = entity.GetValue( "outerconeangle", 60f );
		}
		ConfigureLocalLight( spot, entity );
	}

	static void ConfigureLocalLight( Light light, MapLoader.ObjectEntry entity )
	{
		light.LightColor = LightColor( entity );
		light.Shadows = entity.GetValue<int>( "castshadows" ) == 1;
		if ( light is SpotLight spot && entity.GetString( "lightcookie" ) is { } cookie && cookie.StartsWith( "mount://", StringComparison.Ordinal ) )
			spot.Cookie = entity.GetResource<Texture>( "lightcookie" );

		if ( !entity.GetValue( "renderdiffuse", true ) ) light.Contribution &= ~Light.LightContribution.Diffuse;
		if ( entity.GetValue( "renderspecular", 1 ) == 0 ) light.Contribution &= ~Light.LightContribution.Specular;
		if ( entity.GetValue( "rendertransmissive", 1 ) == 0 ) light.Contribution &= ~Light.LightContribution.Transmissive;

		// Newer light entities store fog intensity in stops. Older lights use a linear multiplier.
		var modern = UsesLightUnits( entity );
		var mode = modern ? entity.GetValue<int>( "fog" ) : entity.GetValue( "foglighting", 2 );
		light.FogMode = mode < 2 ? Light.FogInfluence.Disabled :
			mode == 3 || entity.GetValue( "fogshadows", -1 ) == 0 ? Light.FogInfluence.WithoutShadows : Light.FogInfluence.Enabled;
		light.FogStrength = modern ? MathF.Pow( 2, entity.GetValue<float>( "fogstrength" ) ) : entity.GetValue( "fogcontributionstrength", 1f );
	}

	static bool UsesLightUnits( MapLoader.ObjectEntry entity ) => entity.TypeName is "light_omni2" or "light_rect" or "light_barn";

	static Color LinearColor( MapLoader.ObjectEntry entity, string key ) =>
		((Color32)entity.GetValue( key, Color.White )).ToColor( srgb: true );

	static Color LightColor( MapLoader.ObjectEntry entity )
	{
		var brightness = entity.GetValue( "brightness", 1f );
		if ( UsesLightUnits( entity ) )
			brightness = MathF.Pow( 2, brightness ) * entity.GetValue( "brightnessscale", 1f );

		return (LinearColor( entity, "color" ) * brightness).WithAlpha( 1 );
	}
}
