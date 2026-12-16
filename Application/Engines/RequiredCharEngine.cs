using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Application.Engines;

/// <summary>
/// 필수 글자 포함 이름 추천 엔진.
///
/// 개인화 한자 점수(사주/성별/톤) + 보편 작명 원리(NamingPrinciples) 기반 정렬.
/// 필수 글자는 위치(first/last/any)에 따라 고정되고, 나머지 한 글자를 품질순으로 조합.
/// 짝 글자 한자는 불용한자를 배제하고, 약한 한자는 동음 대안이 있으면 양보한다(HanjaSelector 관행).
/// 카드에 보이는 한자(짝 음절·필수 음절 첫 칩)는 같은 이름·출생일·시각·성별의 /evaluate 배정(<see cref="HanjaSelector.Select"/> — 용신 배정)과 같다(2026-12-09 결정 3 안 S).
/// </summary>
public class RequiredCharEngine : IRequiredCharEngine
{
    private readonly ISajuCalculationService _sajuService;
    private readonly IYongshinCalculationService? _yongshinService;

    // 생활어·친족어 완전 일치 목록(옛 EverydayWordNames·KinshipOrNegativeWordNames)은 2026-11-27 BE-4 에 공용
    // ForbiddenWordData.GeneratedEverydayNouns·GeneratedNegativeOrKinshipWords 로 옮겼다 — 기본 추천·쌍둥이도 같은 목록을 쓴다.
    // 넣는 기준(부정·놀림·친족은 실명 수와 무관, 중립 낱말은 실명 10명 미만)은 그대로다. AestheticEngine·/name 점수는 그 목록을 읽지 않는다.

    /// <summary>짝 글자 후보 풀 크기 — 발음별 대표 한자를 개인화 점수순으로 이만큼만 조합한다.</summary>
    private const int PartnerPoolSize = 80;

    /// <summary>
    /// '어디든' 위치에서 한 자리(첫·끝)가 결과 50개 가운데 차지할 수 있는 상한(2026-11-27 required-char-any-cap).
    /// 옛 다양성 캡(GroupBy(Name[1]).Take(5))은 any 모드에서 끝 자리 후보가 모두 같은 키(필수 글자)라 끝 자리를 5개로 잘라, 50개 중 45개가 '서X'였다.
    /// </summary>
    private const int AnyModePerPositionCap = 35;

    /// <summary>
    /// 결과 순서에서 '실명'으로 보는 출생신고 수 — 이 수 이상 실제로 쓰인 이름(data/name-gender-stats.json, 2008~2019 합산 — 통계 파일의 하한과 같다)은
    /// 실명이 아닌 조합보다 앞에 둔다(2026-12-01 이름 품질 묶음 required.Q2). 거르지 않고 순서만 — 드문 음절은 결과 대부분이 실명이 아니다.
    /// 옛 순서(점수만)는 김·령·끝·남 1위가 유령(실명 0)·6위가 태령(224명), 김·산·끝·여 1~12위가 모두 실명 0이었고, 상위 10 의 46%가 실명이 아니었다(덤프 8b8449c).
    /// </summary>
    public const long RealNameMinBirths = 10;

    /// <summary>
    /// 한글로 두는 음절(2026-12-09 결정 8-1) — 사전에 그 소리로 읽는 한자는 있지만 순우리말 음절의 뜻을 담은 글자가 없어, 소리만 맞춘 칩
    /// (하늘 '乻(음차 늘)'·별하 '潎(빨리 흐를 별)')이 붙던 음절이다. 봄·빛(사전에 독음이 없는 음절)과 같은 길로 칩을 비우고 뜻 줄은 '{음절}(한글)'이다.
    /// 필수 음절이든 짝 음절이든 같고(짝 '별'은 金 이 부족한 출생일에 풀에 든다 — 2025년 37날짜 격자에서 19날, 서별·별하), 순위·점수는 그대로다(표시만 — 짝 음절 점수는 RankByReading 그대로).
    /// 항렬자로 직접 고른 한자는 이 표와 무관하게 그 글자다. 솔(率·乺)·새(璽)·름(凜)은 실제 훈이 있는 한자라 넣지 않는다(결정 8-1).
    /// 화면은 같은 표(frontend/src/lib/specialty-candidates.ts HANGUL_ONLY_SYLLABLES)로 안내 문장과 '상세 보기'의 '-'(한자 없이)를 만든다 —
    /// 두 표는 RequiredCharHangulOnly1209Tests 가 대조한다. 여기를 바꾸면 그 표도 함께 바꾼다.
    /// </summary>
    private static readonly HashSet<string> HangulOnlySyllables = new(StringComparer.Ordinal)
    {
        "늘", // 사전에 乻 한 글자뿐이고 훈이 '음차 늘'(원자료 훈 — 소리만 빌린 글자)
        "별", // 潎 '빨리 흐를'·炦 '불기운'·莂 '모종 낼' … 별(星) 뜻의 한자가 없다(/name 이 한별·하별·서별을 한글 이름으로 두는 까닭과 같다 — data/pure-korean-name-overrides.json include)
    };

    /// <param name="sajuService">사주 원국 — 짝 음절 풀의 부족·과다 오행(시각 없는 원국)과 카드 한자 배정의 용신(요청 시각 포함) 둘 다에 쓴다.</param>
    /// <param name="yongshinService">
    /// 용신 계산(선택 — 2026-12-09 결정 3 안 S). 없으면(옛 1인자 생성) 카드 한자는 용신 없이 배정한다 — 용신 서비스 없이 만든 HarmonyEngine 과 같은 배정.
    /// 운영 DI 는 등록된 용신 서비스를 넣는다(DualNameEngine·ParentBasedNamingEngine 과 같은 꼴).
    /// </param>
    public RequiredCharEngine(ISajuCalculationService sajuService, IYongshinCalculationService? yongshinService = null)
    {
        _sajuService = sajuService;
        _yongshinService = yongshinService;
    }

