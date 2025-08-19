using Verse;
using HarmonyLib;

namespace RationalOrganTrade.Startup
{
    [StaticConstructorOnStartup]
    public static class HarmonyInit
    {
        static HarmonyInit()
        {
            var harmony = new Harmony("com.RationalOrganTrade");
            harmony.PatchAll();
        }
    }
}
