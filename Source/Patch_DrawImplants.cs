using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_DrawImplants
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "DrawImplantGrid");

        public static bool Prefix(object __instance, Rect rect, object columns)
        {
            var dispenser = (Thing)OverviewHelper.DispenserField.GetValue(__instance);
            var cols = (IList)columns;
            var pawns = (List<Pawn>)OverviewHelper.PawnsField.GetValue(__instance);
            var selectedImplant = OverviewHelper.SelectedImplantField.GetValue(__instance);
            var implantScroll = (Vector2)OverviewHelper.ImplantScrollField.GetValue(__instance);

            float nameWidth = OverviewHelper.ExpandedNameWidth;
            float rowHeight = OverviewHelper.RowHeight;

            float colWidth = Mathf.Clamp((rect.width - nameWidth - 16f) / cols.Count, 36f, 80f);
            float iconSize = Mathf.Min(32f, colWidth - 6f);
            Rect viewRect = new Rect(0f, 0f, Mathf.Max(rect.width - 16f, nameWidth + cols.Count * colWidth), 56f + pawns.Count * rowHeight);
            Widgets.BeginScrollView(rect, ref implantScroll, viewRect, true);

            for (int i = 0; i < cols.Count; i++)
            {
                object info = cols[i];
                var def = (ThingDef)AccessTools.Field(info.GetType(), "def").GetValue(info);
                Rect headerRect = new Rect(nameWidth + i * colWidth, 0f, colWidth, 54f);
                if (info == selectedImplant)
                {
                    Widgets.DrawHighlightSelected(headerRect);
                }
                else if (Mouse.IsOver(headerRect))
                {
                    Widgets.DrawHighlight(headerRect);
                }

                Widgets.ThingIcon(new Rect(headerRect.x + (colWidth - iconSize) / 2f, headerRect.y + 2f + (32f - iconSize) / 2f, iconSize, iconSize), def, null, null, 1f, null, null, 1f);
                int count = (int)OverviewHelper.StockCountMethod.Invoke(__instance, new object[] { def });

                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = (count > 0) ? OverviewHelper.StockColor : OverviewHelper.DimText;
                Widgets.Label(new Rect(headerRect.x, headerRect.y + 34f, headerRect.width, 18f), (count > 0) ? ("x" + count) : "-");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;

                TooltipHandler.TipRegion(headerRect, () => (string)OverviewHelper.ImplantHeaderTipMethod.Invoke(__instance, new object[] { info, count }), def.shortHash);
                if (Widgets.ButtonInvisible(headerRect, true))
                {
                    OverviewHelper.SelectedImplantField.SetValue(__instance, info);
                    OverviewHelper.DetailScrollField.SetValue(__instance, Vector2.zero);
                    SoundDefOf.Tick_High.PlayOneShotOnCamera(null);
                }
            }

            Widgets.DrawLineHorizontal(0f, 54f, viewRect.width);

            for (int j = 0; j < pawns.Count; j++)
            {
                Pawn pawn = pawns[j];
                Rect rowRect = new Rect(0f, 56f + j * rowHeight, viewRect.width, rowHeight);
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

                for (int k = 0; k < cols.Count; k++)
                {
                    Patch_DrawImplantCell.Draw(__instance, dispenser, new Rect(nameWidth + k * colWidth, rowRect.y, colWidth, rowHeight), pawn, cols[k], selectedImplant);
                }
            }

            Widgets.EndScrollView();
            OverviewHelper.ImplantScrollField.SetValue(__instance, implantScroll);
            return false;
        }
    }
}
