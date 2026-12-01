using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Application.Engines;

/// <summary>
/// 쌍둥이/형제 이름 세트 생성 엔진.
///
/// 2026-12-01 이름 품질 묶음(ranking K1~K3)에서 다시 짰다.
/// <list type="bullet">
/// <item>K1 — 세트의 이름은 모두 실명(출생 통계 <see cref="RealNameMinBirths"/>명 이상, <see cref="NameGenderData"/>)이다. 옛 엔진은 개인화 점수 상위 독음을
///   이어 붙여 하철(지하철)·윤사·우숙·원조·원사 같은 실명 0명 이름이 세트에 들었다(11/30 덤프 297호출 서로 다른 이름 77개, 실명 아닌 줄 5.2%).</item>
/// <item>K2 — 성씨마다 다시 매긴다. 이름 점수(<see cref="NameScore"/>)의 36%가 성과 이름의 이음(성 끝소리 ↔ 이름 첫소리 <see cref="NamingPrinciples.EvalSurnameFlow"/>,
///   성 ↔ 이름 첫 음절의 음령오행·초성 겹침)이고, 성 경계 낱말·성명 전체 표는 공용 관문(<see cref="NamingPrinciples.CompletedNameRejectReason"/> →
///   SurnameRejectReason)이 거른다. 옛 점수는 한자 관련도(수천 점)가 성씨 연음(250점)을 덮어 89성의 상위 세트가 김과 평균 87% 같았다.
///   같은 입력이면 같은 결과다(모든 정렬의 마지막 기준이 Ordinal).</item>
/// <item>K3 — 테마 문장은 화면에 보이는 배정 한자의 사실이다. 공유의미·공유톤은 세트의 모든 이름·모든 음절의 배정 한자(<see cref="HanjaSelector.Select"/> —
///   ScoringService·HarmonyEngine 과 같은 용신 배정)가 같은 뜻 갈래(자연·덕목·개념)·같은 톤일 때만 만들고, 출생 시각을 몰라도 참이도록 하루의
///   모든 시각(15분 간격)에서 나올 수 있는 용신 조합마다 확인한다. 옛 엔진은 독음별 내부 대표 글자의 영문 갈래('NATURE')를 적어,
///   카드의 佑正·允珠 아래에 '자연 의미'가 붙었다(344줄). 세트 안에서 같은 한자를 쓰는 것은 막지 않는다(공유글자 세트는 돌림자다).</item>
/// </list>
/// 패턴: 공유글자(첫/끝 음절이 같은 실명), 공유의미(배정 한자 뜻 갈래), 공유톤(배정 한자 톤).
/// CoherenceScore = 세트 이름 점수 평균(0~80) + 고르기 보너스(0~20).
/// </summary>
public class TwinNameEngine : ITwinNameEngine
{
    private readonly ISajuCalculationService _sajuService;
    private readonly IYongshinCalculationService? _yongshinService;

    /// <param name="yongshinService">용신 서비스 — 있으면 배정 한자를 ScoringService(조화 엔진)와 같은 용신 배정으로 구한다. 없으면(옛 1인자 생성·테스트) 용신 없이.</param>
    public TwinNameEngine(ISajuCalculationService sajuService, IYongshinCalculationService? yongshinService = null)
    {
        _sajuService = sajuService;
        _yongshinService = yongshinService;
    }

    /// <summary>세트에 넣는 실명의 출생 통계 하한(2008~2019 출생신고 합) — 부모 기반 짝 글자(<see cref="RealNamePartners"/>)와 같은 기준.</summary>
    public const long RealNameMinBirths = 20;

    /// <summary>엔진이 내는 세트 수 상한 — 서비스(TwinNameService)가 모든 이름을 채점한 뒤 조화도 순으로 10세트를 고른다.</summary>
    public const int MaxSets = 15;

    /// <summary>한 이름이 엔진 결과 세트에 나올 수 있는 최대 횟수(서비스의 MaxSetsPerName 과 같은 값).</summary>
    public const int MaxSetsPerName = 2;

