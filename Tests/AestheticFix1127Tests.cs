using System.Globalization;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 미학 엔진 수정 회귀(버그 목록 bughunt-1127 — 미학 갈래):
/// negative-pattern-culture-compare · surname-penalized-alone · penalty-without-notes · common-word-collision-substring ·
/// surname-bonus-hidden · negative-list-common-names(결정 A) · aesthetic-subscore-max(결정 B) · generation-fit-recent-names.
/// 기대값은 엔진 규칙을 다시 부르지 않고 손으로 정한 사례·김씨 기준 대조로 정한다. 문화권이 걸리는 단언은 ko-KR 과 불변 문화권에서 모두 돈다.
/// </summary>
public class AestheticFix1127Tests
{
    private readonly AestheticEngine _engine = new();

    public static IEnumerable<object[]> Cultures() => new[] { new object[] { "ko-KR" }, new object[] { "" } };

    private static T WithCulture<T>(string culture, Func<T> body)
    {
        var savedCulture = CultureInfo.CurrentCulture;
        var savedUi = CultureInfo.CurrentUICulture;
        try
        {
            var c = culture.Length == 0 ? CultureInfo.InvariantCulture : new CultureInfo(culture);
            CultureInfo.CurrentCulture = c;
            CultureInfo.CurrentUICulture = c;
            return body();
        }
        finally
        {
            CultureInfo.CurrentCulture = savedCulture;
            CultureInfo.CurrentUICulture = savedUi;
        }
    }

    private AestheticBreakdown Score(string name, string? lastName, string tone = "neutral", string gender = "none", int? birthYear = null)
        => _engine.CalculateScoreWithBreakdownAsync(name, lastName, tone, gender, birthYear).GetAwaiter().GetResult();

    private static bool IsNegativeNote(string note) => note.StartsWith("부정 연상 감점", StringComparison.Ordinal);

    // ── negative-pattern-culture-compare ──────────────────────────────────

    /// <summary>
    /// 음절 중간에서만 맞던 쌍(문화권 비교에서 '정'은 '저'로, '한'은 '하'로, '찬'은 '차'로 시작) — 두 문화권 모두에서 성+이름 연상·형태소 조합이 없다.
    /// 옛 결과: 최정우 '최저'·박한결 '박하다'·구찬우 '구차하다'·천한솔 '천하다'·이길수 '이기적'·성강민 '성가시다'·배안나 '배아프다' 각 −30, 허진우 형태소 +25.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cultures))]
    public void CultureCompare_SyllableMiddleNoLongerMatches(string culture)
    {
        var cases = new[] { "최정우", "박한결", "최한결", "구찬우", "천한솔", "이길수", "성강민", "배안나", "송국현", "전문수", "박항서", "최학준", "허진우" };
        var found = WithCulture(culture, () => cases
            .Select(f => (f, p: MorphemeAnalyzer.DetectNegativePatterns(f)))
            .Where(x => x.p.Count > 0)
            .Select(x => $"{x.f}: {string.Join(",", x.p)}")
            .ToList());
        Assert.Empty(found);
    }

    /// <summary>같은 이름의 김씨와 미학 점수가 같다(두 성씨 모두 상위 50 — 성씨 리듬 보정 0) — 두 문화권.</summary>
    [Theory]
    [MemberData(nameof(Cultures))]
    public void CultureCompare_ScoreEqualsKimBaseline(string culture)
    {
        var pairs = new[] { ("최", "정우"), ("박", "한결"), ("구", "찬우"), ("천", "한솔"), ("이", "길수"), ("성", "강민"), ("배", "안나"), ("허", "진우") };
        WithCulture(culture, () =>
        {
            foreach (var (last, name) in pairs)
            {
                var b = Score(name, last);
                var kim = Score(name, "김");
                Assert.True(kim.TotalScore == b.TotalScore && kim.PenaltyTotal == b.PenaltyTotal,
                    $"{culture}: {last}{name} {b.TotalScore}(감점 {b.PenaltyTotal}) ≠ 김{name} {kim.TotalScore}(감점 {kim.PenaltyTotal})");
            }
            return 0;
        });
    }

