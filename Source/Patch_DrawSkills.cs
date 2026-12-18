using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_DrawSkills
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "DrawSkills");

        public static bool Prefix(object __instance, Rect rect)
        {
            var dispenserObj = OverviewHelper.DispenserField.GetValue(__instance);
            var dispenser = (Thing)dispenserObj;
            var pawns = (List<Pawn>)OverviewHelper.PawnsField.GetValue(__instance);
            var skillStock = (Dictionary<SkillDef, List<Thing>>)OverviewHelper.SkillStockField.GetValue(__instance);
            var skillTarget = (Dictionary<SkillDef, Pawn>)OverviewHelper.SkillTargetField.GetValue(__instance);
            var scroll = (Vector2)OverviewHelper.ScrollField.GetValue(__instance);

            ManualQueueManager.UpdateSkillStockCache(dispenser, skillStock);

            float nameWidth = OverviewHelper.ExpandedNameWidth;
            float autoWidth = OverviewHelper.AutoColWidth;
            float rowHeight = OverviewHelper.RowHeight;

            bool autoSkills = (bool)OverviewHelper.AutoSkillsField.GetValue(dispenserObj);
            object[] toggleArgs = { new Rect(rect.x, rect.y, 255f, 24f), "TD_AutoSkills".Translate().Resolve(), autoSkills };
            OverviewHelper.AutoToggleLineMethod.Invoke(__instance, toggleArgs);
            OverviewHelper.AutoSkillsField.SetValue(dispenserObj, (bool)toggleArgs[2]);

            GUI.color = OverviewHelper.DimText;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(rect.x + 265f, rect.y + 2f, rect.width - 265f, 24f), "TD_SkillsHint".Translate());
            Text.Font = GameFont.Small;
            GUI.color = Color.white;

            rect.yMin += 30f;
            List<SkillDef> skills = DefDatabase<SkillDef>.AllDefsListForReading
                .OrderByDescending(s => s.listOrder)
                .ToList();

            float colWidth = Mathf.Max(54f, (rect.width - nameWidth - autoWidth - 16f) / skills.Count);
            float headerHeight = 46f;
            float skillsStartX = rect.x + nameWidth + autoWidth;

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(new Rect(rect.x + nameWidth, rect.y, autoWidth, headerHeight), "TD_AutoCol".Translate());

            for (int i = 0; i < skills.Count; i++)
            {
                SkillDef skillDef = skills[i];
                Rect headerRect = new Rect(skillsStartX + i * colWidth, rect.y, colWidth, headerHeight);
                int count = skillStock.TryGetValue(skillDef, out List<Thing> source) ? source.Sum(t => t.stackCount) : 0;

                Widgets.Label(new Rect(headerRect.x, headerRect.y, headerRect.width, 24f), skillDef.skillLabel.CapitalizeFirst());
                GUI.color = (count > 0) ? OverviewHelper.StockColor : OverviewHelper.DimText;
                Widgets.Label(new Rect(headerRect.x, headerRect.y + 22f, headerRect.width, 20f), (count > 0) ? ("x" + count) : "-");
                GUI.color = Color.white;

                Pawn targetPawn = (skillTarget.TryGetValue(skillDef, out Pawn p) && p != null) ? p : null;
                TooltipHandler.TipRegion(headerRect, skillDef.LabelCap + "\n\n" + "TD_SkillHeaderTip".Translate(count, targetPawn != null ? targetPawn.LabelShort : "TD_Nobody".Translate()));
            }

            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
            Widgets.DrawLineHorizontal(rect.x, rect.y + headerHeight, rect.width);

            Rect outRect = new Rect(rect.x, rect.y + headerHeight + 2f, rect.width, rect.height - headerHeight - 2f);
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, pawns.Count * rowHeight);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect, true);

            for (int j = 0; j < pawns.Count; j++)
            {
                Pawn pawn = pawns[j];
                Rect rowRect = new Rect(0f, j * rowHeight, viewRect.width, rowHeight);
                if (j % 2 == 1)
                {
                    Widgets.DrawLightHighlight(rowRect);
                }

                Rect nameClickRect = new Rect(rowRect.x + 2f, rowRect.y, nameWidth - 4f, rowHeight);
                OverviewHelper.DrawPawnPortrait(new Rect(nameClickRect.x, rowRect.y + 2f, 24f, 24f), pawn);

                Rect labelRect = new Rect(nameClickRect.x + OverviewHelper.PortraitOffset, rowRect.y, nameClickRect.width - OverviewHelper.PortraitOffset, rowHeight);
                Text.Anchor = TextAnchor.MiddleLeft;
                OverviewHelper.DrawPawnLabel(labelRect, pawn, pawn.LabelShortCap);
                Text.Anchor = TextAnchor.UpperLeft;

                if (Widgets.ButtonInvisible(nameClickRect, true))
                {
                    CameraJumper.TryJumpAndSelect(pawn, CameraJumper.MovementMode.Pan);
                }

                OverviewHelper.AutoCheckboxMethod.Invoke(__instance, new object[] { new Rect(nameWidth, rowRect.y, autoWidth, rowHeight), pawn });

                for (int k = 0; k < skills.Count; k++)
                {
                    Patch_DrawSkillCell.Draw(__instance, dispenser, new Rect(nameWidth + autoWidth + k * colWidth, rowRect.y, colWidth, rowHeight), pawn, skills[k], skillStock, skillTarget);
                }
            }

            Widgets.EndScrollView();
            OverviewHelper.ScrollField.SetValue(__instance, scroll);
            return false;
        }
    }
}