    public async Task<List<RequiredCharCandidate>> GenerateCandidatesAsync(
        string lastName,
        string requiredChar,
        string position,
        DateTime birthDate,
        string gender,
        string tone,
        string? requiredHanja = null,
        TimeSpan? birthTime = null)
    {
        requiredChar = requiredChar?.Trim() ?? string.Empty;

        // 항렬자(한자) 우선 — 한자가 있으면 자리마다 쓸 독음을 한자와 글자 칸에서 정한다(ReadingFormsOf — 첫 자리 두음 꼴, 끝 자리 본음.
        // 글자 칸이 대표 본음·두음 짝 밖의 독음이면 두 자리 모두 그 글자 — 行 + 행 = 행X·X행).
        // 옛 코드는 사전 대표 독음 하나(烈 렬·來 내)를 두 자리에 똑같이 써 '렬호'(→ 열호)·'윤내'(→ 윤래)가 나왔고,
        // 글자 칸이 있으면 독음이 맞는지 보지 않아 /search 의 '준' + 民 이 '김유준 · 있을 유 + 백성 민'이 됐다(2026-11-27 required-char-hanja-reading).
        HanjaData.HanjaInfo? fixedHanja = null;
        RequiredHanjaForms? forms = null;
        if (!string.IsNullOrWhiteSpace(requiredHanja))
        {
            var hanjaChar = requiredHanja.Trim();
            // FindByCharacter — IME 가 낸 호환 한자(金 U+F90A 등)도 통합 한자 항목으로 찾는다(사전은 통합 쪽에 병합)
            if (hanjaChar.Length == 1 && HanjaData.FindByCharacter(hanjaChar) is { } hi)
            {
                // 글자 칸이 한자의 독음(두음 꼴 포함 — HanjaInput.ReadsAs, /evaluate 와 같은 판정)이 아니면 계산하지 않는다(컨트롤러가 먼저 400)
                var problem = RequiredReadingProblem(requiredChar, hi);
                if (problem != null) throw new ArgumentException(problem);
                fixedHanja = hi;
                // 글자 칸이 있으면 그 독음이 기준이다(2026-11-27 검토 — 옛 1차 수정은 대표 본음으로 덮어써 '행' + 行 이 50개 모두 '항X'였다)
                forms = ReadingFormsOf(hi, requiredChar);
            }
            else
            {
                // 사전에 없는 한자 → 일반 글자 모드로 폴백 (requiredChar 비어있으면 빈 결과)
            }
        }

        if (forms == null && string.IsNullOrWhiteSpace(requiredChar))
            return new List<RequiredCharCandidate>();
        // 첫 자리에 쓰는 필수 음절 — 항렬자는 두음 꼴(烈 → 열, 李 + 리 → 이), 글자 모드는 사용자가 넣은 그대로(리·류도 사용자가 고른 표기)
        var leadSyllable = forms?.Lead ?? requiredChar;
        // 짝 글자 풀에서 뺄 독음 — 필수 음절과 같은 소리(렬렬·열열)
        var requiredSounds = forms?.AllSyllables ?? new HashSet<string>(StringComparer.Ordinal) { requiredChar };
        if (forms != null) requiredChar = forms.Base;

        position = (position ?? "any").ToLower();
        if (position != "first" && position != "last") position = "any";

        // 아래 비교가 모두 소문자 리터럴이라, "Male"/"Soft"처럼 대문자로 들어오면 성별·톤이 통째로 무시됐다
        // (실측: 같은 조건 Male/Neutral vs male/neutral 50개 중 43개만 겹침). 스마트 서비스와 같은 정규화.
        gender = (gender ?? "none").Trim().ToLowerInvariant();
        tone = (tone ?? "neutral").Trim().ToLowerInvariant();

        // 1. 사주 → 부족/강한 오행
        //    짝 음절 풀의 개인화 점수는 시각 없는 원국 그대로다(풀 엔진 공통 — CLAUDE.md '[별도 결정] /search 후보 풀은 출생 시각을 쓰지 않는다').
        var sajuChart = _sajuService.CalculateChart(birthDate);
        var lackingElements = sajuChart.MissingElements;
        var strongElements  = sajuChart.FiveElementCount
            .Where(kv => kv.Value >= 2).Select(kv => kv.Key).ToList();

        // 카드에 보이는 한자 = 같은 이름·출생일·시각·성별의 /evaluate 배정(2026-12-09 결정 3 안 S — 이중 이름 안 1a·부모 family-meaning 과 같은 계약).
        // 용신은 요청마다 한 번, 요청 시각을 넣어 HarmonyEngine 과 같은 방법으로 구한다(실패하면 용신 없이 — HarmonyEngine 도 그렇다).
        // 음절 점수·순서에는 닿지 않는다(RankByReading 그대로) — 이름·순서·개수는 시각·용신과 무관하다.
        // 옛 카드는 개인화 점수(부족 오행 +350 이 빈출 +300 을 이김)로 짝 한자를 골라 右 '오른'·嘯 '휘파람'·名 '이름'·嘗 '맛볼'이 짝 칸에 몰렸고,
        // '상세 보기'로 연 /evaluate 는 다른 글자를 배정했다(37날짜 격자 상위 10 짝 칸의 66.4%, 덤프 날 84.0%).
        var (yPrimary, yHee, yGi) = CalculateYongshin(birthDate, birthTime);
        var assignedCache = new Dictionary<string, HanjaData.HanjaInfo?>(StringComparer.Ordinal);
        HanjaData.HanjaInfo? Assigned(string syllable)
        {
            if (!assignedCache.TryGetValue(syllable, out var h))
            {
                h = HanjaSelector.Select(syllable, gender, yPrimary, yHee, yGi).FirstOrDefault();
                assignedCache[syllable] = h;
            }
            return h;
        }
        // 짝 음절의 한자 — 한글로 두는 음절(늘·별)은 없음(null), 배정이 비면 풀의 대표 글자(짝 풀은 쓸 수 있는 글자가 있는 음절뿐이라 실제로는 늘 배정이 있다)
        HanjaData.HanjaInfo? PartnerHanja(HanjaData.HanjaInfo pooled)
            => HangulOnlySyllables.Contains(pooled.Reading) ? null : Assigned(pooled.Reading) ?? pooled;
        // 필수 음절을 한글로 두는가 — 글자 모드만(항렬자는 사용자가 고른 한자 그대로)
        bool requiredIsHangulOnly = fixedHanja == null && HangulOnlySyllables.Contains(requiredChar);

        // 2. 필수 글자에 매칭되는 한자 설명
        //    항렬자가 지정되면 그 한자만, 아니면 발음에 매칭되는 모든 한자
        List<HanjaData.HanjaInfo> requiredHanjaList;
        if (fixedHanja != null)
        {
            requiredHanjaList = new List<HanjaData.HanjaInfo> { fixedHanja };
        }
        else if (requiredIsHangulOnly)
        {
            requiredHanjaList = new List<HanjaData.HanjaInfo>(); // 봄·빛처럼 칩 없이 '(한글)'
        }
        else
        {
            // 표시 정렬 단일 경로(OrderForDisplay — 불용한자·뜻 없는 글자 제외, 빈출(약자 제외) 우선)에서
            // HanjaSelector.SelectForSyllable 과 같은 두 단계로 거른다 — ① 약자 양보(비약자가 하나라도 있으면 약자를 뺀다)
            // ② 확장 영역 회피(그다음 기본 영역 글자가 있으면 확장 영역을 뺀다). 순서는 OrderForDisplay 그대로.
            // 옛 목록은 OrderForDisplay 가 기본 영역 여부를 약자 여부보다 먼저 봐서 새 칩이 [璽, 愢(마음 맞지 않을 새 — weak)]였다.
            // 약자만 거르면 [璽, 㘔(확장 A — 사이트 한자 폰트에 없는 글자, SelectCombos 주석의 예)]가 되므로 두 단계를 다 둔다 → [璽]
            // (2026-12-08 이름 품질 — 사전 489음절 중 바뀌는 것은 13음절이고 모두 필수 칩이 한 칸이 된다: 글·랍·륵·물·새·얼·올·와·죽·줄·즐·퇴·혹, 글은 첫 칩도 契 → 㔕(Select 배정과 같다)).
            // 항렬자(fixedHanja) 경로는 사용자가 고른 글자라 그대로 둔다(약자 女 도). 점수·순위는 이 목록을 읽지 않는다.
            var ordered = HanjaSelector.OrderForDisplay(HanjaData.FindByReading(requiredChar)).ToList();
            var nonWeak = ordered.Where(h => !HanjaSelector.IsWeakGivenNameHanja(h.Character)).ToList();
            var pool = nonWeak.Count > 0 ? nonWeak : ordered;
            var basic = pool.Where(h => HanjaData.IsInCjkBasicRange(h.Character)).ToList();
            requiredHanjaList = basic.Count > 0 ? basic : pool;
        }
        // 칩·뜻 줄에 싣는 필수 글자 — 뜻 있는 글자 앞 둘(옛 문자열 목록은 셋을 만들어 둘만 썼다). 칩의 괄호 안은 후보마다
        // 그 글자가 맡은 음절의 훈 한 조각이라(BuildCandidate) 여기서는 글자만 고른다.
        // 꼴만 다른 같은 글자(자형 이체자 묶음 — HanjaData.GlyphVariantKey)는 한 칸으로 접는다: 實·実(열매 실)·卽·即(곧 즉)·撑·撐(버틸 탱)·岳·嶽(큰 산 악)이
        // 두 칩에 같은 훈으로 나란히 찍혔다(2026-12-08 합친 diff 반박 검토 — 름 凛·凜 은 weak 로 먼저 풀렸지만 같은 꼴 중복이 네 음절에 남았다).
        // 대표는 SelectCombos 의 DistinctGlyphVariants 와 같은 규칙 — 묶음에서 처음 나온 자리에 정자(IsGlyphVariantStandard — 판정이 없으면 그 글자)를 둔다.
        var requiredFolded = requiredHanjaList
            .Where(h => !string.IsNullOrEmpty(h.Meaning))
            .GroupBy(h => HanjaData.GlyphVariantKey(h.Character) ?? h.Character, StringComparer.Ordinal)   // 처음 나온 순서를 지킨다
            .Select(g => g.FirstOrDefault(h => HanjaData.IsGlyphVariantStandard(h.Character) != false, g.First()))
            .ToList();
        List<HanjaData.HanjaInfo> requiredShown;
        // 글자 모드의 첫 칩 = /evaluate 배정 글자(결정 3 안 S) — 같은 이름을 '상세 보기'로 열면 그 음절에 이 글자가 배정된다.
        // 배정 후보(Select — 불용·뜻 없음 제외 → 약자 양보 → 확장 영역 회피 → 빈출 게이트)는 위 칩 후보와 같은 단계라 보통 이 목록 안의 글자다.
        // 둘째 칸은 12/08 규칙 그대로(표시 순서·이체자 접기)에서 첫 칸과 같은 자형 이체자 묶음을 뺀 다음 글자. 배정이 비거나 쓸 수 없는 글자면 옛 규칙 그대로.
        // 항렬자 경로(fixedHanja)는 사용자가 고른 글자 그대로다. 글자 모드의 필수 음절은 자리와 무관하게 requiredChar 하나라(두음 꼴은 항렬자 경로뿐) 여기서 한 번 고른다.
        var requiredAssigned = fixedHanja == null && !requiredIsHangulOnly ? Assigned(requiredChar) : null;
        if (requiredAssigned != null && HanjaSelector.IsUsableNameHanja(requiredAssigned))
        {
            var firstKey = HanjaData.GlyphVariantKey(requiredAssigned.Character) ?? requiredAssigned.Character;
            requiredShown = new List<HanjaData.HanjaInfo> { requiredAssigned };
            requiredShown.AddRange(requiredFolded
                .Where(h => (HanjaData.GlyphVariantKey(h.Character) ?? h.Character) != firstKey)
                .Take(1));
        }
        else
        {
            requiredShown = requiredFolded.Take(2).ToList();
        }

        // 3. 필수 글자가 아닌 한자 → 성별/톤 필터 → 개인화 점수
        //    불용한자(汚 더러울·弱 약할·罔 없을 등)는 짝 글자 후보에서 배제 — 생성 경로 공통 규칙.
        var allHanja = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1
                && !string.IsNullOrEmpty(h.Meaning) && !requiredSounds.Contains(h.Reading)
                && !HanjaData.IsForbiddenNameHanja(h.Character))
            .ToList();