    /// <summary>
    /// '추*'·'허*' 한 음절 패턴이 충·헌으로 시작하는 이름에 걸리지 않는다 — 발행 /name 14명(축복·충만·충민·충원·충헌·충현·충호·충희·헌수·헌영·헌우·헌재·헌주·헌준)이
    /// 사유 없는 pn 15 였다. 이름 자체의 추·허 음절은 그대로 걸린다(추연·허윤).
    /// </summary>
    [Theory]
    [MemberData(nameof(Cultures))]
    public void CultureCompare_ChuHeoPatterns_OnlyTheSyllableItself(string culture)
    {
        WithCulture(culture, () =>
        {
            foreach (var n in new[] { "축복", "충만", "충민", "충원", "충헌", "충현", "충호", "충희", "헌수", "헌영", "헌우", "헌재", "헌주", "헌준", "춘호" })
                Assert.True(AestheticEngine.NegativeSyllablePenalty(n) == 0, $"{culture}: {n} = {AestheticEngine.NegativeSyllablePenalty(n)}");
            Assert.True(AestheticEngine.NegativeSyllablePenalty("추연") > 0);
            Assert.True(AestheticEngine.NegativeSyllablePenalty("허윤") > 0);
            return 0;
        });
    }

    // ── surname-penalized-alone ───────────────────────────────────────────

    /// <summary>
    /// 성 글자(허·추·도)만으로는 감점하지 않는다 — 인기 이름의 감점·노트가 김씨와 같고, 총점 차이는 성씨 리듬 보정(추 +5 — 상위 50 밖)뿐.
    /// 옛 결과: 허서윤 46·허지호 25·허지우 27·허지은 16·허다인 24·추다은 24(김씨 66·70·72·66·74·74).
    /// </summary>
    [Theory]
    [InlineData("허")]
    [InlineData("추")]
    [InlineData("도")]
    public void SurnameAlone_NoPenalty(string surname)
    {
        foreach (var name in new[] { "서윤", "지호", "지우", "지은", "다인", "다은", "은우", "하준", "지민", "하늘", "한결", "도윤", "서연" })
        {
            var b = Score(name, surname);
            var kim = Score(name, "김");
            Assert.True(b.PenaltyTotal == kim.PenaltyTotal, $"{surname}{name} 감점 {b.PenaltyTotal} ≠ 김{name} {kim.PenaltyTotal}");
            Assert.Equal(kim.TotalScore + b.SurnameBonus - kim.SurnameBonus, b.TotalScore);
            Assert.DoesNotContain(b.Notes, IsNegativeNote);
        }
        Assert.Equal(0, AestheticEngine.FullNamePatternPenalty(surname));
        Assert.Equal(0, AestheticEngine.NegativePatternPenalty(surname, ""));
    }

    /// <summary>성과 이름이 실제로 부정 낱말을 이루면 그대로 걸린다 — 허 + 하다(허하다)·추 + 해진(추해진)·허 + 해진(허해진)·허 + 한(외자 — 허한).</summary>
    [Theory]
    [InlineData("허", "하다")]
    [InlineData("추", "해진")]
    [InlineData("허", "해진")]
    [InlineData("허", "한")]
    [InlineData("추", "한")]
    public void SurnameFormsWord_StillPenalized(string surname, string name)
    {
        var b = Score(name, surname);
        var kim = Score(name, "김");
        Assert.True(b.PenaltyTotal > kim.PenaltyTotal, $"{surname}{name} 감점 {b.PenaltyTotal} · 김{name} {kim.PenaltyTotal}");
        Assert.Contains(b.Notes, n => n.StartsWith("부정 연상 감점 — 성씨+이름이 ", StringComparison.Ordinal));
    }