    /// <summary>
    /// 공유글자 세트 상한(첫 음절·끝 음절 각각) — 둘을 합쳐 8 이라 서비스가 고르는 10세트에 공유의미·공유톤 세트가 있으면 둘 이상 남는다.
    /// 실명 공유글자 세트는 조화도가 높게 나와(같은 음절 안에서 점수 상위 둘을 짝짓는다) 상한이 10 이면 10세트가 모두 공유글자였다.
    /// </summary>
    private const int MaxFirstCharSets = 4;
    private const int MaxLastCharSets = 4;
    private const int MaxMeaningSets = 5;
    private const int MeaningSetsPerCategory = 2;
    private const int ToneSetsPerTone = 1;

    /// <summary>내지 않는 세트의 조화도 — 화면이 '조화도가 낮아요'로 적는 구간(55 미만). 이만한 세트가 하나도 없으면 가장 나은 것을 그대로 낸다.</summary>
    public const int MinCoherence = 55;

    /// <summary>뜻 갈래(HanjaInfo.Category) — 테마 문장에 그대로 적는 한글 이름. '기타'는 세트를 만들지 않는다.</summary>
    public static readonly IReadOnlyList<string> MeaningCategories = new[] { "자연", "덕목", "개념" };

    public async Task<List<TwinNameSet>> GenerateTwinSetsAsync(
        string lastName,
        DateTime birthDate,
        string gender,
        string tone,
        int childCount,
        List<string>? existingSiblingNames)
    {
        childCount = Math.Clamp(childCount, 2, 3);
        // 아래 비교가 모두 소문자 리터럴이다 — 'Female'·'Strong' 으로 와도 성별·톤이 빠지지 않게(필수 글자 엔진과 같은 정규화)
        gender = (gender ?? "none").Trim().ToLowerInvariant();
        tone = (tone ?? "neutral").Trim().ToLowerInvariant();
        // 아래는 male·female 만 따로 본다 — 그 밖의 값은 none 으로 접어 배정 한자 캐시 키가 요청 문자열마다 늘지 않게(배정도 같은 Neutral 이다)
        if (gender is not ("male" or "female")) gender = "none";
        lastName ??= string.Empty;

        // 1. 사주 → 부족/강한 오행(개인화 점수), 용신 조합(배정 한자)
        var sajuChart = _sajuService.CalculateChart(birthDate);
        var lacking = sajuChart.MissingElements ?? new List<string>();
        var strong = sajuChart.FiveElementCount
            .Where(kv => kv.Value >= 2).Select(kv => kv.Key).ToList();
        var scenarios = YongshinScenarios(birthDate);

        // 2. 실명 후보 — 공용 관문 + 배정 한자(모든 용신 조합에서 쓸 수 있는 글자, 요청 성별·톤과 반대 아님)
        var candidates = BuildCandidates(lastName, gender, tone, scenarios, lacking, strong, existingSiblingNames);

        // 3. 세트 — 테마마다 후보 세트를 만들고 조화도 순으로 고른다
        var sets = new List<BuiltSet>();
        sets.AddRange(SharedCharSets(candidates, childCount, first: true));
        sets.AddRange(SharedCharSets(candidates, childCount, first: false));
        sets.AddRange(SharedMeaningSets(candidates, childCount));
        sets.AddRange(SharedToneSets(candidates, childCount, tone));

        return await Task.FromResult(PickSets(DistinctBuilt(sets)));
    }

    // ═══════════════════════════════════════════════════════════════
    // 후보 — 실명 + 공용 관문 + 배정 한자
    // ═══════════════════════════════════════════════════════════════

    /// <summary>세트 후보 이름 하나 — 점수(0~1, 성씨마다 다름)와 용신 조합별 배정 한자(음절 순서).</summary>
    public sealed record TwinCandidate(string Name, double Score, IReadOnlyList<IReadOnlyList<HanjaData.HanjaInfo>> Assigned);

    private static readonly Lazy<IReadOnlyList<(string Name, long Births, double FemaleRatio)>> RealNamePoolLazy = new(() =>
        NameGenderData.DistinctiveNames(RealNameMinBirths, long.MaxValue)
            .Select(x => (x.name, Births: x.m + x.f, FemaleRatio: (x.m + x.f) == 0 ? 0.5 : (double)x.f / (x.m + x.f)))
            .OrderBy(x => x.name, StringComparer.Ordinal)
            .ToList());

