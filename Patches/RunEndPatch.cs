using HarmonyLib;

namespace Peak.AP
{
    [HarmonyPatch(typeof(Character), "RPCEndGame")]
    public static class RunEndedPatch
    {
        static void Postfix()
        {
            PeakArchipelagoPlugin.RunEnded = true;
        }
    }

    [HarmonyPatch(typeof(EruptionSpawner), "Start")]
    public static class EruptionPrefabCapturePatch
    {
        static void Postfix(EruptionSpawner __instance)
        {
            if (__instance != null && __instance.eruption != null)
            {
                EruptionTrapEffect.SetCachedPrefab(__instance.eruption);
            }
        }
    }

    [HarmonyPatch(typeof(CharacterStats), nameof(CharacterStats.Win))]
    public static class NadirEndingPatch
    {
        static void Postfix(CharacterStats __instance)
        {
            if (__instance.wonViaNadir)
            {
                PeakArchipelagoPlugin._instance?.OnRunEndedInNadir();
            }
        }
    }
}
