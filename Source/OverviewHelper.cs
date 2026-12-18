using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NeurotrainerDispenserRu
{
    internal static class OverviewHelper
    {
        public const float PortraitOffset = 28f;
        public const float ExpandedNameWidth = 150f + PortraitOffset; // 178f
        public const float AutoColWidth = 34f;
        public const float RowHeight = 28f;

        public static readonly Color DimText = new Color(0.6f, 0.6f, 0.6f);
        public static readonly Color StockColor = new Color(1f, 0.85f, 0.35f);

        public static readonly Type WindowType = AccessTools.TypeByName("TrainerDispenser.Window_TrainerOverview");
        public static readonly Type BuildingType = AccessTools.TypeByName("TrainerDispenser.Building_TrainerDispenser");

        public static readonly FieldInfo DispenserField = AccessTools.Field(WindowType, "dispenser");
        public static readonly FieldInfo AutoSkillsField = AccessTools.Field(BuildingType, "autoSkills");
        public static readonly PropertyInfo StoredProp = AccessTools.Property(BuildingType, "Stored");
        public static readonly MethodInfo CanPawnUseMethod = AccessTools.Method(BuildingType, "CanPawnUse", new[] { typeof(Pawn), typeof(Thing) });

        public static readonly FieldInfo PawnsField = AccessTools.Field(WindowType, "pawns");
        public static readonly FieldInfo SelectedField = AccessTools.Field(WindowType, "selected");
        public static readonly FieldInfo ScrollField = AccessTools.Field(WindowType, "scroll");
        public static readonly FieldInfo PawnScrollField = AccessTools.Field(WindowType, "pawnScroll");
        public static readonly FieldInfo ImplantScrollField = AccessTools.Field(WindowType, "implantScroll");
        public static readonly FieldInfo SelectedImplantField = AccessTools.Field(WindowType, "selectedImplant");
        public static readonly FieldInfo DetailScrollField = AccessTools.Field(WindowType, "detailScroll");
        public static readonly FieldInfo SkillStockField = AccessTools.Field(WindowType, "skillStock");
        public static readonly FieldInfo SkillTargetField = AccessTools.Field(WindowType, "skillTarget");
        public static readonly FieldInfo PsyFilterField = AccessTools.Field(WindowType, "psyFilter");
        public static readonly FieldInfo LastPsyHeightField = AccessTools.Field(WindowType, "lastPsyHeight");

        public static readonly MethodInfo AutoToggleLineMethod = AccessTools.Method(WindowType, "AutoToggleLine");
        public static readonly MethodInfo AutoCheckboxMethod = AccessTools.Method(WindowType, "AutoCheckbox");
        public static readonly MethodInfo DrawSkillCellMethod = AccessTools.Method(WindowType, "DrawSkillCell");
        public static readonly MethodInfo PsySummaryMethod = AccessTools.Method(WindowType, "PsySummary");
        public static readonly MethodInfo UsableMethod = AccessTools.Method(WindowType, "Usable");
        public static readonly MethodInfo OrderMethod = AccessTools.Method(WindowType, "Order");
        public static readonly MethodInfo PathHeaderMethod = AccessTools.Method(WindowType, "PathHeader");
        public static readonly MethodInfo DrawPsyGroupMethod = AccessTools.Method(WindowType, "DrawPsyGroup");
        public static readonly MethodInfo StockCountMethod = AccessTools.Method(WindowType, "StockCount");
        public static readonly MethodInfo ImplantHeaderTipMethod = AccessTools.Method(WindowType, "ImplantHeaderTip");
        public static readonly MethodInfo DrawImplantCellMethod = AccessTools.Method(WindowType, "DrawImplantCell");

        public static void DrawPawnPortrait(Rect rect, Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            RenderTexture portrait = PortraitsCache.Get(pawn, new Vector2(rect.width, rect.height), Rot4.South, default(Vector3), 1f, true, true, true, true, null, null, false, null);
            GUI.DrawTexture(rect, portrait);
        }

        public static void DrawPawnLabel(Rect rect, Pawn pawn, string text)
        {
            Color prevColor = GUI.color;
            if (pawn != null && pawn.IsSlaveOfColony)
            {
                GUI.color = PawnNameColorUtility.PawnNameColorOf(pawn);
            }
            Widgets.Label(rect, text);
            GUI.color = prevColor;
        }

        public static void SortPawnsByColonistBar(List<Pawn> pawns)
        {
            if (pawns == null || pawns.Count <= 1 || Find.ColonistBar == null)
            {
                return;
            }
            List<ColonistBar.Entry> entries = Find.ColonistBar.Entries;
            pawns.Sort((a, b) =>
            {
                int idxA = entries.FindIndex(e => e.pawn == a);
                int idxB = entries.FindIndex(e => e.pawn == b);
                if (idxA < 0) idxA = int.MaxValue;
                if (idxB < 0) idxB = int.MaxValue;
                return idxA.CompareTo(idxB);
            });
        }
    }
}
