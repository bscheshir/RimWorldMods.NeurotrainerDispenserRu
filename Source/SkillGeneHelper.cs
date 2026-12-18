using RimWorld;
using Verse;

namespace NeurotrainerDispenserRu
{
    internal static class SkillGeneHelper
    {
        public static Gene GetBlockingGene(Pawn pawn, SkillDef skill, out int offset)
        {
            offset = 0;
            if (pawn?.genes == null || skill == null)
            {
                return null;
            }

            Gene worstGene = null;
            int worstOffset = 0;

            foreach (Gene gene in pawn.genes.GenesListForReading)
            {
                if (!gene.Active || gene.def?.aptitudes == null)
                {
                    continue;
                }
                foreach (Aptitude apt in gene.def.aptitudes)
                {
                    if (apt.skill == skill && apt.level <= -4 && apt.level < worstOffset)
                    {
                        worstOffset = apt.level;
                        worstGene = gene;
                    }
                }
            }

            offset = worstOffset;
            return worstGene;
        }

        public static bool IsSkillBlockedByGene(Pawn pawn, SkillDef skill)
        {
            return GetBlockingGene(pawn, skill, out _) != null;
        }
    }
}