    /// <summary>
    /// 외자 이름(과 '이다')은 규칙이 지어 낸 꼴과 성+이름 전체가 같아도 걸리지 않는다 — 허 + 은 '허은'(어근+어미), 허 + 다 '허다'(許多 — 부정 뜻 아님),
    /// 허 + 지 '어근+지', 허 + 이다 '허이다', 허 + 광 '허광'(소리 패턴 — 낱말 아님). 감점·노트가 김씨와 같고 형태소 탐지도 비어 있다(두 문화권).
    /// 옛(11/27 첫 수정 뒤 — 검토 실측): 허은·허인·추인·추은 미학 37(−30)·허다 39(−30)·허지 44(−25), 허광·추광 −20, 허이다·추이다 −30 — 김씨 감점 0.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cultures))]
    public void SurnameAlone_SingleSyllableName_NoGeneratedFormPenalty(string culture)
    {
        var cases = new[]
        {
            ("허", "은"), ("허", "인"), ("추", "인"), ("추", "은"), ("허", "다"), ("허", "지"),
            ("추", "다"), ("추", "지"), ("허", "광"), ("추", "광"), ("허", "이다"), ("추", "이다"),
        };
        WithCulture(culture, () =>
        {
            foreach (var (last, name) in cases)
            {
                var b = Score(name, last);
                var kim = Score(name, "김");
                Assert.True(b.PenaltyTotal == kim.PenaltyTotal,
                    $"{culture}: {last}{name} 감점 {b.PenaltyTotal} ≠ 김{name} {kim.PenaltyTotal} · {string.Join(" | ", b.Notes)}");
                Assert.DoesNotContain(b.Notes, n => n.StartsWith("부정 연상 감점 — 성씨+이름이 ", StringComparison.Ordinal));
                Assert.DoesNotContain(AestheticEngine.EvaluateNegativePatterns(last, name).Counted, h => h.Start < last.Length);
                Assert.Empty(MorphemeAnalyzer.DetectNegativePatterns(last, name));
                Assert.Empty(MorphemeAnalyzer.DetectNegativePatterns(last + name));
            }
            return 0;
        });
    }

    /// <summary>
    /// 성과 이름 경계의 실제 낱말은 그대로 한 번 걸린다(두 문화권) — 낱말 목록·성+이름 낱말 표에서. 기대 점수는 손으로:
    /// 허한·추한(성+이름 낱말 표 관형형 20) · 허해·추해·허약(부정 구 20) · 허하다·허해진·추해진(부정 용언 25 — 옛 지어 낸 꼴 '어근+어미' 30 은 이제 이름 안에서만).
    /// </summary>
    [Theory]
    [MemberData(nameof(Cultures))]
    public void SurnameBoundary_RealWords_PenalizedOnce(string culture)
    {
        var cases = new[]
        {
            ("허", "한", "허한", 20), ("추", "한", "추한", 20), ("허", "해", "허해", 20), ("추", "해", "추해", 20), ("허", "약", "허약", 20),
            ("허", "하다", "허하다", 25), ("허", "해진", "허해진", 25), ("추", "해진", "추해진", 25),
        };
        WithCulture(culture, () =>
        {
            foreach (var (last, name, shown, points) in cases)
            {
                var r = AestheticEngine.EvaluateNegativePatterns(last, name);
                var boundary = r.Counted.Where(h => h.Start < last.Length).ToList();
                Assert.True(boundary.Count == 1, $"{culture}: {last}{name} 경계 항목 {boundary.Count} · {string.Join(" | ", r.Notes)}");
                Assert.Equal(points, boundary[0].Points);
                Assert.Equal($"부정 연상 감점 — 성씨+이름이 '{shown}'{KoreanUtils.EuroRo(shown)} 읽힘", boundary[0].Note);
            }
            return 0;
        });
    }

    /// <summary>지어 낸 꼴은 이름 안에서는 그대로 걸린다 — 이름 '추한'(어근+어미·어근+한), 이름 '허해'(특정 패턴 '허해지다와_연상').</summary>
    [Fact]
    public void GeneratedForms_InsideName_StillDetected()
    {
        var chuhan = MorphemeAnalyzer.DetectNegativePatterns("김", "추한");
        Assert.Contains("동사/형용사_형태", chuhan);
        Assert.Contains("부정적_형태소_조합", chuhan);
        Assert.Contains("허해지다와_연상", MorphemeAnalyzer.DetectNegativePatterns("김", "허해"));
        Assert.Contains("추하다와_연상", MorphemeAnalyzer.DetectNegativePatterns("김", "추광"));
    }

