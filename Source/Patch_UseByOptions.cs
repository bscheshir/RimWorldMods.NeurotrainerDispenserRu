using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_UseByOptions
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "UseByOptions");

        public static bool Prefix(object __instance, Thing item, ref List<FloatMenuOption> __result)
        {
            var dispenser = OverviewHelper.DispenserField.GetValue(__instance);
            var pawns = (List<Pawn>)OverviewHelper.PawnsField.GetValue(__instance);

            var trainersType = AccessTools.TypeByName("TrainerDispenser.Trainers");
            var infoMethod = AccessTools.Method(trainersType, "Info", new[] { typeof(Thing) });
            var infoType = AccessTools.TypeByName("TrainerDispenser.TrainerInfo");
            var kindField = AccessTools.Field(infoType, "kind");
            var skillField = AccessTools.Field(infoType, "skill");

            object info = infoMethod.Invoke(null, new object[] { item });
            int kind = (int)kindField.GetValue(info);
            var skillDef = (SkillDef)skillField.GetValue(info);

            var options = new List<FloatMenuOption>();
            foreach (Pawn pawn in pawns)
            {
                var report = (AcceptanceReport)OverviewHelper.CanPawnUseMethod.Invoke(dispenser, new object[] { pawn, item });
                string label = pawn.IsSlaveOfColony
                    ? pawn.LabelShortCap.Colorize(PawnNameColorUtility.PawnNameColorOf(pawn))
                    : pawn.LabelShortCap;

                if (kind == 0 && skillDef != null)
                {
                    SkillRecord skill = pawn.skills?.GetSkill(skillDef);
                    if (skill != null && !skill.TotallyDisabled)
                    {
                        label += $" ({skillDef.skillLabel} {skill.Level})";
                    }
                }

                Pawn captured = pawn;
                if (!report.Accepted)
                {
                    options.Add(new FloatMenuOption($"{label} ({report.Reason ?? "-"})", null, captured, Color.white, MenuOptionPriority.Default, null, null, 0f, null, null, true, 0));
                }
                else
                {
                    options.Add(new FloatMenuOption(label, () =>
                    {
                        OverviewHelper.OrderMethod.Invoke(__instance, new object[] { captured, item });
                    }, captured, Color.white, MenuOptionPriority.Default, null, null, 0f, null, null, true, 0));
                }
            }

            if (options.Count == 0)
            {
                options.Add(new FloatMenuOption("TD_Nobody".Translate(), null, MenuOptionPriority.Default, null, null, 0f, null, null, true, 0));
            }

            __result = options;
            return false;
        }
    }
}
