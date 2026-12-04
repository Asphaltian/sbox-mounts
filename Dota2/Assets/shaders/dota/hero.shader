import sbox.surface.v1;

[VertexLayout( VertexLayout.Standard ), ShaderFlag( "NeedsLightProbe" )]
public struct Hero : ISurface
{
	[Srgb, Opacity] Texture2D Color;
	Texture2D Normal;
	Texture2D Masks1;
	Texture2D Masks2;
	Texture2D FresnelWarp;
	[Srgb] Texture2D Detail;
	[Sampler( Filter.Bilinear, Address.Clamp )] SamplerState g_WarpSampler;

	[Feature, ParameterKey( "Masks_1" )] bool HasMasks1;
	[Feature, ParameterKey( "Masks_2" )] bool HasMasks2;
	[Feature, ParameterKey( "Detail" )] bool HasDetail;
	[Feature, ParameterKey( "AlphaTest" ), AlphaTest] bool Cutout;
	[Feature, ParameterKey( "Translucent" ), Blend( BlendMode.Alpha )] bool Translucent;
	[Feature, ParameterKey( "AdditiveBlend" ), Blend( BlendMode.Additive )] bool Additive;
	[Feature, ParameterKey( "RenderBackfaces" ), TwoSided] bool Backfaces;

	float2 TexCoordScale = float2( 1, 1 );
	float2 TexCoordOffset;
	float TexCoordRotation;
	float2 DetailTexCoordScale = float2( 1, 1 );
	float DetailBlendFactor = 1;
	float DetailBlendToFull;
	float SpecularExponent = 32;
	float SpecularScale = 1;
	float SpecularBlendToFull;
	float SpecularExponentBlendToFull;
	float MetalnessBlendToFull;
	float SelfIllumBlendToFull;
	float RimLightScale = 1;
	float3 RimLightColor = float3( 1, 1, 1 );
	float AlphaTestReference = 0.5;
	float OpacityScale = 1;

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		float2 uv = i.Uv * TexCoordScale;
		float angle = radians( TexCoordRotation );
		float2 axis = float2( cos( angle ), sin( angle ) );
		uv = float2( dot( uv, float2( axis.x, -axis.y ) ), dot( uv, axis.yx ) ) + TexCoordOffset;
		float4 color = i.Sample( Color, uv );
		float4 masks1 = HasMasks1 ? i.Sample( Masks1, uv ) : float4( 0, 0, 0, 0 );
		float4 masks2 = HasMasks2 ? i.Sample( Masks2, uv ) : float4( 0, 0, 0, 0 );
		float3 albedo = color.rgb * i.VertexTint.rgb;
		if ( HasDetail )
		{
			float detail = lerp( masks1.r, 1.0, DetailBlendToFull ) * DetailBlendFactor;
			albedo *= lerp( 1.0, 2.0 * i.Sample( Detail, uv * DetailTexCoordScale ).rgb, detail );
		}

		float3 normalTs = ComputeNormalFromRGTexture( i.Sample( Normal, uv ).ag );
		o.Normal = TransformNormal( normalTs, i.Normal, i.TangentU, i.TangentV );
		float facing = saturate( dot( o.Normal, i.View ) );
		float3 warp = i.Sample( FresnelWarp, float2( facing, 0.5 ), g_WarpSampler ).rgb;
		float exponent = SpecularExponent * lerp( masks2.a, 1.0, SpecularExponentBlendToFull );
		o.Roughness = pow( 2.0 / ( 2.0 + max( 0.0, exponent ) ), 0.25 );
		o.SpecularScale = SpecularScale * lerp( masks2.r, 1.0, SpecularBlendToFull ) * warp.b;
		o.Metalness = lerp( masks1.b, 1.0, MetalnessBlendToFull );
		float glow = lerp( masks1.a, 1.0, SelfIllumBlendToFull );
		o.Albedo = albedo;
		o.DiffuseScale = 1.0 - glow;
		o.Emission = albedo * glow + RimLightColor * ( warp.r * masks2.g * RimLightScale );
		o.Opacity = i.VertexTint.a * ( Cutout || Translucent ? color.a : 1.0 ) * OpacityScale;
		o.AlphaTestReference = AlphaTestReference;
		o.Coverage = Cutout && color.a < AlphaTestReference ? 0.0 : 1.0;
		o.Additive = Additive;
	}
};