    /// <summary>실명 2음절 이름(출생 <see cref="RealNameMinBirths"/>명 이상) — Ordinal 순.</summary>
    public static IReadOnlyList<(string Name, long Births, double FemaleRatio)> RealNamePool() => RealNamePoolLazy.Value;

    private static List<TwinCandidate> BuildCandidates(
        string lastName, string gender, string tone,
        IReadOnlyList<(string? P, string? H, string? G)> scenarios,
        List<string> lacking, List<string> strong,
        List<string>? existingSiblings)
    {
        var siblings = new HashSet<string>(existingSiblings?.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim())
            ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        HanjaData.HanjaInfo? Assign(char syllable, int scenario)
        {
            var (p, hee, gi) = scenarios[scenario];
            return AssignedHanja(syllable, gender, p, hee, gi);
        }

        var pool = RealNamePool();
        var passes = GatePasses(lastName, gender);
        var result = new List<TwinCandidate>();
        for (int i = 0; i < pool.Count; i++)
        {
            var (name, births, femaleRatio) = pool[i];
            if (!passes[i] || siblings.Contains(name)) continue;

            var assigned = new List<IReadOnlyList<HanjaData.HanjaInfo>>(scenarios.Count);
            bool ok = true;
            for (int s = 0; s < scenarios.Count && ok; s++)
            {
                var row = new List<HanjaData.HanjaInfo>(name.Length);
                foreach (var syllable in name)
                {
                    var h = Assign(syllable, s);
                    // 카드의 '한자 뜻' 줄이 늘 두 글자가 되게 — 쓸 수 있는 한자가 없는 음절(봄·빛)이 든 이름은 넣지 않는다(옛 엔진도 한자 독음으로만 지었다)
                    if (h == null || !HanjaSelector.IsUsableNameHanja(h) || OppositeGender(h, gender) || OppositeTone(h, tone)) { ok = false; break; }
                    row.Add(h);
                }
                assigned.Add(row);
            }
            if (!ok) continue;

            result.Add(new TwinCandidate(name, NameScore(lastName, name, births, femaleRatio, assigned[0], lacking, strong, gender, tone), assigned));
        }
        return result;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string LastName, string Gender), bool[]> GateCache = new();

    /// <summary>캐시에 두는 (성, 성별) 수 — 넘으면 비우고 다시 쌓는다(성은 한글 1~2음절로 검사된 값이라 실제로는 수백 가지).</summary>
    private const int GateCacheLimit = 1024;

