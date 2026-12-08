using Sandbox.Animation;

namespace Quake;

internal sealed class DogPrefab( string game ) : MonsterPrefab( game, "progs/dog.mdl", "Rottweiler", 392 / 1.2f, 80, 32 )
{
	protected override void Configure( GameObject go, SkinnedModelRenderer renderer, string path, string game )
	{
		var dog = go.AddComponent<Dog>();
		dog.Renderer = renderer;
		dog.DisplayName = "Rottweiler";
		dog.Health = dog.MaxHealth = 25;
		Graph Clip( string name ) => Graph.Load( $"{path}/{name}.ag" );
		dog.Idle = renderer.Animation.Graph = Clip( "stand.loop" );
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
		jaws.Npc = new() { MaxRange = 150, BurstMin = 1, BurstMax = 1, RestMin = 0, RestMax = 0 };
		dog.Weapon = jaws;
		dog.Contact = go.AddComponent<LeapContact>();
		dog.Contact.Monster = dog;
		dog.Contact.Speed = 300;
		dog.Contact.Damage = 10;
	}
}
