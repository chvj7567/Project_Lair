using System;
using System.Collections.Generic;
using System.IO;
using Lair.Data;
using Lair.Meta;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 유물 — MetaProfile v8 (relics §3.2, §4, §12.6 "MetaProfile"): 마이그레이션 · CopyFrom · JSON · 헬퍼 · 클라우드 복원 재적용.
    public class RelicMetaProfileTests : ChapterStaticStateTestBase
    {
        private string _tempDir;

        [SetUp]
        public void 임시_세이브_폴더를_정한다()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "lair_relic_" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void 임시_세이브_폴더를_지운다()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        private static string HeroOf(int linear)
        {
            return "Knight";
        }

        private static void Add(MetaProfile p, string id, int stack)
        {
            p.Relics.Add(new RelicEntry { RelicId = id, Stack = stack });
        }

        //# 원시 Stack 조회 — 이행 전 레거시 값 검증용(없으면 0).
        private static int StackOf(MetaProfile p, string id)
        {
            if (p.Relics == null)
                return 0;
            RelicEntry entry = p.Relics.Find(e => e != null && e.RelicId == id);
            return entry != null ? entry.Stack : 0;
        }

        //# --- 기본값 / 헬퍼 ---

        [Test]
        public void 신규_프로필은_유물_없음_연패_0_배속_꺼짐_장착_없음_Version_15이다()
        {
            MetaProfile p = new MetaProfile();

            Assert.AreEqual(15, p.Version);
            Assert.IsNotNull(p.Relics);
            Assert.AreEqual(0, p.Relics.Count);
            Assert.AreEqual(0, p.EquippedRelics.Count);
            Assert.IsFalse(p.RelicReworkDone);
            Assert.IsFalse(p.RelicReworkNoticePending);
            Assert.AreEqual(0, p.RelicMissStreak);
            Assert.IsFalse(p.BattleSpeedOn);
        }

        [Test]
        public void AddRelic은_없으면_Stack_1로_추가하고_있으면_false를_돌려주며_행을_늘리지_않는다()
        {
            MetaProfile p = new MetaProfile();

            Assert.IsTrue(p.AddRelic("SoulPurse"));
            Assert.IsFalse(p.AddRelic("SoulPurse"));
            Assert.IsTrue(p.AddRelic("LordsTome"));
            Assert.AreEqual(2, p.Relics.Count);
            Assert.AreEqual(1, StackOf(p, "SoulPurse"));
            Assert.IsTrue(p.HasRelic("SoulPurse"));
            Assert.IsFalse(p.HasRelic("HeartOfStone"));
        }

        [Test]
        public void AddRelic은_null이나_빈_id를_무시한다()
        {
            MetaProfile p = new MetaProfile();

            Assert.IsFalse(p.AddRelic(null));
            Assert.IsFalse(p.AddRelic(string.Empty));
            Assert.AreEqual(0, p.Relics.Count);
        }

        [Test]
        public void AddRelic은_Relics가_null이면_리스트를_만들고_null_행을_건너뛴다()
        {
            MetaProfile p = new MetaProfile { Relics = null };
            Assert.IsTrue(p.AddRelic("SoulPurse"));

            MetaProfile withNull = new MetaProfile();
            withNull.Relics.Add(null);
            Assert.IsTrue(withNull.AddRelic("SoulPurse"));
            Assert.AreEqual(2, withNull.Relics.Count);
        }

        [Test]
        public void HasRelic은_없는_id_null_리스트_null_행에서_false이고_부수효과가_없다()
        {
            MetaProfile p = new MetaProfile();
            p.Relics.Add(null);

            Assert.IsFalse(p.HasRelic("SoulPurse"));
            Assert.IsFalse(p.HasRelic(null));
            Assert.AreEqual(1, p.Relics.Count, "조회는 리스트를 바꾸지 않는다");
            p.Relics = null;
            Assert.IsFalse(p.HasRelic("SoulPurse"));
        }

        //# --- 이행 (relic-rework §6.2) ---

        private static MetaProfile LegacyFullSet()
        {
            MetaProfile p = new MetaProfile();
            (string id, int stack)[] rows =
            {
                ("HeartOfStone", 5), ("RustyBlade", 5), ("SwiftBoots", 5), ("EmberBrand", 5), ("AmbushHorn", 3), ("SoulPurse", 5),
                ("LordsTome", 5), ("ConsolationFeather", 3), ("BrokenHourglass", 3), ("BreedingCharm", 3), ("ThunderShard", 3),
                ("CursedBanner", 3), ("HasteHourglass", 1), ("SpawnPrelude", 1), ("KingsCrownShard", 1), ("WrathSpirit", 1),
            };
            foreach ((string id, int stack) row in rows)
            {
                Add(p, row.id, row.stack);
            }
            return p;
        }

        [Test]
        public void 이행_구_풀셋_보유자는_조각_52를_받고_전설_2종과_희귀_2종이_4칸에_자동_장착된다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            GrowthDatabase growth = GrowthTestKit.Shipped();
            MetaProfile p = LegacyFullSet();

            bool converted = RelicRework.ConvertLegacy(p, db, growth);

            Assert.IsTrue(converted);
            Assert.AreEqual(52, p.GetCurrency(ECurrency.RelicShard), "일반 28 + 희귀 8x3");
            Assert.AreEqual(52, RelicRework.LastShardsGranted);
            Assert.AreEqual("KingsCrownShard", p.GetEquippedRelicAt(0));
            Assert.AreEqual("WrathSpirit", p.GetEquippedRelicAt(1));
            Assert.AreEqual("BrokenHourglass", p.GetEquippedRelicAt(2));
            Assert.AreEqual("BreedingCharm", p.GetEquippedRelicAt(3));
            Assert.AreEqual(4, p.EquippedRelics.Count);
            Assert.IsTrue(p.RelicReworkDone);
            Assert.IsTrue(p.RelicReworkNoticePending);
            foreach (RelicEntry entry in p.Relics)
            {
                Assert.AreEqual(1, entry.Stack, entry.RelicId);
            }
        }

        [Test]
        public void 이행은_재호출해도_이중_지급이_없고_데이터가_없으면_가드를_닫지_않고_재시도를_기다린다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            GrowthDatabase growth = GrowthTestKit.Shipped();
            MetaProfile p = LegacyFullSet();

            Assert.IsFalse(RelicRework.ConvertLegacy(p, null, growth), "유물 DB 미로드");
            Assert.IsFalse(RelicRework.ConvertLegacy(p, db, null), "조각 데이터 미로드");
            Assert.IsFalse(p.RelicReworkDone);
            Assert.AreEqual(0, p.EquippedRelics.Count);

            Assert.IsTrue(RelicRework.ConvertLegacy(p, db, growth));
            Assert.IsFalse(RelicRework.ConvertLegacy(p, db, growth));
            Assert.AreEqual(52, p.GetCurrency(ECurrency.RelicShard));
        }

        [Test]
        public void 이행_신규_프로필은_빈_이행이고_안내가_없으며_변조_Stack은_5로_클램프한다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            GrowthDatabase growth = GrowthTestKit.Shipped();
            MetaProfile fresh = new MetaProfile();
            MetaProfile tampered = new MetaProfile();
            Add(tampered, "HeartOfStone", 99);
            Add(tampered, "GhostRelic", 7);

            RelicRework.ConvertLegacy(fresh, db, growth);
            RelicRework.ConvertLegacy(tampered, db, growth);

            Assert.IsTrue(fresh.RelicReworkDone);
            Assert.IsFalse(fresh.RelicReworkNoticePending);
            Assert.AreEqual(4, tampered.GetCurrency(ECurrency.RelicShard), "(5-1) x 1");
            Assert.AreEqual("HeartOfStone", tampered.GetEquippedRelicAt(0));
            Assert.IsTrue(tampered.HasRelic("GhostRelic"), "알 수 없는 id 는 보존");
            Assert.AreEqual(-1, tampered.GetEquippedSlotOf("GhostRelic"), "장착 후보에서는 제외");
        }

        //# --- 장착 칸 정리 (relic-rework §6.1) ---

        [Test]
        public void 장착_정리는_빈_id_음수_칸_미보유_행과_중복_칸_중복_유물을_제거한다()
        {
            MetaProfile p = new MetaProfile();
            p.AddRelic("SoulPurse");
            p.AddRelic("LordsTome");
            p.EquippedRelics.Add(null);
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 0, RelicId = "" });
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = -1, RelicId = "SoulPurse" });
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 1, RelicId = "NotOwned" });
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 3, RelicId = "SoulPurse" });
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 3, RelicId = "LordsTome" });
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 2, RelicId = "SoulPurse" });

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(1, p.EquippedRelics.Count, "칸 3 은 먼저 나온 SoulPurse, 같은 유물은 낮은 칸 2 만 → 칸 3 이 지워져 SoulPurse@2 만 남음");
            Assert.AreEqual(2, p.GetEquippedSlotOf("SoulPurse"));
            Assert.AreEqual(-1, p.GetEquippedSlotOf("LordsTome"));
        }

        [Test]
        public void 장착_정리는_범위_밖_큰_칸_번호는_지우지_않는다()
        {
            MetaProfile p = new MetaProfile();
            p.AddRelic("SoulPurse");
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 9, RelicId = "SoulPurse" });

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(1, p.EquippedRelics.Count);
        }

        [Test]
        public void 이행_완료_프로필은_정리에서_Stack을_1로_강제한다()
        {
            MetaProfile p = new MetaProfile { RelicReworkDone = true };
            Add(p, "SoulPurse", 4);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(1, StackOf(p, "SoulPurse"));
        }

        //# --- v7 → v8 ---

        [Test]
        public void v7_JSON은_유물_필드가_없어도_로드되고_마이그레이션이_진행값을_보존한채_v8로_올린다()
        {
            MetaProfile p = JsonUtility.FromJson<MetaProfile>("{\"Version\":7,\"Souls\":5,\"ClearedStage\":3,\"SelectedStage\":2,\"SelectedDifficulty\":1}");

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(15, p.Version);
            Assert.AreEqual(5, p.Souls);
            Assert.AreEqual(3, p.ClearedStage);
            Assert.AreEqual(2, p.SelectedStage);
            Assert.AreEqual(1, p.SelectedDifficulty);
            Assert.AreEqual(0, p.Relics.Count);
            Assert.AreEqual(0, p.RelicMissStreak);
            Assert.IsFalse(p.BattleSpeedOn);
        }

        [Test]
        public void Store_Load는_v7_세이브를_v8로_올리고_더러운_유물_행을_정리한다()
        {
            Directory.CreateDirectory(_tempDir);
            string json = "{\"Version\":7,\"ClearedStage\":4,\"SelectedStage\":4,"
                + "\"Relics\":[{\"RelicId\":\"\",\"Stack\":2},{\"RelicId\":\"SwiftBoots\",\"Stack\":2},{\"RelicId\":\"SwiftBoots\",\"Stack\":4},{\"RelicId\":\"LordsTome\",\"Stack\":0}],"
                + "\"RelicMissStreak\":-2}";
            File.WriteAllText(Path.Combine(_tempDir, MetaProfileStore.FileName), json);

            MetaProfile loaded = new MetaProfileStore(_tempDir).Load();

            Assert.AreEqual(15, loaded.Version);
            Assert.AreEqual(1, loaded.Relics.Count);
            Assert.AreEqual(4, StackOf(loaded, "SwiftBoots"));
            Assert.AreEqual(0, loaded.RelicMissStreak);
            Assert.AreEqual(4, loaded.ClearedStage);
        }

        //# --- 챕터 DB 미로드 상태 ---

        [Test]
        public void 챕터_미로드_v8도_유물_정리는_수행하고_진행값은_자르지_않는다()
        {
            MetaProfile p = new MetaProfile { Version = 8, ClearedStage = 13, SelectedStage = 13, RelicMissStreak = -1 };
            Add(p, "", 3);
            Add(p, "SoulPurse", 2);

            MetaProfileMigration.Apply(p, (Func<int, string>)null);

            Assert.AreEqual(13, p.ClearedStage, "기본 MaxStage(10) 로 자르지 않는다");
            Assert.AreEqual(13, p.SelectedStage);
            Assert.AreEqual(1, p.Relics.Count);
            Assert.AreEqual(0, p.RelicMissStreak);
        }

        [Test]
        public void 챕터_미로드_v7은_v8로_올리되_범위_보정을_건너뛰고_유물을_정리한다()
        {
            MetaProfile p = new MetaProfile { Version = 7, ClearedStage = 13, SelectedStage = 13 };
            p.DifficultyClears.Add(new DifficultyClearEntry { Stage = 12, MaxDifficulty = 2 });
            Add(p, "HeartOfStone", 1);
            Add(p, "HeartOfStone", 3);

            MetaProfileMigration.Apply(p, (ChapterDatabase)null);

            Assert.AreEqual(15, p.Version);
            Assert.AreEqual(13, p.ClearedStage);
            Assert.AreEqual(2, p.GetMaxClearedDifficulty(12));
            Assert.AreEqual(3, StackOf(p, "HeartOfStone"));
            Assert.AreEqual(1, p.Relics.Count);
        }

        [Test]
        public void profile이_null이면_예외_없이_무시한다()
        {
            Assert.DoesNotThrow(() => MetaProfileMigration.Apply(null, (ChapterDatabase)null));
            Assert.DoesNotThrow(() => MetaProfileMigration.Apply(null, HeroOf));
        }

        //# --- 정리 규칙 (relics §4.1) ---

        [Test]
        public void 정리_null_행과_null_또는_빈_RelicId_행은_제거된다()
        {
            MetaProfile p = new MetaProfile();
            p.Relics.Add(null);
            Add(p, null, 2);
            Add(p, "", 2);
            Add(p, "SoulPurse", 1);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(1, p.Relics.Count);
            Assert.AreEqual("SoulPurse", p.Relics[0].RelicId);
        }

        [Test]
        public void 정리_Stack_0과_음수_행은_제거되고_1은_남는다()
        {
            MetaProfile p = new MetaProfile();
            Add(p, "A", 0);
            Add(p, "B", -5);
            Add(p, "C", 1);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(1, p.Relics.Count);
            Assert.AreEqual("C", p.Relics[0].RelicId);
        }

        [Test]
        public void 정리_같은_id_중복은_Stack_최댓값_한_행으로_병합된다()
        {
            MetaProfile p = new MetaProfile();
            Add(p, "SwiftBoots", 2);
            Add(p, "SwiftBoots", 4);
            Add(p, "SwiftBoots", 3);
            Add(p, "LordsTome", 5);
            Add(p, "LordsTome", 1);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(2, p.Relics.Count);
            Assert.AreEqual(4, StackOf(p, "SwiftBoots"));
            Assert.AreEqual(5, StackOf(p, "LordsTome"), "큰 값이 앞에 와도 최댓값");
        }

        [Test]
        public void 정리_병합_후에도_첫_등장_순서가_유지된다()
        {
            MetaProfile p = new MetaProfile();
            Add(p, "B", 1);
            Add(p, "A", 1);
            Add(p, "B", 2);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual("B", p.Relics[0].RelicId);
            Assert.AreEqual("A", p.Relics[1].RelicId);
        }

        [Test]
        public void 정리_Relics가_null이면_빈_리스트가_된다()
        {
            MetaProfile p = new MetaProfile { Relics = null };

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.IsNotNull(p.Relics);
            Assert.AreEqual(0, p.Relics.Count);
        }

        [Test]
        public void 정리_음수_연패는_0으로_보정되고_양수와_0은_보존된다()
        {
            MetaProfile negative = new MetaProfile { RelicMissStreak = -7 };
            MetaProfile positive = new MetaProfile { RelicMissStreak = 3 };
            MetaProfile zero = new MetaProfile { RelicMissStreak = 0 };

            MetaProfileMigration.Apply(negative, HeroOf);
            MetaProfileMigration.Apply(positive, HeroOf);
            MetaProfileMigration.Apply(zero, HeroOf);

            Assert.AreEqual(0, negative.RelicMissStreak);
            Assert.AreEqual(3, positive.RelicMissStreak);
            Assert.AreEqual(0, zero.RelicMissStreak);
        }

        [Test]
        public void 정리는_유물_id_존재와_maxStack_초과를_건드리지_않는다()
        {
            MetaProfile p = new MetaProfile();
            Add(p, "GhostRelic", 7);
            Add(p, "HeartOfStone", 99);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(7, StackOf(p, "GhostRelic"), "relics §3.6 — 되돌릴 때 복구");
            Assert.AreEqual(99, StackOf(p, "HeartOfStone"), "읽기 지점이 클램프한다");
        }

        [Test]
        public void 정리는_다른_필드를_건드리지_않는다()
        {
            MetaProfile p = new MetaProfile { Souls = 123, LordXp = 45, BattleSpeedOn = true, SelectedDifficulty = 2, ClearedStage = 6 };
            p.DifficultyClears.Add(new DifficultyClearEntry { Stage = 3, MaxDifficulty = 2 });
            Add(p, "A", 0);

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(123, p.Souls);
            Assert.AreEqual(45, p.LordXp);
            Assert.IsTrue(p.BattleSpeedOn);
            Assert.AreEqual(2, p.SelectedDifficulty);
            Assert.AreEqual(2, p.GetMaxClearedDifficulty(3));
        }

        [Test]
        public void 마이그레이션은_멱등이다()
        {
            MetaProfile p = new MetaProfile { Version = 7, RelicMissStreak = -1 };
            Add(p, "SwiftBoots", 2);
            Add(p, "SwiftBoots", 4);
            Add(p, "", 1);
            Add(p, "LordsTome", 0);

            MetaProfileMigration.Apply(p, HeroOf);
            string once = JsonUtility.ToJson(p);
            MetaProfileMigration.Apply(p, HeroOf);
            MetaProfileMigration.Apply(p, (Func<int, string>)null);

            Assert.AreEqual(once, JsonUtility.ToJson(p));
        }

        //# --- JSON 라운드트립 / Store ---

        [Test]
        public void JsonUtility_라운드트립은_유물_연패_배속을_모두_보존한다()
        {
            MetaProfile p = new MetaProfile { RelicMissStreak = 3, BattleSpeedOn = true };
            Add(p, "SoulPurse", 2);
            Add(p, "KingsCrownShard", 1);

            MetaProfile copy = JsonUtility.FromJson<MetaProfile>(JsonUtility.ToJson(p));

            Assert.AreEqual(15, copy.Version);
            Assert.AreEqual(2, copy.Relics.Count);
            Assert.AreEqual(2, StackOf(copy, "SoulPurse"));
            Assert.AreEqual(1, StackOf(copy, "KingsCrownShard"));
            Assert.AreEqual(3, copy.RelicMissStreak);
            Assert.IsTrue(copy.BattleSpeedOn);
        }

        [Test]
        public void Store_Save_Load_라운드트립은_챕터_미로드에서도_유물을_그대로_보존한다()
        {
            ChapterDatabase.Current = null;
            MetaProfileStore store = new MetaProfileStore(_tempDir);
            MetaProfile p = new MetaProfile { ClearedStage = 13, RelicMissStreak = 2, BattleSpeedOn = true };
            Add(p, "HeartOfStone", 99);
            Add(p, "GhostRelic", 4);
            store.Save(p);

            MetaProfile loaded = new MetaProfileStore(_tempDir).Load();

            Assert.AreEqual(15, loaded.Version);
            Assert.AreEqual(13, loaded.ClearedStage);
            Assert.AreEqual(99, StackOf(loaded, "HeartOfStone"), "저장은 비클램프");
            Assert.AreEqual(4, StackOf(loaded, "GhostRelic"));
            Assert.AreEqual(2, loaded.RelicMissStreak);
            Assert.IsTrue(loaded.BattleSpeedOn);
        }

        //# --- CopyFrom / 클라우드 복원 (relics §4.2) ---

        [Test]
        public void CopyFrom은_유물과_연패를_문서_기준으로_전체_대체한다()
        {
            MetaProfile src = new MetaProfile { RelicMissStreak = 4 };
            Add(src, "SoulPurse", 2);
            MetaProfile dst = new MetaProfile { RelicMissStreak = 1 };
            Add(dst, "LordsTome", 5);

            dst.CopyFrom(src);

            Assert.AreEqual(2, StackOf(dst, "SoulPurse"));
            Assert.AreEqual(0, StackOf(dst, "LordsTome"), "복원은 전체 대체");
            Assert.AreEqual(4, dst.RelicMissStreak);
        }

        [Test]
        public void CopyFrom은_BattleSpeedOn을_복사하지_않고_양방향_모두_로컬값을_유지한다()
        {
            MetaProfile offToOn = new MetaProfile { BattleSpeedOn = true };
            offToOn.CopyFrom(new MetaProfile { BattleSpeedOn = false });
            MetaProfile onToOff = new MetaProfile { BattleSpeedOn = false };
            onToOff.CopyFrom(new MetaProfile { BattleSpeedOn = true });

            Assert.IsTrue(offToOn.BattleSpeedOn);
            Assert.IsFalse(onToOff.BattleSpeedOn);
        }

        [Test]
        public void CopyFrom은_원본_Relics가_null이면_빈_리스트로_받는다()
        {
            MetaProfile src = new MetaProfile { Relics = null };
            MetaProfile dst = new MetaProfile();
            Add(dst, "SoulPurse", 1);

            Assert.DoesNotThrow(() => dst.CopyFrom(src));

            Assert.IsNotNull(dst.Relics);
            Assert.AreEqual(0, dst.Relics.Count);
        }

        [Test]
        public void CopyFrom은_other가_null이면_아무것도_바꾸지_않는다()
        {
            MetaProfile dst = new MetaProfile { RelicMissStreak = 3 };
            Add(dst, "SoulPurse", 1);

            dst.CopyFrom(null);

            Assert.AreEqual(1, StackOf(dst, "SoulPurse"));
            Assert.AreEqual(3, dst.RelicMissStreak);
        }

        [Test]
        public void v7_문서를_복원하면_유물이_비고_재적용으로_v8이_된다()
        {
            MetaProfile cloud = JsonUtility.FromJson<MetaProfile>("{\"Version\":7,\"ClearedStage\":5,\"SelectedStage\":5}");
            MetaProfile live = new MetaProfile { RelicMissStreak = 3, BattleSpeedOn = true };
            Add(live, "SoulPurse", 2);

            live.CopyFrom(cloud);
            MetaProfileMigration.Apply(live, HeroOf);

            Assert.AreEqual(15, live.Version);
            Assert.AreEqual(0, live.Relics.Count, "v7 문서에는 유물이 없다 — 문서 기준 전체 대체");
            Assert.AreEqual(0, live.RelicMissStreak);
            Assert.IsTrue(live.BattleSpeedOn, "배속은 로컬 유지");
        }

        [Test]
        public void 복원_후_재적용은_클라우드_문서의_더러운_유물_행을_정리한다()
        {
            MetaProfile cloud = new MetaProfile { Version = 8, RelicMissStreak = -4 };
            Add(cloud, "SwiftBoots", 1);
            Add(cloud, "SwiftBoots", 3);
            Add(cloud, "", 2);
            MetaProfile live = new MetaProfile();

            live.CopyFrom(cloud);
            MetaProfileMigration.Apply(live, HeroOf);

            Assert.AreEqual(1, live.Relics.Count);
            Assert.AreEqual(3, StackOf(live, "SwiftBoots"));
            Assert.AreEqual(0, live.RelicMissStreak);
        }

        [Test]
        public void CopyFrom은_장착과_이행_가드를_복사하고_NoticePending은_로컬값을_유지한다()
        {
            MetaProfile src = new MetaProfile { RelicReworkDone = true, RelicReworkNoticePending = false };
            src.AddRelic("SoulPurse");
            src.SetEquippedRelic(1, "SoulPurse");
            MetaProfile dst = new MetaProfile { RelicReworkNoticePending = true };

            dst.CopyFrom(src);
            src.EquippedRelics[0].Slot = 3;

            Assert.AreEqual(1, dst.GetEquippedSlotOf("SoulPurse"), "행은 새 인스턴스로 복사");
            Assert.IsTrue(dst.RelicReworkDone);
            Assert.IsTrue(dst.RelicReworkNoticePending, "로컬 전용이라 복사하지 않음");
        }

        [Test]
        public void CopyFrom은_원본_EquippedRelics가_null이면_빈_리스트로_받는다()
        {
            MetaProfile src = new MetaProfile { EquippedRelics = null };
            MetaProfile dst = new MetaProfile();
            dst.AddRelic("SoulPurse");
            dst.SetEquippedRelic(0, "SoulPurse");

            dst.CopyFrom(src);

            Assert.IsNotNull(dst.EquippedRelics);
            Assert.AreEqual(0, dst.EquippedRelics.Count);
        }

        [Test]
        public void 복원한_프로필로_보너스를_다시_집계하면_복원된_유물이_즉시_반영된다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            MetaProfile cloud = new MetaProfile();
            Add(cloud, "SoulPurse", 1);
            cloud.SetEquippedRelic(0, "SoulPurse");
            MetaProfile live = new MetaProfile();
            RelicBattleBonus before = RelicBattleBonus.From(live, db);

            live.CopyFrom(cloud);
            MetaProfileMigration.Apply(live, HeroOf);
            RelicBattleBonus after = RelicBattleBonus.From(live, db);

            Assert.AreEqual(100, before.ApplyReward(new SoulReward { Souls = 100 }, true).Souls);
            Assert.AreEqual(110, after.ApplyReward(new SoulReward { Souls = 100 }, true).Souls);
        }
    }
}