    /// <summary>
    /// 실명 풀(<see cref="RealNamePool"/>) 자리마다 공용 관문을 지나는가 — 유행 이름(<see cref="NamingPrinciples.IsTrendyName"/>)이 아니고
    /// <see cref="NamingPrinciples.CompletedNameRejectReason"/>(성과 같은 첫 글자, 금칙어 — 이름 안·성 경계, 두음, 생활어, 부정 동음, 생성 전용 낱말, '-자',
    /// 어색한 짝, 반대 성별 — 2026-11-27 BE-4, 다른 생성 경로와 같은 관문)가 null 인 이름. 6,300여 이름을 요청마다 보면 30ms 넘게 걸려
    /// (성, 성별)마다 한 번만 구해 둔다 — 관문은 성·이름·성별과 시작 때 읽은 표만 보는 순수 함수다.
    /// </summary>
    private static bool[] GatePasses(string lastName, string gender)
    {
        if (GateCache.Count > GateCacheLimit) GateCache.Clear();
        return GateCache.GetOrAdd((lastName, gender), key =>
        {
            var pool = RealNamePool();
            var passes = new bool[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                var name = pool[i].Name;
                passes[i] = !NamingPrinciples.IsTrendyName(name)
                    && NamingPrinciples.CompletedNameRejectReason(key.LastName, name, key.Gender) == null;
            }
            return passes;
        });
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(char, string, string?, string?, string?), HanjaData.HanjaInfo?> AssignCache = new();

    /// <summary>
    /// 음절 하나의 배정 한자 = <see cref="HanjaSelector.Select"/>(음절, 성별, 용신·희신·기신)[0] — Select 는 음절마다 따로 고르므로(다른 음절을 보지 않는다) 이름의 배정과 같다.
    /// Select 는 부를 때마다 사전 전체(9,105자)를 훑어(FindByReading) 실명 풀 음절 340여 개 × 용신 조합을 요청마다 구하면 200ms 가 넘었다 —
    /// 사전은 시작 때 한 번 읽고 바뀌지 않으므로 (음절, 성별, 용신 조합)마다 한 번만 구해 둔다(조합은 성별 3 × 실제 용신 조합 수십 가지로 닫혀 있다).
    /// </summary>
    public static HanjaData.HanjaInfo? AssignedHanja(char syllable, string gender, string? primary, string? hee, string? gi)
        => AssignCache.GetOrAdd((syllable, gender, primary, hee, gi),
            k => HanjaSelector.Select(k.Item1.ToString(), k.Item2, k.Item3, k.Item4, k.Item5)[0]);

    /// <summary>요청 성별과 반대인 한자(옛 엔진의 FilterGenderTone 과 같은 기준 — 배정은 대안이 있으면 반대 성별 글자를 고르지 않는다).</summary>
    private static bool OppositeGender(HanjaData.HanjaInfo h, string gender) =>
        (gender == "male" && h.GenderPref == HanjaData.GenderPreference.Female)
        || (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Male);

    private static bool OppositeTone(HanjaData.HanjaInfo h, string tone) =>
        (tone == "soft" && h.TonePref == HanjaData.TonePreference.Strong)
        || (tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft);

    /// <summary>
    /// 배정 한자를 고를 용신 조합(주 용신·희신·기신) — 첫째는 출생 시각 없는 원국(/twin 기본·/search), 나머지는 같은 날 하루의 모든 시각(15분 간격)에서 나오는 조합.
    /// 카드 한자는 ScoringService 가 요청의 출생 시각으로 고르므로, 테마 문장(공유의미·공유톤)은 이 모든 조합에서 참인 세트에만 붙인다.
    /// 용신 서비스가 없으면 용신 없는 한 조합.
    /// </summary>
    private IReadOnlyList<(string? P, string? H, string? G)> YongshinScenarios(DateTime birthDate)
    {
        var list = new List<(string? P, string? H, string? G)>();
        if (_yongshinService != null)
        {
            void Add(TimeSpan? time)
            {
                try
                {
                    var y = _yongshinService.Calculate(_sajuService.CalculateChart(birthDate, time));
                    var t = (y.PrimaryYongshin, y.Heeshin, y.Gishin);
                    if (!list.Contains(t)) list.Add(t);
                }
                catch { /* 그 시각의 원국을 못 구하면 건너뛴다(조화 엔진도 용신 없이 배정한다) */ }
            }
            Add(null);
            for (int minute = 0; minute < 24 * 60; minute += 15) Add(TimeSpan.FromMinutes(minute));
        }
        if (list.Count == 0) list.Add((null, null, null));
        return list;
    }

    // ═══════════════════════════════════════════════════════════════
    // 이름 점수 (0~1) — 성씨 이음 36% · 이름 안 소리 26% · 개인화 14% · 실명 정착 14% · 성별 10%
    // ═══════════════════════════════════════════════════════════════

    private const double WSurnameFlow = 0.20, WSurnameOhaeng = 0.10, WSurnameInitial = 0.06;
    private const double WOhaeng = 0.12, WRhythm = 0.08, WInitial = 0.06;
    private const double WPersonal = 0.14, WPopularity = 0.14, WGender = 0.10;

    /// <summary>실명 정착도가 다 차는 출생 수 — 20명(0)에서 1,000명(1)까지 로그로 오른다(그 위는 1, 유행 이름 표는 따로 거른다).</summary>
    private const double PopularityFullBirths = 1000;

    /// <summary>
    /// 이름 하나의 점수(0~1). 성씨에 따라 달라지는 몫이 36%다 — 성 끝소리 ↔ 이름 첫소리(EvalSurnameFlow — 김 + 우정 '기무정' 연음 1.0, 김 + 강X 경음화 0.45),
    /// 성 ↔ 이름 첫 음절 음령오행(EvalOhaengSynergy — 조화 점수의 발음오행과 같은 상생·상극), 성 ↔ 이름 첫 음절 초성 겹침(김 + 강X).
    /// 나머지는 옛 점수의 이름 안 소리(음령오행·받침 리듬·초성 다양성 — 같은 함수), 배정 한자의 개인화(부족 오행·성별·톤), 실명 정착도(출생 수), 이름 성별 비.
    /// </summary>
    public static double NameScore(
        string lastName, string name, long births, double femaleRatio,
        IReadOnlyList<HanjaData.HanjaInfo> baseHanja,
        List<string> lacking, List<string> strong, string gender, string tone)
    {
        string first = name[..1], second = name[1..];
        string surnameTail = string.IsNullOrEmpty(lastName) ? string.Empty : lastName[^1].ToString();

        double surnameFlow = NamingPrinciples.EvalSurnameFlow(lastName, name);
        double surnameOhaeng = surnameTail.Length == 0 ? 0.5 : NamingPrinciples.EvalOhaengSynergy(surnameTail, first);
        double surnameInitial = surnameTail.Length == 0 ? 0.5 : NamingPrinciples.EvalInitialDiversity(surnameTail, first);

        double ohaeng = NamingPrinciples.EvalOhaengSynergy(first, second);
        double rhythm = NamingPrinciples.EvalRhythm(first, second);
        double initial = NamingPrinciples.EvalInitialDiversity(first, second);

        double personal = baseHanja.Count == 0 ? 0.5 : baseHanja.Average(h => PersonalFit(h, lacking, strong, gender, tone));
        double popularity = Math.Clamp(
            (Math.Log10(Math.Max(1, births)) - Math.Log10(RealNameMinBirths)) / (Math.Log10(PopularityFullBirths) - Math.Log10(RealNameMinBirths)), 0, 1);
        double genderFit = gender switch
        {
            "female" => femaleRatio,
            "male" => 1 - femaleRatio,
            _ => 1.0,
        };

        return WSurnameFlow * surnameFlow + WSurnameOhaeng * surnameOhaeng + WSurnameInitial * surnameInitial
            + WOhaeng * ohaeng + WRhythm * rhythm + WInitial * initial
            + WPersonal * personal + WPopularity * popularity + WGender * genderFit;
    }

    /// <summary>배정 한자 한 글자의 개인화(0~1) — 사주에 부족한 오행 1·많은 오행 0·그 밖 0.5(60%), 요청 성별(20%)·톤(20%)과 같으면 1·중립 0.5.</summary>
    private static double PersonalFit(HanjaData.HanjaInfo h, List<string> lacking, List<string> strong, string gender, string tone)
    {
        double element = string.IsNullOrEmpty(h.FiveElement) ? 0.5
            : lacking.Contains(h.FiveElement) ? 1.0
            : strong.Contains(h.FiveElement) ? 0.0
            : 0.5;
        double g = (gender == "male" && h.GenderPref == HanjaData.GenderPreference.Male)
                   || (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Female) ? 1.0 : 0.5;
        double t = (tone == "soft" && h.TonePref == HanjaData.TonePreference.Soft)
                   || (tone == "strong" && h.TonePref == HanjaData.TonePreference.Strong) ? 1.0 : 0.5;
        return 0.6 * element + 0.2 * g + 0.2 * t;
    }

    /// <summary>점수 높은 순, 같으면 이름 Ordinal — 같은 입력에 같은 순서.</summary>
    private static IOrderedEnumerable<TwinCandidate> ByScore(IEnumerable<TwinCandidate> candidates)
        => candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Name, StringComparer.Ordinal);

