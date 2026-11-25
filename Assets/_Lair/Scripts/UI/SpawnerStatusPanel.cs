using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Battle;
using UnityEngine;

namespace Lair.UI
{
    //# 6셀 컨테이너 — BattleHud 자식. VM.Spawners 구독 + OnSpawnerSnapshotChanged.
    //# Tooltip 제거 (v0.6.4) — 봉인 셀 탭만 예외(sealed-nest-lock), 그 외 셀은 표시 전용.
    public class SpawnerStatusPanel : MonoBehaviour
    {
        [SerializeField] private Transform _container;
        [SerializeField] private GameObject _cellPrefab;

        private BattleViewModel _vm;
        private IReadOnlyList<Spawner> _spawners;

        private readonly List<SpawnerStatusCell> _cells = new();

        public void Bind(BattleViewModel vm, IReadOnlyList<Spawner> spawners, IReadOnlyList<int> displayOrder = null)
        {
            _vm = vm;
            _spawners = spawners;
            if (vm == null) return;

            RebuildAll();
            ApplyDisplayOrder(displayOrder);
            vm.OnSpawnerSnapshotChanged += HandleSnapshotChanged;
        }

        public void Unbind()
        {
            if (_vm != null) _vm.OnSpawnerSnapshotChanged -= HandleSnapshotChanged;
            _vm = null;

            foreach (SpawnerStatusCell cell in _cells)
            {
                if (cell == null) continue;
                CHPoolable poolable = cell.GetComponent<CHPoolable>();
                if (poolable != null) CHMPool.Instance.Push(poolable);
                else                  Destroy(cell.gameObject);
            }
            _cells.Clear();
        }

        private void RebuildAll()
        {
            if (_vm == null || _container == null || _cellPrefab == null) return;
            IReadOnlyList<BattleViewModel.SpawnerSnapshot> snapshots = _vm.Spawners;
            if (snapshots == null) return;

            for (int i = 0; i < snapshots.Count; ++i)
            {
                BattleViewModel.SpawnerSnapshot snap = snapshots[i];
                if (snap == null) { _cells.Add(null); continue; }

                CHPoolable poolable = CHMPool.Instance.Pop(_cellPrefab, _container);
                if (poolable == null) { _cells.Add(null); continue; }
                SpawnerStatusCell cell = poolable.GetComponent<SpawnerStatusCell>();
                if (cell == null) { _cells.Add(null); continue; }

                ISpawnerProgress progress = null;
                if (_spawners != null && i < _spawners.Count) progress = _spawners[i];

                //# 셀 클릭은 봉인 중인 셀만 눌린다(셀 버튼 interactable = IsLocked) — VM 으로 올려 컨트롤러가 팝업 처리.
                cell.Bind(snap, progress, _vm.RequestSealInfo);
                _cells.Add(cell);
            }
        }

        //# 표시 전용 — _cells 는 스포너 인덱스 기준 그대로 두고 형제 순서만 재배치한다. 순열이 아니면 무시.
        private void ApplyDisplayOrder(IReadOnlyList<int> displayOrder)
        {
            if (displayOrder == null || displayOrder.Count != _cells.Count)
                return;
            bool[] seen = new bool[_cells.Count];
            foreach (int index in displayOrder)
            {
                if (index < 0 || index >= seen.Length || seen[index])
                    return;
                seen[index] = true;
            }
            foreach (int index in displayOrder)
            {
                if (_cells[index] != null)
                {
                    _cells[index].transform.SetAsLastSibling();
                }
            }
        }

        private void HandleSnapshotChanged(int index)
        {
            if (_vm == null) return;
            if (index < 0 || index >= _cells.Count) return;
            SpawnerStatusCell cell = _cells[index];
            if (cell == null) return;
            IReadOnlyList<BattleViewModel.SpawnerSnapshot> snapshots = _vm.Spawners;
            if (snapshots == null || index >= snapshots.Count) return;
            cell.RebindSnapshot(snapshots[index]);
        }
    }
}
