using Sandbox.Animation;

namespace Quake;

internal class DogPrefab( string game, string model = "progs/dog.mdl", string title = "Rottweiler" ) : MonsterPrefab( game, model, title, 392 / 1.2f, 80, 32 )
{
	protected virtual Dog CreateDog( GameObject go ) => go.AddComponent<Dog>();
	protected virtual LeapContact CreateContact( GameObject go ) => go.AddComponent<LeapContact>();

	protected virtual string Sequence( string name ) => name;

	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		var dog = CreateDog( go );
		dog.Renderer = renderer;
		dog.DisplayName = title;
		dog.Health = dog.MaxHealth = 25;
		dog.EyeHeight = 49;
		Graph Clip( string name ) => Graph.Load( $"{path}/{Sequence( name )}.ag" );
		dog.Idle = renderer.Animation.Graph = Clip( "stand.loop" );
		dog.Walk = Clip( "walk.loop" );
		dog.Run = Clip( "run.loop" );
		dog.Bite = Clip( "attack" );
		dog.Leap = Clip( "leap" );
		dog.Pain = Clip( "pain" );
		dog.LongPain = Clip( "painb" );
		dog.Death = Clip( "death" );
		dog.DeathC = Clip( "deathb" );
		dog.Gibs = new[] { "h_dog", "gib3", "gib3", "gib3" }.Select( name => Host.AssetPath( game, $"progs/{name}.mdl", "vmdl" ) ).ToArray();
		string Sound( string name ) => Host.AssetPath( game, $"sound/{name}.wav", "vsnd" );
		dog.BiteSound = Sound( "dog/dattack1" );
		dog.PainSound = Sound( "dog/dpain1" );
		dog.DeathSound = Sound( "dog/ddeath" );
		dog.GibSound = Sound( "player/udeath" );
		var jaws = new GameObject( go, true, "Jaws" ).AddComponent<DogJaws>();
		jaws.UsesAmmo = jaws.UsesClips = false;
		jaws.PrimaryDelay = 0.8f;
		// Combat movement closes to 80% of this range before choosing an attack.
		jaws.Npc = new() { MaxRange = 150 / 0.8f, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		dog.Weapon = jaws;
		dog.Contact = CreateContact( go );
		dog.Contact.Monster = dog;
		dog.Contact.Speed = 300;
		dog.Contact.Damage = 10;
	}
}
