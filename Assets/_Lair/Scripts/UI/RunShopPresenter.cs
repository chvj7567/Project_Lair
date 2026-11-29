using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using Lair.RunMode;
using UnityEngine;

namespace Lair.UI
{
    //# 런 상점 표시기 — 부팅(LoadingController)에서 RunShopFlow.Presenter 로 등록된다. 결과창 [상점으로] 가 Open 을 부르고 RunShopPopup 을 CHMUI 로 연다.
    public sealed class RunShopPresenter : IRunShopPresenter
    {
        private bool _open;

        public void Open(IRunShop shop, IRunSession session, System.Action onNextBattle)
        {
            if (_open || shop == null || session == null)
                return;
            _open = true;
            Show(shop, session, onNextBattle);
        }

        private async void Show(IRunShop shop, IRunSession session, System.Action onNextBattle)
        {
            RunShopPopupViewModel vm = new RunShopPopupViewModel(shop, session, RunDatabase.Current, LookupText, SpeciesName, onNextBattle);
            UIBase popup = await CHMUI.Instance.ShowUIAsync(EUI.RunShopPopup, new RunShopPopupArg
            {
                ViewModel = vm,
                OnClosed = () => _open = false,
            });
            if (popup == null)
            {
                //# 결과창에 갇히지 않게 상점을 건너뛰고 다음 전투로 간다(§6.7). 이 방문은 구매 0건으로 닫힌다.
                Debug.LogError("[RunShopPresenter] RunShopPopup 표시 실패 - 상점을 건너뛰고 다음 전투로");
                _open = false;
                onNextBattle?.Invoke();
            }
        }

        private static string LookupText(int id)
        {
            return CHText.StringProvider != null ? CHText.StringProvider.GetString(id) : string.Empty;
        }

        //# 종족의 기준 몬스터 이름 — 등급이 올라도 기존 이름.
        private static string SpeciesName(ERace race)
        {
            IReadOnlyList<EMonster> members = FormationDatabase.Current.MonstersOf(race);
            return members.Count > 0 ? SpeciesVisual.SpeciesName(members[0]) : race.ToString();
        }
    }
}
