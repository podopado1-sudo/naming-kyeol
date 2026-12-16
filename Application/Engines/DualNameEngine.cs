using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Application.Engines;

/// <summary>
/// 영어+한자 이중 이름 생성 엔진
/// 영어 이름의 한국어 음역 → 각 음절에 한자 배정 → 모든 음절에 쓸 수 있는 한자가 있는 이름만
///
/// 대표 한자(2026-10-28 안 1a, 사용자 승인): 같은 (이름, 출생일, 출생 시각, 성별)의 /evaluate 와 같은 글자 —
/// 요청의 출생일·출생 시각으로 용신을 한 번 계산하고 음절마다 <see cref="HanjaSelector.Select"/>(1순위 용신·희신·기신)로 고른다.
/// HarmonyEngine 이 SelectedHanja(= ScoringService.AssignedHanja)를 정하는 방식 그대로라 '이 이름 평가하기' 링크의 /evaluate·
/// 같은 응답의 /search standard 탭 카드와 한자가 같다. 사주 계산이 실패하면 HarmonyEngine 처럼 용신 없이 고른다.
/// 옛 규칙은 UsableByReading 을 Category 점수(덕목 3 > 자연 2 > 개념 1)로 다시 정렬해 첫 글자를 골라, weak 양보·빈출·성별·용신을 보지 않았다
/// (weak 글자를 대안이 있는데도 고른 음절 14/45 — 壇·備·赦·彼·何 등, /evaluate 와 다른 한자 1,210/1,272행 — 2026-10-28 조사).
/// </summary>
public class DualNameEngine : IDualNameEngine
{
    private static readonly HashSet<string> ForbiddenWords = new()
    {
        "바보", "멍청", "못난", "나쁜", "악", "흉", "죽", "병"
    };

    private readonly ISajuCalculationService _sajuCalculationService;
    private readonly IYongshinCalculationService _yongshinCalculationService;

    public DualNameEngine(
        ISajuCalculationService sajuCalculationService,
        IYongshinCalculationService yongshinCalculationService)
    {
        _sajuCalculationService = sajuCalculationService;
        _yongshinCalculationService = yongshinCalculationService;
    }

    public async Task<List<DualNameCandidate>> GenerateDualNamesAsync(
        string lastName,
        string? preferredEnglishName,
        DateTime birthDate,
        string gender,
        string tone,
        TimeSpan? birthTime = null)
    {
        var candidates = new List<DualNameCandidate>();
        // 앞뒤 공백은 떼고, 공백뿐이면 비운 것으로 — 지도는 영어 이름이 완전히 같아야 찾아서 ' Noah' 가 0개('지도에 없는 이름')였고,
        // '   ' 는 기본 목록 대신 빈 목록이었다(2026-12-14 점검). 화면은 보내기 전에 다듬지만 API 직접 호출·옛 화면도 같게
        preferredEnglishName = CleanEnglishName(preferredEnglishName);

        // ScoringService 와 같은 정규화 — 'Male'·' female' 같은 입력도 /evaluate 와 같은 성별로 고른다. 'none' 은 none 그대로
        // (링크의 /evaluate 도 성별 무관이면 성별을 빼므로 화면 일치가 우선 — 2026-10-28 결정)
        var normalizedGender = ScoringService.NormalizeGender(gender);
        var yongshin = CalculateYongshin(birthDate, birthTime);

        if (!string.IsNullOrEmpty(preferredEnglishName))
        {
            // 특정 영어 이름 지정
            var mappings = EnglishKoreanNameMap.FindByEnglishName(preferredEnglishName);
            foreach (var mapping in mappings)
            {
                foreach (var koreanName in mapping.Korean)
                {
                    var candidate = CreateCandidate(koreanName, mapping.English, normalizedGender, yongshin);
                    if (candidate != null)
                        candidates.Add(candidate);
                }
            }

            // 매핑에 없으면 직접 음역 시도
            if (candidates.Count == 0)
            {
                var directPhonetics = GenerateDirectPhonetics(preferredEnglishName);
                foreach (var phonetic in directPhonetics)
                {
                    var candidate = CreateCandidate(phonetic, preferredEnglishName, normalizedGender, yongshin);
                    if (candidate != null)
                        candidates.Add(candidate);
                }
            }
        }
        else
        {
            // 성별 기반으로 잘 맞는 이중 이름 추천 — 관문을 지난 후보를 모두 모은 뒤 출생 수 내림차순 → 지도 순서로 20개(2026-12-08 결정 11-1).
            // 옛 코드는 지도 파일 순서 앞 20개에서 멈춰 남아 1~3위가 필립·요한·피터, 여아 10개 중 6개가 3~4글자, 무관은 남자 이름 14/20 이었다
            var passed = new List<(DualNameCandidate Candidate, long Births)>(); // 지도 순서
            var mappings = EnglishKoreanNameMap.GetByGender(normalizedGender);
            foreach (var mapping in mappings)
            {
                foreach (var koreanName in mapping.Korean)
                {
                    // 이름 길이 필터 (성+이름이 3~4음절)
                    var totalLength = lastName.Length + koreanName.Length;
                    if (totalLength < 3 || totalLength > 5) continue;
                    // 우리가 골라 내놓는 목록이라 생성 경로 관문을 건다(2026-12-01 — 사용자가 넣은 영어 이름은 위 갈래라 거르지 않는다)
                    if (DefaultListRejectReason(lastName, koreanName, normalizedGender) != null) continue;

                    var candidate = CreateCandidate(koreanName, mapping.English, normalizedGender, yongshin);
                    if (candidate != null)
                        passed.Add((candidate, DefaultListBirths(koreanName)));
                }
            }
            candidates = passed
                .OrderByDescending(p => p.Births) // 안정 정렬 — 같은 값은 지도 순서 그대로
                .Take(DefaultListSize)
                .Select(p => p.Candidate)
                .ToList();
        }

        return await Task.FromResult(candidates);
    }

