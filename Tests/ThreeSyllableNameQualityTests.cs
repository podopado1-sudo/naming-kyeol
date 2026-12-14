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
    // 같은 꼴을 덤프 격자의 희귀 성으로 다시 넣었던 것(예 + 나연·성훈, 은 + 채린·찬우 — 같은 날 반박 검토, /smart 3글자 한자 줄의 약 25%)
    [InlineData("예나연")] [InlineData("예성훈")] [InlineData("은채린")] [InlineData("은찬우")]
    // 순우리말로 실린 한자어 낱말(2026-12-08 합친 diff 반박 검토 — 은하수 = 銀河水, 순우리말 요청 176호출 중 110호출 1위에 '순우리말' 칩.
    // 순우리말 사전의 소망·미래·다정처럼 빼고(같은 그림은 미리내), 한자 절로 옮기지 않는다 — 낱말로 먼저 읽히는 한자어 이름이고 성별 규칙상 남아 목록에도 든다)
    [InlineData("은하수")]
    public void Curated_DeletedNames_Absent(string name)
    {
        Assert.DoesNotContain(CuratedFile(), e => e.Name == name);
    }

    [Fact]
    public void Curated_HanjaSection_NoDumpGridSurnamePlusRealName()
    {
        // 결정표 three.hanjaSectionRewrite: '성 한 글자 + 실명 100명 이상' 꼴(예준서·도현우)은 빼거나 다른 3음절로. 첫 절 재작성은 흔한 성 65개로만 걸러
        // 덤프 격자의 희귀 성(예·은)으로 같은 꼴을 다시 넣었다(예나연·예성훈·은채린·은찬우 — 노 + 예X 는 '노예' 경계까지). 성 목록 = dump-gen 격자 89성(흔한 65 + 희귀·복성 24),
        // 실명 수 = 출생 통계 원문(남 + 여). 표본: 해나은(해는 격자 밖)·효주아(효는 성이 아님)는 지나간다
        var grid = NameForm.Api.Tools.GenerationDump.AllSurnames.Where(s => s.Length == 1).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(82, grid.Count); // 89성 중 복성 7개를 뺀 외자 성
        var hits = CuratedFile().Where(e => e.NameType == "hanja" && e.Name.Length == 3)
            .Where(e => grid.Contains(e.Name[..1]) && Births(e.Name[1..]) is { } b && b.m + b.f >= 100)
            .Select(e => $"{e.Name}({e.Name[..1]} + {e.Name[1..]} {Births(e.Name[1..])!.Value.m + Births(e.Name[1..])!.Value.f}명)")
            .ToList();
        Assert.True(hits.Count == 0, string.Join("\n", hits));
        // 판정이 실제로 그 꼴을 잡는다 — 옛 이름 손 사례(예 + 나연 8,567·은 + 채린 6,942)
        Assert.Contains("예", grid);
        Assert.Contains("은", grid);
        Assert.True(Births("나연") is { } n && n.m + n.f >= 100 && Births("채린") is { } c && c.m + c.f >= 100);
    }

    /// <summary>
    /// 한자 열 없이 mixed 로 남겨 둔 옛 혼합 6개(json schema.nameType 의 예외) — 순우리말로 옮기면 혼합 탭이 조합 폴백으로 차서(구현 때 잰 값 — 혼합 폴백 줄 367 → 1,862)
    /// 한자 열이 있는 새 혼합 이름을 쓸 때까지 둔다. 이 밖의 혼합은 한자 열이 있어야 한다
    /// </summary>
    private static readonly string[] HanjaLessMixed = { "별이슬", "솔하늘", "한이룸", "솔이슬", "새벽솔", "도담해" };

    [Fact]
    public void Curated_HanjaColumn_MatchesTypeAndReadings()
    {
        // 한자 유형 = 세 음절 모두 한자, 혼합 = 한자 음절과 '-'(한글) 섞임(예외 6개만 열 없음), 순우리말 = 열 없음.
        // 한자는 사전에 있고 그 음절로 읽히며(FindByReading), 불용·뜻 없는 글자·약자가 아니다
        var problems = new List<string>();
        var hanjaCount = 0;
        var hanjaLessMixedSeen = new List<string>();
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
                else if (!HanjaLessMixed.Contains(e.Name)) problems.Add($"{e.Name}: 혼합인데 한자 열 없음(예외 6개 밖)");
                else hanjaLessMixedSeen.Add(e.Name);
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
        // 예외 목록이 낡지 않게 — 여섯 모두 아직 한자 열 없는 혼합이다(옮기거나 열을 넣으면 목록과 json schema 줄을 함께 고친다)
        Assert.Equal(HanjaLessMixed.OrderBy(x => x, StringComparer.Ordinal), hanjaLessMixedSeen.OrderBy(x => x, StringComparer.Ordinal));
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
        // 2026-12-08 — 관형절 둘이 꾸밈받을 말 없이 겹쳐 끝이 한 낱말 훈(뛰어난·어진·고운)으로 달랑 남던 6줄의 옛 뜻(12/01 에 쓴 문장 — 사용자 결정 문장 아님).
        // 관형절 하나로 다시 씀(훈 그대로 — 끝 훈을 앞으로 옮기거나 '-고/-며'로 이음). 꼴 자체는 Curated_Meanings_NoStackedAdnominalEnding 이 잡는다
        var oldStackedMeanings1208 = new[]
        {
            "산마루처럼 높은 뜻을 품은 뛰어난", "새벽처럼 맑은 뜻에 정성을 다하는 뛰어난", "크고 기쁜 마음을 지닌 어진",
            "깊은 못처럼 맑게 빛나는 고운", "시와 글을 가까이하는 어진", "기쁨을 나누는 빼어나고 어진",
        };
        var curated = CuratedFile();
        var problems = new List<string>();
        foreach (var e in curated)
        {
            if (oldListMeanings.Contains(e.Meaning)) problems.Add($"{e.Name}: 옛 나열 뜻 '{e.Meaning}'");
            if (oldStackedMeanings1208.Contains(e.Meaning)) problems.Add($"{e.Name}: 2026-12-08 에 고친 옛 뜻 '{e.Meaning}'");
            // 2026-12-08 — 뜻에 이름 자체가 들어 있으면 풀이가 아니다(옛 은하수 '은하수처럼 빛나는' — 순우리말 사전 미리내 뜻을 옮긴 꼴).
            // 큐레이션 파일에만 거는 규칙이다 — 순우리말 사전은 '하늘처럼 높고 넓은'처럼 '이름 + 처럼' 꼴이 집 양식이다
            if (e.Meaning.Contains(e.Name, StringComparison.Ordinal)) problems.Add($"{e.Name}: 뜻에 이름이 그대로 '{e.Meaning}'");
            if (e.Meaning.Contains("(고어)") || e.Meaning.Contains('(') || e.Meaning.Contains(" + "))
                problems.Add($"{e.Name}: 괄호·이음 '{e.Meaning}'");
            if (string.IsNullOrWhiteSpace(e.Meaning)) problems.Add($"{e.Name}: 뜻 없음");
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    /// <summary>사전 훈이 명사라 큐레이션 문장이 풀어 쓰는 말 — 俊 '준걸 준'(뛰어난 사람)을 '뛰어난'으로(준호연·마루준·효준성, 12/01 부터)</summary>
    private static readonly Dictionary<string, string> CuratedHunParaphrase = new(StringComparer.Ordinal) { ["俊"] = "뛰어날" };

    /// <summary>
    /// 2026-12-08 — 좁은 정의: 한자 열이 있는 항목의 뜻이 '-ㄴ/-은' 한 낱말로 끝나고 그 낱말이 그 항목 한자의 훈(관형형 끝 ㄴ 을 ㄹ 로 — 뛰어난 → 뛰어날)이며,
    /// 바로 앞(사이에 '-고/-며' 낱말만 허용)이 또 '-ㄴ/-는' 관형형이면 겹친 꼴이다(꾸밈받을 말 없이 관형절 둘이 겹침 — 옛 마루준 '…품은 뛰어난'·희수현 '…나누는 빼어나고 어진').
    /// '뛰어나고 호연지기를 품은'(준호연)·'마음이 크고 기쁘며 어진'(태이현)처럼 관형절이 하나면 통과. 훈 조건을 둔 까닭: ㄴ 받침 명사(터전·기운)로 끝나는 명사구를 겹친 꼴로 읽지 않게.
    /// </summary>
    private static bool EndsWithStackedHunAdnominal(string meaning, string hanjaColumn)
    {
        static int Jong(char ch) => ch is >= '가' and <= '힣' ? (ch - '가') % 28 : -1;
        static bool Adnominal(string w) => w.Length > 0 && Jong(w[^1]) == 4;   // 끝 음절 받침 ㄴ — '-ㄴ/-은/-는'
        static bool Connective(string w) => w.EndsWith('고') || w.EndsWith('며');
        var t = meaning.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (t.Length < 2 || !Adnominal(t[^1])) return false;
        var last = t[^1];
        var hun = last[..^1] + (char)(last[^1] + (8 - 4));   // 받침 ㄴ(4) → ㄹ(8): 뛰어난 → 뛰어날, 어진 → 어질, 고운 → 고울
        bool isHun = hanjaColumn.EnumerateRunes().Select(r => r.ToString()).Where(c => c != "-")
            .Any(c => (HanjaData.FindByCharacter(c)?.Meaning ?? "").Split(',').Any(p => p.Trim().StartsWith(hun + " ", StringComparison.Ordinal))
                      || (CuratedHunParaphrase.TryGetValue(c, out var para) && para == hun));
        if (!isHun) return false;
        for (int i = t.Length - 2; i >= 0; i--)
        {
            if (Adnominal(t[i])) return true;
            if (!Connective(t[i])) return false;
        }
        return false;
    }

    [Fact]
    public void Curated_Meanings_NoStackedAdnominalEnding()
    {
        int checkedCount = 0;
        var bad = new List<string>();
        foreach (var e in CuratedFile().Where(e => e.Hanja != null))
        {
            checkedCount++;
            if (EndsWithStackedHunAdnominal(e.Meaning, e.Hanja!)) bad.Add($"{e.Name}({e.Hanja}) '{e.Meaning}'");
        }
        Assert.True(checkedCount >= 50, $"한자 열이 있는 항목이 비정상적으로 적다: {checkedCount}");
        Assert.True(bad.Count == 0, $"관형절이 겹쳐 끝 훈이 달랑 남은 뜻 {bad.Count}줄:\n{string.Join("\n", bad)}");
    }

    [Theory]
    // 규칙이 옛 6줄을 실제로 잡는지(옛 뜻 → true)와 고친 문장·기존 문장은 통과하는지(→ false). 한자 열은 큐레이션 원문
    [InlineData("--俊", "산마루처럼 높은 뜻을 품은 뛰어난", true)]
    [InlineData("曉俊誠", "새벽처럼 맑은 뜻에 정성을 다하는 뛰어난", true)]
    [InlineData("泰怡賢", "크고 기쁜 마음을 지닌 어진", true)]
    [InlineData("潭熙姸", "깊은 못처럼 맑게 빛나는 고운", true)]
    [InlineData("詩賢書", "시와 글을 가까이하는 어진", true)]
    [InlineData("喜秀賢", "기쁨을 나누는 빼어나고 어진", true)]
    [InlineData("--俊", "뛰어나고 산마루처럼 높은 뜻을 품은", false)]
    [InlineData("曉俊誠", "새벽처럼 맑고 뛰어나며 정성을 다하는", false)]
    [InlineData("泰怡賢", "마음이 크고 기쁘며 어진", false)]
    [InlineData("潭熙姸", "깊은 못처럼 맑게 빛나고 고운", false)]
    [InlineData("詩賢書", "어질고 시와 글을 가까이하는", false)]
    [InlineData("喜秀賢", "기쁨을 나누며 빼어나고 어진", false)]
    [InlineData("俊浩然", "뛰어나고 호연지기를 품은", false)]   // 이미 있던 같은 꼴(준호연)
    public void StackedAdnominal_Rule_HandCases(string hanja, string meaning, bool expected)
    {
        Assert.Equal(expected, EndsWithStackedHunAdnominal(meaning, hanja));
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

    /// <summary>
    /// 손으로 고른 낱말 창(폴백 이름 안 두 음절) — 11/27 런타임 검증(태국·세태)과 2026-12-01 격자 덤프의 부정·형벌·사물 낱말. 엔진 표(FallbackWindowWords)를
    /// 읽지 않고 따로 적은 목록이다 — 엔진 표에서 한 낱말을 빼면(루주 — 하루주 90줄) 아래 격자 검사가 그 낱말의 폴백 이름을 잡는다(같은 날 반박 검토: 옛 목록 17개는 엔진 표 33개의 일부였다)
    /// </summary>
    private static readonly string[] HandWindowWords =
    {
        // 나라 이름·세상 형편
        "태국", "세태", "정세", "운세",
        // 형벌·죽음·상(喪)
        "수형", "태형", "유형", "승하", "소복", "빈소",
        // 부정·나쁜 뜻으로 먼저 읽히는 말
        "요승", "소인", "리기", "운우", "요동", "요철",
        // 사물·일상 낱말로 먼저 읽히는 말
        "형태", "시중", "원시", "원소", "건수", "승리", "태세", "운하", "동태", "재건", "중유", "루주", "벽지", "희소", "소중", "경리", "태동",
        // 공용 표 쪽 사례(누수·소아·태아·형수)
        "누수", "소아", "태아", "형수",
        // 말끝
        "세요",
        // 2026-12-14 넷째 판(50개 요청 격자의 폴백 이름 1,191개 정독 — 사용자 결정): 荷重·胎中·重水·明細·勤怠·中世·백원 [배권]
        "하중", "태중", "중수", "명세", "근태", "중세", "백원",
        // 같은 날 둘째 훑기(빈자리를 채우려 올라온 118개): 人中·鬱鬱
        "인중", "울울",
        // 같은 날 둘째 결정('추천대로'): 소태 — 몹시 쓴 맛('소태 같다')
        "소태",
    };

    /// <summary>2026-12-14 넷째 판 — 이름 전체가 낱말·구절·말끝으로 읽혀 이름째로 막은 폴백 이름(엔진 표를 읽지 않고 따로 적었다)</summary>
    private static readonly string[] HandWholeNames =
    {
        "바다리", "하늘소", "나래비", "새벽종", "아라시", "수원중", "하루세", "바람세", "가을시", "푸른소",
        "보라지", "푸른지", "채운지", "푸른건", "채운건", "원하건", "누리세", "소담하", "유창혜", "새벽임", "안세련",
        "하늘울", "새벽울", "바람울", "건희샘",
        // 둘째 훑기: 실존 인물 윤창중, 낱말 가을철(예방)
        "윤창중", "가을철",
        // 같은 날 둘째 결정: 구절 '수혜 중'·'수복 중'
        "수혜중", "수복중",
        // 같은 날 셋째 결정: 말끝·활용형 '누리시(다)' · 넷째 결정: 같은 '누리-' 활용형 '누리지(못한)'
        "누리시", "누리지",
    };

    /// <summary>
    /// [똥]·[년]으로 소리 나는 끝 — 앞 음절 받침이 장애음(뒤 ㄷ 된소리)이거나, '련' 앞 받침이 ㅁ·ㅇ·장애음(ㄹ → ㄴ), 순우리말 두 음절 조각 뒤면 ㄴ 도
    /// (낱말 + 한자 한 음절 경계의 ㄴ+ㄹ → [ㄴㄴ] — 생산량 [생산냥]). 표준 발음법 제23항·제19항(붙임 포함)·제18항·제20항 다만을 손으로 옮겼다
    /// </summary>
    private static bool HandSlurSound(string n, bool afterKoreanPrefix)
    {
        var f = KoreanUtils.Decompose(n[^2]).final;
        bool obstruent = f is "ㄱ" or "ㄲ" or "ㄳ" or "ㄺ" or "ㄷ" or "ㅅ" or "ㅆ" or "ㅈ" or "ㅊ" or "ㅌ" or "ㅂ" or "ㅄ" or "ㄿ" or "ㅍ" or "ㅋ";
        return (n[^1] == '동' && obstruent) || (n[^1] == '련' && (obstruent || f is "ㅁ" or "ㅇ" || (afterKoreanPrefix && f == "ㄴ")));
    }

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
                            // 2026-12-14 넷째 판 — 이름째 낱말, 순우리말 조각(앞 조각이 괄호 없는 두 음절) + 용·호·형·중, 실명 + 용·형, -충, [똥]·[년]
                            if (HandWholeNames.Contains(n)) problems.Add($"{label}: 이름째 낱말 {n}");
                            bool koreanPrefix = c.Components.Count == 2 && c.Components[0].Length == 2 && !c.Components[0].Contains('(');
                            if (koreanPrefix && "용호형중".Contains(n[2]))
                                problems.Add($"{label}: 순우리말 조각 + 낱말 꼬리 {n}");
                            if ("용형".Contains(n[2]) && (NameGenderData.NameCounts(n[..2], 1) is { } rc) && rc.m + rc.f >= 10) problems.Add($"{label}: 실명 + 꼬리 {n}");
                            if (n[^1] == '충' || HandSlurSound(n, koreanPrefix)) problems.Add($"{label}: 놀림 끝 {n}");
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
        // 격자에서 잰 사례(엔진 손 표) — 하루 + 주 = '루주'(90줄), 새벽 + 지 = '벽지', 채운 + 하 = '운하'
        Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason("하루주"));
        Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason("새벽지"));
        Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason("채운하"));
        Assert.Equal("sentence-ending", ThreeSyllableEngine.FallbackRejectReason("하국요"));
        Assert.Equal("excluded-name", ThreeSyllableEngine.FallbackRejectReason("보라빛"));
        // 2026-12-14 넷째 판 — 사용자가 짚은 예(바다리·누리용·나래용·하리용·미르용·보라지·바람세·가을시·푸른소·하중광·하중빈·희태중·원중수)와 규칙마다 하나 이상
        foreach (var n in new[] { "바다리", "보라지", "바람세", "가을시", "푸른소", "하늘소", "하루세", "하늘울", "건희샘", "윤창중", "가을철" })
            Assert.Equal("excluded-name", ThreeSyllableEngine.FallbackRejectReason(n));
        foreach (var n in new[] { "하중광", "하중빈", "희태중", "원중수", "명세건", "근태련", "원중세", "백원승", "인중결", "다울울", "한울울" })
            Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason(n));
        foreach (var n in new[] { "누리용", "나래용", "미르용", "새벽호", "마루호", "가온형", "가온중" })
            Assert.Equal("korean-prefix-tail", ThreeSyllableEngine.FallbackRejectReason(n));
        // 같은 날 둘째 결정: 창 '소태'(격자에 없는 영소태도), 이름째 수혜중·수복중 — 창 '수혜'는 두지 않아 실명 꼴 수혜린·인수혜는 그대로
        foreach (var n in new[] { "유소태", "용소태", "영소태", "미소태" })
            Assert.Equal("word-window", ThreeSyllableEngine.FallbackRejectReason(n));
        foreach (var n in new[] { "수혜중", "수복중", "누리시", "누리지" })
            Assert.Equal("excluded-name", ThreeSyllableEngine.FallbackRejectReason(n));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("수혜린"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("인수혜"));
        foreach (var n in new[] { "하리용", "정희용", "정희형", "지상형" })
            Assert.Equal("real-name-tail", ThreeSyllableEngine.FallbackRejectReason(n));
        foreach (var n in new[] { "준하충", "새벽충", "새벽동", "소담련", "하영련", "새벽련", "별빛련", "채운련", "푸른련", "가온련" })
            Assert.Equal("slur-tail", ThreeSyllableEngine.FallbackRejectReason(n));
        // 걸지 않는 이웃: 순우리말 조각이 아닌 앞 + 호(태민호 — 이름 끝으로 흔함), 실명 아닌 앞 + 용(요태용 — 요태 출생 10명 미만), 받침 없는·ㄹ 받침 뒤 동·련(미나동·미나련·하늘동·하늘련),
        // 한자 세 음절 안의 ㄴ 받침 뒤 련(하윤련 [하율련]), 끝이 용·호·형·중이 아닌 순우리말 조각 이름
        foreach (var n in new[] { "하늘결", "누리주", "나래솔", "가온결", "태민호", "요태용", "미나동", "미나련", "하늘련", "하늘동", "하윤련" })
            Assert.Null(ThreeSyllableEngine.FallbackRejectReason(n));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("누리주"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("하늘결"));
        // 성별: 인태·태하 모두 남(96% 이상) — 여아 요청만 거른다, 갈리는 이름(태하윤 — 태하 남 96% · 하윤 여 87%)은 어느 쪽도 거르지 않는다.
        // 옛 예 도하윤은 2026-12-02 부터 성 + 실명 꼴(도 + 하윤)로 먼저 걸린다 — 성별로 걸리지 않는 것만 본다
        Assert.Equal("opposite-gender", ThreeSyllableEngine.FallbackRejectReason("인태하", "female"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("인태하", "male"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("인태하", "none"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("태하윤", "female"));
        Assert.Null(ThreeSyllableEngine.FallbackRejectReason("태하윤", "male"));
        Assert.Equal("surname-plus-real-name", ThreeSyllableEngine.FallbackRejectReason("도하윤", "female"));
        Assert.Equal("surname-plus-real-name", ThreeSyllableEngine.FallbackRejectReason("도하윤", "male"));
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

    // ═══════════════════════════════════════════════════════════════
    // 음운 노트(결정표 three.engine T4 — 2026-12-08 결정 10-1 부터 3글자 엔진만이 아니라 standard·순우리말·창의·필수 글자·희귀 성씨도 싣는다)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void PhonologyNotes_AreReferenceSentences_NotPraise()
    {
        // 옛 문구: "받침 뒤에 'ㄹ' 초성이 이어져 세련되고 이국적인 느낌이 있어요"(박라온은 실제 [방나온] — 비음화를 칭찬으로 적었다),
        // "'ㅏ' 모음이 세 번 연속되어 또렷한 리듬감이 있어요". 기대 문장은 손으로 적었다
        var raon = KoreanUtils.DescribePhonology("박라온").Single(n => n.Id == "r_initial_after_final");
        Assert.Equal("받침 뒤의 'ㄹ'이 [ㄴ]으로 소리 나 적은 글자와 발음이 달라져요", raon.Message);
        var ara = KoreanUtils.DescribePhonology("강아라").Single(n => n.Id == "same_vowel_three_streak");
        Assert.Equal("'ㅏ' 모음이 세 번 이어져 같은 소리가 되풀이돼요", ara.Message);
        // 2026-12-08 결정 10-1 — 유음화 두 특성도 칭찬·감점 없는 참고 문장(같은 꼴: '…소리 나 적은 글자와 발음이 달라져요')
        var yunraon = KoreanUtils.DescribePhonology("윤라온하").Single(n => n.Id == "liquid_after_n");
        Assert.Equal("받침 'ㄴ'이 뒤의 'ㄹ'을 만나 [ㄹ]로 소리 나 적은 글자와 발음이 달라져요", yunraon.Message);
        var seolna = KoreanUtils.DescribePhonology("설나래윤").Single(n => n.Id == "liquid_n_after_l");
        Assert.Equal("받침 'ㄹ' 뒤의 'ㄴ'이 [ㄹ]로 소리 나 적은 글자와 발음이 달라져요", seolna.Message);
    }

    [Fact]
    public async Task Engine_PhonologyNotes_HaveNoPraiseWords()
    {
        // 3글자 엔진 출력(성 × 성별 × 유형)의 음운 노트에 옛 칭찬 낱말이 남지 않는다 — 라온하·아라별처럼 노트가 붙는 이름이 표본에 든다
        var engine = new ThreeSyllableEngine();
        var notes = new List<string>();
        foreach (var s in new[] { "박", "정", "강", "장", "김" })
            foreach (var g in new[] { "male", "female", "none" })
                foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                    foreach (var c in await engine.GenerateCandidatesAsync(s, g, "neutral", type, 30))
                        notes.AddRange(c.PhonologyNotes.Select(n => n.Message));
        Assert.Contains(notes, m => m.Contains("[ㄴ]", StringComparison.Ordinal));
        Assert.Contains(notes, m => m.Contains("세 번 이어져", StringComparison.Ordinal));
        Assert.DoesNotContain(notes, m => m.Contains("이국", StringComparison.Ordinal) || m.Contains("세련", StringComparison.Ordinal) || m.Contains("리듬감", StringComparison.Ordinal));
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
