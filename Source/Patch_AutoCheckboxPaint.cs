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
    public static class Patch_AutoCheckboxPaint
    {
        private static bool isPainting;
        private static bool paintTargetValue;
        private static readonly HashSet<int> PaintedThisStroke = new HashSet<int>();

        private static readonly FieldInfo ExcludedField = AccessTools.Field(OverviewHelper.BuildingType, "excluded");
        private static readonly MethodInfo SetDirtyMethod = AccessTools.Method(OverviewHelper.BuildingType, "SetDirty");
        private static readonly FieldInfo LastRefreshFrameField = AccessTools.Field(OverviewHelper.WindowType, "lastRefreshFrame");

        public static MethodBase TargetMethod() => AccessTools.Method(OverviewHelper.WindowType, "AutoCheckbox", new[] { typeof(Rect), typeof(Pawn) });

        public static bool Prefix(object __instance, Rect r, Pawn p)
        {
            if (p == null)
            {
                return false;
            }

            if (isPainting && (Event.current.type == EventType.MouseUp || !Input.GetMouseButton(0)))
            {
                isPainting = false;
                PaintedThisStroke.Clear();
            }

            object dispenser = OverviewHelper.DispenserField.GetValue(__instance);
            var excluded = ExcludedField?.GetValue(dispenser) as ICollection<Pawn>;
            if (excluded == null)
            {
                return true;
            }

            bool currentlyIncluded = !excluded.Contains(p);
            Vector2 checkPos = new Vector2(r.x + (r.width - 24f) / 2f, r.y + (r.height - 24f) / 2f);
            Rect hitRect = new Rect(r.x, r.y, r.width, r.height);

            if (Mouse.IsOver(hitRect))
            {
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0)
                {
                    isPainting = true;
                    paintTargetValue = !currentlyIncluded;
                    PaintedThisStroke.Clear();
                    ApplyState(__instance, dispenser, excluded, p, paintTargetValue);
                    PaintedThisStroke.Add(p.thingIDNumber);
                    Event.current.Use();
                }
                else if (isPainting && Input.GetMouseButton(0) && !PaintedThisStroke.Contains(p.thingIDNumber))
                {
                    ApplyState(__instance, dispenser, excluded, p, paintTargetValue);
                    PaintedThisStroke.Add(p.thingIDNumber);
                    if (Event.current.type == EventType.MouseDrag)
                    {
                        Event.current.Use();
                    }
                }
            }

            bool drawState = !excluded.Contains(p);
            Widgets.Checkbox(checkPos, ref drawState, 24f, false, false, null, null);
            TooltipHandler.TipRegion(r, "TD_AutoIncludeTip".Translate(p.LabelShort));
            return false;
        }

        private static void ApplyState(object windowInstance, object dispenser, ICollection<Pawn> excluded, Pawn p, bool include)
        {
            bool wasIncluded = !excluded.Contains(p);
            if (wasIncluded == include)
            {
                return;
            }

            if (include)
            {
                excluded.Remove(p);
                SoundDefOf.Checkbox_TurnedOn.PlayOneShotOnCamera(null);
            }
            else
            {
                excluded.Add(p);
                SoundDefOf.Checkbox_TurnedOff.PlayOneShotOnCamera(null);
            }

            SetDirtyMethod?.Invoke(dispenser, null);
            LastRefreshFrameField?.SetValue(windowInstance, -1000);
        }
    }
}
