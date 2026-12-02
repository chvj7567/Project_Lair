namespace Lair.Battle
{
    //# 출격 가능 챕터 게이트 — 단일 소유. 월드맵·마을 캐러셀·출격이 이 값으로 챕터를 막는다. 슬라이스 (d3) 에서 Ch2(궁수), 챕터 3 슬라이스 (d) 에서 Ch3(암살자), 챕터 4 슬라이스 (d) 에서 Ch4(광전사), 챕터 5 슬라이스 (d) 에서 Ch5(성기사)까지 열었다.
    //# 새 챕터는 에셋·데이터가 갖춰진 뒤 이 값만 올리면 한 번에 풀린다. Unity 비의존.
    public static class ChapterGate
    {
        //# 현재 출격 가능한 챕터 수 — Ch1 지하 묘지 + Ch2 어둠의 숲 + Ch3 그림자 성채 + Ch4 불꽃의 용광로 + Ch5 서리 대성당.
        public const int PlayableChapterCount = 5;

        //# 데일리 영웅·규칙 풀에 편입되는 챕터 상한 — 동방(6~10)은 별도 승격 전까지 제외(chapters-6-10 §7.2). PlayableChapterCount 와 무관.
        public const int DailyChapterLimit = 5;

        //# 출격 가능한 선형 스테이지 상한 = 가능 챕터 수 x 5.
        public static int PlayableStageCount => PlayableChapterCount * StageProgress.StagesPerChapter;

        public static bool IsChapterPlayable(int chapterId)
        {
            return chapterId >= 1 && chapterId <= PlayableChapterCount;
        }

        public static bool IsStagePlayable(int linearStage)
        {
            return linearStage >= 1 && linearStage <= PlayableStageCount;
        }
    }
}