    // ── negative-list-common-names (결정 A) ───────────────────────────────

    /// <summary>
    /// 성+이름 첫 글자 접두는 이름이 그 낱말을 실제로 이룰 때만 — 흔한 실명은 김씨와 감점이 같다.
    /// 옛 결과: 박하늘 45·박하준 37(김 75·67)·이상현 41·최하윤·권태윤·유해진·오만석 등 −30.
    /// </summary>
    [Theory]
    [InlineData("박", "하늘")]
    [InlineData("박", "하준")]
    [InlineData("박", "하은")]
    [InlineData("박", "하린")]
    [InlineData("이", "상현")]
    [InlineData("이", "상민")]
    [InlineData("이", "기현")]
    [InlineData("최", "하윤")]
    [InlineData("권", "태윤")]
    [InlineData("유", "해진")]
    [InlineData("오", "만석")]
    [InlineData("강", "제윤")]
    [InlineData("천", "하은")]
    [InlineData("나", "태희")]
    [InlineData("신", "경민")]
    [InlineData("허", "하나")]
    [InlineData("고", "난희")]
    public void DecisionA_CommonRealNames_NotPenalized(string surname, string name)
    {
        var b = Score(name, surname);
        var kim = Score(name, "김");
        Assert.True(b.PenaltyTotal == kim.PenaltyTotal, $"{surname}{name} 감점 {b.PenaltyTotal} ≠ 김{name} {kim.PenaltyTotal} · {string.Join(" | ", b.Notes)}");
        Assert.DoesNotContain(MorphemeAnalyzer.DetectNegativePatterns(surname, name), p => p.StartsWith("성명조합_부정연상", StringComparison.Ordinal));
    }

    /// <summary>
    /// 이름이 낱말을 이루면 20점(옛 30 — 결정 A '감점 폭을 줄인다') 한 번, 노트는 '성씨+이름이 …로 읽힘'.
    /// 기대 노트의 낱말은 손으로 적었다(성+이름 전체가 그 꼴이면 그 꼴, 이어지면 연상 낱말).
    /// </summary>
    [Theory]
    [InlineData("이", "상한", "이상한")]
    [InlineData("이", "상하윤", "이상하다")]
    [InlineData("박", "하다", "박하다")]
    [InlineData("박", "한", "박한")]
    [InlineData("최", "하위", "최하위")]
    [InlineData("최", "악", "최악")]
    [InlineData("권", "태", "권태")]
    [InlineData("강", "제", "강제")]
    [InlineData("한", "심한", "한심한")]
    [InlineData("허", "약", "허약")]
    public void DecisionA_FormedWord_Penalized20Once(string surname, string name, string shown)
    {
        var withSurname = AestheticEngine.EvaluateNegativePatterns(surname, name);
        var kim = AestheticEngine.EvaluateNegativePatterns("김", name);
        Assert.Equal(20, AestheticEngine.SurnameNameAssociationPenalty);
        var boundary = withSurname.Counted.Where(h => h.Start < surname.Length).ToList();
        Assert.Single(boundary);
        Assert.Equal(20, boundary[0].Points);
        Assert.Equal($"부정 연상 감점 — 성씨+이름이 '{shown}'{KoreanUtils.EuroRo(shown)} 읽힘", boundary[0].Note);
        // 이름 음절의 감점과 자리가 겹치면(최 + 악 — '악' 음절 20) 한 번만 센다
        Assert.True(withSurname.Total >= kim.Total && withSurname.Total <= kim.Total + 20,
            $"{surname}{name} 감점 {withSurname.Total} · 김{name} {kim.Total}");
    }

    /// <summary>흔한 이름 음절 도·병·곤·약·살·탐·탈은 홀로 감점하지 않는다(옛: 도윤 −28 = 도 15 + 동음 8 + 유행 5, 병호 −57, 영곤·도하).</summary>
    [Theory]
    [InlineData("도윤")]
    [InlineData("도하")]
    [InlineData("도현")]
    [InlineData("병호")]
    [InlineData("병찬")]
    [InlineData("영곤")]
    [InlineData("약현")]
    [InlineData("살미")]
    [InlineData("탐희")]
    [InlineData("탈아")]
    public void DecisionA_CommonSyllables_NoSingleSyllablePenalty(string name)
    {
        Assert.Equal(0, AestheticEngine.NegativeSyllablePenalty(name));
        Assert.DoesNotContain(Score(name, "김").Notes, IsNegativeNote);
    }

