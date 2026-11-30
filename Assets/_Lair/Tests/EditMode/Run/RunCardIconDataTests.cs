using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 런 카드 아이콘 27장·데이터·VM (run-card-icons §9.2 IC1·IC3·IC4·IC5). 기대값은 기획서 §2·§3.1 표를 손으로 옮긴 것이다.
    public class RunCardIconDataTests
    {
        private const string ArtDir = "Assets/_Lair/Art/Sprites/RunCardIconUI/";

        //# §2 표의 # 순서 = ERunCardIcon 정수값 = 팝업 _cardIcons 인덱스.
        private static readonly string[] AllCardIds =
        {
            "Boost_Hp", "Boost_Power", "Boost_Period", "Boost_WispCluster", "Boost_WraithShell", "Boost_ReaperSwing", "Boost_HexReach",
            "Boost_PlagueVenom", "Boost_PhantomStep", "Evolve_WispShot", "Evolve_WispBlaze", "Evolve_WraithSplit", "Evolve_WraithGiant",
            "Evolve_ReaperThrow", "Evolve_ReaperFrenzy", "Evolve_HexSnipe", "Evolve_HexBrawler", "Evolve_PlagueSpit", "Evolve_PlagueBloat",
            "Evolve_PhantomLegion", "Evolve_PhantomStalker", "Combo_WallCurse", "Combo_DeathMarch", "Combo_CursedBlade",
            "Combo_RottenLight", "Combo_FoxFire", "Combo_Epidemic",
        };

        private static readonly Dictionary<string, ERunCardSymbol> FillerSymbols = new Dictionary<string, ERunCardSymbol>
        {
            { "Filler_Hp", ERunCardSymbol.Shield }, { "Filler_Power", ERunCardSymbol.Swords }, { "Filler_Coin", ERunCardSymbol.Coin },
        };

        //# §3.1 — 출하 Race_Run 6종.
        private static readonly Dictionary<ERace, string> BgHex = new Dictionary<ERace, string>
        {
            { ERace.Ignis, "#C2551F" }, { ERace.Lemur, "#2F7D8C" }, { ERace.Nox, "#6D4A9E" },
            { ERace.Hexia, "#9C3F74" }, { ERace.Miar, "#4D7D2C" }, { ERace.Phantas, "#9A8A35" },
        };

        //# §2 "바탕 종족" 순서 — 첫째 = 왼쪽 위 색·왼쪽 아래 얼굴.
        private static readonly Dictionary<string, ERace[]> ComboRaces = new Dictionary<string, ERace[]>
        {
            { "Combo_WallCurse", new[] { ERace.Lemur, ERace.Hexia } },
            { "Combo_DeathMarch", new[] { ERace.Lemur, ERace.Nox } },
            { "Combo_CursedBlade", new[] { ERace.Nox, ERace.Hexia } },
            { "Combo_RottenLight", new[] { ERace.Ignis, ERace.Miar } },
            { "Combo_FoxFire", new[] { ERace.Ignis, ERace.Phantas } },
            { "Combo_Epidemic", new[] { ERace.Miar, ERace.Phantas } },
        };

        private static string IconNameOf(string cardId) => "RunCardIcon" + cardId.Replace("_", string.Empty);

        //# 런 카드 30장이 모두 한 번 이상 나오는 VM 표시값 모음 — 뷰 테스트도 함께 쓴다. 두 삼각형(망령·사신·저주술사 / 도깨비불·역병귀·환령)을 각각 시작 3종으로 돌린다.
        internal static List<RunCardViewData> AllViewData(RunDatabase db)
        {
            List<RunCardViewData> result = new List<RunCardViewData>();
            foreach (ERace[] picks in new[] { RunSliceKit.Races, RunSliceKit.NewRaces })
            {
                for (int rounds = 0; rounds <= 2; ++rounds)
                {
                    for (int seed = 1; seed <= 400; ++seed)
                    {
                        RunSession session = RunSliceKit.SessionOf(db, picks, seed);
                        for (int i = 0; i < rounds; ++i)
                        {
                            RunSliceKit.PickBoostForEach(session);
                        }
                        AddRows(result, db, session);
                    }
                }

                //# 채움은 다른 후보가 모두 상한일 때만 나온다.
                RunSession exhausted = RunSliceKit.SessionOf(db, picks, 1);
                foreach (RunCard card in db.Cards.Cards.Where(c => c.Category != ERunCardCategory.Filler))
                {
                    IEnumerable<ERace?> races = card.Target == ERunTarget.EachSpecies
                        ? picks.Select(r => (ERace?)r)
                        : new[] { card.Races.Count == 1 ? card.Races[0] : (ERace?)null };
                    foreach (ERace? race in races)
                    {
                        for (int i = 0; i < card.MaxStack; ++i)
                        {
                            exhausted.RecordPick(card.Id, race, 4);
                        }
                    }
                }
                AddRows(result, db, exhausted);
            }

            CollectionAssert.AreEquivalent(db.Cards.Cards.Select(c => c.Id).ToArray(), result.Select(d => d.CardId).Distinct().ToArray(),
                "표본이 30장을 모두 포함해야 검사가 성립한다");
            return result;
        }

        private static void AddRows(List<RunCardViewData> result, RunDatabase db, RunSession session)
        {
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, db, new FakeSoulRandom(), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => { });
            for (int i = 0; i < vm.ChoiceCount; ++i)
            {
                result.Add(vm.Card(i));
            }
        }

        [Test]
        public void IC1_아이콘_폴더에는_Enum_값명과_같은_PNG_27장만_있다()
        {
            string[] names = Directory.GetFiles(ArtDir, "*.png").Select(Path.GetFileNameWithoutExtension).ToArray();

            Assert.AreEqual(27, names.Length);
            CollectionAssert.AreEquivalent(Enum.GetNames(typeof(ERunCardIcon)), names);
        }

        [TestCaseSource(nameof(AllCardIds))]
        public void IC1_아이콘은_222px이고_임포트_값이_설치_규격과_같다(string cardId)
        {
            string path = ArtDir + IconNameOf(cardId) + ".png";

            //# PNG IHDR 원본 크기 — 임포터 max size 와 무관.
            byte[] bytes = File.ReadAllBytes(path);
            Assert.AreEqual(222, (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19], "너비");
            Assert.AreEqual(222, (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23], "높이");

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, path);
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
            Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
            Assert.AreEqual(300f, importer.spritePixelsPerUnit, 0.001f);
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode);
            Assert.IsFalse(importer.mipmapEnabled, "밉맵");
            Assert.IsTrue(importer.alphaIsTransparency);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression);
            Assert.AreEqual(Vector4.zero, importer.spriteBorder);
            foreach (string platform in new[] { "Standalone", "Android", "iOS" })
            {
                Assert.IsFalse(importer.GetPlatformTextureSettings(platform).overridden, platform + " 덮어쓰기");
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Assert.IsNotNull(sprite);
            Assert.AreEqual(new Vector2(222f, 222f), sprite.rect.size, "임포트 뒤에도 원본 크기");
        }

        [Test]
        public void IC3_Enum_27값은_대응표_순서와_이름_규칙을_따른다()
        {
            CollectionAssert.AreEqual(AllCardIds.Select(IconNameOf).ToArray(), Enum.GetNames(typeof(ERunCardIcon)));
            CollectionAssert.AreEqual(Enumerable.Range(0, 27).ToArray(), Enum.GetValues(typeof(ERunCardIcon)).Cast<int>().ToArray());
        }

        [Test]
        public void IC3_출하_RunCard_Icon_27행은_27장_전부와_정확히_일치하고_카드도_다_있다()
        {
            RunCardDataSet set = RunTestData.ShippedCardSet();

            Assert.AreEqual(27, set.Icons.Length);
            CollectionAssert.AreEquivalent(AllCardIds.Select(id => id + "=" + IconNameOf(id)).ToArray(),
                set.Icons.Select(r => r.cardId + "=" + r.icon).ToArray());
            string[] cardIds = set.Cards.Select(r => r.cardId).ToArray();
            Assert.AreEqual(30, cardIds.Length);
            CollectionAssert.IsEmpty(AllCardIds.Except(cardIds).ToArray(), "27장 모두 카드 행이 있다");
        }

        [Test]
        public void IC3_채움_3장은_기호만_그_밖의_카드는_아이콘만_가진다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            foreach (RunCard card in db.Cards.Cards)
            {
                if (FillerSymbols.TryGetValue(card.Id, out ERunCardSymbol symbol))
                {
                    Assert.IsNull(card.Icon, card.Id);
                    Assert.AreEqual(symbol, card.IconSymbol, card.Id);
                    continue;
                }
                Assert.IsNull(card.IconSymbol, card.Id);
                Assert.AreEqual(IconNameOf(card.Id), card.Icon.ToString(), card.Id);
            }
        }

        [Test]
        public void IC3_삭제된_RunCard_IconRace는_파일과_Enum_키에_남아_있지_않다()
        {
            Assert.IsFalse(File.Exists(WorldMapTestSupport.JsonDir + "RunCard_IconRace.json"));
            CollectionAssert.DoesNotContain(Enum.GetNames(typeof(EData)), "RunCard_IconRace");
        }

        [TestCase("Evolve_WraithSplit")]
        [TestCase("Combo_WallCurse")]
        public void IC3_변신과_조합도_아이콘행이_없으면_로드에_실패한다(string cardId)
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.Icons = data.Cards.Icons.Where(r => r.cardId != cardId).ToArray();

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains(cardId, e.Message);
            StringAssert.Contains("아이콘 관계", e.Message);
        }

        [TestCase("Nope", "Filler_Hp")]
        [TestCase("Coin", "Nope")]
        [TestCase("2", "Filler_Hp")]
        public void IC3_기호_행의_모르는_값과_모르는_카드는_로드에_실패한다(string symbol, string cardId)
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.IconSymbols[0].symbol = symbol;
            data.Cards.IconSymbols[0].cardId = cardId;

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("RunCard_IconSymbol.json", e.Message);
        }

        [Test]
        public void IC3_아이콘_값을_숫자로_적으면_로드에_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.Icons[0].icon = "0";

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("RunCard_Icon.json", e.Message);
        }

        [TestCase("")]
        [TestCase("#2F7D8")]
        [TestCase("#2F7D8CF")]
        [TestCase("#2F7D8CFF")]
        [TestCase("#GG7D8C")]
        [TestCase(" #2F7D8C")]
        [TestCase("teal")]
        public void IC3_바탕색이_RRGGBB가_아니면_로드에_실패한다(string hex)
        {
            RunTestData data = RunTestData.Shipped();
            data.Races[0].iconBgHex = hex;

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("iconBgHex", e.Message);
        }

        [Test]
        public void IC3_바탕색은_소문자도_허용한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Races[0].iconBgHex = "#2f7d8c";

            Assert.DoesNotThrow(() => data.Build());
        }

        [Test]
        public void IC4_Race_Run_바탕색_6개는_시안_값이다()
        {
            RunTestData data = RunTestData.Shipped();

            Assert.AreEqual(BgHex.Count, data.Races.Count);
            foreach (Race_RunRow row in data.Races)
            {
                ERace race = (ERace)Enum.Parse(typeof(ERace), row.race);
                Assert.AreEqual(BgHex[race], row.iconBgHex.ToUpperInvariant(), row.race);
            }
        }

        [Test]
        public void IC4_조합_3장의_종족_순서는_대응표와_같고_행_순서를_뒤집으면_표시_순서도_뒤집힌다()
        {
            RunDatabase shipped = RunTestKit.ShippedDb();
            RunTestData reversed = RunTestData.Shipped();
            reversed.Cards.Species = reversed.Cards.Species.Reverse().ToArray();
            RunDatabase reversedDb = reversed.Build();

            foreach (KeyValuePair<string, ERace[]> combo in ComboRaces)
            {
                CollectionAssert.AreEqual(combo.Value, shipped.Cards.GetCard(combo.Key).Races.ToArray(), combo.Key);
                CollectionAssert.AreEqual(combo.Value.Reverse().ToArray(), reversedDb.Cards.GetCard(combo.Key).Races.ToArray(), combo.Key);
            }
        }

        [Test]
        public void IC5_모든_카드의_표시값은_분류별_색_얼굴_수와_순서를_따른다()
        {
            RunDatabase db = RunTestKit.ShippedDb();
            Dictionary<ERunCardCategory, string> categoryHex = new Dictionary<ERunCardCategory, string>
            {
                { ERunCardCategory.Boost, "#7FB08A" }, { ERunCardCategory.Evolve, "#F6C15A" },
                { ERunCardCategory.Combo, "#7FB6F2" }, { ERunCardCategory.Filler, "#C9C2B4" },
            };
            HashSet<string> commonBoostRaces = new HashSet<string>();

            foreach (RunCardViewData data in AllViewData(db))
            {
                RunCard card = db.Cards.GetCard(data.CardId);
                string context = data.CardId + " " + data.Race;
                Assert.AreEqual(categoryHex[data.Category], data.CategoryColorHex.ToUpperInvariant(), context);

                if (data.Category == ERunCardCategory.Filler)
                {
                    Assert.AreEqual(0, data.FaceRaces.Count, context);
                    Assert.IsNull(data.BgColorHex, context);
                    Assert.IsNull(data.BgColor2Hex, context);
                    Assert.IsNull(data.Icon, context);
                    Assert.AreEqual(FillerSymbols[data.CardId], data.IconSymbol, context);
                    continue;
                }

                ERace[] faces = data.Category == ERunCardCategory.Combo ? ComboRaces[data.CardId]
                    : new[] { card.Target == ERunTarget.EachSpecies ? data.Race.Value : card.Races[0] };
                CollectionAssert.AreEqual(faces, data.FaceRaces.ToArray(), context);
                Assert.AreEqual(BgHex[faces[0]], data.BgColorHex.ToUpperInvariant(), context);
                if (faces.Length == 2)
                {
                    Assert.AreEqual(BgHex[faces[1]], data.BgColor2Hex.ToUpperInvariant(), context);
                }
                else
                {
                    Assert.IsNull(data.BgColor2Hex, context);
                }
                Assert.AreEqual(IconNameOf(data.CardId), data.Icon.ToString(), context);
                Assert.IsNull(data.IconSymbol, context);
                if (card.Target == ERunTarget.EachSpecies)
                {
                    commonBoostRaces.Add(data.CardId + data.Race);
                }
            }

            Assert.AreEqual(18, commonBoostRaces.Count, "공통 강화 3장 x 몬스터 6종");
        }

        [Test]
        public void IC5_룰렛_상태_5종은_회전_단계마다_조건_문구_누름_가능_여부가_맞다()
        {
            RunDatabase db = RunTestKit.ShippedDb();
            RunSession session = TwoBoostOneOtherSession(db);
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, db, new FakeSoulRandom(99, 0), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => { });
            int[] boosts = Enumerable.Range(0, 3).Where(i => vm.Card(i).Category == ERunCardCategory.Boost).ToArray();
            int a = boosts[0];
            int b = boosts[1];
            int c = Enumerable.Range(0, 3).Single(i => boosts.Contains(i) == false);

            void Row(int index, ERunRouletteState state, bool canTarget, string text, string step)
            {
                RunCardViewData data = vm.Card(index);
                Assert.AreEqual(state, data.Roulette, step + " 줄 " + index);
                Assert.AreEqual(canTarget, data.CanTarget, step + " 누름 " + index);
                Assert.AreEqual(text, data.TargetButtonText, step + " 문구 " + index);
                Assert.AreEqual(state == ERunRouletteState.Revealed, data.TargetColorHex != null, step + " 등급 색 " + index);
            }

            const string start = "룰렛 걸기";
            const string on = "룰렛 걸림";
            const string blocked = "강화\n카드만";

            Row(a, ERunRouletteState.Idle, true, start, "지정 전");
            Row(b, ERunRouletteState.Idle, true, start, "지정 전");
            Row(c, ERunRouletteState.Blocked, false, blocked, "지정 전");

            vm.SelectTarget(a);
            Row(a, ERunRouletteState.Targeted, true, on, "지정");
            Row(b, ERunRouletteState.Idle, true, start, "지정");
            vm.SelectTarget(b);
            Row(a, ERunRouletteState.Idle, true, start, "대상 변경");
            Row(b, ERunRouletteState.Targeted, true, on, "대상 변경");
            vm.SelectTarget(a);

            vm.Spin();
            Row(a, ERunRouletteState.Targeted, false, on, "1회전 중");
            Row(b, ERunRouletteState.Locked, false, start, "1회전 중");
            Row(c, ERunRouletteState.Blocked, false, blocked, "1회전 중");

            vm.CompleteSpin();
            string first = WorldMapTestSupport.Text(db.GradeRow(7).nameKey);
            Row(a, ERunRouletteState.Revealed, false, first, "1회 공개");
            Row(b, ERunRouletteState.Locked, false, start, "1회 공개");
            Row(c, ERunRouletteState.Blocked, false, blocked, "1회 공개");

            vm.Spin();
            Row(a, ERunRouletteState.Revealed, false, first, "2회전 중에는 직전 등급");
            Row(b, ERunRouletteState.Locked, false, start, "2회전 중");

            vm.CompleteSpin();
            string second = WorldMapTestSupport.Text(db.GradeRow(1).nameKey);
            Row(a, ERunRouletteState.Revealed, false, second, "2회 공개");

            vm.Acquire(b);
            Row(a, ERunRouletteState.Revealed, false, second, "획득 후");
            Row(b, ERunRouletteState.Locked, false, start, "획득 후");
            Row(c, ERunRouletteState.Blocked, false, blocked, "획득 후");
        }

        [TestCase(1928, "룰렛 걸기")]
        [TestCase(1941, "{0}에 룰렛을 걸었어요")]
        [TestCase(1942, "룰렛을 걸 강화 카드를 고르세요")]
        [TestCase(1998, "룰렛 걸림")]
        [TestCase(1999, "강화 카드에만 룰렛을 걸 수 있어요")]
        [TestCase(2101, "강화\n카드만")]
        [TestCase(2102, "룰렛 결과")]
        public void IC5_룰렛_문구는_기획서_표와_같다(int id, string expected)
        {
            Assert.AreEqual(expected, WorldMapTestSupport.Text(id));
        }

        //# 강화 2줄 + 강화 아닌 1줄 — 룰렛 상태 5종이 한 제시에서 모두 나온다.
        internal static RunSession TwoBoostOneOtherSession(RunDatabase db)
        {
            return RunSliceKit.SessionWhere(db,
                offer => offer.Count == 3 && offer.Count(c => c.Card.Category == ERunCardCategory.Boost) == 2,
                RunSliceKit.PickBoostForEach);
        }
    }
}
