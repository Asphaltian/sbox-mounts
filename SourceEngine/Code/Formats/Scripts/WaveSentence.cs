using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Source1;

/// <summary>The timed phonemes and emphasis curve in a Source wave's VDAT sentence.</summary>
internal sealed class WaveSentence
{
	internal readonly record struct Phoneme( int Code, float Start, float End );
	internal readonly record struct Sample( float Time, float Value );
	internal float Duration { get; set; }
	internal Phoneme[] Phonemes { get; private init; }
	internal Sample[] Emphasis { get; private init; }

	internal static readonly ConditionalWeakTable<SoundFile, WaveSentence> BySound = new();

	internal static WaveSentence Read( ReadOnlySpan<byte> data )
	{
		var lines = Encoding.Latin1.GetString( data ).AsSpan().EnumerateLines();
		if ( !lines.MoveNext() || !lines.Current.Trim().SequenceEqual( "VERSION 1.0" ) ) return null;
		var phonemes = new List<Phoneme>();
		var emphasis = new List<Sample>();
		string section = null;
		var depth = 0;
		while ( lines.MoveNext() )
		{
			var line = lines.Current.Trim().ToString();
			if ( line.Length == 0 ) continue;
			if ( line == "{" ) { depth++; continue; }
			if ( line == "}" ) { depth--; continue; }
			if ( depth == 0 ) { section = line; continue; }
			if ( !(section == "WORDS" && depth == 2 || section == "EMPHASIS" && depth == 1) ) continue;
			var fields = line.Split( (char[])null, StringSplitOptions.RemoveEmptyEntries );
			if ( section == "WORDS" && fields.Length == 5 && int.TryParse( fields[0], out var code )
				&& Number( fields[2], out var start ) && Number( fields[3], out var end ) && end >= start )
				phonemes.Add( new( code, start, end ) );
			else if ( section == "EMPHASIS" && fields.Length == 2 && Number( fields[0], out var time ) && Number( fields[1], out var value ) )
				emphasis.Add( new( time, value ) );
		}
		return phonemes.Count == 0 ? null : new() { Phonemes = phonemes.ToArray(), Emphasis = emphasis.ToArray() };
	}

	internal float Intensity( float time )
	{
		if ( Emphasis.Length == 0 ) return 0.5f;
		Sample At( int i ) => i < 0 ? new( 0, 0.5f ) : i >= Emphasis.Length ? new( Duration, 0.5f ) : Emphasis[i];
		int end = 0;
		while ( end < Emphasis.Length && Emphasis[end].Time < time ) end++;
		var a = At( end - 2 ).Value;
		var b = At( end - 1 );
		var c = At( end );
		var d = At( end + 1 ).Value;
		var t = Math.Clamp( (time - b.Time) / Math.Clamp( c.Time - b.Time, 0.01f, 1f ), 0f, 1f );
		// Source splines between emphasis keys, with neutral samples at either end of the wave.
		return Math.Clamp( b.Value + 0.5f * t * (c.Value - a + t * (2*a - 5*b.Value + 4*c.Value - d
			+ t * (3*(b.Value - c.Value) + d - a))), 0f, 1f );
	}

	static bool Number( string text, out float value ) =>
		float.TryParse( text, NumberStyles.Float, CultureInfo.InvariantCulture, out value ) && float.IsFinite( value );
}