    /// <summary>그 음절이 든 실제 부정 낱말은 그대로 걸린다(이름 속 '도둑' — 노트 '이름 속 …').</summary>
    [Theory]
    [InlineData("도둑")]
    [InlineData("병자")]
    [InlineData("곤란")]
    [InlineData("살인")]
    [InlineData("탐욕")]
    [InlineData("탈락")]
    public void DecisionA_RealWords_StillPenalized(string name)
    {
        Assert.True(AestheticEngine.NegativeSyllablePenalty(name) > 0, name);
        Assert.Contains($"부정 연상 감점 — 이름 속 '{name}'", Score(name, "김").Notes);
    }

    // ── penalty-without-notes ─────────────────────────────────────────────

    /// <summary>
    /// 한 음절은 목록 가운데 가장 큰 값 하나만 — '망'은 high 15 · '망*' 15 · 동음 18 · '*망*' 20 이 따로 더해지던 것이 20 하나,
    /// '죽음'은 죽 음절(최대 '*죽*' 35)과 구 '죽음'(20)이 겹쳐 35 하나. 노트는 센 것마다 한 줄.
    /// </summary>
    [Fact]
    public void SameAssociation_CountedOnce_WithOneNote()
    {
        var mangho = AestheticEngine.EvaluateNegativePatterns(null, "망호");
        Assert.Equal(20, mangho.Total);
        Assert.Equal(new[] { "부정 연상 감점 — 이름의 '망' 음절(망하다 연상)" }, mangho.Notes.ToArray());

        var heemang = AestheticEngine.EvaluateNegativePatterns(null, "희망");
        Assert.Equal(20, heemang.Total);
        Assert.Single(heemang.Counted);

        var jugeum = AestheticEngine.EvaluateNegativePatterns(null, "죽음");
        Assert.Equal(35, jugeum.Total);
        Assert.Single(jugeum.Counted);

        // 떨어진 두 음절은 따로 센다(합계 상한 50)
        var two = AestheticEngine.EvaluateNegativePatterns(null, "망죽");
        Assert.Equal(2, two.Counted.Count);
        Assert.Equal(AestheticEngine.NegativePatternCap, two.Total);
    }

    /// <summary>
    /// 부정 연상 감점이 있으면 화면 노트가 센 항목 수만큼 있고, 표의 '감점' = 부정 연상 + 다른 감점(생활어 5·동음 10·유행 5·성별 어미 3) — 노트 없는 감점이 없다.
    /// </summary>
    [Fact]
    public void EveryPenalty_HasVisibleNote()
    {
        var names = new[] { "망호", "희망", "죽음", "추연", "허윤", "도둑", "고독", "쓸민", "허한", "해진", "서윤", "도윤", "사과", "준희" };
        var surnames = new[] { "김", "허", "추", "이", "남궁" };
        foreach (var last in surnames)
        foreach (var name in names)
        {
            var b = Score(name, last, gender: "male");
            var neg = AestheticEngine.EvaluateNegativePatterns(last, name);
            Assert.Equal(neg.Counted.Count, b.Notes.Count(IsNegativeNote));
            int other = (b.Notes.Contains("생활어와 충돌") ? 5 : 0)
                      + (b.Notes.Contains("부정 연상 단어와 동음") ? 10 : 0)
                      + (b.Notes.Contains("유행 이름 감점") ? 5 : 0)
                      + (b.Notes.Any(n => n.EndsWith("기준 참고)", StringComparison.Ordinal)) ? 3 : 0);
            Assert.True(b.PenaltyTotal == neg.Total + other, $"{last}{name} 감점 {b.PenaltyTotal} ≠ 부정 연상 {neg.Total} + 그 밖 {other} · {string.Join(" | ", b.Notes)}");
        }
    }

