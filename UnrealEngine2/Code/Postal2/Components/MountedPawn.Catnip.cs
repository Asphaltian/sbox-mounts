using Sandbox;
using Sandbox.Npcs.Schedules;
using Sandbox.Npcs.Tasks;

namespace UnrealEngine2.Postal2.Npcs;

public sealed partial class MountedPawn
{
	internal void NoticeCatnip( CatnipTin tin )
	{
		if ( Health <= 0 || Cat.CoverTime <= 0 || Cat.CatnipRestTime <= 0 || observation is not null || ActiveSchedule is CatnipSchedule
			|| ActiveSchedule?.Priority >= SchedulePriorities.Survival ) return;
		EndCurrentSchedule();
		var visit = GetSchedule<CatnipSchedule>();
		visit.Tin = tin;
		observation = visit;
	}

	sealed class CatnipSchedule : BaseSchedule
	{
		public CatnipTin Tin;
		Vector3 destination;
		bool covered;
		public override int Priority => SchedulePriorities.Ambient;
		public override bool Interruptible => false;

		protected override void OnStart()
		{
			covered = false;
			if ( !Tin.IsValid() ) return;
			destination = Tin.WorldPosition;
			AddTask( new ApproachTinTask( this, destination, Game.Random.Float( 50, 150 ) * Units.InchesPerUnit ) { Speed = ((MountedPawn)Npc).TrotSpeed } );
		}

		void PawAtTin()
		{
			AddTask( new LookAtTask( Npc.WorldPosition + (Npc.WorldPosition - destination).WithZ( 0 ) ) );
			var cat = ((MountedPawn)Npc).Cat;
			AddTask( new CoverTask( this, cat.CoverTime ) );
			AddTask( new CatnipPoseTask( cat, true ) );
			do AddTask( new PurrTask( cat.CatnipRestTime ) );
			while ( Game.Random.Float() <= 0.35f );
			AddTask( new CatnipPoseTask( cat, false ) );
		}

		protected override bool ShouldCancel() => !covered && (!Tin.IsValid() || !Tin.Active || Tin.WorldPosition.DistanceSquared( destination ) > 1);

		protected override void OnEnd()
		{
			var cat = (MountedPawn)Npc;
			cat.Cat.CatnipSleeping = false;
			cat.PlayGesture( "gesture_end" );
			Npc.Animation.ClearLookTarget();
			if ( cat.Health > 0 && ShouldCancel() && !cat.danger.IsValid() )
			{
				var escape = cat.GetSchedule<EscapeSchedule>();
				escape.NoisePosition = cat.WorldPosition;
				escape.Distance = 512 * Units.InchesPerUnit;
				cat.observation = escape;
			}
			Tin = null;
		}

		sealed class ApproachTinTask( CatnipSchedule visit, Vector3 position, float radius ) : MoveToTask( position, radius )
		{
			protected override void OnEnd()
			{
				base.OnEnd();
				if ( Status == TaskResult.Success ) visit.PawAtTin();
			}
		}

		sealed class CoverTask( CatnipSchedule visit, float duration ) : WaitTask( duration )
		{
			protected override void OnStart()
			{
				base.OnStart();
				if ( !visit.Tin.IsValid() ) return;
				visit.Tin.Open();
				((MountedPawn)Npc).PlayGesture( "cover" );
				visit.covered = true;
				((MountedPawn)Npc).Cat.HasUsedCatnip = true;
			}
		}

		sealed class CatnipPoseTask( CatchableCat cat, bool lieDown ) : WaitTask( lieDown ? cat.LieDownTime : cat.GetUpTime )
		{
			protected override void OnStart()
			{
				base.OnStart();
				cat.CatnipSleeping = lieDown;
			}
		}

		sealed class PurrTask( float duration ) : WaitTask( duration )
		{
			protected override void OnStart()
			{
				base.OnStart();
				var pawn = (MountedPawn)Npc;
				pawn.PlayVoice( pawn.Cat.Purr, true, interrupt: true );
			}
		}
	}
}
