using RimWorld;
using UnityEngine;
using Verse;


namespace RationalOrganTrade
{
    public class RationalOrganTradeMod : Mod
    {
        public static ModSettings Settings;

        public RationalOrganTradeMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ModSettings>();
        }

        public override string SettingsCategory() => "RationalOrganTrade".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard list = new Listing_Standard();
            list.Begin(inRect);

            list.Label("RationalOrganTradeSettings".Translate());
            list.GapLine();

            list.Label("SameFactionMultiplier".Translate() + $": {Settings.SameFactionMul:F2}");
            Settings.SameFactionMul = list.Slider(Settings.SameFactionMul, 0f, 2f);
            list.Gap();

            list.Label("EnemyFactionMultiplier".Translate() + $": {Settings.EnemyFactionMul:F2}");
            Settings.EnemyFactionMul = list.Slider(Settings.EnemyFactionMul, 0f, 2f);
            list.Gap();

            list.Label("AllyFactionMultiplier".Translate() + $": {Settings.AllyFactionMul:F2}");
            Settings.AllyFactionMul = list.Slider(Settings.AllyFactionMul, 0f, 2f);
            list.Gap();

            list.Label("NeutralFactionMultiplier".Translate() + $": {Settings.NeutralMul:F2}");
            Settings.NeutralMul = list.Slider(Settings.NeutralMul, 0f, 2f);
            list.Gap();

            list.Label("SameFactionSellGoodwillPenalty".Translate() + $": {Settings.SameFactionSellGoodwillPenalty}");
            Settings.SameFactionSellGoodwillPenalty = (int)list.Slider(Settings.SameFactionSellGoodwillPenalty, 0, 25);
            list.Gap();

            list.Label("HostileFactionSellGoodwillBonus".Translate() + $": {Settings.HostileFactionSellGoodwillBonus}");
            Settings.HostileFactionSellGoodwillBonus = (int)list.Slider(Settings.HostileFactionSellGoodwillBonus, 0, 25);

            list.End();

            base.DoSettingsWindowContents(inRect);
        }
    }

    public class ModSettings : Verse.ModSettings
    {
        public float SameFactionMul = 0.65f;

        public float EnemyFactionMul = 1.35f;

        public float AllyFactionMul = 0.85f;

        public float NeutralMul = 1f;

        public int SameFactionSellGoodwillPenalty = 5;

        public int HostileFactionSellGoodwillBonus = 5;

        // public  int SameFactionSellGoodwillPenalty = 5; // 每个器官 -5 好感（示例）
        // public  int HostileFactionSellGoodwillBonus = 5; // 每个器官 +5 好感（示例）
        // public  bool SendMessage = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref SameFactionMul, "SameFactionMul", 0.65f);
            Scribe_Values.Look(ref EnemyFactionMul, "EnemyFactionMul", 1.35f);
            Scribe_Values.Look(ref AllyFactionMul, "AllyFactionMul", 0.85f);
            Scribe_Values.Look(ref NeutralMul, "NeutralMul", 1f);
            Scribe_Values.Look(ref SameFactionSellGoodwillPenalty, "SameFactionSellGoodwillPenalty", 5);
            Scribe_Values.Look(ref HostileFactionSellGoodwillBonus, "HostileFactionSellGoodwillBonus", 5);
            base.ExposeData();
        }
    }
}