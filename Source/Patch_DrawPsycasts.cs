using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace NeurotrainerDispenserRu
{
    [HarmonyPatch]
    public static class Patch_DrawPsyPawnList
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "DrawPsyPawnList");

        public static bool Prefix(object __instance, Rect rect)
        {
            var pawns = (List<Pawn>)OverviewHelper.PawnsField.GetValue(__instance);
            var selected = (Pawn)OverviewHelper.SelectedField.GetValue(__instance);
            var pawnScroll = (Vector2)OverviewHelper.PawnScrollField.GetValue(__instance);

            Widgets.DrawMenuSection(rect);
            rect = rect.ContractedBy(4f);
            float itemHeight = 40f;
            Rect viewRect = new Rect(0f, 0f, rect.width - 16f, pawns.Count * itemHeight);
            Widgets.BeginScrollView(rect, ref pawnScroll, viewRect, true);

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                Rect rowRect = new Rect(0f, i * itemHeight, viewRect.width, itemHeight);
                if (pawn == selected)
                {
                    Widgets.DrawHighlightSelected(rowRect);
                }
                else if (Mouse.IsOver(rowRect))
                {
                    Widgets.DrawHighlight(rowRect);
                }

                OverviewHelper.AutoCheckboxMethod.Invoke(__instance, new object[] { new Rect(rowRect.xMax - 30f, rowRect.y, 30f, itemHeight), pawn });

                Rect butRect = new Rect(rowRect.x + 2f, rowRect.y, rowRect.width - 34f, itemHeight);
                OverviewHelper.DrawPawnPortrait(new Rect(butRect.x, butRect.y + 3f, 34f, 34f), pawn);

                float textX = butRect.x + 38f;
                float textW = butRect.width - 38f;
                OverviewHelper.DrawPawnLabel(new Rect(textX, butRect.y + 1f, textW, 22f), pawn, pawn.LabelShortCap);

                GUI.color = OverviewHelper.DimText;
                Text.Font = GameFont.Tiny;
                string summary = (string)OverviewHelper.PsySummaryMethod.Invoke(__instance, new object[] { pawn });
                Widgets.Label(new Rect(textX, butRect.y + 20f, textW, 18f), summary);
                Text.Font = GameFont.Small;
                GUI.color = Color.white;

                if (Widgets.ButtonInvisible(butRect, true))
                {
                    OverviewHelper.SelectedField.SetValue(__instance, pawn);
                    SoundDefOf.Tick_High.PlayOneShotOnCamera(null);
                }
            }

            Widgets.EndScrollView();
            OverviewHelper.PawnScrollField.SetValue(__instance, pawnScroll);
            return false;
        }
    }

    [HarmonyPatch]
    public static class Patch_DrawPsyPawn
    {
        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "DrawPsyPawn");

        public static bool Prefix(object __instance, Rect rect, Pawn p)
        {
            var dispenser = OverviewHelper.DispenserField.GetValue(__instance);
            var scroll = (Vector2)OverviewHelper.ScrollField.GetValue(__instance);
            var psyFilter = (int)OverviewHelper.PsyFilterField.GetValue(__instance);
            float lastPsyHeight = (float)OverviewHelper.LastPsyHeightField.GetValue(__instance);

            OverviewHelper.DrawPawnPortrait(new Rect(rect.x, rect.y - 1f, 26f, 26f), p);
            string summary = (string)OverviewHelper.PsySummaryMethod.Invoke(__instance, new object[] { p });
            OverviewHelper.DrawPawnLabel(new Rect(rect.x + 30f, rect.y, 276f, 26f), p, p.LabelShortCap + " - " + summary);

            var trainersType = AccessTools.TypeByName("TrainerDispenser.Trainers");
            var infoMethod = trainersType?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == "Info" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(Thing));
            var kindField = AccessTools.Field(AccessTools.TypeByName("TrainerDispenser.TrainerInfo"), "kind");
            var stored = (IReadOnlyList<Thing>)OverviewHelper.StoredProp.GetValue(dispenser);

            List<Thing> neuroformers = stored
                .Where(t => kindField?.GetValue(infoMethod?.Invoke(null, new object[] { t }))?.ToString() == "Neuroformer")
                .ToList();

            Rect buttonRect = new Rect(rect.x + 310f, rect.y - 2f, 230f, 28f);
            int totalNeuro = neuroformers.Sum(t => t.stackCount);
            if (totalNeuro > 0)
            {
                var report = (AcceptanceReport)OverviewHelper.UsableMethod.Invoke(__instance, new object[] { p, neuroformers[0] });
                if (Widgets.ButtonText(buttonRect, "TD_UseNeuroformer".Translate(totalNeuro), true, true, report.Accepted, null) && report.Accepted)
                {
                    OverviewHelper.OrderMethod.Invoke(__instance, new object[] { p, neuroformers[0] });
                }
                if (!report.Accepted)
                {
                    TooltipHandler.TipRegion(buttonRect, "TD_CannotUseShort".Translate(report.Reason ?? ""));
                }
            }
            else
            {
                GUI.color = OverviewHelper.DimText;
                Widgets.Label(new Rect(buttonRect.x, rect.y, buttonRect.width, 26f), "TD_NoNeuroformers".Translate());
                GUI.color = Color.white;
            }

            float filterX = rect.xMax - 276f;
            string[] filterNames = { "All", "Missing", "Stored" };
            for (int i = 0; i < 3; i++)
            {
                Rect filterRect = new Rect(filterX, rect.y - 2f, 88f, 28f);
                if (psyFilter == i)
                {
                    Widgets.DrawHighlightSelected(filterRect);
                }
                if (Widgets.ButtonText(filterRect, ("TD_Filter" + filterNames[i]).Translate(), true, true, true, null))
                {
                    OverviewHelper.PsyFilterField.SetValue(__instance, i);
                }
                filterX += 92f;
            }

            rect.yMin += 32f;
            Widgets.DrawMenuSection(rect);
            Rect outRect = rect.ContractedBy(6f);
            float width = outRect.width - 16f;
            Rect viewRect = new Rect(0f, 0f, width, lastPsyHeight);
            Widgets.BeginScrollView(outRect, ref scroll, viewRect, true);

            bool vpeActive = (bool)AccessTools.Field(trainersType, "VpeActive").GetValue(null);
            var allPsycasts = ((IEnumerable)AccessTools.PropertyGetter(trainersType, "AllPsycasts").Invoke(null, null)).Cast<object>().ToList();
            var infoType = AccessTools.TypeByName("TrainerDispenser.TrainerInfo");
            var pathField = AccessTools.Field(infoType, "path");
            var levelField = AccessTools.Field(infoType, "level");

            float y = 0f;
            if (vpeActive)
            {
                var vpeType = AccessTools.TypeByName("TrainerDispenser.Vpe");
                var paths = (List<Def>)AccessTools.PropertyGetter(vpeType, "Paths").Invoke(null, null);
                var pathColorMethod = AccessTools.Method(vpeType, "PathColor");

                foreach (Def path in paths)
                {
                    IList entries = CreateTypedList(infoType, allPsycasts.Where(i => Equals(pathField.GetValue(i), path)));
                    string header = (string)OverviewHelper.PathHeaderMethod.Invoke(__instance, new object[] { p, path });
                    y = (float)OverviewHelper.DrawPsyGroupMethod.Invoke(__instance, new object[] { p, header, (Color)pathColorMethod.Invoke(null, new object[] { path }), entries, width, y });
                }

                IList otherEntries = CreateTypedList(infoType, allPsycasts.Where(i => pathField.GetValue(i) == null));
                if (otherEntries.Count > 0)
                {
                    y = (float)OverviewHelper.DrawPsyGroupMethod.Invoke(__instance, new object[] { p, "TD_OtherPsycasts".Translate().Resolve(), Color.gray, otherEntries, width, y });
                }
            }
            else
            {
                foreach (var group in allPsycasts.GroupBy(i => (int)levelField.GetValue(i)).OrderBy(g => g.Key))
                {
                    IList entries = CreateTypedList(infoType, group);
                    y = (float)OverviewHelper.DrawPsyGroupMethod.Invoke(__instance, new object[] { p, "TD_PsycastLevel".Translate(group.Key).Resolve(), new Color(0.3f, 0.3f, 0.45f), entries, width, y });
                }
            }

            if (y == 0f)
            {
                Widgets.Label(new Rect(0f, 0f, width, 30f), "TD_NothingToShow".Translate());
                y = 30f;
            }

            OverviewHelper.LastPsyHeightField.SetValue(__instance, y);
            Widgets.EndScrollView();
            OverviewHelper.ScrollField.SetValue(__instance, scroll);
            return false;
        }

        private static IList CreateTypedList(Type elementType, IEnumerable<object> items)
        {
            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType));
            foreach (object item in items)
            {
                list.Add(item);
            }
            return list;
        }
    }
}
