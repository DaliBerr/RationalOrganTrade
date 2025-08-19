using HarmonyLib;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;
using System;

namespace RationalOrganTrade
{

    //Add Faction Tag to Organ
    [HarmonyPatch(typeof(MedicalRecipesUtility), nameof(MedicalRecipesUtility.SpawnNaturalPartIfClean))]
    public static class Patch_SpawnNaturalPartIfClean
    {
        // static bool Prepare() => !CompatUtil.AutopsyLoaded;
        [HarmonyPostfix]
        // 原函数签名：
        // public static Thing SpawnNaturalPartIfClean(Pawn pawn, BodyPartRecord part, IntVec3 pos, Map map)
        public static void Postfix(ref Thing __result, Pawn pawn)
        {
            if (__result == null)
            {
                return;
            }
            // Log.Error("Entering Patch_SpawnNaturalPartIfClean");
            var comp = __result.TryGetComp<CompFactionTag>();
            // Log.Message(comp);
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

            // 只要配方原料里含尸体就处理（通常只会有一个）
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
        // 常见签名：GetPricePlayerSell(Thing thing, float priceFactor, bool applyTradeSkill)
        // 若你版本签名不同，可只列出 Thing 参数，其余用 __args 取或多写一个 Overload Patch。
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
        // Postfix 把原枚举“接上去”，然后追加我们的一条
        public static IEnumerable<StatDrawEntry> Postfix(IEnumerable<StatDrawEntry> __result, StatRequest req, ThingDef __instance)
        {
            foreach (var e in __result) yield return e;

            if (!req.HasThing) yield break;

            var thing = req.Thing;
            if (thing == null) yield break;

            var comp = thing.TryGetComp<CompFactionTag>();
            if (comp == null) yield break;

            string label = "Organ_OriginFaction".Translate();           // 或直接写 "所属派系"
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
            var thing = __instance.AnyThing; // 该堆的代表物


            if (thing == null) return __result;
            // Log.Warning("ESSS");
            // 只处理“器官”
            if (thing.def.thingCategories == null ||
                !thing.def.thingCategories.Any(c => c.defName == "BodyPartsNatural"))
                return __result;
            // Log.Warning("Entering Patch_GetPriceTooltip");
            
            var buyer = TradeSession.trader?.Faction;
            var seller = Faction.OfPlayer;

            string reason = OrganTradePriceHelper.ReasonText(thing, buyer);
            float factor = OrganTradePriceHelper.FactionBasedFactor(thing, buyer, seller);
            Log.Message($"{thing.LabelCap} Factor : " + factor);
            if (factor == 1f) return __result; // 无修正

            string line = "PriceFactor".Translate(factor.ToString("F2"), reason);
            return __result + "\n" + line + "\n";
        }
        
    }

    [HarmonyPatch(typeof(TradeDeal), nameof(TradeDeal.TryExecute))]
    public static class Patch_TradeDeal_TryExecute
    {

