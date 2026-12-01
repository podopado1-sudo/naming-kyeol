namespace NameForm.Application.Engines.Data;

/// <summary>
/// 연대별 유행 이름 데이터베이스
/// 각 이름의 유행 시기(출생연도 범위)를 기록하여 세대 불일치를 감지
/// </summary>
public static class GenerationNameData
{
    /// <summary>
    /// 각 연대별 유행 이름 (peakStart~peakEnd는 해당 이름이 유행한 출생연도 범위)
    /// </summary>
    public static readonly List<GenerationNameEntry> Entries = new()
    {
        // ===== 1945~1960s 세대 (대법원 60년 통계 기반) =====
        // 여성: '자' 접미 전성기, 일본식 작명 잔재
        new("춘자", 1945, 1960, "female"), new("순자", 1950, 1965, "female"),
        new("옥순", 1950, 1965, "female"), new("영희", 1950, 1969, "female"),
        new("정숙", 1955, 1970, "female"), new("영자", 1955, 1970, "female"),
        new("말순", 1945, 1960, "female"), new("복순", 1945, 1960, "female"),
        new("순옥", 1950, 1965, "female"), new("명자", 1950, 1965, "female"),
        new("경자", 1950, 1965, "female"), new("정자", 1945, 1965, "female"),
        new("영숙", 1950, 1970, "female"), new("옥자", 1945, 1960, "female"),
        new("분자", 1945, 1960, "female"), new("금순", 1945, 1960, "female"),
        new("귀순", 1945, 1960, "female"),
        // 남성: '수', '철', '호' 계열
        new("철수", 1950, 1969, "male"), new("영수", 1950, 1969, "male"),
        new("동수", 1950, 1965, "male"), new("영호", 1955, 1970, "male"),
        new("상철", 1955, 1970, "male"), new("영철", 1950, 1965, "male"),
        new("병수", 1950, 1965, "male"), new("길수", 1945, 1960, "male"),
        new("만수", 1945, 1960, "male"), new("정수", 1950, 1965, "male"),
        new("영식", 1950, 1965, "male"), new("영길", 1945, 1960, "male"),
        new("상수", 1945, 1960, "male"), new("기수", 1950, 1965, "male"),

        // ===== 1970s~80s 세대 (대법원 통계: 남 정훈/성호, 여 은주/미숙) =====
        // 여성: '은', '미', '현' 계열
        new("은정", 1975, 1990, "female"), new("미영", 1970, 1985, "female"),
        new("현주", 1975, 1990, "female"), new("수진", 1978, 1995, "female"),
        new("미선", 1970, 1985, "female"), new("은주", 1975, 1988, "female"),
        new("현정", 1975, 1988, "female"), new("미정", 1970, 1985, "female"),
        new("미숙", 1970, 1982, "female"), new("영미", 1970, 1985, "female"),
        new("은숙", 1970, 1985, "female"), new("정미", 1970, 1985, "female"),
        new("경희", 1970, 1985, "female"), new("미라", 1975, 1988, "female"),
        new("은경", 1975, 1990, "female"), new("혜영", 1975, 1990, "female"),
        new("은미", 1970, 1985, "female"), new("미경", 1970, 1985, "female"),
        new("현숙", 1970, 1982, "female"), new("정희", 1970, 1985, "female"),
        // 남성: '훈', '호', '성' 계열
        new("성호", 1975, 1990, "male"), new("민수", 1978, 1995, "male"),
        new("정훈", 1975, 1990, "male"), new("상훈", 1975, 1990, "male"),
        new("영진", 1975, 1990, "male"), new("성민", 1978, 1992, "male"),
        new("재호", 1975, 1990, "male"), new("태훈", 1975, 1990, "male"),
        new("종훈", 1975, 1988, "male"), new("동현", 1978, 1992, "male"),
        new("성진", 1975, 1990, "male"), new("재혁", 1978, 1992, "male"),
        new("민호", 1978, 1995, "male"), new("상민", 1975, 1990, "male"),
        new("진호", 1975, 1990, "male"), new("승호", 1978, 1992, "male"),
        new("재민", 1978, 1995, "male"), new("동훈", 1975, 1990, "male"),

        // ===== 1990s~2000s 세대 (대법원: 남 지훈, 여 유진/민지) =====
        // 남성: '훈', '현', '준' 전환기
        new("지훈", 1990, 2005, "male"), new("현우", 1990, 2008, "male"),
        new("동현", 1990, 2005, "male"), new("성민", 1990, 2005, "male"),
        new("준혁", 1995, 2008, "male"), new("승현", 1995, 2008, "male"),
        new("태현", 1995, 2008, "male"), new("준호", 1990, 2005, "male"),
        new("영재", 1990, 2005, "male"), new("현준", 1995, 2010, "male"),
        new("민성", 2000, 2012, "male"), new("승민", 2000, 2012, "male"),
        // 여성: '지', '유' 계열 전성기
        new("민지", 1990, 2005, "female"), new("유진", 1990, 2008, "female"),
        new("수빈", 1995, 2010, "female"), new("혜진", 1990, 2005, "female"),
        new("보라", 1990, 2005, "female"), new("예진", 1995, 2008, "female"),
        new("지영", 1990, 2005, "female"), new("소영", 1990, 2005, "female"),
        new("지은", 1990, 2005, "female"), new("지혜", 1985, 2000, "female"),
        new("지현", 1990, 2005, "female"), new("수정", 1990, 2005, "female"),

        // 2026-11-27 끝 연도 대조(검토 지적 generation-fit-recent-names — 끝 + LateTolerance 를 넘는 2026·2027년생이 '예스러운'이 되는 이름).
        // 자료는 모두 2차 자료다(대법원 전자가족관계등록시스템 통계서비스를 직접 조회하지 못함 — 표를 새 통계로 고칠 때 원 자료로 다시 볼 것):
        //   ⓐ 2022년 1~10월 상위 20(인사이트 2022-10-21 보도, 대법원 통계서비스 인용) ⓑ 2025년 남녀 상위 10(코리아타임스 2026-01-13, 네임차트 인용)
        //   ⓒ 2026년 1~9월 상위 10(대법원 통계서비스 잠정치를 옮긴 정리 글, 2026-09-12 조회).
        // 고친 것(끝이 통계 공백): 도현 2020→2025(ⓐ 남 18위 · ⓑ 6위 · ⓒ 10위), 서준 2022→2025(ⓐ 2위 · ⓑ 9위 · ⓒ 6위), 수호 2022→2025(ⓐ 12위 · ⓒ 7위),
        //   지유 2022→2025(ⓐ 여 12위 · ⓑ 9위), 선우·우진·주원 2020→2022(ⓐ 남 9·20·15위), 서연 2020→2022(ⓐ 여 18위),
        //   유주 2018→2022(ⓐ 여 19위 — 옛 값이면 2024년생부터 '예스러운').
        // 둔 것(실제 하락으로 봄): 끝 2020 인 준우·시후·소윤·시은·예린·예원·소율 — ⓐ 상위 20 밖이고 ⓑ·ⓒ 상위 10 에도 없다(2023~2025 의 11위 아래 순위는 확인하지 못했다).
        //   2026년생부터 '조금 예스러운'(세대 중립 −2) — AestheticFix1127Tests.GenerationFit_PeakEnd2020_Pinned 가 고정한다.

        // ===== 2008~2015 과도기 (네임차트 2010/2015 통계) =====
        // 남성
        new("민준", 2008, 2022, "male"), new("서준", 2010, 2025, "male"),
        new("예준", 2010, 2022, "male"), new("준서", 2008, 2018, "male"),
        new("준우", 2008, 2020, "male"), new("선우", 2010, 2022, "male"),
        new("우진", 2008, 2022, "male"),
        // 여성
        new("서윤", 2010, 2025, "female"), new("서연", 2008, 2022, "female"),
        new("하윤", 2010, 2025, "female"), new("윤서", 2010, 2025, "female"),
        new("민서", 2008, 2018, "female"), new("수현", 2008, 2018, "female"),
        new("지원", 2008, 2015, "female"), new("서현", 2008, 2015, "female"),
        new("지윤", 2008, 2018, "female"), new("채원", 2010, 2022, "female"),
        new("다은", 2008, 2022, "female"), new("은서", 2008, 2018, "female"),

        // ===== 2015~2022 세대 (네임차트 2015/2020 통계) =====
        // 남성
        new("시우", 2010, 2025, "male"), new("하준", 2010, 2025, "male"),
        new("도윤", 2012, 2025, "male"), new("주원", 2008, 2022, "male"),
        new("지호", 2010, 2022, "male"), new("건우", 2010, 2022, "male"),
        new("도현", 2010, 2025, "male"), new("서진", 2010, 2022, "male"),
        new("연우", 2010, 2025, "male"), new("은우", 2018, 2025, "male"),
        new("유준", 2015, 2022, "male"), new("수호", 2015, 2025, "male"),
        new("다온", 2018, 2025, "male"),
        // 여성
        new("지우", 2008, 2022, "female"), new("하은", 2010, 2025, "female"),
        new("지유", 2010, 2025, "female"), new("유주", 2008, 2022, "female"),
        new("하린", 2010, 2025, "female"), new("수아", 2010, 2025, "female"),
        new("지아", 2010, 2025, "female"), new("아린", 2015, 2025, "female"),
        new("아윤", 2018, 2025, "female"), new("소율", 2012, 2020, "female"),
        new("소윤", 2012, 2020, "female"), new("예린", 2010, 2020, "female"),
        new("시윤", 2015, 2022, "female"), new("나은", 2015, 2022, "female"),
        new("예나", 2015, 2022, "female"), new("유나", 2010, 2022, "female"),
        new("지율", 2015, 2022, "female"),

        // ===== 2020~2025 세대 (네임차트 2024, 대법원 2025 통계) =====
        // 남성
        new("이준", 2018, 2030, "male"), new("하율", 2020, 2030, "male"),
        new("이안", 2020, 2030, "male"), new("태오", 2022, 2030, "male"),
        new("로운", 2018, 2028, "male"),
        // 여성
        new("이서", 2020, 2030, "female"), new("서아", 2018, 2030, "female"),
        new("시아", 2020, 2030, "female"), new("지안", 2018, 2030, "female"),
        new("나윤", 2020, 2030, "female"), new("이현", 2022, 2030, "female"),

        // ===== 성별 공통 (여러 시대 걸쳐 사용) =====
        new("지우", 2008, 2025, "male"),  // 남자 지우도 있음
        new("서우", 2018, 2025, "male"),
        new("우주", 2018, 2025, "male"),
        new("지후", 2010, 2022, "male"),
        new("시현", 2010, 2022, "male"),
        new("시후", 2010, 2020, "male"),
        new("윤우", 2018, 2025, "male"),
        new("아인", 2018, 2025, "female"),
        new("이서", 2020, 2030, "male"),  // 남자 이서도 급증
        new("서율", 2015, 2022, "female"),
        new("예원", 2010, 2020, "female"),
        new("예은", 2008, 2018, "female"),
        new("시은", 2012, 2020, "female"),
        new("하율", 2015, 2025, "female"), // 여자 하율도 있음
    };

