using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_Refresh
    {
        private static readonly MethodInfo LowestForMethod = AccessTools.Method(OverviewHelper.BuildingType, "LowestFor");

        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "Refresh");

        public static void Prefix(object __instance)
        {
            object dispenser = OverviewHelper.DispenserField.GetValue(__instance);
            AutoIncludeStore.CleanupAndSync(dispenser);
        }

        public static void Postfix(object __instance)
        {
            var pawns = (List<Pawn>)OverviewHelper.PawnsField.GetValue(__instance);
            OverviewHelper.SortPawnsByColonistBar(pawns);

            var selected = (Pawn)OverviewHelper.SelectedField.GetValue(__instance);
            if (selected == null || !pawns.Contains(selected))
            {
                OverviewHelper.SelectedField.SetValue(__instance, pawns.FirstOrDefault());
            }

            var dispenser = OverviewHelper.DispenserField.GetValue(__instance) as Thing;
            var skillStock = OverviewHelper.SkillStockField.GetValue(__instance) as Dictionary<SkillDef, List<Thing>>;
            var skillTarget = OverviewHelper.SkillTargetField.GetValue(__instance) as Dictionary<SkillDef, Pawn>;

            if (dispenser != null && skillStock != null && skillTarget != null && LowestForMethod != null)
            {
                HashSet<Pawn> allowedSkills = AutoIncludeStore.GetIncludedSkills(dispenser);
                List<Pawn> candidates = pawns.Where(p => allowedSkills.Contains(p)).ToList();
                skillTarget.Clear();
                foreach (var kv in skillStock)
                {
                    if (kv.Value != null && kv.Value.Count > 0)
                    {
                        skillTarget[kv.Key] = LowestForMethod.Invoke(null, new object[] { kv.Key, kv.Value[0], candidates }) as Pawn;
                    }
                }
            }
        }
    }
}