    /// <summary>영어 이름을 넣지 않은 기본 목록의 개수(옛 값 그대로).</summary>
    private const int DefaultListSize = 20;

    /// <summary>기본 목록 순서에 세는 출생 통계의 문턱 — 이보다 적으면 0(통계 없는 음역과 같은 자리).</summary>
    private const long DefaultListMinBirths = 20;

    /// <summary>
    /// 기본 목록 순서 열쇠(2026-12-08 결정 11-1, 사용자 '추천대로' — 결정-1208.md 11-1, 근거 DUAL[2]) — 그 한글 표기의 출생 수(남녀 합, 2008~2019 출생신고 통계),
    /// <see cref="DefaultListMinBirths"/>명 미만이거나 통계에 없으면 0. 같은 값은 지도 파일 순서. 거르기가 아니라 순서라 통계 없는 음역(소피아·올리비아·피터)도
    /// 자리가 남으면 뒤에 들어온다. 성별 무관 목록은 남녀 합으로 세어 유진·유나·이안·하나 … 처럼 남녀가 섞인다.
    /// </summary>
    private static long DefaultListBirths(string koreanName)
        => NameGenderData.NameCounts(koreanName, DefaultListMinBirths) is { } c ? c.m + c.f : 0;

    /// <summary>
    /// 낱말 표에 들어 있어도 이중 이름에서는 거르지 않는 음역 — 그 영어 이름의 유일한 표준 음역이다(조지 = George — '조지다' 속어로 부정 표에 있다).
    /// </summary>
    private static readonly HashSet<string> TransliterationExceptions = new(StringComparer.Ordinal) { "조지" };

