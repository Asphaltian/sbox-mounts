namespace Quake.Mods.Copper;

[Hide]
public sealed class CampaignDifficulty : Component
{
	[Property] public CampaignKeys Keys { get; set; }
	[Property] public LiquidMap Liquids { get; set; }
	[Property] public Skill Current { get; set; }

	internal void Select( Skill skill )
	{
		Current = skill;
		foreach ( var player in Scene.GetAllComponents<PlayerController>() ) ApplyHealth( player );
	}

	internal void ApplyHealth( PlayerController player )
	{
		if ( CampaignLoadout.Vitals( player ) is not { Health: > 0 } health ) return;
		player.GetOrAddComponent<PlayerHealth>().Difficulty = this;
		float maximum = Current == Skill.Nightmare ? 50 : 100;
		// IDamageable exposes the getter. The sandbox player exposes the writable property.
		if ( health.MaxHealth != maximum )
		{
			var property = TypeLibrary.GetType( health.GetType() )?.GetProperty( nameof( health.MaxHealth ) );
			if ( property is { CanWrite: true } ) property.SetValue( health, maximum );
		}
		health.Health = maximum;
	}
}
