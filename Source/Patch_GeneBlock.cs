using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_GeneBlock
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "LowestFor");

        public static void Prefix(SkillDef skill, ref List<Pawn> pawns)
        {
            if (pawns == null || skill == null)
            {
                return;
            }
            pawns = pawns.Where(p => !SkillGeneHelper.IsSkillBlockedByGene(p, skill)).ToList();
        }
    }
}