        private static readonly AccessTools.FieldRef<TradeDeal, List<Tradeable>> _tradeablesRef =
            AccessTools.FieldRefAccess<TradeDeal, List<Tradeable>>("tradeables");
        [HarmonyPrefix]
        static void Prefix(TradeDeal __instance)
        {
            IEnumerable<Tradeable> tradeables =
                (AccessTools.Property(typeof(TradeDeal), "AllTradeables") != null)
                    ? (IEnumerable<Tradeable>)AccessTools.PropertyGetter(typeof(TradeDeal), "AllTradeables").Invoke(__instance, null)
                    : _tradeablesRef(__instance);
            // int organCount = 0;
            // Faction playerFaction = Faction.OfPlayer;
            var buyer = TradeSession.trader?.Faction;
            var seller = Faction.OfPlayer;
            // Log.Message("Entering Patch_TradeDeal_TryExecute");
            foreach (Tradeable tradeable in tradeables)
            {
                if (tradeable.ActionToDo == TradeAction.PlayerSells && tradeable.ThingDef != null && tradeable.ThingDef.IsNaturalOrgan)
                {
                    // 累加器官数量
                    // organCount += Math.Abs(tradeable.CountToTransfer);

                    // 获取该器官的来源派系
                    var comp = tradeable.AnyThing.TryGetComp<CompFactionTag>();

                    var originFaction = comp?.FactionOwner;
                    // Log.Message($"Selling organ faction {originFaction}");
                    // 如果来源派系与玩家是同一个派系，进行好感修改
                    if (originFaction == buyer)
                    {
                        // 对同派系卖出器官，扣除好感
                        int goodwillChange = OrganTradeGoodwillSettings.SameFactionSellGoodwillPenalty * tradeable.CountToTransfer;

                        // 修改好感度
                        buyer.TryAffectGoodwillWith(seller, goodwillChange, true, true);
                        if (OrganTradeGoodwillSettings.SendMessage)
                        {
                            Messages.Message(
                                $"你将 {Math.Abs(tradeable.CountToTransfer)}× {tradeable.ThingDef.label} 卖给了原派系（{originFaction.Name}），对方愤怒（好感 {goodwillChange}）。",
                                MessageTypeDefOf.NegativeEvent);
                        }
                    }

                    if (originFaction.RelationKindWith(seller) == FactionRelationKind.Hostile)
                    {
                        // 对敌对派系卖出器官，增加好感
                        int goodwillChange = OrganTradeGoodwillSettings.HostileFactionSellGoodwillBonus * tradeable.CountToTransfer;

                        // 修改好感度
                        originFaction.TryAffectGoodwillWith(seller, goodwillChange, true, true);
                        if (OrganTradeGoodwillSettings.SendMessage)
                        {
                            Messages.Message(
                                $"你将 {Math.Abs(tradeable.CountToTransfer)}× {tradeable.ThingDef.label} 卖给了敌对派系（{originFaction.Name}），对方喜悦（好感 {goodwillChange}）。",
                                MessageTypeDefOf.NegativeEvent);
                        }
                    }
                }
            }
        }
    }

    // [HarmonyPatch(typeof(FactionGiftUtility), nameof(FactionGiftUtility.GiveGift),  new Type[] { typeof(List<Tradeable>), typeof(Faction), typeof(GlobalTargetInfo) })]
    // public static class Patch_FactionGiftUtility_GiveGift
    // {
    //     [HarmonyPostfix]
    //     public static void Postfix(List<Tradeable> tradeables, Faction giveto,GlobalTargetInfo lookTarget)
    //     {

    //         if (giveto == null || tradeables == null || tradeables.Count == 0) return;

    //         foreach (var tradeable in tradeables)
    //         {

    //             if (tradeable.ThingDef != null && tradeable.ThingDef.IsNaturalOrgan)
    //             {
    //                 var comp = tradeable.AnyThing.TryGetComp<CompFactionTag>();

    //                 var originFaction = comp?.FactionOwner;

    //                 // var giftReceiver = giveto;

    //                 if (originFaction == giveto)
    //                 {
    //                     int goodwillChange = OrganTradeGoodwillSettings.SameFactionSellGoodwillPenalty * tradeable.CountToTransfer;

    //                     // 修改好感度
    //                     giveto.TryAffectGoodwillWith(Faction.OfPlayer, goodwillChange, true, true);
    //                     if (OrganTradeGoodwillSettings.SendMessage)
    //                     {
    //                         Messages.Message(
    //                             $"你将 {Math.Abs(tradeable.CountToTransfer)}× {tradeable.ThingDef.label} 送给了原派系（{originFaction.Name}），对方愤怒（好感 {goodwillChange}）。",
    //                             MessageTypeDefOf.NegativeEvent);
    //                     }
    //                 }
    //                 if (originFaction.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Hostile)
    //                 {
    //                     // 对敌对派系卖出器官，增加好感
    //                     int goodwillChange = OrganTradeGoodwillSettings.HostileFactionSellGoodwillBonus * tradeable.CountToTransfer;

    //                     // 修改好感度
    //                     originFaction.TryAffectGoodwillWith(Faction.OfPlayer, goodwillChange, true, true);
    //                     if (OrganTradeGoodwillSettings.SendMessage)
    //                     {
    //                         Messages.Message(
    //                             $"你将 {Math.Abs(tradeable.CountToTransfer)}× {tradeable.ThingDef.label} 卖给了敌对派系（{originFaction.Name}），对方喜悦（好感 {goodwillChange}）。",
    //                             MessageTypeDefOf.NegativeEvent);
    //                     }
    //                 }

    //             }
    //         }

    //     }
    // }

    public static class OrganTradeGoodwillSettings
    {
        public static int SameFactionSellGoodwillPenalty = 5; // 每个器官 -5 好感（示例）
        public static int HostileFactionSellGoodwillBonus = 5; // 每个器官 +5 好感（示例）
        public static bool SendMessage = true;
    }

}
