using Lair.Data;
using Lair.Meta;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 전투 중 변하는 유물 배율(relic-rework §4, §11.1 "오버레이") — 개전 버프(시한)·잃은 HP 비례 강화(상시). 순수 POCO 라 시간·HP 를 직접 밀어 넣어 검증한다.
    public class RelicBattleOverlayTests
    {
        private const float Tol = 1e-4f;
        private RelicDatabase _db;

        [SetUp]
        public void 출하_유물_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
        }

        private RelicBattleOverlay Overlay(params string[] relicIds)
        {
            MetaProfile profile = new MetaProfile();
            for (int i = 0; i < relicIds.Length; ++i)
            {
                profile.AddRelic(relicIds[i]);
                profile.SetEquippedRelic(i, relicIds[i]);
            }
            return new RelicBattleOverlay(RelicBattleBonus.From(profile, _db));
        }

        //# --- OpeningBuff ---

        [Test]
        public void 개전_버프는_전투_시작_직후부터_공격력_1_15배이고_이동속도는_그대로다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn");

            Assert.IsTrue(overlay.HasEffects);
            Assert.AreEqual(1.15f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 개전_버프는_15초_직전까지_유지되고_15초에_소멸한다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn");

            overlay.Tick(14.5f);
            Assert.AreEqual(1.15f, overlay.PowerMul, Tol, "14.5초 시점");
            overlay.Tick(0.25f);
            Assert.AreEqual(1.15f, overlay.PowerMul, Tol, "14.75초 시점");
            overlay.Tick(0.25f);
            Assert.AreEqual(1f, overlay.PowerMul, Tol, "정확히 15초");
        }

        [Test]
        public void 개전_버프는_한_번에_큰_dt가_와도_소멸하고_음수로_내려가지_않는다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn");

            overlay.Tick(100f);
            overlay.Tick(100f);

            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 정지_중_dt가_0이거나_음수면_타이머가_경과하지_않는다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn");
            overlay.Tick(14.5f);

            for (int i = 0; i < 100; ++i)
            {
                overlay.Tick(0f);
            }
            overlay.Tick(-50f);

            Assert.AreEqual(1.15f, overlay.PowerMul, Tol, "남은 0.5초가 그대로");
            overlay.Tick(0.5f);
            Assert.AreEqual(1f, overlay.PowerMul, Tol);
        }

        [Test]
        public void 개전_버프는_소멸_뒤_재발동하지_않는다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn");
            overlay.Tick(15f);

            overlay.SetHeroHp(10, 100);
            overlay.Tick(1f);
            overlay.SetHeroHp(100, 100);

            Assert.AreEqual(1f, overlay.PowerMul, Tol);
        }

        [Test]
        public void 배속_2에서는_실시간_7_5초에_끝난다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn");

            overlay.Tick(7.5f * 2f - 0.5f);
            Assert.AreEqual(1.15f, overlay.PowerMul, Tol);
            overlay.Tick(0.5f);

            Assert.AreEqual(1f, overlay.PowerMul, Tol, "게임 시간 기준 15초");
        }

        [Test]
        public void 개전_버프의_Tick은_HP_단계_배율을_건드리지_않는다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn", "WrathSpirit");
            overlay.SetHeroHp(0, 100);

            overlay.Tick(15f);

            Assert.AreEqual(1.4f, overlay.PowerMul, Tol);
            Assert.AreEqual(1.4f, overlay.SpeedMul, Tol);
        }

        //# --- LostHpEmpower ---

        [Test]
        public void StepsOf_경계값은_기획서_표와_같다()
        {
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(100, 100, 0.10f));
            Assert.AreEqual(1, RelicBattleOverlay.StepsOf(90, 100, 0.10f), "float 경계 오차 없이 90/100 → 1");
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(91, 100, 0.10f));
            Assert.AreEqual(4, RelicBattleOverlay.StepsOf(51, 100, 0.10f));
            Assert.AreEqual(5, RelicBattleOverlay.StepsOf(50, 100, 0.10f));
            Assert.AreEqual(9, RelicBattleOverlay.StepsOf(1, 100, 0.10f));
            Assert.AreEqual(10, RelicBattleOverlay.StepsOf(0, 100, 0.10f));
        }

        [Test]
        public void StepsOf는_0에서_10으로_클램프한다()
        {
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(150, 100, 0.10f), "현재 HP 가 최대보다 큼");
            Assert.AreEqual(10, RelicBattleOverlay.StepsOf(-30, 100, 0.10f), "현재 HP 음수");
        }

        [Test]
        public void StepsOf는_최대_HP_0_이하와_잘못된_단계_비율을_0으로_가드한다()
        {
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(0, 0, 0.10f));
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(10, -5, 0.10f));
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(0, 100, 0f));
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(0, 100, -0.1f));
        }

        [Test]
        public void StepsOf는_단계_비율의_역수만큼_총_단계를_가진다()
        {
            Assert.AreEqual(4, RelicBattleOverlay.StepsOf(0, 100, 0.25f));
            Assert.AreEqual(1, RelicBattleOverlay.StepsOf(75, 100, 0.25f));
            Assert.AreEqual(2, RelicBattleOverlay.StepsOf(0, 100, 0.5f));
        }

        [Test]
        public void StepsOf는_큰_HP에서도_정수_연산으로_경계가_정확하다()
        {
            Assert.AreEqual(1, RelicBattleOverlay.StepsOf(900_000_000, 1_000_000_000, 0.10f));
            Assert.AreEqual(0, RelicBattleOverlay.StepsOf(900_000_001, 1_000_000_000, 0.10f));
            Assert.AreEqual(10, RelicBattleOverlay.StepsOf(0, int.MaxValue, 0.10f));
        }

        [Test]
        public void 잃은_HP_강화는_HP_100퍼센트에서_1배이고_0퍼센트에서_공격력_이동속도_모두_1_4배다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");

            overlay.SetHeroHp(100, 100);
            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);

            overlay.SetHeroHp(0, 100);
            Assert.AreEqual(1.4f, overlay.PowerMul, Tol);
            Assert.AreEqual(1.4f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 잃은_HP_강화는_중간_단계마다_4퍼센트씩_오른다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");

            overlay.SetHeroHp(90, 100);
            Assert.AreEqual(1.04f, overlay.PowerMul, Tol);
            overlay.SetHeroHp(50, 100);
            Assert.AreEqual(1.20f, overlay.PowerMul, Tol);
            overlay.SetHeroHp(1, 100);
            Assert.AreEqual(1.36f, overlay.PowerMul, Tol, "실전 최고 단계 9 = +36%");
        }

        [Test]
        public void 영웅이_회복하면_단계가_양방향으로_내려간다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");
            overlay.SetHeroHp(30, 100);
            Assert.AreEqual(1.28f, overlay.PowerMul, Tol);

            overlay.SetHeroHp(80, 100);

            Assert.AreEqual(1.08f, overlay.PowerMul, Tol);
            Assert.AreEqual(1.08f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 최대_HP가_바뀌면_같은_정수식으로_재계산한다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");
            overlay.SetHeroHp(50, 100);
            Assert.AreEqual(1.20f, overlay.PowerMul, Tol);

            overlay.SetHeroHp(50, 200);

            Assert.AreEqual(1.28f, overlay.PowerMul, Tol, "(200-50) x 10 / 200 = 7");
        }

        [Test]
        public void 최대_HP_0이면_예외_없이_1배로_가드한다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");
            overlay.SetHeroHp(0, 100);

            Assert.DoesNotThrow(() => overlay.SetHeroHp(0, 0));

            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void SetHeroHp_호출_전에는_잃은_HP_강화가_적용되지_않는다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");

            Assert.IsTrue(overlay.HasEffects);
            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 잃은_HP_강화는_시간이_흘러도_HP가_그대로면_상시_유지된다()
        {
            RelicBattleOverlay overlay = Overlay("WrathSpirit");
            overlay.SetHeroHp(0, 100);

            overlay.Tick(1000f);

            Assert.AreEqual(1.4f, overlay.PowerMul, Tol);
        }

        //# --- 합성 · 효과 없음 ---

        [Test]
        public void 개전_버프와_잃은_HP_강화는_곱연산으로_합쳐지고_개전_소멸_뒤에는_HP_강화만_남는다()
        {
            RelicBattleOverlay overlay = Overlay("AmbushHorn", "WrathSpirit");
            overlay.SetHeroHp(0, 100);

            Assert.AreEqual(1.15f * 1.4f, overlay.PowerMul, Tol);
            Assert.AreEqual(1.4f, overlay.SpeedMul, Tol, "개전 버프는 공격력 전용");

            overlay.Tick(15f);

            Assert.AreEqual(1.4f, overlay.PowerMul, Tol);
        }

        [Test]
        public void 장착하지_않은_유물은_오버레이_효과가_없다()
        {
            MetaProfile profile = new MetaProfile();
            profile.AddRelic("AmbushHorn");
            profile.AddRelic("WrathSpirit");

            RelicBattleOverlay overlay = new RelicBattleOverlay(RelicBattleBonus.From(profile, _db));
            overlay.SetHeroHp(0, 100);
            overlay.Tick(1f);

            Assert.IsFalse(overlay.HasEffects);
            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 효과_없는_유물만_장착하면_HasEffects가_false이고_Tick_SetHeroHp가_무동작이다()
        {
            RelicBattleOverlay overlay = Overlay("HeartOfStone", "SoulPurse");

            overlay.Tick(5f);
            overlay.SetHeroHp(0, 100);

            Assert.IsFalse(overlay.HasEffects);
            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void bonus가_null이어도_중립_오버레이다()
        {
            RelicBattleOverlay overlay = new RelicBattleOverlay(null);

            Assert.DoesNotThrow(() =>
            {
                overlay.Tick(1f);
                overlay.SetHeroHp(0, 100);
            });
            Assert.IsFalse(overlay.HasEffects);
            Assert.AreEqual(1f, overlay.PowerMul, Tol);
            Assert.AreEqual(1f, overlay.SpeedMul, Tol);
        }

        [Test]
        public void 데일리의_오늘의_유물로도_오버레이가_만들어지고_개인_장착_신규_효과는_빠진다()
        {
            MetaProfile profile = new MetaProfile();
            profile.AddRelic("WrathSpirit");
            profile.SetEquippedRelic(0, "WrathSpirit");

            RelicBattleOverlay personalOnly = new RelicBattleOverlay(RelicBattleBonus.FromDaily(profile, _db, null, null));
            RelicBattleOverlay today = new RelicBattleOverlay(RelicBattleBonus.FromDaily(profile, _db, "AmbushHorn", "WrathSpirit"));
            today.SetHeroHp(0, 100);

            Assert.IsFalse(personalOnly.HasEffects, "개인 WrathSpirit 은 데일리에서 비적용(E-9)");
            Assert.AreEqual(1.15f * 1.4f, today.PowerMul, Tol);
            Assert.AreEqual(1.4f, today.SpeedMul, Tol);
        }
    }

    //# FromDaily · From 의 장착 기준 집계 빈틈 — 기본 케이스는 RelicBattleBonusTests.
    public class RelicBattleBonusEquipEdgeTests
    {
        private const float Tol = 1e-4f;
        private RelicDatabase _db;

        [SetUp]
        public void 출하_유물_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
        }

        [Test]
        public void 해제한_유물은_다음_집계에서_효과가_사라진다()
        {
            MetaProfile p = new MetaProfile();
            p.AddRelic("HeartOfStone");
            p.SetEquippedRelic(0, "HeartOfStone");
            float equipped = RelicBattleBonus.From(p, _db).GetStatMul(EMonsterStatKind.Hp);

            RelicEquipment.Unequip(p, _db, "HeartOfStone");
            float unequipped = RelicBattleBonus.From(p, _db).GetStatMul(EMonsterStatKind.Hp);

            Assert.AreEqual(1.06f, equipped, Tol);
            Assert.AreEqual(1f, unequipped, Tol);
        }

        [Test]
        public void 보유하지_않은_유물의_장착_행은_집계되지_않는다()
        {
            MetaProfile p = new MetaProfile();
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 0, RelicId = "KingsCrownShard" });

            RelicBattleBonus bonus = RelicBattleBonus.From(p, _db);

            Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Power), Tol);
        }

        [Test]
        public void 교체하면_교체된_유물의_효과는_빠지고_새_유물의_효과가_들어온다()
        {
            MetaProfile p = new MetaProfile();
            p.AddRelic("HeartOfStone");
            p.AddRelic("RustyBlade");
            p.SetEquippedRelic(0, "HeartOfStone");

            RelicEquipment.Equip(p, _db, "RustyBlade", 0);
            RelicBattleBonus bonus = RelicBattleBonus.From(p, _db);

            Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(1.05f, bonus.GetStatMul(EMonsterStatKind.Power), Tol);
        }

        [Test]
        public void 소울_XP_패배_보상_유물_세_종과_배속을_4칸에_모두_장착하면_각각_적용된다()
        {
            MetaProfile p = new MetaProfile();
            string[] ids = { "SoulPurse", "LordsTome", "ConsolationFeather", "HasteHourglass" };
            for (int i = 0; i < ids.Length; ++i)
            {
                p.AddRelic(ids[i]);
                p.SetEquippedRelic(i, ids[i]);
            }

            RelicBattleBonus bonus = RelicBattleBonus.From(p, _db);

            Assert.AreEqual(0.10f, bonus.SoulBonus, Tol);
            Assert.AreEqual(0.10f, bonus.XpBonus, Tol);
            Assert.AreEqual(0.50f, bonus.LoseSoulBonus, Tol);
            Assert.IsTrue(bonus.HasBattleSpeed);
            Assert.AreEqual(2f, bonus.BattleSpeedScale, Tol);
        }

        [Test]
        public void FromDaily는_미장착_보유_유물의_보상_효과를_적용하지_않는다()
        {
            MetaProfile p = new MetaProfile();
            p.AddRelic("SoulPurse");
            p.AddRelic("HasteHourglass");

            RelicBattleBonus bonus = RelicBattleBonus.FromDaily(p, _db, null, null);

            Assert.AreEqual(0f, bonus.SoulBonus, Tol);
            Assert.IsFalse(bonus.HasBattleSpeed);
        }

        [Test]
        public void FromDaily는_null_또는_알_수_없는_오늘의_유물_id를_무시한다()
        {
            MetaProfile p = new MetaProfile();

            RelicBattleBonus bonus = null;
            Assert.DoesNotThrow(() => bonus = RelicBattleBonus.FromDaily(p, _db, "GhostRelic", null));

            Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(0, bonus.OpeningBuffs.Count);
        }

        [Test]
        public void FromDaily는_오늘의_유물_두_개의_능력치를_곱연산으로_합친다()
        {
            MetaProfile p = new MetaProfile();

            RelicBattleBonus bonus = RelicBattleBonus.FromDaily(p, _db, "HeartOfStone", "KingsCrownShard");

            Assert.AreEqual(1.06f * 1.10f, bonus.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(1.10f, bonus.GetStatMul(EMonsterStatKind.Power), Tol);
        }

        [Test]
        public void FromDaily는_프로필이_null이어도_오늘의_유물만_적용한다()
        {
            RelicBattleBonus bonus = RelicBattleBonus.FromDaily(null, _db, "RustyBlade", null);

            Assert.AreEqual(1.05f, bonus.GetStatMul(EMonsterStatKind.Power), Tol);
        }

        [Test]
        public void FromDaily는_DB가_null이면_빈_보너스다()
        {
            RelicBattleBonus bonus = RelicBattleBonus.FromDaily(new MetaProfile(), null, "RustyBlade", "HeartOfStone");

            Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Power), Tol);
            Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Hp), Tol);
        }
    }
}