    /// <summary>
    /// 영어 이름을 넣지 않은 기본 목록의 관문(2026-12-01 이름 품질 묶음) — 통과면 null. 기본 목록은 우리가 골라 내놓는 추천이라 다른 생성 경로처럼 거른다:
    ///  · word-name·negative-homophone — 생성 전용 낱말 표·부정 동음, 원형만: 미아(Mia — 迷兒). 조지는 예외. 두음 꼴은 보지 않는다 — 음역은 적힌 대로 읽어
    ///    두음이 일어나지 않는다(로사(Rosa)의 두음 꼴 '노사'가 낱말 표에 있다)
    ///  · forbidden·surname-boundary·full-name-* — 성 경계 금칙어·성 경계 손 표·성명 전체 표·두 글자 이상 금칙어(<see cref="NamingPrinciples.ChosenNameSurnameRejectReason"/>).
    ///    이름 안 한 글자 금칙어(피·화)는 음역에 대지 않는다(소피아·피터)
    ///  · child-surname — 성과 같은 첫 글자(이 + 이안·유 + 유나). 2026-12-11 까지 보지 않았는데, 출생 수 순서(결정 11-1)가 이이안·유유나를 1위로 올려 다른 생성 경로처럼 거른다
    ///  · old-generation — 끝 '자'(로자 — Rosa 는 로사가 남는다)
    ///  · opposite-gender — 출생 통계(20명 이상)가 있는 이름이 요청 성별과 반대로 뚜렷이 기울면(해리 845명 여 89% — 남아 목록에서 뺀다). 통계 없는 음역(필립)은 보지 않는다
    /// 사용자가 직접 넣은 영어 이름(미아를 원해서 Mia 를 넣은 경우)은 이 관문을 거치지 않는다.
    /// </summary>
    public static string? DefaultListRejectReason(string lastName, string koreanName, string gender)
    {
        if (!TransliterationExceptions.Contains(koreanName))
        {
            if (ForbiddenWordData.IsNegativeHomophoneName(koreanName)) return "negative-homophone";
            if (ForbiddenWordData.IsGeneratedWordName(koreanName)) return "word-name";
        }
        var surname = NamingPrinciples.ChosenNameSurnameRejectReason(lastName, koreanName, gender);
        if (surname != null) return surname;
        if (koreanName.EndsWith('자')) return "old-generation";
        if (gender is "male" or "female" && NameGenderData.NameCounts(koreanName) != null
            && NamingPrinciples.GenderLeanLabel(koreanName, gender) != null) return "opposite-gender";
        return null;
    }

    /// <summary>
    /// 요청 하나에 한 번 — HarmonyEngine.CalculateScoreWithBreakdownAsync 의 용신 계산과 같다(1순위 용신·희신·기신, 실패하면 모두 null).
    /// </summary>
    private (string? Primary, string? Hee, string? Gi) CalculateYongshin(DateTime birthDate, TimeSpan? birthTime)
    {
        try
        {
            var chart = _sajuCalculationService.CalculateChart(birthDate, birthTime);
            var y = _yongshinCalculationService.Calculate(chart);
            return (y.PrimaryYongshin, y.Heeshin, y.Gishin);
        }
        catch
        {
            // 사주·용신 계산 실패 → 용신 없이 인명 빈출/성별 기준으로만 선택(HarmonyEngine 과 같음)
            return (null, null, null);
        }
    }

    /// <summary>영어 이름 칸 다듬기 — 앞뒤 공백을 떼고, 남는 것이 없으면 null(기본 목록 갈래). 생성과 0개 까닭이 같은 값을 본다</summary>
    public static string? CleanEnglishName(string? preferredEnglishName)
        => string.IsNullOrWhiteSpace(preferredEnglishName) ? null : preferredEnglishName.Trim();

    /// <summary>
    /// 영어 이름을 넣었는데 후보가 0일 때 그 까닭(2026-12-02 결정 — /dual-name 이 'Daniel 의 한글 표기 다니엘의 엘 음절에 쓸 한자가 없어요'처럼
    /// 사실대로 알린다). 영어 이름이 비었으면 null. 엔진의 영어 이름 갈래와 같은 길을 따라간다 — 지도(<see cref="EnglishKoreanNameMap.FindByEnglishName"/>,
    /// 대소문자 무시)의 한글 표기 + 직접 음역(<see cref="GenerateDirectPhonetics"/>, 지금은 늘 빈 목록)마다 <see cref="TransliterationRejectReason"/>
    /// (<see cref="CreateCandidate"/> 의 관문 그대로). 표기가 하나도 없으면 not-in-map, 모든 표기에 까닭이 있으면 no-usable-transliteration.
    /// 통과하는 표기가 하나라도 있으면(그러면 후보가 0일 수 없다) null — 까닭을 지어내지 않는다.
    /// 후보가 있는지는 성별·출생일·시각과 무관하다(<see cref="TransliterationRejectReason"/> 주석) — 그래서 요청 값 없이 영어 이름만 받는다.
    /// </summary>
    public static DualNameEmptyReason? ExplainEmptyResult(string? preferredEnglishName)
    {
        preferredEnglishName = CleanEnglishName(preferredEnglishName);
        if (string.IsNullOrEmpty(preferredEnglishName)) return null;
        var transliterations = EnglishKoreanNameMap.FindByEnglishName(preferredEnglishName)
            .SelectMany(m => m.Korean)
            .Concat(GenerateDirectPhonetics(preferredEnglishName))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (transliterations.Count == 0)
            return new DualNameEmptyReason(DualNameEmptyReason.NotInMap, Array.Empty<DualTransliterationRejection>());

        var rejections = new List<DualTransliterationRejection>(transliterations.Count);
        foreach (var korean in transliterations)
        {
            var rejection = TransliterationRejectReason(korean);
            if (rejection == null) return null;
            rejections.Add(rejection);
        }
        return new DualNameEmptyReason(DualNameEmptyReason.NoUsableTransliteration, rejections);
    }

