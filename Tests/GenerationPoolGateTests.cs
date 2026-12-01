using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Repositories;

namespace NameForm.Tests;

/// <summary>
/// 생성 엔진 1단계 — 풀 거르기(2026-11-27 BE-4 + 필수 글자 품질 + 쌍둥이 성별 + '담고 싶은 의미' 결정 A).
/// 버그 key: name-starts-with-surname · twin-engine-filters-missing · required-char-any-cap · required-char-hanja-reading · twin-duplicate-sets ·
/// surname-forbidden-word-blocks-all · required-char-everyday-word-gaps · search-meaning-keyword-ignored.
/// 기대값은 엔진 판정 함수를 다시 쓰지 않고 손 사례·출생 통계 원자료(NameGenderData)·사전 원문으로 따로 센다. 표본은 지어낸 값(김·이·허·남궁, 2025-03-02).
/// </summary>
public class GenerationPoolGateTests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public GenerationPoolGateTests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    /// <summary>출생 통계 원자료로 센 '반대 성별 비율' — 이름 전체 20명 이상이면 그 비율, 아니면 끝 음절 300명 이상 비율, 둘 다 없으면 null.</summary>
    private static double? OppositeLean(string name, string gender)
    {
        double? female = NameGenderData.NameCounts(name) is { } n
            ? (double)n.f / (n.m + n.f)
            : NameGenderData.FemaleRatioForLastSyllable(name[1..]);
        if (female == null) return null;
        return gender == "female" ? 1 - female.Value : female.Value;
    }

    // ═══════════════════════════════════════════════════════════════
    // 공용 거르기 (NamingPrinciples)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("이", "이준", true)]
    [InlineData("윤", "윤호", true)]
    [InlineData("남궁", "궁서", true)]   // 복성 — 두 음절 모두
    [InlineData("남궁", "남윤", true)]
    [InlineData("제갈", "제윤", true)]
    [InlineData("김", "이준", false)]
    [InlineData("이", "리윤", false)]   // 두음 꼴 메아리는 거르지 않는다(부모 기반이 뒤로만 보낸다)
    [InlineData("", "이준", false)]
    public void StartsWithChildSurname_HandCases(string lastName, string name, bool expected)
        => Assert.Equal(expected, NamingPrinciples.StartsWithChildSurname(lastName, name));

    [Theory]
    // 성과 같은 첫 글자(name-starts-with-surname)
    [InlineData("이", "이준", "child-surname")]
    [InlineData("윤", "윤지", "child-surname")]
    [InlineData("남궁", "궁서", "child-surname")]
    // 두음 위반 첫 음절 — 자모 규칙(옛 DueumMap 에 없던 린·녀 포함)
    [InlineData("김", "룡효", "dueum")]
    [InlineData("김", "린아", "dueum")]
    [InlineData("김", "녀진", "dueum")]
    // 생성 전용 낱말 — 날씨·아이 지칭·부정·생활어(twin-engine-filters-missing · required-char-everyday-word-gaps)
    [InlineData("김", "우천", "word-name")]
    [InlineData("김", "선포", "word-name")]
    [InlineData("김", "남아", "word-name")]
    [InlineData("김", "유아", "word-name")]
    [InlineData("김", "탁아", "word-name")]
    [InlineData("김", "탕아", "word-name")]
    [InlineData("김", "야하", "word-name")]
    [InlineData("김", "용서", "word-name")]
    [InlineData("김", "내용", "word-name")]
    [InlineData("김", "내연", "word-name")]
    [InlineData("김", "윤락", "word-name")]
    [InlineData("김", "보지", "word-name")]
    [InlineData("김", "형수", "word-name")]   // 필수 글자 엔진에서 옮긴 친족어
    // 끝 음절 '자' — 옛 세대 꼴(쌍둥이 '윤자')
    [InlineData("황보", "윤자", "old-generation")]
    // 성과 이름 경계의 금칙어는 잡고, 성 글자 안의 한 글자 금칙어(피·화·독)는 잡지 않는다(surname-forbidden-word-blocks-all)
    [InlineData("천", "민수", "forbidden")]   // 천민
    [InlineData("피", "눈송", "forbidden")]   // 피눈
    [InlineData("피", "하늘", null)]
    [InlineData("화", "준서", null)]
    [InlineData("독고", "서윤", null)]
    // 실명 10명 이상인 낱말 꼴 이름은 남긴다(원서 213·서한 692)
    [InlineData("이", "원서", null)]
    [InlineData("이", "서한", null)]
    [InlineData("김", "서윤", null)]
    // 2026-11-27 검토 — 넓힌 표가 스스로 든 범주에서 새던 것(필수 글자 X아·X수·X서, 쌍둥이 호우, 기본 추천 기미)
    [InlineData("김", "태아", "word-name")]  // 아이를 가리키는 말(실명 23)
    [InlineData("김", "아기", "word-name")]
    [InlineData("김", "아사", "word-name")]  // 餓死
    [InlineData("김", "비수", "word-name")]  // 匕首
    [InlineData("김", "자수", "word-name")]  // 自首
    [InlineData("김", "조서", "word-name")]  // 調書
    [InlineData("김", "치아", "word-name")]
    [InlineData("이", "호우", "word-name")]  // 豪雨 — 날씨 낱말, 실명 16
    [InlineData("김", "홍수", "word-name")]  // 洪水 — 실명 19
    [InlineData("김", "온수", "word-name")]
    [InlineData("김", "교수", "word-name")]
    [InlineData("김", "애수", "word-name")]
    [InlineData("김", "서사", "word-name")]
    [InlineData("강", "기미", "word-name")]
    [InlineData("김", "자아", "word-name")]
    [InlineData("김", "서민", "word-name")]  // 옛 중립 표(실명 21) → '낱말로 먼저 읽히는 말' 줄
    [InlineData("김", "동안", "word-name")]  // 실명 23
    [InlineData("김", "연도", "word-name")]  // 실명 15 — 같은 줄로 옮김
    [InlineData("김", "정보", "word-name")]  // 실명 12
    // 옛 중립 표에 있던 교민(실명 112)은 이름으로 쓰여 이제 거르지 않는다 — 선수 16·향수 11·필수 16 과 같은 판단
    [InlineData("김", "교민", null)]
    [InlineData("김", "필수", null)]
    public void CommonRejectReason_HandCases(string lastName, string name, string? expected)
        => Assert.Equal(expected, NamingPrinciples.CommonRejectReason(lastName, name));

    [Theory]
    // 미학 감점(AestheticEngine.IsCollisionWithCommonWord — 2026-11-27 aesthetic 갈래)과 같은 규칙: 생활어와 같거나 두 글자 이상 생활어를 품을 때만.
    // 옛 생성 쪽 규칙은 생활어가 이름을 품는 것(지우 ⊂ 지우개·나나 ⊂ 바나나·석 ⊂ 방석·상 ⊂ 책상)과 한 글자 생활어가 든 이름(문수 ⊃ 문·무진 ⊃ 무)까지 막았다
    [InlineData("지우", false)]
    [InlineData("나나", false)]
    [InlineData("석", false)]
    [InlineData("상", false)]
    [InlineData("문수", false)]
    [InlineData("무진", false)]
    [InlineData("파랑", false)]
    [InlineData("사과", true)]
    [InlineData("방석", true)]
    [InlineData("책상", true)]
    [InlineData("사과나", true)]   // 두 글자 생활어를 품는다
    [InlineData("문", true)]       // 한 글자 생활어는 외자 이름 그 자체일 때만
    [InlineData("무", true)]
    public void CollisionWithCommonWord_SameRuleAsAestheticPenalty(string name, bool expected)
        => Assert.Equal(expected, ForbiddenWordData.IsCollisionWithCommonWord(name));

    [Fact]
    public async Task CollisionRule_ReopensNames_ButWordNamesStayFiltered()
    {
        // 옛 규칙은 '문'·'무'가 든 이름을 모두 막아 필수 글자 '문'·'무'가 0개였고, 지우(⊂ 지우개)도 생성에서 빠졌다.
        // 새 규칙으로 그 이름들이 다시 나오되, 옛 규칙이 우연히 걸러 주던 낱말(조문·비문·애무·무지·문제·주문·자동 …)은 낱말 표가 거른다 — 기대 낱말은 손으로 적은 표
        Assert.Null(NamingPrinciples.CommonRejectReason("김", "지우"));
        var engine = new RequiredCharEngine(_saju);
        var jiu = await engine.GenerateCandidatesAsync("김", "우", "last", Birth, "none", "neutral");
        Assert.Contains(jiu, c => c.Name == "지우");

        string[] words = { "조문", "제문", "비문", "문상", "애무", "무지", "무정", "문제", "문의", "주문", "자문", "지문", "소문", "무기", "의무", "사무", "자동", "비전", "비행" };
        // 고른 자리가 없으면 '문'·'무'가 든 실명 아닌 이름은 한 글자 생활어 검사(common-word)가 먼저 거른다 — 넣은 글자가 '문'·'무'일 때도 걸리도록 낱말 표에 있는지 본다
        foreach (var w in words)
        {
            Assert.True(ForbiddenWordData.IsGeneratedWordName(w), w);
            Assert.NotNull(NamingPrinciples.CommonRejectReason("이", w));
        }
        foreach (var ch in new[] { "문", "무", "자", "동" })
        foreach (var pos in new[] { "first", "last", "any" })
        {
            var r = await engine.GenerateCandidatesAsync("김", ch, pos, Birth, "none", "neutral");
            if (ch is "문" or "무") Assert.NotEmpty(r);
            Assert.DoesNotContain(r, c => words.Contains(c.Name));
        }
    }

    /// <summary>한 글자 생활어 — CollisionWords 의 한 글자 낱말을 손으로 옮긴 것(표가 바뀌면 아래 테스트가 알린다).</summary>
    private static readonly HashSet<char> OneSyllableWords = new("문무파책칼옷");

    [Fact]
    public void OneSyllableCollisionWords_MatchCollisionTable()
        => Assert.True(OneSyllableWords.SetEquals(ForbiddenWordData.CollisionWords.Where(w => w.Length == 1).Select(w => w[0])),
            "CollisionWords 의 한 글자 낱말: " + string.Join("", ForbiddenWordData.CollisionWords.Where(w => w.Length == 1)));

    [Theory]
    // 2026-11-27 재검토: 생활어 판정을 미학 감점과 같은 규칙으로 고친 뒤(9a54203) 한 글자 생활어가 짝 음절(사용자가 넣지 않은 자리)로 든 한자어가 필수 글자 결과에 다시 나왔다.
    // 고른 자리(fixedIndex) 밖의 한 글자 생활어는 이름이 실명(출생 10명 이상)일 때만 받는다. 표본은 재검토 실측(김·이·박, 2025-03-02, 순위/개수)
    [InlineData("추문", 0, "common-word")]  // '추' 첫 자리 17/50
    [InlineData("고문", 0, "common-word")]  // '고' 22/50
    [InlineData("심문", 0, "common-word")]
    [InlineData("검문", 0, "common-word")]
    [InlineData("질문", 0, "common-word")]
    [InlineData("항문", 0, "common-word")]  // 남아 '항' 41/42
    [InlineData("음문", 0, "common-word")]  // 남아 '음' 41/42
    [InlineData("문구", 1, "common-word")]  // '구' 끝 자리 5~6/50
    [InlineData("문죄", 1, "common-word")]
    [InlineData("문초", 1, "common-word")]
    [InlineData("문란", 1, "common-word")]  // '란' 끝 45/50
    [InlineData("문맹", 1, "common-word")]
    [InlineData("문신", 1, "common-word")]
    [InlineData("문무", 0, "common-word")]  // 넣은 '무'·'문' 끼리도 짝 자리는 본다
    [InlineData("칼문", 0, "common-word")]
    [InlineData("문란", -1, "common-word")] // 고른 자리가 없으면(기본 추천·쌍둥이·희귀 성씨) 모든 음절
    [InlineData("추문", -1, "common-word")]
    // 실명(10명 이상)은 받는다 — 정문 51·영문 24·재무 42·문수·무진
    [InlineData("정문", 0, null)]
    [InlineData("영문", 0, null)]
    [InlineData("재무", 0, null)]
    [InlineData("문수", 1, null)]
    [InlineData("무진", -1, null)]
    [InlineData("문수", -1, null)]
    // 넣은 자리의 한 글자 생활어는 보지 않는다 — 넣은 글자 쪽에 남은 낱말은 생성 전용 낱말 표가 거른다(같은 재검토 실측)
    [InlineData("파선", 0, "word-name")]   // '파' 첫 자리 2/50 — 破船
    [InlineData("파가", 0, "word-name")]   // 여아 24/50 — 破家
    [InlineData("무학", 0, "word-name")]   // '무' 첫 13/50
    [InlineData("무미", 0, "word-name")]   // 여아 15/24
    [InlineData("형무", 1, "word-name")]   // '무' 끝 39/43 — 형무소
    [InlineData("동무", 1, "word-name")]
    [InlineData("기무", 1, "word-name")]
    [InlineData("유무", 1, "word-name")]
    [InlineData("주무", 1, "word-name")]
    [InlineData("형책", 1, "word-name")]   // '책' 끝 21/44 — 刑責
    [InlineData("남파", 1, "word-name")]   // '파' 끝 30/44 — 간첩 남파
    [InlineData("주파", 1, "word-name")]
    [InlineData("하문", 1, "word-name")]
    [InlineData("사문", 1, "word-name")]
    [InlineData("의문", 1, "word-name")]
    [InlineData("세탁", 0, "word-name")]   // 옛 규칙이 '생활어가 이름을 품는' 쪽으로 걸러 주던 말(세탁기)
    [InlineData("가락", 1, "word-name")]   // 숟가락
    [InlineData("옥수", 0, "word-name")]   // 옥수수 — '옥' 첫 자리 1위였다
    public void OneSyllableCommonWord_OutsideFixedSlot_OnlyRealNames(string name, int fixedIndex, string? expected)
    {
        // 사례가 실명 기준을 제대로 짚는지 원자료로 따로 확인한다(통과 사례 = 실명 10명 이상, 거름 사례 = 10명 미만)
        bool real = NameGenderData.NameCounts(name, minTotal: 10) is not null;
        Assert.Equal(expected is null, real);
        Assert.Equal(expected, NamingPrinciples.CommonRejectReason("김", name, fixedIndex));
    }

    [Theory]
    [InlineData("추", "first", "none", "추문")]
    [InlineData("고", "first", "none", "고문")]
    [InlineData("항", "first", "male", "항문")]
    [InlineData("음", "first", "male", "음문")]
    [InlineData("구", "last", "none", "문구")]
    [InlineData("란", "last", "none", "문란")]
    [InlineData("파", "first", "none", "파선")]
    [InlineData("파", "first", "female", "파가")]
    [InlineData("무", "first", "none", "무학")]
    [InlineData("무", "last", "none", "형무")]
    [InlineData("책", "last", "none", "형책")]
    [InlineData("파", "last", "none", "남파")]
    public async Task RequiredChar_ReviewedWordNames_NotGenerated(string ch, string pos, string gender, string word)
    {
        var engine = new RequiredCharEngine(_saju);
        foreach (var lastName in new[] { "김", "이", "박" })
        {
            var r = await engine.GenerateCandidatesAsync(lastName, ch, pos, Birth, gender, "neutral");
            Assert.NotEmpty(r);
            Assert.DoesNotContain(r, c => c.Name == word);
        }
    }

    [Fact]
    public async Task RequiredChar_AllSyllables_NoOneSyllableWordOutsideFixedSlot_UnlessRealName()
    {
        // 전 음절 × 첫·끝 × 성별 3(김, 2025-03-02): 고른 자리 밖에 한 글자 생활어가 있고 실명 10명 미만인 이름 0개.
        // 고치기 전에는 2,880요청 가운데 상위 20 에 이런 이름이 든 요청이 김 하나에서도 수백 개였다(추문·고문·문구·문란·항문 …).
        // 기대는 손으로 옮긴 한 글자 낱말 표와 출생 통계 원자료(NameCounts 10명 이상)로 센다 — 엔진 판정 함수를 쓰지 않는다
        var syllables = HanjaData.HanjaDictionary.Values
            .Select(h => h.Reading)
            .Where(r => r is { Length: 1 })
            .Concat(OneSyllableWords.Select(c => c.ToString()))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.True(syllables.Count > 400, $"음절 {syllables.Count}");
        var engine = new RequiredCharEngine(_saju);
        var bad = new List<string>();
        int names = 0, realKept = 0;
        foreach (var ch in syllables)
        foreach (var pos in new[] { "first", "last" })
        foreach (var gender in new[] { "none", "male", "female" })
        {
            foreach (var c in await engine.GenerateCandidatesAsync("김", ch, pos, Birth, gender, "neutral"))
            {
                names++;
                int fixedAt = c.Position == "first" ? 0 : 1;
                bool loose = c.Name.Where((x, i) => i != fixedAt && OneSyllableWords.Contains(x)).Any();
                if (!loose) continue;
                if (NameGenderData.NameCounts(c.Name, minTotal: 10) is null) bad.Add($"{ch}/{pos}/{gender}: {c.Name}");
                else realKept++;
            }
        }
        Assert.True(names > 50_000, $"후보 {names}");
        Assert.True(bad.Count == 0, $"{bad.Count}건: " + string.Join(", ", bad.Take(30)));
        Assert.True(realKept > 0, "실명(정문·영문·재무 …)은 남아야 한다");
    }

    [Fact]
    public async Task PoolAndTwin_OneSyllableWordNames_AreRealNames()
    {
        // 고른 자리가 없는 경로(기본 추천 풀·쌍둥이)는 모든 음절을 본다 — 한 글자 생활어가 든 이름은 실명(10명 이상)만(무경 416·무강 24·무건 159)
        var pool = new NamePoolEngine(_saju);
        var twin = new TwinNameEngine(_saju);
        var bad = new List<string>();
        foreach (var lastName in new[] { "김", "이", "문" })
        foreach (var gender in new[] { "none", "male", "female" })
        foreach (var tone in new[] { "neutral", "strong" })
        {
            var names = (await pool.GenerateCandidatesAsync(lastName, Birth, gender, tone)).ToList();
            foreach (var set in await twin.GenerateTwinSetsAsync(lastName, Birth, gender, tone, 2, null)) names.AddRange(set.Names);
            bad.AddRange(names.Where(n => n.Any(OneSyllableWords.Contains) && NameGenderData.NameCounts(n, minTotal: 10) is null)
                .Select(n => $"{lastName}/{gender}/{tone}: {n}"));
        }
        Assert.True(bad.Count == 0, string.Join(", ", bad));
    }

    [Fact]
    public void GeneratedEverydayNouns_AllUnderTenRealNames()
    {
        // 중립 표의 기준(주석·커밋 설명): 출생 통계 실명 10명 미만. 통계 파일은 10명 이상인 이름만 싣는다 — 실려 있으면 기준 밖이다.
        // 실명 10명 이상인데 낱말로 먼저 읽히는 말은 GeneratedNegativeOrKinshipWords 끝 줄에 근거와 함께 둔다(우천·서민·동안·연도·정보·호우·홍수)
        Assert.True(NameGenderData.HasData, "data/name-gender-stats.json 이 있어야 한다");
        var overTen = ForbiddenWordData.GeneratedEverydayNouns
            .Where(w => NameGenderData.NameCounts(w, minTotal: 10) is not null)
            .Select(w => $"{w}({NameGenderData.NameCounts(w, 10)!.Value.m + NameGenderData.NameCounts(w, 10)!.Value.f})")
            .ToList();
        Assert.True(overTen.Count == 0, "실명 10명 이상: " + string.Join(" ", overTen));
        Assert.All(new[] { "서민", "동안", "연도", "정보" }, w => Assert.Contains(w, ForbiddenWordData.GeneratedNegativeOrKinshipWords));
        Assert.DoesNotContain("교민", ForbiddenWordData.GeneratedEverydayNouns);
    }

    [Fact]
    public void CommonRejectReason_FixedSyllable_SkipsItsDueumButStillChecksDueumSpelling()
    {
        // 필수 글자 '련'을 첫 자리에 고르면 두음은 건너뛰지만, 두음 적용형 '연민'이 낱말이라 거른다(옛 IsExcludedName 과 같은 규칙)
        Assert.Equal("word-name", NamingPrinciples.CommonRejectReason("김", "련민", fixedIndex: 0));
        Assert.Null(NamingPrinciples.CommonRejectReason("김", "리아", fixedIndex: 0));
        // 필수 글자 '자'를 끝 자리에 고르면 '-자' 검사를 건너뛴다
        Assert.Null(NamingPrinciples.CommonRejectReason("최", "영자", fixedIndex: 1));
        Assert.Equal("old-generation", NamingPrinciples.CommonRejectReason("최", "영자"));
    }

    [Theory]
    // 인계 §3 2번의 필수 글자 결과 + 쌍둥이 표본 — 짝 음절이 그 자리에 출생신고 300건 미만
    [InlineData("서팽", true)]
    [InlineData("서박", true)]
    [InlineData("준패", true)]
    [InlineData("준묘", true)]
    [InlineData("현농", true)]
    [InlineData("현뇌", true)]
    [InlineData("야하", true)]
    [InlineData("탕하", true)]
    [InlineData("탁아", true)]
    [InlineData("윤치", true)]
    [InlineData("윤취", true)]
    [InlineData("농우", true)]
    // 실명(출생 20명 이상)은 짝 음절과 무관하게 통과 — 손 음절 표에 없는 철·혜도 실명이면 이름이다
    [InlineData("호철", false)]
    [InlineData("윤철", false)]
    [InlineData("서혜", false)]
    [InlineData("서윤", false)]
    [InlineData("지호", false)]
    public void HasAwkwardSyllable_HandCases(string name, bool expected)
    {
        Assert.True(NameGenderData.HasData, "data/name-gender-stats.json 이 있어야 한다");
        Assert.Equal(expected, NamingPrinciples.HasAwkwardSyllable(name));
    }

    [Fact]
    public void HasAwkwardSyllable_FixedSyllable_IsNotJudged()
    {
        // '내'는 첫 자리 출생 218건(< 300) — 사용자가 고른 글자(항렬자 來 의 두음 꼴)면 보지 않고 짝 음절 '윤'만 본다
        Assert.Null(NameGenderData.FemaleRatioForFirstSyllable("내", NamingPrinciples.NameLikeSyllableMinBirths));
        Assert.True(NamingPrinciples.HasAwkwardSyllable("내윤"));
        Assert.False(NamingPrinciples.HasAwkwardSyllable("내윤", fixedIndex: 0));
    }

    [Fact]
    public void CompletedNameRejectReason_OppositeGender_UsesNameStats()
    {
        // 윤철 남 219·여 0 — 여아 요청에서 거르고, 남아·무관에서는 남긴다
        Assert.Equal("opposite-gender", NamingPrinciples.CompletedNameRejectReason("황보", "윤철", "female"));
        Assert.Null(NamingPrinciples.CompletedNameRejectReason("황보", "윤철", "male"));
        Assert.Null(NamingPrinciples.CompletedNameRejectReason("황보", "윤철", "none"));
    }

    [Fact]
    public void ForbiddenAcrossSurname_OnlyCountsWordsCrossingTheBoundary()
    {
        Assert.True(ForbiddenWordData.ForbiddenAcrossSurname("천", "민수"));  // 천민
        Assert.True(ForbiddenWordData.ForbiddenAcrossSurname("화", "병준"));  // 화병
        Assert.False(ForbiddenWordData.ForbiddenAcrossSurname("피", "하늘")); // 성 글자 '피'만
        Assert.False(ForbiddenWordData.ForbiddenAcrossSurname("독고", "윤"));  // '독'은 성 안
        Assert.False(ForbiddenWordData.ForbiddenAcrossSurname("", "민수"));
        // 옛 검사(성 + 이름 전체)는 이 셋을 모두 막았다 — 전제 확인
        Assert.True(ForbiddenWordData.ContainsForbiddenWord("피하늘"));
        Assert.True(ForbiddenWordData.ContainsForbiddenWord("독고윤"));
    }

    // ═══════════════════════════════════════════════════════════════
    // 기본 풀 (NamePoolEngine)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("이")]
    [InlineData("윤")]
    [InlineData("김")]
    [InlineData("남궁")]
    public async Task NamePool_PassesCommonGate(string lastName)
    {
        var names = await new NamePoolEngine(_saju).GenerateCandidatesAsync(lastName, Birth, "none", "neutral");
        Assert.NotEmpty(names);
        foreach (var n in names)
        {
            Assert.False(lastName.Contains(n[0]), $"{lastName}{n}: 성과 같은 첫 글자");
            Assert.False(NamingPrinciples.ViolatesInitialDueum(n[0]), $"{n}: 두음 위반");
            Assert.False(ForbiddenWordData.IsGeneratedWordName(n), $"{n}: 생성 전용 낱말");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 쌍둥이 (TwinNameEngine · TwinNameService)
    // ═══════════════════════════════════════════════════════════════

    private TwinNameService TwinService() => new(new TwinNameEngine(_saju),
        new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine()),
        new ExplanationEngine(), NullLogger<TwinNameService>.Instance);

    [Theory]
    [InlineData("김", "none", "neutral", 2)]
    [InlineData("황보", "female", "strong", 3)] // 11/27 런타임 검증 — 여아 세트가 윤철·호철·우철·강태·윤자였다
    [InlineData("윤", "none", "neutral", 2)]
    [InlineData("이", "female", "soft", 2)]
    [InlineData("피", "none", "neutral", 2)]     // 옛 결과 0세트(성 + 이름 전체 금칙어)
    [InlineData("독고", "male", "neutral", 2)]
    public async Task Twin_Sets_PassSameGateAsOtherPaths(string lastName, string gender, string tone, int childCount)
    {
        var r = await TwinService().GenerateTwinNamesAsync(new TwinNameRequestDto
        {
            LastName = lastName, BirthDate = "2025-03-02", Gender = gender, Tone = tone, ChildCount = childCount,
        });
        Assert.NotEmpty(r.NameSets);
        var keys = new HashSet<string>();
        var uses = new Dictionary<string, int>();
        foreach (var set in r.NameSets)
        {
            var names = set.Names.Select(n => n.Name).ToList();
            Assert.Equal(childCount, names.Count);
            Assert.True(keys.Add(string.Join("|", names.OrderBy(n => n, StringComparer.Ordinal))), $"같은 세트 두 번: {string.Join("/", names)}");
            foreach (var n in names)
            {
                uses[n] = uses.GetValueOrDefault(n) + 1;
                Assert.False(lastName.Contains(n[0]), $"{lastName}{n}: 성과 같은 첫 글자");
                Assert.False(NamingPrinciples.ViolatesInitialDueum(n[0]), $"{n}: 두음 위반");
                Assert.DoesNotContain(n, new[] { "우천", "선포", "윤치", "윤취", "윤자", "농우", "근린", "룡효" });
                Assert.NotEqual('자', n[1]);
                if (gender != "none" && OppositeLean(n, gender) is { } lean)
                    Assert.True(lean < 0.70, $"{n}: {gender} 요청에 반대 성별 {lean:P0}");
            }
        }
        Assert.All(uses, kv => Assert.True(kv.Value <= TwinNameService.MaxSetsPerName, $"{kv.Key}: {kv.Value}세트"));
    }

    [Fact]
    public void Twin_DistinctSets_KeepsHigherCoherenceThenThemeOrder()
    {
        var sets = new List<TwinNameSet>
        {
            new() { Theme = "공유톤", Names = new() { "윤지", "윤서" }, CoherenceScore = 79 },
            new() { Theme = "공유글자", Names = new() { "윤서", "윤지" }, CoherenceScore = 79 }, // 같은 세트 — 같은 점수면 공유글자
            new() { Theme = "공유의미", Names = new() { "하린", "하윤" }, CoherenceScore = 70 },
            new() { Theme = "공유글자", Names = new() { "하윤", "하린" }, CoherenceScore = 75 }, // 같은 세트 — 점수 높은 쪽
        };
        var distinct = TwinNameEngine.DistinctSets(sets);
        Assert.Equal(2, distinct.Count);
        Assert.Equal(("공유글자", 79), (distinct[0].Theme, distinct[0].CoherenceScore));
        Assert.Equal(("공유글자", 75), (distinct[1].Theme, distinct[1].CoherenceScore));
    }

    [Fact]
    public void TwinService_PickDiverseSets_UsesEachNameAtMostTwice()
    {
        TwinNameSetDto Set(params string[] names) => new()
        {
            Names = names.Select(n => new TwinCandidateDto { Name = n }).ToList(),
        };
        var ordered = new[]
        {
            Set("우선", "유선"), Set("우선", "우정"), Set("우선", "우주"), // 셋째는 '우선' 세 번째 — 건너뜀
            Set("유선", "우선"),                                         // 첫째와 같은 세트 — 건너뜀
            Set("윤호", "원호"), Set("윤하", "원하"),
        };
        var picked = TwinNameService.PickDiverseSets(ordered, 10);
        Assert.Equal(new[] { "우선/유선", "우선/우정", "윤호/원호", "윤하/원하" },
            picked.Select(s => string.Join("/", s.Names.Select(n => n.Name))).ToArray());
        Assert.Equal(2, TwinNameService.PickDiverseSets(ordered, 2).Count);
    }

    // ═══════════════════════════════════════════════════════════════
    // 순우리말·3글자·창의
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("피")]
    [InlineData("화")]
    [InlineData("독고")]
    public async Task PureKorean_SurnameWithOneSyllableForbiddenWord_StillReturnsNames(string lastName)
    {
        // 옛 검사(성 + 이름 전체 금칙어)는 '피'·'화'·'독'이 성 안에 있어 0개였다
        var cands = await new PureKoreanNameEngine().GenerateCandidatesAsync(lastName, "none", "neutral", 10);
        Assert.Equal(10, cands.Count);
        Assert.All(cands, c => Assert.False(ForbiddenWordData.ContainsForbiddenWord(c.Name), c.Name));
    }

    [Fact]
    public async Task PureKorean_NameStartingWithSurname_IsDropped()
    {
        var kim = await new PureKoreanNameEngine().GenerateCandidatesAsync("김", "none", "neutral", 50);
        var lee = await new PureKoreanNameEngine().GenerateCandidatesAsync("이", "none", "neutral", 50);
        Assert.Contains(kim, c => c.Name == "이슬");       // 전제: 김 씨에는 나오는 이름
        Assert.DoesNotContain(lee, c => c.Name[0] == '이'); // 이 + 이슬 = '이이슬'
    }

    [Fact]
    public async Task ThreeSyllable_Dokgo_NotBlockedByJointInsideSurname()
    {
        // 옛 음운 하드필터는 성 + 이름 전체라 '독고' 안의 ㄱ+ㄱ 에서 걸려 0개였다
        var cands = await new ThreeSyllableEngine().GenerateCandidatesAsync("독고", "none", "neutral", "hanja", 10);
        Assert.NotEmpty(cands);
    }

    [Fact]
    public async Task ThreeSyllable_NameStartingWithSurname_IsDropped()
    {
        // 2026-12-01 한자 절을 다시 쓰며 성 + 이름 꼴(이서연·예나연)이 빠져, 성과 같은 첫 글자는 성 '하' + 하늘X(순우리말 큐레이션·혼합 하늘빈)로 본다 —
        // 하늘빛·하늘결·하늘빈은 성 + 실명 꼴이 아니라 남는 이름이다
        foreach (var type in new[] { "pure-korean", "mixed" })
        {
            var kim = await new ThreeSyllableEngine().GenerateCandidatesAsync("김", "none", "neutral", type, 50);
            var ha = await new ThreeSyllableEngine().GenerateCandidatesAsync("하", "none", "neutral", type, 50);
            Assert.Contains(kim, c => c.Name[0] == '하');      // 전제: 하늘빛·하늘빈 같은 큐레이션이 있다
            Assert.DoesNotContain(ha, c => c.Name[0] == '하');
        }
    }

    [Fact]
    public async Task Creative_NameStartingWithSurname_IsDropped()
    {
        foreach (var ln in new[] { "이", "윤", "서" })
        {
            var cands = await new CreativeNamingEngine().GenerateCandidatesAsync(ln, "none", "neutral", 50);
            Assert.DoesNotContain(cands, c => ln.Contains(c.Name[0]));
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // 필수 글자 (RequiredCharEngine)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task RequiredChar_AnyMode_KeepsBothPositions_NoFiveCap()
    {
        // 옛 캡은 any 모드에서 끝 자리를 5개로 잘랐다(50개 중 45개가 '서X')
        var cands = await new RequiredCharEngine(_saju).GenerateCandidatesAsync("김", "서", "any", Birth, "none", "neutral");
        int first = cands.Count(c => c.Position == "first"), last = cands.Count(c => c.Position == "last");
        Assert.True(last >= 6, $"끝 자리 {last}개");
        Assert.True(first >= 6, $"첫 자리 {first}개");
        Assert.True(first <= 35 && last <= 35, $"한 자리 상한 35: {first}/{last}");
        Assert.True(cands.Count <= 50);
    }

    [Theory]
    [InlineData("김", "서")]
    [InlineData("김", "준")]
    [InlineData("허", "봄")]
    public async Task RequiredChar_ReportedLowQualityNames_AreGone(string lastName, string ch)
    {
        var reported = new[] { "서팽", "서박", "서패", "서묘", "준패", "준묘", "준박", "준팽", "봄패", "봄묘", "봄취" };
        var cands = await new RequiredCharEngine(_saju).GenerateCandidatesAsync(lastName, ch, "any", Birth, "none", "neutral");
        Assert.NotEmpty(cands);
        Assert.DoesNotContain(cands, c => reported.Contains(c.Name));
        Assert.All(cands, c => Assert.Null(NamingPrinciples.CompletedNameRejectReason(
            lastName, c.Name, "none", fixedIndex: c.Position == "first" ? 0 : 1)));
    }

    [Fact]
    public async Task RequiredChar_SameAsSurname_AnyDropsFirstPosition_FirstModeKeepsUserChoice()
    {
        var engine = new RequiredCharEngine(_saju);
        var any = await engine.GenerateCandidatesAsync("이", "이", "any", Birth, "none", "neutral");
        Assert.NotEmpty(any);
        Assert.All(any, c => Assert.Equal("last", c.Position)); // '이이X' 없음
        var first = await engine.GenerateCandidatesAsync("이", "이", "first", Birth, "none", "neutral");
        Assert.NotEmpty(first);                                   // 사용자가 첫 자리로 고른 것 — 남긴다
        Assert.All(first, c => Assert.StartsWith("이", c.Name));
    }

    [Fact]
    public async Task RequiredChar_VulgarWord_NeverGenerated()
    {
        var cands = await new RequiredCharEngine(_saju).GenerateCandidatesAsync("남궁", "지", "last", new DateTime(2022, 1, 10), "female", "soft");
        Assert.DoesNotContain(cands, c => c.Name == "보지");
    }

    [Theory]
    // 2026-11-27 검토 — 끝 자리 모드에서 실명이 아닌 이름의 성별을 끝 음절(= 사용자가 고른 음절) 통계로 보던 것이 결과 전체를 지웠다
    // (김·끝: 봄 + 남아 0 · 烈 + 여아 0 · 자 + 남아 0 · 도 + 여아 1 · 준 + 여아 1 · 호 + 여아 3 · 린 + 남아 3 · 지 + 남아 4, 기점은 모두 50).
    // 이제 실명은 이름 전체 통계, 실명이 아니면 짝 음절(첫 음절) 통계로 본다 — 고른 음절의 두음·'자'·어색함을 보지 않는 것과 같은 원칙.
    // 기대값은 엔진 판정 함수가 아니라 출생 통계 원자료로 따로 센다. 최소 개수는 고친 뒤 실측(봄 남 43 · 烈 여 19 · 자 남 24 · 도 여 11 · 준 여 10 · 호 여 12 · 린 남 33 · 지 남 23 —
    // 같은 검토의 낱말 표 보강 뒤)의 아래. 성별 무관은 모두 27~50
    [InlineData("봄", null, "male", 20)]
    [InlineData("", "烈", "female", 10)]
    [InlineData("자", null, "male", 20)]
    [InlineData("도", null, "female", 8)]
    [InlineData("준", null, "female", 5)]
    [InlineData("호", null, "female", 8)]
    [InlineData("린", null, "male", 20)]
    [InlineData("지", null, "male", 15)] // 2026-12-01 낱말 표 보강(gate 의 한지·용지·선지·조지, required 반박 검토의 천지) 뒤 19 — 옛 실측 23
    public async Task RequiredChar_LastMode_GenderJudgedByPartnerSyllable(string ch, string? hanja, string gender, int min)
    {
        var cands = await new RequiredCharEngine(_saju).GenerateCandidatesAsync("김", ch, "last", Birth, gender, "neutral", hanja);
        Assert.True(cands.Count >= min, $"김·{ch}{hanja}·끝·{gender}: {cands.Count}개");
        foreach (var c in cands)
        {
            double? female = NameGenderData.NameCounts(c.Name) is { } n
                ? (double)n.f / (n.m + n.f)
                : NameGenderData.FemaleRatioForFirstSyllable(c.Name[..1]);
            if (female == null) continue;
            double opposite = gender == "female" ? 1 - female.Value : female.Value;
            Assert.True(opposite < 0.70, $"{c.Name}: {gender} 요청에 반대 성별 {opposite:P0}");
        }
    }

    [Fact]
    public void LeansOppositeGender_FixedLastSyllable_UsesPartnerFirstSyllable()
    {
        // 봄 끝 음절 통계는 여자 쪽 — 옛 판정은 실명이 아닌 'X봄' 을 남아 요청에서 모두 걸렀다. 짝 음절이 남자 쪽이면 남는다
        Assert.True(NameGenderData.HasData);
        var lastBom = NameGenderData.FemaleRatioForLastSyllable("봄");
        Assert.True(lastBom is null || lastBom >= 0.70, $"전제: 봄 끝 음절 여 {lastBom}");
        const string name = "철봄";
        Assert.Null(NameGenderData.NameCounts(name));                                        // 실명 아님
        Assert.True(NameGenderData.FemaleRatioForFirstSyllable("철") < 0.30);                // 철 첫 음절 남자 쪽
        Assert.False(NamingPrinciples.LeansOppositeGender(name, "male", fixedIndex: 1));
        Assert.True(NamingPrinciples.LeansOppositeGender(name, "female", fixedIndex: 1));
        // 고른 음절이 없거나 첫 자리면 옛 판정(GenderLeanLabel — 끝 음절)과 같다
        Assert.Equal(NamingPrinciples.GenderLeanLabel("윤철", "female") != null, NamingPrinciples.LeansOppositeGender("윤철", "female"));
        Assert.Equal(NamingPrinciples.GenderLeanLabel("서봄", "male") != null, NamingPrinciples.LeansOppositeGender("서봄", "male", fixedIndex: 0));
    }

    [Theory]
    [InlineData("烈", "렬", "열")]
    [InlineData("來", "래", "내")]
    [InlineData("樂", "락", "낙")]
    [InlineData("律", "률", "율")]
    [InlineData("民", "민", "민")]
    [InlineData("俊", "준", "준")]
    public void RequiredChar_ReadingFormsOf_BaseAndLead(string hanja, string expectedBase, string expectedLead)
    {
        var forms = RequiredCharEngine.ReadingFormsOf(HanjaData.FindByCharacter(hanja)!);
        Assert.Equal(expectedBase, forms.Base);
        Assert.Equal(expectedLead, forms.Lead);
    }

    [Theory]
    [InlineData("렬", '하', "열")] // 모음 뒤 — 한글 맞춤법 제11항 붙임 1(나열·비율)
    [InlineData("렬", '준', "열")] // ㄴ 받침 뒤 — 준열 291명 · 준렬 28명
    [InlineData("렬", '영', "렬")] // 그 밖의 받침 뒤 — 본음
    [InlineData("렬", '석', "렬")]
    [InlineData("률", '서', "율")] // 서율 13,784명 · 서률 29명
    [InlineData("률", '국', "률")]
    [InlineData("래", '윤', "래")] // 렬·률 밖은 늘 본음 — 윤래(옛 '윤내')
    [InlineData("락", '희', "락")]
    public void RequiredChar_TailAfter_HandCases(string baseReading, char previous, string expected)
        => Assert.Equal(expected, new RequiredCharEngine.RequiredHanjaForms("-", baseReading, new HashSet<string>()).TailAfter(previous));

    [Theory]
    [InlineData("烈")]
    [InlineData("來")]
    [InlineData("樂")]
    [InlineData("李")] // 리/이 — 첫 자리 이, 끝 자리 리
    [InlineData("柳")]
    public async Task RequiredChar_HanjaMode_SpellsReadingByPosition(string hanja)
    {
        var h = HanjaData.FindByCharacter(hanja)!;
        var forms = RequiredCharEngine.ReadingFormsOf(h);
        foreach (var ln in new[] { "김", "이", "허" })
        {
            var cands = await new RequiredCharEngine(_saju).GenerateCandidatesAsync(ln, "", "any", Birth, "none", "neutral", requiredHanja: hanja);
            Assert.NotEmpty(cands);
            foreach (var c in cands)
            {
                Assert.Equal(hanja, c.FixedHanja);
                if (c.Position == "first")
                {
                    Assert.Equal(forms.Lead[0], c.Name[0]);
                    Assert.False(NamingPrinciples.ViolatesInitialDueum(c.Name[0]), $"{c.Name}: 첫 자리 두음");
                }
                else
                {
                    Assert.Equal(forms.TailAfter(c.Name[0])[0], c.Name[1]);
                }
                // 고른 음절은 그 한자의 독음(/evaluate 한자 칸과 같은 판정)
                Assert.True(HanjaInput.ReadsAs(h, c.Name[c.Position == "first" ? 0 : 1]), c.Name);
                Assert.Equal(c.Name[c.Position == "first" ? 0 : 1].ToString(), c.RequiredChar);
            }
        }
    }

    [Theory]
    // 글자 칸 + 항렬자 — 넣은 글자가 대표 본음·두음 짝 밖의 독음이면 그 글자를 두 자리 모두 그대로 쓴다(2026-11-27 검토 — 1차 수정은 대표 본음으로 덮어써
    // '행' + 行 50개가 모두 '항X'·'X항', '경' + 更 이 '갱', '열' + 說 이 '설', '김' + 金 이 '금'이었다. /search 필수 글자 탭은 두 칸을 함께 보낸다)
    [InlineData("行", "행", "항")]
    [InlineData("更", "경", "갱")]
    [InlineData("樂", "요", "낙락")]
    [InlineData("說", "열", "설")]
    [InlineData("金", "김", "금")]
    public async Task RequiredChar_HanjaWithOtherReading_UsesTypedSyllable(string hanja, string ch, string representative)
    {
        var h = HanjaData.FindByCharacter(hanja)!;
        Assert.True(HanjaInput.ReadsAs(h, ch[0]));                     // 전제: 컨트롤러가 받는 입력(400 아님)
        Assert.Contains(h.Reading, representative);                      // 전제: 사전 대표 독음은 다른 소리
        foreach (var ln in new[] { "이", "허" })
        foreach (var pos in new[] { "first", "last", "any" })
        {
            var cands = await new RequiredCharEngine(_saju).GenerateCandidatesAsync(ln, ch, pos, Birth, "none", "neutral", requiredHanja: hanja);
            Assert.NotEmpty(cands);
            foreach (var c in cands)
            {
                int at = c.Position == "first" ? 0 : 1;
                Assert.Equal(ch[0], c.Name[at]);
                Assert.Equal(ch, c.RequiredChar);
                Assert.Equal(hanja, c.FixedHanja);
                Assert.DoesNotContain(c.Name[1 - at], representative);   // 짝 글자도 같은 한자의 다른 독음이 아니다(行行)
            }
        }
    }

    [Fact]
    public async Task RequiredChar_HanjaWithForbiddenReading_SameAsGlyphMode()
    {
        // '악' + 樂 — '악'은 한 글자 금칙어(惡 연상)라 글자만 넣어도 0개다. 기점(5d7dfff)도 넣은 글자를 그대로 써서 0개였다.
        // 1차 수정은 대표 본음으로 덮어써 낙X·X락을 냈다(넣은 소리가 아닌 이름) — 이제 글자 모드와 같다
        var engine = new RequiredCharEngine(_saju);
        foreach (var pos in new[] { "first", "last", "any" })
        {
            var withHanja = await engine.GenerateCandidatesAsync("김", "악", pos, Birth, "none", "neutral", requiredHanja: "樂");
            var glyph = await engine.GenerateCandidatesAsync("김", "악", pos, Birth, "none", "neutral");
            Assert.Equal(glyph.Select(c => c.Name), withHanja.Select(c => c.Name));
            Assert.DoesNotContain(withHanja, c => c.Name.Contains('낙') || c.Name.Contains('락'));
        }
        Assert.True(ForbiddenWordData.ContainsForbiddenWord("악"));
    }

    [Theory]
    // 넣은 글자가 본음·두음 짝이면 한자만 넣은 것과 같다 — 첫 자리 두음 꼴, 끝 자리 본음(렬·률은 모음·ㄴ 받침 뒤 열·율). 烈 + 렬·烈 + 열은 1차 수정 그대로
    [InlineData("烈", "렬")]
    [InlineData("烈", "열")]
    [InlineData("來", "래")]
    [InlineData("來", "내")]
    [InlineData("樂", "락")]
    [InlineData("樂", "낙")]
    [InlineData("李", "리")]
    [InlineData("李", "이")]
    [InlineData("柳", "류")]
    [InlineData("律", "율")]
    public async Task RequiredChar_HanjaWithPairReading_SameAsHanjaOnly(string hanja, string ch)
    {
        var engine = new RequiredCharEngine(_saju);
        foreach (var ln in new[] { "김", "허" })
        foreach (var pos in new[] { "first", "last", "any" })
        {
            var only = await engine.GenerateCandidatesAsync(ln, "", pos, Birth, "none", "neutral", requiredHanja: hanja);
            var typed = await engine.GenerateCandidatesAsync(ln, ch, pos, Birth, "none", "neutral", requiredHanja: hanja);
            Assert.NotEmpty(typed);
            Assert.Equal(only.Select(c => c.Name + c.RequiredChar), typed.Select(c => c.Name + c.RequiredChar));
        }
    }

    [Theory]
    [InlineData("年")]
    [InlineData("撚")]
    [InlineData("碾")]
    [InlineData("秊")]
    public async Task RequiredChar_TypedLeadForm_UsedAtTail_WhenBaseIsForbiddenWord(string hanja)
    {
        // 재검토(2026-11-27): 본음 '년'이 한 글자 금칙어라, 짝 꼴 규칙(끝 자리 본음)대로면 X년 이 모두 걸러져 '연' + 年 끝 자리가 0개였다
        // (글자 '연'만 넣으면 50개, 기점 5d7dfff 도 X연 50개). 넣은 두음 꼴 '연'은 끝 자리에서도 맞는 독음(HanjaInput.ReadsAs — 규칙 별표 1 '주' 1)이라 그 꼴을 쓴다.
        // 기대 개수는 같은 엔진의 글자 모드('연'만)로 따로 센다 — 같은 품질 관문을 지난 X연
        var engine = new RequiredCharEngine(_saju);
        foreach (var ln in new[] { "김", "허" })
        {
            var typed = await engine.GenerateCandidatesAsync(ln, "연", "last", Birth, "none", "neutral", requiredHanja: hanja);
            var glyph = await engine.GenerateCandidatesAsync(ln, "연", "last", Birth, "none", "neutral");
            Assert.NotEmpty(typed);
            Assert.All(typed, c => Assert.EndsWith("연", c.Name, StringComparison.Ordinal));
            Assert.All(typed, c => Assert.Equal(hanja, c.FixedHanja));
            Assert.Equal(glyph.Count, typed.Count);
            Assert.All(typed, c => Assert.Null(NamingPrinciples.CompletedNameRejectReason(ln, c.Name, "none", 1)));
            // 첫 자리는 그대로 두음 꼴(연X)
            var first = await engine.GenerateCandidatesAsync(ln, "연", "first", Birth, "none", "neutral", requiredHanja: hanja);
            Assert.NotEmpty(first);
            Assert.All(first, c => Assert.StartsWith("연", c.Name, StringComparison.Ordinal));
        }

        // 꼴 규칙만 바뀐다: 한자만 넣으면 끝 자리는 지금처럼 본음, 짝 꼴의 본음이 금칙어가 아니면(烈·李) 넣은 두음 꼴도 끝 자리는 본음
        var info = HanjaData.FindByCharacter(hanja)!;
        Assert.Equal("년", RequiredCharEngine.ReadingFormsOf(info, null).TailAfter('서'));
        Assert.Equal("연", RequiredCharEngine.ReadingFormsOf(info, "연").TailAfter('서'));
        Assert.Equal("리", RequiredCharEngine.ReadingFormsOf(HanjaData.FindByCharacter("李")!, "이").TailAfter('서'));
        Assert.Equal("렬", RequiredCharEngine.ReadingFormsOf(HanjaData.FindByCharacter("烈")!, "열").TailAfter('혁'));
    }

    [Fact]
    public async Task RequiredChar_ReadingMismatch_IsKoreanError()
    {
        // /search 의 글자 '준' + 한자 民 — 옛 결과는 '김유준 · 있을 유 + 백성 민'
        var problem = RequiredCharEngine.RequiredReadingProblem("준", "民");
        Assert.NotNull(problem);
        Assert.Contains("民", problem);
        Assert.Contains("민", problem);
        Assert.Null(RequiredCharEngine.RequiredReadingProblem("민", "民"));
        Assert.Null(RequiredCharEngine.RequiredReadingProblem("열", "烈"));
        Assert.Null(RequiredCharEngine.RequiredReadingProblem("렬", "烈"));
        Assert.Null(RequiredCharEngine.RequiredReadingProblem("", "民"));
        Assert.Null(RequiredCharEngine.RequiredReadingProblem("준", null));
        await Assert.ThrowsAsync<ArgumentException>(() => new RequiredCharEngine(_saju)
            .GenerateCandidatesAsync("김", "준", "any", Birth, "none", "neutral", requiredHanja: "民"));
    }

    private static string ErrorOf<T>(ActionResult<T> result)
    {
        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        var value = bad.Value!;
        return (string)value.GetType().GetProperty("error")!.GetValue(value)!;
    }

    [Fact]
    public async Task Controllers_RequiredCharReadingMismatch_Return400()
    {
        // 검증에서 바로 돌려주는 경로라 엔진·서비스·사용 통계는 쓰이지 않는다(null)
        var controller = new RecommendationsController(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, null!, null!, null!, null!, null!, null!, null!, null!, null!);
        var expected = RequiredCharEngine.RequiredReadingProblem("준", "民");
        Assert.Equal(expected, ErrorOf(await controller.GenerateRequiredCharNames(new RequiredCharRequest
        {
            LastName = "김", RequiredChar = "준", RequiredHanja = "民", Position = "any", BirthDate = "2025-03-02",
        })));
        Assert.Equal(expected, ErrorOf(await controller.GenerateSmartRecommendations(new SmartRecommendationRequestDto
        {
            LastName = "김", BirthDate = "2025-03-02", RequiredChar = "준", RequiredHanja = "民",
        })));
    }

    [Theory]
    [InlineData("ko-KR")]
    [InlineData("")] // Invariant
    public async Task RequiredChar_And_KeywordTable_SameUnderCultures(string culture)
    {
        var saved = CultureInfo.CurrentCulture;
        var savedUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            var baseline = (await new RequiredCharEngine(_saju).GenerateCandidatesAsync("김", "", "any", Birth, "Female", "Neutral", requiredHanja: "烈"))
                .Select(c => c.Name).ToList();
            var baseTable = MeaningKeywordHanja.Match(new[] { "바다", "지혜" }, "Female", "Neutral").Select(kv => $"{kv.Key}={kv.Value.Hanja.Character}").OrderBy(s => s, StringComparer.Ordinal).ToList();

            var ci = new CultureInfo(culture);
            CultureInfo.CurrentCulture = ci;
            CultureInfo.CurrentUICulture = ci;
            var names = (await new RequiredCharEngine(_saju).GenerateCandidatesAsync("김", "", "any", Birth, "Female", "Neutral", requiredHanja: "烈"))
                .Select(c => c.Name).ToList();
            var table = MeaningKeywordHanja.Match(new[] { "바다", "지혜" }, "Female", "Neutral").Select(kv => $"{kv.Key}={kv.Value.Hanja.Character}").OrderBy(s => s, StringComparer.Ordinal).ToList();
            Assert.Equal(baseline, names);
            Assert.Equal(baseTable, table);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
            CultureInfo.CurrentUICulture = savedUi;
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // '담고 싶은 의미' 키워드 (결정 A — search-meaning-keyword-ignored)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("바다", "해", "海", "바다")]
    [InlineData("지혜", "지", "智", "슬기")]
    [InlineData("지혜", "혜", "慧", "슬기")]
    [InlineData("하늘", "천", "天", "하늘")]
    [InlineData("맑음", "청", "淸", "맑을")]
    [InlineData("용기", "용", "勇", "날랠")]
    public void KeywordTable_HandCases(string keyword, string syllable, string hanja, string glossWord)
    {
        var table = MeaningKeywordHanja.Match(new[] { keyword }, "none", "neutral");
        Assert.True(table.TryGetValue(syllable, out var m), $"{keyword}: '{syllable}' 없음");
        Assert.Equal(hanja, m!.Hanja.Character);
        Assert.Contains(glossWord, m.Gloss);
    }

    [Theory]
    [InlineData("바다", "바다")]
    [InlineData("지혜", "슬기")]
    [InlineData("하늘", "하늘")]
    [InlineData("사랑", "사랑")]
    public void KeywordTable_GlossShownOnCard_CarriesTheMeaning(string keyword, string word)
    {
        // 카드 뜻 줄(그 음절로 읽는 훈 — GlossForReading)에 키워드 뜻 낱말이 있어야 한다. 다른 독음의 훈으로 맞추면
        // 番 '차례 번'·瑩 '의혹할 형'·旼 '화할 민' 처럼 카드에 엉뚱한 훈이 보였다
        var table = MeaningKeywordHanja.Match(new[] { keyword }, "none", "neutral");
        Assert.NotEmpty(table);
        Assert.All(table.Values, m =>
        {
            Assert.Contains(word, m.Gloss);
            Assert.Equal(m.Gloss, HanjaData.GlossForReading(m.Hanja.Meaning, m.Syllable));
            Assert.True(HanjaSelector.IsUsableNameHanja(m.Hanja) && !HanjaData.IsWeakGivenNameHanja(m.Hanja.Character), m.Hanja.Character);
        });
    }

    [Fact]
    public void KeywordTable_RespectsGenderFilter()
    {
        // 남아 요청에는 Female 글자를 쓰지 않는다(풀과 같은 거르기)
        var table = MeaningKeywordHanja.Match(new[] { "지혜", "바다", "사랑", "하늘", "맑음" }, "male", "neutral");
        Assert.DoesNotContain(table.Values, m => m.Hanja.GenderPref == HanjaData.GenderPreference.Female);
    }

    private RecommendationService NewRecommendationService()
    {
        var pool = new NamePoolEngine(_saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine());
        return new RecommendationService(new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(),
            new ExplanationEngine(), new ParentBasedNamingEngine(pool, new NameReversalEngine(), _saju, _yongshin),
            new DualNameEngine(_saju, _yongshin), NullLogger<RecommendationService>.Instance);
    }

    [Theory]
    [InlineData("이", "바다", "none")]
    [InlineData("김", "지혜", "none")]
    [InlineData("이", "지혜", "female")]
    [InlineData("김", "바다", "female")]
    public async Task Keyword_ReachesTopTen_CardHanja_And_EvaluateLink(string lastName, string keyword, string gender)
    {
        var table = MeaningKeywordHanja.Match(new[] { keyword }, gender, "neutral");
        var keywordChars = table.Values.Select(m => m.Hanja.Character).ToHashSet();

        var res = await NewRecommendationService().CreateRecommendationAsync(new CreateRecommendationRequestDto
        {
            LastName = lastName, BirthDate = "2025-03-02", Gender = gender, Tone = "neutral",
            PreferredMeanings = new List<string> { keyword },
        });
        var top = res.TopCandidates;
        var keywordCards = top.Where(c => c.Hanja != null && c.Hanja.Any(ch => keywordChars.Contains(ch.ToString()))).ToList();
        Assert.True(keywordCards.Count >= RankerEngine.KeywordMinInTop,
            $"{lastName}·{keyword}: 키워드 한자 카드 {keywordCards.Count}개 — {string.Join(" ", top.Select(c => c.Name + c.Hanja))}");

        var evaluate = new RecommendationsController(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, null!, null!, null!, null!, null!, null!, null!,
            new NameEvaluationService(new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine()),
                new ExplanationEngine()),
            new NullUsageTracker());
        foreach (var c in keywordCards)
        {
            // 카드 한자의 키워드 칸 = 키워드 한자, 근거 줄이 종합 줄 바로 다음, '상세 보기' 링크 한자가 실린다
            for (int i = 0; i < c.Name.Length; i++)
                if (table.TryGetValue(c.Name[i].ToString(), out var m)) Assert.Equal(m.Hanja.Character[0], c.Hanja![i]);
            Assert.StartsWith("종합 ", c.Reasons[0]);
            Assert.StartsWith($"담고 싶은 의미 ‘{keyword}’", c.Reasons[1]);
            Assert.NotNull(c.EvaluateHanja);

            // 그 링크로 /evaluate 를 열면 같은 한자·같은 점수(카드 점수 = 상세 점수)
            var ok = Assert.IsType<OkObjectResult>((await evaluate.EvaluateName(new NameEvaluateRequestDto
            {
                Name = c.Name, LastName = lastName, BirthDate = "2025-03-02", Gender = gender, Tone = "neutral", NameHanja = c.EvaluateHanja,
            })).Result);
            var body = Assert.IsType<NameEvaluationResultDto>(ok.Value);
            Assert.Equal(c.FinalScore, body.FinalScore);
            Assert.Equal(c.AestheticScore, body.AestheticScore);
            Assert.Equal(c.HarmonyScore, body.HarmonyScore);
        }
    }

    [Fact]
    public async Task Keyword_Absent_NoLinkHanja_NoKeywordReason()
    {
        var res = await NewRecommendationService().CreateRecommendationAsync(new CreateRecommendationRequestDto
        {
            LastName = "이", BirthDate = "2025-03-02", Gender = "none", Tone = "neutral",
        });
        Assert.All(res.TopCandidates, c =>
        {
            Assert.Null(c.EvaluateHanja);
            Assert.DoesNotContain(c.Reasons, r => r.StartsWith("담고 싶은 의미", StringComparison.Ordinal));
        });
    }

    private sealed class NullUsageTracker : IUsageTracker
    {
        public Task TrackAsync(string eventType, string key) => Task.CompletedTask;
    }

    [Fact]
    public void Ranker_ReserveKeywordSlots_PromotesWithinFloor_KeepsScores()
    {
        Candidate C(string name, int score, string? hanja = null) => new()
        {
            Name = name, FinalScore = score, AestheticScore = score,
            SyllableHanja = hanja == null ? new List<string?> { null, null } : new List<string?> { hanja, null },
        };
        var ranked = Enumerable.Range(0, 10).Select(i => C($"이{i}", 90 - i)).ToList(); // 10위 81
        ranked.Add(C("해선", 80, "海"));
        ranked.Add(C("해준", 72, "海"));
        ranked.Add(C("해진", 70, "海")); // 81 − 10 = 71 아래 — 올리지 않는다
        var result = RankerEngine.ReserveKeywordSlots(ranked, new HashSet<string> { "海" });

        var top = result.Take(10).ToList();
        Assert.Contains(top, c => c.Name == "해선");
        Assert.Contains(top, c => c.Name == "해준");
        Assert.DoesNotContain(top, c => c.Name == "해진");
        Assert.Equal(top.OrderByDescending(c => c.FinalScore).Select(c => c.Name), top.Select(c => c.Name)); // 상위 10 안은 점수순
        Assert.Equal(new[] { 90, 89, 88, 87, 86, 85, 84, 83, 80, 72 }, top.Select(c => c.FinalScore).ToArray()); // 점수는 그대로
        Assert.Equal(13, result.Count);
        // 키워드 한자가 든 후보가 없으면 순서 그대로
        Assert.Equal(ranked.Select(c => c.Name), RankerEngine.ReserveKeywordSlots(ranked, new HashSet<string> { "洋" }).Select(c => c.Name));
    }
}
