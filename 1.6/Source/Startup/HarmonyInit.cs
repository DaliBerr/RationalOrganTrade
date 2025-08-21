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
    public class RationalOrganTradeMod : Mod
    {
        // public static ModSettings Settings;

        public RationalOrganTradeMod(ModContentPack content) : base(content)
        {
            // 这里使用 HarmonyPatchAll 来应用补丁
            var harmony = new Harmony("Aquin.RationalOrganTrade");
            harmony.PatchAll(); // 此时会应用所有补丁，包括你的空投仓补丁
        }
    }
}
