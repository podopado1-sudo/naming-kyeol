using System.Text.Json;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 순우리말 사전·추천 품질(2026-12-01 이름 품질 묶음 — 결정표 pure 갈래·G6·G10 ③).
/// 생성 결과 덤프(dump-gen) 심사에서 나온 것: 같은 이름 두 줄 18개(성별 거르기가 묶기보다 먼저 돌아 neutral 줄이 반대 성별 요청에도 남음 — 남아 3위 아름),
/// 출생 통계와 반대인 genderFit(이삭 female — 남 823·여 27, 여아 요청 1위), 낱말·조각 항목(거름·우뚝·널리·너른·나들), /name pk 에서만 빼던
/// 한자어 낱말·한자 이름(소망·예린)이 추천에는 그대로 나옴, 다움을 '다음'으로 푼 뜻.
/// 기대값은 엔진 관문 함수를 쓰지 않고 출생 통계 원자료(data/name-gender-stats.json)·가감 목록 원문·손 표로 따로 센다.
/// 성은 지어낸 입력 격자(흔한 성 + 희귀·복성)다.
/// </summary>
public class PureKoreanDictionaryQualityTests
{
    private static readonly string[] Surnames =
    {
        "김", "이", "박", "최", "정", "강", "조", "윤", "장", "임", "한", "오", "서", "신", "권", "황", "안", "송", "류", "전",
        "홍", "고", "문", "양", "손", "배", "백", "허", "유", "남", "심", "노", "하", "곽", "성", "차", "주", "우", "구", "민",
        "진", "나", "지", "엄", "채", "원", "천", "방", "공", "현", "함", "변", "염", "여", "추", "도", "소", "석", "선", "설",
        "마", "길", "연", "위", "표", "명", "기", "반", "라", "왕", "금", "옥", "육", "인", "맹", "제", "모", "탁", "국", "어",
        "은", "편", "용", "피", "화", "독고", "남궁", "제갈", "황보", "사공", "선우", "서문",
    };

    private static readonly string[] Genders = { "male", "female", "none" };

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