    // ── common-word-collision-substring ───────────────────────────────────

    [Theory]
    [InlineData("석", false)]
    [InlineData("상", false)]
    [InlineData("자", false)]
    [InlineData("동", false)]
    [InlineData("나나", false)]
    [InlineData("자동", false)]
    [InlineData("지우", false)]
    [InlineData("사과", true)]
    [InlineData("방석", true)]
    [InlineData("책상", true)]
    public void CommonWordCollision_OnlyWhenNameHoldsTheWord(string name, bool collides)
        => Assert.Equal(collides, Score(name, "김").Notes.Contains("생활어와 충돌"));

    // ── surname-bonus-hidden ──────────────────────────────────────────────

    /// <summary>
    /// 복성·흔하지 않은 성씨 리듬 보정이 표의 한 행(SurnameBonus)과 노트로 보이고, 표의 행 합(0~100 자르기 전) = 총점.
    /// 기대 보정값은 손으로: 남궁 + 민(세 글자) +10, 남궁 + 서윤(네 글자) +5, 남궁 + 은우(네 글자 + 받침 뒤 ㅇ) +10, 남궁 + 서윤지(다섯 글자) −10, 탁 + 서윤 +5, 김 0.
    /// </summary>
    [Theory]
    [InlineData("남궁", "민", 10)]
    [InlineData("남궁", "서윤", 5)]
    [InlineData("남궁", "은우", 10)]
    [InlineData("남궁", "서윤지", -10)]
    [InlineData("제갈", "서윤", 5)]
    [InlineData("탁", "서윤", 5)]
    [InlineData("추", "지호", 5)]
    [InlineData("김", "서윤", 0)]
    [InlineData("허", "서윤", 0)]
    public void SurnameBonus_IsARowAndANote(string surname, string name, int expected)
    {
        var b = Score(name, surname, gender: "female");
        Assert.Equal(expected, b.SurnameBonus);
        int rows = b.PronunciationScore + b.RhythmScore + b.SyllableScore + b.NeutralityScore + b.MeaningScore
                 + b.ToneBonus + b.GenderBonus + b.SurnameBonus - b.PenaltyTotal;
        Assert.Equal(Math.Clamp(rows, 0, 100), b.TotalScore);
        var notes = b.Notes.Where(n => n.StartsWith("성씨 리듬 보정 ", StringComparison.Ordinal)).ToList();
        if (expected == 0) Assert.Empty(notes);
        else Assert.Single(notes, n => n.StartsWith($"성씨 리듬 보정 {(expected > 0 ? "+" : "")}{expected} — ", StringComparison.Ordinal));
        if (expected < 0) Assert.Contains("감점", notes[0]);
    }

    /// <summary>/evaluate 응답 DTO 가 보정 행과 막대 만점을 싣는다(NameEvaluationService 매핑).</summary>
    [Fact]
    public async Task Evaluate_Dto_CarriesSurnameBonusAndMaxima()
    {
        HanjaData.LoadExternalData();
        var service = new NameEvaluationService(
            new ScoringService(new AestheticEngine(), new HarmonyEngine(new FakeSajuCalculationService()), new RarityScoringEngine()),
            new ExplanationEngine());

        var r = await service.EvaluateNameAsync("서윤", "남궁", null, "female", "neutral");
        var a = r.Aesthetic;
        Assert.Equal(5, a.SurnameBonus);
        Assert.Equal(18, a.RhythmMax);
        Assert.Equal(9, a.MeaningMax);
        Assert.Equal(a.Total,
            Math.Clamp(a.Pronunciation + a.Rhythm + a.Syllable + a.Neutrality + a.Meaning + a.ToneBonus + a.GenderBonus + a.SurnameBonus - a.Penalty, 0, 100));
        Assert.Contains(a.Notes, n => n.StartsWith("성씨 리듬 보정 +5", StringComparison.Ordinal));

        var soft = await service.EvaluateNameAsync("가나다", "김", null, "none", "soft");
        Assert.Equal(20, soft.Aesthetic.RhythmMax);
        Assert.Equal(10, soft.Aesthetic.MeaningMax);
    }

