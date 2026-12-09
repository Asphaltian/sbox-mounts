namespace Quake;

[Hide]
public sealed class RotatingPickupRenderer : ModelRenderer
{
	internal static ModelRenderer Add( GameObject owner, GameMount mount, Model model )
	{
		const int rotate = 8;
		ModelRenderer renderer = mount.GetByPath( model.ResourcePath ) is AliasModel source && (source.Effects & rotate) != 0
			? owner.AddComponent<RotatingPickupRenderer>()
			: owner.AddComponent<ModelRenderer>();
		renderer.Model = model;
		return renderer;
	}

	protected override void OnPreRender()
	{
		base.OnPreRender();
		if ( !SceneObject.IsValid() ) return;
		var pose = SceneObject.Transform;
		var angles = pose.Rotation.Angles();
		angles.yaw = Time.Now * 100f;
		SceneObject.Transform = pose.WithRotation( angles.ToRotation() );
	}
}
