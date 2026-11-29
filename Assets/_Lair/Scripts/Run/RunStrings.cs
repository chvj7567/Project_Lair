namespace Lair.RunMode
{
    //# 런 시작 종족 편성 + 영혼 슬롯 문구 id (Strings_Ko, run-start-formation-soul-slot §13). 등급 이름은 SoulGrade.json nameKey(1933~1939)가 소유한다.
    public static class RunStrings
    {
        public const int Title = 1918;            //# 런 시작 편성
        public const int Counter = 1919;          //# 선택 {0} / {1}
        public const int Selected = 1920;         //# 선택됨
        public const int CapToast = 1921;         //# {0}종을 모두 골랐어요. 하나를 해제하세요
        public const int Guide = 1922;            //# 선택한 순서대로 위쪽 · 가운데 · 아래쪽 둥지에 자리 잡아요
        public const int NeedMore = 1923;         //# {0}종 더 골라주세요 · 먼저 고른 종족이 위쪽 둥지예요
        public const int EmptyNest = 1924;        //# 빈 둥지
        public const int StartButton = 1925;      //# 런 시작
        public const int SpinButton = 1926;       //# 돌리기 · 조각 {0}개
        public const int RespinButton = 1927;     //# 한 번 더 · 조각 {0}개
        public const int TargetButton = 1928;     //# 룰렛 걸기
        public const int AcquireButton = 1929;    //# 획득
        public const int ShardsNeeded = 1930;     //# 조각 {0}개 필요 · 보유 {1}
        public const int NotTargetable = 1931;    //# 등급 영향 없음
        public const int RespinWarning = 1932;    //# 결과가 새 등급으로 바뀌어요
        public const int ShardLabel = 1940;       //# 영혼 조각 {0}
        public const int TargetLabel = 1941;      //# {0}에 룰렛을 걸었어요
        public const int PickTarget = 1942;       //# 룰렛을 걸 강화 카드를 고르세요
        public const int BattleTitle = 1944;      //# 런 · {0}
        public const int ActiveNoSlot = 1945;     //# 액티브 선택에는 영혼 슬롯을 쓸 수 없어요
        public const int GradeEffect = 1946;      //# 효과 {0} (키 매핑 없는 수치 대비)
        public const int EffectHp = 1947;         //# HP {0}
        public const int EffectCooldown = 1948;   //# 쿨다운 {0}
        public const int EffectPeriod = 1949;     //# 소환 주기 {0}
        public const int EffectRange = 1950;      //# 사거리 {0}
        public const int EffectToxin = 1951;      //# 독 피해 {0}
        public const int EffectMoveSpeed = 1952;  //# 이동속도 {0}
        public const int EffectPower = 1953;      //# 공격력 {0}
        public const int EffectDuration = 1954;   //# 지속시간 {0}초
        public const int SpinDone = 1955;         //# 회전 완료
        public const int ShardsShort = 1956;      //# 조각 부족
        public const int SpinExhausted = 1957;    //# 회전 횟수를 모두 썼어요
        public const int NextPassive = 1971;      //# 다음 패시브: 영웅 HP {0}%
        public const int NextActive = 1972;       //# 다음 액티브: {0}초 후
        public const int NoMorePassive = 1973;    //# 남은 패시브 없음
        public const int NoMoreActive = 1974;     //# 남은 액티브 없음
        public const int LastPickGrade = 1975;    //# 직전 획득: {0} · {1}
        public const int LastPick = 1976;         //# 직전 획득: {0}
        public const int PickCount = 1977;        //# 획득 카드 {0}장
        public const int IdleTarget = 1978;       //# 다음 선택에서 영혼 슬롯을 쓸 수 있어요
        public const int IdleSubtitle = 1979;     //# 카드 선택 대기 중
        public const int EffectDebuffDuration = 1991; //# 지속시간 {0}
        public const int SubStart = 1992;         //# {0} · 전투 시작
        public const int SubHp = 1993;            //# {0} · 영웅 HP {1}% 도달
        public const int CategoryBoost = 1994;    //# 강화 (CategoryBoost + (int)ERunCardCategory — 강화·변신·조합·채움 연속 id)
        public const int TargetOn = 1998;         //# 룰렛 걸림
        public const int BoostOnly = 1999;        //# 강화 카드에만 룰렛을 걸 수 있어요
        public const int RerollButton = 2000;     //# 다시 뽑기 ({0})
        public const int SecretBanner = 2001;     //# 숨은 능력 발견! {0} - {1}
        public const int StrongLabel = 1958;      //# 강한 조합
        public const int WeakLabel = 1959;        //# 약한 조합
        public const int SkillCondition = 1960;   //# 영웅 체력 {0}% 이하
        public const int PosTop = 1961;           //# 위쪽 (PosTop+1 가운데, PosTop+2 = PosBottom 아래쪽 — 연속 id)
        public const int PosBottom = 1963;        //# 아래쪽
        public const int OrderNth = 1964;         //# {0}번째 선택
        public const int BandLabel = 1965;        //# {0}번째 · {1} 둥지

        //# 런 상점 (run-roguelike-build §5, §6.6) — 상품 이름·설명·유물 문구는 각 데이터의 nameKey/descKey 가 소유한다.
        public const int ShopTierName = 2050;     //# {0} 티어 강화 T{1}→T{2}
        public const int ShopTierDesc = 2051;     //# 몬스터의 모습이 바뀌고 강타가 강해져요 · 다음 전투부터
        public const int ShopStrike = 2066;       //# {0}: {1}번째 적중마다 추가 피해 +{2}%
        public const int ShopMerchant = 2067;     //# 유물 상인이 왔어요
        public const int ShopTitle = 2068;        //# 상점 · {0} 클리어
        public const int ShopNextOpponent = 2069; //# 다음 상대 {0} {1} ({2})
        public const int ShopCoins = 2070;        //# 엽전 {0} (잔액·가격 버튼 공통)
        public const int ShopBought = 2071;       //# 구매함
        public const int ShopShort = 2072;        //# 엽전 {0} 부족
        public const int ShopRefresh = 2073;      //# 새로고침 {0}
        public const int ShopNextBattle = 2074;   //# 다음 전투
        public const int ShopEnter = 2075;        //# 상점으로 (결과창 버튼)
        public const int ShopNest = 2076;         //# 둥지 {0}
        public const int ShopNestOutput = 2077;   //# 증원 +{0}
        public const int ShopNestHaste = 2078;    //# 가속 {0}
        public const int ShopHint = 2079;         //# 둥지 상품은 구매를 누른 뒤 둥지를 고르세요
        public const int ShopPickNest = 2080;     //# {0} - 적용할 둥지를 고르세요
        public const int ShopDone = 2081;         //# {0} 구매했어요
        public const int ShopFailed = 2082;       //# 구매할 수 없어요
        public const int ShopMerchantTag = 2083;  //# 유물 상인 · 이번 런 끝까지
        public const int ShopPair = 2084;         //# {0}: {1}
        public const int ShopNestHeader = 2085;   //# 둥지 6곳

        //# 런 결과창 (run-roguelike-build §6.7). 숨은 능력 머리글 2099 는 프리팹 CHText 가 직접 쓴다.
        public const int ResultSubWin = 2090;     //# 런 · 영웅을 처치했다
        public const int ResultSubLose = 2091;    //# 런 종료 · 영웅이 던전을 돌파했다
        public const int ResultSubCleared = 2092; //# {0}까지 모두 돌파했다
        public const int ResultSubNoShop = 2093;  //# 상점을 열 수 없어 런이 끝났다
        public const int ResultCleared = 2094;    //# 런 클리어
        public const int ResultStage = 2095;      //# 도달 스테이지
        public const int ResultCardHeader = 2096; //# 획득한 카드 {0}장
        public const int ResultCardCount = 2097;  //# {0} x{1}
        public const int ResultCardMore = 2098;   //# 외 {0}장
        public const int ResultGrade = 2100;      //# [{0}]
        public const int RouletteBlocked = 2101;  //# 강화 / 카드만 (강화가 아닌 줄의 룰렛 칸)
        public const int RouletteResult = 2102;   //# 룰렛 결과 — 프리팹 CHText 가 직접 쓴다

        //# 등급 수치가 별도 표기되는 카드의 수치 없는 설명으로 연결한다.
        public static int ScaledCardContext(Lair.Data.ECardId card)
        {
            return card switch
            {
                Lair.Data.ECardId.WispHpBoost => 1980,
                Lair.Data.ECardId.WraithDamageBoost => 1981,
                Lair.Data.ECardId.ReaperAtkSpeed => 1982,
                Lair.Data.ECardId.HexRangeBoost => 1983,
                Lair.Data.ECardId.PlagueSlowBoost => 1984,
                Lair.Data.ECardId.PhantomMoveSpeedBoost => 1985,
                Lair.Data.ECardId.ReplaceWispsToWraith => 1986,
                Lair.Data.ECardId.ReplaceReapersToHex => 1987,
                Lair.Data.ECardId.Multiply => 1988,
                Lair.Data.ECardId.SpawnerHaste => 1989,
                Lair.Data.ECardId.LingeringCurse => 1990,
                _ => 0,
            };
        }
    }
}
