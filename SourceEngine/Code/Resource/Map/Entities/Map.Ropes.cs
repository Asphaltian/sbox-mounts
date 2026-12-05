using System;

namespace Source1;

partial class MapLoader
{
	private sealed class RopeEntityLoader : EntityLoader
	{
		public override void Load( EntityBuilder builder, MapEntity entity ) => builder.BuildRope( entity );
	}

	private sealed partial class EntityBuilder
	{
		private ILookup<string, MapEntity> ropeTargets;
		private readonly record struct CableSurface( Texture Texture, bool Translucent, bool Additive, float Alpha );
		private readonly Dictionary<string, CableSurface> ropeSurfaces = new( StringComparer.OrdinalIgnoreCase );

		public void BuildRope( MapEntity entity )
		{
			var next = entity.Get( "NextKey" );
			if ( string.IsNullOrWhiteSpace( next ) ) return;
			ropeTargets ??= bsp.Entities.ToLookup( e => e.Get( "targetname", "" ), StringComparer.OrdinalIgnoreCase );
			var target = ropeTargets[next].FirstOrDefault();
			if ( target is null ) return;

			var start = entity.Vector( "origin" );
			var delta = target.Vector( "origin" ) - start;
			var width = entity.Number( "Width", 2 );
			if ( delta.Length < 0.001f || width <= 0 ) return;
			var path = VmtFile.NormalizePath( entity.Get( "RopeMaterial", "cable/cable" ), ".vmt" );
			if ( !ropeSurfaces.TryGetValue( path, out var surface ) )
			{
				if ( owner.Host.GetContentPath( path, owner.ContentRoot ) is null ) return;
				var vmt = VmtFile.Load( path, file => owner.Host.OpenContentFile( file, owner.ContentRoot ) );
				var parameters = new VmtParameters( VmtFile.SelectParameters( vmt ), path );
				var name = parameters.String( "$basetexture" );
				if ( string.IsNullOrWhiteSpace( name ) ) return;
				var resource = owner.Host.GetContentPath( VmtFile.NormalizePath( name, ".vtf" ), owner.ContentRoot );
				if ( resource is null ) return;
				var texture = Texture.Load( $"{resource}.vtex", false );
				if ( !texture.IsValid() ) return;
				surface = new( texture, parameters.Boolean( "$translucent" ), parameters.Boolean( "$additive" ), Math.Clamp( parameters.Float( "$alpha", 1 ), 0, 1 ) );
				ropeSurfaces.Add( path, surface );
			}

			var go = new GameObject( World, false, entity.Get( "targetname", "cable" ) );
			go.LocalPosition = start;
			var line = go.AddComponent<LineRenderer>();
			line.UseVectorPoints = true;
			go.AddComponent<SourceMapCable>().LocalPoints = HangingCable( delta, entity.Number( "Slack" ) );
			line.Width = width;
			line.Opaque = !surface.Translucent && !surface.Additive && surface.Alpha == 1;
			line.Additive = surface.Additive;
			line.Color = Color.White.WithAlpha( surface.Alpha );
			line.Lighting = true;
			line.CastShadows = line.Opaque && (entity.Integer( "effects" ) & 16) == 0;
#pragma warning disable CS0618
			line.Texturing = line.Texturing with
			{
				Texture = surface.Texture,
				WorldSpace = true,
				UnitsPerTexture = Math.Max( 0.1f, entity.Number( "TextureScale", 4 ) ) * surface.Texture.Height / 4,
				Scroll = entity.Number( "ScrollSpeed" )
			};
#pragma warning restore CS0618
			go.Enabled = true;
		}

		private static List<Vector3> HangingCable( Vector3 delta, float slack )
		{
			// Source stores integer chord length and subtracts 100 units from authored slack.
			double length = (int)delta.Length + slack - 100;
			double horizontal = Math.Sqrt( (double)delta.x * delta.x + (double)delta.y * delta.y );
			if ( length <= delta.Length || horizontal < 0.001 ) return [Vector3.Zero, delta];

			// Solve the catenary from the endpoint separation, elevation and free length.
			double ratio = Math.Sqrt( length * length - (double)delta.z * delta.z ) / horizontal;
			double low = 0, high = 1;
			while ( Math.Sinh( high ) / high < ratio ) high *= 2;
			for ( int i = 0; i < 32; i++ )
			{
				var mid = (low + high) * 0.5;
				if ( Math.Sinh( mid ) / mid < ratio ) low = mid;
				else high = mid;
			}
			double a = horizontal / (low + high);
			double center = horizontal * 0.5 - a * Math.Atanh( delta.z / length );
			double offset = Math.Cosh( center / a );
			List<Vector3> points = [Vector3.Zero];
			for ( int i = 1; i < 32; i++ )
			{
				var t = i / 32f;
				points.Add( new Vector3( delta.x * t, delta.y * t, (float)(a * (Math.Cosh( (horizontal * t - center) / a ) - offset)) ) );
			}
			points.Add( delta );
			return points;
		}
	}
}
