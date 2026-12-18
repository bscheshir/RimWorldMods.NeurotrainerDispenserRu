using System.Collections;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace NeurotrainerDispenserRu
{
    internal static class Patch_DrawImplantCell
    {
        private static readonly Color QueueHighlightColor = new Color(0.95f, 0.55f, 0.15f, 0.38f);
        private static readonly Color AutoTargetColor = new Color(0.3f, 0.75f, 0.35f, 0.28f);
        private static readonly Texture2D KnownCheck = ContentFinder<Texture2D>.Get("UI/Widgets/CheckOn", true);

        public static void Draw(object instance, Thing dispenser, Rect cell, Pawn p, object info, object selectedImplant)
        {
            var def = (ThingDef)AccessTools.Field(info.GetType(), "def").GetValue(info);
            int maxLevel = (int)AccessTools.Field(info.GetType(), "maxLevel").GetValue(info);
            int level = (int)AccessTools.Method(OverviewHelper.WindowType, "ImplantLevel").Invoke(instance, new object[] { p, info });
            bool maxed = maxLevel > 0 && level >= maxLevel;
            int count = (int)OverviewHelper.StockCountMethod.Invoke(instance, new object[] { def });

            var stockDict = (IDictionary)AccessTools.Field(OverviewHelper.WindowType, "stock").GetValue(instance);
            Thing item = (count > 0 && stockDict.Contains(def)) ? ((IList)stockDict[def])[0] as Thing : null;
            AcceptanceReport report = (item != null) ? (AcceptanceReport)OverviewHelper.UsableMethod.Invoke(instance, new object[] { p, item }) : false;

            ManualQueueManager.GetCellQueueStats(dispenser, p, null, def, out int queuePos, out int queueCount);

            if (info == selectedImplant)
            {
                Widgets.DrawBoxSolid(cell, new Color(1f, 1f, 1f, 0.04f));
            }
            if (queueCount > 0)
            {
                Widgets.DrawBoxSolid(cell.ContractedBy(1f), QueueHighlightColor);
            }
            else if (item != null && report.Accepted)
            {
                Widgets.DrawBoxSolid(cell.ContractedBy(1f), AutoTargetColor);
            }

            Text.Anchor = TextAnchor.MiddleCenter;
            if (level <= 0)
            {
                GUI.color = OverviewHelper.DimText;
                Widgets.Label(cell, "-");
            }
            else if (maxLevel == 1)
            {
                GUI.DrawTexture(new Rect(cell.center.x - 10f, cell.center.y - 10f, 20f, 20f), KnownCheck);
            }
            else
            {
                if (maxed)
                {
                    GUI.color = new Color(0.45f, 0.9f, 0.5f);
                }
                string lvText = (string)AccessTools.Method(OverviewHelper.WindowType, "LevelLabel").Invoke(null, new object[] { info, level });
                Widgets.Label(cell, lvText);
            }
            GUI.color = Color.white;

            if (queueCount > 0)
            {
                Text.Font = GameFont.Tiny;
                GUI.color = OverviewHelper.StockColor;
                Text.Anchor = TextAnchor.UpperLeft;
                Widgets.Label(new Rect(cell.x + 2f, cell.y, cell.width - 4f, 16f), "#" + queuePos);
                Text.Anchor = TextAnchor.LowerLeft;
                Widgets.Label(new Rect(cell.x + 2f, cell.y, cell.width - 4f, cell.height), "x" + queueCount);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
            }
            Text.Anchor = TextAnchor.UpperLeft;

            if (count > 0 || queueCount > 0)
            {
                if (Mouse.IsOver(cell))
                {
                    Widgets.DrawHighlight(cell);
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1)
                    {
                        if (ManualQueueManager.DequeueLast(dispenser, p, null, def))
                        {
                            SoundDefOf.Tick_Low.PlayOneShotOnCamera(null);
                        }
                        Event.current.Use();
                    }
                }
                if (Widgets.ButtonInvisible(cell, false))
                {
                    if (ManualQueueManager.EnqueueItem(dispenser, p, def))
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera(null);
                    }
                    else
                    {
                        SoundDefOf.ClickReject.PlayOneShotOnCamera(null);
                    }
                }

                string extraTip = "";
                if (item != null && !report.Accepted)
                {
                    extraTip += "\n" + "TD_CannotUseShort".Translate(report.Reason ?? "");
                }
                if (queueCount > 0)
                {
                    extraTip += "\n" + "TDRU_QueueItemInfo".Translate(queuePos, queueCount);
                }
                extraTip += "\n" + "TDRU_QueueHint".Translate();
                TooltipHandler.TipRegion(cell, def.LabelCap + extraTip);
            }
        }
    }
}
