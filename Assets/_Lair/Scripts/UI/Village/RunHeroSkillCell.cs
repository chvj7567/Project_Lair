using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;

namespace Lair.UI
{
    //# 런 시작 영웅 패널의 스킬 카드 1장 — 이름·체력 조건·설명(2줄). 표시만 한다(Rule 02 §6).
    public class RunHeroSkillCell : MonoBehaviour
    {
        [SerializeField] private CHText _nameText;
        [SerializeField] private CHText _conditionText;   //# "영웅 체력 85% 이하"
        [SerializeField] private CHText _descText;

        //# data == null 이면 카드 전체를 숨긴다. 설명이 비면 설명줄만 숨긴다.
        public void Show(RunHeroSkillData data)
        {
            gameObject.SetActive(data != null);
            if (data == null)
                return;
            if (_nameText != null)
            {
                _nameText.SetText(data.NameText);
            }
            if (_conditionText != null)
            {
                _conditionText.SetText(data.ConditionText);
            }
            if (_descText != null)
            {
                _descText.gameObject.SetActive(string.IsNullOrEmpty(data.DescText) == false);
                _descText.SetText(data.DescText);
            }
        }
    }
}
