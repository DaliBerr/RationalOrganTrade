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
        // 用于 UI 查看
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



        // 保存/读取
        public override void PostExposeData()
        {
            Scribe_References.Look(ref FactionOwner, "FactionOwner");
        }

        // —— 堆叠限制的关键 —— //
        public override bool AllowStackWith(Thing other)
        {
            if (other == null) return false;
            // 只有同类物且对方也有本 Comp 才继续判等
            var otherComp = other.TryGetComp<CompFactionTag>();
            if (otherComp == null) return false;

            // 规则：派系引用必须一致（同时允许“皆为空”的情况）
            return FactionOwner == otherComp.FactionOwner;
        }

        // 当 A 吸收 B 进栈时（已经满足 AllowStackWith）
        public override void PreAbsorbStack(Thing other, int count)
        {
            
        }

        // 当从栈里拆分出一部分时，复制派系到新堆
        public override void PostSplitOff(Thing piece)
        {
            var pieceComp = piece.TryGetComp<CompFactionTag>();
            if (pieceComp != null)
                pieceComp.FactionOwner = this.FactionOwner;
        }
    }
    
}