using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-01 이름 품질 묶음 — 뜻(meaning) 갈래: /evaluate '참고할 점'이 미학 표의 이름 안 부정 연상·생활어 충돌을 말한다,
/// 미학 노트의 글자 수는 한글 수사(상호 쪽은 CompanyNameQuality1201Tests).
/// 기대 문장은 손으로 적었다(엔진의 문장 조립 함수를 부르지 않는다).
/// </summary>
public class NameQualityMeaning1201Tests
{
    private readonly ExplanationEngine _explanation = new();

    // ── 참고할 점: 이름 안 부정 연상 · 생활어 충돌 ──

    [Fact]
    public async Task Cautions_NameInternalNegativeSyllable_LikeAestheticNote()
    {
        // 김망호 — 미학 표에는 '부정 연상 감점 — 이름의 '망' 음절(… 연상)'이 있는데 옛 참고할 점에는 없었다(1127 C)
        var aesthetic = await new AestheticEngine().CalculateScoreWithBreakdownAsync("망호", "김", "neutral", "none");
        var note = Assert.Single(aesthetic.Notes, n => n.StartsWith("부정 연상 감점 — 이름의 '망' 음절", StringComparison.Ordinal));

        var ex = await _explanation.GenerateDetailedReasonsAsync("망호", "김", 70, 70, 60, "none", "neutral", null);
        Assert.Contains(note.Replace("부정 연상 감점 — ", "부정 연상 — "), ex.Cautions);
        Assert.StartsWith("부정 연상 — 이름의 '망' 음절", ex.Cautions[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cautions_CommonWordCollision_LikeAestheticNote()
    {
        // 김사과 — 미학 표 '생활어와 충돌'(−5)이 참고할 점에도
        var aesthetic = await new AestheticEngine().CalculateScoreWithBreakdownAsync("사과", "김", "neutral", "none");
        Assert.Contains("생활어와 충돌", aesthetic.Notes);

        var ex = await _explanation.GenerateDetailedReasonsAsync("사과", "김", 70, 70, 60, "none", "neutral", null);
        Assert.Contains("생활어 충돌 — 이름이 낱말 '사과'와 같음", ex.Cautions);
    }

    [Theory]
    [InlineData("사과나", "사과")]   // 두 글자 이상 생활어를 품는다 — 미학 감점과 같은 규칙
    [InlineData("방석이", "방석")]
    public void CommonWordCollisionOf_ContainedWord(string name, string word)
        => Assert.Equal(word, AestheticEngine.CommonWordCollisionOf(name));

    [Theory]
    [InlineData("나나")]   // 생활어가 이름을 품는 쪽(바나나)은 충돌이 아니다(2026-11-27)
    [InlineData("서준")]
    [InlineData("")]
    public void CommonWordCollisionOf_None(string name)
        => Assert.Null(AestheticEngine.CommonWordCollisionOf(name));

    [Theory]
    [InlineData("서준", "김")]
    [InlineData("하늘", "박")]
    [InlineData("지우", "이")]
    public async Task Cautions_PlainNames_NoNegativeOrCollisionLine(string name, string lastName)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.DoesNotContain(ex.Cautions, c => c.StartsWith("부정 연상", StringComparison.Ordinal) || c.StartsWith("생활어 충돌", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cautions_SurnameBoundaryLine_Unchanged()
    {
        // 성+이름 낱말(이상한)은 옛 줄 그대로 — 이름 안 줄과 겹쳐 두 번 말하지 않는다
        var ex = await _explanation.GenerateDetailedReasonsAsync("상한", "이", 70, 70, 60, "none", "neutral", null);
        Assert.Contains(ex.Cautions, c => c.StartsWith("부정 연상 — 성씨+이름 → ", StringComparison.Ordinal));
        Assert.DoesNotContain(ex.Cautions, c => c.StartsWith("부정 연상 — 성씨+이름이 ", StringComparison.Ordinal));
    }

    // ── 미학 노트: 복성 + 긴 이름의 글자 수 ──

    [Fact]
    public async Task AestheticNote_LongNameAfterTwoCharSurname_KoreanCountWords()
    {
        var b = await new AestheticEngine().CalculateScoreWithBreakdownAsync("하늘빛", "남궁", "neutral", "none");
        Assert.Contains("성씨 리듬 보정 -10 — 복성 + 세 글자 이름(다섯 글자 — 길어서 감점)", b.Notes);
        Assert.DoesNotContain(b.Notes, n => n.Contains("3글자", StringComparison.Ordinal) || n.Contains("5글자", StringComparison.Ordinal));
    }
}