    private static HashSet<string> LoadExcludeFromFile()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "pure-korean-name-overrides.json");
        Assert.True(File.Exists(path), "data/pure-korean-name-overrides.json 이 산출물에 없다");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("exclude").EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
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

    [Theory]
    // 같은 이름 두 줄을 합칠 때 톤 — 두 줄이 갈렸으면 neutral(옛 동작은 어느 한 줄이든 soft·strong 거르기를 지났다)
    [InlineData("이룸", "neutral")]   // strong · neutral
    [InlineData("여울", "neutral")]   // soft · neutral
    [InlineData("새벽솔", "neutral")] // strong · soft
    [InlineData("새벽", "neutral")]   // neutral · soft
    [InlineData("우람", "strong")]    // strong · strong
    [InlineData("아름", "soft")]      // soft · soft
    public void Dictionary_MergedRows_ToneFit(string name, string expected)
    {
        var entry = Assert.Single(PureKoreanNameEngine.DictionaryEntries, e => e.Name == name);
        Assert.Equal(expected, entry.ToneFit);
    }

    [Fact]
    public void Dictionary_RemovedWordLikeEntries_StayRemoved()
    {
        foreach (var name in RemovedNames)
            Assert.False(PureKoreanNameEngine.IsDictionaryName(name), $"{name}: 2026-12-01 에 지운 항목이 다시 들어왔다");
    }

    [Fact]
    public void Dictionary_Meanings_DoNotEndAsVerbOrCutAtCheoreom()
    {
        // 2026-12-08 — 뜻은 이름을 꾸미는 말(관형형·명사구)이다. '…이 되다'·'…을 품다'처럼 동사로 끝나거나 '…처럼'에서 끊긴 문장 15줄(이든·다온·다올·누리·나래·보람 /
        // 우듬지·고을·비온·빛솔·든해·굳솔·힘솔·다은하·솔이슬)을 고쳤다. 화면(순우리말 카드·/smart 순우리말 탭)이 이 문장을 그대로 싣는다
        var bad = PureKoreanNameEngine.DictionaryEntries
            .Where(e => e.Meaning.EndsWith("다", StringComparison.Ordinal) || e.Meaning.EndsWith("처럼", StringComparison.Ordinal))
            .Select(e => $"{e.Name} '{e.Meaning}'")
            .ToList();
        Assert.True(bad.Count == 0, $"동사로 끝나거나 '처럼'에서 끊긴 뜻 {bad.Count}줄: {string.Join(", ", bad)}");
    }

    [Theory]
    // 2026-12-08 — 사전 뜻을 /name 대표 뜻으로 맞춘 18명(먼저 9명 — 옛 뜻: 동사 끝·겹말·말장난·장소 풀이). 한쪽만 바뀌면 같은 이름이 /pure-korean 카드와 /name 에서 다른 뜻이 된다.
    // 기대값은 name-seo.json 원문(엔진을 거치지 않는다)
    [InlineData("이든")]   // 옛 '이로운 사람이 되다'
    [InlineData("으뜸")]   // 옛 '가장 뛰어난 최고'(겹말)
    [InlineData("우리")]   // 옛 '우리 모두를 이끄는'(이름 되풀이)
    [InlineData("열매")]   // 옛 '결실의 열매'(겹말)
    [InlineData("나루")]   // 옛 '사람들이 건너는 곳'(장소 풀이)
    [InlineData("다올")]   // 옛 '다 이루어지다'
    [InlineData("누리")]   // 옛 '온 세상을 품다'
    [InlineData("나래")]   // 옛 '날개처럼 자유롭게 펼치다'
    [InlineData("보람")]   // 옛 '삶의 보람을 느끼다'
    // 2026-12-08 사용자 결정 11-2 — 한 /smart 응답 안에서 순우리말 탭과 다른 탭(대표 뜻)의 문장이 갈리던 4명. 나머지 다른 이름들은 다음에 정할 목록이다
    [InlineData("우람")]   // 옛 '우람하고 당당한'(이름 되풀이)
    [InlineData("오름")]   // 옛 '높이 오르는'
    [InlineData("이랑")]   // 옛 '밭이랑처럼 성실하게 일구는'
    [InlineData("하솔")]   // 옛 '하늘과 소나무의 조화'
    // 2026-12-11 — 쌍둥이 카드가 순우리말 이름의 이유 줄에 /name 뜻을 쓰면서(결정 8-2) 한 /smart 응답 안에서 순우리말 탭과 갈리던 다섯
    [InlineData("여름")]   // 옛 '여름처럼 활기찬'(이름 되풀이)
    [InlineData("노을")]   // 옛 '저녁 하늘의 고운 빛'
    [InlineData("나린")]   // 옛 '하늘이 내린 선물'
    [InlineData("아리")]   // 옛 '아름답고 고운'
    [InlineData("이삭")]   // 옛 '이삭처럼 풍요로운' — 쌍둥이 옵션을 켠 /smart 에서 쌍둥이 카드와 순우리말 탭이 갈렸다(넷 가운데 가장 자주)
    public void Dictionary_Meaning_SameAsNameSeoMean_2026_12_08(string name)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        Assert.True(doc.RootElement.GetProperty("names").TryGetProperty(name, out var rec), $"{name}: name-seo.json 에 없다");
        var seoMean = rec.TryGetProperty("mean", out var m) ? m.GetString() : null;
        Assert.False(string.IsNullOrEmpty(seoMean), $"{name}: name-seo mean 이 비었다");
        var entry = Assert.Single(PureKoreanNameEngine.DictionaryEntries, e => e.Name == name);
        Assert.Equal(seoMean, entry.Meaning);
    }

    private static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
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

    // ═══════════════════════════════════════════════════════════════
    // 런타임 제외 — /name pk 와 같은 exclude
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void RuntimeExclude_IsOverridesFileExclude_AndStaysInDictionary()
    {
        var fromFile = LoadExcludeFromFile();
        Assert.Equal(14, fromFile.Count);
        Assert.True(fromFile.SetEquals(PureKoreanNameEngine.RuntimeExcludedNames),
            $"엔진 제외 목록 ≠ 파일 exclude: {string.Join(" ", PureKoreanNameEngine.RuntimeExcludedNames.OrderBy(n => n, StringComparer.Ordinal))}");
        // 사전에서 지우지 않는다 — /name pk 판정(사전 − exclude)의 출발점
        foreach (var name in fromFile)
            Assert.True(PureKoreanNameEngine.IsDictionaryName(name), $"{name}: exclude 인데 사전에 없다");
    }

    // ═══════════════════════════════════════════════════════════════
    // 추천 출력 — 성 격자 × 성별 × 톤
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public async Task Output_Grid_PassesDictionaryGates()
    {
        var engine = new PureKoreanNameEngine();
        var stats = LoadBirthStats();
        var exclude = LoadExcludeFromFile();
        var removed = RemovedNames.ToHashSet(StringComparer.Ordinal);
        // 손 표 — 생성 전용 낱말 표·부정 동음 이름(원형). 지금 사전과 겹치는 이름은 없어 회귀 방지용
        var wordTables = ForbiddenWordData.GeneratedEverydayNouns
            .Concat(ForbiddenWordData.GeneratedNegativeOrKinshipWords)
            .Concat(ForbiddenWordData.NegativeHomophoneNames)
            .ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        int calls = 0;

        foreach (var lastName in Surnames)
        foreach (var gender in Genders)
        foreach (var tone in new[] { "neutral", "soft", "strong" })
        {
            var cands = await engine.GenerateCandidatesAsync(lastName, gender, tone, 50);
            calls++;
            var dupNames = cands.GroupBy(c => c.Name).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (dupNames.Count > 0) problems.Add($"{lastName}/{gender}/{tone}: 같은 이름 두 번 {string.Join(" ", dupNames)}");
            foreach (var c in cands)
            {
                string at = $"{lastName}+{c.Name}({gender}/{tone})";
                if (exclude.Contains(c.Name)) problems.Add($"{at}: 런타임 제외 이름");
                if (removed.Contains(c.Name)) problems.Add($"{at}: 지운 항목");
                if (wordTables.Contains(c.Name)) problems.Add($"{at}: 낱말 표·부정 동음");
                // 첫 음절 두음 꼴(료리 → 요리)도 같은 표에 걸리면 안 된다
                var dueum = NamingPrinciples.ApplyInitialDueum(c.Name[0]) + c.Name[1..];
                if (dueum != c.Name && wordTables.Contains(dueum)) problems.Add($"{at}: 두음 꼴 {dueum} 이 낱말 표·부정 동음");
                if (gender == "male" && c.GenderFit == "female") problems.Add($"{at}: 사전 female");
                if (gender == "female" && c.GenderFit == "male") problems.Add($"{at}: 사전 male");
                // 실명(20명 이상) 2음절은 요청 성별과 반대로 70% 이상 기울면 안 된다(사전 neutral 이어도 — 구름·우리 남아)
                if (gender != "none" && c.Name.Length == 2 && FemaleRatio(stats, c.Name) is { } fr)
                {
                    double opposite = gender == "male" ? fr : 1 - fr;
                    if (opposite >= 0.7) problems.Add($"{at}: 반대 성별 {opposite:P0}");
                }
            }
        }

        Assert.Equal(Surnames.Length * 9, calls);
        Assert.True(problems.Count == 0, $"{problems.Count}건: {string.Join(" | ", problems.Take(30))}");
    }

    [Fact]
    public async Task Output_Grid_TabOf30_StaysFull()
    {
        // 화면 최대 30개 — 지우기·런타임 제외·성별 관문 뒤에도 모든 성·성별·톤에서 30개.
        // 엔진은 관문을 톤보다 먼저 건다(톤으로 좁힌 목록이 개수를 채우는지를 관문 뒤 이름으로 센다). 지금 사전에서는 순서를 되돌려도(톤 → 관문)
        // 이 격자가 30·50개 모두 그대로 채워져 순서 자체는 이 테스트가 붙잡지 못한다(2026-12-01 확인) — 톤 풀이 줄면 여기서 먼저 드러난다
        var engine = new PureKoreanNameEngine();
        var short_ = new List<string>();
        foreach (var lastName in Surnames)
        foreach (var gender in Genders)
        foreach (var tone in new[] { "neutral", "soft", "strong" })
        {
            var cands = await engine.GenerateCandidatesAsync(lastName, gender, tone, 30);
            if (cands.Count != 30) short_.Add($"{lastName}/{gender}/{tone}: {cands.Count}");
        }
        Assert.True(short_.Count == 0, string.Join(", ", short_));
    }

    [Theory]
    // 공용 관문을 직접 — 지금 사전과 낱말 표가 겹치는 이름이 0 이라 추천 출력으로는 낱말·부정 동음·두음 줄을 붙잡을 수 없다.
    // 이름은 지어낸 입력(사전 밖이어도 된다), 기대 사유는 손 표(ForbiddenWordData 표 원문에서 고름)
    [InlineData("한", "예수", "none", "negative-homophone")]   // NegativeHomophoneNames 원형
    [InlineData("한", "요리", "none", "word-name")]            // GeneratedEverydayNouns 원형
    [InlineData("한", "이모", "none", "word-name")]            // GeneratedNegativeOrKinshipWords 원형
    [InlineData("한", "례수", "none", "word-name")]            // 두음 꼴 예수(부정 동음)
    [InlineData("한", "료리", "none", "word-name")]            // 두음 꼴 요리
    [InlineData("한", "니모", "none", "word-name")]            // 두음 꼴 이모
    [InlineData("한", "이삭", "female", "opposite-gender")]    // 출생 남 823·여 27
    [InlineData("한", "구름", "male", "opposite-gender")]      // 사전 neutral · 여 71%
    [InlineData("한", "이삭", "male", null)]
    [InlineData("한", "구름", "female", null)]
    [InlineData("한", "봄솔", "male", null)]                   // 출생 통계 없는 조어 — 사전 성별만 본다
    [InlineData("이", "이슬", "female", "child-surname")]      // 성과 같은 첫 글자(SurnameRejectReason)
    public void RejectReason_HandCases(string lastName, string name, string gender, string? expected)
    {
        Assert.Equal(expected, PureKoreanNameEngine.RejectReason(lastName, name, gender));
    }

    [Theory]
    // 결정표 G6 check — 이삭 여아 0 · 이슬/아름 남아 0, 사전 neutral 실명이라도 한쪽으로 70% 이상 기울면 반대 성별 요청에서 빠진다
    [InlineData("female", "이삭")]
    [InlineData("male", "이슬")]
    [InlineData("male", "아름")]
    [InlineData("male", "구름")]  // neutral · 여 71%
    [InlineData("male", "우리")]  // neutral · 여 71%
    [InlineData("female", "한결")]
    public async Task Output_OppositeGenderRealName_NeverShown(string gender, string name)
    {
        var engine = new PureKoreanNameEngine();
        foreach (var lastName in Surnames)
        {
            var cands = await engine.GenerateCandidatesAsync(lastName, gender, "neutral", 50);
            Assert.DoesNotContain(cands, c => c.Name == name);
        }
    }

    [Theory]
    // 같은 이름이 반대 성별에서 빠졌을 뿐 사라지지 않았는지 — 전제(성 격자 어딘가의 50개 안)
    [InlineData("male", "이삭")]
    [InlineData("female", "아름")]
    [InlineData("female", "구름")]
    [InlineData("none", "이삭")]
    [InlineData("female", "우리")] // 옛 사례는 무관 요청 — 2026-12-11 같은 첫 음절 2개까지 먼저라 이 성 격자의 무관 50개에서는 우람·우듬지 뒤로 간다(거른 것이 아니라 순서)
    public async Task Output_SameName_StillShownForMatchingGender(string gender, string name)
    {
        var engine = new PureKoreanNameEngine();
        bool seen = false;
        foreach (var lastName in Surnames)
            seen |= (await engine.GenerateCandidatesAsync(lastName, gender, "neutral", 50)).Any(c => c.Name == name);
        Assert.True(seen, $"{name}: {gender} 요청 어디에도 나오지 않는다");
    }

    [Theory]
    [InlineData("소망")]
    [InlineData("예린")]
    [InlineData("하린")]
    [InlineData("미래")]
    public async Task Output_RuntimeExcludedName_NeverShown(string name)
    {
        var engine = new PureKoreanNameEngine();
        foreach (var lastName in Surnames)
        foreach (var gender in Genders)
        {
            var cands = await engine.GenerateCandidatesAsync(lastName, gender, "neutral", 50);
            Assert.DoesNotContain(cands, c => c.Name == name);
        }
    }
}
