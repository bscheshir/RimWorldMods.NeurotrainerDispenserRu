using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace NeurotrainerDispenserRu
{
    internal static class Patch_DrawSkillCell
    {
        private static readonly Color BlockedGeneColor = new Color(0.85f, 0.2f, 0.2f, 0.35f);
        private static readonly Color QueueHighlightColor = new Color(0.95f, 0.55f, 0.15f, 0.38f);
        private static readonly Color AutoTargetColor = new Color(0.3f, 0.75f, 0.35f, 0.28f);

        public static void Draw(object instance, Thing dispenser, Rect cell, Pawn p, SkillDef skill, Dictionary<SkillDef, List<Thing>> skillStock, Dictionary<SkillDef, Pawn> skillTarget)
        {
            SkillRecord rec = p.skills.GetSkill(skill);
            bool hasStock = skillStock.TryGetValue(skill, out List<Thing> items) && items.Count > 0;
            int totalStockCount = hasStock ? items.Sum(t => t.stackCount) : 0;

            Gene blockingGene = SkillGeneHelper.GetBlockingGene(p, skill, out int aptitudeOffset);
            bool blockedByGene = blockingGene != null;
            bool isAutoTarget = !blockedByGene && hasStock && skillTarget.TryGetValue(skill, out Pawn targetPawn) && targetPawn == p;

            ManualQueueManager.GetCellQueueStats(dispenser, p, skill, null, out int queuePos, out int queueCount);

            if (blockedByGene)
            {
                Widgets.DrawBoxSolid(cell.ContractedBy(1f), BlockedGeneColor);
            }
            else if (isAutoTarget)
            {
                Widgets.DrawBoxSolid(cell.ContractedBy(1f), AutoTargetColor);
            }

            if (queueCount > 0)
            {
                Widgets.DrawBoxSolid(cell.ContractedBy(1f), QueueHighlightColor);
            }

            Text.Anchor = TextAnchor.MiddleCenter;
            if (rec == null || rec.TotallyDisabled)
            {
                GUI.color = OverviewHelper.DimText;
                Widgets.Label(cell, "-");
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
                TooltipHandler.TipRegion(cell, skill.LabelCap + ": " + "SkillDisabled".Translate());
                return;
            }

            Widgets.Label(new Rect(cell.x, cell.y, cell.width - 12f, cell.height), rec.Level.ToString());
            Text.Anchor = TextAnchor.UpperLeft;

            if (rec.passion != Passion.None)
            {
                Texture2D image = (rec.passion == Passion.Major) ? SkillUI.PassionMajorIcon : SkillUI.PassionMinorIcon;
                GUI.DrawTexture(new Rect(cell.xMax - 16f, cell.y + (cell.height - 14f) / 2f, 14f, 14f), image);
            }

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
                Text.Anchor = TextAnchor.UpperLeft;
            }

            AcceptanceReport report = hasStock ? (AcceptanceReport)OverviewHelper.UsableMethod.Invoke(instance, new object[] { p, items[0] }) : false;

            if (hasStock || queueCount > 0)
            {
                if (Mouse.IsOver(cell))
                {
                    Widgets.DrawHighlight(cell);
                    if (Event.current.type == EventType.MouseDown && Event.current.button == 1)
                    {
                        if (ManualQueueManager.DequeueLast(dispenser, p, skill, null))
                        {
                            SoundDefOf.Tick_Low.PlayOneShotOnCamera(null);
                        }
                        Event.current.Use();
                    }
                }
                if (Widgets.ButtonInvisible(cell, false))
                {
                    bool ctrlHeld = Event.current.control || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                    if ((!blockedByGene || ctrlHeld) && ManualQueueManager.EnqueueSkill(dispenser, p, skill, totalStockCount, ctrlHeld))
                    {
                        SoundDefOf.Tick_High.PlayOneShotOnCamera(null);
                    }
                    else
                    {
                        SoundDefOf.ClickReject.PlayOneShotOnCamera(null);
                    }
                }
            }

            TooltipHandler.TipRegion(cell, () =>
            {
                string text = $"{p.LabelShortCap}: {skill.LabelCap} {rec.Level} ({rec.LevelDescriptor})\n{rec.xpSinceLastLevel:F0} / {rec.XpRequiredForLevelUp:F0} XP";
                if (rec.passion != Passion.None)
                {
                    text += "\n" + "TD_Passion".Translate((rec.passion == Passion.Major) ? "PassionMajor".Translate() : "PassionMinor".Translate());
                }
                if (blockedByGene)
                {
                    text += "\n\n" + "TDRU_BlockedByGene".Translate(blockingGene.LabelCap, aptitudeOffset).Colorize(ColorLibrary.RedReadable);
                }
                else if (isAutoTarget)
                {
                    text += "\n\n" + "TD_SkillAutoTarget".Translate();
                }
                if (hasStock)
                {
                    text += "\n\n" + (report.Accepted ? "TD_ClickToUse".Translate(items[0].LabelNoCount) : "TD_CannotUseShort".Translate(report.Reason ?? ""));
                }
                if (queueCount > 0)
                {
                    text += "\n" + "TDRU_QueueItemInfo".Translate(queuePos, queueCount);
                }
                if (hasStock || queueCount > 0)
                {
                    text += "\n" + (blockedByGene ? "TDRU_ForceQueueGeneHint".Translate() : "TDRU_QueueHint".Translate());
                }
                return text;
            }, Gen.HashCombineInt(p.thingIDNumber, skill.shortHash));
        }
    }
}