        allHanja = FilterGenderTone(allHanja, gender, tone);

        // 발음별 대표 한자 + 정렬 — RankByReading(약자는 대표 글자에서만 양보하고, 음절 줄 세우기는 약자 포함 최고점).
        // 여기서는 음절(Reading)과 점수만 쓴다 — 카드에 보이는 짝 한자는 대표 글자가 아니라 위 PartnerHanja(/evaluate 배정)다.
        var rankedByReading = RankByReading(allHanja,
            h => CalcPersonalizedScore(h, lackingElements, strongElements, gender, tone));

        // 짝 글자가 둘째 음절(필수 글자가 앞) — 상위 80개로 후보 풀 제한
        var trailingPool = rankedByReading.Take(PartnerPoolSize).ToList();
        // 짝 글자가 첫 음절(필수 글자가 뒤) — 두음 독음을 빼고, 위 풀의 최저 점수 이상만 (BuildLeadingPool)
        var leadingPool = BuildLeadingPool(rankedByReading);

        // 4. 조합 생성 + 작명 스킬 점수
        var scored = new List<(RequiredCharCandidate cand, double score)>();

        // 완성 이름 품질 검사(NamingPrinciples.CompletedNameRejectReason — 쌍둥이와 같은 관문)에 넘길 정규화 성별
        // 성과 같은 첫 글자는 사용자가 '첫 글자'로 직접 고른 경우만 남긴다(이 + 이 + first). '어디든'이면 끝 자리(X이)만 쓴다
        bool allowSurnameStart = position == "first";

