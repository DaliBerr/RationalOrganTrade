using HarmonyLib;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using System;
using System.Reflection;

namespace RationalOrganTrade.Startup
{

    [StaticConstructorOnStartup]
    public class HarmonyInit : GameComponent
    {
        static HarmonyInit()
        {
            var harmony = new Harmony("Aquin.RationalOrganTrade");
            harmony.PatchAll();
        }
    }
}
