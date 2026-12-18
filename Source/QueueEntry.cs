using RimWorld;
using Verse;

namespace NeurotrainerDispenserRu
{
    public class QueueEntry : IExposable
    {
        public Pawn pawn;
        public ThingDef itemDef;
        public SkillDef skillDef;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Defs.Look(ref itemDef, "itemDef");
            Scribe_Defs.Look(ref skillDef, "skillDef");
        }
    }
}
