using System.Runtime.CompilerServices;
using System.Text.Json;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-09 결정 1 안 A — 필수 글자 결과 순서의 '실명'은 요청 성별 출생 10명 이상(무관은 남녀 합 10명 이상 그대로).
/// 남녀 합으로 보면 여아 요청 1~3위에 주철(남 17·여 0)·선철(남 16)·해철(남 19), 여아 '수' 끝 선수(남 16·여 0)가 지수(여 7,857) 위,
/// 남아 '자' 끝 1위가 유자(여 15·남 0)였다. 기대값은 출생 통계 원자료(data/name-gender-stats.json 의 m·f)를 테스트 안에서 따로 읽어 센다.
/// 거르지 않고 순서만 바꾸므로 호출별 개수·빈 결과가 기점과 같다(dump-gen 기점 대조 — 10,014호출). 다만 상한(50개, any 는 자리마다 35개) 때문에
/// 50개를 채운 3,706호출 가운데 540호출(any 516·first 12·last 12)은 상한 안에 드는 이름이 바뀐다. 테스트는 순서 성질을 본다.
/// </summary>
public class RequiredCharGenderReal1209Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);
    private static readonly string[] Genders = { "none", "male", "female" };
    private readonly SajuCalculationService _saju = new();

    public RequiredCharGenderReal1209Tests()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    private static readonly Lazy<Dictionary<string, (long m, long f)>> Raw = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "name-gender-stats.json")));
        var d = new Dictionary<string, (long m, long f)>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.GetProperty("names").EnumerateObject())
            d[p.Name] = (p.Value.GetProperty("m").GetInt64(), p.Value.GetProperty("f").GetInt64());
        return d;
    });

    /// <summary>원자료로 센 요청 성별 실명 — 남아 m ≥ 10, 여아 f ≥ 10, 무관 m + f ≥ 10</summary>
    private static bool RawReal(string name, string gender)
    {
        if (!Raw.Value.TryGetValue(name, out var c)) return false;
        return gender switch
        {
            "male" => c.m >= 10,
            "female" => c.f >= 10,
            _ => c.m + c.f >= 10,
        };
    }

    private static string RepoRoot([CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }

    private async Task<List<string>> Names(string ln, string ch, string pos, string g)
        => (await new RequiredCharEngine(_saju).GenerateCandidatesAsync(ln, ch, pos, Birth, g, "neutral")).Select(c => c.Name).ToList();

    [Fact]
    public async Task HandCase_Cheol_Last_Female_MaleOnlyNamesNotTop3()
    {
        // 전제(원자료): 세 이름 모두 남자 이름이고 남녀 합 10명 이상이다 — 옛 순서가 앞으로 올리던 까닭
        foreach (var n in new[] { "주철", "선철", "해철" })
        {
            Assert.True(RawReal(n, "none") && RawReal(n, "male") && !RawReal(n, "female"), n);
        }
        // '-철' 끝 여자 실명(여 10명 이상)은 원자료에 하나도 없다 — 그래서 여아 목록은 모두 '실명 아닌' 묶음이고 점수순이다.
        // 세 이름은 실명 열쇠로 1~3위에 오르지 않고 제 점수 자리로 간다(2026-12-09 덤프: 하철·아철·주철·선철 … — 주철은 점수로 3위).
        // 결정 1 안 A 는 순서 열쇠만 바꾸고 따로 내리지 않는다(내리기는 고르지 않은 안 B 쪽).
        Assert.DoesNotContain(Raw.Value, kv => kv.Key.EndsWith('철') && kv.Value.f >= 10);
        var names = await Names("김", "철", "last", "female");
        Assert.True(names.Count >= 3, string.Join(",", names));
        Assert.DoesNotContain(names[0], new[] { "주철", "선철", "해철" });
        Assert.True(names.Take(3).Count(n => n is "주철" or "선철" or "해철") <= 1, string.Join(",", names.Take(3)));
    }

    [Fact]
    public async Task HandCase_Su_Last_Female_JisuAboveSeonsu()
    {
        Assert.True(RawReal("지수", "female") && !RawReal("선수", "female") && RawReal("선수", "none"));
        var names = await Names("김", "수", "last", "female");
        int jisu = names.IndexOf("지수");
        Assert.True(jisu >= 0, string.Join(",", names));
        int seonsu = names.IndexOf("선수");
        Assert.True(seonsu < 0 || jisu < seonsu, $"지수 {jisu} · 선수 {seonsu}");
    }

    [Fact]
    public async Task HandCase_Ja_Last_Male_YujaNotFirst()
    {
        Assert.True(!RawReal("유자", "male") && RawReal("유자", "none"));
        var names = await Names("김", "자", "last", "male");
        Assert.NotEmpty(names);
        Assert.NotEqual("유자", names[0]);
    }

    [Fact]
    public async Task Grid_RequestGenderRealNames_ComeFirst()
    {
        // 목록 앞쪽이 요청 성별 실명, 처음 실명 아닌 이름이 나온 뒤로는 요청 성별 실명이 없다(성별 무관 요청은 남녀 합 — 옛 규칙 그대로)
        var engine = new RequiredCharEngine(_saju);
        int lists = 0, mixed = 0, oppositeAfter = 0;
        foreach (var ln in new[] { "김", "허", "남궁" })
        foreach (var ch in new[] { "철", "수", "자", "령", "산", "두", "서", "준", "윤", "희", "아", "민" })
        foreach (var pos in new[] { "first", "last", "any" })
        foreach (var g in Genders)
        {
            var names = (await engine.GenerateCandidatesAsync(ln, ch, pos, Birth, g, "neutral")).Select(c => c.Name).ToList();
            if (names.Count == 0) continue;
            lists++;
            int firstNonReal = names.FindIndex(n => !RawReal(n, g));
            if (firstNonReal < 0) continue;
            if (firstNonReal > 0) mixed++;
            Assert.All(names.Skip(firstNonReal), n => Assert.False(RawReal(n, g), $"{ln}·{ch}·{pos}·{g}: 실명 {n} 이 실명 아닌 {names[firstNonReal]} 뒤"));
            // 반대 성별에서만 실명인 이름은 실명 아닌 묶음에 섞인다(옛 순서는 이들을 앞에 두었다)
            if (g != "none") oppositeAfter += names.Skip(firstNonReal).Count(n => RawReal(n, "none"));
        }
        Assert.True(lists > 300 && mixed > 50, $"목록 {lists} · 섞인 목록 {mixed}");
        Assert.True(oppositeAfter > 0, "반대 성별 실명이 뒤 묶음으로 간 경우가 격자에 하나도 없다");
    }

    [Theory]
    [InlineData("주철", "male", true)]
    [InlineData("주철", "female", false)]
    [InlineData("주철", "none", true)]
    [InlineData("유자", "male", false)]
    [InlineData("유자", "female", true)]
    [InlineData("자령", "male", false)]  // 남 2·여 14
    [InlineData("자령", "Female", true)] // 대문자 성별도 같은 판정(엔진이 소문자로 맞춘다)
    [InlineData("유령", "none", false)]  // 출생 통계에 없음
    public void IsRealNameForGender_MatchesRawCounts(string name, string gender, bool expected)
    {
        Assert.Equal(expected, RawReal(name, gender.ToLowerInvariant()));
        Assert.Equal(expected, RequiredCharEngine.IsRealNameForGender(name, gender));
    }

    [Fact]
    public void OtherRealNameUses_StayTotalBased()
    {
        // 순서 열쇠만 바꿨다 — 공용 실명 판정(IsRealName — 남녀 합)은 그대로다(성별 관문·화·병 면제가 쓰는 쪽과 같은 기준)
        Assert.True(RequiredCharEngine.IsRealName("주철"));
        Assert.True(RequiredCharEngine.IsRealName("유자"));
        Assert.Equal(10, RequiredCharEngine.RealNameMinBirths);
    }
}
