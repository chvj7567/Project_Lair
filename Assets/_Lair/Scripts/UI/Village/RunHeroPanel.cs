using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 팝업의 영웅 정보 띠(§3.6) — 초상·이름·강/약 조합 힌트·스킬 카드 3장. 읽기 전용 표시만 한다(Rule 02 §6).
    public class RunHeroPanel : MonoBehaviour
    {
        [SerializeField] private Image _portrait;
        [SerializeField] private CHText _nameText;          //# "영웅: 기사"
        [SerializeField] private CHText _subtitleText;      //# "이번 런의 상대"
        [SerializeField] private GameObject _hintRoot;      //# 힌트 두 줄 묶음 — 힌트 행이 없으면 통째로 숨김
        [SerializeField] private CHText _strongLabelText;   //# "강한 조합"
        [SerializeField] private CHText _strongText;
        [SerializeField] private CHText _weakLabelText;     //# "약한 조합"
        [SerializeField] private CHText _weakText;
        [SerializeField] private RunHeroSkillCell[] _skillCells = new RunHeroSkillCell[0];

        //# info == null(영웅 데이터 없음)이면 패널 전체를 숨긴다. 스킬이 셀 수보다 적으면 남는 셀을 숨긴다.
        public void Show(RunHeroInfo info, Sprite portrait)
        {
            gameObject.SetActive(info != null);
            if (info == null)
                return;
            if (_portrait != null)
            {
                _portrait.sprite = portrait;
                _portrait.enabled = portrait != null;
            }
            if (_nameText != null)
            {
                _nameText.SetText(info.NameText);
            }
            SetText(_subtitleText, info.SubtitleText);
            if (_hintRoot != null)
            {
                _hintRoot.SetActive(info.HasHint);
            }
            if (info.HasHint)
            {
                SetText(_strongLabelText, info.StrongLabel);
                SetText(_strongText, info.StrongText);
                SetText(_weakLabelText, info.WeakLabel);
                SetText(_weakText, info.WeakText);
            }
            for (int i = 0; i < _skillCells.Length; ++i)
            {
                if (_skillCells[i] == null)
                    continue;
                _skillCells[i].Show(i < info.Skills.Count ? info.Skills[i] : null);
            }
        }

        private static void SetText(CHText text, string value)
        {
            if (text != null)
            {
                text.SetText(value);
            }
        }
    }
}
