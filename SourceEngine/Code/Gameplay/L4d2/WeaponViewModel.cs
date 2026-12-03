namespace Source1.L4d2;

public sealed class WeaponViewModel : L4d.WeaponViewModel
{
	protected override string ActionLayerActivity( string activity ) => ActionLayer( activity );

	internal static string ActionLayer( string activity )
	{
		// The original hunting rifle retains its L4D shooting activity in L4D2.
		if ( activity == "ACT_VM_PRIMARYATTACK_SNIPER" ) return LayerActivity( activity );
		return activity?.StartsWith( "ACT_VM_" ) == true && !activity.StartsWith( "ACT_VM_IDLE" ) && !activity.EndsWith( "_LAYER" ) ? activity + "_LAYER" : null;
	}
}