    // ═══════════════════════════════════════════════════════════════
    // 패턴 1 — 공유글자 (첫 음절 또는 끝 음절이 같은 실명)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>만든 세트 — 고르기에 쓰는 이름 점수 평균(반올림 전)과 갈래(첫글자·끝글자·의미·톤)를 함께 든다.</summary>
    private sealed record BuiltSet(TwinNameSet Set, double Mean, string Kind);

    private static IEnumerable<BuiltSet> SharedCharSets(List<TwinCandidate> candidates, int childCount, bool first)
    {
        int at = first ? 0 : 1;
        foreach (var group in candidates.GroupBy(c => c.Name[at]).OrderBy(g => g.Key))
        {
            var picked = ByScore(group).Take(childCount).ToList();
            if (picked.Count < childCount) continue;
            yield return BuildSet(picked, "공유글자",
                first ? $"'{group.Key}' 첫글자를 공유하는 이름 세트" : $"'{group.Key}' 끝글자를 공유하는 이름 세트",
                first ? "first" : "last");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 패턴 2 — 공유의미 (배정 한자의 뜻 갈래가 모두 같다)
    // ═══════════════════════════════════════════════════════════════

    private static IEnumerable<BuiltSet> SharedMeaningSets(List<TwinCandidate> candidates, int childCount)
    {
        foreach (var category in MeaningCategories)
        {
            var eligible = ByScore(candidates.Where(c => c.Assigned.All(row => row.All(h => h.Category == category)))).ToList();
            for (int i = 0; i < MeaningSetsPerCategory && (i + 1) * childCount <= eligible.Count; i++)
                yield return BuildSet(eligible.Skip(i * childCount).Take(childCount).ToList(), "공유의미",
                    $"'{category}' 의미를 공유하는 이름 세트", "meaning");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 패턴 3 — 공유톤 (배정 한자의 톤이 모두 같다 — Soft/Strong)
    // ═══════════════════════════════════════════════════════════════

    private static IEnumerable<BuiltSet> SharedToneSets(List<TwinCandidate> candidates, int childCount, string tone)
    {
        var tones = new[]
        {
            (Tone: HanjaData.TonePreference.Soft, Label: "부드러운 톤", Skip: tone == "strong"),
            (Tone: HanjaData.TonePreference.Strong, Label: "강한 톤", Skip: tone == "soft"),
        };
        foreach (var (tonePref, label, skip) in tones)
        {
            if (skip) continue; // 요청 톤과 반대 톤 세트는 만들지 않는다(옛 엔진은 반대 톤 글자를 풀에서 뺐다)
            var eligible = ByScore(candidates.Where(c => c.Assigned.All(row => row.All(h => h.TonePref == tonePref)))).ToList();
            for (int i = 0; i < ToneSetsPerTone && (i + 1) * childCount <= eligible.Count; i++)
                yield return BuildSet(eligible.Skip(i * childCount).Take(childCount).ToList(), "공유톤",
                    $"{label} 공유 — 같은 톤의 이름 세트", "tone");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 세트 빌드·고르기
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// 세트의 CoherenceScore = 이름 점수 평균을 0~80 으로(점수 0.5 → 0, 1.0 → 80) + 고르기 보너스(점수 표준편차 0 → 20, 0.05 이상 → 0).
    /// </summary>
    private static BuiltSet BuildSet(List<TwinCandidate> names, string theme, string description, string kind)
    {
        double mean = names.Average(n => n.Score);
        double stddev = Math.Sqrt(names.Average(n => Math.Pow(n.Score - mean, 2)));
        int normalized = (int)Math.Round(Math.Clamp((mean - 0.5) / 0.5, 0, 1) * 80);
        int consistency = (int)Math.Round(Math.Clamp(20 - stddev * 400, 0, 20));
        return new BuiltSet(new TwinNameSet
        {
            Theme = theme,
            ThemeDescription = description,
            Names = names.Select(n => n.Name).ToList(),
            CoherenceScore = Math.Clamp(normalized + consistency, 0, 100),
        }, mean, kind);
    }

    /// <summary>세 테마의 우선순위 — 같은 세트가 둘 이상의 테마에서 나오면 앞선 테마를 남긴다(공유글자가 세트의 공통점을 가장 분명히 말한다).</summary>
    private static int ThemeRank(string theme) => theme switch { "공유글자" => 0, "공유의미" => 1, "공유톤" => 2, _ => 3 };

    private static string SetKey(TwinNameSet s) => string.Join("|", s.Names.OrderBy(n => n, StringComparer.Ordinal));

    /// <summary>
    /// 이름 구성이 같은 세트(순서 무관 — 윤치/윤지 와 윤지/윤치)를 하나만 남긴다: 조화도(CoherenceScore)가 높은 쪽, 같으면 공유글자 &gt; 공유의미 &gt; 공유톤.
    /// 세 생성기 결과를 이어 붙여 조화도로만 정렬해, 10세트 가운데 1·2번째가 같은 세트였다(11/26 버그 조사 ENG-08). 결과는 조화도 내림차순(안정 정렬).
    /// </summary>
    public static List<TwinNameSet> DistinctSets(IEnumerable<TwinNameSet> sets)
        => DistinctBuilt(sets.Select(s => new BuiltSet(s, 0, ""))).Select(b => b.Set).ToList();

    /// <summary>
    /// <see cref="DistinctSets"/> 와 같은 규칙 — 남은 세트는 조화도 내림차순, 같으면 이름 점수 평균(반올림 전) 내림차순·테마 순·세트 이름 Ordinal
    /// (같은 입력에 같은 순서, 성씨마다 다른 점수가 정수 조화도의 동점을 가른다).
    /// </summary>
    private static List<BuiltSet> DistinctBuilt(IEnumerable<BuiltSet> sets)
        => sets
            .Select((b, i) => (b, i))
            .OrderByDescending(x => x.b.Set.CoherenceScore)
            .ThenBy(x => ThemeRank(x.b.Set.Theme))
            .ThenBy(x => x.i)
            .GroupBy(x => SetKey(x.b.Set))
            .Select(g => g.First())
            .OrderByDescending(x => x.b.Set.CoherenceScore)
            .ThenByDescending(x => x.b.Mean)
            .ThenBy(x => ThemeRank(x.b.Set.Theme))
            .ThenBy(x => SetKey(x.b.Set), StringComparer.Ordinal)
            .ThenBy(x => x.i)
            .Select(x => x.b)
            .ToList();

    /// <summary>
    /// 정렬된 세트에서 앞에서부터 고른다(탐욕): 한 이름은 <see cref="MaxSetsPerName"/> 세트까지, 갈래마다 상한(첫글자 4·끝글자 4·의미 5 — 톤은 톤마다 하나만 만든다),
    /// 조화도 <see cref="MinCoherence"/> 이상(그런 세트가 없으면 가리지 않는다), 모두 <see cref="MaxSets"/> 세트까지.
    /// 서비스가 이 세트의 이름을 모두 채점하므로 상한이 곧 채점 비용이다(옛 엔진은 17세트).
    /// </summary>
    private static List<TwinNameSet> PickSets(List<BuiltSet> ordered)
    {
        var picked = PickSets(ordered, MinCoherence);
        return picked.Count > 0 ? picked : PickSets(ordered, 0);
    }

    private static List<TwinNameSet> PickSets(List<BuiltSet> ordered, int minCoherence)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        var perKind = new Dictionary<string, int>(StringComparer.Ordinal);
        var picked = new List<TwinNameSet>();
        foreach (var b in ordered)
        {
            if (picked.Count >= MaxSets) break;
            if (b.Set.CoherenceScore < minCoherence) continue;
            int cap = b.Kind switch { "first" => MaxFirstCharSets, "last" => MaxLastCharSets, "meaning" => MaxMeaningSets, _ => int.MaxValue };
            if (perKind.GetValueOrDefault(b.Kind) >= cap) continue;
            if (b.Set.Names.Any(n => used.GetValueOrDefault(n) >= MaxSetsPerName)) continue;
            perKind[b.Kind] = perKind.GetValueOrDefault(b.Kind) + 1;
            foreach (var n in b.Set.Names) used[n] = used.GetValueOrDefault(n) + 1;
            picked.Add(b.Set);
        }
        return picked;
    }
}
