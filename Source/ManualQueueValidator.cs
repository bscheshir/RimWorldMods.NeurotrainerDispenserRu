using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NeurotrainerDispenserRu
{
    internal static class ManualQueueValidator
    {
        private static readonly Type TrainersType = AccessTools.TypeByName("TrainerDispenser.Trainers");
        private static readonly MethodInfo InfoFromDefMethod = TrainersType?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .FirstOrDefault(m => m.Name == "Info" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(ThingDef));
        private static readonly MethodInfo KnowsMethod = AccessTools.Method(TrainersType, "Knows");
        private static readonly MethodInfo ImplantLevelMethod = AccessTools.Method(TrainersType, "ImplantLevel");
        private static readonly FieldInfo InnerContainerField = AccessTools.Field(OverviewHelper.BuildingType, "innerContainer");

        private static object GetMember(object obj, string name)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            FieldInfo f = AccessTools.Field(t, name);
            if (f != null) return f.GetValue(obj);
            PropertyInfo p = AccessTools.Property(t, name);
            return p != null ? p.GetValue(obj) : null;
        }

        private static IEnumerable<Thing> GetStoredThings(object dispenserObj)
        {
            if (dispenserObj == null)
            {
                return Enumerable.Empty<Thing>();
            }
            if (OverviewHelper.StoredProp != null)
            {
                var res = OverviewHelper.StoredProp.GetValue(dispenserObj) as IEnumerable<Thing>;
                if (res != null)
                {
                    return res;
                }
            }
            var owner = InnerContainerField?.GetValue(dispenserObj) as IEnumerable;
            return owner != null ? owner.Cast<Thing>() : Enumerable.Empty<Thing>();
        }

        public static void GetItemInfo(Thing item, out int kind, out SkillDef skill)
        {
            kind = -1;
            skill = null;
            if (item?.def == null)
            {
                return;
            }
            if (item.def.defName.StartsWith("Neurotrainer_"))
            {
                string skillName = item.def.defName.Substring("Neurotrainer_".Length);
                skill = DefDatabase<SkillDef>.GetNamedSilentFail(skillName);
                if (skill != null)
                {
                    kind = 0;
                    return;
                }
            }
            var comp = item.TryGetComp<CompUseEffect_LearnSkill>();
            if (comp?.Props != null)
            {
                skill = GetMember(comp.Props, "skill") as SkillDef;
                if (skill != null)
                {
                    kind = 0;
                }
            }
        }

        public static void Cleanup(Thing dispenser, List<QueueEntry> list)
        {
            if (dispenser == null || list == null || list.Count == 0)
            {
                return;
            }

            list.RemoveAll(e => e == null || e.pawn == null || e.pawn.Dead || e.pawn.Destroyed || e.pawn.Map != dispenser.Map || (e.skillDef == null && e.itemDef == null));

            for (int i = list.Count - 1; i >= 0; i--)
            {
                QueueEntry e = list[i];
                if (e.skillDef != null)
                {
                    SkillRecord rec = e.pawn.skills?.GetSkill(e.skillDef);
                    if (rec == null || rec.TotallyDisabled || rec.Level >= 20)
                    {
                        list.RemoveAt(i);
                    }
                }
                else if (e.itemDef != null)
                {
                    int priorSame = 0;
                    for (int k = 0; k < i; k++)
                    {
                        if (list[k].pawn == e.pawn && list[k].itemDef == e.itemDef)
                        {
                            priorSame++;
                        }
                    }
                    if (IsItemMaxedOrKnown(e.pawn, e.itemDef, priorSame))
                    {
                        list.RemoveAt(i);
                    }
                }
            }

            PruneByAvailableStock(dispenser, list);
        }

        private static void PruneByAvailableStock(Thing dispenser, List<QueueEntry> list)
        {
            var availBySkill = new Dictionary<SkillDef, int>();
            var availByDef = new Dictionary<ThingDef, int>();

            foreach (Thing t in GetStoredThings(dispenser))
            {
                GetItemInfo(t, out int kind, out SkillDef s);
                if (kind == 0 && s != null)
                {
                    availBySkill[s] = (availBySkill.TryGetValue(s, out int c) ? c : 0) + t.stackCount;
                }
                availByDef[t.def] = (availByDef.TryGetValue(t.def, out int d) ? d : 0) + t.stackCount;
            }

            var cached = ManualQueueManager.GetCachedSkillStock(dispenser);
            if (availBySkill.Count == 0 && cached != null)
            {
                foreach (var kv in cached)
                {
                    availBySkill[kv.Key] = kv.Value.Sum(t => t.stackCount);
                }
            }

            for (int i = 0; i < list.Count; i++)
            {
                QueueEntry e = list[i];
                if (e.skillDef != null)
                {
                    int rem = availBySkill.TryGetValue(e.skillDef, out int c) ? c : 0;
                    if (rem <= 0)
                    {
                        list.RemoveAt(i--);
                    }
                    else
                    {
                        availBySkill[e.skillDef] = rem - 1;
                    }
                }
                else if (e.itemDef != null)
                {
                    int rem = availByDef.TryGetValue(e.itemDef, out int c) ? c : 0;
                    if (rem <= 0)
                    {
                        list.RemoveAt(i--);
                    }
                    else
                    {
                        availByDef[e.itemDef] = rem - 1;
                    }
                }
            }
        }

        public static Thing FindMatchingStoredThing(object dispenserObj, QueueEntry entry)
        {
            foreach (Thing t in GetStoredThings(dispenserObj))
            {
                if (entry.skillDef != null)
                {
                    GetItemInfo(t, out int kind, out SkillDef s);
                    if (kind == 0 && s == entry.skillDef)
                    {
                        return t;
                    }
                }
                else if (t.def == entry.itemDef)
                {
                    return t;
                }
            }
            var cached = ManualQueueManager.GetCachedSkillStock(dispenserObj as Thing);
            if (entry.skillDef != null && cached != null && cached.TryGetValue(entry.skillDef, out var list) && list.Count > 0)
            {
                return list[0];
            }
            return null;
        }

        public static int CountStoredSkill(object dispenserObj, SkillDef skill)
        {
            int total = 0;
            foreach (Thing t in GetStoredThings(dispenserObj))
            {
                GetItemInfo(t, out int kind, out SkillDef s);
                if (kind == 0 && s == skill)
                {
                    total += t.stackCount;
                }
            }
            if (total == 0)
            {
                var cached = ManualQueueManager.GetCachedSkillStock(dispenserObj as Thing);
                if (cached != null && cached.TryGetValue(skill, out var list))
                {
                    total = list.Sum(t => t.stackCount);
                }
            }
            return total;
        }

        public static int CountStoredDef(object dispenserObj, ThingDef def)
        {
            return GetStoredThings(dispenserObj).Where(t => t.def == def).Sum(t => t.stackCount);
        }

        public static bool IsItemMaxedOrKnown(Pawn pawn, ThingDef itemDef, int queuedBefore)
        {
            if (InfoFromDefMethod == null)
            {
                return false;
            }
            object info = InfoFromDefMethod.Invoke(null, new object[] { itemDef });
            if (info == null)
            {
                return false;
            }
            int kind = Convert.ToInt32(GetMember(info, "kind") ?? -1);
            if (kind == 1)
            {
                return (bool)KnowsMethod.Invoke(null, new object[] { pawn, info }) || queuedBefore > 0;
            }
            if (kind == 3 || kind == 4)
            {
                int curLevel = (int)ImplantLevelMethod.Invoke(null, new object[] { pawn, info });
                int maxLevel = Convert.ToInt32(GetMember(info, "maxLevel") ?? 0);
                if (curLevel < 0)
                {
                    return true;
                }
                if (maxLevel > 0 && curLevel + queuedBefore >= maxLevel)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
