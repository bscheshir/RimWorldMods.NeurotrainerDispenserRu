using HarmonyLib;
using Verse;

namespace NeurotrainerDispenserRu
{
    [StaticConstructorOnStartup]
    public static class ModEntry
    {
        static ModEntry()
        {
            var harmony = new Harmony("BSCheshir.NeurotrainerDispenserRu");
            harmony.PatchAll();
        }
    }
}
