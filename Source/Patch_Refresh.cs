using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_Refresh
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "Refresh");

        public static void Prefix(object __instance)
        {
            object dispenser = OverviewHelper.DispenserField.GetValue(__instance);
            AutoIncludeStore.SyncToExcluded(dispenser);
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
        }
    }
}
