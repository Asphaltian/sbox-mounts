using System;

namespace Quake;

partial class MapBuilder
{
	private readonly List<Action> wiring = [];
	private readonly Dictionary<string, List<Component>> removals = new( StringComparer.Ordinal );
	private readonly Dictionary<string, List<(Component Target, string Method, bool PassUser)>> inputs = new( StringComparer.Ordinal );

	private void RegisterRemoval( string name, Component target )
	{
		if ( string.IsNullOrEmpty( name ) || !target.IsValid() ) return;
		if ( !removals.TryGetValue( name, out var list ) ) removals[name] = list = [];
		list.Add( target );
	}

	private void RegisterInput( string name, Component target, string method, bool passUser = false )
	{
		if ( string.IsNullOrEmpty( name ) ) return;
		if ( !inputs.TryGetValue( name, out var list ) ) inputs[name] = list = [];
		list.Add( (target, method, passUser) );
	}

	private void Wire( Quake.BSP.File.ObjectEntry entity, Action<Doo> assign, float travelTime = 0 )
	{
		Wire( entity.GetString( "target" ), entity.GetString( "killtarget" ), travelTime + MathF.Max( 0, entity.GetValue<float>( "delay" ) ), assign, entity.TypeName == "item_hornofconjuring" );
	}

	private void Wire( string name, string kill, float delay, Action<Doo> assign, bool conjure = false )
	{
		if ( string.IsNullOrEmpty( name ) && string.IsNullOrEmpty( kill ) ) return;
		wiring.Add( () =>
		{
			var blocks = new List<Doo.Block>();
			if ( kill is not null && removals.TryGetValue( kill, out var victims ) )
			{
				foreach ( var victim in victims )
				{
					victim.GameObject.NetworkMode = NetworkMode.Object;
					blocks.Add( Invoke( victim, "Sandbox.Component.DestroyGameObject" ) );
				}
			}
			if ( (string.IsNullOrEmpty( kill ) || machineCampaign || mg3Campaign) && name is not null && inputs.TryGetValue( name, out var targets ) )
				blocks.AddRange( targets.Select( t => conjure && t.Target is Mods.Hipnotic.Spawner
					? Invoke( t.Target, "Quake.Mods.Hipnotic.Spawner.Conjure", true )
					: Invoke( t.Target, t.Method, t.PassUser ) ) );
			if ( blocks.Count == 0 ) return;
			if ( delay > 0 ) blocks.Insert( 0, new Doo.DelayBlock { Seconds = new Doo.LiteralExpression { LiteralValue = delay } } );
			assign( new Doo { Body = blocks } );
		} );
	}

	private static Doo.InvokeBlock Invoke( Component component, string member, bool passUser = false ) => new Doo.InvokeBlock
	{
		InvokeType = Doo.InvokeType.Member,
		TargetComponent = new Doo.TargetComponent
		{
			Type = Doo.TargetComponent.TargetType.Direct,
			ComponentValue = component
		},
		Member = member,
		Arguments = passUser ? [new Doo.VariableExpression { VariableName = "user" }] : null
	};
}
