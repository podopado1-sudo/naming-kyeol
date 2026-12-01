using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-01 이름 품질 묶음 — 상호 설명의 같은 말 괄호(빛(빛)·길(길)), 혼자 쓰지 않는 어간(따뜻빛)·물건·부사 낱말(보관함빛)을 앞머리로 세우지 않음.
/// 1127 런타임 검증(이름품질-1127.md D)의 재현 입력. 기대 문장은 손으로 적었다.
/// </summary>
public class CompanyNameQuality1201Tests
{
    // ── 상호: 같은 말 괄호 · 혼자 쓰지 않는 어간 · 물건·부사 낱말 ──

    [Fact]
    public async Task Company_SameWordGloss_NoParenthesis()
    {
        // 1127 런타임 검증: 반려동물 + 강아지 → "담고 싶은 말 '강아지'를 앞에 그대로 두고 길(길)을 이었어요."
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { "강아지" }, "warm", "all", 0, 12);
        Assert.Contains(r.Candidates, c => c.Name.StartsWith("강아지", StringComparison.Ordinal));
        var reasons = r.Candidates.SelectMany(c => c.Reasons).ToList();
        Assert.DoesNotContain(reasons, s => s.Contains("길(길)", StringComparison.Ordinal) || s.Contains("빛(빛)", StringComparison.Ordinal));

        // 키워드 없는 결과 전체 — 표기와 같은 뜻이 괄호로 되풀이되는 '말(말)' 꼴이 없다
        foreach (var industry in CompanyNamingData.Industries.Keys)
        foreach (var tone in new[] { "modern", "warm", "classic" })
        {
            var all = await new CompanyNamingEngine().GenerateAsync(industry, Array.Empty<string>(), tone, "all", 0, 50);
            foreach (var c in all.Candidates)
                foreach (var p in c.Parts)
                    if (p.Meaning == p.Symbol)
                        Assert.DoesNotContain($"{p.Symbol}({p.Meaning})", c.Reasons[0], StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("cafe", "따뜻한", "따뜻", "'따뜻한'에서 딴 '따뜻'은 혼자 쓰는 말이 아니라 뒤에 말을 이으면 상호로 어색해 이름에 넣지 않았어요.")]
    [InlineData("pet", "따뜻함", "따뜻", "'따뜻함'에서 딴 '따뜻'은 혼자 쓰는 말이 아니라 뒤에 말을 이으면 상호로 어색해 이름에 넣지 않았어요.")]
    [InlineData("pet", "새로움", "새로", "'새로움'에서 딴 '새로'는 혼자 쓰는 말이 아니라 뒤에 말을 이으면 상호로 어색해 이름에 넣지 않았어요.")]
    [InlineData("pet", "즐거움", "즐거", "'즐거움'에서 딴 '즐거'는 혼자 쓰는 말이 아니라 뒤에 말을 이으면 상호로 어색해 이름에 넣지 않았어요.")]
    [InlineData("pet", "반짝임", "반짝", "'반짝임'에서 딴 '반짝'은 혼자 쓰는 말이 아니라 뒤에 말을 이으면 상호로 어색해 이름에 넣지 않았어요.")]
    [InlineData("cafe", "깨끗한", "깨끗", "'깨끗한'에서 딴 '깨끗'은 혼자 쓰는 말이 아니라 뒤에 말을 이으면 상호로 어색해 이름에 넣지 않았어요.")]
    public async Task Company_AdjectiveStem_NotJoined(string industry, string keyword, string stem, string notice)
    {
        // 1127 런타임 검증: 카페 + '따뜻한' → '따뜻빛' 83점. 어미를 뗀 형용사 어간은 혼자 쓰지 않는 말이라 뒤에 어미를 이으면 말이 되지 않는다
        foreach (var style in new[] { "all", "pure-korean" })
        {
            var r = await new CompanyNamingEngine().GenerateAsync(industry, new[] { keyword }, "warm", style, 0, 12);
            Assert.NotEmpty(r.Candidates);
            Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(stem, StringComparison.Ordinal));
            // 같은 소리의 한자가 든 검수쌍이 목록에 있으면 그 안내가 먼저다(옛 경로 그대로 — 반짝임: 소리 매칭 한자)
            Assert.True(r.KeywordNotices.Contains(notice)
                || r.KeywordNotices.Contains($"'{keyword}'{(HasFinal(keyword[^1]) ? "은" : "는")} 같은 소리의 한자로 담았어요."),
                string.Join(" / ", r.KeywordNotices));
            Assert.DoesNotContain(r.KeywordNotices, n => n.Contains("따서 썼어요", StringComparison.Ordinal) || n.Contains("바꾸면 들어갈 수 있어요", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("cafe", "다정함", "다정")]     // 한자어 명사(多情)
    [InlineData("cafe", "행복한", "행복")]
    [InlineData("cafe", "사랑의", "사랑")]
    [InlineData("cafe", "향기로운", "향기")]
    [InlineData("cafe", "꽃다운", "꽃")]
    public async Task Company_NounRoot_StillJoined(string industry, string keyword, string root)
    {
        var r = await new CompanyNamingEngine().GenerateAsync(industry, new[] { keyword }, "warm", "all", 0, 12);
        Assert.Contains(r.Candidates, c => c.Name.StartsWith(root, StringComparison.Ordinal));
        Assert.Contains(r.KeywordNotices, n => n.Contains($"'{root}'만 따서 썼어요", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("보관함")]
    [InlineData("보물함")]
    [InlineData("잠수함")]
    [InlineData("전투함")]
    [InlineData("최소한")]
    [InlineData("무책임")]
    public async Task Company_ObjectOrAdverbNoun_NotUsedAsHead(string keyword)
    {
        // 1127 런타임 검증: 카페 + '보관함' → '보관함빛' 81점. 자르지도(옛 '보관담') 앞머리로 세우지도 않는다
        var r = await new CompanyNamingEngine().GenerateAsync("cafe", new[] { keyword }, "warm", "all", 0, 12);
        Assert.NotEmpty(r.Candidates);
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(keyword[..2], StringComparison.Ordinal));
        Assert.Contains($"'{keyword}'{(HasFinal(keyword[^1]) ? "은" : "는")} 뒤에 말을 이어 상호로 만들면 어색해 이름에 넣지 않았어요.", r.KeywordNotices);
    }

    private static bool HasFinal(char syllable) => syllable >= 0xAC00 && syllable <= 0xD7A3 && (syllable - 0xAC00) % 28 != 0;
}
