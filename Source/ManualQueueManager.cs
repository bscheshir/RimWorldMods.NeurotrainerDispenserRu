using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NeurotrainerDispenserRu
{
    internal static class ManualQueueManager
    {
        private static readonly Dictionary<int, List<QueueEntry>> Queues = new Dictionary<int, List<QueueEntry>>();
        private static readonly Dictionary<int, Dictionary<SkillDef, List<Thing>>> CachedSkillStock = new Dictionary<int, Dictionary<SkillDef, List<Thing>>>();

        private static readonly MethodInfo HoldsMethod = AccessTools.Method(OverviewHelper.BuildingType, "Holds");
        private static readonly MethodInfo SetDirtyMethod = AccessTools.Method(OverviewHelper.BuildingType, "SetDirty");

        public static void UpdateSkillStockCache(Thing dispenser, Dictionary<SkillDef, List<Thing>> skillStock)
        {
            if (dispenser != null && skillStock != null)
            {
                CachedSkillStock[dispenser.thingIDNumber] = skillStock;
            }
        }

        public static Dictionary<SkillDef, List<Thing>> GetCachedSkillStock(Thing dispenser)
        {
            if (dispenser != null && CachedSkillStock.TryGetValue(dispenser.thingIDNumber, out var dict))
            {
                return dict;
            }
            return null;
        }

        public static List<QueueEntry> GetQueue(Thing dispenser)
        {
            if (dispenser == null)
            {
                return new List<QueueEntry>();
            }
            if (!Queues.TryGetValue(dispenser.thingIDNumber, out List<QueueEntry> list))
            {
                list = new List<QueueEntry>();
                Queues[dispenser.thingIDNumber] = list;
            }
            return list;
        }

        public static void RemoveDispenser(Thing dispenser)
        {
            if (dispenser != null)
            {
                Queues.Remove(dispenser.thingIDNumber);
                CachedSkillStock.Remove(dispenser.thingIDNumber);
            }
        }

        public static bool HasPending(Thing dispenser)
        {
            var list = GetQueue(dispenser);
            ManualQueueValidator.Cleanup(dispenser, list);
            return list.Count > 0;
        }

        public static void GetCellQueueStats(Thing dispenser, Pawn pawn, SkillDef skill, ThingDef itemDef, out int firstPosition, out int count)
        {
            firstPosition = -1;
            count = 0;
            var list = GetQueue(dispenser);
            for (int i = 0; i < list.Count; i++)
            {
                QueueEntry e = list[i];
                if (e.pawn != pawn)
                {
                    continue;
                }
                bool match = (skill != null) ? (e.skillDef == skill) : (e.itemDef == itemDef);
                if (match)
                {
                    if (firstPosition < 0)
                    {
                        firstPosition = i + 1;
                    }
                    count++;
                }
            }
        }

        public static bool EnqueueSkill(object dispenserObj, Pawn pawn, SkillDef skill, int knownStockCount = -1, bool forceIgnoreGene = false)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || pawn == null || skill == null || (!forceIgnoreGene && SkillGeneHelper.IsSkillBlockedByGene(pawn, skill)))
            {
                return false;
            }
            SkillRecord rec = pawn.skills?.GetSkill(skill);
            if (rec == null || rec.TotallyDisabled || rec.Level >= 20)
            {
                return false;
            }

            var list = GetQueue(dispenser);
            ManualQueueValidator.Cleanup(dispenser, list);

            int storedCount = (knownStockCount >= 0) ? knownStockCount : ManualQueueValidator.CountStoredSkill(dispenserObj, skill);
            if (list.Count(e => e.skillDef == skill) >= storedCount)
            {
                return false;
            }

            list.Add(new QueueEntry { pawn = pawn, skillDef = skill });
            SetDirtyMethod?.Invoke(dispenserObj, null);
            TryDispatchNext(dispenserObj);
            return true;
        }

        public static bool EnqueueItem(object dispenserObj, Pawn pawn, ThingDef itemDef, int knownStockCount = -1)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || pawn == null || itemDef == null)
            {
                return false;
            }

            var list = GetQueue(dispenser);
            ManualQueueValidator.Cleanup(dispenser, list);

            int priorSame = list.Count(e => e.pawn == pawn && e.itemDef == itemDef);
            if (ManualQueueValidator.IsItemMaxedOrKnown(pawn, itemDef, priorSame))
            {
                return false;
            }

            int storedCount = (knownStockCount >= 0) ? knownStockCount : ManualQueueValidator.CountStoredDef(dispenserObj, itemDef);
            if (list.Count(e => e.itemDef == itemDef) >= storedCount)
            {
                return false;
            }

            list.Add(new QueueEntry { pawn = pawn, itemDef = itemDef });
            SetDirtyMethod?.Invoke(dispenserObj, null);
            TryDispatchNext(dispenserObj);
            return true;
        }

        public static bool DequeueLast(object dispenserObj, Pawn pawn, SkillDef skill, ThingDef itemDef)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || pawn == null)
            {
                return false;
            }

            var list = GetQueue(dispenser);
            for (int i = list.Count - 1; i >= 0; i--)
            {
                QueueEntry e = list[i];
                if (e.pawn != pawn)
                {
                    continue;
                }
                bool match = (skill != null) ? (e.skillDef == skill) : (e.itemDef == itemDef);
                if (match)
                {
                    list.RemoveAt(i);
                    SetDirtyMethod?.Invoke(dispenserObj, null);
                    return true;
                }
            }
            return false;
        }

        public static void OnItemUsed(object dispenserObj, Thing item, Pawn pawn)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || item == null || pawn == null)
            {
                return;
            }

            var list = GetQueue(dispenser);
            ManualQueueValidator.GetItemInfo(item, out int kind, out SkillDef skill);

            int idx = list.FindIndex(e => e.pawn == pawn && ((kind == 0 && e.skillDef == skill) || (kind != 0 && e.itemDef == item.def)));
            if (idx >= 0)
            {
                list.RemoveAt(idx);
            }

            ManualQueueValidator.Cleanup(dispenser, list);
            TryDispatchNext(dispenserObj);
        }

        public static void TryDispatchNext(object dispenserObj)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || !dispenser.Spawned)
            {
                return;
            }

            var list = GetQueue(dispenser);
            ManualQueueValidator.Cleanup(dispenser, list);
            if (list.Count == 0)
            {
                return;
            }

            JobDef useJobDef = DefDatabase<JobDef>.GetNamedSilentFail("TD_UseFromDispenser");
            if (useJobDef == null)
            {
                return;
            }

            foreach (Pawn p in dispenser.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.CurJobDef == useJobDef && p.CurJob?.targetA.Thing == dispenser)
                {
                    return;
                }
            }

            QueueEntry next = list[0];
            Thing targetItem = ManualQueueValidator.FindMatchingStoredThing(dispenserObj, next);
            if (targetItem == null || OverviewHelper.CanPawnUseMethod == null)
            {
                return;
            }

            var report = (AcceptanceReport)OverviewHelper.CanPawnUseMethod.Invoke(dispenserObj, new object[] { next.pawn, targetItem });
            if (!report.Accepted)
            {
                return;
            }

            if (HoldsMethod == null || (bool)HoldsMethod.Invoke(dispenserObj, new object[] { targetItem }))
            {
                Job job = JobMaker.MakeJob(useJobDef, dispenser, targetItem);
                job.count = 1;
                next.pawn.jobs?.TryTakeOrderedJob(job, JobTag.Misc);
            }
        }
    }
}
