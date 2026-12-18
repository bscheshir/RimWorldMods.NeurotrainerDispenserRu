using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NeurotrainerDispenserRu
{
    internal static class AutoIncludeStore
    {
        private static readonly Dictionary<int, HashSet<Pawn>> IncludedSkillsByDispenser = new Dictionary<int, HashSet<Pawn>>();
        private static readonly Dictionary<int, HashSet<Pawn>> IncludedPsyByDispenser = new Dictionary<int, HashSet<Pawn>>();

        private static readonly Type TrainersType = AccessTools.TypeByName("TrainerDispenser.Trainers");
        private static readonly MethodInfo ColonistsMethod = AccessTools.Method(TrainersType, "Colonists", new[] { typeof(Map) });
        private static readonly FieldInfo ExcludedField = AccessTools.Field(OverviewHelper.BuildingType, "excluded");

        public static HashSet<Pawn> GetIncludedSkills(Thing dispenser)
        {
            return GetOrCreate(IncludedSkillsByDispenser, dispenser);
        }

        public static HashSet<Pawn> GetIncludedPsy(Thing dispenser)
        {
            return GetOrCreate(IncludedPsyByDispenser, dispenser);
        }

        public static void SetIncludedSkills(Thing dispenser, HashSet<Pawn> set)
        {
            if (dispenser != null)
            {
                IncludedSkillsByDispenser[dispenser.thingIDNumber] = set ?? new HashSet<Pawn>();
            }
        }

        public static void SetIncludedPsy(Thing dispenser, HashSet<Pawn> set)
        {
            if (dispenser != null)
            {
                IncludedPsyByDispenser[dispenser.thingIDNumber] = set ?? new HashSet<Pawn>();
            }
        }

        private static HashSet<Pawn> GetOrCreate(Dictionary<int, HashSet<Pawn>> map, Thing dispenser)
        {
            if (dispenser == null)
            {
                return new HashSet<Pawn>();
            }
            if (!map.TryGetValue(dispenser.thingIDNumber, out HashSet<Pawn> set))
            {
                set = new HashSet<Pawn>();
                map[dispenser.thingIDNumber] = set;
            }
            return set;
        }

        public static void RemoveDispenser(Thing dispenser)
        {
            if (dispenser != null)
            {
                IncludedSkillsByDispenser.Remove(dispenser.thingIDNumber);
                IncludedPsyByDispenser.Remove(dispenser.thingIDNumber);
            }
        }

        public static void MigrateFromLegacyExcluded(object dispenserObj)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || !dispenser.Spawned || ColonistsMethod == null)
            {
                return;
            }
            var current = ColonistsMethod.Invoke(null, new object[] { dispenser.Map }) as IEnumerable<Pawn>;
            var excluded = ExcludedField?.GetValue(dispenserObj) as ICollection<Pawn>;
            if (current == null)
            {
                return;
            }
            HashSet<Pawn> skills = GetIncludedSkills(dispenser);
            HashSet<Pawn> psy = GetIncludedPsy(dispenser);
            foreach (Pawn p in current)
            {
                if (p != null && (excluded == null || !excluded.Contains(p)))
                {
                    skills.Add(p);
                    psy.Add(p);
                }
            }
        }

        public static void CleanupAndSync(object dispenserObj)
        {
            var dispenser = dispenserObj as Thing;
            if (dispenser == null || !dispenser.Spawned || ColonistsMethod == null)
            {
                return;
            }
            var current = ColonistsMethod.Invoke(null, new object[] { dispenser.Map }) as IEnumerable<Pawn>;
            var excluded = ExcludedField?.GetValue(dispenserObj) as ICollection<Pawn>;
            if (current == null || excluded == null)
            {
                return;
            }

            HashSet<Pawn> skills = GetIncludedSkills(dispenser);
            HashSet<Pawn> psy = GetIncludedPsy(dispenser);
            skills.RemoveWhere(p => p == null || p.Dead || p.Destroyed);
            psy.RemoveWhere(p => p == null || p.Dead || p.Destroyed);

            excluded.Clear();
            foreach (Pawn p in current)
            {
                if (p != null && !skills.Contains(p))
                {
                    excluded.Add(p);
                }
            }
        }
    }
}
