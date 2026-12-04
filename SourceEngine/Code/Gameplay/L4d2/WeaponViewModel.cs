namespace Source1.L4d2;

public sealed class WeaponViewModel : L4d.WeaponViewModel
{
	[Property] public string[] MeleeActivities { get; set; }
	internal override bool UsesAdditiveActions => MeleeActivities is { Length: > 0 };

	SourceModelSequenceData[][] _swings = [];
	int _nextSwing;

	protected override IEnumerable<(string Name, bool Loop)> InteractionClips( ModelSequences sequences )
	{
		foreach ( var clip in base.InteractionClips( sequences ) ) yield return clip;
		if ( MeleeActivities is not { Length: > 0 } ) yield break;
		var clips = Renderer.Model.AnimationClips();
		_swings = MeleeActivities.Select( activity =>
		{
			var preferred = sequences.Get( Melee.FindAction( sequences, activity ) );
			return sequences.WithActivity( activity ).Where( s => preferred is not null && s.Delta == preferred.Delta
				&& s.ActivityModifiers.SequenceEqual( preferred.ActivityModifiers ) && clips.ContainsKey( s.Name ) ).ToArray();
		} ).Where( choices => choices.Length > 0 ).ToArray();
		yield return (Melee.FindAction( sequences, "ACT_VM_SECONDARYATTACK" ), false);
		_nextSwing = 0;
		foreach ( var variant in _swings.SelectMany( choices => choices ) ) yield return (variant.Name, false);
	}

	internal override void PlayShove( ModelSequences sequences )
	{
		var clip = UsesAdditiveActions ? Melee.FindAction( sequences, "ACT_VM_SECONDARYATTACK" ) : sequences.FindActivity( "ACT_VM_MELEE" + ActivitySuffix );
		if ( clip is not null && !TryInterruptReload( clip ) ) OnThrow( clip );
	}

	public override void OnAttack( Vector3? hitPoint = null, Vector3? origin = null )
	{
		if ( _swings.Length == 0 )
		{
			base.OnAttack( hitPoint, origin );
			return;
		}

		PlayMeleeSwing( PickSequence( _swings[_nextSwing] ) );
		_nextSwing = (_nextSwing + 1) % _swings.Length;
	}

	protected override string ActionLayerActivity( string activity ) => ActionLayer( activity );

	internal static string ActionLayer( string activity )
	{
		// The original hunting rifle retains its L4D shooting activity in L4D2.
		if ( activity == "ACT_VM_PRIMARYATTACK_SNIPER" ) return LayerActivity( activity );
		return activity?.StartsWith( "ACT_VM_" ) == true && !activity.StartsWith( "ACT_VM_IDLE" ) && !activity.EndsWith( "_LAYER" ) ? activity + "_LAYER" : null;
	}
}
