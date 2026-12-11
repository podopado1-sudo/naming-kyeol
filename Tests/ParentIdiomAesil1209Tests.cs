using System.Text.Json;
using NameForm.Application.Engines;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 결정 11-4 — 부모 키워드 '사랑'의 애실 愛實 카드가 인용하던 관용구 '사랑의 열매'를 '사랑의 결실'로(이름보다 모금 단체 이름이 먼저 떠올랐다).
/// 문구만 바뀌고 후보·한자·걸리는 키워드는 그대로다(data/idiom_keywords.json 한 줄, keywords·meanings 그대로).
/// </summary>
public class ParentIdiomAesil1209Tests
{
    private readonly ParentBasedNamingEngine _engine = new(new NamePoolEngine(new FakeSajuCalculationService()), new NameReversalEngine());

    [Fact]
    public void IdiomFile_LoveFruit_RenamedToGyeolsil_KeywordsAndMeaningsKept()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "idiom_keywords.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var entry = doc.RootElement.EnumerateArray()
            .Single(e => e.GetProperty("meanings").EnumerateArray().Select(m => m.GetString()).SequenceEqual(new[] { "사랑", "결실", "열매" }));
        Assert.Equal("사랑의 결실", entry.GetProperty("idiom").GetString());
        Assert.Equal(new[] { "사", "랑", "열", "매", "인" }, entry.GetProperty("keywords").EnumerateArray().Select(k => k.GetString()));
        Assert.DoesNotContain(doc.RootElement.EnumerateArray(), e => e.GetProperty("idiom").GetString() == "사랑의 열매");
    }

    [Theory]
    [InlineData("사랑", "female")]
    [InlineData("사랑", "none")]
    [InlineData("열매", "female")] // 관용구 문구에서 빠진 낱말 — 뜻 낱말(meanings)로 여전히 걸린다
    public async Task Aesil_KeepsHanja_QuotesGyeolsil(string keyword, string gender)
    {
        var list = await _engine.GenerateCandidatesAsync("김", null, null, null, null, keyword, new DateTime(2025, 3, 2), gender, "neutral");
        var aesil = Assert.Single(list, c => c.Name == "애실");
        Assert.Equal("\u611B\u5BE6", aesil.Hanja); // 愛 사랑 애 + 實 열매 실 — 옛 카드와 같은 글자
        Assert.Contains("관용구 '사랑의 결실'에서", aesil.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(list, c => c.Description.Contains("사랑의 열매", StringComparison.Ordinal)); // 모금 단체 이름이 먼저 떠올랐다
    }
}
