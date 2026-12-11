using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-01 이름 품질 묶음 — 뜻(meaning) 갈래: /evaluate '참고할 점'이 미학 표의 부정 연상(이름 안·성 경계 낱말)·생활어 충돌을 말한다,
/// 미학 노트의 글자 수는 한글 수사, 추천 근거 줄에 카테고리 꼬리 없음, 필수 글자 짝 음절의 약자 양보(상호 쪽은 CompanyNameQuality1201Tests).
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
        // 성+이름 낱말(이상한)은 옛 줄 그대로 — 같은 자리를 미학 노트 꼴로 한 번 더 말하지 않는다
        var ex = await _explanation.GenerateDetailedReasonsAsync("상한", "이", 70, 70, 60, "none", "neutral", null);
        Assert.Contains(ex.Cautions, c => c.StartsWith("부정 연상 — 성씨+이름 → ", StringComparison.Ordinal));
        Assert.DoesNotContain(ex.Cautions, c => c.StartsWith("부정 연상 — 성씨+이름이 ", StringComparison.Ordinal));
    }

    [Theory]
    // 반박 검토(2026-12-01): 성과 이름 경계의 부정 용언·구는 성+이름 낱말 표 밖이라 위 줄이 말하지 않는데, 옛 코드는 경계 항목을 모두 건너뛰어
    // 미학 표에만 '성씨+이름이 '허해진'으로 읽힘'(감점)이 있었다 — 해진은 출생 697명 실명, 허·추는 흔한 성
    [InlineData("허", "해진", "허해진")]
    [InlineData("추", "해진", "추해진")]
    public async Task Cautions_SurnameBoundaryNegativeWord_LikeAestheticNote(string lastName, string name, string word)
    {
        var aesthetic = await new AestheticEngine().CalculateScoreWithBreakdownAsync(name, lastName, "neutral", "none");
        Assert.Contains($"부정 연상 감점 — 성씨+이름이 '{word}'으로 읽힘", aesthetic.Notes);

        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.Contains($"부정 연상 — 성씨+이름이 '{word}'으로 읽힘", ex.Cautions);
        Assert.Single(ex.Cautions, c => c.Contains(word, StringComparison.Ordinal));
    }

    [Theory]
    // 합친 뒤 런타임 검증(2026-12-01): 막지 않는 성 경계(주의만 — 큰 성 × 흔한 첫 음절)가 결정표대로 참고할 점에 한 줄로 실려야 하는데 빠져 있었다(허영주 cautions [])
    [InlineData("허", "영주", "성 경계 — 성씨와 이어 읽으면 '허영'으로 들릴 수 있음")]
    [InlineData("강", "도윤", "성 경계 — 성씨와 이어 읽으면 '강도'로 들릴 수 있음")]
    [InlineData("유", "서준", "성 경계 — 성씨와 이어 읽으면 '유서'로 들릴 수 있음")]
    public async Task Cautions_SurnameBoundaryCaution_OneLine(string lastName, string name, string expected)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.Contains(expected, ex.Cautions);
    }

    [Theory]
    [InlineData("김", "서준")]   // 주의 표에 없는 성
    [InlineData("허", "지우")]   // 같은 성이라도 앞부분이 다르다
    public async Task Cautions_NoSurnameBoundaryCaution_WhenNotInTable(string lastName, string name)
    {
        var ex = await _explanation.GenerateDetailedReasonsAsync(name, lastName, 70, 70, 60, "none", "neutral", null);
        Assert.DoesNotContain(ex.Cautions, c => c.StartsWith("성 경계 — ", StringComparison.Ordinal));
    }

    // ── 추천 근거 줄: '— X + Y 카테고리 조합' 꼬리 없음(결정표 meaning.reasonLine) ──

    [Fact]
    public async Task MeaningEvidence_NoCategoryTail()
    {
        // 옛 줄 '書(서, 글 서) + 津(진, 나루 진) — 자연 + 덕목 카테고리 조합' — 자동 분류가 사실과 달랐다(津 '나루' = 덕목)
        var picks = new[] { HanjaData.FindByCharacter("書"), HanjaData.FindByCharacter("眞") };
        var reasons = await _explanation.GenerateReasonsAsync("서진", 80, 70, picks, "김");
        Assert.Contains("한자 뜻 — 書(서, 글 서) + 眞(진, 참 진)", reasons);

        var ex = await _explanation.GenerateDetailedReasonsAsync("서진", "김", 80, 70, 60, "none", "neutral", null, picks);
        Assert.Equal("書(서, 글 서) + 眞(진, 참 진)", ex.MeaningNote);
        Assert.DoesNotContain(reasons.Concat(ex.Strengths).Append(ex.MeaningNote), s => s.Contains("카테고리", StringComparison.Ordinal));
    }

    // ── 필수 글자: 약자 양보는 대표 글자만 바꾸고 음절을 풀에서 빼지 않는다(카드 짝 한자는 2026-12-09부터 /evaluate 배정 — RequiredCharEvaluateParity1209Tests) ──

    private readonly RequiredCharEngine _required = new(new SajuCalculationService());

    [Theory]
    // 반박 검토(2026-12-01) 격자(김 · 음절 159 · first/last · 성별 3 · 출생일 14 = 13,356호출)에서 津·童·涯 weak 뒤 짝 음절 진·동·애가 풀(80칸)에서 통째로 빠졌다 —
    // 서진(출생 25,535)·동현(9,253)·애진. 기점 8b8449c 에 있던 이름이 다시 나오고, 짝 한자는 약자가 아닌 글자(眞·東·愛)다.
    [InlineData("서", "first", 2025, 3, 2, "서진", 0x6D25)]  // 津 나루
    [InlineData("현", "last", 2024, 3, 15, "동현", 0x7AE5)]  // 童 아이
    [InlineData("진", "last", 2024, 2, 15, "애진", 0x6DAF)]  // 涯 물가
    public async Task RequiredChar_WeakPartnerHanja_KeepsSyllable(string ch, string position, int y, int m, int d, string expected, int weakCodepoint)
    {
        var cands = await _required.GenerateCandidatesAsync("김", ch, position, new DateTime(y, m, d), "none", "neutral");
        var cand = Assert.Single(cands, c => c.Name == expected);
        // 짝 음절 칸 — 첫 자리 필수면 끝 칸, 끝 자리 필수면 첫 칸('鎭(진압할 진, 메울 전)')
        var partner = (position == "first" ? cand.HanjaOptions[^1] : cand.HanjaOptions[0])[..1];
        Assert.NotEqual(char.ConvertFromUtf32(weakCodepoint), partner);
        Assert.False(HanjaData.IsWeakGivenNameHanja(partner), $"{expected}: 짝 한자 {partner} 가 약자");
    }

    [Fact]
    public void RankByReading_WeakHanja_YieldsShownGlyphOnly()
    {
        // 津 이 그 음절의 최고점이어도 음절 점수는 그대로(9000)이고, 대표 글자는 약자가 아닌 글자
        var jin = HanjaData.FindByReading("진").Where(h => h.Reading == "진" && HanjaSelector.IsUsableNameHanja(h)).ToList();
        var (shown, score) = Assert.Single(RequiredCharEngine.RankByReading(jin, h => h.Character == "津" ? 9000 : 100));
        Assert.Equal(9000, score);
        Assert.NotEqual("津", shown.Character);
        Assert.False(HanjaData.IsWeakGivenNameHanja(shown.Character));

        // 약자뿐인 음절은 약자가 그대로 대표다(대안이 없으면 양보할 곳이 없다)
        var onlyWeak = jin.Where(h => HanjaData.IsWeakGivenNameHanja(h.Character)).ToList();
        Assert.True(onlyWeak.Count >= 2);
        var (weakShown, _) = Assert.Single(RequiredCharEngine.RankByReading(onlyWeak, h => h.Character == "震" ? 50 : 10));
        Assert.Equal("震", weakShown.Character);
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
