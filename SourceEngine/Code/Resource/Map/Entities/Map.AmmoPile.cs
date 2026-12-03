namespace Source1;

partial class MapLoader
{
	private sealed class AmmoPileLoader : PropEntityLoader
	{
		protected override MapProp Read( MapEntity entity )
		{
			var prop = base.Read( entity );
			return string.IsNullOrWhiteSpace( prop.Model ) ? prop with { Model = "models/props/terror/ammo_stack.mdl" } : prop;
		}

		protected override Component Configure( MapEntity entity, GameObject instance )
		{
			MakeNetworkRoot( instance );
			if ( entity.Integer( "solid", 6 ) == 0 )
			{
				var trigger = instance.AddComponent<ModelCollider>();
				trigger.IsTrigger = true;
				trigger.Static = true;
				trigger.Model = instance.GetComponent<ModelRenderer>().Model;
			}
			return instance.AddComponent<L4d2.AmmoPile>();
		}
	}
}
