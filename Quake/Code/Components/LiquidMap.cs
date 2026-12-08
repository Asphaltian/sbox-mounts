namespace Quake;

[Hide]
public sealed partial class LiquidMap : Component
{
	public readonly record struct Node( Vector3 Normal, float Distance, int Front, int Back );
	[Property] public Node[] Nodes { get; set; } = [];
	[Property] public int Root { get; set; } = -1;
	[Property] public BBox Bounds { get; set; }

	public enum Liquid { Dry = -1, Water = -3, Slime = -4, Lava = -5 }

	public Liquid Sample( Vector3 worldPosition )
	{
		var point = WorldTransform.PointToLocal( worldPosition );
		if ( !Bounds.Contains( point ) ) return Liquid.Dry;
		return SampleLocal( Nodes, Root, point );
	}

	internal static Liquid SampleLocal( Node[] nodes, int index, Vector3 point )
	{
		while ( index >= 0 )
		{
			if ( index >= nodes.Length ) return Liquid.Dry;
			ref readonly var node = ref nodes[index];
			int next = Vector3.Dot( point, node.Normal ) >= node.Distance ? node.Front : node.Back;
			if ( next >= index ) return Liquid.Dry;
			index = next;
		}
		return (Liquid)index;
	}
}
