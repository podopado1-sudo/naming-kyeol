using System.Runtime.CompilerServices;
using System.Text.Json;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;

namespace NameForm.Tests;

/// <summary>
/// 3글자 이름 품질 묶음(2026-12-01 결정표 three 갈래) — 큐레이션(data/three-syllable-curated.json)과 조합 폴백.
/// 큐레이션: '-이' 애칭형·구절·유명인·성 + 이름 꼴 삭제, 한자 절을 손으로 다시 씀(음절마다 한자 열·문장 뜻·출생 통계 성별), 출력에 생성 관문(낱말 표·부정 동음·
/// SurnameRejectReason). 폴백: 약자 양보, 두 음절 창 낱말, 말끝 '-요', 접두 '온누' 삭제, 순우리말 2음절 + '아' 없음, 뜻은 그 독음의 훈 하나.
/// 기대값은 엔진 판정 함수를 다시 쓰지 않고 데이터 파일 원문(큐레이션 json·출생 통계 json·한자 사전)과 손 표로 따로 센다. 표본 성씨는 지어낸 격자.
/// </summary>
public class ThreeSyllableNameQualityTests
{
    public ThreeSyllableNameQualityTests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ═══════════════════════════════════════════════════════════════
    // 데이터 원문 읽기(로더·엔진을 거치지 않는다)
    // ═══════════════════════════════════════════════════════════════

    private sealed record CuratedRow(string Name, string Meaning, string NameType, string Gender, string Tone, string? Hanja);

