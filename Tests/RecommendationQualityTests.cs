using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 추천 품질 회귀 방지 테스트.
///
/// 채점 정확도 회귀(ScoringServiceTests)는 별도로 있고, 이 파일은 다음을 보장한다:
/// - 골든 케이스: 잘 알려진 입력에 대해 합리적 점수의 후보가 반환된다
/// - 다양성: 첫 글자 도배, 유행 이름, 외래어, 부정 발음 등 회귀
/// - 카테고리 정상 동작: 한자/순우리말/3음절 카테고리가 비어있지 않음
/// </summary>
public class RecommendationQualityTests
{
    private readonly SmartRecommendationService _service;

    public RecommendationQualityTests()
    {
        HanjaData.LoadExternalData();

        var fakeSaju = new FakeSajuCalculationService();
        var namePoolEngine = new NamePoolEngine(fakeSaju);
        var nameReversalEngine = new NameReversalEngine();
        var parentBasedEngine = new ParentBasedNamingEngine(namePoolEngine, nameReversalEngine);
        var aestheticEngine = new AestheticEngine();
        var harmonyEngine = new HarmonyEngine(fakeSaju);
        var scoringService = new ScoringService(aestheticEngine, harmonyEngine, new RarityScoringEngine());

        var recommendationService = new RecommendationService(
            new InMemoryRecommendationRepository(),
            namePoolEngine,
            scoringService,
            new RankerEngine(),
            new ExplanationEngine(),
            parentBasedEngine,
            new DualNameEngine(fakeSaju, new YongshinCalculationService()),
            NullLogger<RecommendationService>.Instance);

        var twinNameService = new TwinNameService(
            new TwinNameEngine(fakeSaju),
            scoringService,
            new ExplanationEngine(),
            NullLogger<TwinNameService>.Instance);

        _service = new SmartRecommendationService(
            recommendationService,
            new PureKoreanNameEngine(),
            new CreativeNamingEngine(),
            new ThreeSyllableEngine(),
            new RareSurnameEngine(),
            parentBasedEngine,
            twinNameService,
            new RequiredCharEngine(fakeSaju),
            new DualNameEngine(fakeSaju, new YongshinCalculationService()));
    }

    // ============================================================
    // 골든 케이스 — 잘 알려진 입력에 대한 안정성
    // ============================================================

