using NameForm.Application.Engines.Utils;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 성씨+이름 조합 부정적 단어 연상 패턴 테스트
/// 예: 허하나→허하다, 박하나→박하다
/// </summary>
public class SurnameNameNegativePatternTests
{
    // 2026-11-27 사용자 결정(부정 연상 목록 — 성+첫 글자 접두는 이름이 그 낱말을 실제로 이룰 때만): 옛 사례 허하나·박하나·추하영·한심이는
    // 첫 두 글자만 맞는 접두라 이제 걸리지 않는다(아래 SafeNames 로 옮김). 낱말을 이루는 꼴로 바꿨다.
    [Theory]
    [InlineData("허하다", "성명조합_부정연상:허하다")]   // 허+하다 → 허하다
    [InlineData("박하다", "성명조합_부정연상:박하다")]   // 박+하다 → 박하다
    [InlineData("박한", "성명조합_부정연상:박하다")]     // 박+한(외자) → 관형형 '박한'
    [InlineData("이상한", "성명조합_부정연상:이상하다")] // 이+상한 → 이상하다
    [InlineData("이상하윤", "성명조합_부정연상:이상하다")] // 이+상하윤 → '이상하'로 시작
    [InlineData("추하다", "성명조합_부정연상:추하다")]   // 추+하다 → 추하다
    [InlineData("한심한", "성명조합_부정연상:한심하다")] // 한+심한 → 한심하다
    [InlineData("최하위", "성명조합_부정연상:최하위")]   // 최+하위 → 최하위
    [InlineData("최하", "성명조합_부정연상:최하위")]     // 최+하(외자) — 두 음절 낱말 '최하' 그 자체
    [InlineData("권태", "성명조합_부정연상:권태롭다")]   // 권+태(외자) — 두 음절 낱말 '권태' 그 자체
    [InlineData("강제", "성명조합_부정연상:강제")]       // 강+제(외자)
    public void DetectNegativePatterns_SurnameNameCombo_ShouldDetect(string fullName, string expectedPattern)
    {
        var patterns = MorphemeAnalyzer.DetectNegativePatterns(fullName);
        Assert.Contains(patterns, p => p == expectedPattern);
    }

    [Theory]
    [InlineData("허주원")]   // 허+주원 → 부정적 조합 없음
    [InlineData("허정하")]   // 허+정하 → 부정적 조합 없음
    [InlineData("박서윤")]   // 박+서윤 → 부정적 조합 없음
    [InlineData("이도현")]   // 이+도현 → 부정적 조합 없음
    [InlineData("김서윤")]   // 김+서윤 → 부정적 조합 없음
    // 2026-11-27 결정 A — 첫 두 글자만 맞는 접두(이름이 그 낱말을 이루지 않음)
    [InlineData("허하나")]
    [InlineData("박하나")]
    [InlineData("추하영")]
    [InlineData("한심이")]
    [InlineData("박하늘")]   // 박하(풀) + 늘
    [InlineData("박하준")]
    [InlineData("이상현")]   // 이상(理想) + 현
    [InlineData("이상민")]
    [InlineData("최하윤")]
    [InlineData("권태윤")]
    [InlineData("유해진")]
    [InlineData("오만석")]
    [InlineData("강제윤")]
    [InlineData("천하은")]   // 천하(天下) + 은
    [InlineData("나태희")]
    [InlineData("이기현")]
    [InlineData("신경민")]
    // 2026-11-27 negative-pattern-culture-compare — 문화권 비교에서만 맞던 쌍(정⊃저·한⊃하·찬⊃차·학⊃하·길⊃기·강⊃가)
    [InlineData("최정우")]
    [InlineData("박한결")]
    [InlineData("최한결")]
    [InlineData("구찬우")]
    [InlineData("천한솔")]
    [InlineData("이길수")]
    [InlineData("성강민")]
    [InlineData("배안나")]
    [InlineData("박항서")]
    [InlineData("최학준")]
    [InlineData("송국현")]
    [InlineData("전문수")]
    public void DetectNegativePatterns_SafeNames_ShouldNotDetect(string fullName)
    {
        var patterns = MorphemeAnalyzer.DetectNegativePatterns(fullName);
        Assert.DoesNotContain(patterns, p => p.StartsWith("성명조합_부정연상"));
    }

    // 2026-11-27 결정 A: 옛 사례 허하나·박하나는 이름이 낱말을 이루지 않아 이제 아무 패턴도 없다 — 낱말을 이루는 허하다·박하다로 바꿨다.
    [Fact]
    public void DetectNegativePatterns_허하다_ShouldHaveHighPenalty()
    {
        var patterns = MorphemeAnalyzer.DetectNegativePatterns("허하다");

        // 최소 1개의 부정 패턴이 감지되어야 함
        Assert.NotEmpty(patterns);
        Assert.Contains(patterns, p => p.Contains("허하다"));
        Assert.Empty(MorphemeAnalyzer.DetectNegativePatterns("허하나"));
    }