    // 빠른 조회를 위한 Dictionary (이름 → 엔트리 리스트, 동명이인 대비)
    private static readonly Dictionary<string, List<GenerationNameEntry>> _entryMap;

    static GenerationNameData()
    {
        _entryMap = new Dictionary<string, List<GenerationNameEntry>>();
        foreach (var entry in Entries)
        {
            if (!_entryMap.ContainsKey(entry.Name))
                _entryMap[entry.Name] = new List<GenerationNameEntry>();
            _entryMap[entry.Name].Add(entry);
        }
    }

    /// <summary>
    /// 시대 무관 이름 (어떤 세대가 써도 자연스러운 이름)
    /// 특정 시대에 유행하지 않고 꾸준히 사용되어 온 이름
    /// </summary>
    public static readonly HashSet<string> TimelessNames = new()
    {
        // 남녀 공통 — 특정 세대에 치우치지 않고 꾸준히 사용된 이름
        "정하", "재현", "태호", "성현", "정민", "정호", "동훈",
        "진우", "태민", "재민", "종현", "현수", "상우", "재영",
        "경민", "대현", "용준", "원석", "창민",
        // 여성
        "예진", "소연", "현아", "은지", "수영", "혜원", "나영",
        "선영", "경아", "유정", "연주", "정은", "선희", "인영",
        // 남성
        "영준", "태영", "기현", "상현", "준영", "창수", "광호",
        "병철", "형준", "윤호",
    };

