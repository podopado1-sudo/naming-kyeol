using System.Text.RegularExpressions;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 이름 품질 — 필수 글자 카드의 한자 칩·뜻·칩 양보(영역 req).
/// ① 칩 = '字(그 글자가 맡은 음절의 훈 한 조각)' — 옛 칩은 사전 훈 통째라 다른 독음의 훈(民 '잠잘 면'·亨 '삶을 팽')과 같은 독음의 무거운 부훈이 보였다.
/// ② 엔진 Meaning = 이름 순서 ' + ' 음절마다 훈 한 조각(필수 음절에 한자가 없으면 '{음절}(한글)') — 프런트 requiredCharMeaning 과 같은 문자열.
/// ③ 필수 칩 목록(글자 모드) = 표시 순서에서 약자 양보 → 확장 영역 회피(HanjaSelector.SelectForSyllable 과 같은 두 단계). 항렬자 모드는 고른 글자 그대로.
///    2026-12-09 결정 3 안 S 부터 첫 칩은 /evaluate 배정 글자이고(짝은 RequiredCharEvaluateParity1209Tests), 둘째 칩이 위 목록의 다음 글자다.
/// 기대값은 엔진 함수를 쓰지 않고 테스트 안에서 따로 짓는다 — 훈 고르기는 프런트 glossForSyllable(SmartResult.tsx)의 규칙을 여기 다시 적고,
/// 칩 후보 집합은 사전(FindByReading)과 불용·약자·영역 판정으로 센다. 표본은 지어낸 값(김·남궁, 2025-03-02).
/// </summary>
public class RequiredCharGloss1208Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private static readonly string[] Surnames = { "김", "남궁" };
    private static readonly string[] Genders = { "none", "male", "female" };
    private static readonly string[] Positions = { "first", "last", "any" };
    private static readonly string[] Syllables = { "소", "담", "지", "형", "민", "근", "창", "령", "진", "준", "두", "가", "새", "봄" };
    private static readonly string[] FixedHanja = { "良", "龍", "樂", "烈", "女", "年" };

    /// <summary>훈 조각 구분자 — 칩 괄호 안에 남으면 안 된다(옛 칩 '志(뜻 지, 기치 치)')</summary>
    private static readonly char[] GlossSeparators = { ',', '/', ';', '·' };

    /// <summary>훈 끝 낱말(독음)과 괄호 속 두음 독음 — 프런트 glossForSyllable 의 정규식 글자 그대로</summary>
    private static readonly Regex TailReading = new(@"\s([^\s(]+)(?:\(([^)]+)\))?$", RegexOptions.CultureInvariant);

    /// <summary>
    /// 사전 원자료에서 칸의 음절과 훈 끝 독음이 다른 17쌍(CLAUDE.md '알려진 이슈' 한자 입력 — 설계서 §21-3). 그 음절로 읽히는 조각이 없어 첫 조각이 보인다 —
    /// 지금도 맞는 훈이 없는 칸이라 이 묶음에서 고치지 않는다.
    /// </summary>
    private static readonly HashSet<(string ch, string syl)> KnownMismatchPairs = new()
    {
        ("晷", "귀"), ("陌", "맥"), ("衠", "순"), ("滇", "신"), ("汻", "오"), ("迶", "우"), ("䏓", "원"), ("䛋", "자"),
        ("諚", "정"), ("臸", "지"), ("郋", "해"), ("仚", "현"), ("珙", "홍"), ("拏", "라"), ("灕", "나"), ("灕", "라"), ("䄗", "연"),
    };

    private readonly SajuCalculationService _saju = new();

    public RequiredCharGloss1208Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ── 테스트 안의 독립 규칙 ─────────────────────────────────────────

    /// <summary>프런트 glossForSyllable — 조각 중 그 음절로 읽히는 것(괄호 두음 포함), 없으면 첫 조각</summary>
    private static string FrontGloss(string meaning, string syllable)
    {
        var parts = meaning.Split(GlossSeparators).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        foreach (var p in parts)
        {
            var m = TailReading.Match(p);
            if (m.Success && (m.Groups[1].Value == syllable || (m.Groups[2].Success && m.Groups[2].Value == syllable)))
                return p;
        }
        return parts.Count > 0 ? parts[0] : "";
    }

    private static (string ch, string gloss) ParseChip(string chip)
    {
        var m = Regex.Match(chip, @"^(.+?)\((.+)\)$");
        Assert.True(m.Success, $"칩 꼴이 '字(훈)'이 아님: {chip}");
        return (m.Groups[1].Value, m.Groups[2].Value);
    }

    /// <summary>칩마다 맡은 음절 — first 는 마지막 칩이 짝(둘째 음절), last 는 첫 칩이 짝(첫 음절)</summary>
    private static List<(string chip, string syllable, bool required)> ChipRoles(RequiredCharCandidate c)
    {
        var opts = c.HanjaOptions;
        var roles = new List<(string, string, bool)>();
        for (int i = 0; i < opts.Count; i++)
        {
            bool partner = c.Position == "first" ? i == opts.Count - 1 : i == 0;
            int idx = c.Position == "first" ? (partner ? 1 : 0) : (partner ? 0 : 1);
            roles.Add((opts[i], c.Name[idx].ToString(), !partner));
        }
        return roles;
    }

    /// <summary>프런트 requiredCharMeaning(SmartResult.tsx) — 칩에서 이름 순서 뜻 줄을 짓는다(엔진 Meaning 을 읽지 않는 경로만)</summary>
    private static string? FrontRequiredCharMeaning(RequiredCharCandidate c)
    {
        var name = c.Name;
        if (name.Length != 2) return null;
        var opts = c.HanjaOptions;
        if (opts.Count == 1)
        {
            var (_, g) = ParseChip(opts[0]);
            return c.Position == "first"
                ? $"{name[0]}(한글) + {FrontGloss(g, name[1].ToString())}"
                : $"{FrontGloss(g, name[0].ToString())} + {name[1]}(한글)";
        }
        var pair = c.Position == "first" ? new[] { opts[0], opts[^1] } : new[] { opts[0], opts[1] };
        return string.Join(" + ", pair.Select((o, i) => FrontGloss(ParseChip(o).gloss, name[i].ToString())));
    }

    private static bool IsHangulSyllable(string? r) => r is { Length: 1 } && r[0] >= '가' && r[0] <= '힣';

    private static bool Usable(HanjaData.HanjaInfo h)
        => !HanjaData.IsForbiddenNameHanja(h.Character) && !string.IsNullOrEmpty(h.Meaning);

    /// <summary>글자 모드 필수 칩의 후보 집합 — 쓸 수 있는 글자에서 약자 양보, 그다음 확장 영역 회피(따로 셈)</summary>
    private static List<HanjaData.HanjaInfo> ExpectedRequiredPool(string syllable)
    {
        var usable = HanjaData.FindByReading(syllable).Where(Usable).ToList();
        var nonWeak = usable.Where(h => !HanjaData.IsWeakGivenNameHanja(h.Character)).ToList();
        var pool = nonWeak.Count > 0 ? nonWeak : usable;
        var basic = pool.Where(h => h.Character.Length == 1 && h.Character[0] >= '一' && h.Character[0] <= '鿿').ToList();
        return basic.Count > 0 ? basic : pool;
    }

    /// <summary>
    /// 꼴만 다른 같은 글자(자형 이체자 묶음 — hanja_variants.json)를 한 칸으로 접는다. 묶음에서 처음 나온 자리에 정자(묶음의 standard),
    /// 정자가 목록에 없으면 처음 나온 글자 — 묶음 판정은 사전 파일 값(GlyphVariantKey·IsGlyphVariantStandard)만 쓰고 엔진 코드는 쓰지 않는다.
    /// </summary>
    private static List<string> FoldGlyphVariants(IEnumerable<string> ordered)
    {
        var list = ordered.ToList();
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ch in list)
        {
            var key = HanjaData.GlyphVariantKey(ch) ?? ch;
            if (!seen.Add(key)) continue;
            var members = list.Where(x => (HanjaData.GlyphVariantKey(x) ?? x) == key).ToList();
            result.Add(members.FirstOrDefault(x => HanjaData.IsGlyphVariantStandard(x) == true) ?? members[0]);
        }
        return result;
    }

    private async Task<List<RequiredCharCandidate>> Run(string lastName, string syllable, string position, string gender, string? hanja = null)
        => await new RequiredCharEngine(_saju).GenerateCandidatesAsync(lastName, syllable, position, Birth, gender, "neutral", hanja);

    private async IAsyncEnumerable<(string label, RequiredCharCandidate c)> Grid()
    {
        foreach (var s in Surnames)
        foreach (var p in Positions)
        foreach (var g in Genders)
        {
            foreach (var syl in Syllables)
                foreach (var c in await Run(s, syl, p, g))
                    yield return ($"{s}·{syl}·{p}·{g}", c);
            foreach (var h in FixedHanja)
                foreach (var c in await Run(s, "", p, g, h))
                    yield return ($"{s}·{h}·{p}·{g}", c);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // ① 칩 = 字(맡은 음절의 훈 한 조각)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Grid_EveryChip_IsCharWithGlossOfItsSyllable()
    {
        int chips = 0, rows = 0;
        await foreach (var (label, c) in Grid())
        {
            rows++;
            foreach (var (chip, syl, _) in ChipRoles(c))
            {
                chips++;
                var (ch, gloss) = ParseChip(chip);
                var info = HanjaData.FindByCharacter(ch);
                Assert.NotNull(info);
                Assert.Equal($"{ch}({FrontGloss(info!.Meaning, syl)})", chip);
                Assert.True(gloss.IndexOfAny(GlossSeparators) < 0, $"{label} {c.Name}: 칩 괄호 안에 구분자 — {chip}");
            }
        }
        Assert.True(rows > 3000, $"격자 결과 줄이 너무 적음: {rows}");
        Assert.True(chips > rows * 2, $"칩 수가 너무 적음: {chips}");
    }

    [Fact]
    public async Task Grid_EveryChipGloss_ReadsAsItsSyllable_ExceptKnownSourcePairs()
    {
        var misses = new List<string>();
        await foreach (var (label, c) in Grid())
            foreach (var (chip, syl, _) in ChipRoles(c))
            {
                var (ch, gloss) = ParseChip(chip);
                var m = TailReading.Match(gloss);
                bool reads = m.Success && (m.Groups[1].Value == syl || (m.Groups[2].Success && m.Groups[2].Value == syl));
                if (!reads && !KnownMismatchPairs.Contains((ch, syl))) misses.Add($"{label} {c.Name}: {chip} (음절 {syl})");
            }
        Assert.True(misses.Count == 0, string.Join("\n", misses.Distinct().Take(20)));
    }

    [Theory]
    [InlineData("민", "民", "民(백성 민)", "잠잘")]
    [InlineData("형", "亨", "亨(형통할 형)", "삶을")]
    public async Task HandCases_RequiredChip_NoOtherReadingGloss(string syllable, string ch, string expectedChip, string goneWord)
    {
        // 2026-12-09 안 S 뒤로 첫 칩은 성별·용신에 따라 다른 글자일 수 있다(여아 민 → 珉) — 그 글자가 칩에 든 카드는 모두 훈 한 조각이고, 드는 카드가 실제로 있다
        int shown = 0;
        foreach (var p in Positions)
        foreach (var g in Genders)
        {
            var cands = await Run("김", syllable, p, g);
            Assert.NotEmpty(cands);
            foreach (var c in cands)
            {
                foreach (var chip in c.HanjaOptions.Where(o => o.StartsWith(ch, StringComparison.Ordinal)))
                {
                    Assert.Equal(expectedChip, chip);
                    shown++;
                }
                // 필수 칩 어디에도 다른 독음의 훈이 없다(짝 칩은 다른 음절이라 보지 않는다)
                Assert.DoesNotContain(ChipRoles(c), r => r.required && r.chip.Contains(goneWord, StringComparison.Ordinal));
            }
        }
        Assert.True(shown >= 100, $"{ch} 칩이 든 카드 {shown}");
    }

    [Theory]
    [InlineData("령", "怜(영리할 령(영))")]   // 옛 칩 '怜(영리할 령(영), 불쌍히 여길 련(연))'
    [InlineData("지", "志(뜻 지)")]          // 옛 칩 '志(뜻 지, 기치 치)'
    public async Task HandCases_RequiredChip_OneGlossOnly(string syllable, string expectedChip)
    {
        var cands = await Run("김", syllable, "any", "none");
        Assert.NotEmpty(cands);
        Assert.All(cands, c => Assert.Contains(expectedChip, c.HanjaOptions));
    }

    [Fact]
    public async Task HandCase_FixedHanja_Ryang_ReadsYang_NoTombGloss()
    {
        // 항렬자 良 + 글자 '양' — 옛 칩 '良(어질 량(양), 어질 양, 좋을 량, 무덤 랑(낭))'
        foreach (var p in Positions)
        {
            var cands = await Run("김", "양", p, "none", "良");
            Assert.NotEmpty(cands);
            foreach (var c in cands)
            {
                Assert.Contains("良(어질 량(양))", c.HanjaOptions);
                Assert.DoesNotContain(c.HanjaOptions, o => o.Contains("무덤", StringComparison.Ordinal));
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // ② 엔진 Meaning = 이름 순서 ' + ' 음절 훈 한 조각 = 프런트 뜻 줄
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Grid_Meaning_IsNameOrderGlossPerSyllable_SameAsFrontendLine()
    {
        int rows = 0;
        await foreach (var (label, c) in Grid())
        {
            rows++;
            // 기대값: 칩 글자의 사전 훈 통째에서 이름 순서로 음절마다 한 조각(필수 칩은 첫 필수 칩 — 프런트와 같은 짝)
            var roles = ChipRoles(c);
            var partner = roles.Single(r => !r.required);
            var firstRequired = roles.FirstOrDefault(r => r.required);
            string Part((string chip, string syllable, bool required) r)
                => FrontGloss(HanjaData.FindByCharacter(ParseChip(r.chip).ch)!.Meaning, r.syllable);
            string reqPart = firstRequired.chip is null
                ? $"{c.Name[c.Position == "first" ? 0 : 1]}(한글)"
                : Part(firstRequired);
            string expected = c.Position == "first" ? $"{reqPart} + {Part(partner)}" : $"{Part(partner)} + {reqPart}";
            Assert.True(expected == c.Meaning, $"{label} {c.Name}: 기대 '{expected}' · 엔진 '{c.Meaning}'");
            Assert.Equal(FrontRequiredCharMeaning(c), c.Meaning);
        }
        Assert.True(rows > 3000);
    }

    [Theory]
    [InlineData("first")]
    [InlineData("last")]
    public async Task Meaning_NoHanjaSyllable_Bom_IsHangulPart(string position)
    {
        var cands = await Run("김", "봄", position, "none");
        Assert.NotEmpty(cands);
        foreach (var c in cands)
        {
            Assert.Single(c.HanjaOptions); // 필수 음절에 한자가 없으면 짝 칩 하나
            if (position == "first") Assert.StartsWith("봄(한글) + ", c.Meaning, StringComparison.Ordinal);
            else Assert.EndsWith(" + 봄(한글)", c.Meaning, StringComparison.Ordinal);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // ③ 필수 칩 — 약자 양보 → 확장 영역 회피(글자 모드), 항렬자는 그대로
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Sae_RequiredChip_IsOnlyOkse_NoWeakOrExtension()
    {
        // 옛 칩 [璽, 愢(마음 맞지 않을 새 — weak)] — 약자만 거르면 [璽, 㘔(확장 A)]가 된다
        foreach (var s in Surnames)
        foreach (var p in Positions)
        foreach (var g in Genders)
        {
            var cands = await Run(s, "새", p, g);
            Assert.NotEmpty(cands);
            foreach (var c in cands)
            {
                var required = ChipRoles(c).Where(r => r.required).Select(r => ParseChip(r.chip).ch).ToList();
                Assert.Equal(new[] { "璽" }, required);
                foreach (var gone in new[] { "愢", "賽", "鰓", "㘔" })
                    Assert.DoesNotContain(c.HanjaOptions, o => o.StartsWith(gone, StringComparison.Ordinal));
            }
        }
    }

    [Theory]
    [InlineData("first")]
    [InlineData("last")]
    [InlineData("any")]
    public async Task Rap_AlternateReadingOnlySyllable_RequiredChip_IsOnlySeotdal(string position)
    {
        // '랍'은 다른 독음으로만 닿는 음절이다 — 拉·臘·蠟·鑞 모두 대표 독음이 '납'이고 '랍'은 AlternateReadings 에 있다(엔진은 FindByReading 으로 찾는다).
        // 옛 칩 [臘, 拉(끌 랍 — weak)] — 비약자는 臘 하나라 필수 칩은 한 칸
        var cands = new List<RequiredCharCandidate>();
        foreach (var s in Surnames)
        foreach (var g in Genders)
            cands.AddRange(await Run(s, "랍", position, g));
        Assert.NotEmpty(cands);
        foreach (var c in cands)
        {
            var required = ChipRoles(c).Where(r => r.required).Select(r => r.chip).ToList();
            Assert.Equal(new[] { "臘(섣달 랍(납))" }, required);
            foreach (var gone in new[] { "拉", "蠟", "鑞" })
                Assert.DoesNotContain(c.HanjaOptions, o => o.StartsWith(gone, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task WholeDictionary_RequiredChips_YieldWeakThenExtension_InDisplayOrder()
    {
        // 음절 목록 = 사전 대표 독음 + 다른 독음(AlternateReadings). 엔진은 FindByReading 으로 다른 독음까지 찾으므로 대표 독음만 돌면
        // 다른 독음으로만 닿는 음절(김·랄·람·랍·랭·론·뢰·루·릉·북·히 — 이 가운데 '랍'은 이번에 칩이 바뀐 음절)을 보지 않는다(2026-12-08 검토 지적).
        var representative = HanjaData.HanjaDictionary.Values
            .Select(h => h.Reading)
            .Where(IsHangulSyllable)
            .ToHashSet(StringComparer.Ordinal);
        var syllables = HanjaData.HanjaDictionary.Values
            .SelectMany(h => (h.AlternateReadings ?? new List<string>()).Prepend(h.Reading))
            .Where(IsHangulSyllable)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToList();
        Assert.True(syllables.Count > representative.Count, $"다른 독음으로만 닿는 음절이 없음: {syllables.Count} · 대표 {representative.Count}");
        int checkedSyllables = 0, weakAvoided = 0, extAvoided = 0, firstNotDisplayTop = 0;
        // 첫 칩의 기대값 — /evaluate 채점 경로(용신 서비스 없는 1인자 엔진과 같은 조건)로 같은 이름을 따로 채점해 그 음절의 배정 글자를 받는다
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju), new RarityScoringEngine());
        var checkedAltOnly = new List<string>();
        var problems = new List<string>();
        foreach (var syl in syllables)
        {
            if (syl is "늘" or "별") continue; // 한글로 두는 음절 — 필수 칩이 없다(2026-12-09 결정 8-1, RequiredCharHangulOnly1209Tests)
            var usable = HanjaData.FindByReading(syl).Where(Usable).ToList();
            if (usable.Count == 0) continue;
            var cands = await Run("김", syl, "first", "none");
            if (cands.Count == 0) cands = await Run("김", syl, "last", "none");
            if (cands.Count == 0) continue;
            checkedSyllables++;
            if (!representative.Contains(syl)) checkedAltOnly.Add(syl);

            var pool = ExpectedRequiredPool(syl);
            var poolSet = pool.Select(h => h.Character).ToHashSet(StringComparer.Ordinal);
            // 첫 칩 = /evaluate 배정 글자(2026-12-09 결정 3 안 S). 둘째 칩 = 표시 정렬(OrderForDisplay)을 후보 집합으로 거르고 꼴만 다른 같은 글자를
            // 한 칸으로 접은 목록에서 첫 칩과 다른 이체자 묶음의 첫 글자
            var folded = FoldGlyphVariants(HanjaSelector.OrderForDisplay(HanjaData.FindByReading(syl))
                .Where(h => poolSet.Contains(h.Character)).Select(h => h.Character));
            var assigned = (await scoring.EvaluateAsync(cands[0].Name, "김", Birth, "none", "neutral"))
                .AssignedHanja[cands[0].Position == "first" ? 0 : 1];
            Assert.NotNull(assigned);
            Assert.True(poolSet.Contains(assigned!.Character), $"{syl}: 배정 글자 {assigned.Character} 가 칩 후보 집합 밖");
            var firstKey = HanjaData.GlyphVariantKey(assigned.Character) ?? assigned.Character;
            var expected = folded.Where(ch => (HanjaData.GlyphVariantKey(ch) ?? ch) != firstKey).Take(1).Prepend(assigned.Character).ToList();
            if (folded[0] != assigned.Character) firstNotDisplayTop++;
            // 개수는 표시 정렬을 거치지 않은 후보 집합(사전 + 불용·뜻·약자·영역 판정)을 접은 묶음 수로 따로 센다 — 표시 경로가 글자를 떨어뜨리면 여기서 걸린다
            Assert.Equal(Math.Min(2, FoldGlyphVariants(pool.Select(h => h.Character)).Count), expected.Count);

            bool anyNonWeak = usable.Any(h => !HanjaData.IsWeakGivenNameHanja(h.Character));
            bool anyBasicInYieldPool = (anyNonWeak ? usable.Where(h => !HanjaData.IsWeakGivenNameHanja(h.Character)) : usable)
                .Any(h => h.Character[0] >= '一' && h.Character[0] <= '鿿');
            foreach (var c in cands)
            {
                var required = ChipRoles(c).Where(r => r.required).Select(r => ParseChip(r.chip).ch).ToList();
                if (!required.SequenceEqual(expected))
                {
                    problems.Add($"{syl}: 칩 [{string.Join(",", required)}] · 기대 [{string.Join(",", expected)}]");
                    break;
                }
                if (anyNonWeak && required.Any(HanjaData.IsWeakGivenNameHanja))
                    problems.Add($"{syl}: 비약자가 있는데 약자 칩 [{string.Join(",", required)}]");
                if (anyBasicInYieldPool && required.Any(ch => ch[0] < '一' || ch[0] > '鿿'))
                    problems.Add($"{syl}: 기본 영역 글자가 있는데 확장 영역 칩 [{string.Join(",", required)}]");
            }
            if (anyNonWeak && usable.Any(h => HanjaData.IsWeakGivenNameHanja(h.Character))) weakAvoided++;
            if (anyBasicInYieldPool && pool.Count < (anyNonWeak ? usable.Count(h => !HanjaData.IsWeakGivenNameHanja(h.Character)) : usable.Count)) extAvoided++;
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
        // 2026-12-08: 음절 489 가운데 확인 463(다른 독음으로만 닿는 것 10 — '히'는 글자가 불용 屎 하나라 건너뜀). 대표 독음만 돌면 453 이라 이 하한에 걸린다.
        // 2026-12-09: 한글로 두는 늘·별을 빼 461
        Assert.True(checkedSyllables > 458, $"확인한 음절이 너무 적음: {checkedSyllables}");
        Assert.Contains("랍", checkedAltOnly); // 다른 독음으로만 닿고 칩이 바뀐 음절이 실제로 확인됐다
        // 첫 칩이 표시 정렬 1위와 다른 음절이 실제로 있다(용신 없는 이 조건에서 건·도·수·아·운·정·추·탱·항)
        Assert.True(firstNotDisplayTop >= 5, $"첫 칩 ≠ 표시 정렬 1위 {firstNotDisplayTop}");
        Assert.True(weakAvoided > 50 && extAvoided > 10, $"양보가 실제로 걸린 음절 — 약자 {weakAvoided} · 확장 {extAvoided}");
    }

    [Fact]
    public async Task WholeDictionary_RequiredChips_NoTwoGlyphVariantsOfOneChar()
    {
        // 2026-12-08 합친 diff 반박 검토: 實·実(열매 실)·卽·即(곧 즉)·撑·撐(버틸 탱)·岳·嶽(큰 산 악)이 두 칩에 같은 훈으로 나란히 찍혔다
        // (름 凛·凜 은 weak 로 먼저 풀렸다). 칩 둘이 같은 자형 이체자 묶음이면 안 된다 — 사전 489음절 전부, 첫·끝 자리.
        var syllables = HanjaData.HanjaDictionary.Values
            .SelectMany(h => (h.AlternateReadings ?? new List<string>()).Prepend(h.Reading))
            .Where(IsHangulSyllable)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToList();
        var problems = new List<string>();
        int checkedPairs = 0;
        foreach (var syl in syllables)
        {
            if (!HanjaData.FindByReading(syl).Any(Usable)) continue;
            foreach (var pos in new[] { "first", "last" })
            {
                foreach (var c in await Run("김", syl, pos, "none"))
                {
                    var required = ChipRoles(c).Where(r => r.required).Select(r => ParseChip(r.chip).ch).ToList();
                    if (required.Count < 2) continue;
                    checkedPairs++;
                    var keys = required.Select(ch => HanjaData.GlyphVariantKey(ch) ?? ch).ToList();
                    if (keys.Distinct(StringComparer.Ordinal).Count() != keys.Count)
                        problems.Add($"{syl}·{pos}: [{string.Join(",", required)}]");
                    break;
                }
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(20)));
        Assert.True(checkedPairs > 500, $"칩이 둘인 경우가 너무 적음: {checkedPairs}");
    }

    [Theory]
    [InlineData("실", "實", "実")]
    [InlineData("즉", "卽", "即")]
    [InlineData("탱", "撐", "撑")]   // 정자는 撑(KS X 1001)이지만 첫 칩은 /evaluate 배정 글자 撐 이다(2026-12-09 안 S) — 撑 이 둘째 칸에 따라오지 않는다
    // 악 岳·嶽 도 같은 묶음이지만 '악'은 금칙 음절이라 후보가 나오지 않는다(전수 테스트가 목록 규칙으로 함께 본다)
    public async Task HandCases_GlyphVariantPair_ShowsOneChip(string syllable, string kept, string gone)
    {
        Assert.Equal(HanjaData.GlyphVariantKey(kept), HanjaData.GlyphVariantKey(gone));
        Assert.NotNull(HanjaData.GlyphVariantKey(kept));
        var cands = new List<RequiredCharCandidate>();
        foreach (var p in new[] { "first", "last" }) cands.AddRange(await Run("김", syllable, p, "none"));
        Assert.NotEmpty(cands);
        foreach (var c in cands)
        {
            var required = ChipRoles(c).Where(r => r.required).Select(r => ParseChip(r.chip).ch).ToList();
            Assert.Contains(kept, required);
            Assert.DoesNotContain(gone, required);
        }
    }

    [Theory]
    [InlineData("", "女")]      // 항렬자 女 — 대안 없는 약자(녀), 사용자가 고른 글자라 그대로
    [InlineData("새", "愢")]    // 약자 愢 를 항렬자로 고르면 그 글자가 그대로 칩이다(글자 모드의 양보는 걸지 않는다)
    public async Task FixedHanja_WeakCharacter_StaysAsRequiredChip(string syllable, string hanja)
    {
        Assert.True(HanjaData.IsWeakGivenNameHanja(hanja));
        var cands = new List<RequiredCharCandidate>();
        foreach (var p in Positions) cands.AddRange(await Run("김", syllable, p, "none", hanja));
        Assert.NotEmpty(cands);
        foreach (var c in cands)
        {
            var required = ChipRoles(c).Where(r => r.required).Select(r => ParseChip(r.chip).ch).ToList();
            Assert.Equal(new[] { hanja }, required);
            Assert.Equal(hanja, c.FixedHanja);
        }
    }
}