    /// <summary>
    /// 골든 케이스: "김+1985-06-05+female+soft" → TopPick 점수 75+ 보장.
    /// 점수 분포가 정상 운영되고 있는지 회귀 방지.
    /// </summary>
    [Theory]
    [InlineData("김", "1985-06-05", "female", "soft", 75)]
    [InlineData("이", "1990-03-21", "male", "neutral", 75)]
    [InlineData("박", "2024-01-15", "female", "neutral", 75)]
    [InlineData("최", "2020-08-20", "male", "strong", 75)]
    [InlineData("정", "2023-11-30", "none", "neutral", 75)]
    public async Task GoldenCase_TopPick_ScoreAboveThreshold(
        string lastName, string birthDate, string gender, string tone, int minScore)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = birthDate,
            Gender = gender,
            Tone = tone,
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);

        Assert.NotNull(result.TopPick);
        Assert.True(result.TopPick!.Candidate.Score >= minScore,
            $"'{lastName}' 골든 케이스 TopPick 점수 {result.TopPick.Candidate.Score} < {minScore}");
    }

    // ============================================================
    // 다양성 — 첫 글자 도배 회귀
    // ============================================================

    /// <summary>
    /// 첫 글자(이름) 도배 방지: 한 카테고리 안에서 동일 첫 글자가 4개 이상 나오면 안 된다.
    /// NamePoolEngine의 다양성 캡(GroupBy.Take(3))이 작동하는지 보장.
    /// </summary>
    [Theory]
    [InlineData("김", "2024-06-15", "female", "soft")]
    [InlineData("이", "2020-01-01", "male", "strong")]
    [InlineData("박", "2023-08-20", "none", "neutral")]
    public async Task Diversity_FirstCharacterCap_AtMostThreePerCategory(
        string lastName, string birthDate, string gender, string tone)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = birthDate,
            Gender = gender,
            Tone = tone,
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);

        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);

        var firstCharCounts = standardCategory!.Names
            .GroupBy(n => n.Name[0])
            .Select(g => new { Char = g.Key, Count = g.Count() })
            .ToList();

        foreach (var group in firstCharCounts)
        {
            Assert.True(group.Count <= 3,
                $"'{lastName}' 카테고리에 동일 첫 글자 '{group.Char}'가 {group.Count}개 — 다양성 캡(3) 위반");
        }
    }

    // ============================================================
    // 유행 이름 회피 (NamingPrinciples.TrendyNames)
    // ============================================================

    /// <summary>
    /// 표준 카테고리의 추천 후보 중 유행 이름(NamingPrinciples.TrendyNames에 등록된)이 없어야 한다.
    /// </summary>
    [Fact]
    public async Task Quality_StandardCategory_NoTrendyNames()
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "2024-06-15",
            Gender = "female",
            Tone = "soft",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);

        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);

        foreach (var candidate in standardCategory!.Names)
        {
            Assert.False(NamingPrinciples.IsTrendyName(candidate.Name),
                $"유행 이름 '{candidate.Name}'이 표준 추천에 포함됨");
        }
    }

    /// <summary>
    /// 비이름 음절 조합·부정 연상 이름 회귀 방지 (2026-06-13 실측 문제 사례).
    /// 경타/빈기/아상 같은 조합과 광부/백기/우상 같은 동음이의어가
    /// 표준 추천 상위에 다시 나타나면 안 된다.
    /// </summary>
    [Theory]
    [InlineData("김", "male")]
    [InlineData("김", "female")]
    [InlineData("이", "female")]
    [InlineData("박", "male")]
    [InlineData("최", "female")]
    [InlineData("허", "male")]
    public async Task Quality_StandardCategory_NoNonNameCombinations(string lastName, string gender)
    {
        var knownOffenders = new HashSet<string>
        {
            "경타", "빈기", "아상", "건부", "반광", "규룡", "부광",
            "광부", "백기", "우상", "유신", "비광", "구민", "수용"
        };

        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = "2026-03-15",
            Gender = gender,
            Tone = "neutral",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);

        foreach (var candidate in standardCategory!.Names)
        {
            Assert.False(knownOffenders.Contains(candidate.Name),
                $"비이름/부정 연상 이름 '{candidate.Name}'이 표준 추천에 포함됨 ({lastName}/{gender})");
            Assert.False(ForbiddenWordData.IsNegativeHomophoneName(candidate.Name),
                $"부정 연상 동음이의어 '{candidate.Name}'이 표준 추천에 포함됨 ({lastName}/{gender})");
        }
    }

    /// <summary>
    /// 표준 추천 상위 10개의 평균 이름다움이 충분히 높아야 한다.
    /// 음운만 매끄러운 비이름 조합이 풀을 채우는 회귀 방지.
    /// </summary>
    [Theory]
    [InlineData("김")]
    [InlineData("허")]
    public async Task Quality_StandardCategory_AverageNameLikeness(string lastName)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = "2026-03-15",
            Gender = "female",
            Tone = "neutral",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);

        var top10 = standardCategory!.Names.Take(10).Select(n => n.Name).ToList();
        Assert.NotEmpty(top10);

        var avgLikeness = top10.Average(NamingPrinciples.EvalNameLikeness);
        Assert.True(avgLikeness >= 0.7,
            $"표준 상위 10개 평균 이름다움 {avgLikeness:F2} < 0.7 — 후보: {string.Join(", ", top10)}");
    }

    /// <summary>
    /// 성별 정책 (2026-06-17 부드러운 강등 전환): 반대 성별로 뚜렷이 기우는 이름은
    /// 목록엔 라벨과 함께 남기되 1위/TopPick엔 오지 않는다. (옛 정책: 상위 10 전면 차단)
    /// </summary>
    [Theory]
    [InlineData("김", "female")]
    [InlineData("이", "female")]
    [InlineData("최", "female")]
    [InlineData("김", "male")]
    [InlineData("윤", "male")]
    public async Task Quality_StandardCategory_GenderPolicy(string lastName, string gender)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = "2026-03-15",
            Gender = gender,
            Tone = "neutral",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);
        var names = standardCategory!.Names;
        Assert.NotEmpty(names);

        // 1) 표준 1위는 반대 성별 라벨이 없어야 함 (라벨 이름은 하단 정렬)
        Assert.True(string.IsNullOrEmpty(names[0].GenderNote),
            $"표준 1위가 반대 성별 이름 ({lastName}/{gender}): {names[0].Name} [{names[0].GenderNote}]");

        // 2) TopPick도 반대 성별 라벨이 없어야 함
        if (result.TopPick != null)
            Assert.True(string.IsNullOrEmpty(result.TopPick.Candidate.GenderNote),
                $"TopPick이 반대 성별 이름 ({lastName}/{gender}): {result.TopPick.Candidate.FullName}");

        // 3) 목록에 반대 성별로 기우는 이름이 있으면 GenderNote 라벨이 붙어 있어야 함
        foreach (var n in names.Take(10))
        {
            var expectedLabel = NamingPrinciples.GenderLeanLabel(n.Name, gender);
            if (!string.IsNullOrEmpty(expectedLabel))
                Assert.Equal(expectedLabel, n.GenderNote);
        }
    }

    /// <summary>
    /// 창의적 작명 카테고리에 유행 이름이 나오면 안 된다 (세대 중립 철학).
    /// 미등록 성씨 폴백 사전에 유행 이름이 섞여 있던 회귀 방지 (2026-06-13).
    /// </summary>
    [Theory]
    [InlineData("허", "male")]
    [InlineData("허", "female")]
    [InlineData("윤", "male")]
    [InlineData("윤", "female")]
    [InlineData("김", "female")]
    public async Task Quality_CreativeCategory_NoTrendyNames(string lastName, string gender)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = "2026-03-15",
            Gender = gender,
            Tone = "neutral",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var creativeCategory = result.Categories.FirstOrDefault(c => c.Type == "creative");
        Assert.NotNull(creativeCategory);

        foreach (var candidate in creativeCategory!.Names)
        {
            Assert.False(NamingPrinciples.IsTrendyName(candidate.Name),
                $"유행 이름 '{candidate.Name}'이 창의적 작명에 포함됨 ({lastName}/{gender})");
        }
    }

    // ============================================================
    // 외래어 발음 회피 (NamingPrinciples.EvalForeignPhonotactics)
    // ============================================================

    /// <summary>
    /// 명백한 외래어 발음("조지", "줄리" 등)은 표준 추천에 거의 나오지 않아야 한다.
    /// EvalForeignPhonotactics 가산이 잘 적용되는지 검증.
    /// </summary>
    [Fact]
    public async Task Quality_StandardCategory_FewForeignSoundingNames()
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "2024-06-15",
            Gender = "female",
            Tone = "soft",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);

        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);

        var foreignSounding = standardCategory!.Names
            .Where(n => NamingPrinciples.EvalForeignPhonotactics(n.Name) < 0.5)
            .ToList();

        // 외래어 발음 점수 < 0.5인 이름이 전체의 5% 미만이어야 함
        var ratio = (double)foreignSounding.Count / standardCategory.Names.Count;
        Assert.True(ratio < 0.05,
            $"외래어 발음 후보 {foreignSounding.Count}/{standardCategory.Names.Count} ({ratio:P0}) — 5% 초과");
    }

    // ============================================================
    // 카테고리 활성화 — 기본 옵션에서 비어있지 않음
    // ============================================================

    /// <summary>
    /// 기본 옵션(IncludePureKorean, IncludeCreative, IncludeThreeSyllable 모두 true)일 때
    /// 각 카테고리가 비어있지 않아야 한다.
    /// </summary>
    [Fact]
    public async Task Quality_DefaultCategories_AllPopulated()
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "2024-06-15",
            Gender = "none",
            Tone = "neutral",
            IncludePureKorean = true,
            IncludeCreative = true,
            IncludeThreeSyllable = true,
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);

        Assert.All(result.Categories, category =>
            Assert.True(category.Names.Count > 0,
                $"카테고리 '{category.Type}'가 비어있음"));

        // standard / pure-korean / creative 최소 3개는 존재
        var types = result.Categories.Select(c => c.Type).ToHashSet();
        Assert.Contains("standard", types);
        Assert.Contains("pure-korean", types);
        Assert.Contains("creative", types);
    }

    // ============================================================
    // 점수 일관성 — 같은 카테고리 내 score가 단조 감소
    // ============================================================

    /// <summary>
    /// 표준 카테고리의 순서 계약 — 세 토막이고 토막 안은 저마다 실명(출생 10명 이상) 먼저·score 내림차순이다(2026-12-01 K4):
    ///  ① 1~3위 = 반대 성별 노트(GenderNote)가 없고 요청 성별 출생이 100명 이상인 이름 가운데 score 가 높은 셋(2026-12-08 결정 2-1 — 셋보다 적으면 있는 만큼)
    ///  ② 그 밖의 노트 없는 이름 ③ 노트 있는 이름(점수와 무관하게 목록 하단 — 2026-10-22 S4: 노트 묶음 1위 92가 노트 없는 묶음 끝 85보다 높았다)
    /// 4위 아래 점수가 1~3위보다 높을 수 있다 — 옛 단언 '노트 없는 묶음 전체가 score 내림차순'은 결정 2-1 뒤 덤프 654호출 중 110호출에서 어긋난다
    /// (첫 입력은 우연히 통과했고, 뒤 두 입력은 어긋나는 쪽이다 — 기빈 여 44명·준유 남녀 합 85명이 앞 이름보다 점수가 높은데 4위 아래다).
    /// 출생 수는 원자료(NameGenderData.NameCounts)로 따로 센다. 이 클래스의 사주는 가짜(고정 명식)다 — 실제 사주 격자는 RankRules1209Tests.
    /// </summary>
    [Theory]
    [InlineData("김", "2024-06-15", "female", "soft")]
    [InlineData("박", "2025-03-02", "female", "strong")]
    [InlineData("안", "2025-03-02", "none", "strong")]
    public async Task Quality_StandardCategory_TopTierFirst_ThenScoresDescending(string lastName, string birthDate, string gender, string tone)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = birthDate,
            Gender = gender,
            Tone = tone,
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standardCategory = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standardCategory);

        var names = standardCategory!.Names.Where(n => n.Score.HasValue).ToList();

        // 노트 없는 이름이 노트 있는 이름보다 모두 앞선다
        int firstNoted = names.FindIndex(n => !string.IsNullOrEmpty(n.GenderNote));
        if (firstNoted >= 0)
            Assert.All(names.Skip(firstNoted), n => Assert.False(string.IsNullOrEmpty(n.GenderNote), $"노트 없는 {n.Name}이 노트 묶음 뒤에 있음"));

        // 요청 성별 쪽 출생 수(male → 남, female → 여, none → 남녀 합) — 원자료, 통계에 없으면 0
        long Births(string name) => NameGenderData.NameCounts(name, 1) is { } c ? gender switch { "male" => c.m, "female" => c.f, _ => c.m + c.f } : 0;
        bool RealName(string name) => NameGenderData.NameCounts(name, 1) is { } c && c.m + c.f >= 10;

        // ① 1~3위 = 노트 없고 요청 성별 100명 이상인 이름 가운데 score 가 높은 셋
        var qualifying = names.Where(n => string.IsNullOrEmpty(n.GenderNote) && Births(n.Name) >= 100).ToList();
        int topCount = Math.Min(3, qualifying.Count);
        Assert.True(topCount > 0, "요청 성별 100명 이상 이름이 없어 순서 규칙을 보지 못함 — 입력을 다시 고를 것");
        var top = names.Take(topCount).ToList();
        Assert.All(top, n => Assert.Contains(n, qualifying));
        Assert.All(qualifying.Except(top), n => Assert.True(n.Score <= top.Min(t => t.Score),
            $"요청 성별 100명 이상인 {n.Name}({n.Score})이 1~3위({string.Join(",", top.Select(t => t.Name + t.Score))})보다 점수가 높은데 4위 아래에 있음"));

        // ①·②·③ 토막 안의 차례 — 실명 먼저, 그 안은 score 내림차순
        foreach (var group in new[]
        {
            top,
            names.Skip(topCount).Where(n => string.IsNullOrEmpty(n.GenderNote)).ToList(),
            names.Where(n => !string.IsNullOrEmpty(n.GenderNote)).ToList(),
        })
        {
            for (int i = 1; i < group.Count; i++)
            {
                var (prev, cur) = (group[i - 1], group[i]);
                if (RealName(prev.Name) && !RealName(cur.Name)) continue;
                Assert.False(!RealName(prev.Name) && RealName(cur.Name), $"실명 {cur.Name}이 실명 아닌 {prev.Name} 뒤에 있음");
                Assert.True(cur.Score <= prev.Score, $"점수 정렬 오류: {prev.Name}={prev.Score} 뒤에 {cur.Name}={cur.Score}");
            }
        }
    }

    // ============================================================
    // 입력 영향 회귀 — 의미 키워드가 결과를 바꾸는지
    // ============================================================

    // ============================================================
    // 깊은 다양성 — 둘째 글자, 카테고리 전체 분포
    // ============================================================

    /// <summary>
    /// 둘째 글자(이름의 끝 글자)도 다양해야 한다. 한 카테고리 내 동일 둘째 글자 ≤ 3.
    /// </summary>
    [Theory]
    [InlineData("김")]
    [InlineData("이")]
    [InlineData("박")]
    public async Task Diversity_SecondCharacterCap_AtMostThreePerCategory(string lastName)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = "2024-06-15",
            Gender = "female",
            Tone = "soft",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standard = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standard);

        var secondCharCounts = standard!.Names
            .Where(n => n.Name.Length >= 2)
            .GroupBy(n => n.Name[1])
            .Select(g => new { Char = g.Key, Count = g.Count() })
            .ToList();

        foreach (var group in secondCharCounts)
        {
            Assert.True(group.Count <= 3,
                $"'{lastName}' 카테고리에 동일 둘째 글자 '{group.Char}'가 {group.Count}개 — 다양성 캡(3) 위반");
        }
    }

    /// <summary>
    /// 표준 카테고리에서 첫 글자가 최소 5종류 이상 나와야 한다 (단조 회피).
    /// </summary>
    [Fact]
    public async Task Diversity_StandardCategory_FirstCharVarietyAtLeastFive()
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "2024-06-15",
            Gender = "female",
            Tone = "soft",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standard = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standard);

        var distinctFirstChars = standard!.Names.Select(n => n.Name[0]).Distinct().Count();
        Assert.True(distinctFirstChars >= 5,
            $"표준 카테고리 첫 글자 종류 {distinctFirstChars}개 — 5종 미만 (단조)");
    }

    /// <summary>
    /// 동일 한자 의미를 가진 후보들이 과도하게 몰리지 않아야 한다.
    /// 같은 발음(reading) 중복 회피 — 첫 글자 + 둘째 글자 조합(name)이 모두 distinct.
    /// </summary>
    [Theory]
    [InlineData("김")]
    [InlineData("이")]
    [InlineData("최")]
    public async Task Diversity_NoDuplicateNames(string lastName)
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = lastName,
            BirthDate = "2024-06-15",
            Gender = "none",
            Tone = "neutral",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);

        foreach (var category in result.Categories)
        {
            var names = category.Names.Select(n => n.Name).ToList();
            Assert.Equal(names.Count, names.Distinct().Count());
        }
    }

    /// <summary>
    /// 음운 회귀: 표준 카테고리 점수 분포의 상위 10개 평균이 70 이상.
    /// </summary>
    [Fact]
    public async Task Diversity_TopTenAverageScore_AtLeast70()
    {
        var request = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "1985-06-05",
            Gender = "female",
            Tone = "soft",
        };

        var result = await _service.GenerateSmartRecommendationsAsync(request);
        var standard = result.Categories.FirstOrDefault(c => c.Type == "standard");
        Assert.NotNull(standard);

        var top10Avg = standard!.Names
            .Where(n => n.Score.HasValue)
            .Take(10)
            .Average(n => n.Score!.Value);

        Assert.True(top10Avg >= 70,
            $"표준 카테고리 상위 10개 평균 {top10Avg:F1}점 — 70점 미만");
    }

    // ============================================================
    // 입력 영향 회귀 — 의미 키워드가 결과를 바꾸는지
    // ============================================================

    /// <summary>
    /// PreferredMeanings 입력 시 결과가 미입력과 달라야 한다 (NamePoolEngine 매칭 가산 검증).
    /// </summary>
    [Fact]
    public async Task Quality_PreferredMeanings_ChangesResults()
    {
        var baseRequest = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "2024-06-15",
            Gender = "female",
            Tone = "soft",
        };
        var withMeaningsRequest = new SmartRecommendationRequestDto
        {
            LastName = "김",
            BirthDate = "2024-06-15",
            Gender = "female",
            Tone = "soft",
            PreferredMeanings = new List<string> { "지혜", "맑음", "빛" },
        };

        var baseResult = await _service.GenerateSmartRecommendationsAsync(baseRequest);
        var withMeanings = await _service.GenerateSmartRecommendationsAsync(withMeaningsRequest);

        var baseNames = baseResult.Categories
            .First(c => c.Type == "standard").Names.Select(n => n.Name).ToList();
        var withMeaningsNames = withMeanings.Categories
            .First(c => c.Type == "standard").Names.Select(n => n.Name).ToList();

        // 두 결과가 완전히 같으면 의미 키워드 입력이 무시되고 있는 것 → 회귀
        Assert.NotEqual(baseNames, withMeaningsNames);
    }
}