    private static List<CuratedRow> CuratedFile()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "three-syllable-curated.json")));
        return doc.RootElement.GetProperty("entries").EnumerateArray().Select(e => new CuratedRow(
            e.GetProperty("name").GetString()!,
            e.GetProperty("meaning").GetString()!,
            e.GetProperty("nameType").GetString()!,
            e.GetProperty("gender").GetString()!,
            e.GetProperty("tone").GetString()!,
            e.TryGetProperty("hanja", out var h) ? h.GetString() : null)).ToList();
    }

    private static Dictionary<string, (long m, long f)>? _births;

    /// <summary>출생 통계 원문(data/name-gender-stats.json names — 2008~2019 합산)의 (남, 여). 없으면 null.</summary>
    private static (long m, long f)? Births(string name)
    {
        if (_births == null)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "name-gender-stats.json")));
            _births = doc.RootElement.GetProperty("names").EnumerateObject()
                .ToDictionary(p => p.Name, p => (p.Value.GetProperty("m").GetInt64(), p.Value.GetProperty("f").GetInt64()), StringComparer.Ordinal);
        }
        return _births.TryGetValue(name, out var v) ? v : null;
    }

    /// <summary>두 글자 실명이 한쪽 성별로 70% 이상 기우는가 — 20명 이상만 센다. 'female'·'male'·null(통계 없음·갈림)</summary>
    private static string? Lean(string twoSyllables)
    {
        if (Births(twoSyllables) is not { } b || b.m + b.f < 20) return null;
        double female = (double)b.f / (b.m + b.f);
        return female >= 0.7 ? "female" : female <= 0.3 ? "male" : null;
    }

    // ═══════════════════════════════════════════════════════════════
    // 큐레이션 — 성별 태그 ↔ 출생 통계
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    // 결정표 genderFixNow·keepAsIs 의 손 사례 — 판정 함수가 결정표의 숫자와 같은 쪽을 낸다(이름은 지금 파일에 없어도 된다)
    [InlineData("윤서하", "female", "female")]   // 윤서 여 89% · 서하 여 88%
    [InlineData("현지우", "female", "female")]   // 현지 99.5% · 지우 71%
    [InlineData("민서준", "female", "male")]     // 민서 여 84% · 서준 남 99.8% — 갈림
    [InlineData("도하윤", "male", "female")]     // 도하 남 87% · 하윤 여 87% — 갈림(keepAsIs)
    [InlineData("예준서", "male", "male")]       // 예준 · 준서 모두 남
    public void GenderLean_HandCases_MatchDecisionTable(string name, string expectedFront, string expectedBack)
    {
        Assert.Equal(expectedFront, Lean(name[..2]));
        Assert.Equal(expectedBack, Lean(name[1..]));
    }

    [Fact]
    public void Curated_GenderTag_FollowsBirthStats_WhenBothHalvesLeanSameSide()
    {
        // 앞 두 글자·뒤 두 글자가 모두 같은 쪽으로 70% 이상 기울면 태그가 그 성별이어야 한다. 갈리거나 통계가 없으면 통과(도하윤처럼).
        // 옛 파일: 윤서하·하연서·서윤하·민서윤·지서윤·현지우·민지혜가 neutral, 비나리·별빛솔·한슬기·다이서·한별이도 neutral 이었다
        var wrong = new List<string>();
        foreach (var e in CuratedFile().Where(e => e.Name.Length == 3))
        {
            var front = Lean(e.Name[..2]);
            var back = Lean(e.Name[1..]);
            if (front != null && front == back && e.Gender != front)
                wrong.Add($"{e.Name}: 태그 {e.Gender}, 통계 {front}({e.Name[..2]}·{e.Name[1..]})");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void Curated_HanjaSection_GenderFollowsRule_IncludingSplitAsNeutral()
    {
        // 손으로 다시 쓴 한자 절은 규칙 그대로: 같은 쪽이면 그 성별, 갈리면 neutral(반대로 neutral 인데 한쪽으로 쏠린 이름도 없다)
        var wrong = CuratedFile().Where(e => e.NameType == "hanja")
            .Select(e => (e, expected: Lean(e.Name[..2]) is { } f && f == Lean(e.Name[1..]) ? f : "neutral"))
            .Where(x => x.e.Gender != x.expected)
            .Select(x => $"{x.e.Name}: {x.e.Gender} ≠ {x.expected}")
            .ToList();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    // ═══════════════════════════════════════════════════════════════
    // 큐레이션 — 삭제·한자 열·문장 뜻
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    // '-이' 애칭형
    [InlineData("새벽이")] [InlineData("라온이")] [InlineData("한솔이")] [InlineData("한별이")] [InlineData("햇살이")] [InlineData("도담이")]
    // 구절·비표준 표기(보랏빛)·4음절
    [InlineData("굳센뜻")] [InlineData("보라빛")] [InlineData("달가람솔")]
    // 유명인·남의 전체 이름
    [InlineData("윤도현")] [InlineData("예지원")] [InlineData("이서연")] [InlineData("현우진")]
    // 성 + 이름 꼴(11/27 목록의 예 — 한자 절을 다시 쓰며 뺐다)
    [InlineData("민지혜")] [InlineData("도현우")] [InlineData("서현우")]
    public void Curated_DeletedNames_Absent(string name)
    {
        Assert.DoesNotContain(CuratedFile(), e => e.Name == name);
    }

    [Fact]
    public void Curated_HanjaColumn_MatchesTypeAndReadings()
    {
        // 한자 유형 = 세 음절 모두 한자, 혼합 = 한자 음절과 '-'(한글) 섞임, 순우리말 = 열 없음.
        // 한자는 사전에 있고 그 음절로 읽히며(FindByReading), 불용·뜻 없는 글자·약자가 아니다
        var problems = new List<string>();
        var hanjaCount = 0;
        foreach (var e in CuratedFile().Where(e => e.Name.Length == 3))
        {
            if (e.NameType == "pure-korean")
            {
                if (e.Hanja != null) problems.Add($"{e.Name}: 순우리말인데 한자 열 {e.Hanja}");
                continue;
            }
            if (e.Hanja == null)
            {
                if (e.NameType == "hanja") problems.Add($"{e.Name}: 한자 유형인데 한자 열 없음");
                continue;
            }
            var marks = e.Hanja.EnumerateRunes().Select(r => r.ToString()).ToList();
            if (marks.Count != 3) { problems.Add($"{e.Name}: 한자 열 길이 {marks.Count}"); continue; }
            if (e.NameType == "hanja" && marks.Contains("-")) problems.Add($"{e.Name}: 한자 유형에 '-'");
            if (e.NameType == "mixed" && (marks.All(m => m == "-") || marks.All(m => m != "-"))) problems.Add($"{e.Name}: 혼합인데 {e.Hanja}");
            for (int i = 0; i < 3; i++)
            {
                if (marks[i] == "-") continue;
                hanjaCount++;
                var syllable = e.Name[i].ToString();
                var info = HanjaData.FindByCharacter(marks[i]);
                if (info == null) { problems.Add($"{e.Name}: {marks[i]} 사전에 없음"); continue; }
                if (!HanjaData.FindByReading(syllable).Any(h => h.Character == marks[i])) problems.Add($"{e.Name}: {marks[i]} 는 '{syllable}'로 읽히지 않음");
                if (HanjaData.IsForbiddenNameHanja(marks[i]) || string.IsNullOrEmpty(info.Meaning)) problems.Add($"{e.Name}: {marks[i]} 불용·뜻 없음");
                if (HanjaData.IsWeakGivenNameHanja(marks[i])) problems.Add($"{e.Name}: {marks[i]} 약자");
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        Assert.True(hanjaCount >= 60, $"한자 열 글자 {hanjaCount}개 — 한자 절이 비었다");
    }

    [Fact]
    public void Curated_Meanings_AreSentences_NotWordLists()
    {
        // 결정표 meaningRewrite 15개의 옛 뜻(낱말 나열)과 '(고어)'·괄호 독음·'+' 이음은 남지 않는다
        var oldListMeanings = new[]
        {
            "나아가는 윤기 서광", "세상의 서광", "날개의 빛남", "다 이루는 서광", "서린 현명한 씩씩함", "꼭대기의 준수함", "서린 윤기 하늘",
            "연못 연꽃의 서리", "다은하 같은 서광", "시작하는 비의 인연", "하늘의 빛(빈)", "날개의 소나무", "바다의 소나무", "하늘의 소나무",
            "주(主)되고 편안한 하늘",
        };
        var curated = CuratedFile();
        var problems = new List<string>();
        foreach (var e in curated)
        {
            if (oldListMeanings.Contains(e.Meaning)) problems.Add($"{e.Name}: 옛 나열 뜻 '{e.Meaning}'");
            if (e.Meaning.Contains("(고어)") || e.Meaning.Contains('(') || e.Meaning.Contains(" + "))
                problems.Add($"{e.Name}: 괄호·이음 '{e.Meaning}'");
            if (string.IsNullOrWhiteSpace(e.Meaning)) problems.Add($"{e.Name}: 뜻 없음");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    // ═══════════════════════════════════════════════════════════════
    // 큐레이션 — 엔진 조각·관문
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void CuratedComponents_FollowHanjaColumn()
    {
        static CuratedThreeSyllableEntry E(string name, string type, string? hanja) => new() { Name = name, NameType = type, Hanja = hanja };
        Assert.Equal(new[] { "海(해)", "娜(나)", "恩(은)" }, ThreeSyllableEngine.BuildCuratedComponents(E("해나은", "hanja", "海娜恩")));
        Assert.Equal(new[] { "하늘", "彬(빈)" }, ThreeSyllableEngine.BuildCuratedComponents(E("하늘빈", "mixed", "--彬")));
        Assert.Equal(new[] { "별", "燦(찬)", "해" }, ThreeSyllableEngine.BuildCuratedComponents(E("별찬해", "mixed", "-燦-")));
        // 열이 없거나 꼴이 맞지 않으면 옛 규칙(앞 두 음절 + 끝 음절 / 한자 유형은 음절마다)
        Assert.Equal(new[] { "솔이", "슬" }, ThreeSyllableEngine.BuildCuratedComponents(E("솔이슬", "mixed", null)));
        Assert.Equal(new[] { "하늘", "빈" }, ThreeSyllableEngine.BuildCuratedComponents(E("하늘빈", "mixed", "-彬")));
        Assert.Equal(new[] { "해", "나", "은" }, ThreeSyllableEngine.BuildCuratedComponents(E("해나은", "hanja", "---")));
    }

    [Theory]
    [InlineData("김", "female", "neutral", "hanja", "해나은", new[] { "海(해)", "娜(나)", "恩(은)" })]
    [InlineData("박", "male", "neutral", "hanja", "의준혁", new[] { "義(의)", "俊(준)", "赫(혁)" })]
    [InlineData("김", "none", "neutral", "mixed", "하늘빈", new[] { "하늘", "彬(빈)" })]
    [InlineData("김", "male", "strong", "mixed", "별찬해", new[] { "별", "燦(찬)", "해" })]
    public async Task Engine_CuratedCandidate_CarriesHanjaComponents(string lastName, string gender, string tone, string type, string name, string[] components)
    {
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync(lastName, gender, tone, type, 30);
        var c = Assert.Single(list, x => x.Name == name);
        Assert.Equal(components, c.Components);
    }

    [Theory]
    [InlineData("원수", "negative-homophone")]  // NegativeHomophoneNames
    [InlineData("우천", "word-name")]           // GeneratedNegativeOrKinshipWords — 낱말로 먼저 읽히는 말
    [InlineData("련도", "word-name")]           // 두음 꼴 → 연도(낱말 표)
    [InlineData("하늘빛", null)]
    [InlineData("해나은", null)]
    public void WordNameReason_HandCases(string name, string? expected)
    {
        Assert.Equal(expected, ThreeSyllableEngine.WordNameReason(name));
    }

    [Fact]
    public async Task Engine_AllOutputs_PassSurnameAndWordGates()
    {
        // 큐레이션 경로에도 생성 관문(2026-12-01 R6 G7): 출력 ∩ (낱말 표 ∪ 부정 동음, 원형·두음 꼴) = ∅, SurnameRejectReason 통과.
        // 새 성 경계·성명 전체 표는 SurnameRejectReason 이 맡는다(공용 관문 갈래) — 이 테스트가 그 표가 생기면 함께 지킨다
        var engine = new ThreeSyllableEngine();
        var bad = new List<string>();
        foreach (var s in new[] { "김", "이", "박", "노", "허", "남궁", "예", "은" })
            foreach (var g in new[] { "male", "female", "none" })
                foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                    foreach (var c in await engine.GenerateCandidatesAsync(s, g, "neutral", type, 30))
                    {
                        var dueum = NamingPrinciples.ApplyInitialDueum(c.Name[0]) + c.Name[1..];
                        if (NamingPrinciples.SurnameRejectReason(s, c.Name) != null
                            || ForbiddenWordData.IsGeneratedWordName(c.Name) || ForbiddenWordData.IsNegativeHomophoneName(c.Name)
                            || ForbiddenWordData.IsGeneratedWordName(dueum) || ForbiddenWordData.IsNegativeHomophoneName(dueum))
                            bad.Add($"{s}{c.Name}");
                    }
        Assert.True(bad.Count == 0, string.Join(" ", bad.Distinct()));
    }

    // ═══════════════════════════════════════════════════════════════
    // 조합 폴백
    // ═══════════════════════════════════════════════════════════════

    /// <summary>손으로 고른 낱말 창(폴백 이름 안 두 음절) — 11/27 런타임 검증(태국·세태)과 2026-12-01 격자 덤프의 부정·형벌 낱말</summary>
    private static readonly string[] HandWindowWords =
        { "태국", "세태", "수형", "태형", "유형", "승하", "소복", "요승", "형태", "시중", "요철", "희소", "누수", "소아", "빈소", "태아", "형수" };

    private static bool GenderToneOk(HanjaData.HanjaInfo h, string gender, string tone) =>
        !(gender == "male" && h.GenderPref == HanjaData.GenderPreference.Female)
        && !(gender == "female" && h.GenderPref == HanjaData.GenderPreference.Male)
        && !(tone == "soft" && h.TonePref == HanjaData.TonePreference.Strong)
        && !(tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft);

    /// <summary>같은 요청에서 쓸 수 있는(불용 아님·뜻 있음·성별·톤 맞음) 약자 아닌 같은 독음 글자가 사전에 있는가 — 사전 원문으로 따로 센다</summary>
    private static bool HasStrongAlternative(string reading, string gender, string tone) =>
        HanjaData.HanjaDictionary.Values.Any(h => h.Reading == reading
            && !HanjaData.IsForbiddenNameHanja(h.Character) && !string.IsNullOrEmpty(h.Meaning)
            && !HanjaData.IsWeakGivenNameHanja(h.Character) && GenderToneOk(h, gender, tone));

    [Fact]
    public async Task Fallback_1127Repro_NoWeakBinNoWordWindowNoYoEnding()
    {
        // 11/27 런타임 검증: 김·여아·강함·한자 30개의 11~30위가 요태빈 耀太嬪('아내 빈')·요태국·원세태·태국요·하국요로 찼다
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync("김", "female", "strong", "hanja", 30);
        Assert.Equal(30, list.Count);
        Assert.DoesNotContain(list, c => c.Components.Any(x => x.StartsWith("嬪", StringComparison.Ordinal)));
        Assert.DoesNotContain(list, c => c.Name.Contains("태국", StringComparison.Ordinal) || c.Name.Contains("세태", StringComparison.Ordinal));
        Assert.DoesNotContain(list, c => c.Name.EndsWith('요'));
    }

    [Fact]
    public async Task Fallback_Grid_QualityRules()
    {
        var curated = CuratedFile().Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var engine = new ThreeSyllableEngine();
        var problems = new List<string>();
        int fallbackRows = 0, hanjaPieces = 0;
        foreach (var s in new[] { "김", "이", "박", "허", "남궁", "봉" })
            foreach (var g in new[] { "male", "female", "none" })
                foreach (var tone in new[] { "neutral", "soft", "strong" })
                    foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                    {
                        var label = $"{s}/{g}/{tone}/{type}";
                        var thirty = await engine.GenerateCandidatesAsync(s, g, tone, type, 30);
                        if (thirty.Count != 30) problems.Add($"{label}: 30개 요청에 {thirty.Count}개");
                        foreach (var c in await engine.GenerateCandidatesAsync(s, g, tone, type, 50))
                        {
                            if (c.Name is "보라빛" or "바다빛") problems.Add($"{label}: 비표준 표기 {c.Name}");
                            if (curated.Contains(c.Name)) continue;
                            fallbackRows++;
                            var n = c.Name;
                            if (n.EndsWith('요') || n.EndsWith('님')) problems.Add($"{label}: 말끝·호칭 {n}");
                            if (n.StartsWith("온누", StringComparison.Ordinal)) problems.Add($"{label}: 온누 {n}");
                            foreach (var w in new[] { n[..2], n[1..] })
                                if (HandWindowWords.Contains(w) || ForbiddenWordData.IsGeneratedWordName(w) || ForbiddenWordData.IsNegativeHomophoneName(w)
                                    || ForbiddenWordData.CollisionWords.Contains(w))
                                    problems.Add($"{label}: 낱말 창 {n}({w})");
                            if (c.Meaning.Contains("(고어)")) problems.Add($"{label}: 고어 주석 {n}");
                            // 앞뒤 두 글자가 모두 요청과 반대 성별로 기우는 조합(큐레이션 태그와 같은 규칙 — 여아 요청의 인태하)
                            if (g != "none" && Lean(n[..2]) is { } fl && fl != g && fl == Lean(n[1..])) problems.Add($"{label}: 반대 성별 {n}");
                            // 혼합: 2음절 순우리말 조각 뒤 '아'
                            if (c.Components.Count == 2 && c.Components[0].Length == 2 && !c.Components[0].Contains('(') && c.Components[1].EndsWith("(아)", StringComparison.Ordinal))
                                problems.Add($"{label}: 순우리말 + 아 {n}");
                            foreach (var piece in c.Components.Where(x => x.Contains('(')))
                            {
                                hanjaPieces++;
                                var ch = piece[..piece.IndexOf('(')];
                                var reading = piece[(piece.IndexOf('(') + 1)..^1];
                                var info = HanjaData.FindByCharacter(ch)!;
                                if (HanjaData.IsWeakGivenNameHanja(ch) && HasStrongAlternative(reading, g, tone))
                                    problems.Add($"{label}: 약자 {ch}({reading}) — 대안 있음 {n}");
                                var gloss = HanjaData.GlossForReading(info.Meaning, reading);
                                if (!c.Meaning.Contains(gloss, StringComparison.Ordinal)) problems.Add($"{label}: {n} 뜻에 '{gloss}' 없음 — {c.Meaning}");
                                if (info.Meaning != gloss && info.Meaning!.IndexOfAny(new[] { ',', '/' }) >= 0 && c.Meaning.Contains(info.Meaning, StringComparison.Ordinal))
                                    problems.Add($"{label}: {n} 뜻에 사전 훈 통째 — {info.Meaning}");
                            }
                        }
                    }
        Assert.True(fallbackRows > 1000 && hanjaPieces > 1000, $"폴백 표본이 적다({fallbackRows}줄·한자 조각 {hanjaPieces})");
        Assert.True(problems.Count == 0, string.Join("\n", problems.Distinct().Take(40)));
    }

    [Fact]
    public void FallbackRejectReason_HandCases()
    {
        Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason("요태국")); // 11/27
        Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason("원세태"));
        Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason("희소아"));  // 소아(공용 표)
        Assert.Equal("sentence-ending", ThreeSyllableEngine.FallbackRejectReason("하국요"));
        Assert.Equal("excluded-name", ThreeSyllableEngine.FallbackRejectReason("보라빛"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("누리주"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("하늘결"));
        // 성별: 인태·태하 모두 남(96% 이상) — 여아 요청만 거른다, 갈리는 이름(도하윤)은 어느 쪽도 거르지 않는다
        Assert.Equal("opposite-gender", ThreeSyllableEngine.FallbackRejectReason("인태하", "female"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("인태하", "male"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("인태하", "none"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("도하윤", "female"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("도하윤", "male"));
    }

    [Fact]
    public void YieldWeakToAlternatives_KeepsWeakOnlyWithoutAlternative()
    {
        // 嬪 '아내 빈'(약자)은 彬 이 있으면 빠지고, 혼자면 남는다(배제가 아니라 양보)
        var bin = HanjaData.FindByCharacter("嬪")!;
        var bin2 = HanjaData.FindByCharacter("彬")!;
        Assert.True(HanjaData.IsWeakGivenNameHanja("嬪"));
        Assert.False(HanjaData.IsWeakGivenNameHanja("彬"));
        Assert.Equal(new[] { "彬" }, ThreeSyllableEngine.YieldWeakToAlternatives(new() { bin, bin2 }).Select(h => h.Character));
        Assert.Equal(new[] { "嬪" }, ThreeSyllableEngine.YieldWeakToAlternatives(new() { bin }).Select(h => h.Character));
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
}