    /// <summary>
    /// 표의 자료 끝 해(출생 통계를 본 마지막 해 — 표를 만든 2025년). <see cref="GenerationNameEntry.PeakEnd"/> 가 이 해 근처(<see cref="DataEndYear"/> − 1 이상)인
    /// 항목은 '유행이 끝난 해'가 아니라 자료가 거기서 끝난 것이라 '지금도 쓰이는 이름'으로 본다 — 뒤쪽(출생연도 &gt; PeakEnd)은 불일치로 보지 않는다.
    /// 2026-11-27 generation-fit-recent-names: 옛 판정은 출생연도 &gt; PeakEnd 를 곧 '예스러운'으로 봐 2026-01-01 부터 서윤·하윤·하준·은우 등 20명이
    /// 2026년생에게 '또래보다 예스러운 느낌'(세대 중립 −2)으로 뒤집혔다. 표를 새 통계로 고치면 이 값도 함께 올린다.
    /// </summary>
    public const int DataEndYear = 2025;

    /// <summary>
    /// 자료 끝에 닿지 않은 항목(PeakEnd 2020·2022 …)의 뒤쪽 여유 — 출생연도가 PeakEnd 에서 이만큼 안이면 아직 같은 세대 이름으로 본다
    /// (통계 공백 때문에 끝이 2022 인 민준·서준·지호도 2023~2027년생에게 '예스럽다'고 하지 않는다).
    /// </summary>
    public const int LateTolerance = 5;