    /// <summary>
    /// 한글 음역 하나가 이중 이름 후보가 되지 못하는 까닭 — 통과면 null. <see cref="CreateCandidate"/> 가 이 함수를 관문으로 쓴다(검사 순서도 같다):
    ///  · too-short — 한 음절(존·폴·샘 — 이중 이름 후보는 두 음절 이상)
    ///  · forbidden-word — 엔진 금칙어(<see cref="ForbiddenWords"/>)가 든 표기(Words = 든 낱말, 지금 지도에는 없다)
    ///  · not-hangul — 한글 음절만이 아닌 표기(지금 지도에는 없다)
    ///  · no-hanja — 이름에 쓸 수 있는 한자(<see cref="HanjaSelector.HasUsableHanja"/> — 불용 아님·뜻 있음)가 없는 음절이 있다(Syllables = 그 음절, 나온 순서·겹침 없음).
    ///    다니엘의 엘·이든의 든·레오의 레처럼 사전 독음이 아닌 음절과, 에(曀·恚)처럼 글자가 모두 불용인 음절이 함께 든다.
    ///    <see cref="HanjaSelector.Select"/> 가 그 음절에 null 이나 뜻 없는 글자를 내는 것과 같은 판정이고 성별·용신과 무관하다(SelectForSyllable —
    ///    불용 아닌 뜻 있는 글자가 있으면 늘 그중 하나를 고른다). <c>DualNameEmptyReason1202Tests</c> 가 지도 전수 × 성별 × 출생일로 대조한다
    /// </summary>
    public static DualTransliterationRejection? TransliterationRejectReason(string koreanName)
    {
        if (string.IsNullOrEmpty(koreanName) || koreanName.Length < 2)
            return new DualTransliterationRejection(koreanName ?? string.Empty, DualTransliterationRejection.TooShort);

        var forbidden = ForbiddenWords.Where(f => koreanName.Contains(f)).OrderBy(f => koreanName.IndexOf(f, StringComparison.Ordinal)).ToList();
        if (forbidden.Count > 0)
            return new DualTransliterationRejection(koreanName, DualTransliterationRejection.ForbiddenWord, Words: forbidden);

        if (!koreanName.All(c => c >= 0xAC00 && c <= 0xD7A3))
            return new DualTransliterationRejection(koreanName, DualTransliterationRejection.NotHangul);

        var missing = koreanName.Select(c => c.ToString())
            .Where(s => !HanjaSelector.HasUsableHanja(s))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (missing.Count > 0)
            return new DualTransliterationRejection(koreanName, DualTransliterationRejection.NoHanja, Syllables: missing);

        return null;
    }

