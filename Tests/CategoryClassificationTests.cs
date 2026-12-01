using System.Reflection;
using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

[Collection(HanjaDictionaryMutationCollection.Name)]
public class CategoryClassificationTests
{
    /// <summary>
    /// HanjaData.ClassifyCategoryByMeaning(private static)을 리플렉션으로 호출.
    /// 공개 경로(UpdateMeaningAndClassify)는 사전 등재 여부·기존 카테고리에 따라
    /// 분류를 건너뛰므로, 분류 규칙 자체는 여기서 직접 검증한다.
    /// </summary>
    private static string ClassifyCategoryByMeaning(string meaning)
    {
        var method = typeof(HanjaData).GetMethod(
            "ClassifyCategoryByMeaning",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        return (string)method!.Invoke(null, new object[] { meaning })!;
    }

    // 기대값은 scripts/category_keywords.json의 legacy_category_keywords 기준
    // (가장 긴 매칭 키워드 우선 — 완전 일치가 자연히 최우선, 동률 시 자연 → 덕목 → 개념).
    // "지혜"·"용기"는 개념 키워드에 완전 일치하므로 덕목 '지'/자연 '용'보다 우선한다.
    [Theory]
    [InlineData("물", "자연")]
    [InlineData("강", "자연")]
    [InlineData("바다", "자연")]
    [InlineData("산", "자연")]
    [InlineData("하늘", "자연")]
    [InlineData("덕", "덕목")]
    [InlineData("선", "덕목")]
    [InlineData("효", "덕목")]
    [InlineData("인", "덕목")]
    [InlineData("빛", "개념")]
    [InlineData("지혜", "개념")]
    [InlineData("용기", "개념")]
    public void ClassifyCategoryByMeaning_ValidKeywords_ReturnsCorrectCategory(string meaning, string expectedCategory)
    {
        // Act
        var actualCategory = ClassifyCategoryByMeaning(meaning);

        // Assert
        Assert.Equal(expectedCategory, actualCategory);
    }

    [Fact]
    public void UpdateMeaningAndClassify_WithNatureKeyword_SetsCategory()
    {
        // Arrange
        var character = "水";
        var meaning = "물";

        // Act
        // Note: This requires the character to exist in the dictionary
        // We'll test the concept rather than exact implementation
        var hanja = HanjaData.FindByCharacter(character);

        if (hanja != null)
        {
            // 공유 사전의 항목을 고치는 테스트다 — 끝나면 원래 뜻·카테고리로 되돌린다
            // (되돌리지 않으면 같은 실행의 뒤 테스트가 水 의 뜻을 '물 수'가 아니라 '물'로 본다)
            var (originalMeaning, originalCategory) = (hanja.Meaning, hanja.Category);
            try
            {
                HanjaData.UpdateMeaningAndClassify(character, meaning);
                var updated = HanjaData.FindByCharacter(character);

                // Assert
                Assert.NotNull(updated);
                Assert.Equal(meaning, updated.Meaning);
                // Category should be set (either automatically or manually)
                Assert.NotNull(updated.Category);
            }
            finally
            {
                hanja.Meaning = originalMeaning;
                hanja.Category = originalCategory;
                // 고친 사이에 다른 테스트가 쌍둥이 엔진을 불렀다면 그때의 배정이 static 캐시에 남지 않게(12/01 반박 검토 nit)
                NameForm.Application.Engines.TwinNameEngine.ClearCaches();
            }
        }
    }
}