    /// <summary>옛 세대 이름으로 보는 유행 끝 출생연도(<see cref="IsOldGenerationName"/>) — 2026-12-01 이름 품질 결정 K6.</summary>
    public const int OldGenerationPeakEnd = 1990;

    /// <summary>
    /// 옛 세대 이름인가 — 표의 모든 항목(동명이인 대비, 성별 무관)의 유행 끝이 <see cref="OldGenerationPeakEnd"/> 이하이고 시대 무관 이름(<see cref="TimelessNames"/>)이 아니다
    /// (영희 1950~1969·영수·상수·은주 1975~1988 — 동현은 1990~2005 항목이 있어, 동훈은 시대 무관이라 아니다). 거르는 데 쓰지 않는다 — 창의 엔진이 순서 맨 뒤로만 보낸다.
    /// </summary>
    public static bool IsOldGenerationName(string name)
        => !string.IsNullOrEmpty(name)
           && !TimelessNames.Contains(name)
           && _entryMap.TryGetValue(name, out var entries)
           && entries.All(e => e.PeakEnd <= OldGenerationPeakEnd);

    /// <summary>
    /// 세대 적합도 분석
    /// </summary>
    /// <param name="name">이름 (성 제외)</param>
    /// <param name="birthYear">출생연도</param>
    /// <returns>세대 적합도 결과</returns>
    public static GenerationFitResult AnalyzeGenerationFit(string name, int birthYear)
        => AnalyzeGenerationFit(name, birthYear, null);