        if (position == "first" || position == "any")
        {
            foreach (var (h, hScore) in trailingPool)
                TryAddCandidate(scored, lastName, leadSyllable + h.Reading, "first", leadSyllable,
                    requiredShown, PartnerHanja(h), hScore, fixedHanja, gender, allowSurnameStart);
        }

        if (position == "last" || position == "any")
        {
            foreach (var (h, hScore) in leadingPool)
            {
                // 끝 자리 필수 음절 — 항렬자는 본음(烈 렬·來 래), 렬·률은 모음·ㄴ 받침 뒤 열·율(한글 맞춤법 제11항 붙임 1 — 준열·서율)
                var tail = forms?.TailAfter(h.Reading[^1]) ?? requiredChar;
                TryAddCandidate(scored, lastName, h.Reading + tail, "last", tail,
                    requiredShown, PartnerHanja(h), hScore, fixedHanja, gender, allowSurnameStart);
            }
        }

        // 5. 정렬 + 상위 50개. 옛 다양성 캡(GroupBy(Name[last ? 0 : 1]).Take(5))은 first·last 모드에서는 짝 글자가 자리마다 하나라 아무 일도 하지 않고,
        //    any 모드에서는 끝 자리 후보가 모두 같은 키(필수 글자)라 끝 자리를 5개로 잘랐다 — 점수가 더 높은 'X서'가 빠지고 '서박·서팽'이 그 자리를 채웠다.
        //    캡을 지우고, any 모드는 한 자리가 50개를 독차지하지 않게 자리마다 35개까지만 받은 뒤 다시 점수순으로(2026-11-27 required-char-any-cap).
        //    걸러 낸 뒤 50개가 안 되면 적게 낸다 — 하위 이름으로 채우지 않는다.
        //    순서의 첫 열쇠는 실명 여부(RealNameMinBirths — 2026-12-01 required.Q2), 그 안은 옛 점수순 그대로(안정 정렬). 자리마다 35개를 받을 때도 같은 열쇠라
        //    any 모드는 각 자리의 실명을 먼저 받고, 받는 개수(자리마다 min(35, n) → 50)는 옛 규칙과 같다 — 거르지 않으니 빈 결과·50개 미만 호출 수가 바뀌지 않는다.
        //    성별을 고른 요청의 실명은 그 성별 출생 10명 이상이다(IsRealNameForGender — 2026-12-09 결정 1 안 A). 남녀 합으로 보면 여아 요청에 남자만 쓰는
        //    이름(김 + '철' 끝 — 주철 남 17·여 0)이 1~3위에 왔다. 순서 열쇠만 바꾼다 — 성별 관문·화·병 면제의 실명 조건(IsRealName 계열)은 그대로.
        var result = scored
            .Select(x => (x.cand, x.score, real: IsRealNameForGender(x.cand.Name, gender)))
            .GroupBy(x => x.cand.Position)
            .SelectMany(g => g.OrderByDescending(x => x.real).ThenByDescending(x => x.score)
                .Take(position == "any" ? AnyModePerPositionCap : 50))
            .OrderByDescending(x => x.real).ThenByDescending(x => x.score)
            .Take(50)
            .Select(x => x.cand)
            .ToList();

        // 음운 노트(2026-12-08 결정 10-1) — 순서를 정한 뒤 붙이는 참고 안내라 점수·순서와 무관하다(3글자 엔진과 같은 성 + 이름 전체)
        foreach (var c in result)
            c.PhonologyNotes = KoreanUtils.DescribePhonology(lastName + c.Name);