    [Fact]
    public void DetectNegativePatterns_박하다_ShouldHaveHighPenalty()
    {
        var patterns = MorphemeAnalyzer.DetectNegativePatterns("박하다");

        Assert.NotEmpty(patterns);
        Assert.Contains(patterns, p => p.Contains("박하다"));
        Assert.Empty(MorphemeAnalyzer.DetectNegativePatterns("박하나"));
    }

    // ============================================================
    // 확장 패턴 v2.0 — 음절 단위 부정 발음 검증
    // ============================================================

    /// <summary>
    /// 테스트 시작 시 캐시를 명시적으로 무효화 — 다른 테스트가 먼저 로드한 데이터에 의존하지 않음.
    /// </summary>
    private static NegativePatternLoader.NegativePatternData FreshlyLoadedData()
    {
        NegativePatternLoader.ResetCache();
        return NegativePatternLoader.Data;
    }

    /// <summary>
    /// 새로 추가된 high_penalty 음절(흉/망/죽/악)이 로드돼야 한다.
    /// 2026-11-27 사용자 결정: 흔한 이름 음절 '병'은 한 음절 감점에서 뺐다(병호·병찬 — 아래 CommonNameSyllables_NotSingleSyllablePenalty).
    /// </summary>
    [Theory]
    [InlineData("흉")]
    [InlineData("망")]
    [InlineData("죽")]
    [InlineData("악")]
    public void NegativePatternLoader_NewHighPenaltySyllables_AreLoaded(string syllable)
    {
        var data = FreshlyLoadedData();
        Assert.Contains(syllable, data.HighPenaltySyllables);
    }

    /// <summary>
    /// 새로 추가된 동음이의 부정 의미(망/흉/죽/악 등)가 로드돼야 한다.
    /// 2026-11-27 사용자 결정: 병·곤은 동음 단독 항목에서 빼고 낱말(병자·질병·곤란·곤궁 …)로만 본다.
    /// </summary>
    [Theory]
    [InlineData("망")]
    [InlineData("흉")]
    [InlineData("죽")]
    [InlineData("악")]
    public void NegativePatternLoader_NewHomophonePatterns_AreLoaded(string sound)
    {
        var data = FreshlyLoadedData();
        Assert.Contains(data.HomophoneNegative, p => p.Sound == sound);
    }

    /// <summary>
    /// 2026-11-27 사용자 결정(부정 연상 목록): 흔한 이름 음절 도·병·곤·약·살·탐·탈은 어떤 한 음절 목록에도 없고, 실제 낱말로만 남는다.
    /// </summary>
    [Theory]
    [InlineData("도", "도둑")]
    [InlineData("병", "병자")]
    [InlineData("곤", "곤란")]
    [InlineData("약", "병약")]
    [InlineData("살", "살인")]
    [InlineData("탐", "탐욕")]
    [InlineData("탈", "탈락")]
    public void CommonNameSyllables_NotSingleSyllablePenalty(string syllable, string word)
    {
        var data = FreshlyLoadedData();
        Assert.DoesNotContain(syllable, data.HighPenaltySyllables);
        Assert.DoesNotContain(syllable, data.MediumPenaltySyllables);
        Assert.DoesNotContain(data.HomophoneNegative, p => p.Sound == syllable);
        Assert.DoesNotContain(data.NegativeCombinations, c => c.Pattern.Replace("*", "") == syllable);
        Assert.DoesNotContain(data.MorphemePatterns, m => m.Pattern.Replace("*", "") == syllable);
        Assert.Contains(word, data.NegativePhrases);
    }

    /// <summary>
    /// high_penalty 음절 목록에서 중복이 없어야 한다 (이전 데이터 정리 검증).
    /// </summary>
    [Fact]
    public void NegativePatternLoader_HighPenaltySyllables_NoDuplicates()
    {
        var data = FreshlyLoadedData();
        // HashSet이므로 중복 자체가 불가능하지만, 의미 있는 음절이 충분히 있는지
        Assert.True(data.HighPenaltySyllables.Count >= 20,
            $"high_penalty 음절은 20개 이상이어야 함 (실제: {data.HighPenaltySyllables.Count})");
    }

    /// <summary>
    /// 새로 추가된 부정 동사(망하다/죽다/흉하다 등)가 로드돼야 한다.
    /// </summary>
    [Theory]
    [InlineData("망하다")]
    [InlineData("죽다")]
    [InlineData("흉하다")]
    [InlineData("악하다")]
    [InlineData("병들다")]
    [InlineData("곤하다")]
    public void NegativePatternLoader_NewNegativeVerbs_AreLoaded(string verb)
    {
        var data = FreshlyLoadedData();
        Assert.Contains(verb, data.NegativeVerbsAndAdjectives);
    }
}