    /// <summary>
    /// 한국어 음역에서 한자 배정을 찾아 DualNameCandidate 생성
    /// </summary>
    private static DualNameCandidate? CreateCandidate(
        string koreanName, string englishName, string gender,
        (string? Primary, string? Hee, string? Gi) yongshin)
    {
        // 길이·금칙어·한글·음절마다 쓸 한자 — 0개일 때 화면이 알리는 까닭(ExplainEmptyResult)과 같은 판정
        if (TransliterationRejectReason(koreanName) != null)
            return null;

        // 음절마다 HanjaSelector.Select — /evaluate 배정(ScoringService.AssignedHanja)과 같은 함수·같은 인자.
        // 이름에 쓸 수 있는 글자(IsUsableNameHanja — 불용 아님·뜻 있음)가 없는 음절(에 = 曀·恚 모두 불용, 순우리말·외래 음절 레·클·스 등)이
        // 하나라도 있으면 이 이름은 한자 이중 이름으로 부적합 — 옛 규칙(UsableByReading 이 빈 음절)과 같은 탈락이다:
        // Select 는 그런 음절에 null 이나 뜻 없는 글자(사전에 뜻 있는 글자가 아예 없는 음절)만 낸다. 그런 음절은 위 관문(no-hanja)이 먼저 거르니
        // 아래 검사는 안전망이다(관문과 Select 가 갈라지면 DualNameEmptyReason1202Tests 가 실패한다).
        var selected = HanjaSelector.Select(koreanName, gender, yongshin.Primary, yongshin.Hee, yongshin.Gi);
        if (selected.Count != koreanName.Length || selected.Any(h => h == null || !HanjaSelector.IsUsableNameHanja(h)))
            return null;

        var hanjaChars = new List<string>(selected.Count);
        var meaningParts = new List<string>(selected.Count);
        for (int i = 0; i < selected.Count; i++)
        {
            var h = selected[i]!;
            hanjaChars.Add(h.Character);
            // 그 음절 독음의 훈 하나만(RecommendationService.BuildCardMeaning·ExplanationEngine 과 같은 규칙) — 옛 값은 Meaning 전체라
            // 다른 독음 훈까지 실렸다(이삭 削 '깎을 삭, 채지 소, 칼집 초'). 결과에 '·'·'+' 가 없어 프런트 parseHanjaMeaning(/[+·]/)이 음절마다 한 칸으로 자른다
            var gloss = HanjaData.GlossForReading(h.Meaning, koreanName[i].ToString());
            meaningParts.Add(gloss.Length > 0 ? gloss : h.Character);
        }

        return new DualNameCandidate
        {
            KoreanName = koreanName,
            EnglishEquivalent = englishName,
            HanjaCharacters = hanjaChars,
            HanjaMeaning = string.Join(" + ", meaningParts),
            MeaningPhrase = NameMeaningPhrase.ForCard(koreanName, selected)
        };
    }

    /// <summary>
    /// 영어 이름의 직접 음역 시도 (매핑 테이블에 없는 경우)
    /// 간단한 영한 음역 규칙 적용. 0개일 때의 까닭(<see cref="ExplainEmptyResult"/>)도 이 목록을 본다 — 음역을 만들게 되면 지도에 없는 이름이
    /// 'not-in-map' 대신 그 표기의 까닭으로 설명된다
    /// </summary>
    private static List<string> GenerateDirectPhonetics(string englishName)
    {
        // 기본적인 음역 - 실제로는 더 정교한 알고리즘 필요
        // 여기서는 매핑 테이블 외의 이름은 빈 목록 반환
        return new List<string>();
    }
}

/// <summary>
/// 영어 이름을 넣었는데 이중 이름 후보가 0일 때의 까닭(<see cref="DualNameEngine.ExplainEmptyResult"/>, 2026-12-02).
/// Code = <see cref="NotInMap"/>(영한 음역 지도에 없는 영어 이름 — Ella·Aiden) 또는 <see cref="NoUsableTransliteration"/>(한글 표기마다 아래 까닭 — Daniel 다니엘 '엘').
/// </summary>
public sealed record DualNameEmptyReason(string Code, IReadOnlyList<DualTransliterationRejection> Transliterations)
{
    public const string NotInMap = "not-in-map";
    public const string NoUsableTransliteration = "no-usable-transliteration";
}

/// <summary>한글 표기 하나가 후보가 되지 못한 까닭(<see cref="DualNameEngine.TransliterationRejectReason"/>) — Code 는 아래 상수 넷 중 하나</summary>
public sealed class DualTransliterationRejection
{
    public const string TooShort = "too-short";
    public const string ForbiddenWord = "forbidden-word";
    public const string NotHangul = "not-hangul";
    public const string NoHanja = "no-hanja";

    public DualTransliterationRejection(string korean, string code,
        IReadOnlyList<string>? Syllables = null, IReadOnlyList<string>? Words = null)
    {
        Korean = korean;
        Code = code;
        this.Syllables = Syllables ?? Array.Empty<string>();
        this.Words = Words ?? Array.Empty<string>();
    }

    /// <summary>후보가 되지 못한 한글 표기(다니엘)</summary>
    public string Korean { get; }

    public string Code { get; }

    /// <summary>no-hanja 일 때 쓸 한자가 없는 음절(나온 순서·겹침 없음), 그 밖에는 빈 목록</summary>
    public IReadOnlyList<string> Syllables { get; }

    /// <summary>forbidden-word 일 때 표기에 든 엔진 금칙어(표기 안 위치 순), 그 밖에는 빈 목록</summary>
    public IReadOnlyList<string> Words { get; }
}