    /// <summary>
    /// 세대 적합도 분석 — 성별("male"·"female")을 주면 그 성별 항목이 있을 때 그 항목만 본다(지우: 여 2008~2022 · 남 2008~2025).
    /// 성별이 없거나("none"·"neutral") 그 성별 항목이 없으면 모든 항목 가운데 가장 가까운 것.
    /// </summary>
    public static GenerationFitResult AnalyzeGenerationFit(string name, int birthYear, string? gender)
    {
        // 1. 시대무관이면 바로 "매우 좋음" 반환
        if (TimelessNames.Contains(name))
        {
            return new GenerationFitResult
            {
                FitLevel = "timeless",
                YearGap = 0,
                PeakDecade = null,
                Headline = "어느 세대에나 어울려요",
                Description = "어떤 세대가 써도 자연스러운 이름이에요"
            };
        }

        // 2. 수동 DB(옛 세대)에서 이름 찾기
        if (!_entryMap.TryGetValue(name, out var entries) || entries.Count == 0)
        {
            // 2b. 하이브리드 — 수동 DB에 없으면 2008~2019 실명 인기도로 '현대 유행' 판정.
            //     옛 세대는 수동 DB, 현대 유행은 실명 데이터(NameGenderData)로 보강.
            return AnalyzeModernEraFit(name, birthYear);
        }

        // 같은 성별 항목이 있으면 그것만(지우 여 2022 · 남 2025)
        if (gender == "male" || gender == "female")
        {
            var sameGender = entries.Where(e => e.Gender == gender).ToList();
            if (sameGender.Count > 0) entries = sameGender;
        }

        // 가장 가까운 유행 시기를 찾기 (동명이인 중)
        int minGap = int.MaxValue;
        GenerationNameEntry? bestMatch = null;
        bool withinRange = false;
        bool stillInUse = false;

        foreach (var entry in entries)
        {
            // 자료 끝에 닿은 항목은 끝이 열려 있다(지금도 쓰이는 이름), 아니면 끝 뒤 LateTolerance 년까지 같은 세대
            bool openEnded = entry.PeakEnd >= DataEndYear - 1;
            int lateEnd = openEnded ? int.MaxValue : entry.PeakEnd + LateTolerance;
            if (birthYear >= entry.PeakStart && birthYear <= lateEnd)
            {
                // 범위 안에 있음
                withinRange = true;
                stillInUse = openEnded && birthYear > entry.PeakEnd;
                minGap = 0;
                bestMatch = entry;
                break;
            }

            int gap;
            if (birthYear < entry.PeakStart)
                gap = entry.PeakStart - birthYear;
            else
                gap = birthYear - entry.PeakEnd;

            if (gap < minGap)
            {
                minGap = gap;
                bestMatch = entry;
            }
        }

        if (bestMatch == null)
        {
            return new GenerationFitResult
            {
                FitLevel = "unknown",
                YearGap = 0,
                PeakDecade = null,
                Description = ""
            };
        }

        string peakDecade = GetDecadeLabel(bestMatch.PeakStart, bestMatch.PeakEnd);

        // 3. birthYear가 peakStart~peakEnd 범위에 있으면 "자연스러움"
        if (withinRange)
        {
            return new GenerationFitResult
            {
                FitLevel = "perfect",
                YearGap = 0,
                PeakDecade = peakDecade,
                Headline = "출생 시기와 잘 어울려요",
                Description = stillInUse
                    ? $"{GetDecadeLabel(bestMatch.PeakStart, bestMatch.PeakStart)}부터 최근까지 사랑받은 이름으로, 출생 시기와 잘 어울려요"
                    : $"{peakDecade}에 사랑받은 이름으로, 출생 시기와 잘 어울려요"
            };
        }

        // 4. 범위를 벗어나면 거리에 따라 불일치 정도 계산
        //    nameIsNewer: 이름 유행기가 출생연도보다 뒤 → 또래보다 '젊은' 느낌 / 반대면 '예스러운' 느낌
        bool nameIsNewer = birthYear < bestMatch!.PeakStart;
        if (minGap <= 10)
        {
            // 10년 이내: 약한 불일치
            return new GenerationFitResult
            {
                FitLevel = "mild_mismatch",
                YearGap = minGap,
                PeakDecade = peakDecade,
                Direction = nameIsNewer ? "younger" : "older",
                Headline = BuildMismatchHeadline(nameIsNewer),
                Description = BuildMismatchDescription(peakDecade, birthYear, isStrong: false, nameIsNewer)
            };
        }
        else
        {
            // 20년 이상: 강한 불일치 (출생 세대와 또래 감각이 크게 다름)
            return new GenerationFitResult
            {
                FitLevel = "strong_mismatch",
                YearGap = minGap,
                PeakDecade = peakDecade,
                Direction = nameIsNewer ? "younger" : "older",
                Headline = BuildMismatchHeadline(nameIsNewer),
                Description = BuildMismatchDescription(peakDecade, birthYear, isStrong: true, nameIsNewer)
            };
        }
    }

    /// <summary>
    /// 세대 불일치 안내 문구를 방향(젊은/예스러운)과 정도(약/강)에 맞춰 생성.
    /// 직설적 표현 대신 '또래보다 ~한 느낌'으로 부드럽게 안내한다.
    /// </summary>
    private static string BuildMismatchDescription(string peakDecade, int birthYear, bool isStrong, bool nameIsNewer)
    {
        if (nameIsNewer)
            return isStrong
                ? $"{peakDecade}에 많이 쓰인 이름이라, {birthYear}년생에게는 또래보다 한층 젊은 느낌을 줄 수 있어요"
                : $"{peakDecade}에 자주 쓰인 이름이라, {birthYear}년생에게는 또래보다 조금 젊은 느낌일 수 있어요";

        return isStrong
            ? $"{peakDecade}에 많이 쓰인 이름이라, {birthYear}년생에게는 또래보다 한층 예스러운 느낌을 줄 수 있어요"
            : $"{peakDecade}에 자주 쓰인 이름이라, {birthYear}년생에게는 또래보다 조금 예스러운 느낌일 수 있어요";
    }

    /// <summary>칩/뱃지용 짧은 방향 라벨.</summary>
    private static string BuildMismatchHeadline(bool nameIsNewer)
        => nameIsNewer ? "또래보다 젊은 느낌" : "또래보다 예스러운 느낌";

