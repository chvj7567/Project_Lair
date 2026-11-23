using Lair.Data;
using Lair.Meta;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 유물 전투 스냅샷 집계 (relics §6, relic-rework §2.2·§4·§11.1 "전투 집계") — 장착한 유물만, 고정값.
    public class RelicBattleBonusTests
    {
        private const float Tol = 1e-4f;
        private RelicDatabase _db;

        [SetUp]
        public void 출하_유물_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
        }

        //# 보유하고 앞 칸부터 장착 — 4칸을 넘는 id 는 보유만 되고 장착되지 않는다(읽는 쪽이 칸 밖을 무시).
        private static MetaProfile Own(params string[] relicIds)
        {
            MetaProfile profile = new MetaProfile();
            for (int i = 0; i < relicIds.Length; ++i)
            {
                profile.AddRelic(relicIds[i]);
                profile.SetEquippedRelic(i, relicIds[i]);
            }
            return profile;
        }

        private RelicBattleBonus Bonus(params string[] relicIds)
        {
            return RelicBattleBonus.From(Own(relicIds), _db);
        }

        //# --- 능력치 곱 (고정값) ---

        [Test]
        public void 능력치_유물은_고정값으로_자기_축에만_곱해진다()
        {
            RelicBattleBonus b = Bonus("HeartOfStone", "RustyBlade", "SwiftBoots");

            Assert.AreEqual(1.06f, b.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(1.05f, b.GetStatMul(EMonsterStatKind.Power), Tol);
            Assert.AreEqual(1.05f, b.GetStatMul(EMonsterStatKind.MoveSpeed), Tol);
            Assert.AreEqual(1f, b.GetStatMul(EMonsterStatKind.Cooldown), Tol);
            Assert.AreEqual(1f, b.GetStatMul(EMonsterStatKind.Range), Tol, "상점 축 — 유물 미사용");
            Assert.AreEqual(1f, b.GetStatMul(EMonsterStatKind.PoisonDamage), Tol, "상점 축 — 유물 미사용");
        }

        [Test]
        public void BrokenHourglass_Cooldown은_음수_amount라_배율이_1_미만이다()
        {
            Assert.AreEqual(0.95f, Bonus("BrokenHourglass").GetStatMul(EMonsterStatKind.Cooldown), Tol);
        }

        [Test]
        public void KingsCrownShard는_HP와_공격력을_같이_10퍼센트_올린다()
        {
            RelicBattleBonus b = Bonus("KingsCrownShard");

            Assert.AreEqual(1.10f, b.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(1.10f, b.GetStatMul(EMonsterStatKind.Power), Tol);
        }

        [Test]
        public void 같은_축_유물은_곱연산으로_누적된다()
        {
            RelicBattleBonus b = Bonus("HeartOfStone", "KingsCrownShard");

            Assert.AreEqual(1.06f * 1.10f, b.GetStatMul(EMonsterStatKind.Hp), Tol);
        }

        [Test]
        public void BreedingCharm_스포너_주기_배율은_0_93이고_SpawnPrelude는_4초다()
        {
            Assert.AreEqual(0.93f, Bonus("BreedingCharm").SpawnerPeriodMul, Tol);
            Assert.AreEqual(1f, Bonus("HeartOfStone").SpawnerPeriodMul, Tol);
            Assert.AreEqual(4f, Bonus("SpawnPrelude").SpawnPreludeAdvanceSec, Tol);
            Assert.AreEqual(0f, Bonus().SpawnPreludeAdvanceSec, Tol);
        }

        //# --- 장착 기준 ---

        [Test]
        public void 보유만_하고_장착하지_않은_유물은_효과가_없다()
        {
            MetaProfile profile = new MetaProfile();
            profile.AddRelic("KingsCrownShard");
            profile.AddRelic("SoulPurse");
            profile.AddRelic("HasteHourglass");

            RelicBattleBonus b = RelicBattleBonus.From(profile, _db);

            Assert.AreEqual(1f, b.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(0f, b.SoulBonus, Tol);
            Assert.IsFalse(b.HasBattleSpeed, "2배속도 장착해야 켜진다");
        }

        [Test]
        public void 장착_칸_번호가_칸_수_이상이면_무시한다()
        {
            MetaProfile profile = new MetaProfile();
            profile.AddRelic("KingsCrownShard");
            profile.SetEquippedRelic(4, "KingsCrownShard");

            Assert.AreEqual(1f, RelicBattleBonus.From(profile, _db).GetStatMul(EMonsterStatKind.Hp), Tol);
        }

        [Test]
        public void HasteHourglass는_장착했을_때만_배속_2를_켠다()
        {
            RelicBattleBonus on = Bonus("HasteHourglass");
            RelicBattleBonus off = Bonus("HeartOfStone");

            Assert.IsTrue(on.HasBattleSpeed);
            Assert.AreEqual(2f, on.BattleSpeedScale, Tol);
            Assert.IsFalse(off.HasBattleSpeed);
            Assert.AreEqual(0f, off.BattleSpeedScale);
        }

        //# --- 전투 효과 파라미터 ---

        [Test]
        public void EmberBrand_화상_비율은_고정_0_0005다()
        {
            Assert.AreEqual(0.0005f, Bonus("EmberBrand").HeroBurnRatioPerSec, 1e-7f);
            Assert.AreEqual(0f, Bonus().HeroBurnRatioPerSec);
        }

        [Test]
        public void ThunderShard는_10초마다_최대_HP의_0_6퍼센트다()
        {
            RelicBattleBonus b = Bonus("ThunderShard");

            Assert.AreEqual(1, b.Lightnings.Count);
            Assert.AreEqual(10f, b.Lightnings[0].IntervalSec, Tol);
            Assert.AreEqual(0.006f, b.Lightnings[0].HpRatio, 1e-6f);
        }

        [Test]
        public void CursedBanner_영웅_공격력_배율은_0_92다()
        {
            RelicBattleBonus none = Bonus();
            RelicBattleBonus b = Bonus("CursedBanner");

            Assert.IsFalse(none.HasHeroAttackDown);
            Assert.AreEqual(1f, none.HeroAttackFactor, Tol);
            Assert.IsTrue(b.HasHeroAttackDown);
            Assert.AreEqual(0.92f, b.HeroAttackFactor, Tol);
        }

        [Test]
        public void AmbushHorn은_개전_버프_15초_공격력_15퍼센트_스펙을_만든다()
        {
            RelicBattleBonus b = Bonus("AmbushHorn");

            Assert.AreEqual(1, b.OpeningBuffs.Count);
            Assert.AreEqual(15f, b.OpeningBuffs[0].DurationSec, Tol);
            Assert.AreEqual(EMonsterStatKind.Power, b.OpeningBuffs[0].Stat);
            Assert.AreEqual(0.15f, b.OpeningBuffs[0].Amount, Tol);
        }

        [Test]
        public void WrathSpirit은_공격력과_이동속도_두_스펙을_만든다()
        {
            RelicBattleBonus b = Bonus("WrathSpirit");

            Assert.AreEqual(2, b.LostHpEmpowers.Count);
            Assert.AreEqual(EMonsterStatKind.Power, b.LostHpEmpowers[0].Stat);
            Assert.AreEqual(EMonsterStatKind.MoveSpeed, b.LostHpEmpowers[1].Stat);
            Assert.AreEqual(0.10f, b.LostHpEmpowers[0].StepFraction, Tol);
            Assert.AreEqual(0.04f, b.LostHpEmpowers[0].AmountPerStep, Tol);
        }

        //# --- 보상 가산 ---

        [Test]
        public void 승리_소울은_SoulPurse로_10퍼센트_가산되고_XP는_그대로다()
        {
            RelicBattleBonus b = Bonus("SoulPurse");

            SoulReward reward = b.ApplyReward(new SoulReward { Souls = 100, Xp = 50 }, true);

            Assert.AreEqual(110, reward.Souls);
            Assert.AreEqual(50, reward.Xp);
        }

        [Test]
        public void 승리_XP는_LordsTome으로_가산되고_소울은_그대로다()
        {
            RelicBattleBonus b = Bonus("LordsTome");

            SoulReward reward = b.ApplyReward(new SoulReward { Souls = 100, Xp = 25 }, true);

            Assert.AreEqual(100, reward.Souls);
            Assert.AreEqual(27, reward.Xp, "25 x 1.10 = 27.5 → 내림");
        }

        [Test]
        public void 패배_소울은_SoulBonus와_LoseSoulBonus를_합산해_한번만_내림한다()
        {
            RelicBattleBonus b = Bonus("SoulPurse", "ConsolationFeather");

            SoulReward reward = b.ApplyReward(new SoulReward { Souls = 10, Xp = 0 }, false);

            Assert.AreEqual(16, reward.Souls, "10 x (1 + 0.10 + 0.50) = 16");
        }

        [Test]
        public void ConsolationFeather는_패배에서만_소울에_작용하고_XP에는_작용하지_않는다()
        {
            RelicBattleBonus b = Bonus("ConsolationFeather");

            SoulReward lose = b.ApplyReward(new SoulReward { Souls = 200, Xp = 40 }, false);
            SoulReward win = b.ApplyReward(new SoulReward { Souls = 200, Xp = 40 }, true);

            Assert.AreEqual(300, lose.Souls, "200 x (1+0.50)");
            Assert.AreEqual(40, lose.Xp);
            Assert.AreEqual(200, win.Souls);
            Assert.AreEqual(40, win.Xp);
        }

        [Test]
        public void 보상이_0이거나_유물이_없으면_값이_변하지_않는다()
        {
            SoulReward zero = Bonus("SoulPurse").ApplyReward(new SoulReward(), true);
            SoulReward none = RelicBattleBonus.None.ApplyReward(new SoulReward { Souls = 77, Xp = 33 }, false);

            Assert.AreEqual(0, zero.Souls);
            Assert.AreEqual(0, zero.Xp);
            Assert.AreEqual(77, none.Souls);
            Assert.AreEqual(33, none.Xp);
        }

        [Test]
        public void 전투_시작_스냅샷은_이후_드랍을_반영하지_않는다()
        {
            MetaProfile profile = Own("SoulPurse");
            RelicBattleBonus snapshot = RelicBattleBonus.From(profile, _db);

            profile.AddRelic("LordsTome");
            profile.SetEquippedRelic(1, "LordsTome");
            SoulReward stale = snapshot.ApplyReward(new SoulReward { Souls = 100, Xp = 50 }, true);
            SoulReward fresh = RelicBattleBonus.From(profile, _db).ApplyReward(new SoulReward { Souls = 100, Xp = 50 }, true);

            Assert.AreEqual(110, stale.Souls);
            Assert.AreEqual(50, stale.Xp, "이번 판 변화는 이번 판 보상에 미반영");
            Assert.AreEqual(55, fresh.Xp, "다음 전투(Retry)는 새로 집계");
        }

        //# --- 데일리 ---

        [Test]
        public void 데일리는_장착_유물_중_보상과_배속만_유지하고_오늘의_유물_2개를_더한다()
        {
            MetaProfile profile = Own("KingsCrownShard", "SoulPurse", "HasteHourglass", "AmbushHorn");

            RelicBattleBonus b = RelicBattleBonus.FromDaily(profile, _db, "RustyBlade", "ThunderShard");

            Assert.AreEqual(1f, b.GetStatMul(EMonsterStatKind.Hp), Tol, "개인 유물의 능력치는 제외");
            Assert.AreEqual(1.05f, b.GetStatMul(EMonsterStatKind.Power), Tol, "오늘의 유물 RustyBlade 만");
            Assert.AreEqual(0.10f, b.SoulBonus, Tol);
            Assert.IsTrue(b.HasBattleSpeed);
            Assert.AreEqual(0, b.OpeningBuffs.Count, "개인 개전 버프는 데일리에서 비적용");
            Assert.AreEqual(1, b.Lightnings.Count);
        }

        [Test]
        public void 오늘의_유물이_신규_효과면_데일리에서도_적용된다()
        {
            RelicBattleBonus b = RelicBattleBonus.FromDaily(new MetaProfile(), _db, "AmbushHorn", "WrathSpirit");

            Assert.AreEqual(1, b.OpeningBuffs.Count);
            Assert.AreEqual(2, b.LostHpEmpowers.Count);
        }

        //# --- 읽기 방어 ---

        [Test]
        public void DB에_없는_id는_무시하고_프로필을_수정하지_않는다()
        {
            MetaProfile profile = Own("GhostRelic", "SoulPurse");

            RelicBattleBonus b = RelicBattleBonus.From(profile, _db);

            Assert.AreEqual(110, b.ApplyReward(new SoulReward { Souls = 100 }, true).Souls);
            Assert.AreEqual(2, profile.Relics.Count);
            Assert.AreEqual(2, profile.EquippedRelics.Count);
        }

        [Test]
        public void null_프로필_DB_Relics는_빈_보너스를_돌려준다()
        {
            MetaProfile nullList = new MetaProfile { Relics = null, EquippedRelics = null };

            RelicBattleBonus a = RelicBattleBonus.From(null, _db);
            RelicBattleBonus b = RelicBattleBonus.From(new MetaProfile(), null);
            RelicBattleBonus c = RelicBattleBonus.From(nullList, _db);

            foreach (RelicBattleBonus bonus in new[] { a, b, c })
            {
                Assert.AreEqual(1f, bonus.GetStatMul(EMonsterStatKind.Hp));
                Assert.AreEqual(1f, bonus.SpawnerPeriodMul);
                Assert.AreEqual(1f, bonus.HeroAttackFactor);
                Assert.IsFalse(bonus.HasBattleSpeed);
                Assert.AreEqual(0, bonus.OpeningBuffs.Count);
            }
        }

        [Test]
        public void None은_모든_효과가_중립이다()
        {
            RelicBattleBonus none = RelicBattleBonus.None;

            Assert.AreEqual(1f, none.GetStatMul(EMonsterStatKind.Power));
            Assert.AreEqual(1f, none.SpawnerPeriodMul);
            Assert.AreEqual(0f, none.SoulBonus);
            Assert.AreEqual(0f, none.XpBonus);
            Assert.AreEqual(0f, none.LoseSoulBonus);
            Assert.AreEqual(0, none.Lightnings.Count);
            Assert.AreEqual(0, none.OpeningBuffs.Count);
            Assert.AreEqual(0, none.LostHpEmpowers.Count);
        }

        //# --- 하한 가드 (수치를 비틀어 도달시킨다) ---

        [Test]
        public void 능력치_곱은_0_5_미만으로_내려가지_않는다()
        {
            RelicDataSet set = RelicDataSet.Shipped();
            set.Param("RustyBlade", 1, "amount").value = -0.9f;
            RelicDatabase harsh = set.Build();

            RelicBattleBonus b = RelicBattleBonus.From(Own("RustyBlade"), harsh);

            Assert.AreEqual(RelicBattleBonus.MulFloor, b.GetStatMul(EMonsterStatKind.Power), Tol);
        }

        [Test]
        public void 스포너_주기_배율도_0_5_미만으로_내려가지_않는다()
        {
            RelicDataSet set = RelicDataSet.Shipped();
            set.Param("BreedingCharm", 1, "amount").value = -0.9f;
            RelicDatabase harsh = set.Build();

            RelicBattleBonus b = RelicBattleBonus.From(Own("BreedingCharm"), harsh);

            Assert.AreEqual(0.5f, b.SpawnerPeriodMul, Tol);
        }

        [Test]
        public void 영웅_공격력_배율은_0_1_미만으로_내려가지_않는다()
        {
            RelicDataSet set = RelicDataSet.Shipped();
            set.Param("CursedBanner", 1, "amount").value = 0.95f;
            RelicDatabase harsh = set.Build();

            RelicBattleBonus b = RelicBattleBonus.From(Own("CursedBanner"), harsh);

            Assert.IsTrue(b.HasHeroAttackDown);
            Assert.AreEqual(RelicBattleBonus.AttackFactorFloor, b.HeroAttackFactor, Tol);
        }

        //# --- 빌드 압력 회귀 고정 (기획서 §3.1 빌드 A: 공격 극대 4칸) ---

        [Test]
        public void 빌드_A_공격_극대_4칸의_집계값이_기획서와_같다()
        {
            RelicBattleBonus b = Bonus("KingsCrownShard", "WrathSpirit", "RustyBlade", "BrokenHourglass");

            Assert.AreEqual(1.10f * 1.05f, b.GetStatMul(EMonsterStatKind.Power), Tol);
            Assert.AreEqual(1.10f, b.GetStatMul(EMonsterStatKind.Hp), Tol);
            Assert.AreEqual(0.95f, b.GetStatMul(EMonsterStatKind.Cooldown), Tol);
            Assert.AreEqual(2, b.LostHpEmpowers.Count);
        }
    }
}