        return await Task.FromResult(result);
    }

    /// <summary>
    /// 항렬자 한자가 자리마다 쓰는 독음 — <see cref="Lead"/> 첫 자리(두음 꼴), <see cref="Base"/> 본음.
    /// 끝 자리는 <see cref="TailAfter"/>(본음, 다만 렬·률은 모음·ㄴ 받침 뒤에서 열·율 — 한글 맞춤법 제11항 붙임 1, 출생신고 통계도 서율 13,784 · 서률 29, 준열 291 · 준렬 28).
    /// </summary>
    /// <param name="TailUsesLead">
    /// 끝 자리에도 두음 꼴(<see cref="Lead"/>)을 쓴다 — 글자 칸에 두음 꼴을 넣었고 본음이 한 글자 금칙어일 때(年 + '연' → X연, 본음 '년').
    /// <see cref="HanjaInput.ReadsAs"/> 는 두음 꼴을 자리와 무관하게 받으므로(규칙 별표 1 '주' 1) 넣은 '연'은 끝 자리에서도 맞는 독음이다.
    /// 옛 규칙(끝 자리 본음)은 X년 을 모두 금칙어 '년'으로 걸러 年·撚·碾·秊 + '연' 끝 자리가 0개였다(기점 5d7dfff 는 글자 칸 그대로 50개 — 2026-11-27 재검토)
    /// </param>
    public sealed record RequiredHanjaForms(string Lead, string Base, HashSet<string> AllSyllables, bool TailUsesLead = false)
    {
        /// <summary>본음·두음 꼴 짝(烈 렬/열·來 래/내·樂 락/낙·李 리/이)에 드는 음절인가 — 짝이 없는 독음(民 민)은 그 하나.</summary>
        public bool IsPairForm(string syllable) => syllable == Lead || syllable == Base;

        /// <summary>앞 음절 끝 글자 <paramref name="previous"/> 뒤에 올 필수 음절.</summary>
        public string TailAfter(char previous)
        {
            if (TailUsesLead) return Lead;
            if (Base is not ("렬" or "률")) return Base;
            bool softEnding = previous >= 0xAC00 && previous <= 0xD7A3
                && ((previous - 0xAC00) % 28 is 0 or 4); // 받침 없음 또는 ㄴ(종성 4)
            return softEnding ? (Base == "렬" ? "열" : "율") : Base;
        }
    }

    /// <summary>
    /// 항렬자의 본음·두음 꼴 — 사전 독음 [대표, ...다른 독음] 가운데 두음에 걸리는 독음(초성 ㄹ·ㄴ+ㅣ계)이 있고 그 두음 꼴도 독음 목록에 있으면 그것이 본음이다
    /// (烈 렬/열 → 본음 렬, 來 내/래 → 본음 래, 樂 낙/락/악/요 → 본음 락 — 대표 독음 '낙'이 락의 두음 꼴이라 첫 자리는 그대로 낙).
    /// 그런 짝이 없으면 대표 독음이 본음이다(民 민·俊 준). 첫 자리는 본음의 두음 꼴(HanjaInput.ReadsAs 가 받는 꼴).
    /// </summary>
    public static RequiredHanjaForms ReadingFormsOf(HanjaData.HanjaInfo hanja)
    {
        var readings = new[] { hanja.Reading }.Concat(hanja.AlternateReadings ?? new List<string>())
            .Where(r => !string.IsNullOrEmpty(r) && r.Length == 1)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var baseReading = readings.FirstOrDefault(r =>
                ViolatesInitialDueum(r[0]) && readings.Contains(ApplyInitialDueum(r[0]).ToString()))
            ?? hanja.Reading;
        var lead = baseReading.Length == 1 ? ApplyInitialDueum(baseReading[0]).ToString() : baseReading;
        var all = new HashSet<string>(StringComparer.Ordinal) { lead, baseReading };
        foreach (var r in readings) all.Add(r);
        if (baseReading == "렬") all.Add("열");
        if (baseReading == "률") all.Add("율");
        return new RequiredHanjaForms(lead, baseReading, all);
    }

    /// <summary>
    /// 글자 칸에 넣은 독음 <paramref name="chosen"/>(<see cref="HanjaInput.ReadsAs"/> 를 지난 글자)을 기준으로 한 자리별 꼴.
    /// 넣은 글자가 대표 본음·두음 꼴 짝에 들면(烈 렬/열·來 래/내·樂 락/낙·李 리/이) 짝 없이 한자만 넣은 것과 같다 — 첫 자리 두음 꼴, 끝 자리 본음(렬·률은 <see cref="RequiredHanjaForms.TailAfter"/>).
    /// 다만 두음 꼴을 넣었고 본음이 한 글자 금칙어면(年 + '연' — 본음 '년') 끝 자리도 넣은 꼴이다(<see cref="RequiredHanjaForms.TailUsesLead"/>).
    /// 짝 밖의 다른 독음(行 행·更 경·樂 악·金 김·說 열)이면 그 독음이 본음이다 — 두음에 걸리지 않으니 두 자리 모두 그 글자다
    /// (2026-11-27 검토 — 1차 수정은 대표 본음으로 덮어써 '행' + 行 50개가 모두 '항', '경' + 更 이 '갱', '악' + 樂 이 '낙·락'이었다).
    /// 그 독음이 두음에 걸리는 본음의 두음 꼴로 들어왔으면(사전에 본음이 있을 때만) 그 본음이 짝이다. 비었으면 <see cref="ReadingFormsOf(HanjaData.HanjaInfo)"/>.
    /// 짝 글자 풀에서 뺄 소리(<see cref="RequiredHanjaForms.AllSyllables"/>)는 그 한자의 모든 독음에 넣은 글자를 더한 것 — 行行(행항)처럼 같은 한자가 짝으로 붙지 않게.
    /// </summary>
    public static RequiredHanjaForms ReadingFormsOf(HanjaData.HanjaInfo hanja, string? chosen)
    {
        var forms = ReadingFormsOf(hanja);
        var ch = chosen?.Trim() ?? string.Empty;
        if (ch.Length != 1) return forms;
        if (forms.IsPairForm(ch))
        {
            // 두음 꼴을 넣었는데 본음이 한 글자 금칙어면(年 — '년') 끝 자리도 넣은 꼴 — 본음으로 쓰면 그 자리 이름이 모두 금칙어로 걸러진다.
            // 품질 거르기는 그대로다: 넣은 꼴(X연)도 같은 관문(CompletedNameRejectReason)을 지나야 남는다
            return ch == forms.Lead && ch != forms.Base && ForbiddenWordData.ContainsForbiddenWord(forms.Base)
                ? forms with { TailUsesLead = true }
                : forms;
        }
        var readings = new[] { hanja.Reading }.Concat(hanja.AlternateReadings ?? new List<string>())
            .Where(r => !string.IsNullOrEmpty(r) && r.Length == 1)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var baseReading = readings.FirstOrDefault(r =>
                ViolatesInitialDueum(r[0]) && ApplyInitialDueum(r[0]).ToString() == ch)
            ?? ch;
        var lead = ApplyInitialDueum(baseReading[0]).ToString();
        var all = new HashSet<string>(forms.AllSyllables, StringComparer.Ordinal) { ch, lead, baseReading };
        if (baseReading == "렬") all.Add("열");
        if (baseReading == "률") all.Add("율");
        return new RequiredHanjaForms(lead, baseReading, all);
    }

    /// <summary>
    /// 글자 칸과 항렬자를 함께 받았을 때 글자가 그 한자의 독음인지 — 아니면 한국어 안내 문장(컨트롤러가 400 으로 낸다), 맞거나 글자 칸이 비면 null.
    /// 판정은 /evaluate 한자 칸과 같은 <see cref="HanjaInput.ReadsAs"/>(지정 독음 + 두음 꼴). 사전에 없는 한자·비어 있는 한자는 판정하지 않는다(엔진이 글자 모드로 폴백).
    /// </summary>
    public static string? RequiredReadingProblem(string? requiredChar, string? requiredHanja)
    {
        if (string.IsNullOrWhiteSpace(requiredChar) || string.IsNullOrWhiteSpace(requiredHanja)) return null;
        var hanjaChar = requiredHanja.Trim();
        if (hanjaChar.Length != 1 || HanjaData.FindByCharacter(hanjaChar) is not { } hanja) return null;
        return RequiredReadingProblem(requiredChar, hanja);
    }

    private static string? RequiredReadingProblem(string? requiredChar, HanjaData.HanjaInfo hanja)
    {
        var ch = requiredChar?.Trim() ?? string.Empty;
        if (ch.Length == 0) return null;
        if (ch.Length == 1 && HanjaInput.ReadsAs(hanja, ch[0])) return null;
        var accepted = HanjaInput.AcceptedSyllables(hanja);
        var sounds = string.Join("·", accepted);
        // 독음이 하나면(民 민) '가운데 하나'가 아니다 — 그 글자를 조사와 함께 적는다(2026-12-01 required.Q4)
        var fix = accepted.Count == 1
            ? $"'{accepted[0]}'{KoreanUtils.EulReul(accepted[0])} 넣어 주세요."
            : $"{sounds} 가운데 하나를 넣어 주세요.";
        return $"'{ch}'{KoreanUtils.EunNeun(ch)} 항렬자 {hanja.Character}({sounds})의 독음이 아니에요. 글자 칸을 비우거나 {fix}";
    }

    /// <summary>
    /// 짝 음절 후보를 독음마다 하나로 모아 점수순으로 줄 세운다.
    /// 필수 글자 카드는 2026-12-09(결정 3 안 S)부터 이 함수의 글자(<c>hanja</c>)를 보이지 않는다 — 카드 짝 한자는 <see cref="HanjaSelector.Select"/> 배정(/evaluate 와 같은 글자)이고,
    /// 이 글자는 그 배정이 빌 때의 예비일 뿐이다(사전의 짝 음절 462 × 성별 3 × 용신 없음·다섯 8,316칸에서 빈 배정 0). 카드에 쓰는 것은 음절과 줄 세우는 점수다.
    /// <list type="bullet">
    /// <item>대표 글자(<c>hanja</c>)는 약한 한자(嬪 아내·眼 눈·津 나루·涯 물가)가 같은 독음에 대안이 있으면 양보한다 — 대안 가운데 점수가 가장 높은 글자.</item>
    /// <item>줄 세우는 점수(<c>score</c>)는 그 독음의 쓸 수 있는 글자 전체(약자 포함) 최고점이다 — 약자 양보는 대표 글자만 바꾸고 음절을 풀(80칸) 밖으로 밀지 않는다(발음 소실 없음).</item>
    /// </list>
    /// 2026-12-01 이름 품질 묶음: 옛 코드는 양보한 대표 글자의 점수로 음절을 줄 세워, 津·涯·童·微 를 weak 로 넣자 그 글자가 용신 오행(+350)을 주던 날짜에
    /// 진·애·동·미가 풀에서 통째로 빠졌다 — 김 + 서 첫 자리 2025-03-02 에서 진 15위(津 水) → 190위(鎭 金), 김·음절 159·성별 3·출생일 14 격자(13,356호출)에서
    /// 서진·우진·유진·예진·진우·하진·동현 등 출생 1,000명 이상 이름 70개가 696번 빠졌다. 같은 날 weak 의 뜻은 '涯 대신 愛를 보인다'(결정표 required.Q6)였다.
    /// 이 규칙은 그 전부터 있던 약자에도 같다(雨·友 의 우처럼 약자가 최고점인 독음이 그만큼 앞으로 — 격자 측정은 CLAUDE.md weak 절 '필수 글자 짝 음절 풀').
    /// 기본 추천 풀(NamePoolEngine.RankByReading·SyllableScore)도 2026-12-02 부터 같은 음절 점수다(사용자 결정 2) — 다른 점은 대표가 약자로 남는 음절
    /// (토·녀·북처럼 대안이 없거나 대안이 약자 감점 3000 을 넘게 낮음)만 약자 감점을 진 옛 점수로 풀 뒤쪽에 둔다는 것.
    /// </summary>
    public static List<(HanjaData.HanjaInfo hanja, double score)> RankByReading(
        IEnumerable<HanjaData.HanjaInfo> usable, Func<HanjaData.HanjaInfo, double> score)
        => usable
            .GroupBy(h => h.Reading)
            .Select(g =>
            {
                var scored = g.Select(h => (h, s: score(h))).ToList();
                var shown = scored
                    .OrderBy(x => HanjaData.IsWeakGivenNameHanja(x.h.Character) ? 1 : 0)
                    .ThenByDescending(x => x.s)
                    .ThenBy(x => x.h.Character, StringComparer.Ordinal)
                    .First().h;
                return (hanja: shown, score: scored.Max(x => x.s));
            })
            .OrderByDescending(x => x.score)
            .ToList();

    /// <summary>
    /// 짝 글자가 첫 음절(필수 글자가 뒤)일 때의 후보 풀 — 두음법칙에 걸리는 독음(룡·린·련·뇨·례 등)을 빼고,
    /// 둘째 음절 풀(점수 상위 80개)의 최저 점수 이상인 독음만 최대 80개.
    /// 한글 맞춤법은 단어 첫머리에 두음 표기(용·인·연·요·예)를 원칙으로 하는데, 이 풀이 원음을 그대로 써서
    /// '룡도'가 1위에 오르고 '련민'처럼 생활어 목록(연민)을 표기만 바꿔 빠져나갔다(2026-10 BT-1).
    /// NamePoolEngine·RareSurnameEngine과 같은 관행. 필수 글자 자체가 첫 음절이면 사용자가 고른 것이라 그대로 둔다.
    /// 점수 하한이 없으면 두음 독음이 빠진 자리를 81위 아래 독음이 채웠다(2026-10-21 BE-F1 — 실측 김·여·중립·2021-05-05:
    /// 하한 4230 아래 4225점 미·매·사·춘·추·항·신·섭). 80위와 동점인 독음은 같은 품질이라 받는다(80개 상한 안에서).
    /// 남궁·민·끝·여·부드러움의 섬민·뇌민·역민·견민(纖·蕾·繹·絹)은 4340점으로 상위 80 안(62~68위)이라 이 하한과 무관하다.
    /// </summary>
    public static List<(HanjaData.HanjaInfo hanja, double score)> BuildLeadingPool(
        IReadOnlyList<(HanjaData.HanjaInfo hanja, double score)> rankedByReading,
        int poolSize = PartnerPoolSize)
    {
        if (rankedByReading.Count == 0 || poolSize <= 0)
            return new List<(HanjaData.HanjaInfo hanja, double score)>();

        double floor = rankedByReading.Take(poolSize).Min(x => x.score);
        return rankedByReading
            .Where(x => x.score >= floor && !ViolatesInitialDueum(x.hanja.Reading[0]))
            .Take(poolSize)
            .ToList();
    }

    /// <param name="otherHanja">카드에 보이는 짝 음절 한자(/evaluate 배정) — 한글로 두는 음절(늘·별)은 null. 점수는 <paramref name="hScore"/>(풀 순서)만 쓴다.</param>
    private static void TryAddCandidate(
        List<(RequiredCharCandidate, double)> scored,
        string lastName, string name, string pos, string requiredChar,
        List<HanjaData.HanjaInfo> requiredShown,
        HanjaData.HanjaInfo? otherHanja, double hScore,
        HanjaData.HanjaInfo? fixedHanja,
        string gender, bool allowSurnameStart)
    {
        if (!IsValidName(name)) return;
        if (NamingPrinciples.IsTrendyName(name)) return;
        int fixedIndex = pos == "first" ? 0 : 1;
        if (IsExcludedName(lastName, name, fixedIndex)) return;
        // 완성 이름 품질 검사(2026-11-27 — 인계 §3 2번): 필수 글자에 짝 음절을 모두 붙이던 결과의 서팽·서박·준패·준묘(어색한 짝 음절),
        // 남아·유아·탁아·탕아·야하(낱말), 이 + 이X(성과 같은 첫 글자), 여아 요청의 남자 이름(이름 단위 성별)을 거른다.
        // 사용자가 고른 음절(fixedIndex)의 두음·'자'·어색함은 보지 않는다 — 그 글자를 넣으라는 것이 요청이다. 한 글자 금칙어(화·병)는 실명일 때만 보지 않는다
        // (NamingPrinciples.ForbiddenExemptIndex — 2026-12-01 required.Q1, 규칙은 공용 관문 한 곳).
        if (NamingPrinciples.CompletedNameRejectReason(lastName, name, gender, fixedIndex,
                allowSurnameStart: allowSurnameStart && pos == "first") != null) return;

        double score =
            hScore * 0.5
            + NamingPrinciples.EvalSurnameFlow(lastName, name) * 250
            + NamingPrinciples.EvalOhaengSynergy(name[0].ToString(), name[1].ToString()) * 180
            + NamingPrinciples.EvalRhythm(name[0].ToString(), name[1].ToString()) * 100
            + NamingPrinciples.EvalInitialDiversity(name[0].ToString(), name[1].ToString()) * 80;

        // 항렬자(고정 한자) 모드: 해당 한자의 오행이 사주에 부합하면 보너스
        if (fixedHanja != null && !string.IsNullOrEmpty(fixedHanja.FiveElement))
        {
            // FixedHanja 정보 활용 — 사용자가 형제 한자에 의도가 있으므로 한자 시너지 가산
            score += 50; // 항렬자 모드는 의도적 선택이므로 약한 가산
        }

        scored.Add((BuildCandidate(name, pos, requiredChar, requiredShown, otherHanja, fixedHanja), score));
    }

    /// <summary>
    /// 금칙어·생활어로 거를 이름인가 — 원형과 두음 적용형 둘 다 본다.
    /// 필수 글자를 첫 음절에 고른 경우(리·류·련 등)는 그 표기를 살리되, '련민'은 '연민', '룡도'는 '용도'로 읽혀
    /// 원형 검사만으로는 생활어 목록을 빠져나가므로 두음 적용형에도 같은 검사를 건다.
    /// <paramref name="fixedIndex"/> = 사용자가 고른 음절의 자리(없으면 -1) — 공용 관문과 같은 면제(<see cref="NamingPrinciples.ForbiddenExemptIndex"/> — 화·병이 든 실명)면
    /// 그 자리의 한 글자 매칭만 건너뛴다. 두음 적용형은 첫 음절만 바꾸므로 같은 자리를 그대로 쓴다.
    /// </summary>
    public static bool IsExcludedName(string lastName, string name, int fixedIndex = -1)
    {
        if (string.IsNullOrEmpty(name)) return false;
        // 면제 판정은 원형 이름으로 한 번 — 두음 적용형(리화 → 이화)은 실명 여부가 다를 수 있다
        int exemptIndex = NamingPrinciples.ForbiddenExemptIndex(name, fixedIndex);
        if (IsBlockedSpelling(lastName, name, exemptIndex)) return true;
        var dueumName = $"{ApplyInitialDueum(name[0])}{name[1..]}";
        // 원형이 실명(출생 10명 이상)이면 두음 꼴은 보지 않는다 — 공용 관문 NamingPrinciples.WordNameRejectReason 과 같은 규칙(로하 ↛ 노하·리하 ↛ 이하, 2026-12-01)
        return dueumName != name && !NamingPrinciples.IsRealNameForDueumWordForm(name) && IsBlockedSpelling(lastName, dueumName, exemptIndex);
    }

    /// <summary>금칙어·생활어 검사 — 원형과 두음 적용형 양쪽에 같은 규칙을 걸기 위해 묶었다.
    /// 성과 이름은 경계만 본다(ForbiddenAcrossSurname — 옛 ContainsForbiddenWord(성 + 이름)은 성 '피'·'독고'의 모든 이름을 막았다, 2026-11-27).</summary>
    private static bool IsBlockedSpelling(string lastName, string name, int exemptIndex)
        => ForbiddenWordData.ContainsForbiddenWord(name, exemptIndex)
           || ForbiddenWordData.ForbiddenAcrossSurname(lastName, name)
           || ForbiddenWordData.IsCollisionWithCommonWord(name)
           || ForbiddenWordData.IsNegativeHomophoneName(name) // 공용 목록은 읽기만 (수정 시 /name 점수 영향)
           || ForbiddenWordData.IsGeneratedWordName(name);   // 생성 전용 생활어·친족어(옛 이 엔진의 두 목록)

    /// <summary>결과 순서의 '실명' — 이름 전체가 출생신고 <see cref="RealNameMinBirths"/>명 이상(required.Q2).</summary>
    public static bool IsRealName(string name) => NameGenderData.NameCounts(name, RealNameMinBirths) != null;

    /// <summary>
    /// 결과 순서의 '실명'(요청 성별) — 성별을 고른 요청은 그 성별 출생이 <see cref="RealNameMinBirths"/>명 이상인 이름, 무관(none)은 <see cref="IsRealName"/>(남녀 합).
    /// 2026-12-09 결정 1 안 A: 남녀 합으로 보면 여아 요청 1~3위에 주철(남 17·여 0)·선철(남 16)·해철(남 19), 여아 '수' 끝 3위 선수(남 16·여 0)가 지수(여 7,857) 위, 남아 '자' 끝 1위 유자(여 15·남 0)였다.
    /// 순서의 첫 열쇠에만 쓴다 — 거르지 않으니 자르기 전 후보 집합과 호출별 개수·빈 결과는 그대로다. 다만 상한(50개, any 는 자리마다 35개)에 걸린 호출은
    /// 상한 안에 드는 이름이 바뀔 수 있다(덤프에서 50개를 채운 3,706호출 중 540 — any 516·first 12·last 12). 문턱 10 은 결정 12 로 그대로.
    /// </summary>
    public static bool IsRealNameForGender(string name, string? gender)
    {
        var g = (gender ?? "none").Trim().ToLowerInvariant();
        if (g != "male" && g != "female") return IsRealName(name);
        // 문턱 0 으로 원자료를 받아 그 성별 수만 본다(NameCounts 의 기본 하한은 남녀 합 기준이다)
        if (NameGenderData.NameCounts(name, 0) is not { } c) return false;
        return (g == "male" ? c.m : c.f) >= RealNameMinBirths;
    }

    // 두음법칙 판정은 NamingPrinciples 로 옮겼다(2026-11-27 — 생성 경로 공용 거르기). 이 둘은 HanjaInput·테스트가 부르는 옛 이름이다.

    /// <summary>이름 첫 음절로 쓰면 두음법칙에 걸리는 음절인가 (룡·린·라·뢰 / 녀·뇨·뉴·니·녜) — <see cref="NamingPrinciples.ViolatesInitialDueum"/>.</summary>
    public static bool ViolatesInitialDueum(char syllable) => NamingPrinciples.ViolatesInitialDueum(syllable);

    /// <summary>두음 적용형 첫 음절 — <see cref="NamingPrinciples.ApplyInitialDueum"/>.</summary>
    public static char ApplyInitialDueum(char syllable) => NamingPrinciples.ApplyInitialDueum(syllable);

    /// <summary>
    /// 후보 카드의 한자 칩·뜻. 칩은 '字(그 글자가 맡은 음절의 훈 한 조각)'이다 — 필수 칩은 필수 음절, 짝 칩은 짝 음절의 독음으로
    /// <see cref="HanjaData.GlossForReading"/>(/name 카드·/evaluate 메모·이중 이름·희귀 성씨 칸과 같은 계약). 순서·개수는 그대로(first: 필수…, 짝 / last: 짝, 필수…).
    /// 옛 칩은 사전 훈 문자열 통째라 다른 독음의 훈(民 '백성 민, 잠잘 면'·亨 '형통할 형, 삶을 팽'·嘯 '휘파람 불 소, 꾸짖을 질')과
    /// 같은 독음의 무거운 부훈(勤 '근심할 근'·創 '다칠 창')이 이름 옆에 찍혔다(2026-12-08 이름 품질 — 덤프 상위 10 의 68,453/99,474줄 칩 글이 바뀜).
    /// 뜻(<see cref="RequiredCharCandidate.Meaning"/>)은 이름 순서로 음절마다 그 훈 한 조각을 ' + '로 잇는다 — 프런트 requiredCharMeaning 이 칩에서 짓는 뜻 줄과
    /// 같은 문자열이다(필수 음절에 한자가 없으면 '{음절}(한글)'). 화면 뜻 줄은 프런트가 짓기 때문에 화면 변화는 없고 API·덤프 일관성 몫이다
    /// (옛 뜻은 '필수 훈 통째, 짝 훈 통째'라 끝 자리 후보는 이름 순서와도 반대였다).
    /// 짝 음절을 한글로 두면(늘·별 — <paramref name="otherHanja"/> null) 짝 칩이 없고 그 자리 뜻은 '{음절}(한글)'이다.
    /// </summary>
    private static RequiredCharCandidate BuildCandidate(
        string name, string pos, string requiredChar,
        List<HanjaData.HanjaInfo> requiredShown,
        HanjaData.HanjaInfo? otherHanja,
        HanjaData.HanjaInfo? fixedHanja)
    {
        bool first = pos == "first";
        var reqSyl = name[first ? 0 : 1].ToString();
        var partnerSyl = name[first ? 1 : 0].ToString();

        static string Chip(HanjaData.HanjaInfo h, string syllable)
        {
            var g = HanjaData.GlossForReading(h.Meaning, syllable);
            return string.IsNullOrEmpty(g) ? h.Character : $"{h.Character}({g})";
        }

        var requiredChips = requiredShown.Select(h => Chip(h, reqSyl)).ToList();
        var otherChips = otherHanja == null ? new List<string>() : new List<string> { Chip(otherHanja, partnerSyl) };

        var hanjaOptions = new List<string>();
        if (first)
        {
            hanjaOptions.AddRange(requiredChips);
            hanjaOptions.AddRange(otherChips);
        }
        else
        {
            hanjaOptions.AddRange(otherChips);
            hanjaOptions.AddRange(requiredChips);
        }

        var reqPart = requiredShown.Count > 0
            ? HanjaData.GlossForReading(requiredShown[0].Meaning, reqSyl)
            : $"{reqSyl}(한글)";
        var partnerPart = otherHanja != null
            ? HanjaData.GlossForReading(otherHanja.Meaning, partnerSyl)
            : $"{partnerSyl}(한글)";
        var meaning = first ? $"{reqPart} + {partnerPart}" : $"{partnerPart} + {reqPart}";

        return new RequiredCharCandidate
        {
            Name = name,
            RequiredChar = requiredChar,
            Position = pos,
            HanjaOptions = hanjaOptions,
            Meaning = meaning,
            MeaningPhrase = NameMeaningPhrase.ForCard(name, first
                ? new[] { requiredShown.FirstOrDefault(), otherHanja }
                : new[] { otherHanja, requiredShown.FirstOrDefault() }),
            FixedHanja = fixedHanja?.Character
        };
    }

    /// <summary>
    /// 카드 한자 배정의 용신·희신·기신 — HarmonyEngine 과 같은 계산(요청 시각 포함 원국). 용신 서비스가 없거나 계산이 실패하면 셋 다 null(용신 없이 배정).
    /// </summary>
    private (string? Primary, string? Hee, string? Gi) CalculateYongshin(DateTime birthDate, TimeSpan? birthTime)
    {
        if (_yongshinService == null) return (null, null, null);
        try
        {
            var chart = _sajuService.CalculateChart(birthDate, birthTime);
            var y = _yongshinService.Calculate(chart);
            return (y.PrimaryYongshin, y.Heeshin, y.Gishin);
        }
        catch
        {
            return (null, null, null);
        }
    }

    private static double CalcPersonalizedScore(
        HanjaData.HanjaInfo h,
        List<string> lackingElements,
        List<string> strongElements,
        string gender, string tone)
    {
        double score = HanjaData.CalculateRelevanceScore(h);
        if (!string.IsNullOrEmpty(h.FiveElement))
        {
            if (lackingElements.Contains(h.FiveElement)) score += 350;
            else if (strongElements.Contains(h.FiveElement)) score -= 120;
        }
        if (gender == "male"   && h.GenderPref == HanjaData.GenderPreference.Male)   score += 160;
        if (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Female) score += 160;
        if (tone == "soft"   && h.TonePref == HanjaData.TonePreference.Soft)   score += 110;
        if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Strong) score += 110;
        if (tone == "soft"   && h.TonePref == HanjaData.TonePreference.Strong) score -= 80;
        if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft)   score -= 80;
        return score;
    }

    private static List<HanjaData.HanjaInfo> FilterGenderTone(
        List<HanjaData.HanjaInfo> list, string gender, string tone)
    {
        if (gender == "male")
            list = list.Where(h => h.GenderPref != HanjaData.GenderPreference.Female).ToList();
        else if (gender == "female")
            list = list.Where(h => h.GenderPref != HanjaData.GenderPreference.Male).ToList();
        if (tone == "soft")
            list = list.Where(h => h.TonePref != HanjaData.TonePreference.Strong).ToList();
        else if (tone == "strong")
            list = list.Where(h => h.TonePref != HanjaData.TonePreference.Soft).ToList();
        return list;
    }

    private static bool IsValidName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2) return false;
        return name.All(c => c >= 0xAC00 && c <= 0xD7A3);
    }
}