    // 현대(2008+) 유행 판정 임계 — 대법원 2008~2019 실명 등록 합계가 이 이상이면
    // '뚜렷한 현대 유행 이름'으로 본다 (NameGenderData 기반).
    private const int ModernEraStart = 2008;
    private const long ModernPopularThreshold = 5000;

    /// <summary>
    /// 수동 DB에 없는 이름의 현대(2008+) 유행 여부를 실명 빈도로 판정 (하이브리드).
    /// 현대 출생자에겐 적합, 옛 출생자(개명 등)에겐 또래 세대 감각과 어긋나는 것으로 본다.
    /// </summary>
    private static GenerationFitResult AnalyzeModernEraFit(string name, int birthYear)
    {
        var counts = NameGenderData.NameCounts(name, minTotal: ModernPopularThreshold);
        if (counts == null)
        {
            // 현대 유행으로 보기엔 표본 부족 → 판단 보류
            return new GenerationFitResult
            {
                FitLevel = "unknown", YearGap = 0, PeakDecade = null, Description = ""
            };
        }

        // 현대(2008+) 출생 → 현대 유행 이름과 자연스럽게 맞음 (신생아 작명은 감점 없음)
        if (birthYear >= ModernEraStart)
        {
            return new GenerationFitResult
            {
                FitLevel = "perfect", YearGap = 0, PeakDecade = "2010년대",
                Headline = "출생 시기와 잘 어울려요",
                Description = "2010년대 이후 사랑받은 이름으로, 출생 시기와 잘 어울려요"
            };
        }

        // 옛 출생자가 현대 유행 이름 → 항상 '또래보다 젊은' 방향의 불일치
        int gap = ModernEraStart - birthYear;
        if (gap <= 10)
        {
            return new GenerationFitResult
            {
                FitLevel = "mild_mismatch", YearGap = gap, PeakDecade = "2010년대",
                Direction = "younger", Headline = BuildMismatchHeadline(nameIsNewer: true),
                Description = BuildMismatchDescription("2010년대", birthYear, isStrong: false, nameIsNewer: true)
            };
        }
        return new GenerationFitResult
        {
            FitLevel = "strong_mismatch", YearGap = gap, PeakDecade = "2010년대",
            Direction = "younger", Headline = BuildMismatchHeadline(nameIsNewer: true),
            Description = BuildMismatchDescription("2010년대", birthYear, isStrong: true, nameIsNewer: true)
        };
    }

    /// <summary>
    /// 유행 시기를 연대 레이블로 변환
    /// </summary>
    private static string GetDecadeLabel(int peakStart, int peakEnd)
    {
        int midpoint = (peakStart + peakEnd) / 2;
        int decade = (midpoint / 10) * 10;
        return $"{decade}년대";
    }
}

/// <summary>
/// 연대별 유행 이름 엔트리
/// </summary>
public class GenerationNameEntry
{
    public string Name { get; set; }
    public int PeakStart { get; set; }  // 유행 시작 출생연도
    public int PeakEnd { get; set; }    // 유행 끝 출생연도
    public string Gender { get; set; }

    public GenerationNameEntry(string name, int peakStart, int peakEnd, string gender)
    {
        Name = name;
        PeakStart = peakStart;
        PeakEnd = peakEnd;
        Gender = gender;
    }
}

/// <summary>
/// 세대 적합도 분석 결과
/// </summary>
public class GenerationFitResult
{
    /// <summary>
    /// 적합도: "perfect", "good", "mild_mismatch", "strong_mismatch", "timeless", "unknown"
    /// </summary>
    public string FitLevel { get; set; } = "unknown";

    /// <summary>유행 범위와의 거리 (년)</summary>
    public int YearGap { get; set; }

    /// <summary>유행 연대 레이블 (예: "2010년대")</summary>
    public string? PeakDecade { get; set; }

    /// <summary>
    /// 불일치 방향: "younger"(또래보다 젊은 느낌), "older"(예스러운 느낌), ""(방향 없음/적합·중립)
    /// </summary>
    public string Direction { get; set; } = "";

    /// <summary>칩/뱃지용 짧은 라벨 (예: "또래보다 젊은 느낌", "어느 세대에나")</summary>
    public string Headline { get; set; } = "";

    /// <summary>설명 문장</summary>
    public string Description { get; set; } = "";
}
