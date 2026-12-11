using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-09 결정 3 안 S — 필수 글자 카드의 짝 음절 한자와 필수 음절 첫 칩 = 같은 이름·출생일·시각·성별의 /evaluate 배정
/// (ScoringService.AssignedHanja — 이중 이름 안 1a·부모 family-meaning 과 같은 계약). 옛 카드는 개인화 점수로 짝 한자를 골라 '상세 보기'의 /evaluate 와
/// 37날짜 격자 상위 10 짝 칸의 66.4%(덤프 날 84.0%)가 달랐고 右 '오른'·嘯 '휘파람'·名 '이름'·嘗 '맛볼'이 짝 칸에 몰렸다.
/// 기대값은 엔진을 거치지 않고 ScoringService(/evaluate 의 채점 경로)로 같은 이름을 따로 채점해 구한다. 이름·순서는 시각과 무관하다(풀 순서는 시각 없는 원국).
/// 이름·순서·개수가 기점과 같은지는 dump-gen 기점 대조로 확인했다(테스트는 시각 유무 비교 같은 독립 단언으로 본다).
/// </summary>
public class RequiredCharEvaluateParity1209Tests
{
    private static readonly string[] Syllables = { "서", "준", "우", "지", "하", "윤", "현", "수", "진", "아", "민", "새" };
    private static readonly string[] Positions = { "first", "last" };
    private static readonly string[] Genders = { "none", "male", "female" };
    private static readonly DateTime[] Births = { new(2025, 3, 2), new(2020, 8, 20), new(2023, 11, 20) };
    private static readonly TimeSpan?[] Times = { null, new TimeSpan(9, 30, 0) };

    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public RequiredCharEvaluateParity1209Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private ScoringService Scoring(bool withYongshin)
        => new(new AestheticEngine(),
            withYongshin ? new HarmonyEngine(_saju, _yongshin) : new HarmonyEngine(_saju),
            new RarityScoringEngine());

    private static string ChipChar(string chip)
    {
        var m = Regex.Match(chip, @"^(.+?)\(.+\)$");
        return m.Success ? m.Groups[1].Value : chip;
    }

    /// <summary>
    /// 짝 칩(first: 마지막 칩, last: 첫 칩)과 필수 칩들 — 이름 순서 칩 목록의 약속(RequiredCharCandidate.HanjaOptions).
    /// 짝 음절이 한글로 두는 음절(늘·별 — 결정 8-1)이면 짝 칩이 없다(null)
    /// </summary>
    private static (string? partner, List<string> required) Split(RequiredCharCandidate c)
    {
        var o = c.HanjaOptions;
        if (c.Name[c.Position == "first" ? 1 : 0] is '늘' or '별') return (null, o.Select(ChipChar).ToList());
        Assert.NotEmpty(o);
        return c.Position == "first"
            ? (ChipChar(o[^1]), o.Take(o.Count - 1).Select(ChipChar).ToList())
            : (ChipChar(o[0]), o.Skip(1).Select(ChipChar).ToList());
    }

    /// <summary>'상세 보기'가 /evaluate 에 싣는 글자 모드의 한자(전체 길이 꼴) — 한글로 두는 음절만 '-', 나머지는 자동(모두 자동이면 지정 없음과 같다)</summary>
    private static HanjaPicks? DetailPicks(string name)
    {
        var (picks, problem) = HanjaInput.Resolve(name, "김", string.Concat(name.Select(s => s is '늘' or '별' ? '-' : '*')), null);
        Assert.Null(problem);
        return picks;
    }

    private static async Task<List<RequiredCharCandidate>> Gen(RequiredCharEngine engine, string syl, string pos, DateTime birth,
        string gender, TimeSpan? time, string? hanja = null)
        => await engine.GenerateCandidatesAsync("김", syl, pos, birth, gender, "neutral", hanja, time);

