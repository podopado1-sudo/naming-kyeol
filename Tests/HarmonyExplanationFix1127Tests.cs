using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 버그 목록 조화·설명 갈래(BE-2 + 수리사격 결정) 회귀.
/// suri-sagyeok-definition · pronunciation-label-is-aesthetic · rarity-caution-decade · explanation-strengths-vs-scoring · analysis-dominant-element-tie.
/// 기대값은 검사 대상 함수를 거치지 않고 테스트 안에서 따로 센다(획수는 사전, 관계는 아래 손 표, 소점수는 미학 breakdown).
/// </summary>
public class HarmonyExplanationFix1127Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();
    private readonly ExplanationEngine _explanation = new();

    public HarmonyExplanationFix1127Tests()
    {
        HanjaData.LoadExternalData();
    }

    private ScoringService Scoring() => new(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());

    private static readonly DateTime Birth = new(2025, 3, 2);

    private static readonly string[] Names =
    {
        "서윤", "지호", "하늘", "민준", "서연", "지우", "도윤", "하은", "민수", "지훈", "가경", "병호", "나연", "하루", "빛나", "태유",
        "하하", "도건", "규도", "준", "린", "서아린", "하늘빛",
    };
    private static readonly string[] Surnames = { "김", "이", "허", "남궁", "황보" };

    // ═══════════════════════════════════════════════════════════════
    // 수리사격 — 통용 원형이정
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(8, new[] { 10, 4 }, 14, 18, 12, 22)]         // 김서윤(金 8 · 書 10 · 允 4) — 버그 보고의 통용 값(옛 산식 10 · 18 · 14 · 22)
    [InlineData(6, new[] { 14, 7 }, 21, 20, 13, 27)]         // 박영수(朴 6 · 榮 14 · 秀 7) — TAROT cafe 수리론 예
    [InlineData(19, new[] { 12 }, 12, 31, 19, 31)]           // 외자 鄭雄 — 이격 = 성씨 획수만(TAROT cafe)
    [InlineData(8, new[] { 5 }, 5, 13, 8, 13)]               // 외자 — 인터넷 한국작명연구원 예(성 8 · 이름 5)
    [InlineData(19, new[] { 16 }, 16, 35, 19, 35)]           // 복성 외자 南宮錫 — 성 = 南 9 + 宮 10
    [InlineData(5, new[] { 4, 15 }, 19, 9, 20, 24)]          // 복성 乙支文德 — 성 = 乙 1 + 支 4
    [InlineData(8, new[] { 4, 4, 3 }, 11, 12, 15, 19)]       // 이름 세 글자 김마리아 — 신비사주 오격 예(첫 글자 = 상명자, 나머지 = 하명자)
    [InlineData(8, new[] { 0, 4 }, 4, 8, 12, 12)]            // 첫 칸을 비운 요청(0획)
    public void SuriSagyeok_IsTheCommonWonHyeongIJeong(int surname, int[] name, int won, int hyeong, int i, int jeong)
        => Assert.Equal((won, hyeong, i, jeong), HarmonyEngine.SuriSagyeok(surname, name));

    private static HanjaPicks Picks(string name, string lastName, string nameHanja)
    {
        var (picks, problem) = HanjaInput.Resolve(name, lastName, nameHanja, null);
        Assert.True(problem == null, problem?.Message);
        return picks ?? throw new InvalidOperationException("지정 없음으로 접혔다");
    }

    [Theory]
    [InlineData("서윤", "김", "書允", "원격 14(피하는 수) · 형격 18(길한 수) · 이격 12(피하는 수) · 정격 22(피하는 수)")]
    [InlineData("준", "김", "峻", "원격 10(피하는 수) · 형격 18(길한 수) · 이격 8(길한 수) · 정격 18(길한 수)")]
    [InlineData("준", "남궁", "峻", "원격 10(피하는 수) · 형격 29(길한 수) · 이격 19(피하는 수) · 정격 29(길한 수)")]
    [InlineData("서아린", "김", "書娥麟", "원격 43(피하는 수) · 형격 18(길한 수) · 이격 41(길한 수) · 정격 51(보통)")]
    public async Task SuriNote_PickedHanja_ShowsTheCommonValues(string name, string lastName, string hanja, string expected)
    {
        var b = await new HarmonyEngine(_saju, _yongshin).CalculateScoreWithBreakdownAsync(name, lastName, Birth, "none", null, Picks(name, lastName, hanja));
        Assert.Contains($"수리사격(전통 81수리, 참고): {expected}", b.Notes);
    }

    /// <summary>자동 배정 격자 — 노트의 네 값이 배정 한자 획수와 성씨 대표 한자 획수로 따로 센 통용 값과 같다.</summary>
    [Fact]
    public async Task SuriNote_AutoPath_MatchesIndependentCount_OnGrid()
    {
        var engine = new HarmonyEngine(_saju, _yongshin);
        int rows = 0, single = 0, three = 0;
        foreach (var name in Names)
            foreach (var lastName in Surnames)
                foreach (var gender in new[] { "male", "female" })
                {
                    var b = await engine.CalculateScoreWithBreakdownAsync(name, lastName, Birth, gender);
                    var note = b.Notes.FirstOrDefault(n => n.StartsWith("수리사격(전통 81수리, 참고): "));
                    if (note == null) continue;   // 획수 부족으로 생략·전 음절 한자 없음
                    rows++;
                    var m = Regex.Match(note, @"원격 (\d+)\(.+?\) · 형격 (\d+)\(.+?\) · 이격 (\d+)\(.+?\) · 정격 (\d+)\(");
                    Assert.True(m.Success, note);

                    // 성씨 획수 = 대표 한자 표의 글자 획수 합(복성은 두 글자) — 표 밖 성씨는 격자에 넣지 않았다
                    int s = SurnameData.RepresentativeHanja[lastName].EnumerateRunes()
                        .Sum(r => HanjaData.FindByCharacter(r.ToString())!.StrokeCount);
                    var n = b.SelectedHanja.Select(h => h?.StrokeCount ?? 0).ToList();
                    int first = n[0], rest = n.Skip(1).Sum();
                    var expected = n.Count == 1
                        ? (first, s + first, s, s + first)
                        : (first + rest, s + first, s + rest, s + first + rest);
                    if (n.Count == 1) single++;
                    if (n.Count == 3) three++;
                    Assert.Equal(expected, (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value)));
                }
        Assert.True(rows >= 150 && single >= 10 && three >= 5, $"행 {rows} · 외자 {single} · 3음절 {three}");
    }

    // ═══════════════════════════════════════════════════════════════
    // 발음 라벨 · 유니크 낱말 · 리듬 강점 — 실제 채점(미학 breakdown)과 같은 숫자
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task SubScoreHelpers_AreTheAestheticBreakdownValues()
    {
        var aesthetic = new AestheticEngine();
        foreach (var name in Names.Concat(new[] { "쁘쁘쁘쁘", "김", "강철민", "한결솔빛" }))
        {
            var b = await aesthetic.CalculateScoreWithBreakdownAsync(name, "김", "neutral", "none");
            Assert.Equal(b.PronunciationScore, ExplanationEngine.PronunciationPoints(name));
            Assert.Equal(b.RhythmScore, ExplanationEngine.RhythmPoints(name));
        }
    }

    /// <summary>
    /// /evaluate 와 같은 경로(ScoringService → GenerateDetailedReasonsAsync) — 발음 줄의 숫자는 미학 표 발음 행(/30), 리듬 강점은 리듬 행이
    /// 그 음절 수의 최고점일 때만, 강점에 약점 조각('딱딱') 없음, 유니크 주의에 연대 없음, 옛 낱말('독창성'·'조합 어색'·'(최적)'·'역방향') 없음.
    /// </summary>
    [Fact]
    public async Task DetailedReasons_NumbersFollowTheScoring_OnGrid()
    {
        var scoring = Scoring();
        int pronStrength = 0, rhythmStrength = 0, lowCaution = 0;
        foreach (var name in Names)
            foreach (var lastName in Surnames)
                foreach (var gender in new[] { "male", "female" })
                {
                    var score = await scoring.EvaluateAsync(name, lastName, Birth, gender, "neutral");
                    var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, score.AestheticScore, score.HarmonyScore,
                        score.RarityScore, gender, "neutral", score.Aesthetic.GenerationFit, score.AssignedHanja);
                    var all = ex.Strengths.Concat(ex.Cautions).Append(ex.PronunciationNote).ToList();
                    var where = $"{lastName}{name}({gender})";

                    int p = score.Aesthetic.PronunciationScore;
                    Assert.StartsWith($"발음 {p}/30", ex.PronunciationNote);
                    Assert.All(all.Where(l => l.StartsWith("발음 ")), l => Assert.StartsWith($"발음 {p}/30", l));
                    Assert.DoesNotContain(all, l => l.Contains($"발음 {score.AestheticScore}점"));
                    if (ex.Strengths.Any(l => l.StartsWith("발음 "))) { pronStrength++; Assert.True(p >= 27, where); }

                    int maxRhythm = (int)(Math.Min(100, 70 + 5 * (name.Length - 1)) * 0.25);
                    bool rhythmTop = name.Length >= 2 && score.Aesthetic.RhythmScore == maxRhythm;
                    // 강점은 4줄까지라 리듬 줄(뒤쪽)이 밀릴 수 있다 — 뜨면 최고점이어야 하고, 최고점이면서 자리가 남았으면 떠야 한다
                    bool rhythmLine = ex.Strengths.Any(l => l.StartsWith("리듬 "));
                    if (rhythmLine) Assert.True(rhythmTop, where);
                    if (rhythmTop && ex.Strengths.Count < 4) Assert.True(rhythmLine, where);
                    if (rhythmLine)
                    {
                        rhythmStrength++;
                        Assert.Contains($"리듬 {score.Aesthetic.RhythmScore}점 — {name.Length}음절 최고점", ex.Strengths.Single(l => l.StartsWith("리듬 ")));
                    }

                    if (ex.Cautions.Any(l => l.StartsWith("미학 "))) { lowCaution++; Assert.True(score.AestheticScore < 60, where); }

                    Assert.DoesNotContain(ex.Strengths, l => l.Contains("딱딱"));
                    Assert.DoesNotContain(all, l => l.Contains("독창성") || l.Contains("조합 어색") || l.Contains("(최적)") || l.Contains("역방향")
                        || Regex.IsMatch(l, @"^유니크 \d+점 — .*\d{4}년대"));
                    // 성씨 연음 줄은 화면 표에 없는 척도('N/25')를 싣지 않는다(합친 뒤 런타임 검증 — 조화 표 '발음오행 /25'와 어긋나 보였다)
                    Assert.All(ex.Strengths.Where(l => l.StartsWith("성씨 연음")), l => Assert.StartsWith("성씨 연음 — ", l));
                    Assert.DoesNotContain(all, l => l.Contains("/25"));
                }
        Assert.True(pronStrength >= 20 && rhythmStrength >= 5, $"발음 강점 {pronStrength} · 리듬 강점 {rhythmStrength} · 미학 주의 {lowCaution}");
    }

    [Fact]
    public async Task Pronunciation_FullMarks_ButLowAesthetic_IsNotBlamedOnPronunciation()
    {
        // 허하다 — 발음 30/30 인데 '허하다' 낱말 감점으로 미학이 낮다(옛 '발음 32점 — 조합 어색 가능').
        // 합칠 때 바꿈(2026-11-27): 처음 예시 허하하는 허씨 성 글자만으로 받던 감점에 기댔는데, 미학 갈래(surname-penalized-alone)가 그 감점을 없앴다
        var score = await Scoring().EvaluateAsync("하다", "허", Birth, "none", "neutral");
        Assert.Equal(30, score.Aesthetic.PronunciationScore);
        Assert.True(score.AestheticScore < 60, $"미학 {score.AestheticScore}");
        var ex = await _explanation.GenerateDetailedReasonsAsync("하다", "허", score.AestheticScore, score.HarmonyScore, score.RarityScore,
            "none", "neutral", score.Aesthetic.GenerationFit, score.AssignedHanja);
        Assert.StartsWith("발음 30/30 — 받침 0개", ex.PronunciationNote);
        Assert.DoesNotContain(ex.Cautions, c => c.StartsWith("발음 "));
    }

    [Fact]
    public async Task Reasons_PronunciationLine_IsThePronunciationRow()
    {
        // 카드·/analysis 이유 — 옛 줄 '발음 66점 — 받침 1개 …'(66 = 미학 총점)
        var reasons = await _explanation.GenerateReasonsAsync("서윤", 66, 58);
        Assert.Contains("발음 27/30 — 받침 1개 / 부드러운 자음 100%", reasons);
        Assert.DoesNotContain(reasons, r => r.StartsWith("발음 66"));
    }

    [Fact]
    public async Task RarityCaution_HasNoDecade_NextToGenerationSentence()
    {
        // 김민수 · 2025 — 세대 문장('1980년대 …')과 옛 '독창성 10점 — 2020년대 인기 이름'이 나란히 떴다
        var score = await Scoring().EvaluateAsync("민수", "김", Birth, "male", "neutral");
        Assert.Equal(10, score.RarityScore);
        var ex = await _explanation.GenerateDetailedReasonsAsync("민수", "김", score.AestheticScore, score.HarmonyScore, score.RarityScore,
            "male", "neutral", score.Aesthetic.GenerationFit, score.AssignedHanja);
        Assert.Contains(ex.Cautions, c => c.StartsWith("세대 감각 — "));
        Assert.Contains("유니크 10점 — 아주 흔한 이름", ex.Cautions);
        Assert.DoesNotContain(ex.Cautions, c => c.Contains("2020년대"));
    }

    // ═══════════════════════════════════════════════════════════════
    // 음령오행 강점·참고 — 조화 발음오행 점수와 같은 판정(정방향만)·같은 범위(성 + 이름)
    // ═══════════════════════════════════════════════════════════════

    // 손 표 — 앞 → 뒤 정방향만(검사 대상 KoreanUtils.GetEumryeongRelation 을 쓰지 않는다)
    private static readonly HashSet<string> Sheng = new() { "木火", "火土", "土金", "金水", "水木" };
    private static readonly HashSet<string> Ke = new() { "木土", "土水", "水火", "火金", "金木" };

    [Theory]
    [InlineData("木", "火", KoreanUtils.EumryeongRelation.Generating)]
    [InlineData("火", "木", KoreanUtils.EumryeongRelation.Unrelated)]     // 역상생 — 점수 55
    [InlineData("木", "土", KoreanUtils.EumryeongRelation.Overcoming)]
    [InlineData("土", "木", KoreanUtils.EumryeongRelation.Unrelated)]     // 역상극 — 점수 55
    [InlineData("金", "金", KoreanUtils.EumryeongRelation.Same)]
    [InlineData(null, "金", KoreanUtils.EumryeongRelation.Unknown)]
    public void EumryeongRelation_ForwardOnly(string? a, string? b, KoreanUtils.EumryeongRelation expected)
        => Assert.Equal(expected, KoreanUtils.GetEumryeongRelation(a, b));

    [Theory]
    [InlineData("서윤", "김", null, null)]                                        // 木→金→土 모두 무관(옛 강점 '상생 — 土(ㅇ) → 金(ㅅ) 역방향', 발음오행 13/25)
    [InlineData("가경", "김", null, null)]                                        // 木 셋이지만 같은 초성 ㄱ 반복 — '동일 — 안정' 강점 없음
    [InlineData("병호", "김", null, null)]                                        // 水→土 는 역상극 — 옛 참고 '상극 — 土(ㅎ) ✕ 水(ㅂ)' 없음
    [InlineData("민호", "이", null, "음령오행 상극 — 土(ㅇ) ✕ 水(ㅁ)")]           // 성 이 → 이름 민: 土克水 정방향
    [InlineData("나연", "김", "음령오행 상생 — 木(ㄱ) → 火(ㄴ) → 土(ㅇ)", null)]  // 전체 상생
    [InlineData("하은", "이", "음령오행 동일 — 土(ㅇ/ㅎ/ㅇ) 안정", null)]
    public async Task OhaengLines_MatchTheScoringChain(string name, string lastName, string? strength, string? caution)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        var s = ex.Strengths.Where(l => l.StartsWith("음령오행")).ToList();
        var c = ex.Cautions.Where(l => l.StartsWith("음령오행")).ToList();
        Assert.Equal(strength == null ? Array.Empty<string>() : new[] { strength }, s);
        Assert.Equal(caution == null ? Array.Empty<string>() : new[] { caution }, c);

        if (strength?.Contains(" → 土(ㅇ)") == true)
        {
            var b = await new HarmonyEngine(_saju, _yongshin).CalculateScoreWithBreakdownAsync(name, lastName, Birth, "none");
            Assert.Contains("발음오행 전체 상생: 木→火→土", b.Notes);
        }
    }

    [Fact]
    public async Task OhaengLines_OnGrid_FollowForwardRelationsOfSurnameAndName()
    {
        var harmony = new HarmonyEngine(_saju, _yongshin);
        int withStrength = 0, withCaution = 0;
        foreach (var name in Names)
            foreach (var lastName in Surnames)
            {
                // 사슬은 성씨 끝 글자에서 시작한다(2026-12-08 결정 10-2 — 남궁 → 궁·황보 → 보)
                var chain = (lastName[^1..] + name).Select(ch => KoreanUtils.GetEumryeongFiveElement(ch)).ToList();
                var pairs = Enumerable.Range(0, chain.Count - 1).Select(i => chain[i] + chain[i + 1]).ToList();
                bool anyKe = pairs.Any(Ke.Contains);
                bool anySheng = pairs.Any(Sheng.Contains);

                var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
                bool hasCaution = ex.Cautions.Any(l => l.StartsWith("음령오행 상극"));
                bool hasSheng = ex.Strengths.Any(l => l.StartsWith("음령오행 상생"));
                // 참고는 2개까지라 앞 줄(부정 연상·유니크 등)에 밀릴 수 있다 — 상극이 없는데 뜨는 일만 막고, 뜨면 상극 쌍이 있어야 한다
                if (hasCaution) Assert.True(anyKe, $"{lastName}{name}");
                if (!anyKe && ex.Cautions.Count < 2) Assert.False(hasCaution);
                Assert.Equal(!anyKe && anySheng, hasSheng);
                if (hasSheng)
                {
                    withStrength++;
                    var b = await harmony.CalculateScoreWithBreakdownAsync(name, lastName, Birth, "none");
                    Assert.True(b.PronunciationElementScore >= 17, $"{lastName}{name} 발음오행 {b.PronunciationElementScore}");
                }
                if (anyKe) withCaution++;
            }
        Assert.True(withStrength >= 5 && withCaution >= 5, $"상생 강점 {withStrength} · 상극 {withCaution}");
    }

    [Fact]
    public async Task Reasons_WithLastName_UseTheSameChainAsTheScore()
    {
        // 카드 이유(RecommendationService·TwinNameService 가 성을 넘긴다) — 이 + 민호 는 성 → 이름이 상극
        var withSurname = await _explanation.GenerateReasonsAsync("민호", 70, 70, null, "이");
        Assert.Contains("음령오행 상극 — 土(ㅇ) ✕ 水(ㅁ)", withSurname);
        // 성이 없으면 이름 글자끼리만(민 水 → 호 土 는 역상극이라 줄 없음)
        var nameOnly = await _explanation.GenerateReasonsAsync("민호", 70, 70);
        Assert.DoesNotContain(nameOnly, r => r.StartsWith("음령오행"));
    }

    // ═══════════════════════════════════════════════════════════════
    // /analysis 대표 오행 — 동률이면 없음
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("서윤", null)]      // 金·土 1:1
    [InlineData("지호", null)]      // 金·土
    [InlineData("하늘", null)]      // 土·火
    [InlineData("서아린", null)]    // 金·土·火
    [InlineData("서진", "金")]      // ㅅ·ㅈ 모두 金
    [InlineData("서지호", "金")]    // 金 2 · 土 1
    public async Task Analysis_DominantElement_OnlyWhenUnique(string firstName, string? expected)
    {
        var service = new NameAnalysisService(Scoring(), new AestheticEngine(), new RarityScoringEngine(), new ExplanationEngine(),
            new NameReversalEngine(), _saju, _yongshin, NullLogger<NameAnalysisService>.Instance);
        var res = await service.AnalyzeNameAsync(new NameAnalysisRequestDto { LastName = "김", FirstName = firstName, Gender = "none", Tone = "neutral" });
        Assert.Equal(expected, res.EumryeongAnalysis!.DominantElement);
    }

    [Fact]
    public async Task Formatting_IsCultureIndependent()
    {
        // 설명 줄·수리 노트의 숫자는 정수 보간뿐이라 문화권과 무관해야 한다 — ko-KR·Invariant 에서 같은 줄
        var saved = CultureInfo.CurrentCulture;
        try
        {
            async Task<string> Lines()
            {
                var ex = await _explanation.GenerateDetailedReasonsAsync("서윤", "김", 55, 58, 10, "female", "neutral", null);
                var b = await new HarmonyEngine(_saju, _yongshin).CalculateScoreWithBreakdownAsync("서윤", "김", Birth, "female", null, Picks("서윤", "김", "書允"));
                return string.Join("|", ex.Strengths.Concat(ex.Cautions).Append(ex.PronunciationNote).Concat(b.Notes));
            }
            CultureInfo.CurrentCulture = new CultureInfo("ko-KR");
            var ko = await Lines();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var inv = await Lines();
            Assert.Equal(ko, inv);
            Assert.Contains("원격 14(피하는 수) · 형격 18(길한 수) · 이격 12(피하는 수) · 정격 22(피하는 수)", inv);
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }
}