    // ── aesthetic-subscore-max (결정 B) ───────────────────────────────────

    /// <summary>
    /// 막대 만점 = 이름 길이·톤에서 받을 수 있는 가장 높은 점수(점수는 그대로). 리듬: 외자 12·2음절 18·3음절 20·4음절 21, 의미: 중립 9·부드러운/강한 10.
    /// 2음절 '지호'·3음절 '가나다'가 그 만점에 닿고(실제 최대), 어떤 이름도 만점을 넘지 않는다.
    /// </summary>
    [Fact]
    public void SubscoreMax_IsTheReachableMaximum()
    {
        Assert.Equal(12, Score("민", "김").RhythmMax);
        Assert.Equal(18, Score("지호", "김").RhythmMax);
        Assert.Equal(20, Score("가나다", "김").RhythmMax);
        Assert.Equal(21, Score("가나다라", "김").RhythmMax);
        Assert.Equal(18, Score("지호", "김").RhythmScore);
        Assert.Equal(20, Score("가나다", "김").RhythmScore);
        Assert.Equal(9, Score("지호", "김", "neutral").MeaningMax);
        Assert.Equal(10, Score("지호", "김", "soft").MeaningMax);
        Assert.Equal(10, Score("지호", "김", "strong").MeaningMax);

        foreach (var tone in new[] { "neutral", "soft", "strong" })
        foreach (var name in new[] { "서윤", "지호", "하늘", "도하", "민", "준", "가나다", "서윤지", "하늘솔", "가나다라", "복귀", "해솔" })
        {
            var b = Score(name, "김", tone);
            Assert.True(b.RhythmScore <= b.RhythmMax && b.MeaningScore <= b.MeaningMax,
                $"{name}/{tone}: 리듬 {b.RhythmScore}/{b.RhythmMax} 의미 {b.MeaningScore}/{b.MeaningMax}");
        }
    }

    // ── generation-fit-recent-names ───────────────────────────────────────

    /// <summary>
    /// 표의 끝 연도가 자료 끝(2025)에 닿은 20명은 2026·2027·2030년생에게도 '출생 시기와 잘 어울려요'(perfect) — 2026-01-01 에 판정이 뒤집히지 않는다.
    /// 옛 판정: 2026년생부터 mild_mismatch(older) — '또래보다 예스러운 느낌', 세대 중립 −2.
    /// </summary>
    [Theory]
    [InlineData(2025, "none")]
    [InlineData(2026, "none")]
    [InlineData(2026, "male")]
    [InlineData(2026, "female")]
    [InlineData(2027, "male")]
    [InlineData(2027, "female")]
    [InlineData(2030, "none")]   // 자료 끝에 닿은 항목은 끝이 열려 있다(여자 지우는 여 항목 2022 + 5 까지 — 아래 UsesSameGenderEntry)
    public void GenerationFit_NamesAtDataEnd_StayPerfect(int birthYear, string gender)
    {
        // 도현·서준·수호·지유는 11/27 끝 연도 대조로 2025 가 됐다(GenerationNameData 주석 — 2025·2026 상위 10)
        var names = new[] { "서윤", "하윤", "윤서", "시우", "하준", "도윤", "연우", "은우", "다온", "하은", "하린", "수아", "지아", "아린", "아윤", "지우", "서우", "우주", "윤우", "아인",
                            "도현", "서준", "수호", "지유" };
        foreach (var n in names)
        {
            var fit = GenerationNameData.AnalyzeGenerationFit(n, birthYear, gender);
            Assert.True(fit.FitLevel == "perfect", $"{n}({gender}) {birthYear} → {fit.FitLevel} {fit.Description}");
        }
    }

