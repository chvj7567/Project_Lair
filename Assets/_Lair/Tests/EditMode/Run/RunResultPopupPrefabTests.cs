using System.Collections.Generic;
using System.Linq;
using ChvjUnityInfra;
using Lair.RunMode;
using Lair.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.Tests.EditMode
{
    //# ResultPopup.prefab 의 런 구역 무결성 (run-roguelike-build §6.7 배치 명세) — 슬롯 6종 배선·칸 순서·기본 상태·글자 설정.
    public class RunResultPopupPrefabTests
    {
        private const string PrefabPath = "Assets/_Lair/Art/UI/ResultPopup.prefab";
        private const int CardColumns = 2;
        private const int SecretColumns = 3;
        private const int SecretCellCount = 6;
        private const int SecretHeaderStringId = 2099;

        private ResultPopup _popup;

        [OneTimeSetUp]
        public void 프리팹을_로드한다()
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(asset, PrefabPath);
            _popup = asset.GetComponent<ResultPopup>();
            Assert.IsNotNull(_popup);
        }

        private T Field<T>(string name) => (T)PopupWiringAsserts.GetPrivateField(_popup, name);

        private static int StringIdOf(CHText text) => (int)PopupWiringAsserts.GetPrivateField(text, "_stringID");

        private IEnumerable<CHText> Cells() => Field<CHText[]>("_runCardCells").Concat(Field<CHText[]>("_runSecretCells"));

        private CHText SecretHeader()
        {
            Transform header = Field<GameObject>("_runSecretSection").transform.Find("SecretHeaderText");
            Assert.IsNotNull(header, "SecretHeaderText");
            CHText text = header.GetComponent<CHText>();
            Assert.IsNotNull(text, "SecretHeaderText CHText");
            return text;
        }

        [TestCase("_runSection")]
        [TestCase("_runCardHeaderText")]
        [TestCase("_runCardBox")]
        [TestCase("_runSecretSection")]
        [TestCase("_shopButton")]
        public void 런_슬롯이_연결돼_있다(string field)
        {
            PopupWiringAsserts.AssertWired(_popup, field, "ResultPopup");
        }

        [Test]
        public void 카드_칸은_12개_숨은_능력_칸은_6개이고_빈_칸과_중복이_없다()
        {
            CHText[] cards = Field<CHText[]>("_runCardCells");
            CHText[] secrets = Field<CHText[]>("_runSecretCells");

            Assert.AreEqual(RunResultBuilder.CardCellCount, cards.Length);
            Assert.AreEqual(SecretCellCount, secrets.Length);
            Assert.IsTrue(Cells().All(c => c != null), "빈 칸");
            Assert.AreEqual(cards.Length + secrets.Length, Cells().Distinct().Count(), "중복 연결");
        }

        [Test]
        public void 숨은_능력_칸_수는_출하_능력_수_이상이다()
        {
            Assert.GreaterOrEqual(Field<CHText[]>("_runSecretCells").Length, RunTestKit.ShippedDb().Cards.Secrets.Count);
        }

        [TestCase("_runCardCells", "CardCell_{0:00}", CardColumns)]
        [TestCase("_runSecretCells", "SecretCell_{0}", SecretColumns)]
        public void 칸_배열은_이름_순이고_화면에서_행_우선_순서다(string field, string nameFormat, int columns)
        {
            CHText[] cells = Field<CHText[]>(field);
            for (int i = 0; i < cells.Length; ++i)
            {
                Assert.AreEqual(string.Format(nameFormat, i), cells[i].name, $"{field}[{i}]");
                Assert.IsTrue(cells[i].gameObject.activeSelf, cells[i].name);
                if (i == 0)
                    continue;
                Vector2 previous = ((RectTransform)cells[i - 1].transform).anchoredPosition;
                Vector2 current = ((RectTransform)cells[i].transform).anchoredPosition;
                if (i % columns == 0)
                {
                    Assert.Less(current.y, previous.y, cells[i].name + " 는 다음 행");
                    Assert.Less(current.x, previous.x, cells[i].name + " 는 첫 열");
                }
                else
                {
                    Assert.AreEqual(previous.y, current.y, 0.01f, cells[i].name + " 는 같은 행");
                    Assert.Greater(current.x, previous.x, cells[i].name + " 는 오른쪽 열");
                }
            }
        }

        [Test]
        public void 위젯의_부모_관계가_배치_명세와_같다()
        {
            Transform section = Field<GameObject>("_runSection").transform;
            Transform box = Field<GameObject>("_runCardBox").transform;
            Transform secrets = Field<GameObject>("_runSecretSection").transform;

            Assert.AreSame(_popup.transform, section.parent);
            Assert.AreSame(section, box.parent);
            Assert.AreSame(section, secrets.parent);
            Assert.AreSame(section, Field<CHText>("_runCardHeaderText").transform.parent);
            Assert.IsTrue(Field<CHText[]>("_runCardCells").All(c => c.transform.parent == box), "카드 칸 부모");
            Assert.IsTrue(Field<CHText[]>("_runSecretCells").All(c => c.transform.parent == secrets), "숨은 능력 칸 부모");
        }

        [Test]
        public void 런_구역과_숨은_능력_구역은_기본_비활성이다()
        {
            Assert.IsFalse(Field<GameObject>("_runSection").activeSelf, "RunSection");
            Assert.IsFalse(Field<GameObject>("_runSecretSection").activeSelf, "SecretSection");
        }

        [Test]
        public void 머리글과_칸은_문구_ID_없이_코드가_채운다()
        {
            Assert.AreEqual(-1, StringIdOf(Field<CHText>("_runCardHeaderText")), "CardHeaderText");
            foreach (CHText cell in Cells())
            {
                Assert.AreEqual(-1, StringIdOf(cell), cell.name);
            }
        }

        [Test]
        public void 제목_부제_난이도_값은_문구_ID가_없어_런_문구가_그대로_보인다()
        {
            foreach (string field in new[] { "_resultText", "_subText", "_difficultyText" })
            {
                Assert.AreEqual(-1, StringIdOf(Field<CHText>(field)), field);
            }
        }

        [Test]
        public void 숨은_능력_머리글은_문구_2099다()
        {
            Assert.AreEqual(SecretHeaderStringId, StringIdOf(SecretHeader()));
            Assert.AreEqual("발견한 숨은 능력", WorldMapTestSupport.Text(SecretHeaderStringId));
        }

        [Test]
        public void 칸_글자는_자동_크기_11에서_13_줄바꿈_없음_리치_텍스트다()
        {
            foreach (CHText cell in Cells())
            {
                TMP_Text text = cell.GetComponent<TMP_Text>();
                Assert.IsTrue(text.enableAutoSizing, cell.name);
                Assert.AreEqual(11f, text.fontSizeMin, 0.01f, cell.name);
                Assert.AreEqual(13f, text.fontSizeMax, 0.01f, cell.name);
                Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, cell.name);
                Assert.IsTrue(text.richText, cell.name);
            }
            foreach (CHText cell in Field<CHText[]>("_runCardCells"))
            {
                Assert.AreEqual(TextOverflowModes.Ellipsis, cell.GetComponent<TMP_Text>().overflowMode, cell.name);
            }
        }

        [Test]
        public void 카드_상자는_Sliced이고_테두리_배율_1_5다()
        {
            Image image = Field<GameObject>("_runCardBox").GetComponent<Image>();

            Assert.IsNotNull(image);
            Assert.IsNotNull(image.sprite);
            Assert.AreEqual(Image.Type.Sliced, image.type);
            Assert.AreEqual(1.5f, image.pixelsPerUnitMultiplier, 0.001f);
        }

        [Test]
        public void 상점_버튼은_가운데에_있다()
        {
            Assert.AreEqual(0f, ((RectTransform)Field<CHButton>("_shopButton").transform).anchoredPosition.x, 0.01f);
        }
    }
}
