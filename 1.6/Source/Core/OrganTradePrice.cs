using System.Configuration;
using RimWorld;
using Verse;


namespace RationalOrganTrade
{
    public static class OrganTradePriceHelper
    {
        public static ModSettings Settings => RationalOrganTradeMod.Settings;
        public static float SameFactionMul = Settings.SameFactionMul;   // 卖回器官给其“原派系”：降价系数（示例 0.75）
        public static float EnemyFactionMul = Settings.EnemyFactionMul;  // 卖给“原派系的敌对派系”：涨价系数（示例 1.35）
        public static float AllyFactionMul = Settings.AllyFactionMul;    // 卖给“原派系的盟友”：略降（示例 0.9）
        public static float NeutralMul = Settings.NeutralMul;        // 其他情况

        public static float FactionBasedFactor(Thing thing, Faction buyer, Faction seller)
        {
            if (thing == null)
            {
                // Log.Error("OrganTradePriceHelper.FactionBasedFactor: thing is null");
                return 1f;
            }
            if (thing.def.thingCategories == null ||
                !thing.def.thingCategories.Any(c => c.defName == "BodyPartsNatural"))
            {
                // Log.Error($"OrganTradePriceHelper.FactionBasedFactor: {thing.LabelCap} is not a natural body part");
                return 1f;
            }

            var comp = thing.TryGetComp<CompFactionTag>();
            var origin = comp?.FactionOwner;
            // Log.Message($"OrganTradePriceHelper.FactionBasedFactor: thing={thing.LabelCap} origin={origin?.Name}, buyer={buyer?.Name}, seller={seller?.Name}");
            if (origin == null || buyer == null) return 1f;

            if (origin == buyer) return SameFactionMul;

            var rel = origin.RelationKindWith(buyer);
            switch (rel)
            {
                case FactionRelationKind.Hostile:
                    return EnemyFactionMul;
                case FactionRelationKind.Ally:
                    return AllyFactionMul;
                default:
                    return NeutralMul;
            }
        }
        public static string ReasonText(Thing thing, Faction buyer)
        {
            var comp = thing.TryGetComp<CompFactionTag>();
            var origin = comp?.FactionOwner;
            if (origin == null || buyer == null) return "无派系修正";
            if (origin == buyer) return $"卖回原派系（{buyer.Name}）";
            var rel = origin.RelationKindWith(buyer);
            if (rel == FactionRelationKind.Hostile) return $"敌对派系（{origin.Name} ↔ {buyer.Name}）";
            if (rel == FactionRelationKind.Ally) return $"盟友派系（{origin.Name} ↔ {buyer.Name}）";
            return "中立/其他关系";
        }
    }
}