    /// <summary>
    /// 끝 연도가 2022 인 이름(민준·지호·채원, 11/27 대조로 2020·2018 에서 2022 가 된 선우·우진·주원·서연·유주)은 끝 + 5년(2027)까지 perfect,
    /// 2028년생부터 '예스러운'(mild, older). 서준은 대조에서 2025(열림)가 돼 이 사례에서 뺐다(위 NamesAtDataEnd).
    /// </summary>
    [Theory]
    [InlineData("민준", "male")]
    [InlineData("지호", "male")]
    [InlineData("채원", "female")]
    [InlineData("선우", "male")]
    [InlineData("우진", "male")]
    [InlineData("주원", "male")]
    [InlineData("서연", "female")]
    [InlineData("유주", "female")]
    public void GenerationFit_PeakEnd2022_ToleranceFiveYears(string name, string gender)
    {
        foreach (var y in new[] { 2023, 2025, 2026, 2027 })
            Assert.Equal("perfect", GenerationNameData.AnalyzeGenerationFit(name, y, gender).FitLevel);
        var late = GenerationNameData.AnalyzeGenerationFit(name, 2028, gender);
        Assert.Equal("mild_mismatch", late.FitLevel);
        Assert.Equal("older", late.Direction);
    }

    /// <summary>
    /// 끝 연도 2020 을 둔 이름(2022년 상위 20 밖·2025·2026 상위 10 밖 — 실제 하락으로 본 판정, GenerationNameData 주석)의 판정을 고정한다:
    /// 2025년생은 perfect, 2026·2027년생은 '조금 예스러운'(mild_mismatch, older — 세대 중립 −2). 이 판정이 바뀌면(표를 새 통계로 고치면) 여기서 드러난다.
    /// </summary>
    [Theory]
    [InlineData("준우", "male")]
    [InlineData("시후", "male")]
    [InlineData("소윤", "female")]
    [InlineData("시은", "female")]
    [InlineData("예린", "female")]
    [InlineData("예원", "female")]
    [InlineData("소율", "female")]
    public void GenerationFit_PeakEnd2020_Pinned(string name, string gender)
    {
        Assert.Equal("perfect", GenerationNameData.AnalyzeGenerationFit(name, 2025, gender).FitLevel);
        foreach (var y in new[] { 2026, 2027 })
        {
            var fit = GenerationNameData.AnalyzeGenerationFit(name, y, gender);
            Assert.Equal("mild_mismatch", fit.FitLevel);
            Assert.Equal("older", fit.Direction);
        }
        // 끝 2020 인 항목이 정확히 이 일곱이다(새로 끝 2020 항목을 넣거나 고치면 이 목록도 함께 본다)
        var peakEnd2020 = GenerationNameData.Entries.Where(e => e.PeakEnd == 2020).Select(e => e.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "소윤", "소율", "시은", "시후", "예린", "예원", "준우" }.OrderBy(n => n, StringComparer.Ordinal).ToArray(), peakEnd2020);
    }

    /// <summary>성별을 본다 — 지우: 여 항목 2008~2022(+5 → 2027), 남 항목 2008~2025(열림). 2029년생 여자 지우는 예스러운, 남자 지우는 perfect.</summary>
    [Fact]
    public void GenerationFit_UsesSameGenderEntry()
    {
        Assert.Equal("mild_mismatch", GenerationNameData.AnalyzeGenerationFit("지우", 2029, "female").FitLevel);
        Assert.Equal("perfect", GenerationNameData.AnalyzeGenerationFit("지우", 2029, "male").FitLevel);
        Assert.Equal("perfect", GenerationNameData.AnalyzeGenerationFit("지우", 2029, "none").FitLevel);
    }

    /// <summary>미학 점수도 같다 — 2025·2026년생 김지호·김서윤에 세대 감각 노트와 세대 중립 −2 가 없다(출생일 없는 점수와 같은 세대 중립).</summary>
    [Theory]
    [InlineData("지호", "male", 2025)]
    [InlineData("지호", "male", 2026)]
    [InlineData("서윤", "female", 2026)]
    [InlineData("은우", "male", 2026)]
    public void GenerationFit_AestheticNotPenalizedForRecentBirths(string name, string gender, int year)
    {
        var withYear = Score(name, "김", gender: gender, birthYear: year);
        var without = Score(name, "김", gender: gender);
        Assert.Equal(without.NeutralityScore, withYear.NeutralityScore);
        Assert.DoesNotContain(withYear.Notes, n => n.StartsWith("세대 감각", StringComparison.Ordinal));
    }
}