    [Fact]
    public async Task Grid_PartnerAndFirstRequiredChip_AreEvaluateAssignedHanja()
    {
        var engine = new RequiredCharEngine(_saju, _yongshin);
        var scoring = Scoring(withYongshin: true);
        int rows = 0, requiredChecked = 0;
        var problems = new List<string>();
        foreach (var syl in Syllables)
        foreach (var pos in Positions)
        foreach (var g in Genders)
        foreach (var birth in Births)
        foreach (var time in Times)
        {
            var cands = await Gen(engine, syl, pos, birth, g, time);
            Assert.NotEmpty(cands);
            foreach (var c in cands.Take(10))
            {
                rows++;
                var score = await scoring.EvaluateAsync(c.Name, "김", birth, g, "neutral", time, DetailPicks(c.Name));
                int reqIdx = pos == "first" ? 0 : 1, partnerIdx = 1 - reqIdx;
                var (partner, required) = Split(c);
                var expectedPartner = score.AssignedHanja[partnerIdx];
                Assert.Equal(c.Name[partnerIdx] is '늘' or '별', expectedPartner == null);
                if (partner != expectedPartner?.Character)
                    problems.Add($"{syl}·{pos}·{g}·{birth:yyyy-MM-dd}·{time}: {c.Name} 짝 {partner} · /evaluate {expectedPartner?.Character}");
                var expectedRequired = score.AssignedHanja[reqIdx];
                if (expectedRequired != null)
                {
                    requiredChecked++;
                    if (required.Count == 0 || required[0] != expectedRequired.Character)
                        problems.Add($"{syl}·{pos}·{g}·{birth:yyyy-MM-dd}·{time}: {c.Name} 필수 첫 칩 [{string.Join(",", required)}] · /evaluate {expectedRequired.Character}");
                    // 둘째 칩은 첫 칩과 다른 글자·다른 자형 이체자 묶음
                    if (required.Count == 2)
                        Assert.NotEqual(HanjaData.GlyphVariantKey(required[0]) ?? required[0], HanjaData.GlyphVariantKey(required[1]) ?? required[1]);
                }
                Assert.True(required.Count <= 2, $"{c.Name}: 필수 칩 {required.Count}개");
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
        Assert.True(rows > 3500 && requiredChecked > 3500, $"확인한 줄 {rows} · 필수 칩 {requiredChecked}");
    }

    [Fact]
    public async Task Grid_NamesAndOrder_DoNotDependOnBirthTime()
    {
        // 풀 순서는 시각 없는 원국이라 시각은 카드 한자에만 닿는다 — 같은 요청의 이름 목록(순서 포함)이 시각 유무와 무관하다
        var engine = new RequiredCharEngine(_saju, _yongshin);
        int calls = 0, chipDiffers = 0;
        foreach (var syl in Syllables)
        foreach (var pos in new[] { "first", "last", "any" })
        foreach (var g in Genders)
        foreach (var birth in Births)
        {
            var a = await Gen(engine, syl, pos, birth, g, null);
            var b = await Gen(engine, syl, pos, birth, g, new TimeSpan(9, 30, 0));
            Assert.Equal(a.Select(c => (c.Name, c.Position)), b.Select(c => (c.Name, c.Position)));
            if (!a.Select(c => string.Join("|", c.HanjaOptions)).SequenceEqual(b.Select(c => string.Join("|", c.HanjaOptions)))) chipDiffers++;
            calls++;
        }
        Assert.Equal(Syllables.Length * 3 * 3 * Births.Length, calls);
        Assert.True(chipDiffers > 0, "시각을 넣어도 칩이 하나도 바뀌지 않음 — 시각이 배정에 닿지 않는다");
    }

    [Fact]
    public async Task OneArgConstructor_Works_NamesSameAsWithYongshin_ChipsAreNoYongshinAssignment()
    {
        // 옛 1인자 생성(테스트들) — 예외 없이 돈다. 이름·순서는 용신과 무관하고, 칩은 용신 서비스 없이 만든 HarmonyEngine 의 배정과 같다
        var oneArg = new RequiredCharEngine(_saju);
        var twoArg = new RequiredCharEngine(_saju, _yongshin);
        var scoring = Scoring(withYongshin: false);
        var birth = Births[0];
        int rows = 0;
        foreach (var syl in new[] { "서", "준", "지", "하" })
        foreach (var pos in Positions)
        foreach (var g in Genders)
        {
            var a = await Gen(oneArg, syl, pos, birth, g, null);
            var b = await Gen(twoArg, syl, pos, birth, g, null);
            Assert.NotEmpty(a);
            Assert.Equal(b.Select(c => c.Name), a.Select(c => c.Name));
            foreach (var c in a.Take(5))
            {
                var assigned = (await scoring.EvaluateAsync(c.Name, "김", birth, g, "neutral")).AssignedHanja;
                var (partner, required) = Split(c);
                Assert.Equal(assigned[pos == "first" ? 1 : 0]!.Character, partner);
                Assert.Equal(assigned[pos == "first" ? 0 : 1]!.Character, required[0]);
                rows++;
            }
        }
        Assert.Equal(4 * 2 * 3 * 5, rows);
    }

    [Theory]
    [InlineData("民", "first")]
    [InlineData("民", "last")]
    [InlineData("烈", "first")]
    [InlineData("良", "last")]
    public async Task FixedHanja_RequiredChipStays_PartnerIsEvaluateAssigned(string hanja, string pos)
    {
        // 항렬자 경로 — 필수 칩은 고른 글자 그대로, 짝 칩은 /evaluate 배정. 화면 '상세 보기'는 고정 한자를 그 자리에 싣고 짝 칸은 자동(*)으로 둔다
        // (lib/specialty-candidates.ts requiredCharEvaluateHanja — '民*'·'*民'). 그 주소 꼴로 /evaluate 한자 입력(HanjaInput.Resolve)을 거쳐 채점한 글자와 대조한다
        var engine = new RequiredCharEngine(_saju, _yongshin);
        var scoring = Scoring(withYongshin: true);
        foreach (var g in Genders)
        foreach (var time in Times)
        {
            var cands = await Gen(engine, "", pos, Births[1], g, time, hanja);
            Assert.NotEmpty(cands);
            foreach (var c in cands.Take(8))
            {
                var (partner, required) = Split(c);
                Assert.Equal(new[] { hanja }, required);
                var (picks, problem) = HanjaInput.Resolve(c.Name, "김", pos == "first" ? $"{hanja}*" : $"*{hanja}", null);
                Assert.Null(problem);
                var assigned = (await scoring.EvaluateAsync(c.Name, "김", Births[1], g, "neutral", time, picks)).AssignedHanja;
                Assert.Equal(hanja, assigned[pos == "first" ? 0 : 1]!.Character);
                Assert.Equal(assigned[pos == "first" ? 1 : 0]!.Character, partner);
            }
        }
    }

    [Fact]
    public void EveryFixedHanja_ReadsAsTheSyllableItTakes_SoDetailLinkIsAccepted()
    {
        // '상세 보기' 주소에 실은 고정 한자를 /evaluate 가 독음 불일치(400)로 돌려주지 않는다 — 엔진이 그 한자를 두는 음절(첫 자리 두음 꼴,
        // 끝 자리 본음·열/율)은 모두 HanjaInput.ReadsAs 가 받는 꼴이다. 사전의 한 글자 항목 전부(글자 칸을 비운 경로 + 받는 독음마다 글자 칸을 함께 넣은 경로)
        int checkedSlots = 0;
        var problems = new List<string>();
        foreach (var h in HanjaData.HanjaDictionary.Values.Where(h => h.Character.Length == 1 && !string.IsNullOrEmpty(h.Reading)))
        {
            foreach (var typed in HanjaInput.AcceptedSyllables(h).Prepend(""))
            {
                var forms = RequiredCharEngine.ReadingFormsOf(h, typed);
                foreach (var syl in new[] { forms.Lead, forms.TailAfter('가'), forms.TailAfter('간'), forms.TailAfter('각') })
                {
                    checkedSlots++;
                    if (syl.Length != 1 || !HanjaInput.ReadsAs(h, syl[0])) problems.Add($"{h.Character}({h.Reading}) 글자 칸 '{typed}' → {syl}");
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
        Assert.True(checkedSlots > 30000, $"확인한 자리 {checkedSlots}");
    }

    // ═══════════════════════════════════════════════════════════════
    // 호출부 — 요청 출생 시각이 엔진까지 간다(옛 컨트롤러는 검사만 하고 버렸다)
    // ═══════════════════════════════════════════════════════════════

    private sealed class RecordingEngine : IRequiredCharEngine
    {
        public List<(string? hanja, TimeSpan? time)> Calls { get; } = new();
        public Task<List<RequiredCharCandidate>> GenerateCandidatesAsync(string lastName, string requiredChar, string position,
            DateTime birthDate, string gender, string tone, string? requiredHanja = null, TimeSpan? birthTime = null)
        {
            Calls.Add((requiredHanja, birthTime));
            return Task.FromResult(new List<RequiredCharCandidate>());
        }
    }

    private sealed class NullTracker : IUsageTracker
    {
        public Task TrackAsync(string eventType, string key) => Task.CompletedTask;
    }

    [Theory]
    [InlineData("09:30", 9, 30)]
    [InlineData(null, -1, 0)]
    public async Task Callers_PassBirthTimeToEngine(string? birthTime, int hour, int minute)
    {
        TimeSpan? expected = hour < 0 ? null : new TimeSpan(hour, minute, 0);
        var engine = new RecordingEngine();
        var controller = new RecommendationsController(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, null!, engine, null!, null!, null!, null!, null!, null!, new NullTracker());
        Assert.IsType<OkObjectResult>((await controller.GenerateRequiredCharNames(new RequiredCharRequest
        {
            LastName = "김", RequiredChar = "준", Position = "any", BirthDate = "2025-03-02", BirthTime = birthTime,
        })).Result);
        Assert.Equal(expected, Assert.Single(engine.Calls).time);

        // /search 필수 글자 탭(SmartRecommendationService)
        var scoring = Scoring(withYongshin: true);
        var pool = new NamePoolEngine(_saju);
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine());
        var smart = new SmartRecommendationService(
            new RecommendationService(new NameForm.Infrastructure.Repositories.InMemoryRecommendationRepository(), pool, scoring,
                new RankerEngine(), new ExplanationEngine(), parent, new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance),
            new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(), new RareSurnameEngine(), parent,
            new TwinNameService(new TwinNameEngine(_saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance),
            engine, new DualNameEngine(_saju, _yongshin));
        await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
        {
            LastName = "김", BirthDate = "2025-03-02", BirthTime = birthTime, RequiredChar = "준",
            IncludePureKorean = false, IncludeThreeSyllable = false, IncludeCreative = false,
        });
        Assert.Equal(2, engine.Calls.Count);
        Assert.Equal(expected, engine.Calls[1].time);
    }

    [Fact]
    public async Task DumpDay_FlaggedPartnerGlyphs_Gone()
    {
        // 덤프 날(2025-03-02 — 부족 水·용신 土)에 짝 칸에 몰리던 右·嘯·名·嘗·沿·溶·哉 는 /evaluate 가 어느 용신·성별에서도 배정하지 않는 글자다
        // (2026-12-08 RC-PAIR 검증 — 용신 6 × 성별 3 에서 0/18). 그 날 김 + 흔한 음절 격자의 상위 10 짝 칩에 하나도 없다
        var flagged = new HashSet<string>(StringComparer.Ordinal)
        {
            "\u53F3", // 右 오른 우
            "\u562F", // 嘯 휘파람 불 소
            "\u540D", // 名 이름 명
            "\u5617", // 嘗 맛볼 상
            "\u6CBF", // 沿 물 따라갈 연
            "\u6EB6", // 溶 녹을 용
            "\u54C9", // 哉 어조사 재
        };
        var engine = new RequiredCharEngine(_saju, _yongshin);
        int rows = 0;
        foreach (var syl in Syllables)
        foreach (var pos in Positions)
        foreach (var g in Genders)
            foreach (var c in (await Gen(engine, syl, pos, Births[0], g, null)).Take(10))
            {
                rows++;
                var (partner, _) = Split(c);
                Assert.False(partner != null && flagged.Contains(partner), $"{syl}·{pos}·{g}: {c.Name} 짝 {partner}");
            }
        Assert.True(rows > 600, $"줄 {rows}");
    }
}
