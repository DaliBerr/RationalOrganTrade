using HarmonyLib;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using System;

namespace RationalOrganTrade
{

    [HarmonyPatch(typeof(MedicalRecipesUtility), nameof(MedicalRecipesUtility.SpawnNaturalPartIfClean))]
    public static class Patch_SpawnNaturalPartIfClean
    {
        [HarmonyPostfix]
        // 原函数签名：
        // public static Thing SpawnNaturalPartIfClean(Pawn pawn, BodyPartRecord part, IntVec3 pos, Map map)
        public static void Postfix(ref Thing __result, Pawn pawn)
        {
            if (__result == null)
            {
                return;
            }
            var comp = __result.TryGetComp<CompFactionTag>();
            if (comp != null && comp.FactionOwner == null)
            {
                comp.FactionOwner = pawn?.Faction; // 允许为空（未知派系）
            }
        }
    }


    // Add Faction Tag to Organ Products
    [HarmonyPatch(typeof(GenRecipe), "MakeRecipeProducts")]
    public static class MakeRecipeProducts_TagOrganFaction_Postfix
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        public static void Postfix(
            ref IEnumerable<Thing> __result,
            RecipeDef recipeDef,
            Pawn worker,
            List<Thing> ingredients,
            Thing dominantIngredient,
            IBillGiver billGiver,
            Precept_ThingStyle precept = null,
            ThingStyleDef style = null,
            int? overrideGraphicIndex = null)
        {
            if (__result == null || ingredients == null) return;

            var corpse = ingredients.OfType<Corpse>().FirstOrDefault();
            if (corpse == null) return;

            var donorFaction = corpse.InnerPawn?.Faction;

            var list = __result as List<Thing> ?? __result.ToList();

            foreach (var t in list)
            {
                var cats = t.def.thingCategories;
                if (cats != null && cats.Any(c => c.defName == "BodyPartsNatural"))
                {
                    var comp = t.TryGetComp<CompFactionTag>();
                    comp.FactionOwner = donorFaction;
                }
            }

            __result = list;
        }
    }


    //Faction Factor to Organ Price
    [HarmonyPatch(typeof(TradeUtility), nameof(TradeUtility.GetPricePlayerSell))]
    public static class Patch_GetPricePlayerSell
    {
        public static void Postfix(ref float __result, Thing thing)
        {
            var buyer = TradeSession.trader?.Faction;
            var seller = Faction.OfPlayer;
            __result *= OrganTradePriceHelper.FactionBasedFactor(thing, buyer, seller);
        }
    }


    //infocard display
    [HarmonyPatch(typeof(ThingDef), nameof(ThingDef.SpecialDisplayStats))]
    public static class Patch_ThingDef_SpecialDisplayStats
    {
        [HarmonyPostfix]
        public static IEnumerable<StatDrawEntry> Postfix(IEnumerable<StatDrawEntry> __result, StatRequest req, ThingDef __instance)
        {
            foreach (var e in __result) yield return e;

            if (!req.HasThing) yield break;

            var thing = req.Thing;
            if (thing == null) yield break;

            var comp = thing.TryGetComp<CompFactionTag>();
            if (comp == null) yield break;

            string label = "Organ_OriginFaction".Translate();           
            string value = comp.FactionOwner?.Name ?? "unknown".Translate();
            string report = "Organ_OriginFaction_Report".Translate();

            IEnumerable<Dialog_InfoCard.Hyperlink> links = null;
            if (comp.FactionOwner?.def != null)
                links = new[] { new Dialog_InfoCard.Hyperlink(comp.FactionOwner.def) };

            yield return new StatDrawEntry(
                category: StatCategoryDefOf.Basics,
                label: label,
                valueString: value,
                reportText: report,
                displayPriorityWithinCategory: 9990,
                overrideReportTitle: null,
                hyperlinks: links,
                forceUnfinalizedMode: false,
                overridesHideStats: true
            );
        }
    }

    [HarmonyPatch(typeof(Tradeable), "GetPriceTooltip")]
    public static class Patch_GetPriceTooltip
    {
        [HarmonyPostfix]
        public static string Postfix(string __result, Tradeable __instance)
        {
            var thing = __instance.AnyThing; 


            if (thing == null) return __result;


            if (thing.def.thingCategories == null ||
                !thing.def.thingCategories.Any(c => c.defName == "BodyPartsNatural"))
                return __result;
            
            var buyer = TradeSession.trader?.Faction;
            var seller = Faction.OfPlayer;

            string reason = OrganTradePriceHelper.ReasonText(thing, buyer);
            float factor = OrganTradePriceHelper.FactionBasedFactor(thing, buyer, seller);
            // Log.Message($"{thing.LabelCap} Factor : " + factor);
            if (factor == 1f) return __result; // 无修正

            string line = "PriceFactor: x".Translate(factor.ToString("F2"), reason);
            return __result + "\n" + line + "\n";
        }
        
    }

    [HarmonyPatch(typeof(TradeDeal), nameof(TradeDeal.TryExecute))]
    public static class Patch_TradeDeal_TryExecute
    {
        public static ModSettings Settings => RationalOrganTradeMod.Settings;
        private static readonly AccessTools.FieldRef<TradeDeal, List<Tradeable>> _tradeablesRef =
            AccessTools.FieldRefAccess<TradeDeal, List<Tradeable>>("tradeables");
        [HarmonyPrefix]
        static void Prefix(TradeDeal __instance)
        {
            
            IEnumerable<Tradeable> tradeables =
                (AccessTools.Property(typeof(TradeDeal), "AllTradeables") != null)
                    ? (IEnumerable<Tradeable>)AccessTools.PropertyGetter(typeof(TradeDeal), "AllTradeables").Invoke(__instance, null)
                    : _tradeablesRef(__instance);


            var buyer = TradeSession.trader?.Faction;
            var seller = Faction.OfPlayer;


            foreach (Tradeable tradeable in tradeables)
            {
                if (tradeable.ActionToDo == TradeAction.PlayerSells && tradeable.ThingDef != null && tradeable.ThingDef.IsNaturalOrgan)
                {

                    var comp = tradeable.AnyThing.TryGetComp<CompFactionTag>();

                    var originFaction = comp?.FactionOwner;

                    if (originFaction == buyer)
                    {

                        int goodwillChange = Settings.SameFactionSellGoodwillPenalty * tradeable.CountToTransfer;

                        buyer.TryAffectGoodwillWith(seller, goodwillChange, true, true);

                        Messages.Message("TradeMessage_SellToSameFaction".Translate(
                            Math.Abs(tradeable.CountToTransfer),
                            tradeable.ThingDef.label,
                            originFaction.Name,
                            goodwillChange
                        ), MessageTypeDefOf.NegativeEvent);
                        
                        // return;
                    }

                    else if (originFaction.RelationKindWith(buyer) == FactionRelationKind.Hostile)
                    {
                        int goodwillChange = -Settings.HostileFactionSellGoodwillBonus * tradeable.CountToTransfer;

                        buyer.TryAffectGoodwillWith(seller, goodwillChange, true, true);

                        Messages.Message("TradeMessage_SellToHostileFaction".Translate(
                            Math.Abs(tradeable.CountToTransfer),
                            tradeable.ThingDef.label,
                            originFaction.Name,
                            goodwillChange
                        ), MessageTypeDefOf.PositiveEvent);
                        
                    }
                }
            }
        }
    }

    // [HarmonyPatch(typeof(FactionGiftUtility), nameof(FactionGiftUtility.GiveGift), new Type[] { typeof(List<Tradeable>), typeof(Faction), typeof(GlobalTargetInfo) })]
    // // [HarmonyPriority(Priority.First)]
    // public static class Patch_FactionGiftUtility_GiveGift
    // {
    //     public static ModSettings Settings => RationalOrganTradeMod.Settings;

    //     [HarmonyPrefix]
    //     public static void Prefix(List<Tradeable> tradeables, Faction giveTo, GlobalTargetInfo lookTarget)
    //     {
    //         // Log.Warning("Entering Give Gift");
    //         if (giveTo == null || tradeables == null || tradeables.Count == 0) return;

    //         foreach (var tradeable in tradeables)
    //         {

    //             if (tradeable.ThingDef != null && tradeable.ThingDef.IsNaturalOrgan)
    //             {
    //                 var comp = tradeable.AnyThing.TryGetComp<CompFactionTag>();

    //                 var originFaction = comp?.FactionOwner;

    //                 // var giftReceiver = giveto;

    //                 if (originFaction == giveTo)
    //                 {
    //                     int goodwillChange = Settings.SameFactionSellGoodwillPenalty * tradeable.CountToTransfer;

    //                     // 修改好感度
    //                     giveTo.TryAffectGoodwillWith(Faction.OfPlayer, goodwillChange, true, true);

            
    //                     Messages.Message(
    //                         $"你将 {Math.Abs(tradeable.CountToTransfer)}× {tradeable.ThingDef.label} 送给了原派系（{originFaction.Name}），对方愤怒（好感 {goodwillChange}）。",
    //                         MessageTypeDefOf.NegativeEvent);
                        
    //                 }
    //                 if (originFaction.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Hostile)
    //                 {
    //                     // 对敌对派系卖出器官，增加好感
    //                     int goodwillChange = Settings.HostileFactionSellGoodwillBonus * tradeable.CountToTransfer;

    //                     // 修改好感度
    //                     originFaction.TryAffectGoodwillWith(Faction.OfPlayer, goodwillChange, true, true);

    //                         Messages.Message(
    //                             $"你将 {Math.Abs(tradeable.CountToTransfer)}× {tradeable.ThingDef.label} 卖给了敌对派系（{originFaction.Name}），对方喜悦（好感 {goodwillChange}）。",
    //                             MessageTypeDefOf.NegativeEvent);
                        
    //                 }

    //             }
    //         }

    //     }
    // }


    [HarmonyPatch(typeof(TransportersArrivalAction_GiveGift), nameof(TransportersArrivalAction_GiveGift.Arrived))]
    public static class Patch_TransportersArrivalAction_GiveGift_Arrived
    {
        private static readonly AccessTools.FieldRef<TransportersArrivalAction_GiveGift, Settlement> _settlementRef =
            AccessTools.FieldRefAccess<TransportersArrivalAction_GiveGift, Settlement>("settlement");


        [HarmonyPrefix]
        public static void Prefix(List<ActiveTransporterInfo> transporters, PlanetTile tile, TransportersArrivalAction_GiveGift __instance)
        {
            // Log.Warning("Entering TransportersArrivalAction_GiveGift.Arrived");
            var seller = Faction.OfPlayer;
            Settlement settlement = _settlementRef(__instance);
            // Log.Message($"{settlement.Faction}");
            foreach (var transporter in transporters)
            {
                foreach (var item in transporter.innerContainer) {
                    if(item.def.thingCategories == null || !item.def.thingCategories.Any(c => c.defName == "BodyPartsNatural"))
                        continue;

                    var comp = item.TryGetComp<CompFactionTag>();
                    if (comp != null && comp.FactionOwner != null)
                    {
                        var originFaction = comp.FactionOwner;
                        if (originFaction == settlement.Faction)
                        {
                            int goodwillChange = -RationalOrganTradeMod.Settings.SameFactionSellGoodwillPenalty * Math.Abs(item.stackCount);
                            settlement.Faction.TryAffectGoodwillWith(seller, goodwillChange, true, true);
                            Messages.Message("TradeMessage_SellToSameFaction".Translate(
                                Math.Abs(item.stackCount),
                                item.LabelCap,
                                originFaction.Name,
                                goodwillChange
                            ), MessageTypeDefOf.NegativeEvent);
                        }
                        else if (originFaction.RelationKindWith(settlement.Faction) == FactionRelationKind.Hostile)
                        {
                            int goodwillChange = RationalOrganTradeMod.Settings.HostileFactionSellGoodwillBonus * Math.Abs(item.stackCount);
                            settlement.Faction.TryAffectGoodwillWith(seller, goodwillChange, true, true);
                            Messages.Message("TradeMessage_SellToHostileFaction".Translate(
                                Math.Abs(item.stackCount),
                                item.LabelCap,
                                originFaction.Name,
                                goodwillChange
                            ), MessageTypeDefOf.PositiveEvent);
                        }
                    }
                }
            }
        }
    }

}
