namespace Quake;

internal sealed class MapLoader : SceneLoader<GameMount>
{
	public string PakDir { get; init; }
	public string FileName { get; init; }

	private readonly Skill skill;
	private MapBuilder builder;

	public MapLoader( string pakDir, string fileName, Skill skill = Skill.Normal )
	{
		this.skill = skill;
		PakDir = pakDir;
		FileName = fileName;

		// hide stuff like b_shell1.bsp which isn't a map, it's a model
		string fn = System.IO.Path.GetFileName( FileName );
		Flags = Flags.WithFlag( ResourceFlags.DeveloperOnly, fn.StartsWith( "b_" ) );
	}

	protected override ResourceLoader ResolveChild( string name, out ResourceType type )
	{
		type = ResourceType.Scene;
		if ( skill != Skill.Normal ) return null;
		return name switch
		{
			"easy.scene" => new MapLoader( PakDir, FileName, Skill.Easy ),
			"hard.scene" => new MapLoader( PakDir, FileName, Skill.Hard ),
			"nightmare.scene" => new MapLoader( PakDir, FileName, Skill.Nightmare ),
			_ => null
		};
	}

	protected override void BuildScene()
	{
		builder = new( Host, PakDir, FileName, skill );
		builder.Build();
	}

	protected override void OnSceneUnloaded() => builder = null;
}
