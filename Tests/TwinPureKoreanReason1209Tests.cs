using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 결정 8-2 — 쌍둥이 카드의 순우리말 이름(/name pk)은 한글 뜻을 먼저, 한자는 '한자로 쓴다면(참고)'로. 세트·점수·순서는 그대로, 이유 줄만.
/// 옛 카드는 아름·여름·노을에 '한자 뜻 — 娥(아, 예쁠 아) + 凜(름, 찰 름)'처럼 소리만 맞춘 한자의 훈을 이름 뜻처럼 적었다.
/// pk 여부와 뜻은 화면 자료 frontend/src/data/name-seo.json(pk·mean)과 가감 목록 파일을 테스트가 따로 읽어 정한다 — 엔진의 판정·뜻 함수를 쓰지 않는다.
/// </summary>
public class TwinPureKoreanReason1209Tests
{
    private const string HanjaLine = "한자 뜻 — ", PureLine = "순우리말 — ", ReferenceLine = "한자로 쓴다면(참고) — ";

    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public TwinPureKoreanReason1209Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private ScoringService Scoring() => new(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());

    private TwinNameService Service() => new(new TwinNameEngine(_saju, _yongshin), Scoring(), new ExplanationEngine(), NullLogger<TwinNameService>.Instance);

    /// <summary>/name 페이지 자료 — 이름 → (순우리말 이름인가, 대표 뜻).</summary>
    private static readonly Lazy<Dictionary<string, (bool Pk, string Mean)>> NameSeo = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        return doc.RootElement.GetProperty("names").EnumerateObject().ToDictionary(
            r => r.Name,
            r => (r.Value.TryGetProperty("pk", out var pk) && (pk.ValueKind == JsonValueKind.True || (pk.ValueKind == JsonValueKind.Number && pk.GetInt32() == 1)),
                r.Value.TryGetProperty("mean", out var mean) ? mean.GetString() ?? "" : ""),
            StringComparer.Ordinal);
    });

    private static IEnumerable<(string Surname, string Gender, int Children)> Grid()
        => from surname in new[] { "김", "이", "박", "최", "정", "한", "여", "남궁" }
           from gender in new[] { "male", "female", "none" }
           from children in new[] { 2, 3 }
           select (surname, gender, children);

    private async Task<List<(TwinNameSetDto Set, TwinCandidateDto Card, string Where)>> Cards()
    {
        var all = new List<(TwinNameSetDto, TwinCandidateDto, string)>();
        foreach (var (surname, gender, children) in Grid())
        {
            var res = await Service().GenerateTwinNamesAsync(new TwinNameRequestDto
            {
                LastName = surname, BirthDate = "2025-03-02", Gender = gender, Tone = "neutral", ChildCount = children,
            });
            Assert.NotEmpty(res.NameSets);
            all.AddRange(res.NameSets.SelectMany(s => s.Names.Select(c => (s, c, $"{surname}{c.Name}/{gender}/{children}"))));
        }
        return all;
    }

    [Fact]
    public async Task PureKoreanCard_SaysKoreanMeaningFirst_HanjaAsReference_OthersUnchanged()
    {
        var pureNames = new HashSet<string>(StringComparer.Ordinal);
        var hanjaCards = 0;
        foreach (var (set, card, where) in await Cards())
        {
            Assert.InRange(card.Reasons.Count, 3, 5);
            if (NameSeo.Value.TryGetValue(card.Name, out var page) && page.Pk)
            {
                pureNames.Add(card.Name);
                Assert.DoesNotContain(card.Reasons, r => r.StartsWith(HanjaLine, StringComparison.Ordinal));
                // 뜻 = /name 대표 뜻 그대로, 바로 다음 줄이 참고 한자
                var at = card.Reasons.IndexOf(PureLine + page.Mean);
                Assert.True(at >= 0 && page.Mean.Length > 0, $"{where}: {string.Join(" | ", card.Reasons)}");
                var line = card.Reasons[at + 1];
                Assert.StartsWith(ReferenceLine, line, StringComparison.Ordinal);
                var glyphs = line[ReferenceLine.Length..].Split('(')[0];
                Assert.True(glyphs.Length == card.Name.Length && glyphs.All(ch => ch >= '\u4E00' && ch <= '\u9FFF'), $"{where}: {line}");
                // 훈 조각은 음절마다 하나 — 그 음절 소리로 끝난다('예쁠 아', 두음은 '고울 려(여)')
                var glosses = line[(ReferenceLine.Length + glyphs.Length + 1)..^1].Split(" + ");
                Assert.Equal(card.Name.Length, glosses.Length);
                Assert.All(glosses, (g, i) => Assert.True(g.TrimEnd(')').EndsWith(card.Name[i]) || g.Contains($" {card.Name[i]}", StringComparison.Ordinal), $"{where}: {g}"));
                Assert.Equal("공유글자", set.Theme); // 훈이 같은 테마라고 말하는 세트에는 넣지 않는다
            }
            else if (!card.Reasons.Any(r => r.StartsWith(PureLine, StringComparison.Ordinal)))
            {
                hanjaCards++;
                Assert.Single(card.Reasons, r => r.StartsWith(HanjaLine, StringComparison.Ordinal));
                Assert.DoesNotContain(card.Reasons, r => r.StartsWith(ReferenceLine, StringComparison.Ordinal));
            }
            else
            {
                // /name 에 실리지 않은 드문 순우리말 이름만 여기 올 수 있다 — 한자 이름 페이지가 있는 이름이 순우리말 줄을 받으면 실패
                Assert.False(NameSeo.Value.ContainsKey(card.Name), $"{where}: /name 은 한자 이름인데 순우리말 줄");
            }
        }
        // 12/08 덤프에서 실제로 나온 이름 — 사라지면 이 테스트가 헛돈다
        Assert.Contains("아름", pureNames);
        Assert.Contains("여름", pureNames);
        Assert.True(hanjaCards > 100, $"한자 이름 카드 {hanjaCards}장");
    }

    [Fact]
    public async Task OnlyReasonLinesChange_ScoresAndOtherLinesStay()
    {
        // 이유 엔진이 만든 원래 목록에서 '한자 뜻' 한 줄만 두 줄로 바뀌고 앞뒤 줄·점수는 그대로다
        var explanation = new ExplanationEngine();
        var checkedPure = 0;
        foreach (var gender in new[] { "female", "none" })
        {
            var res = await Service().GenerateTwinNamesAsync(new TwinNameRequestDto { LastName = "김", BirthDate = "2025-03-02", Gender = gender, Tone = "neutral", ChildCount = 2 });
            foreach (var card in res.NameSets.SelectMany(s => s.Names).DistinctBy(c => c.Name))
            {
                var score = await Scoring().EvaluateAsync(card.Name, "김", new DateTime(2025, 3, 2), gender, "neutral");
                var original = await explanation.GenerateReasonsAsync(card.Name, score.AestheticScore, score.HarmonyScore, score.AssignedHanja, "김");
                Assert.Equal(score.AestheticScore, card.AestheticScore);
                Assert.Equal(original.Where(r => !r.StartsWith(HanjaLine, StringComparison.Ordinal)),
                    card.Reasons.Where(r => !r.StartsWith(HanjaLine, StringComparison.Ordinal) && !r.StartsWith(PureLine, StringComparison.Ordinal) && !r.StartsWith(ReferenceLine, StringComparison.Ordinal)));
                if (!card.Reasons.Any(r => r.StartsWith(PureLine, StringComparison.Ordinal))) { Assert.Equal(original, card.Reasons); continue; }
                checkedPure++;
                Assert.Equal(original.FindIndex(r => r.StartsWith(HanjaLine, StringComparison.Ordinal)), card.Reasons.FindIndex(r => r.StartsWith(PureLine, StringComparison.Ordinal)));
            }
        }
        Assert.True(checkedPure > 0);
    }

    [Fact]
    public void SeoMeaning_MatchesNamePage_ForEveryRecord()
    {
        // /name 자료 전체 — 순우리말 이름은 그 대표 뜻, 한자 이름은 null(이유 줄이 그대로 남는다)
        var pure = 0;
        var bad = new List<string>();
        foreach (var (name, page) in NameSeo.Value)
        {
            if (page.Pk) pure++;
            var got = PureKoreanNameEngine.SeoMeaning(name);
            if (got != (page.Pk ? page.Mean : null)) bad.Add($"{name}: {got ?? "(없음)"} ≠ {(page.Pk ? page.Mean : "(없음)")}");
        }
        Assert.True(pure >= 100, $"/name 순우리말 이름 {pure}개");
        Assert.True(bad.Count == 0, $"{bad.Count}건: {string.Join(" · ", bad.Take(10))}");
    }

    [Theory]
    [InlineData("온결")] // /name 페이지가 없는 드문 순우리말 이름 — 사전 풀이
    [InlineData("별빛")]
    public void SeoMeaning_RareName_FallsBackToDictionary(string name)
    {
        Assert.False(NameSeo.Value.ContainsKey(name));
        Assert.False(string.IsNullOrWhiteSpace(PureKoreanNameEngine.SeoMeaning(name)));
    }

    private static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }
}
