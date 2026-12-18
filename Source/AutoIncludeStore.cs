using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NeurotrainerDispenserRu
{
    internal static class AutoIncludeStore
    {
        private static readonly Dictionary<int, HashSet<Pawn>> IncludedByDispenser = new Dictionary<int, HashSet<Pawn>>();

        private static readonly Type TrainersType = AccessTools.TypeByName("TrainerDispenser.Trainers");
        private static readonly MethodInfo ColonistsMethod = AccessTools.Method(TrainersType, "Colonists", new[] { typeof(Map) });
        private static readonly FieldInfo ExcludedField = AccessTools.Field(OverviewHelper.BuildingType, "excluded");

        public static HashSet<Pawn> GetIncluded(Thing dispenser)
        {
            if (dispenser == null)
            {
                return new HashSet<Pawn>();
            }
            if (!IncludedByDispenser.TryGetValue(dispenser.thingIDNumber, out HashSet<Pawn> set))
            {
                set = new HashSet<Pawn>();
                IncludedByDispenser[dispenser.thingIDNumber] = set;
            }
            return set;
        }

        public static void RemoveDispenser(Thing dispenser)
        {
            if (dispenser != null)
            {
                IncludedByDispenser.Remove(dispenser.thingIDNumber);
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
            HashSet<Pawn> included = GetIncluded(dispenser);
            foreach (Pawn p in current)
            {
                if (p != null && (excluded == null || !excluded.Contains(p)))
                {
                    included.Add(p);
                }
            }
        }

        public static void SyncToExcluded(object dispenserObj)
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

            HashSet<Pawn> included = GetIncluded(dispenser);
            included.RemoveWhere(p => p == null || p.Dead || p.Destroyed);
            excluded.Clear();
            foreach (Pawn p in current)
            {
                if (p != null && !included.Contains(p))
                {
                    excluded.Add(p);
                }
            }
        }
    }
}
