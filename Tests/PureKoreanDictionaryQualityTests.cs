using System.Text.Json;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 순우리말 사전·추천 품질(2026-12-01 이름 품질 묶음 — 결정표 pure 갈래·G10 ③).
/// 생성 결과 덤프(dump-gen) 심사에서 나온 것: 같은 이름 두 줄 18개(성별 거르기가 묶기보다 먼저 돌아 neutral 줄이 반대 성별 요청에도 남음 — 남아 3위 아름),
/// 출생 통계와 반대인 genderFit(이삭 female — 남 823·여 27, 여아 요청 1위), 낱말·조각 항목(거름·우뚝·널리·너른·나들),
/// 다움을 '다음'으로 푼 뜻.
/// 기대값은 출생 통계 원자료(data/name-gender-stats.json)·손 표로 따로 센다.
/// </summary>
public class PureKoreanDictionaryQualityTests
{
    /// <summary>2026-12-01 사전에서 지운 이름 — 낱말·조각·놀림·'-이' 애칭형(결정표 pure.delete + deleteOptional 다솜이)</summary>
    private static readonly string[] RemovedNames =
        { "거름", "너른", "널리", "나들", "우뚝", "고른", "드높", "나들이", "너른들", "솜비", "라온이", "다솜이" };

    private static Dictionary<string, (long m, long f)> LoadBirthStats()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "name-gender-stats.json");
        Assert.True(File.Exists(path), "data/name-gender-stats.json 이 산출물에 없다");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("names").EnumerateObject()
            .ToDictionary(p => p.Name, p => (p.Value.GetProperty("m").GetInt64(), p.Value.GetProperty("f").GetInt64()), StringComparer.Ordinal);
    }

    /// <summary>출생 통계 20명 이상인 이름의 여성 비 — 없으면 null(통계 파일의 10~19명 이름은 표본이 작아 보지 않는다)</summary>
    private static double? FemaleRatio(Dictionary<string, (long m, long f)> stats, string name)
        => stats.TryGetValue(name, out var s) && s.m + s.f >= 20 ? (double)s.f / (s.m + s.f) : null;

    // ═══════════════════════════════════════════════════════════════
    // 사전
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Dictionary_HasNoDuplicateNames()
    {
        var dups = PureKoreanNameEngine.DictionaryEntries.GroupBy(e => e.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(dups.Count == 0, $"같은 이름 두 줄: {string.Join(" ", dups)}");
        Assert.True(PureKoreanNameEngine.DictionaryEntries.Count >= 250, $"사전이 비정상적으로 작다: {PureKoreanNameEngine.DictionaryEntries.Count}");
    }

    [Fact]
    public void Dictionary_GenderFit_AgreesWithBirthStats()
    {
        // 출생 20명 이상인 항목: male 인데 여성 비 0.7 이상(반대 성 70%), female 인데 0.3 이하, neutral 인데 0.8 이상·0.2 이하면 틀린 값
        var stats = LoadBirthStats();
        var bad = new List<string>();
        int checkedCount = 0;
        foreach (var e in PureKoreanNameEngine.DictionaryEntries)
        {
            if (FemaleRatio(stats, e.Name) is not { } fr) continue;
            checkedCount++;
            bool wrong = e.GenderFit switch
            {
                "male" => fr >= 0.7,
                "female" => fr <= 0.3,
                "neutral" => fr >= 0.8 || fr <= 0.2,
                _ => true,
            };
            if (wrong) bad.Add($"{e.Name}({e.GenderFit}, 여성 비 {fr:F3})");
        }
        Assert.True(checkedCount >= 100, $"통계가 있는 항목이 비정상적으로 적다: {checkedCount}");
        Assert.True(bad.Count == 0, $"genderFit 이 출생 통계와 반대: {string.Join(", ", bad)}");
    }

    [Theory]
    // 결정표 genderFitFix·mergeDuplicates — 출생 통계 구간(여성 비 0.8 이상 female · 0.2 이하 male · 그 사이 neutral)
    [InlineData("이삭", "male")]
    [InlineData("한결", "male")]
    [InlineData("미르", "male")]
    [InlineData("한울", "male")]
    [InlineData("바론", "male")]
    [InlineData("마루", "male")]
    [InlineData("이슬", "female")]
    [InlineData("아름", "female")]
    [InlineData("아라", "female")]
    [InlineData("나래", "female")]
    [InlineData("새봄", "female")]
    [InlineData("열매", "female")]
    [InlineData("빛나", "female")]
    [InlineData("샛별", "female")]
    [InlineData("나라", "female")]
    [InlineData("벼리", "female")]
    [InlineData("다솜", "female")]
    [InlineData("새롬", "female")]
    [InlineData("새나", "female")]
    [InlineData("미래", "female")]
    [InlineData("늘봄", "female")]
    [InlineData("우리", "neutral")]   // 여 71% — 구간 안(0.2~0.8)
    [InlineData("도담", "neutral")]   // 여 38.5%
    [InlineData("새벽솔", "neutral")] // 통계 없음, 두 줄이 male·female 로 갈렸다
    public void Dictionary_GenderFit_HandCases(string name, string expected)
    {
        var entry = Assert.Single(PureKoreanNameEngine.DictionaryEntries, e => e.Name == name);
        Assert.Equal(expected, entry.GenderFit);
    }

    [Fact]
    public void Dictionary_RemovedWordLikeEntries_StayRemoved()
    {
        foreach (var name in RemovedNames)
            Assert.False(PureKoreanNameEngine.IsDictionaryName(name), $"{name}: 2026-12-01 에 지운 항목이 다시 들어왔다");
    }

    [Fact]
    public void Dictionary_Daum_IsNotGlossedAsDaeum()
    {
        // 다움 = '-답다'의 명사형. 옛 풀이는 '다음 세대를 이끄는' / '다음 — 미래를 뜻하는 순우리말 어근'
        var daum = Assert.Single(PureKoreanNameEngine.DictionaryEntries, e => e.Name == "다움");
        Assert.DoesNotContain("다음", daum.Meaning);
        Assert.DoesNotContain("다음", daum.Origin);
        Assert.Contains("답다", daum.Origin);
    }
}
