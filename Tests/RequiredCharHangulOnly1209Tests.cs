using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-09 결정 8-1 — 필수 글자 카드에서 '늘'·'별' 음절은 한자 칩 없이 한글로 둔다(봄·빛과 같은 길). 필수 음절이든 짝 음절이든 같다.
/// 옛 카드는 하늘에 '乻(음차 늘)', 별하에 '潎(빨리 흐를 별)'·'炦(불기운 별)'을 붙였다. 순위는 그대로다(dump-gen 기점 대조 — 이름·순서 바뀐 줄 0).
/// 화면 표(specialty-candidates.ts HANGUL_ONLY_SYLLABLES)는 '상세 보기'의 '-'(한자 없이)와 안내 문장을 만든다 — 여기서 서버 동작과 대조한다.
/// </summary>
public class RequiredCharHangulOnly1209Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private static readonly string[] Genders = { "none", "male", "female" };
    private static readonly string[] Positions = { "first", "last", "any" };
    private static readonly string[] HangulOnly = { "늘", "별" };

    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public RequiredCharHangulOnly1209Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private static string RepoRoot([CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }

    private static (string ch, string gloss) ParseChip(string chip)
    {
        var m = Regex.Match(chip, @"^(.+?)\((.+)\)$");
        Assert.True(m.Success, $"칩 꼴이 '字(훈)'이 아님: {chip}");
        return (m.Groups[1].Value, m.Groups[2].Value);
    }

    private RequiredCharEngine Engine() => new(_saju, _yongshin);

    [Theory]
    [InlineData("늘", "\u4E7B")] // 乻
    [InlineData("별", "\u6F4E")] // 潎
    public async Task RequiredSyllable_NoHanjaChip_MeaningIsHangul_FixedHanjaStays(string syllable, string hanja)
    {
        // 전제: 사전에는 그 소리로 읽는 쓸 수 있는 한자가 있다 — 봄·빛(독음 없음)과 달리 표로 비우는 음절이다
        Assert.Contains(HanjaData.FindByReading(syllable), h => h.Character == hanja && !HanjaData.IsForbiddenNameHanja(hanja));
        int rows = 0;
        foreach (var ln in new[] { "김", "남궁" })
        foreach (var pos in Positions)
        foreach (var g in Genders)
        {
            foreach (var c in await Engine().GenerateCandidatesAsync(ln, syllable, pos, Birth, g, "neutral"))
            {
                rows++;
                int at = c.Position == "first" ? 0 : 1;
                Assert.Equal(syllable, c.Name[at].ToString());
                // 칩은 짝 글자 하나(짝도 한글로 두는 음절이면 0) — 어느 칩도 필수 음절의 한자가 아니다
                bool partnerHangul = HangulOnly.Contains(c.Name[1 - at].ToString());
                Assert.Equal(partnerHangul ? 0 : 1, c.HanjaOptions.Count);
                foreach (var chip in c.HanjaOptions)
                    Assert.DoesNotContain(HanjaData.FindByReading(syllable), h => h.Character == ParseChip(chip).ch);
                // 뜻 줄 — 그 자리는 '{음절}(한글)', 짝 자리는 칩의 훈
                var partnerPart = partnerHangul ? $"{c.Name[1 - at]}(한글)" : ParseChip(c.HanjaOptions[0]).gloss;
                Assert.Equal(at == 0 ? $"{syllable}(한글) + {partnerPart}" : $"{partnerPart} + {syllable}(한글)", c.Meaning);
                Assert.Null(c.FixedHanja);
            }

            // 항렬자로 직접 고른 한자는 그 글자 그대로다(표는 글자 모드에만)
            foreach (var c in (await Engine().GenerateCandidatesAsync(ln, "", pos, Birth, g, "neutral", hanja)).Take(10))
            {
                Assert.Equal(hanja, c.FixedHanja);
                Assert.Contains(c.HanjaOptions, o => ParseChip(o).ch == hanja);
                Assert.DoesNotContain("(한글)", c.Meaning);
            }
        }
        Assert.True(rows > 400, $"줄 {rows}");
    }

    [Fact]
    public async Task PartnerSyllable_Byeol_NoHanjaChip_RequiredChipsStay()
    {
        // 짝 '별'은 金 이 부족한 출생일에 풀(80칸)에 든다(덤프 날 2025-03-02 는 水 부족이라 없다) — 2025년 10일 간격 36날에서 실제로 나온 이름만 본다
        int hits = 0, others = 0;
        for (int i = 0; i < 36; i++)
        foreach (var syl in new[] { "서", "하", "새" })
        foreach (var pos in new[] { "first", "last" })
        foreach (var g in new[] { "none", "female" })
        {
            var day = new DateTime(2025, 1, 5).AddDays(10 * i);
            foreach (var c in await Engine().GenerateCandidatesAsync("김", syl, pos, day, g, "neutral"))
            {
                int partnerAt = pos == "first" ? 1 : 0;
                var partner = c.Name[partnerAt].ToString();
                var chips = c.HanjaOptions.Select(ParseChip).ToList();
                if (!HangulOnly.Contains(partner))
                {
                    others++;
                    // 보통 짝 — 짝 칩이 제자리에 있고 짝 음절로 읽힌다
                    var (ch, _) = pos == "first" ? chips[^1] : chips[0];
                    Assert.Contains(HanjaData.FindByReading(partner), h => h.Character == ch);
                    continue;
                }
                hits++;
                Assert.InRange(chips.Count, 1, 2); // 필수 글자 칩만(새는 璽 하나)
                Assert.All(chips, x => Assert.Contains(HanjaData.FindByReading(syl), h => h.Character == x.ch));
                Assert.DoesNotContain(chips, x => HanjaData.FindByReading(partner).Any(h => h.Character == x.ch));
                Assert.Equal(pos == "first" ? $"{chips[0].gloss} + {partner}(한글)" : $"{partner}(한글) + {chips[0].gloss}", c.Meaning);
            }
        }
        Assert.True(hits >= 20, $"짝 음절이 별인 카드 {hits} — 격자에서 확인되지 않았다");
        Assert.True(others > 10000, $"보통 짝 {others}");
    }

    [Theory]
    [InlineData("솔")]
    [InlineData("새")]
    [InlineData("름")]
    public async Task Sol_Sae_Reum_KeepHanjaChips(string syllable)
    {
        // 결정 8-1 — 실제 훈이 있는 한자(率·璽·凜)라 그대로 한자 칩을 싣는다
        var cands = new List<RequiredCharCandidate>();
        foreach (var pos in Positions) cands.AddRange(await Engine().GenerateCandidatesAsync("김", syllable, pos, Birth, "none", "neutral"));
        Assert.NotEmpty(cands);
        Assert.All(cands, c =>
        {
            Assert.True(c.HanjaOptions.Count >= 2, $"{c.Name}: {string.Join(",", c.HanjaOptions)}");
            Assert.DoesNotContain($"{syllable}(한글)", c.Meaning);
        });
    }

    [Theory]
    [InlineData("별", "first", "-*")]
    [InlineData("별", "last", "*-")]
    [InlineData("늘", "last", "*-")]
    public async Task DetailLink_Dash_EvaluatesWithoutHanja_PartnerIsCardHanja(string syllable, string pos, string address)
    {
        // '상세 보기'가 그 자리를 '-'로 실으면 /evaluate 는 그 음절에 한자를 두지 않고, 짝 글자는 카드의 그 한자를 자동 배정한다.
        // 싣지 않으면(지정 없음) 소리만 맞춘 한자가 자동으로 붙는다 — 카드와 다른 이름이 된다
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());
        int at = pos == "first" ? 0 : 1, rows = 0;
        foreach (var g in Genders)
        foreach (var c in (await Engine().GenerateCandidatesAsync("김", syllable, pos, Birth, g, "neutral")).Take(10))
        {
            rows++;
            var (picks, problem) = HanjaInput.Resolve(c.Name, "김", address, null);
            Assert.Null(problem);
            var linked = (await scoring.EvaluateAsync(c.Name, "김", Birth, g, "neutral", null, picks)).AssignedHanja;
            Assert.Null(linked[at]);
            Assert.Equal(ParseChip(Assert.Single(c.HanjaOptions)).ch, linked[1 - at]!.Character);
            Assert.NotNull((await scoring.EvaluateAsync(c.Name, "김", Birth, g, "neutral")).AssignedHanja[at]);
        }
        Assert.True(rows >= 20, $"줄 {rows}");
    }

    [Fact]
    public async Task FrontendHangulOnlyTable_MatchesEngine()
    {
        // 서버 동작으로 센 표: 쓸 수 있는 한자(불용 아님·뜻 있음)가 있는데도 필수 칩을 싣지 않는 음절 — 사전의 음절 전부
        var syllables = HanjaData.HanjaDictionary.Values
            .SelectMany(h => (h.AlternateReadings ?? new List<string>()).Prepend(h.Reading))
            .Where(r => r is { Length: 1 } && r[0] >= '가' && r[0] <= '힣')
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToList();
        var fromEngine = new List<string>();
        int checkedSyllables = 0;
        foreach (var syl in syllables)
        {
            if (!HanjaData.FindByReading(syl).Any(h => !HanjaData.IsForbiddenNameHanja(h.Character) && !string.IsNullOrEmpty(h.Meaning))) continue;
            var c = (await Engine().GenerateCandidatesAsync("김", syl, "first", Birth, "none", "neutral")).FirstOrDefault()
                ?? (await Engine().GenerateCandidatesAsync("김", syl, "last", Birth, "none", "neutral")).FirstOrDefault();
            if (c == null) continue; // 금칙 음절(악 등) — 카드가 없다
            checkedSyllables++;
            if (c.Meaning.Contains($"{syl}(한글)", StringComparison.Ordinal)) fromEngine.Add(syl);
        }
        Assert.True(checkedSyllables > 455, $"확인한 음절 {checkedSyllables}");

        var ts = File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "lib", "specialty-candidates.ts"));
        var table = Regex.Match(ts, @"export const HANGUL_ONLY_SYLLABLES: readonly string\[\] = \[([^\]]*)\];");
        Assert.True(table.Success, "specialty-candidates.ts 에 HANGUL_ONLY_SYLLABLES 가 없다");
        var fromFrontend = Regex.Matches(table.Groups[1].Value, "\"(.)\"").Select(m => m.Groups[1].Value)
            .OrderBy(s => s, StringComparer.Ordinal).ToList();
        Assert.Equal(HangulOnly, fromFrontend);
        Assert.Equal(fromFrontend, fromEngine);
    }
}
