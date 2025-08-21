using Verse;
// using HarmonyLib;
using RimWorld;
// using System;
using UnityEngine;
using System.Collections.Generic;
using System.Text;

namespace RationalOrganTrade
{
    internal static class CompatUtil
    {
    }
    public class CompProperties_FactionTag : CompProperties
    {
        public CompProperties_FactionTag()
        {
            compClass = typeof(CompFactionTag);
        }
    }
    public class CompFactionTag : ThingComp
    {
        public Faction FactionOwner;
        public static ModSettings Settings => RationalOrganTradeMod.Settings;
        public override string CompInspectStringExtra()
        {
            if (parent == null)
            {
                Log.Error("CompFactionTag parent is null");
                return null;
            }
            var name = FactionOwner?.Name ?? "Unknown";
            return $"Faction: {name}";
        }


        public override void PostExposeData()
        {
            Scribe_References.Look(ref FactionOwner, "FactionOwner");
        }

        public override bool AllowStackWith(Thing other)
        {
            if (other == null) return false;
            var otherComp = other.TryGetComp<CompFactionTag>();
            if (otherComp == null) return false;

            return FactionOwner == otherComp.FactionOwner;
        }

        public override void PreAbsorbStack(Thing other, int count)
        {
            
        }

        
        public override void PostSplitOff(Thing piece)
        {
            var pieceComp = piece.TryGetComp<CompFactionTag>();
            if (pieceComp != null)
                pieceComp.FactionOwner = this.FactionOwner;
        }
    }
    
}