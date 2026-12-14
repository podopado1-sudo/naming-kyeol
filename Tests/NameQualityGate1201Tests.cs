using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-01 이름 품질 묶음 — gate 갈래(결정표 q1201 decisions.json gate G1~G5·G8·G10, M1). 2026-12-08 결정 9-1~9-4 로 소리 항목·경계 금칙어 소리 대조를 더했다
/// (손 사례는 <see cref="NameQualityGate1208Tests"/>).
/// 생성 결과가 낱말 표·성 경계 손 표·성명 전체 표와 겹치지 않는지 엔진마다 고정한다(사용자가 넣은 값 — 필수 글자에서 고른 음절이 만든 경계,
/// 이중 이름에 직접 넣은 영어 이름 — 과 이중 이름의 '조지' 음역은 뺀다).
/// 기대값은 관문 함수(NamingPrinciples.*RejectReason)를 쓰지 않고 표 자료(ForbiddenWordData·SurnameBoundaryData 의 집합)와
/// 이 파일의 두음 함수·앞부분 맞추기·출생 통계 원자료로 따로 센다. 입력은 모두 지어낸 값(성·부모 이름·키워드, 2025-03-02).
/// </summary>
public class NameQualityGate1201Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private static readonly string[] Genders = { "none", "male", "female" };
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public NameQualityGate1201Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ═══════════════════════════════════════════════════════════════
    // 독립 기대값 — 표 자료 + 이 파일의 규칙
    // ═══════════════════════════════════════════════════════════════

    /// <summary>생성 전용 낱말 표 둘 + 부정 동음 표(자료 그대로의 합집합).</summary>
    private static readonly HashSet<string> WordTable = ForbiddenWordData.GeneratedEverydayNouns
        .Concat(ForbiddenWordData.GeneratedNegativeOrKinshipWords)
        .Concat(ForbiddenWordData.NegativeHomophoneNames)
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// 첫 음절 두음 꼴 — 이 파일에서 따로 쓴 규칙(한글 맞춤법 제10~12항): 초성 ㄹ 은 ㅣ·ㅑ·ㅕ·ㅖ·ㅛ·ㅠ 앞에서 ㅇ, 그 밖의 모음 앞에서 ㄴ,
    /// 초성 ㄴ 은 ㅣ·ㅑ·ㅕ·ㅖ·ㅛ·ㅠ 앞에서 ㅇ. 음절 = 0xAC00 + (초성 × 21 + 중성) × 28 + 종성 — 초성 ㄴ 2·ㄹ 5·ㅇ 11.
    /// </summary>
    private static string DueumForm(string name)
    {
        char c = name[0];
        if (c < 0xAC00 || c > 0xD7A3) return name;
        int code = c - 0xAC00, lead = code / 588, vowel = code % 588 / 28, tail = code % 28;
        bool iotized = vowel is 2 or 6 or 7 or 12 or 17 or 20;
        int newLead = lead switch
        {
            5 => iotized ? 11 : 2,
            2 when iotized => 11,
            _ => lead,
        };
        return (char)(0xAC00 + (newLead * 21 + vowel) * 28 + tail) + name[1..];
    }

    /// <summary>출생 통계 원자료로 본 실명(10명 이상) — 두음 꼴 대조를 건너뛰는 이름(부모가 ㄹ·ㄴ 첫소리 그대로 신고한 이름은 적힌 대로 읽는다, 2026-12-01 반박 검토).</summary>
    private static bool IsRealNameTenPlus(string name) => NameGenderData.NameCounts(name, minTotal: 10) != null;

    private static bool InWordTable(string name, bool withDueum = true)
        => WordTable.Contains(name) || (withDueum && !IsRealNameTenPlus(name) && WordTable.Contains(DueumForm(name)));

    /// <summary>
    /// 막는 성 경계 쌍에 걸리는가 — 사용자가 이름 첫 음절(성과 맞닿는 글자)을 고른 호출만 사용자 선택이라 세지 않는다. 끝 음절을 고른 호출에서 첫 음절은 엔진이 고른 글자라
    /// 앞부분이 두 음절인 쌍(황보 + 진우·변 + 솔이)도 센다(2026-12-11 반박 검토 — 옛 식은 '고른 자리 &lt; 앞부분 길이'를 제품 코드에서 베껴 황보 + '우' 끝 자리의 진우 3위를 놓쳤다).
    /// </summary>
    private static string? BoundaryHit(string lastName, string name, int fixedIndex = -1)
    {
        foreach (var w in SurnameBoundaryData.SurnameBoundaryWords)
            if (w.Surname == lastName && name.StartsWith(w.Prefix, StringComparison.Ordinal)
                && fixedIndex != 0)
                return w.Reading;
        return null;
    }

    /// <summary>세 글자 이상만 막는 알려진 성명(2026-12-14 — 손으로 적는다, 검사 대상 표를 읽지 않는다)</summary>
    private static readonly string[] KnownFullNamesByHand = { "박나래", "김건희", "이건희" };

    /// <summary>
    /// 성명 전체 표(성별 한정 항목은 그 성별 요청만)·악명 인물 표에 걸리는가. 세 글자 이상 이름이 알려진 성명·악명 인물·대통령 성명·성명 전체 낱말로 시작하는 것도(박 + 나래솔·박 + 정희X·이 + 태원수).
    /// 표 두 개(FullNameBlock·FullNameWords)는 제품 표를 읽는다 — 내용은 `NameQualityGate1208Tests`(대통령·악명 인물 손 목록과 집합 일치)와 아래 개수 단언·손 사례가 고정한다
    /// </summary>
    private static bool FullNameHit(string lastName, string name, string? gender)
        => SurnameBoundaryData.FullNameBlock.Contains(lastName + name)
           || (name.Length >= 3 && (KnownFullNamesByHand.Contains(lastName + name[..2]) || SurnameBoundaryData.FullNameBlock.Contains(lastName + name[..2])))
           || (SurnameBoundaryData.FullNameWords.TryGetValue(lastName + name, out var only) && (only == null || only == gender))
           || (name.Length >= 3 && SurnameBoundaryData.FullNameWords.TryGetValue(lastName + name[..2], out var prefixOnly) && (prefixOnly == null || prefixOnly == gender));

    // 받침 연음 — 이 파일에서 따로 쓴 규칙(표준 발음법 제13·14항, ㅎ 은 제12항 4 — 2026-12-08 결정 9-3): 받침(ㅇ 제외) 뒤 첫소리 ㅇ 음절이면 받침을 그 첫소리로.
    // 겹받침은 앞 자음이 남고 뒤 자음이 옮으며(ㄶ·ㅀ 은 ㅎ 이 떨어져 앞 자음이 옮는다), ㅎ 은 떨어진다. 자모 글자로 풀고 다시 합친다(제품 코드의 번호 표를 쓰지 않는다)
    private static readonly string[] TInitials = { "ㄱ", "ㄲ", "ㄴ", "ㄷ", "ㄸ", "ㄹ", "ㅁ", "ㅂ", "ㅃ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅉ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
    private static readonly string[] TFinals = { "", "ㄱ", "ㄲ", "ㄳ", "ㄴ", "ㄵ", "ㄶ", "ㄷ", "ㄹ", "ㄺ", "ㄻ", "ㄼ", "ㄽ", "ㄾ", "ㄿ", "ㅀ", "ㅁ", "ㅂ", "ㅄ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
    private static readonly Dictionary<string, (string Front, string Back)> TCompound = new()
    {
        ["ㄳ"] = ("ㄱ", "ㅅ"), ["ㄵ"] = ("ㄴ", "ㅈ"), ["ㄶ"] = ("ㄴ", "ㅎ"), ["ㄺ"] = ("ㄹ", "ㄱ"), ["ㄻ"] = ("ㄹ", "ㅁ"), ["ㄼ"] = ("ㄹ", "ㅂ"),
        ["ㄽ"] = ("ㄹ", "ㅅ"), ["ㄾ"] = ("ㄹ", "ㅌ"), ["ㄿ"] = ("ㄹ", "ㅍ"), ["ㅀ"] = ("ㄹ", "ㅎ"), ["ㅄ"] = ("ㅂ", "ㅅ"),
    };

    private static (string Initial, int Vowel, string Final)? TSplit(char c)
        => c is >= '\uAC00' and <= '\uD7A3' ? (TInitials[(c - 0xAC00) / 588], (c - 0xAC00) % 588 / 28, TFinals[(c - 0xAC00) % 28]) : null;

    private static char TJoin(string initial, int vowel, string final)
        => (char)(0xAC00 + (Array.IndexOf(TInitials, initial) * 21 + vowel) * 28 + Array.IndexOf(TFinals, final));

    internal static string TestLiaison(string text)
    {
        var cs = text.ToCharArray();
        for (int i = 0; i + 1 < cs.Length; i++)
        {
            if (TSplit(cs[i]) is not { } a || TSplit(cs[i + 1]) is not { } b || b.Initial != "ㅇ" || a.Final is "" or "ㅇ") continue;
            var (keep, move) = TCompound.TryGetValue(a.Final, out var pair) ? (pair.Front, pair.Back) : ("", a.Final);
            if (move == "ㅎ") (keep, move) = keep == "" ? ("", "") : ("", keep);
            cs[i] = TJoin(a.Initial, a.Vowel, keep);
            if (move != "") cs[i + 1] = TJoin(move, b.Vowel, b.Final);
        }
        return new string(cs);
    }

    /// <summary>
    /// 성 + 이름에서 두 글자 이상 공용 금칙어가 성 경계에 걸치는가 — 표기 그대로, 그리고 소리(<see cref="TestLiaison"/>)로(2026-12-08 결정 9-3).
    /// 소리에서는 성 끝 음절의 받침이 넘어갔을 때 이름 첫 음절에서 시작하는 것도 센다(김우식 [기무식] '무식'). 걸린 낱말, 없으면 null
    /// </summary>
    internal static string? BoundaryForbiddenHit(string lastName, string name)
    {
        var words = ForbiddenWordData.ForbiddenWords.Where(w => w.Length >= 2).ToList();
        string? Crossing(string text, bool codaMoved)
        {
            foreach (var w in words)
                for (int i = text.IndexOf(w, StringComparison.Ordinal); i >= 0; i = text.IndexOf(w, i + 1, StringComparison.Ordinal))
                    if ((i < lastName.Length && i + w.Length > lastName.Length) || (codaMoved && i == lastName.Length)) return w;
            return null;
        }
        var full = lastName + name;
        if (Crossing(full, false) is { } spelled) return spelled;
        var heard = TestLiaison(full);
        bool moved = TSplit(full[lastName.Length - 1])?.Final != TSplit(heard[lastName.Length - 1])?.Final;
        return Crossing(heard, moved) is { } w2 ? $"{w2}[{heard}]" : null;
    }

    private static void AssertNone(List<string> bad, string what)
        => Assert.True(bad.Count == 0, $"{what} — {bad.Count}건:\n" + string.Join("\n", bad.Distinct().Take(40)));

    // ═══════════════════════════════════════════════════════════════
    // 표 위생
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Tables_NoOverlapBetweenWordTables()
    {
        var both = ForbiddenWordData.GeneratedEverydayNouns.Intersect(ForbiddenWordData.GeneratedNegativeOrKinshipWords).ToList();
        Assert.True(both.Count == 0, "중립 표와 부정 표에 함께 있는 말: " + string.Join(" ", both));
    }

    [Fact]
    public void BoundaryTables_ReadingIsSurnameTailPlusPrefix()
    {
        foreach (var w in SurnameBoundaryData.SurnameBoundaryWords.Concat(SurnameBoundaryData.SurnameBoundaryCautions))
        {
            var spelled = w.Surname + w.Prefix;
            if (!w.BySound)
            {
                // 표기 항목: 이어 읽은 말 = 성의 끝부분 + 이름 앞부분(복성 가운데 경계는 성의 둘째 음절부터 — 황보 + 지 → '보지')
                Assert.True(w.Reading.Length >= 2 && spelled.EndsWith(w.Reading, StringComparison.Ordinal)
                            && w.Reading.EndsWith(w.Prefix, StringComparison.Ordinal), $"{w.Surname}|{w.Prefix} → {w.Reading}");
                continue;
            }
            // 소리 항목(2026-12-08 결정 9-3): 표기에는 그 말이 없고, 받침 연음한 소리(이 파일의 TestLiaison)에서 성 경계에 걸쳐 나온다.
            // 앞부분 끝 음절의 받침은 이름 다음 음절로 다시 넘어갈 수 있어 그 음절만 받침을 빼고 맞춘다(임 + 온 [이몬] → 임온유 [이모뉴])
            var heard = TestLiaison(spelled);
            Assert.DoesNotContain(w.Reading, spelled, StringComparison.Ordinal);
            bool found = false;
            for (int i = 0; i + w.Reading.Length <= heard.Length && !found; i++)
            {
                if (!(i < w.Surname.Length && i + w.Reading.Length > w.Surname.Length)) continue;
                found = Enumerable.Range(0, w.Reading.Length).All(k =>
                    heard[i + k] == w.Reading[k]
                    || (i + k == heard.Length - 1 && TSplit(heard[i + k]) is { } h && TSplit(w.Reading[k]) is { } r
                        && h.Initial == r.Initial && h.Vowel == r.Vowel && r.Final == ""));
            }
            Assert.True(found, $"소리 항목 {w.Surname}|{w.Prefix} → [{heard}] 에 '{w.Reading}' 없음");
        }
        // 막는 쌍: 2026-12-01 47 + 2026-12-08 재심사 6(성기·변기·사기·진상·임신·배신) + 2026-12-08 결정 9-1 추하 1·9-3 소리 10(함아·임오·임온·심오·심온·황보 진아·진우·진영·변솔이·빈솔이)
        // + 2026-12-14 사용자 결정 15(피바다·도라온·방광·마누리 …) + 같은 날 둘째 결정 1(노 + 안X '노안') + 셋째 결정 3(노한·경솔·소리 제갈 + 봄이 [갈보]).
        // 주의: 20 + 9-2 염라 1·9-3 엄이 [어미] 1 + 2026-12-14 주정·함정·노인·성형 4. 성명 전체 16 + 2(강아지·송아지) + 9-3 소리 2(박아지·조용희) + 2026-12-14 이태리 1 + 같은 날 이상형·이태원 2 + 둘째 결정 소형선·소원지 2 + 반박 검토 이용원·연수원·경유지·경주용 4.
        // 악명 인물 11 + 9-4 대통령 14 + 2026-12-14 정남규 1. 세 글자만 막는 인물 성명 3(박나래·김건희·이건희 — 2026-12-14)
        Assert.Equal(47 + 6 + 1 + 10 + 15 + 1 + 3, SurnameBoundaryData.SurnameBoundaryWords.Count);
        Assert.Equal(10 + 1, SurnameBoundaryData.SurnameBoundaryWords.Count(w => w.BySound));
        Assert.Equal(20 + 1 + 1 + 4, SurnameBoundaryData.SurnameBoundaryCautions.Count);
        Assert.Equal(1, SurnameBoundaryData.SurnameBoundaryCautions.Count(w => w.BySound));
        Assert.Equal(16 + 2 + 2 + 1 + 2 + 2 + 4, SurnameBoundaryData.FullNameWords.Count);
        Assert.Equal(11 + 14 + 1, SurnameBoundaryData.FullNameBlock.Count);
        Assert.Equal(3, SurnameBoundaryData.KnownFullNames.Count);
        Assert.Empty(SurnameBoundaryData.KnownFullNames.Intersect(SurnameBoundaryData.FullNameBlock));
        // 같은 (성, 앞부분) 쌍이 두 번 적히지 않는다
        Assert.Equal(SurnameBoundaryData.SurnameBoundaryWords.Count,
            SurnameBoundaryData.SurnameBoundaryWords.Select(w => (w.Surname, w.Prefix)).Distinct().Count());
        // 막는 쌍과 주의 쌍은 겹치지 않는다
        Assert.Empty(SurnameBoundaryData.SurnameBoundaryWords.Select(w => (w.Surname, w.Prefix))
            .Intersect(SurnameBoundaryData.SurnameBoundaryCautions.Select(w => (w.Surname, w.Prefix))));
        Assert.All(SurnameBoundaryData.FullNameWords.Keys.Concat(SurnameBoundaryData.FullNameBlock).Concat(SurnameBoundaryData.KnownFullNames), k => Assert.Equal(3, k.Length));
    }

    [Theory]
    // 사용자 결정·검증 다수결로 '낱말로 먼저 읽히는 말' 줄에 넣은 실명 10~350명(괄호 — 결정표 births)
    [InlineData("우선", 103)]
    [InlineData("인재", 149)]
    [InlineData("예선", 344)]
    [InlineData("주선", 162)]
    [InlineData("원주", 123)]
    [InlineData("무선", 11)]
    [InlineData("보석", 257)] // 부모 엔진 WordLikeRealNames 에서 옮김
    public void WordFirst_AreRealNamesBetweenTenAnd350(string name, long births)
    {
        Assert.Contains(name, ForbiddenWordData.GeneratedNegativeOrKinshipWords);
        var n = NameGenderData.NameCounts(name, minTotal: 10);
        Assert.NotNull(n);
        Assert.Equal(births, n!.Value.m + n.Value.f);
    }

    // ═══════════════════════════════════════════════════════════════
    // 손 사례 — 결정표 gate.engines 의 check 칸
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("노", "예린", -1, null, "surname-boundary")]
    [InlineData("노", "하린", -1, null, null)]
    [InlineData("이", "별수", 0, null, null)]                 // 필수 글자 첫 자리에 사용자가 '별'을 고른 이별수
    [InlineData("이", "별수", -1, null, "surname-boundary")]
    [InlineData("이", "별찬해", -1, null, "surname-boundary")] // 엔진이 고른 별
    [InlineData("이", "수별", 0, null, null)]                 // 경계 밖의 별은 이별이 아니다
    [InlineData("독고", "인주", -1, null, "surname-boundary")] // 복성 가운데 경계(고인)
    [InlineData("황보", "지윤", -1, null, "surname-boundary")]
    [InlineData("이", "하선", -1, null, "full-name-word")]
    [InlineData("이", "호선", -1, null, "full-name-word")]
    [InlineData("이", "호선", 0, null, "full-name-word")]     // 필수 글자에서 '호'를 골라도 이호선 하나만 빠진다
    [InlineData("오", "호선", -1, null, "full-name-word")]
    [InlineData("박", "하선", -1, null, null)]
    [InlineData("이", "호준", -1, null, null)]
    [InlineData("김", "정은", -1, null, "full-name-block")]
    [InlineData("박", "정은", -1, null, null)]
    [InlineData("남", "성미", -1, "female", "full-name-word")]
    [InlineData("남", "성미", -1, "male", null)]
    [InlineData("남", "성미", -1, null, null)]
    [InlineData("허", "영준", -1, null, null)]                // 큰 성 × 흔한 첫 음절은 주의만(막지 않음)
    [InlineData("피", "하늘", -1, null, null)]                // 피 + 해·고만 막는다
    [InlineData("피", "해솔", -1, null, "surname-boundary")]
    // 2026-12-08 이름 품질 재심사 — 악명 인물(이름만으로는 막지 않는다)
    [InlineData("정", "유정", -1, null, "full-name-block")]
    [InlineData("조", "주빈", -1, null, "full-name-block")]
    [InlineData("이", "은해", -1, null, "full-name-block")]
    [InlineData("최", "원종", 1, null, "full-name-block")]   // 필수 글자 끝 자리에 사용자가 '종'을 골라도 막는다
    [InlineData("최", "윤종", -1, null, "full-name-block")]
    [InlineData("이", "유정", -1, null, null)]
    [InlineData("김", "주빈", -1, null, null)]
    // 2026-12-08 — 성 경계 성기·변기·사기·진상·임신·배신
    [InlineData("성", "기리", -1, null, "surname-boundary")]
    [InlineData("성", "기현", -1, null, "surname-boundary")]
    [InlineData("변", "기민", -1, null, "surname-boundary")]
    [InlineData("사", "기리", -1, null, "surname-boundary")]
    [InlineData("김", "기리", -1, null, null)]
    [InlineData("성", "현기", -1, null, null)]                // 경계 밖의 기는 성기가 아니다
    [InlineData("진", "상미", -1, null, "surname-boundary")]
    [InlineData("진", "상현", -1, null, "surname-boundary")]
    [InlineData("김", "상미", -1, null, null)]
    [InlineData("진", "민상", -1, null, null)]
    [InlineData("임", "신혜", -1, null, "surname-boundary")]
    [InlineData("임", "신우", -1, null, "surname-boundary")]
    [InlineData("김", "신우", -1, null, null)]
    [InlineData("배", "신혜", -1, null, "surname-boundary")]
    [InlineData("배", "신혜", 0, null, null)]                 // 필수 글자 첫 자리에 사용자가 '신'을 고른 배신혜
    [InlineData("배", "혜신", -1, null, null)]
    // 2026-12-08 — 성명 전체 낱말(예방)
    [InlineData("강", "아지", -1, null, "full-name-word")]
    [InlineData("송", "아지", 0, null, "full-name-word")]     // 필수 글자에서 '아'를 골라도 성명 표는 막는다
    [InlineData("김", "아지", -1, null, null)]
    public void SurnameRejectReason_BoundaryAndFullNameTables(string lastName, string name, int fixedIndex, string? gender, string? expected)
        => Assert.Equal(expected, NamingPrinciples.SurnameRejectReason(lastName, name, fixedIndex: fixedIndex, gender: gender));

    [Fact]
    public async Task AeSae_IsWordNameEverywhere_IncludingUserChosenSyllable()
    {
        // 2026-12-08 — '애새끼' 앞부분. 낱말 표는 사용자가 고른 음절에도 건다(필수 글자 앞 거르기·공용 관문)
        Assert.Equal("word-name", NamingPrinciples.WordNameRejectReason("애새"));
        Assert.True(RequiredCharEngine.IsExcludedName("박", "애새", 1));
        Assert.True(RequiredCharEngine.IsExcludedName("김", "애새", 1));
        // 12/08 덤프: 김·박·남궁 + '새' 끝 자리·여아 9위 → 이제 없다
        var engine = new RequiredCharEngine(_saju);
        foreach (var ln in new[] { "김", "박", "남궁" })
        {
            var cands = await engine.GenerateCandidatesAsync(ln, "새", "last", Birth, "female", "neutral");
            Assert.NotEmpty(cands);
            Assert.DoesNotContain(cands, c => c.Name == "애새");
        }
    }

    [Fact]
    public void BoundaryCaution_IsNotBlockedButFindable()
    {
        Assert.Null(NamingPrinciples.SurnameRejectReason("허", "영호"));
        Assert.Equal("허영", SurnameBoundaryData.BoundaryCautionFor("허", "영호")?.Reading);
        Assert.Null(SurnameBoundaryData.BoundaryCautionFor("김", "치호", fixedIndex: 0)); // 사용자가 고른 '치'
        Assert.Null(SurnameBoundaryData.BoundaryCautionFor("허", "준영"));
    }

    [Theory]
    [InlineData("화연", 0, null)]         // 필수 글자 첫 자리 '화' — 그 글자를 넣으라는 것이 요청이다(결정표 required Q1)
    [InlineData("화연", -1, "forbidden")]
    [InlineData("연화", 0, "forbidden")]  // 고른 자리 밖의 한 글자 금칙어는 그대로
    [InlineData("연화", 1, null)]
    [InlineData("화병", 0, "forbidden")]  // 고른 음절에 걸친 두 글자 금칙어는 그대로
    [InlineData("병준", 0, null)]
    public void SurnameRejectReason_FixedSyllable_OneSyllableForbiddenWordExempt(string name, int fixedIndex, string? expected)
        => Assert.Equal(expected, NamingPrinciples.SurnameRejectReason("김", name, fixedIndex: fixedIndex));

    [Theory]
    [InlineData("호숙", -1, "old-generation")] // 실명 0 — 필수 글자 '호' 첫 자리·쌍둥이에 나왔다
    [InlineData("예숙", -1, "old-generation")]
    [InlineData("우숙", -1, "old-generation")]
    [InlineData("호숙", 1, null)]              // 사용자가 끝 '숙'을 고르면 통과
    [InlineData("숙희", -1, null)]             // 첫 자리 '숙'은 그대로
    [InlineData("민철", -1, null)]             // '-철'·'-순'은 지금도 쓰여 거르지 않는다(끝 '철' 4,160명)
    [InlineData("우선", -1, "word-name")]      // 낱말로 먼저 읽히는 말(실명 103)
    [InlineData("류람", 0, "word-name")]       // 두음 꼴 유람
    [InlineData("태교", -1, "word-name")]
    [InlineData("재수", -1, "word-name")]      // 11/27 판단을 뒤집음
    [InlineData("소한", -1, "word-name")]      // 최 + 소한
    public void CommonRejectReason_OldGenerationAndNewWordTables(string name, int fixedIndex, string? expected)
        => Assert.Equal(expected, NamingPrinciples.CommonRejectReason("김", name, fixedIndex));

    [Fact]
    public void GenderOnlyFullName_ReachesSurnameGateThroughCommonAndCompleted()
    {
        // ② ·③ 이 요청 성별을 ① 까지 넘기는지 — 쌍둥이·필수 글자·희귀 성씨 격자에는 '남' 성이 없어 엔진 격자로는 잡히지 않는다
        Assert.Equal("full-name-word", NamingPrinciples.CompletedNameRejectReason("남", "성미", "female"));
        Assert.Equal("full-name-word", NamingPrinciples.CommonRejectReason("남", "성미", gender: "female"));
        Assert.NotEqual("full-name-word", NamingPrinciples.CompletedNameRejectReason("남", "성미", "male"));
        Assert.NotEqual("full-name-word", NamingPrinciples.CommonRejectReason("남", "성미"));
    }

    [Theory]
    // 결정표 R4 — 실명 350명 넘는 낱말형 10개는 부모 엔진 표(WordLikeRealNames)에만 둔다. 공용 표로 옮기면 다른 엔진의 실명(희귀 성씨 1위 승리 등)이 빠진다
    [InlineData("환희")]
    [InlineData("우리")]
    [InlineData("승리")]
    [InlineData("하라")]
    [InlineData("영광")]
    [InlineData("영웅")]
    [InlineData("은총")]
    [InlineData("이환")]
    [InlineData("동해")]
    [InlineData("신비")]
    public void ParentOnlyWordLikeRealNames_StayOutOfSharedTables(string name)
    {
        Assert.NotNull(NameGenderData.NameCounts(name, minTotal: 351));
        Assert.False(ForbiddenWordData.IsGeneratedWordName(name), $"{name}: 공용 낱말 표");
        Assert.False(ForbiddenWordData.IsNegativeHomophoneName(name), $"{name}: 부정 동음 표");
        Assert.Null(NamingPrinciples.CommonRejectReason("김", name));
        Assert.Equal("word-name", ParentBasedNamingEngine.QualityRejectReason(name, "김", Array.Empty<string>(), Array.Empty<string>()));
    }

    // ═══════════════════════════════════════════════════════════════
    // 두음 꼴 낱말 대조는 실명에 걸지 않는다 (2026-12-01 반박 검토 — 로하·리하)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>첫 음절의 두음 역꼴 — <see cref="DueumForm"/> 를 거치면 <paramref name="word"/> 가 되는 ㄹ·ㄴ 첫소리 꼴(이 ← 리·니, 노 ← 로, 여 ← 려·녀, 유 ← 류·뉴).</summary>
    private static IEnumerable<string> ReverseDueumForms(string word)
    {
        char c = word[0];
        if (c < 0xAC00 || c > 0xD7A3) yield break;
        int code = c - 0xAC00, lead = code / 588, vowel = code % 588 / 28, tail = code % 28;
        bool iotized = vowel is 2 or 6 or 7 or 12 or 17 or 20;
        int[] leads = (lead, iotized) switch
        {
            (11, true) => new[] { 5, 2 },
            (2, false) => new[] { 5 },
            _ => Array.Empty<int>(),
        };
        foreach (var l in leads)
        {
            var form = (char)(0xAC00 + (l * 21 + vowel) * 28 + tail) + word[1..];
            if (DueumForm(form) == word) yield return form;
        }
    }

    [Fact]
    public void DueumReverseForms_OfTableWords_RealNamesPass()
    {
        // 표 낱말의 두음 역꼴이 실명(10명 이상)이면 관문을 지나야 한다 — 표에 낱말을 더할 때 그 역꼴 실명이 말없이 빠지지 않게
        // (같은 날 노하·이하·이유·노원을 넣자 로하 1,530·리하 1,165·리유 264·로원 134명이 필수 글자·창의에서 빠졌다). 역꼴 자체가 표에 있으면 원형 검사가 맡는다
        var bad = new List<string>();
        var passed = new List<string>();
        foreach (var w in WordTable)
            foreach (var r in ReverseDueumForms(w))
            {
                if (!IsRealNameTenPlus(r) || WordTable.Contains(r)) continue;
                if (NamingPrinciples.WordNameRejectReason(r) is { } reason) bad.Add($"{r}({w}): {reason}");
                else passed.Add(r);
            }
        AssertNone(bad, "두음 역꼴이 실명인데 낱말 이름으로 막힘");
        Assert.All(new[] { "로하", "리하", "리유", "로원" }, n => Assert.Contains(n, passed));
    }

    [Theory]
    // 같은 날 낱말 표를 넓히자 두음 꼴로 새로 막혔던 실명(주석 = 두음 꼴) — 필수 글자 로·리·려 첫 자리 2~6위, 창의 실명 풀의 리하
    [InlineData("로하", 1530)] // 노하('노하다')
    [InlineData("리하", 1165)] // 이하(以下)
    [InlineData("리사", 286)]  // 이사
    [InlineData("로한", 271)]  // 노한
    [InlineData("리유", 264)]  // 이유(낱말 실명 53명보다 많다)
    [InlineData("로원", 134)]  // 노원
    [InlineData("려한", 26)]   // 여한
    [InlineData("로린", 10)]   // 노린 — 문턱 10명 그대로
    // 그 전부터 막히던 실명도 같은 규칙으로 풀린다
    [InlineData("류아", 99)]   // 유아
    [InlineData("리민", 21)]   // 이민(옛 BT-1 사례 — ToolAccuracyRegressionTests 의 막는 목록에서 옮김)
    public void DueumForm_OfRealName_IsNotAWordName(string name, long births)
    {
        var n = NameGenderData.NameCounts(name, minTotal: 10);
        Assert.NotNull(n);
        Assert.Equal(births, n!.Value.m + n.Value.f);
        Assert.DoesNotContain(name, WordTable);
        Assert.Contains(DueumForm(name), WordTable); // 두음 꼴이 표에 있어야 이 사례다
        Assert.Null(NamingPrinciples.WordNameRejectReason(name));
        Assert.Null(NamingPrinciples.CommonRejectReason("김", name, fixedIndex: 0)); // 필수 글자에서 첫 음절을 고른 경우
        Assert.False(RequiredCharEngine.IsExcludedName("김", name), name);
    }

    [Theory]
    [InlineData("련민", "연민")] // 실명이 아니면 두음 꼴 낱말로 그대로 막는다
    [InlineData("룡도", "용도")]
    [InlineData("리복", "이복")]
    [InlineData("류람", "유람")]
    public void DueumForm_OfNonRealName_StillWordName(string name, string dueum)
    {
        Assert.False(IsRealNameTenPlus(name));
        Assert.Equal(dueum, DueumForm(name));
        Assert.Equal("word-name", NamingPrinciples.WordNameRejectReason(name));
        Assert.Equal("word-name", NamingPrinciples.CommonRejectReason("김", name, fixedIndex: 0));
        Assert.True(RequiredCharEngine.IsExcludedName("김", name), name);
    }

    [Theory]
    [InlineData("로", "로하")]
    [InlineData("로", "로원")]
    [InlineData("리", "리하")]
    public async Task RequiredChar_ChosenFirstSyllable_KeepsRealNameWhoseDueumFormIsAWord(string ch, string expected)
    {
        // 반박 검토 재덤프: 필수 글자 첫 자리 '로'의 로하(옛 2위)·로원, '리'의 리하가 두음 꼴 낱말로 사라졌다
        var engine = new RequiredCharEngine(_saju);
        foreach (var ln in new[] { "김", "박" })
        {
            var names = (await engine.GenerateCandidatesAsync(ln, ch, "first", Birth, "none", "neutral")).Select(c => c.Name).ToList();
            Assert.Contains(expected, names);
        }
    }

    [Theory]
    [InlineData("김", "미수", "word-name")]      // 부모 탭 덤프의 생성 낱말(미수·정성·수재·경영·수양·유사·소요·미로)
    [InlineData("김", "정성", "word-name")]
    [InlineData("김", "수재", "word-name")]
    [InlineData("김", "경영", "word-name")]
    [InlineData("김", "수양", "word-name")]
    [InlineData("김", "유사", "word-name")]
    [InlineData("김", "소요", "word-name")]
    [InlineData("김", "미로", "word-name")]
    [InlineData("김", "환희", "word-name")]      // 흔한 실명 10개는 부모 엔진 표에 남는다
    [InlineData("김", "보석", "word-name")]      // 공용 표로 옮긴 것도 계속 걸린다
    [InlineData("김", "정은", "full-name-block")] // 어머니 은정 뒤집기 1위였다
    [InlineData("노", "예준", "surname-boundary")]
    [InlineData("이", "상한", "word-name")] // 합친 뒤 재훑기에서 상한('상한 음식')을 생성 부정 표에 넣어 낱말 표가 먼저 잡는다(미학 접두 표·성명 전체 표에도 있다)
    public void ParentQualityRejectReason_NewTables(string lastName, string name, string expected)
        => Assert.Equal(expected, ParentBasedNamingEngine.QualityRejectReason(name, lastName, Array.Empty<string>(), Array.Empty<string>()));

    [Fact]
    public void ParentQualityRejectReason_GenderOnlyFullName()
    {
        Assert.Equal("full-name-word", ParentBasedNamingEngine.QualityRejectReason("성미", "남", Array.Empty<string>(), Array.Empty<string>(), "female"));
        Assert.NotEqual("full-name-word", ParentBasedNamingEngine.QualityRejectReason("성미", "남", Array.Empty<string>(), Array.Empty<string>(), "male"));
    }

    [Theory]
    [InlineData("미아", "female", "word-name")]        // 迷兒
    [InlineData("로자", "female", "old-generation")]   // Rosa 는 로사가 남는다
    [InlineData("로사", "female", null)]               // 두음 꼴 '노사'는 보지 않는다(음역)
    [InlineData("해리", "male", "opposite-gender")]    // 해리 845명 여 89%
    [InlineData("해리", "female", null)]
    [InlineData("조지", "male", null)]                 // George 의 표준 음역 — 낱말 표 예외
    [InlineData("소피아", "female", null)]             // 한 글자 금칙어 '피'는 음역에 대지 않는다
    [InlineData("피터", "male", null)]
    [InlineData("필립", "male", null)]                 // 출생 통계 없는 음역은 성별을 보지 않는다
    public void DualDefaultList_RejectReason(string koreanName, string gender, string? expected)
        => Assert.Equal(expected, DualNameEngine.DefaultListRejectReason("김", koreanName, gender));

    [Theory]
    // 2026-12-11 — 성과 같은 첫 글자. 출생 수 순서(결정 11-1)가 이이안·유유나를 1위로 올려 다른 생성 경로와 같은 규칙을 건다
    [InlineData("이", "이안", "male", "child-surname")]
    [InlineData("유", "유나", "female", "child-surname")]
    [InlineData("하", "하나", "none", "child-surname")]
    [InlineData("김", "이안", "male", null)]
    [InlineData("이", "리안", "male", null)]      // 두음 꼴은 보지 않는다(음역은 적힌 대로 읽는다)
    [InlineData("피", "피터", "male", "child-surname")]
    public void DualDefaultList_RejectReason_ChildSurname(string lastName, string koreanName, string gender, string? expected)
        => Assert.Equal(expected, DualNameEngine.DefaultListRejectReason(lastName, koreanName, gender));

    [Fact]
    public void EnglishMap_DanielAndEthan_WordTransliterationsRemoved()
    {
        var daniel = EnglishKoreanNameMap.FindByEnglishName("Daniel").SelectMany(m => m.Korean).ToList();
        var ethan = EnglishKoreanNameMap.FindByEnglishName("Ethan").SelectMany(m => m.Korean).ToList();
        Assert.Equal(new[] { "다니엘" }, daniel); // 斷熱
        Assert.Equal(new[] { "이든" }, ethan);    // 異端
    }

    // ═══════════════════════════════════════════════════════════════
    // 엔진 출력 ∩ 표 = 공집합 (G10 ①)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Creative_Output_AvoidsTables_AndKeepsThirtyPerCall()
    {
        var engine = new CreativeNamingEngine();
        var bad = new List<string>();
        var shortCalls = new List<string>();
        // 2026-12-08 결정 9 의 성(추·염·함·임·심·황보·변·빈·엄·조·박·제갈)을 더함
        foreach (var ln in new[] { "김", "이", "박", "고", "하", "노", "모", "구", "추", "허", "채", "남", "설", "매",
                     "염", "함", "임", "심", "황보", "변", "빈", "엄", "조", "제갈" })
        foreach (var g in Genders)
        {
            var cands = await engine.GenerateCandidatesAsync(ln, g, "neutral", 30);
            if (cands.Count < 30) shortCalls.Add($"{ln}/{g}: {cands.Count}");
            foreach (var c in cands)
            {
                if (InWordTable(c.Name)) bad.Add($"{ln}/{g} 낱말 {c.FullName}");
                if (BoundaryForbiddenHit(ln, c.Name) is { } fw) bad.Add($"{ln}/{g} 경계 금칙어 {c.FullName}({fw})");
                if (BoundaryHit(ln, c.Name) is { } r) bad.Add($"{ln}/{g} 성 경계 {c.FullName}({r})");
                if (FullNameHit(ln, c.Name, g)) bad.Add($"{ln}/{g} 성명 {c.FullName}");
            }
        }
        AssertNone(bad, "창의 출력이 표에 걸림");
        Assert.True(shortCalls.Count == 0, "30개를 못 채운 호출: " + string.Join(", ", shortCalls));
    }

    [Fact]
    public async Task DualDefaultList_Output_AvoidsTables()
    {
        var engine = new DualNameEngine(_saju, _yongshin);
        var bad = new List<string>();
        foreach (var ln in new[] { "김", "이", "노", "피", "허", "함", "제갈", "황보", "조", "박", "유", "하", "한", "나", "마", "안" })
        foreach (var g in Genders)
        {
            var list = await engine.GenerateDualNamesAsync(ln, null, Birth, g, "neutral");
            Assert.True(list.Count >= 15, $"{ln}/{g}: {list.Count}개"); // 성과 같은 첫 글자를 걸러도 목록이 짧아지지 않는다(가장 짧은 성 함·남 16)
            foreach (var c in list)
            {
                var n = c.KoreanName;
                if (n != "조지" && WordTable.Contains(n)) bad.Add($"{ln}/{g} 낱말 {n}");
                if (BoundaryForbiddenHit(ln, n) is { } fw) bad.Add($"{ln}/{g} 경계 금칙어 {ln}{n}({fw})");
                if (BoundaryHit(ln, n) is { } r) bad.Add($"{ln}/{g} 성 경계 {ln}{n}({r})");
                if (FullNameHit(ln, n, g)) bad.Add($"{ln}/{g} 성명 {ln}{n}");
                if (n.EndsWith('자')) bad.Add($"{ln}/{g} -자 {n}");
                if (ln.Contains(n[0])) bad.Add($"{ln}/{g} 성과 같은 첫 글자 {ln}{n}");
                // 출생 통계(20명 이상)가 있는 이름은 요청 성별 반대로 70% 이상 기울면 안 된다 — 통계 원자료로 센다
                if (g != "none" && NameGenderData.NameCounts(n) is { } cnt)
                {
                    double female = (double)cnt.f / (cnt.m + cnt.f);
                    if ((g == "male" ? female : 1 - female) >= 0.70) bad.Add($"{ln}/{g} 반대 성별 {n}({cnt.m}/{cnt.f})");
                }
            }
            var names = list.Select(c => c.KoreanName).ToList();
            Assert.DoesNotContain("단열", names);
            Assert.DoesNotContain("이단", names);
            if (g == "female") Assert.Contains("소피아", names);
            if (g == "male" && ln != "피") Assert.Contains("피터", names);
        }
        AssertNone(bad, "이중 이름 기본 목록이 표에 걸림");
    }

    [Theory]
    // 프런트 frontend/tests/fix1127-dual.test.mjs 의 SERVER_KIM_DEFAULT 와 같은 목록 — 그 테스트가 서버 자료로 기본 목록을 다시 세어(defaultDualList) 화면 머리 문장을 확인한다.
    // 엔진(DefaultListRejectReason·지도)을 바꾸면 이 목록과 프런트 시뮬레이션을 함께 고칠 것(2026-12-01 반박 검토 — 단열 삭제가 프런트 테스트를 깨뜨렸다)
    // 2026-12-08 결정 11-1: 관문을 지난 후보 전부에서 출생 수(남녀 합, 20명 미만 0) 내림차순 → 지도 순서로 20개(옛 목록은 지도 순서 앞 20개 — 필립·요한·피터 …)
    [InlineData("none", "Eugene 유진|Yuna 유나|Ian 이안|Hana 하나|Sean 시안|Ryan 리안|Hannah 한나|John 요한|Rina 리나|Noah 노아|Nara 나라|Isaac 이삭|Harry 해리|Sera 세라|Dana 다나|Sarah 사라|Aaron 아론|Luna 루나|Philip 필립|Zoe 조이")]
    [InlineData("male", "Ian 이안|Sean 시안|Ryan 리안|John 요한|Noah 노아|Isaac 이삭|Aaron 아론|Philip 필립|Nathan 나단|Liam 리암|Adam 아담|Peter 피터|Ryan 라이언|Isaac 아이작|Anthony 안토니|George 조지|Jonathan 조나단|Jonathan 요나단|Matthew 마태")]
    [InlineData("female", "Yuna 유나|Hana 하나|Hannah 한나|Rina 리나|Nara 나라|Sera 세라|Dana 다나|Sarah 사라|Luna 루나|Zoe 조이|Ruby 루비|Sora 소라|Irene 이린|Rosa 로사|Nina 니나|Sophia 소피아|Olivia 올리비아|Naomi 나오미|Maria 마리아|Julia 줄리아")]
    public async Task DualDefaultList_Kim_MatchesFrontendSimulation(string gender, string expected)
    {
        var engine = new DualNameEngine(_saju, _yongshin);
        var list = await engine.GenerateDualNamesAsync("김", null, Birth, gender, "neutral");
        Assert.Equal(expected.Split('|'), list.Select(c => $"{c.EnglishEquivalent} {c.KoreanName}").ToArray());
    }

    [Fact]
    public async Task DualUserEnteredName_NotFiltered_AndEmptyResultHandled()
    {
        var engine = new DualNameEngine(_saju, _yongshin);
        // 사용자가 넣은 영어 이름은 관문을 거치지 않는다 — Mia 는 미아(낱말 표)라도 그대로
        var mia = await engine.GenerateDualNamesAsync("김", "Mia", Birth, "female", "neutral");
        Assert.Contains(mia, c => c.KoreanName == "미아");
        // Daniel 은 다니엘('엘' 음절에 쓸 한자 없음)만 남아 0개 — 예외 없이 빈 목록
        var daniel = await engine.GenerateDualNamesAsync("김", "Daniel", Birth, "male", "neutral");
        Assert.Empty(daniel);
        // Ethan 도 이든('든' 음절에 쓸 한자 없음)만 남아 0개 — 그래서 화면 예시(/search·Hero·입력 오류 문장)를 Noah 로 바꿨다
        Assert.Empty(await engine.GenerateDualNamesAsync("김", "Ethan", Birth, "male", "neutral"));
        Assert.NotEmpty(await engine.GenerateDualNamesAsync("김", "Noah", Birth, "male", "neutral"));
    }

    [Fact]
    public async Task Parent_Output_AvoidsTables()
    {
        var engine = new ParentBasedNamingEngine(new NamePoolEngine(_saju), new NameReversalEngine());
        var bad = new List<string>();
        var parents = new (string father, string mother)[] { ("성호", "은정"), ("민수", "지영"), ("재훈", "수진") };
        foreach (var ln in new[] { "김", "노", "고", "이", "함", "임", "추" })
        foreach (var (father, mother) in parents)
        foreach (var kw in new string?[] { null, "빛", "사랑", "희망" })
        foreach (var g in Genders)
        {
            var cands = await engine.GenerateCandidatesAsync(ln, ln, father, "박", mother, kw, Birth, g, "neutral");
            foreach (var c in cands)
            {
                if (InWordTable(c.Name)) bad.Add($"{ln}/{father}/{mother}/{kw}/{g} 낱말 {c.Name}");
                if (BoundaryForbiddenHit(ln, c.Name) is { } fw) bad.Add($"{ln}/{g} 경계 금칙어 {ln}{c.Name}({fw})");
                if (BoundaryHit(ln, c.Name) is { } r) bad.Add($"{ln}/{g} 성 경계 {ln}{c.Name}({r})");
                if (FullNameHit(ln, c.Name, g)) bad.Add($"{ln}/{father}/{mother}/{g} 성명 {ln}{c.Name}");
            }
        }
        AssertNone(bad, "부모 기반 출력이 표에 걸림");
    }

    [Theory]
    [InlineData("none")]
    [InlineData("female")]
    public async Task Parent_KeywordLight_NoCheol(string gender)
    {
        // 결정표 M1 — '빛' 성별 무관 1~4위가 철호·철현·철희·철환(哲 '밝을 철' = 사리에 밝다)이었다
        var engine = new ParentBasedNamingEngine(new NamePoolEngine(_saju), new NameReversalEngine());
        foreach (var ln in new[] { "김", "이", "박" })
        {
            var cands = await engine.GenerateCandidatesAsync(ln, null, null, null, null, "빛", Birth, gender, "neutral");
            Assert.True(cands.Count >= 5, $"{ln}: {cands.Count}");
            Assert.DoesNotContain(cands, c => (c.Hanja ?? "").Contains('哲'));
        }
    }

    [Fact]
    public async Task StandardPoolAndTwin_Output_AvoidsTables()
    {
        var pool = new NamePoolEngine(_saju);
        var twin = new TwinNameEngine(_saju);
        var bad = new List<string>();
        // 성·변·진·임·배 = 2026-12-08 재심사 경계(성기·변기·진상·임신·배신 — 사기는 '사'가 이미 있다), 염·함·심·황보·빈·엄·조·박 = 같은 날 결정 9
        foreach (var ln in new[] { "김", "이", "노", "추", "고", "사", "오", "도", "성", "변", "진", "임", "배", "염", "함", "심", "황보", "빈", "엄", "조", "박" })
        foreach (var g in Genders)
        {
            var names = (await pool.GenerateCandidatesAsync(ln, Birth, g, "neutral")).Select(n => (n, src: "기본")).ToList();
            foreach (var set in await twin.GenerateTwinSetsAsync(ln, Birth, g, "neutral", 2, null))
                names.AddRange(set.Names.Select(n => (n, src: "쌍둥이")));
            foreach (var (n, src) in names)
            {
                if (InWordTable(n)) bad.Add($"{src} {ln}/{g} 낱말 {n}");
                if (BoundaryForbiddenHit(ln, n) is { } fw) bad.Add($"{src} {ln}/{g} 경계 금칙어 {ln}{n}({fw})");
                if (BoundaryHit(ln, n) is { } r) bad.Add($"{src} {ln}/{g} 성 경계 {ln}{n}({r})");
                // 기본 추천 풀은 성별을 관문에 넘기지 않아 성별 한정 성명(여아 남성미)은 쌍둥이만 본다
                if (FullNameHit(ln, n, src == "쌍둥이" ? g : null)) bad.Add($"{src} {ln}/{g} 성명 {ln}{n}");
                if (n.Length == 2 && n[1] == '숙') bad.Add($"{src} {ln}/{g} -숙 {n}");
            }
        }
        AssertNone(bad, "기본 추천·쌍둥이 출력이 표에 걸림");
    }

    [Fact]
    public async Task RequiredChar_Output_AvoidsTables_ExceptUserChosenBoundary()
    {
        var engine = new RequiredCharEngine(_saju);
        var bad = new List<string>();
        int userChosenBoundary = 0;
        // 함 + '아'(소리 경계 [하마] — 고른 음절이면 사용자 선택), 김 + '식'(김우식 [기무식] — 고른 음절이어도 금칙어 소리는 막는다, 2026-12-08 결정 9-3),
        // 이 + '재'·박 + '정'(이재명·박정희 — 고른 음절이어도 성명 전체 표는 막는다, 결정 9-4)·박 + '지'(박아지 [바가지]).
        // 뒤에 더한 짝: 앞부분이 두 음절인 쌍의 끝 음절을 고른 호출 — 황보 + 우·아·영(진우·진아·진영 [보지]), 변·빈 + 이(솔이)
        var pairs = (from s in new[] { "김", "이", "노", "추", "박", "오", "함" }
                     from c in new[] { "예", "별", "호", "하", "숙", "정", "수", "지", "주", "선", "아", "식", "재" }
                     select (s, c))
            .Concat(new[] { ("황보", "우"), ("황보", "아"), ("황보", "영"), ("변", "이"), ("빈", "이") });
        foreach (var (ln, ch) in pairs)
        foreach (var pos in new[] { "first", "last", "any" })
        foreach (var g in Genders)
        {
            foreach (var c in await engine.GenerateCandidatesAsync(ln, ch, pos, Birth, g, "neutral"))
            {
                int fixedIndex = c.Position == "first" ? 0 : 1;
                if (InWordTable(c.Name)) bad.Add($"{ln}/{ch}/{pos}/{g} 낱말 {c.Name}");
                if (BoundaryForbiddenHit(ln, c.Name) is { } fw) bad.Add($"{ln}/{ch}/{pos}/{g} 경계 금칙어 {ln}{c.Name}({fw})");
                if (BoundaryHit(ln, c.Name, fixedIndex) is { } r) bad.Add($"{ln}/{ch}/{pos}/{g} 성 경계 {ln}{c.Name}({r})");
                else if (BoundaryHit(ln, c.Name) != null) userChosenBoundary++;
                if (FullNameHit(ln, c.Name, g)) bad.Add($"{ln}/{ch}/{pos}/{g} 성명 {ln}{c.Name}");
                if (c.Name[1] == '숙' && fixedIndex != 1) bad.Add($"{ln}/{ch}/{pos}/{g} -숙 {c.Name}");
            }
        }
        AssertNone(bad, "필수 글자 출력이 표에 걸림");
        // 사용자가 고른 음절이 만든 경계(이 + 별X '이별', 노 + 예X '노예')는 그대로 나온다 — 그 글자를 넣으라는 것이 요청이다
        Assert.True(userChosenBoundary > 0, "사용자가 고른 음절의 경계 예외가 격자에서 한 번도 쓰이지 않았다");
    }

    [Fact]
    public async Task RareSurname_Output_AvoidsTables()
    {
        var engine = new RareSurnameEngine();
        var bad = new List<string>();
        foreach (var ln in new[] { "독고", "황보", "제갈", "사", "빈", "탁", "봉", "피", "위", "변", "추", "함", "임", "엄", "염", "감" })
        foreach (var g in Genders)
        {
            var r = await engine.AnalyzeAndRecommendAsync(ln, Birth, g, "neutral", 20);
            foreach (var c in r.Candidates)
            {
                if (InWordTable(c.Name)) bad.Add($"{ln}/{g} 낱말 {c.Name}");
                if (BoundaryForbiddenHit(ln, c.Name) is { } fw) bad.Add($"{ln}/{g} 경계 금칙어 {ln}{c.Name}({fw})");
                if (BoundaryHit(ln, c.Name) is { } b) bad.Add($"{ln}/{g} 성 경계 {ln}{c.Name}({b})");
                if (FullNameHit(ln, c.Name, g)) bad.Add($"{ln}/{g} 성명 {ln}{c.Name}");
            }
        }
        AssertNone(bad, "희귀 성씨 출력이 표에 걸림");
    }

    [Fact]
    public async Task ThreeSyllableAndPureKorean_Output_AvoidsBoundaryAndFullNameTables()
    {
        // 두 엔진은 SurnameRejectReason 을 부르므로 성 경계·성명 전체 표가 따라 들어간다(낱말 표는 이 갈래 범위 밖 — 결정표 G6·G7)
        var three = new ThreeSyllableEngine();
        var pure = new PureKoreanNameEngine();
        var bad = new List<string>();
        foreach (var ln in new[] { "노", "이", "차", "엄", "하", "변", "사", "안", "피", "임", "함", "심", "빈", "염", "추", "조", "박", "황보", "제갈" })
        {
            foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                foreach (var c in await three.GenerateCandidatesAsync(ln, "none", "neutral", type, 30))
                {
                    if (BoundaryForbiddenHit(ln, c.Name) is { } fw) bad.Add($"3글자 {ln}/{type} 경계 금칙어 {ln}{c.Name}({fw})");
                    if (BoundaryHit(ln, c.Name) is { } r) bad.Add($"3글자 {ln}/{type} 성 경계 {ln}{c.Name}({r})");
                    if (FullNameHit(ln, c.Name, null)) bad.Add($"3글자 {ln}/{type} 성명 {ln}{c.Name}");
                }
            foreach (var g in Genders)
                foreach (var c in await pure.GenerateCandidatesAsync(ln, g, "neutral", 30))
                {
                    if (BoundaryForbiddenHit(ln, c.Name) is { } fw) bad.Add($"순우리말 {ln}/{g} 경계 금칙어 {ln}{c.Name}({fw})");
                    if (BoundaryHit(ln, c.Name) is { } r) bad.Add($"순우리말 {ln}/{g} 성 경계 {ln}{c.Name}({r})");
                    if (FullNameHit(ln, c.Name, g)) bad.Add($"순우리말 {ln}/{g} 성명 {ln}{c.Name}");
                }
        }
        AssertNone(bad, "3글자·순우리말 출력이 성 경계·성명 표에 걸림");
    }
}
