using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Showcase;
using Lair.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lair.Battle
{
    public class LoadingController : MonoBehaviour
    {
        [SerializeField] private LoadingHud _hud;
        [SerializeField] private CHButton _clickArea;
        [SerializeField] private AudioVolumeSettings _audioVolume;
        //# 로딩 몬스터 쇼케이스 — 씬 정적 몬스터 6마리가 자리표시자, 데이터 준비 후 내 외형으로 교체(village-monster-showcase §5). null 이면 정적 그대로.
        [SerializeField] private MonsterShowcaseStage _monsterShowcase;

        private const int ShowcaseWaitMs = 5000;
        private const string ReadyText = "준비 완료 - 클릭하여 시작";

        private readonly CompositeDisposable _disposable = new CompositeDisposable();
        private bool _loadComplete;
        private bool _started;

        [Serializable]
        private class LoadingStringEntry { public string key; public string text; }

        async void Start()
        {
            //# 배경 클릭 핸들러는 시작 시 1회 등록 — 로드 완료 전에는 가드로 무시.
            if (_clickArea != null)
            {
                _clickArea.OnClick(OnClickStart, _disposable);
            }

            //# 1. Addressables 카탈로그 초기화
            bool ok = await CHMResource.Instance.Init();
            if (ok == false)
            {
                Debug.LogError("[LoadingController] CHMResource.Init 실패");
                return;
            }

            //# 2. 패키지 초기화
            CHMUI.Instance.Init();
            CHMPool.Instance.Init();
            //# 런 상점 표시기 등록 — 미등록이면 런 승리 뒤 상점 없이 기존 결과창 동작(RunShopFlow).
            Lair.RunMode.RunShopFlow.Presenter = new RunShopPresenter();
            //# BGM 키 2종을 bgmKeys 로 넘겨 loop=true 채널 구성.
            CHMSound.Instance.Init<EAudio>(EAudio.Bgm, EAudio.VillageBgm);
            //# Init 으로 AudioSource 생성 직후 인스펙터 볼륨을 즉시 적용 — 타이밍 보장.
            _audioVolume?.Apply();

            //# BGM clip 프리로드 — CHMResource 캐시가 차면 CHMSound.Play 의 clip 로드 콜백이 동기 호출되어
            //# Play 가 source.Play() 까지 동기 경로가 됨 → 씬 전환 StopAllBGM 과의 레이스 구조적 제거.
            await CHMResource.Instance.LoadAsync<AudioClip>(EAudio.Bgm);
            await CHMResource.Instance.LoadAsync<AudioClip>(EAudio.VillageBgm);

            //# 3. 로딩 설명 JSON 로드
            Dictionary<string, string> descs = new Dictionary<string, string>();
            TextAsset loadingJson = await CHMResource.Instance.LoadAsync<TextAsset>(EData.LoadingStrings_Ko);
            if (loadingJson != null)
            {
                LoadingStringEntry[] entries = JsonArrayUtility.FromJsonArray<LoadingStringEntry>(loadingJson.text);
                foreach (LoadingStringEntry e in entries)
                    descs[e.key] = e.text;
            }
            else
            {
                Debug.LogWarning("[LoadingController] LoadingStrings_Ko 로드 실패 — 폴백 텍스트 사용");
            }

            descs.TryGetValue("__default", out string defaultDesc);
            if (string.IsNullOrEmpty(defaultDesc))
            {
                defaultDesc = "로딩 중...";
            }

            //# 4. 게임 문자열 JSON 로드 → CHText.StringProvider 등록
            TextAsset stringsJson = await CHMResource.Instance.LoadAsync<TextAsset>(EData.Strings_Ko);
            if (stringsJson != null)
            {
                StringTableProvider strTable = new StringTableProvider();
                strTable.Load(stringsJson);
                CHText.StringProvider = strTable;
            }
            else
            {
                Debug.LogError("[LoadingController] Strings_Ko 로드 실패 — CHText 문자열 미등록");
            }

            //# 4.5 챕터/스테이지/영웅 직업 JSON 로드·검증 → ChapterDatabase.Current (실패 시 LogError, 이후 영웅 스탯 폴백 경로)
            await ChapterDatabaseLoader.LoadAsync();

            //# 4.6 내 외형 계산·프리팹·T 시트 로드를 5단계(진행 바)와 병렬로 시작 — 실패해도 자리표시자 유지.
            Task showcaseTask = _monsterShowcase != null ? _monsterShowcase.PrepareAsync() : Task.CompletedTask;

            //# 5. Addressables 번들 워밍 + 진행률 표시
            List<string> loadedKeys = new List<string>();
            string prevKey = string.Empty;
            await CHMResource.Instance.PreloadByLabelAsync(null, (ratio, key) =>
            {
                string desc = descs.TryGetValue(key, out string text) ? text : defaultDesc;
                _hud.SetProgress(ratio, desc);
                if (key != prevKey && string.IsNullOrEmpty(key) == false)
                {
                    loadedKeys.Add($"  {Mathf.RoundToInt(ratio * 100),3}% — {key} : {desc}");
                    prevKey = key;
                }
            });

            //# 5.5 교체 완료 대기 — 최대 5초(로더 타임아웃과 동일). 몬스터는 장식이라 초과해도 시작을 막지 않는다.
            await Task.WhenAny(showcaseTask, Task.Delay(ShowcaseWaitMs));

            //# 로드된 에셋 목록 일괄 출력
            System.Collections.Generic.IReadOnlyCollection<string> allKeys = CHMResource.Instance.GetRegisteredKeys();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"[Loading] 완료 — Addressables 등록 에셋 총 {allKeys.Count}개");
            foreach (string k in allKeys)
            {
                string d = descs.TryGetValue(k, out string t) ? t : defaultDesc;
                sb.AppendLine($"  - {k} : {d}");
            }
            Debug.Log(sb.ToString());

            //# 6. 로드 완료 — 안내 문구 표시 후 사용자의 배경 클릭 대기.
            _loadComplete = true;
            _hud.SetDescText(ReadyText);
            _monsterShowcase?.RevealActual();
        }

        //# 로드 완료 후 배경 클릭 시 1회만 Battle 씬으로 전환.
        private void OnClickStart()
        {
            if (_loadComplete == false)
                return;

            if (_started)
                return;

            _started = true;
            _disposable.Clear();
            //# 씬 정리 — 쇼케이스 몬스터 풀 반환·T 시트 해제.
            _monsterShowcase?.ReleaseAll();
            //# v0.2 — 시작 흐름은 마을 허브로 (Loading → Village → 출격 → Battle).
            SceneManager.LoadScene(EScene.Village.ToString());
        }

        private void OnDestroy()
        {
            _monsterShowcase?.ReleaseAll();
            _disposable.Clear();
        }
    }
}
