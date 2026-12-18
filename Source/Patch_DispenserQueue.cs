using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_DispenserExposeData
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "ExposeData");

        public static void Postfix(object __instance)
        {
            var dispenser = __instance as Thing;
            if (dispenser == null)
            {
                return;
            }
            List<QueueEntry> list = ManualQueueManager.GetQueue(dispenser);
            Scribe_Collections.Look(ref list, "tdruManualQueue", LookMode.Deep);

            HashSet<Pawn> included = AutoIncludeStore.GetIncluded(dispenser);
            bool hasWhiteList = included.Count > 0;
            Scribe_Values.Look(ref hasWhiteList, "tdruHasWhiteList", false);
            Scribe_Collections.Look(ref included, "tdruIncludedPawns", LookMode.Reference);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (list != null)
                {
                    ManualQueueValidator.Cleanup(dispenser, list);
                }
                if (!hasWhiteList)
                {
                    AutoIncludeStore.MigrateFromLegacyExcluded(__instance);
                }
                AutoIncludeStore.SyncToExcluded(__instance);
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_DispenserRecompute
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "RecomputeAssignments");

        public static bool Prefix(object __instance)
        {
            AutoIncludeStore.SyncToExcluded(__instance);
            var dispenser = __instance as Thing;
            if (dispenser != null && ManualQueueManager.HasPending(dispenser))
            {
                var assigned = (IDictionary<Pawn, Thing>)AccessTools.Field(OverviewHelper.BuildingType, "assigned").GetValue(__instance);
                assigned?.Clear();
                ManualQueueManager.TryDispatchNext(__instance);
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch]
    public static class Patch_DispenserTickRare
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "TickRare");

        public static void Postfix(object __instance)
        {
            ManualQueueManager.TryDispatchNext(__instance);
        }
    }

    [HarmonyPatch]
    public static class Patch_DispenserUseItem
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "UseItem", new[] { typeof(Thing), typeof(Pawn) });

        public static void Postfix(object __instance, Thing item, Pawn p)
        {
            ManualQueueManager.OnItemUsed(__instance, item, p);
        }
    }

    [HarmonyPatch]
    public static class Patch_DispenserDeSpawn
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "DeSpawn", new[] { typeof(DestroyMode) });

        public static void Prefix(object __instance)
        {
            var dispenser = __instance as Thing;
            ManualQueueManager.RemoveDispenser(dispenser);
            AutoIncludeStore.RemoveDispenser(dispenser);
        }
    }

    [HarmonyPatch]
    public static class Patch_DispenserInspectString
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "GetInspectString");

        public static void Postfix(object __instance, ref string __result)
        {
            var dispenser = __instance as Thing;
            if (dispenser != null && ManualQueueManager.HasPending(dispenser))
            {
                List<QueueEntry> q = ManualQueueManager.GetQueue(dispenser);
                string names = string.Join(", ", q.Take(4).Select((e, idx) => $"#{idx + 1} {e.pawn.LabelShort}"));
                if (q.Count > 4)
                {
                    names += "...";
                }
                __result += "\n" + "TDRU_InspectQueue".Translate(q.Count, names);
            }
        }
    }
}
