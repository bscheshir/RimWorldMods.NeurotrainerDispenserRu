using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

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

            HashSet<Pawn> includedSkills = AutoIncludeStore.GetIncludedSkills(dispenser);
            HashSet<Pawn> includedPsy = AutoIncludeStore.GetIncludedPsy(dispenser);
            bool hasSplitWhiteLists = true;
            Scribe_Values.Look(ref hasSplitWhiteLists, "tdruHasSplitWhiteLists", false);
            Scribe_Collections.Look(ref includedSkills, "tdruIncludedSkillPawns", LookMode.Reference);
            Scribe_Collections.Look(ref includedPsy, "tdruIncludedPsyPawns", LookMode.Reference);

            AutoIncludeStore.SetIncludedSkills(dispenser, includedSkills);
            AutoIncludeStore.SetIncludedPsy(dispenser, includedPsy);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (list != null)
                {
                    ManualQueueValidator.Cleanup(dispenser, list);
                }
                if (!hasSplitWhiteLists)
                {
                    AutoIncludeStore.MigrateFromLegacyExcluded(__instance);
                }
                AutoIncludeStore.CleanupAndSync(__instance);
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_DispenserRecompute
    {
        private static readonly FieldInfo NextRecomputeField = AccessTools.Field(OverviewHelper.BuildingType, "nextRecomputeTick");
        private static readonly FieldInfo AssignedField = AccessTools.Field(OverviewHelper.BuildingType, "assigned");
        private static readonly FieldInfo AutoPsycastsField = AccessTools.Field(OverviewHelper.BuildingType, "autoPsycasts");
        private static readonly FieldInfo InnerContainerField = AccessTools.Field(OverviewHelper.BuildingType, "innerContainer");
        private static readonly PropertyInfo PowerOnProp = AccessTools.Property(OverviewHelper.BuildingType, "PowerOn");
        private static readonly MethodInfo LowestForMethod = AccessTools.Method(OverviewHelper.BuildingType, "LowestFor");
        private static readonly MethodInfo BestPsycasterMethod = AccessTools.Method(OverviewHelper.BuildingType, "BestPsycaster");

        private static readonly Type TrainersType = AccessTools.TypeByName("TrainerDispenser.Trainers");
        private static readonly MethodInfo ColonistsMethod = AccessTools.Method(TrainersType, "Colonists", new[] { typeof(Map) });
        private static readonly MethodInfo InfoFromThingMethod = TrainersType?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "Info" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Thing));

        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.BuildingType, "RecomputeAssignments");

        public static bool Prefix(object __instance)
        {
            AutoIncludeStore.CleanupAndSync(__instance);
            var dispenser = __instance as Thing;
            var assigned = AssignedField?.GetValue(__instance) as IDictionary<Pawn, Thing>;
            if (dispenser == null || assigned == null)
            {
                return true;
            }

            NextRecomputeField?.SetValue(__instance, Find.TickManager.TicksGame + 1000);
            assigned.Clear();

            if (ManualQueueManager.HasPending(dispenser))
            {
                ManualQueueManager.TryDispatchNext(__instance);
                return false;
            }

            bool powerOn = (bool)(PowerOnProp?.GetValue(__instance) ?? false);
            bool autoSkills = (bool)(OverviewHelper.AutoSkillsField?.GetValue(__instance) ?? false);
            bool autoPsycasts = (bool)(AutoPsycastsField?.GetValue(__instance) ?? false);
            var container = InnerContainerField?.GetValue(__instance) as IEnumerable;
            List<Thing> items = container != null ? container.Cast<Thing>().ToList() : new List<Thing>();

            if (!dispenser.Spawned || !powerOn || (!autoSkills && !autoPsycasts) || items.Count == 0)
            {
                return false;
            }

            var allColonists = ColonistsMethod?.Invoke(null, new object[] { dispenser.Map }) as List<Pawn>;
            if (allColonists == null || allColonists.Count == 0)
            {
                return false;
            }

            List<Pawn> reachable = allColonists
                .Where(p => !p.Downed && !p.InMentalState && p.CanReach(dispenser, PathEndMode.InteractionCell, Danger.Some, false, false, TraverseMode.ByPawn))
                .ToList();

            if (autoSkills)
            {
                HashSet<Pawn> allowedSkills = AutoIncludeStore.GetIncludedSkills(dispenser);
                List<Pawn> skillCandidates = reachable.Where(p => allowedSkills.Contains(p)).ToList();
                if (skillCandidates.Count > 0)
                {
                    foreach (var group in items.Where(t => GetInfoInt(t, "kind") == 0).GroupBy(t => GetInfoSkill(t)))
                    {
                        if (group.Key == null) continue;
                        Thing first = group.First();
                        var pawn = LowestForMethod?.Invoke(__instance, new object[] { group.Key, first, skillCandidates }) as Pawn;
                        if (pawn != null && !assigned.ContainsKey(pawn))
                        {
                            assigned[pawn] = first;
                        }
                    }
                }
            }

            if (autoPsycasts)
            {
                HashSet<Pawn> allowedPsy = AutoIncludeStore.GetIncludedPsy(dispenser);
                IEnumerable<Pawn> psyCandidates = reachable.Where(p => allowedPsy.Contains(p) && !assigned.ContainsKey(p));
                foreach (Thing t in items.Where(t => GetInfoInt(t, "kind") == 1).OrderBy(t => GetInfoInt(t, "level")))
                {
                    var pawn = BestPsycasterMethod?.Invoke(__instance, new object[] { t, psyCandidates }) as Pawn;
                    if (pawn != null)
                    {
                        assigned[pawn] = t;
                    }
                }
            }

            return false;
        }

        private static int GetInfoInt(Thing t, string memberName)
        {
            object info = InfoFromThingMethod?.Invoke(null, new object[] { t });
            if (info == null) return -1;
            FieldInfo f = AccessTools.Field(info.GetType(), memberName);
            if (f != null) return Convert.ToInt32(f.GetValue(info));
            PropertyInfo p = AccessTools.Property(info.GetType(), memberName);
            return p != null ? Convert.ToInt32(p.GetValue(info)) : -1;
        }

        private static SkillDef GetInfoSkill(Thing t)
        {
            object info = InfoFromThingMethod?.Invoke(null, new object[] { t });
            if (info == null) return null;
            FieldInfo f = AccessTools.Field(info.GetType(), "skill");
            if (f != null) return f.GetValue(info) as SkillDef;
            PropertyInfo p = AccessTools.Property(info.GetType(), "skill");
            return p?.GetValue(info) as SkillDef;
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
