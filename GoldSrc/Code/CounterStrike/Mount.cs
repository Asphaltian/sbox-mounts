namespace GoldSrc;

public class CounterStrikeMount : GameMount
{
	internal override GoldSrcSurfaceProfile SurfaceProfile => GoldSrcSurfaceProfile.CounterStrike;
	internal override bool IsPlayerStart( string name ) => name == "info_vip_start";
	public override string Ident => "cstrike";
	public override string Title => "Counter-Strike";
	public override long AppId => 10;
	public override IReadOnlyList<string> GameDirs { get; } = ["cstrike_hd", "cstrike"];
}

public class ConditionZeroMount : CounterStrikeMount
{
	public override string Ident => "czero";
	public override string Title => "Counter-Strike: Condition Zero";
	public override long AppId => 80;
	public override IReadOnlyList<string> GameDirs { get; } = ["czero_hd", "czero"];
}
