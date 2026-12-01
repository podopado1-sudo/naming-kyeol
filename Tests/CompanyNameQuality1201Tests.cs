using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-01 이름 품질 묶음 — 상호 설명의 같은 말 괄호(빛(빛)·길(길) — 결정표 meaning.company). 1127 런타임 검증(이름품질-1127.md D)의 재현 입력.
/// 같은 목록의 '따뜻빛'·'보관함빛'(혼자 쓰지 않는 어간·물건 낱말을 앞머리로 잇기)은 결정표 밖이라 이 묶음에서 고치지 않았다(사용자 결정 대기).
/// </summary>
public class CompanyNameQuality1201Tests
{
    // ── 상호: 같은 말 괄호 ──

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
}
