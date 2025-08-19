using HarmonyLib;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using RimWorld.Planet;

namespace RationalOrganTrade
{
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


    [HarmonyPatch(typeof(Tradeable), "InitPriceDataIfNeeded")]
    public static class Patch_Tradeable_InitPriceData
    {
        [HarmonyPostfix]
        public static void Postfix(
            Tradeable __instance,
            ref float ___pricePlayerBuy,
            ref float ___pricePlayerSell)
        {
            Log.Warning("Entering Patch_Tradeable_InitPriceData");
            var thing = __instance.AnyThing; // 该堆的代表物
            if (thing == null) return;

            // 只处理“器官”
            if (thing.def.thingCategories == null ||
                !thing.def.thingCategories.Any(c => c.defName == "BodyPartsNatural"))
                return;
            // Log.Warning("Success");
            // 买/卖双方派系
            var traderFaction = TradeSession.trader?.Faction;
            var playerFaction = Faction.OfPlayer;

            // 买入价（玩家买）：买家=玩家，卖家=商人
            // float buyMul = OrganTradePriceHelper.FactionBasedFactor(
            //     thing, buyer: playerFaction, seller: traderFaction);

            // 卖出价（玩家卖）：买家=商人，卖家=玩家
            float sellMul = OrganTradePriceHelper.FactionBasedFactor(
                thing, buyer: traderFaction, seller: playerFaction);

            // 应用
            // if (buyMul != 1f) ___pricePlayerBuy *= buyMul;
            if (sellMul != 1f) ___pricePlayerSell *= sellMul;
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
            Log.Warning("Factor : " + factor);
            if (factor == 1f) return __result; // 无修正

            string line = "Organ_TradePriceFactor".Translate(factor.ToString("F2"), reason);
            return __result + "\n" + line + "\n";
        }
        
    }
[HarmonyPatch(typeof(TradeDeal), nameof(TradeDeal.TryExecute))]
    public static class Patch_TradeDeal_TryExecute
    {
        // 记录一次交易中“玩家卖出的器官”
        public class SoldOrgan
        {
            public Faction Origin;   // 器官来源派系（CompFactionTag）
            public Faction Buyer;    // 商人派系（买家）
            public int Count;        // 件数
            public ThingDef Def;     // 显示用
        }

        // 如果你的版本没有 public IEnumerable<Tradeable> AllTradeables，
        // 用这个 FieldRef 读私有字段 tradeables
        private static readonly AccessTools.FieldRef<TradeDeal, List<Tradeable>> _tradeablesRef =
            AccessTools.FieldRefAccess<TradeDeal, List<Tradeable>>("tradeables");
        [HarmonyPrefix]
        static void Prefix(TradeDeal __instance, out List<SoldOrgan> __state)
        {
            __state = new List<SoldOrgan>();

            // 礼物模式不处理（游戏自带礼物好感）
            if (TradeSession.giftMode) return;

            var buyer = TradeSession.trader?.Faction;
            if (buyer == null) return; // 无派系的商人（少数情况）→ 跳过好感逻辑

            // 取 tradeables 列表：优先 AllTradeables，没有就走私有字段
            IEnumerable<Tradeable> tradeables =
                (AccessTools.Property(typeof(TradeDeal), "AllTradeables") != null)
                    ? (IEnumerable<Tradeable>)AccessTools.PropertyGetter(typeof(TradeDeal), "AllTradeables").Invoke(__instance, null)
                    : _tradeablesRef(__instance);

            foreach (var tr in tradeables)
            {
                if (tr.ActionToDo != TradeAction.PlayerSells || tr.CountToTransfer <= 0) continue;

                // 玩家卖出的“样本物”：从 colony 侧取
                var sample = tr.thingsColony?.FirstOrDefault();
                if (sample == null) continue;

                // 仅限“器官”：
                // 1) 官方判别：IsNaturalOrgan
                // 2) 兜底：BodyParts 类目
                bool isOrgan = (sample.def.IsNaturalOrgan)
                               || (sample.def.thingCategories != null
                                   && sample.def.thingCategories.Contains(ThingCategoryDefOf.BodyParts));
                if (!isOrgan) continue;

                var comp = sample.TryGetComp<CompFactionTag>();
                var origin = comp?.FactionOwner;
                if (origin == null) continue;

                __state.Add(new SoldOrgan
                {
                    Origin = origin,
                    Buyer  = buyer,
                    Count  = tr.CountToTransfer,
                    Def    = sample.def
                });
            }
        }

        [HarmonyPostfix]
        static void Postfix(List<SoldOrgan> __state, ref bool __result, ref bool actuallyTraded)
        {
            // 只有“交易执行成功且确实有交易”才处理
            if (!__result || !actuallyTraded) return;
            if (TradeSession.giftMode) return;
            if (__state == null || __state.Count == 0) return;

            foreach (var rec in __state)
            {
                // 卖回“原派系” → 原派系对玩家扣好感
                if (rec.Buyer != null && rec.Origin == rec.Buyer && !rec.Origin.IsPlayer)
                {
                    int delta = -OrganTradeGoodwillSettings.SameFactionSellGoodwillPenalty * rec.Count;
                    rec.Origin.TryAffectGoodwillWith(
                        Faction.OfPlayer,
                        delta,
                        canSendMessage: true,
                        canSendHostilityLetter: true,
                        lookTarget: GlobalTargetInfo.Invalid);

                    if (OrganTradeGoodwillSettings.SendMessage)
                    {
                        Messages.Message(
                            $"你将 {rec.Count}× {rec.Def.label} 卖给了其原派系（{rec.Origin.Name}），对方愤怒（好感 {delta}）。",
                            MessageTypeDefOf.NegativeEvent);
                    }
                }

                // （可选拓展）
                // 卖给“原派系的敌对派系”→ 给买家少量好感/或无操作
                // else if (rec.Buyer != null && rec.Origin.HostileTo(rec.Buyer))
                // {
                //     rec.Buyer.TryAffectGoodwillWith(Faction.OfPlayer, +2 * rec.Count, true, false);
                // }
            }
        }
    }

    public static class OrganTradeGoodwillSettings
    {
        public static int SameFactionSellGoodwillPenalty = 5; // 每个器官 -5 好感（示例）
        public static bool SendMessage = true;
    }

}
