namespace GoldSrc;

public class DayOfDefeatMount : GameMount
{
	internal override GoldSrcSurfaceProfile SurfaceProfile => GoldSrcSurfaceProfile.DayOfDefeat;
	internal override bool IsPlayerStart( string name ) => name is "info_player_allies" or "info_player_axis" or "info_initial_player_allies" or "info_initial_player_axis";
	public override string Ident => "dod";
	public override string Title => "Day of Defeat";
	public override long AppId => 30;
	public override IReadOnlyList<string> GameDirs { get; } = ["dod_hd", "dod"];
}
