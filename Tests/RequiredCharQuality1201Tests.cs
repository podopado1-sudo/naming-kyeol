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

    private static readonly Lazy<Dictionary<string, (long m, long f)>> RawByGender = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "name-gender-stats.json")));
        var d = new Dictionary<string, (long m, long f)>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.GetProperty("names").EnumerateObject())
            d[p.Name] = (p.Value.GetProperty("m").GetInt64(), p.Value.GetProperty("f").GetInt64());
        return d;
    });

    /// <summary>원자료로 센 결과 순서의 실명 — 성별을 고른 요청은 그 성별 출생 10명 이상(2026-12-09 결정 1 안 A), 무관은 남녀 합 10명 이상</summary>
    private static bool RawRealForRequest(string name, string gender)
        => gender switch
        {
            "male" => RawByGender.Value.TryGetValue(name, out var c) && c.m >= 10,
            "female" => RawByGender.Value.TryGetValue(name, out var c) && c.f >= 10,
            _ => RawReal(name),
        };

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
            Assert.Equal(expected.Contains(w), NamingPrinciples.IsExemptForbiddenSyllable(w));
        // 년·개·피·침·독은 면제하지 않는다(실명에 거의 안 쓰인다 — 年 끝 자리는 0개 그대로)
        foreach (var w in new[] { "년", "개", "피", "침", "독", "악" })
            Assert.False(NamingPrinciples.IsExemptForbiddenSyllable(w), w);
        Assert.False(NamingPrinciples.IsExemptForbiddenSyllable("서")); // 금칙어가 아니면 면제 대상도 아니다
        Assert.False(NamingPrinciples.IsExemptForbiddenSyllable("화병"));
    }

    [Theory]
    // 고른 자리의 화·병이 든 실명은 통과
    [InlineData("김", "화영", "female", 0, null)]
    [InlineData("김", "동화", "none", 1, null)]
    [InlineData("김", "병준", "male", 0, null)]
    [InlineData("김", "준병", "male", 1, null)]
    // 실명이 아닌 조합은 그대로 금칙어 — 면제 1차(음절만 — 결정표 문구)에서 나온 낱말들
    [InlineData("김", "화재", "none", 0, "forbidden")]
    [InlineData("김", "화남", "none", 0, "forbidden")]
    [InlineData("김", "노화", "none", 1, "forbidden")]
    [InlineData("김", "지병", "none", 1, "forbidden")]
    [InlineData("김", "병원", "none", 0, "forbidden")]
    // 면제 음절이 아닌 한 글자 금칙어는 고른 자리여도 그대로(年 끝 자리 본음 '년' — 끝 '년' 실명은 통계에 없다)
    [InlineData("김", "연년", "none", 1, "forbidden")]
    // 고르지 않은 자리의 화·병은 실명이어도 금칙어(준화 216명 — '준'을 첫 자리에 고른 요청)
    [InlineData("김", "준화", "male", 0, "forbidden")]
    [InlineData("김", "병화", "male", 0, "forbidden")]
    [InlineData("김", "화영", "female", -1, "forbidden")] // 고른 자리가 없는 생성 경로(기본 추천·쌍둥이)
    // 성 경계 두 글자 금칙어(화 + 병준 = 화병)는 그대로
    [InlineData("화", "병준", "male", 0, "forbidden")]
    // 면제 뒤에도 관문의 나머지 단계는 그대로 — 남자 이름 준병(24/0)은 여아 요청에서 빠지고, 실명 화자(27명)도 끝 '자'(엔진이 고른 자리)로 빠진다
    [InlineData("김", "준병", "female", 1, "opposite-gender")]
    [InlineData("김", "화자", "female", 0, "old-generation")]
    public void SharedGate_FixedSyllableExemption_HandCases(string lastName, string name, string gender, int fixedIndex, string? expected)
        => Assert.Equal(expected, NamingPrinciples.CompletedNameRejectReason(lastName, name, gender, fixedIndex));

    [Fact]
    public void ForbiddenExemptIndex_OnlyForHwaByeongRealNamesAtTheChosenIndex()
    {
        // 면제 자리는 고른 자리의 화·병 + 이름 전체가 실명(원자료 10명 이상)일 때만 정해진다
        Assert.True(RawReal("화영") && RawReal("병준") && !RawReal("화재") && !RawReal("병원"));
        Assert.Equal(0, NamingPrinciples.ForbiddenExemptIndex("화영", 0));
        Assert.Equal(1, NamingPrinciples.ForbiddenExemptIndex("동화", 1));
        Assert.Equal(-1, NamingPrinciples.ForbiddenExemptIndex("화재", 0));
        Assert.Equal(-1, NamingPrinciples.ForbiddenExemptIndex("병원", 0));
        Assert.Equal(-1, NamingPrinciples.ForbiddenExemptIndex("화영", 1));
        Assert.Equal(-1, NamingPrinciples.ForbiddenExemptIndex("화영", -1));
        Assert.Equal(-1, NamingPrinciples.ForbiddenExemptIndex("서준", 0));
        // 공용 검사(gate 의 ContainsForbiddenWord(name, exemptIndex))는 그 자리의 한 글자 매칭 하나만 건너뛴다
        Assert.False(ForbiddenWordData.ContainsForbiddenWord("화영", 0));
        Assert.True(ForbiddenWordData.ContainsForbiddenWord("화병", 0)); // 두 글자 '화병'과 끝 자리 '병'
        Assert.True(ForbiddenWordData.ContainsForbiddenWord("병신", 0)); // 두 글자 '병신'
        Assert.True(ForbiddenWordData.ContainsForbiddenWord("화화", 0)); // 다른 자리의 '화'
    }

    [Theory]
    // 엔진의 앞 거르기(원형 + 두음 꼴)도 공용 관문과 같은 면제를 쓴다 — 둘이 다르면 엔진 쪽이 먼저 돌아 공용 관문의 면제가 효과가 없다(반박 검토 must 1)
    [InlineData("화영", 0, false)]
    [InlineData("동화", 1, false)]
    [InlineData("화재", 0, true)]
    [InlineData("병원", 0, true)]
    [InlineData("준화", 0, true)]
    [InlineData("연년", 1, true)]
    public void EngineExcludedName_UsesSameExemption(string name, int fixedIndex, bool excluded)
    {
        Assert.Equal(excluded, RequiredCharEngine.IsExcludedName("김", name, fixedIndex));
        Assert.Equal(excluded, NamingPrinciples.SurnameRejectReason("김", name, fixedIndex: fixedIndex) == "forbidden");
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
            // 실명 = 요청 성별 출생 10명 이상(성별 무관은 남녀 합) — 2026-12-09 결정 1 안 A
            int firstNonReal = names.FindIndex(n => !RawRealForRequest(n, g));
            if (firstNonReal < 0) continue;
            if (firstNonReal > 0) mixed++;
            Assert.All(names.Skip(firstNonReal), n => Assert.False(RawRealForRequest(n, g), $"{ln}·{ch}·{pos}·{g}: 실명 {n} 이 실명 아닌 {names[firstNonReal]} 뒤"));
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

    [Theory]
    // 반박 검토 should 2·3 — 실명 먼저 순서로 1위에 오른 낱말 실명(정부 10·누가 16·하다 69·병기 24·원화 20)과 화·병이 풀리며 처음 나온 낱말 실명(영화 190·진화 103)은
    // 생성 낱말 표로 빠진다(R2). 결과는 그대로 나온다(부·누·다는 남은 실명이 없어 1위가 실명 아닌 조합이 된다 — 거르지 않고 순서만)
    [InlineData("부", "last", "male", "정부")]
    [InlineData("누", "first", "none", "누가")]
    [InlineData("다", "last", "male", "하다")]
    [InlineData("병", "first", "male", "병기")]
    [InlineData("화", "last", "male", "원화")]
    [InlineData("화", "last", "female", "영화")]
    [InlineData("화", "last", "none", "진화")]
    public async Task PromotedWordNames_AreNotGenerated(string ch, string pos, string gender, string word)
    {
        Assert.True(RawReal(word), word); // 실명이라 실명 먼저 순서가 끌어올리던 이름이다
        Assert.True(ForbiddenWordData.IsGeneratedWordName(word), word);
        foreach (var ln in new[] { "김", "이", "박" })
        {
            var names = (await new RequiredCharEngine(_saju).GenerateCandidatesAsync(ln, ch, pos, Birth, gender, "neutral")).Select(c => c.Name).ToList();
            Assert.NotEmpty(names);
            Assert.DoesNotContain(word, names);
        }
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
                && ForbiddenWordData.ForbiddenWords.Contains(x.forms.Base) && !NamingPrinciples.IsExemptForbiddenSyllable(x.forms.Base))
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
