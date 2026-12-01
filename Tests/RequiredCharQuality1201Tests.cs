using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 필수 글자 — 2026-12-01 이름 품질 묶음 required 갈래.
/// Q1 고른 음절의 한 글자 금칙어 면제(화·병·炳 — 실명만), Q2 실명(10명 이상)을 실명 아닌 조합 앞에, Q3 0개 까닭 표(프런트 empty-reason.ts ↔ 엔진), Q4 항렬자 독음 400 문장.
/// 기대값은 엔진 판정 함수를 다시 쓰지 않고 출생 통계 원자료(data/name-gender-stats.json 을 직접 읽음)·공용 금칙어 표·손 사례로 따로 센다.
/// 표본은 지어낸 값(김·이·박·허·남궁, 2025-03-02).
/// </summary>
public class RequiredCharQuality1201Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private static readonly string[] Genders = { "none", "male", "female" };
    private readonly SajuCalculationService _saju = new();

    public RequiredCharQuality1201Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ── 원자료 ─────────────────────────────────────────────────────

    private sealed record RawStats(Dictionary<string, long> Names, Dictionary<string, long> First, Dictionary<string, long> Last);

    private static readonly Lazy<RawStats> Raw = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "name-gender-stats.json")));
        Dictionary<string, long> Section(string key)
        {
            var d = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var p in doc.RootElement.GetProperty(key).EnumerateObject())
                d[p.Name] = p.Value.GetProperty("m").GetInt64() + p.Value.GetProperty("f").GetInt64();
            return d;
        }
        return new RawStats(Section("names"), Section("firstSyllable"), Section("lastSyllable"));
    });

    /// <summary>원자료로 센 실명 — 출생신고 10명 이상</summary>
    private static bool RawReal(string name) => Raw.Value.Names.TryGetValue(name, out var t) && t >= 10;

    private static string RepoRoot([CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }

    /// <summary>이름 안 금칙어 매칭(시작 자리, 낱말) 전부 — 공용 표를 직접 훑는다</summary>
    private static List<(int at, string word)> ForbiddenHits(string text)
    {
        var hits = new List<(int, string)>();
        foreach (var w in ForbiddenWordData.ForbiddenWords)
            for (int i = text.IndexOf(w, StringComparison.Ordinal); i >= 0; i = text.IndexOf(w, i + 1, StringComparison.Ordinal))
                hits.Add((i, w));
        return hits;
    }

    // ═══════════════════════════════════════════════════════════════
    // Q1 — 고른 음절의 한 글자 금칙어 면제
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ExemptSyllables_AreSingleCharForbiddenWordsUsedInNames()
    {
        // 원자료: 한 글자 금칙어 가운데 첫·끝 어느 자리든 출생신고 300건 이상 쓰인 음절
        var expected = ForbiddenWordData.ForbiddenWords
            .Where(w => w.Length == 1
                && ((Raw.Value.First.TryGetValue(w, out var f) && f >= 300) || (Raw.Value.Last.TryGetValue(w, out var l) && l >= 300)))
            .OrderBy(w => w, StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "병", "화" }, expected); // 손 기대값 — 통계가 바뀌면 여기서 먼저 드러난다
        foreach (var w in ForbiddenWordData.ForbiddenWords.Where(w => w.Length == 1))
            Assert.Equal(expected.Contains(w), RequiredCharEngine.IsExemptForbiddenSyllable(w));
        // 년·개·피·침·독은 면제하지 않는다(실명에 거의 안 쓰인다 — 年 끝 자리는 0개 그대로)
        foreach (var w in new[] { "년", "개", "피", "침", "독", "악" })
            Assert.False(RequiredCharEngine.IsExemptForbiddenSyllable(w), w);
        Assert.False(RequiredCharEngine.IsExemptForbiddenSyllable("서")); // 금칙어가 아니면 면제 대상도 아니다
        Assert.False(RequiredCharEngine.IsExemptForbiddenSyllable("화병"));
    }

    [Theory]
    // 고른 자리의 화·병이 든 실명은 통과
    [InlineData("김", "화영", "female", 0, null)]
    [InlineData("김", "동화", "none", 1, null)]
    [InlineData("김", "병준", "male", 0, null)]
    [InlineData("김", "준병", "male", 1, null)]
    // 실명이 아닌 조합은 그대로 금칙어 — 면제 1차(음절만)에서 나온 낱말들
    [InlineData("김", "화재", "none", 0, "forbidden")]
    [InlineData("김", "화남", "none", 0, "forbidden")]
    [InlineData("김", "노화", "none", 1, "forbidden")]
    [InlineData("김", "지병", "none", 1, "forbidden")]
    [InlineData("김", "병원", "none", 0, "forbidden")]
    // 고르지 않은 자리의 화·병은 실명이어도 금칙어(준화 216명 — '준'을 첫 자리에 고른 요청)
    [InlineData("김", "준화", "male", 0, "forbidden")]
    [InlineData("김", "병화", "male", 0, "forbidden")]
    // 성 경계 두 글자 금칙어(화 + 병준 = 화병)는 그대로
    [InlineData("화", "병준", "male", 0, "forbidden")]
    // 면제 뒤에도 관문의 나머지 단계는 그대로 — 남자 이름 준병(24/0)은 여아 요청에서 빠진다
    [InlineData("김", "준병", "female", 1, "opposite-gender")]
    public void RequiredRejectReason_HandCases(string lastName, string name, string gender, int fixedIndex, string? expected)
        => Assert.Equal(expected, RequiredCharEngine.RequiredRejectReason(lastName, name, gender, fixedIndex));

    [Fact]
    public void ContainsForbiddenWordExcept_OnlySkipsOneSingleCharMatchAtThatIndex()
    {
        Assert.False(RequiredCharEngine.ContainsForbiddenWordExcept("화영", 0));
        Assert.True(RequiredCharEngine.ContainsForbiddenWordExcept("화영", -1));
        Assert.True(RequiredCharEngine.ContainsForbiddenWordExcept("화병", 0));  // 두 글자 '화병'과 끝 자리 '병'
        Assert.True(RequiredCharEngine.ContainsForbiddenWordExcept("병신", 0));  // 두 글자 '병신'
        Assert.True(RequiredCharEngine.ContainsForbiddenWordExcept("화화", 0));  // 다른 자리의 '화'
        Assert.True(RequiredCharEngine.ContainsForbiddenWordExcept("화영", 1));  // 자리가 다르면 그대로
        // 면제 자리는 실명일 때만 정해진다
        Assert.Equal(0, RequiredCharEngine.ExemptForbiddenIndex("화영", 0));
        Assert.Equal(-1, RequiredCharEngine.ExemptForbiddenIndex("화재", 0));
        Assert.Equal(-1, RequiredCharEngine.ExemptForbiddenIndex("화영", 1));
        Assert.Equal(-1, RequiredCharEngine.ExemptForbiddenIndex("서준", 0));
    }

    [Theory]
    [InlineData("화", null)]
    [InlineData("병", null)]
    [InlineData("", "炳")]
    public async Task HwaByeong_ChosenSyllable_ProducesOnlyRealNamesWithoutOtherForbiddenWords(string ch, string? hanja)
    {
        // 옛 결과: 모든 자리·성별 0개(덤프 8b8449c — 각 18/18 호출)
        var engine = new RequiredCharEngine(_saju);
        var syllable = hanja == null ? ch : "병";
        foreach (var ln in new[] { "김", "이", "박", "허" })
        foreach (var pos in new[] { "first", "last", "any" })
        foreach (var g in Genders)
        {
            var list = await engine.GenerateCandidatesAsync(ln, ch, pos, Birth, g, "neutral", requiredHanja: hanja);
            // 끝 자리 병: 끝이 병인 실명은 준병(남 24) 하나라 여아 요청은 0개 — 그 밖에는 모두 결과가 있다
            if (syllable == "병" && pos == "last" && g == "female") Assert.Empty(list);
            else Assert.True(list.Count > 0, $"{ln}·{syllable}·{pos}·{g}");
            foreach (var c in list)
            {
                int fi = c.Position == "first" ? 0 : 1;
                Assert.Equal(syllable, c.Name[fi].ToString());
                Assert.True(RawReal(c.Name), $"{ln}{c.Name} — 화·병이 든 이름은 실명만");
                // 고른 자리의 한 글자 말고는 금칙어 매칭이 없다(두 글자 금칙어·다른 자리 한 글자·성 경계)
                Assert.All(ForbiddenHits(c.Name), h => Assert.True(h.word.Length == 1 && h.at == fi, $"{c.Name}: {h.word}@{h.at}"));
                Assert.All(ForbiddenHits(ln + c.Name), h =>
                    Assert.False(h.at < ln.Length && h.at + h.word.Length > ln.Length, $"{ln}{c.Name}: 경계 {h.word}"));
                if (hanja != null) Assert.Equal(hanja, c.FixedHanja);
            }
        }
    }

    [Fact]
    public async Task HwaByeong_PartnerPosition_StillBlocked()
    {
        // '준'을 고른 요청의 짝 음절 화·병은 그대로 막는다(준화 216명은 실명이지만 고른 자리가 아니다)
        var engine = new RequiredCharEngine(_saju);
        foreach (var ln in new[] { "김", "이" })
        foreach (var g in Genders)
        {
            var list = await engine.GenerateCandidatesAsync(ln, "준", "any", Birth, g, "neutral");
            Assert.NotEmpty(list);
            Assert.All(list, c => Assert.Empty(ForbiddenHits(c.Name)));
        }
    }

    [Theory]
    [InlineData("年")]
    [InlineData("撚")]
    public async Task Nyeon_TailStaysEmpty_FirstStillWorks(string hanja)
    {
        // 본음 '년'은 면제하지 않는다 — 끝 자리 0개는 그대로(화면이 까닭을 알린다 — required.Q3), 첫 자리 '연X' 는 그대로
        var engine = new RequiredCharEngine(_saju);
        foreach (var ln in new[] { "김", "허" })
        foreach (var g in Genders)
        {
            Assert.Empty(await engine.GenerateCandidatesAsync(ln, "", "last", Birth, g, "neutral", requiredHanja: hanja));
            var any = await engine.GenerateCandidatesAsync(ln, "", "any", Birth, g, "neutral", requiredHanja: hanja);
            Assert.NotEmpty(any);
            Assert.All(any, c => Assert.Equal("first", c.Position));
        }
        Assert.Empty(await engine.GenerateCandidatesAsync("김", "년", "any", Birth, "none", "neutral"));
    }

    /// <summary>
    /// 면제한 이름이 지나는 '금칙어 뒤 단계'(RejectReasonAfterForbidden)가 공용 관문(CompletedNameRejectReason)과 같은 답인가 — 금칙어·성과 같은 첫 글자에 걸리지 않는 이름 전부에서.
    /// 공용 관문에 단계가 새로 생기면(성 경계 표·끝 '숙' 등) 여기서 어긋난다 — 그때는 면제를 공용 관문(SurnameRejectReason 이 fixedIndex 를 받게)으로 옮기고
    /// RequiredCharEngine.RejectReasonAfterForbidden 을 지운다(엔진 주석 '고른 음절의 한 글자 금칙어 면제').
    /// </summary>
    [Fact]
    public void RejectReasonAfterForbidden_MatchesSharedGate()
    {
        // 이름 = 첫 자리 300건 이상 음절 × 끝 자리 300건 이상 음절(원자료 — 168 × 210)
        var firsts = Raw.Value.First.Where(kv => kv.Value >= 300 && kv.Key.Length == 1 && kv.Key[0] >= 0xAC00 && kv.Key[0] <= 0xD7A3).Select(kv => kv.Key).ToList();
        var lasts = Raw.Value.Last.Where(kv => kv.Value >= 300 && kv.Key.Length == 1 && kv.Key[0] >= 0xAC00 && kv.Key[0] <= 0xD7A3).Select(kv => kv.Key).ToList();
        Assert.True(firsts.Count > 100 && lasts.Count > 100);
        int compared = 0;
        var mismatches = new List<string>();
        foreach (var ln in new[] { "김", "이", "노", "하", "피", "남궁" })
        foreach (var a in firsts)
        foreach (var b in lasts)
        {
            var name = a + b;
            if (NamingPrinciples.StartsWithChildSurname(ln, name) || ForbiddenWordData.ContainsForbiddenWord(name)
                || ForbiddenWordData.ForbiddenAcrossSurname(ln, name)) continue;
            foreach (var g in Genders)
            foreach (var fi in new[] { 0, 1 })
            {
                compared++;
                var shared = NamingPrinciples.CompletedNameRejectReason(ln, name, g, fi);
                var mine = RequiredCharEngine.RejectReasonAfterForbidden(ln, name, g, fi);
                if (shared != mine && mismatches.Count < 20) mismatches.Add($"{ln}{name}·{g}·{fi}: 공용 {shared ?? "통과"} / 엔진 {mine ?? "통과"}");
            }
        }
        Assert.True(compared > 500_000, $"대조 {compared}");
        Assert.True(mismatches.Count == 0, string.Join("\n", mismatches));
    }

    // ═══════════════════════════════════════════════════════════════
    // Q2 — 실명(10명 이상)을 실명 아닌 조합 앞에
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task RealNames_ComeBeforeNonRealCombos()
    {
        var engine = new RequiredCharEngine(_saju);
        int lists = 0, mixed = 0;
        foreach (var ln in new[] { "김", "허", "남궁" })
        foreach (var ch in new[] { "령", "산", "두", "권", "서", "준", "윤", "화", "솔" })
        foreach (var pos in new[] { "first", "last", "any" })
        foreach (var g in Genders)
        {
            var names = (await engine.GenerateCandidatesAsync(ln, ch, pos, Birth, g, "neutral")).Select(c => c.Name).ToList();
            if (names.Count == 0) continue;
            lists++;
            int firstNonReal = names.FindIndex(n => !RawReal(n));
            if (firstNonReal < 0) continue;
            if (firstNonReal > 0) mixed++;
            Assert.All(names.Skip(firstNonReal), n => Assert.False(RawReal(n), $"{ln}·{ch}·{pos}·{g}: 실명 {n} 이 실명 아닌 {names[firstNonReal]} 뒤"));
        }
        Assert.True(lists > 200 && mixed > 20, $"목록 {lists} · 실명과 실명 아닌 이름이 섞인 목록 {mixed}");
    }

    [Fact]
    public async Task RealNamesFirst_DecisionCases()
    {
        var engine = new RequiredCharEngine(_saju);
        // 김·령·끝·남 — 옛 1위 유령(실명 0), 6위 태령(224명)
        var ryeong = (await engine.GenerateCandidatesAsync("김", "령", "last", Birth, "male", "neutral")).Select(c => c.Name).ToList();
        Assert.True(RawReal(ryeong[0]), ryeong[0]);
        Assert.True(ryeong.IndexOf("태령") >= 0 && (ryeong.IndexOf("유령") < 0 || ryeong.IndexOf("태령") < ryeong.IndexOf("유령")));
        // 김·권·첫·남 — 옛 1위 권태(0), 8위 권희(144명)
        var gwon = (await engine.GenerateCandidatesAsync("김", "권", "first", Birth, "male", "neutral")).Select(c => c.Name).ToList();
        Assert.True(gwon.IndexOf("권희") >= 0 && (gwon.IndexOf("권태") < 0 || gwon.IndexOf("권희") < gwon.IndexOf("권태")));
        // 김·두·끝·여 — 옛 8위 연두(662명)
        var du = (await engine.GenerateCandidatesAsync("김", "두", "last", Birth, "female", "neutral")).Select(c => c.Name).ToList();
        Assert.InRange(du.IndexOf("연두"), 0, 2);
    }

    [Fact]
    public async Task Ordering_DoesNotChangeHowManyNamesComeBack()
    {
        // 순서만 바꾸고 거르지 않는다 — any 모드 개수 = min(50, min(35, 첫 자리 개수) + min(35, 끝 자리 개수))(자리마다 35 규칙 그대로).
        // 첫·끝 모드는 50개 상한이라 50개 미만일 때만 자리 후보 수를 그대로 안다. 성과 같은 글자는 표본에 넣지 않는다(첫 모드만 성과 같은 첫 글자를 받는다)
        var engine = new RequiredCharEngine(_saju);
        int checkedCalls = 0;
        foreach (var ln in new[] { "김", "허" })
        foreach (var ch in new[] { "령", "산", "두", "권", "솔", "별", "결", "화" })
        foreach (var g in Genders)
        {
            var first = await engine.GenerateCandidatesAsync(ln, ch, "first", Birth, g, "neutral");
            var last = await engine.GenerateCandidatesAsync(ln, ch, "last", Birth, g, "neutral");
            var any = await engine.GenerateCandidatesAsync(ln, ch, "any", Birth, g, "neutral");
            int capFirst = first.Count < 50 ? Math.Min(35, first.Count) : 35;
            int capLast = last.Count < 50 ? Math.Min(35, last.Count) : 35;
            Assert.Equal(Math.Min(50, capFirst + capLast), any.Count);
            Assert.True(any.Count(c => c.Position == "first") <= 35 && any.Count(c => c.Position == "last") <= 35);
            // 같은 이름 집합에서 실명 먼저 — any 모드 자리마다 받은 것은 그 자리 목록의 앞쪽(실명 먼저 순서)이다
            Assert.Equal(first.Select(c => c.Name).Take(any.Count(c => c.Position == "first")),
                any.Where(c => c.Position == "first").Select(c => c.Name).OrderBy(n => first.FindIndex(c => c.Name == n)));
            checkedCalls++;
        }
        Assert.Equal(48, checkedCalls);
    }

    // ═══════════════════════════════════════════════════════════════
    // Q3 — 0개 까닭: 프런트 표(TAIL_BLOCKED_HANJA) = 엔진이 끝 자리에 본음(한 글자 금칙어)을 쓰는 항렬자
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task FrontendTailBlockedTable_MatchesEngine()
    {
        // 엔진 기준: 첫 자리 꼴과 본음이 다르고, 본음이 면제되지 않는 한 글자 금칙어인 항렬자(한자만 넣으면 끝 자리 X본음 이 모두 걸러진다)
        var expected = HanjaData.HanjaDictionary.Values
            .Where(h => h.Character.Length == 1)
            .Select(h => (h, forms: RequiredCharEngine.ReadingFormsOf(h)))
            .Where(x => x.forms.Lead != x.forms.Base && x.forms.Base.Length == 1
                && ForbiddenWordData.ForbiddenWords.Contains(x.forms.Base) && !RequiredCharEngine.IsExemptForbiddenSyllable(x.forms.Base))
            .Select(x => $"{x.h.Character}:{x.forms.Base}:{x.forms.Lead}")
            .OrderBy(s => s, StringComparer.Ordinal).ToList();
        var ts = File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "app", "required-char", "empty-reason.ts"));
        var start = ts.IndexOf("TAIL_BLOCKED_HANJA", StringComparison.Ordinal);
        Assert.True(start >= 0, "empty-reason.ts 에 TAIL_BLOCKED_HANJA 가 없다");
        var body = ts[start..ts.IndexOf("};", start, StringComparison.Ordinal)];
        var actual = Regex.Matches(body, "\"(.)\": \\{ base: \"(.)\", lead: \"(.)\" \\}")
            .Select(m => $"{m.Groups[1].Value}:{m.Groups[2].Value}:{m.Groups[3].Value}")
            .OrderBy(s => s, StringComparer.Ordinal).ToList();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);

        // 화면 문장이 참인지 — 표의 항렬자는 끝 자리 0개, 첫 자리는 첫 자리 꼴로 결과가 있다
        var engine = new RequiredCharEngine(_saju);
        foreach (var entry in actual)
        {
            var parts = entry.Split(':');
            Assert.Empty(await engine.GenerateCandidatesAsync("김", "", "last", Birth, "none", "neutral", requiredHanja: parts[0]));
            var first = await engine.GenerateCandidatesAsync("김", "", "first", Birth, "none", "neutral", requiredHanja: parts[0]);
            Assert.NotEmpty(first);
            Assert.All(first, c => Assert.StartsWith(parts[2], c.Name, StringComparison.Ordinal));
            // 글자 칸에 첫 자리 꼴을 함께 넣으면(/search) 끝 자리도 나온다 — 안내 문장의 '글자 ○과 함께'
            var typed = await engine.GenerateCandidatesAsync("김", parts[2], "last", Birth, "none", "neutral", requiredHanja: parts[0]);
            Assert.NotEmpty(typed);
            Assert.All(typed, c => Assert.EndsWith(parts[2], c.Name, StringComparison.Ordinal));
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Q4 — 항렬자 독음 400 문장
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ReadingProblem_SingleReading_NamesThatSyllable()
    {
        Assert.Equal(new[] { "민" }, HanjaInput.AcceptedSyllables(HanjaData.FindByCharacter("民")!));
        Assert.Equal("'준'은 항렬자 民(민)의 독음이 아니에요. 글자 칸을 비우거나 '민'을 넣어 주세요.",
            RequiredCharEngine.RequiredReadingProblem("준", "民"));
        // 받침 없는 독음은 '를'
        Assert.Equal(new[] { "서" }, HanjaInput.AcceptedSyllables(HanjaData.FindByCharacter("瑞")!));
        Assert.Equal("'민'은 항렬자 瑞(서)의 독음이 아니에요. 글자 칸을 비우거나 '서'를 넣어 주세요.",
            RequiredCharEngine.RequiredReadingProblem("민", "瑞"));
    }

    [Fact]
    public void ReadingProblem_SeveralReadings_SaysOneOfThem()
    {
        var accepted = HanjaInput.AcceptedSyllables(HanjaData.FindByCharacter("烈")!);
        Assert.True(accepted.Count > 1);
        var sounds = string.Join("·", accepted);
        Assert.Equal($"'준'은 항렬자 烈({sounds})의 독음이 아니에요. 글자 칸을 비우거나 {sounds} 가운데 하나를 넣어 주세요.",
            RequiredCharEngine.RequiredReadingProblem("준", "烈"));
    }
}
