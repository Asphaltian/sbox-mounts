namespace Quake;

public enum ArmorGrade { Green, Yellow, Red }

internal static class ArmorGrades
{
	internal const string Model = "progs/armor.mdl";
	internal static string Item( this ArmorGrade grade ) => $"items/armor_{grade.ToString().ToLowerInvariant()}.prefab";
	internal static int Capacity( this ArmorGrade grade ) => grade switch { ArmorGrade.Red => 200, ArmorGrade.Yellow => 150, _ => 100 };
	internal static float Absorption( this ArmorGrade grade ) => grade switch { ArmorGrade.Red => 0.8f, ArmorGrade.Yellow => 0.6f, _ => 0.3f };
}

[Hide]
public sealed class Armor : Component
{
	[Sync( SyncFlags.FromHost )] public ArmorGrade Grade { get; private set; }
	[Sync( SyncFlags.FromHost )] public int Points { get; private set; }

	internal bool CanReplace( ArmorGrade grade ) => Grade.Absorption() * Points < grade.Absorption() * grade.Capacity();

	internal void Equip( ArmorGrade grade, int? points = null )
	{
		Grade = grade;
		Points = System.Math.Clamp( points ?? grade.Capacity(), 0, ArmorGrade.Red.Capacity() );
	}

	internal void Absorb( IDamageable.DamageEvent hit )
	{
		if ( Points <= 0 ) return;
		int saved = System.Math.Min( Points, (int)System.MathF.Ceiling( hit.AcceptedDamage * Grade.Absorption() ) );
		Points -= saved;
		hit.AcceptedDamage = System.MathF.Ceiling( hit.AcceptedDamage - saved );
	}
}

public class ArmorPickup : BaseInventoryItem
{
	[Property] public ArmorGrade Grade { get; set; }
	[Property] public string SoundPath { get; set; }
	[Property] public Doo OnPickup { get; set; }

	private GameObject Recipient( BaseInventoryComponent inventory ) =>
		(inventory.GetComponentsInParent<IDamageable>().FirstOrDefault( x => x.Health > 0 && x.MaxHealth > 0 ) as Component)?.GameObject;

	protected virtual bool CanEquip( Armor armor ) => !armor.IsValid() || armor.CanReplace( Grade );
	protected virtual void Equip( Armor armor ) => armor.Equip( Grade );

	protected override bool OnCanPickup( BaseInventoryComponent inventory ) =>
		Recipient( inventory ) is { } player && CanEquip( player.GetComponent<Armor>() );

	protected override bool OnAdding( BaseInventoryComponent inventory )
	{
		if ( !Networking.IsHost || Recipient( inventory ) is not { } player ) return false;
		var armor = player.GetOrAddComponent<Armor>();
		if ( !CanEquip( armor ) ) return false;
		Equip( armor );
		if ( SoundPath is not null ) MapAudio.Play( SoundPath, player.WorldPosition );
		inventory.RunDoo( OnPickup, c => c.SetArgument( "user", inventory.GameObject ) );
		GameObject.Destroy();
		return false;
	}
}
