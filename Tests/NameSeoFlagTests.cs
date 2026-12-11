using System.Text.Json;
using System.Text.RegularExpressions;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// /name 정적 데이터의 이름 갈래 플래그(pk·fx)와 외래 이름 어원 뜻의 근거 자료 회귀 테스트 — 2026-10-22 S7(ND-3).
/// pk = PureKoreanNameEngine 내장 사전 − exclude + include(data/pure-korean-name-overrides.json — 사람 검토 가감 목록),
/// fx = 한자 조합이 없고 data/foreign-given-names.json(사람 검토 목록)에 실린 이름
/// (`dotnet run -- dump-name-flags` → build_name_seo_data.py). 예전에는 하엘·요셉·케빈 같은 외래 이름에 한자 뜻처럼 지어 붙인
/// 대표 뜻('차처럼 향기롭고'·'세상을 환히 밝히는')이 실려 있었고, '엘' 같은 음절이 '(순우리말)'로 표시됐다.
/// </summary>
public class NameSeoFlagTests
{
    // 외래 이름 어원 뜻 문장 — '히브리어로 신이 더하신다는', '고대 노르드어로 …', '히브리어 야곱에서 이어진'
    private static readonly Regex EtymologyMean = new(@"^(?:고대 )?[가-힣]+어(?:로 | [가-힣]+에서 이어진$)");

    private static (Dictionary<string, string> names, HashSet<string> kinds) LoadForeignList()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "foreign-given-names.json");
        Assert.True(File.Exists(path), "data/foreign-given-names.json 이 산출물에 없다");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var kinds = doc.RootElement.GetProperty("meta").GetProperty("kinds").EnumerateObject().Select(p => p.Name).ToHashSet();
        var names = doc.RootElement.GetProperty("names").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString() ?? "");
        return (names, kinds);
    }

    [Theory]
    [InlineData("하늘", true)]
    [InlineData("한결", true)]
    [InlineData("다솜", true)]
    [InlineData("민준", false)]
    [InlineData("하엘", false)]
    [InlineData("요셉", false)]
    public void PureKoreanDictionary_Membership(string name, bool expected)
    {
        Assert.Equal(expected, PureKoreanNameEngine.IsDictionaryName(name));
    }

    private static (HashSet<string> include, HashSet<string> exclude) LoadPkOverrides()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "pure-korean-name-overrides.json");
        Assert.True(File.Exists(path), "data/pure-korean-name-overrides.json 이 산출물에 없다");
        return PureKoreanNameEngine.LoadSeoOverrides(File.ReadAllText(path));
    }

    [Theory]
    // ND-3 계획 예시 한별(翰潎 → 漢莂 '모종 낼 별')은 사전에 없지만 고유어 합성 이름이라 pk
    [InlineData("한별", true)]
    [InlineData("은별", true)]
    [InlineData("하늘", true)]
    [InlineData("구름", true)]
    // 사전에 있지만 한자 이름으로 흔한 이름·한자어 낱말 — pk 면 '한자가 꼭 필요하지는 않습니다'·참고 조합이 틀린 말이 된다(S7 검증 S7V-3)
    [InlineData("예린", false)]
    [InlineData("하린", false)]
    [InlineData("예나", false)]
    [InlineData("한나", false)]
    [InlineData("보미", false)]
    [InlineData("소망", false)]
    [InlineData("미래", false)]
    [InlineData("다정", false)]
    [InlineData("민준", false)]
    [InlineData("하엘", false)]
    public void PureKoreanSeoFlag(string name, bool expected)
    {
        var (include, exclude) = LoadPkOverrides();
        Assert.Equal(expected, PureKoreanNameEngine.IsPureKoreanSeoName(name, include, exclude));
    }

    [Fact]
    public void PkOverrides_WellFormed()
    {
        // exclude 는 사전에 있는 이름만, include 는 사전·외래 목록에 없는 이름만(겹치면 목록이 낡은 것), 둘은 겹치지 않는다
        var (include, exclude) = LoadPkOverrides();
        var (foreign, _) = LoadForeignList();
        Assert.Empty(include.Intersect(exclude));
        foreach (var name in exclude)
            Assert.True(PureKoreanNameEngine.IsDictionaryName(name), $"{name}: exclude 인데 사전에 없다");
        foreach (var name in include)
        {
            Assert.Matches("^[가-힣]{2,3}$", name);
            Assert.False(PureKoreanNameEngine.IsDictionaryName(name), $"{name}: include 인데 이미 사전에 있다");
            Assert.False(foreign.ContainsKey(name), $"{name}: include 인데 외래 목록에 있다");
        }
    }

    [Fact]
    public void ForeignList_WellFormed_AndDisjointFromPureKoreanDictionary()
    {
        var (names, kinds) = LoadForeignList();
        var (include, _) = LoadPkOverrides();
        Assert.True(names.Count >= 100, $"외래 목록이 비정상적으로 작다: {names.Count}");
        foreach (var (name, kind) in names)
        {
            Assert.Matches("^[가-힣]{2,3}$", name);
            Assert.Contains(kind, kinds);
            Assert.False(PureKoreanNameEngine.IsDictionaryName(name), $"{name}: 순우리말 사전과 외래 목록에 함께 있으면 pk 가 이긴다 — 목록에서 뺄 것");
            Assert.False(include.Contains(name), $"{name}: pk include 와 외래 목록에 함께 있다");
        }
    }

    [Fact]
    public void ForeignList_TwoSyllableNames_HaveNoHanjaCombos()
    {
        // fx 는 '조합 없는 외래 이름' — 조합이 생기면(새 독음 한자 추가 등) 덤프가 fx 를 빼므로 목록도 다시 볼 것
        HanjaData.LoadExternalData();
        var (names, _) = LoadForeignList();
        foreach (var name in names.Keys.Where(n => n.Length == 2 && n[0] != n[1]))
            foreach (var gender in new[] { "male", "female", "none" })
                Assert.True(HanjaSelector.SelectCombos(name, gender, 4).Count == 0, $"{name}({gender}): 한자 조합이 있다");
    }

    [Fact]
    public void EtymologyMeanings_OnlyOnForeignListedNames()
    {
        var (names, _) = LoadForeignList();
        var path = Path.Combine(AppContext.BaseDirectory, "data", "creative-name-meanings.json");
        var meanings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
        var etymology = meanings.Where(kv => EtymologyMean.IsMatch(kv.Value)).Select(kv => kv.Key).ToList();
        Assert.True(etymology.Count >= 50, $"어원 뜻 문장 수가 비정상적으로 적다: {etymology.Count}");
        var stray = etymology.Where(n => !names.ContainsKey(n)).ToList();
        Assert.True(stray.Count == 0, $"어원 뜻인데 외래 목록에 없는 이름: {string.Join(" ", stray)}");
    }

    [Theory]
    // 예전 대표 뜻이 한자 풀이처럼 지어 붙인 것이던 조합 없는 외래 이름 — 어원 문장이거나 비어 있어야 한다
    [InlineData("요셉")]
    [InlineData("다윗")]
    [InlineData("케빈")]
    [InlineData("요엘")]
    [InlineData("노엘")]
    [InlineData("하엘")]
    [InlineData("다엘")]
    [InlineData("시엘")]
    [InlineData("이엘")]
    [InlineData("엘리")]
    [InlineData("엘라")]
    [InlineData("레아")]
    public void ForeignNames_MeaningIsEtymologyOrEmpty(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "creative-name-meanings.json");
        var meanings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
        if (meanings.TryGetValue(name, out var mean) && !string.IsNullOrWhiteSpace(mean))
            Assert.Matches(EtymologyMean, mean);
    }

    /// <summary>
    /// 2026-12-01 이름 품질 묶음 계약 — 창의 탭 런타임 뜻(data/creative-name-meanings.json, CreativeMeaningData)은 /name 빌드 확정 뜻(name-seo.json mean)과 같다.
    /// build_name_seo_data.py 의 모순 자동 교체는 name-seo 만 바꾸므로, 재생성 뒤 갈라지면 이 테스트가 잡는다(빌드 뜻을 json 에 되써 맞춘다 — CLAUDE.md 'creative-name-meanings').
    /// 일부러 다르게 둔 이름은 <see cref="CreativeMeaningDivergenceAllowed"/> 에 까닭과 함께 적는다(지금 0명).
    /// </summary>
    [Fact]
    public void CreativeMeanings_SameAsNameSeoMean()
    {
        var creative = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "creative-name-meanings.json")))!;
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        var names = doc.RootElement.GetProperty("names");
        var diverged = new List<string>();
        int compared = 0;
        foreach (var (name, mean) in creative)
        {
            if (!names.TryGetProperty(name, out var rec)) continue;
            compared++;
            var seoMean = rec.TryGetProperty("mean", out var m) ? m.GetString() ?? "" : "";
            if (!string.Equals(seoMean, mean ?? "", StringComparison.Ordinal) && !CreativeMeaningDivergenceAllowed.Contains(name))
                diverged.Add($"{name}: json '{mean}' / name-seo '{seoMean}'");
        }
        Assert.True(compared >= 3000, $"대조한 이름 수가 비정상적으로 적다: {compared}");
        Assert.True(diverged.Count == 0, $"창의 뜻과 /name 뜻이 다른 이름 {diverged.Count}명:\n" + string.Join("\n", diverged.Take(20)));
    }

    /// <summary>창의 뜻을 /name 뜻과 일부러 다르게 둔 이름(까닭을 주석으로). 지금 없음.</summary>
    private static readonly HashSet<string> CreativeMeaningDivergenceAllowed = new(StringComparer.Ordinal);

    // ── 2026-12-08 사용자 결정 11-3('추천대로'): 상위 10에 보이는 창의 이름 25명의 과장('세상을 다스리는·이끄는·이기는'·'하늘 아래 으뜸'·'영웅'·'승리하는'·'기림 받는')을
    // /name 1순위 조합의 훈을 살린 담백한 문장으로 고쳤다. 둘째·셋째 칸은 그 문장을 쓸 때의 1순위 조합(손으로 적음), 넷째 칸은 고치기 전 문장. ──
    private static readonly string[] ExaggerationWords1208 =
        ["세상", "하늘 아래", "으뜸", "영웅", "승리", "기림 받", "이치"]; // '이치'는 理(다스릴 리)의 훈이 아니다

    [Theory]
    [InlineData("예석", 0x8B7D, 0x77F3, "기림 받는 단단한 바위 같은")] // 譽石
    [InlineData("이람", 0x7406, 0x5D50, "세상을 다스리는 따뜻한 기운")] // 理嵐
    [InlineData("우승", 0x4F51, 0x52DD, "세상을 이기는 넉넉한 기상")] // 佑勝
    [InlineData("이정", 0x7406, 0x6B63, "맑고 올바르게 세상을 다스리는")] // 理正
    [InlineData("이주", 0x7406, 0x73E0, "빛나는 지혜로 세상을 다스리는")] // 理珠
    [InlineData("예람", 0x8B7D, 0x5D50, "기림 받는 맑은 산 기운 같은")] // 譽嵐
    [InlineData("영주", 0x745B, 0x73E0, "빛나는 영광으로 세상을 이끄는")] // 瑛珠
    [InlineData("율호", 0x5F8B, 0x8C6A, "바르고 씩씩하게 세상을 이끄는")] // 律豪
    [InlineData("원호", 0x5143, 0x8C6A, "세상을 이끄는 으뜸가는 호걸")] // 元豪
    [InlineData("원우", 0x5143, 0x4F51, "하늘 아래 으뜸가는 빛나는 존재")] // 元佑
    [InlineData("리율", 0x674E, 0x5F8B, "세상을 고르게 다스리는 밝은 기운")] // 李律
    [InlineData("호승", 0x8C6A, 0x4E1E, "씩씩하고 당당하게 승리하는")] // 豪丞
    [InlineData("이래", 0x674E, 0x4F86, "세상을 밝게 다스릴 미래")] // 李來
    [InlineData("희승", 0x66E6, 0x52DD, "빛나고 힘차게 승리하는")] // 曦勝
    [InlineData("호찬", 0x8C6A, 0x71E6, "빛나는 기상의 호탕한 영웅")] // 豪燦
    [InlineData("하승", 0x590F, 0x52DD, "드높이 승리하는 기상")] // 夏勝
    [InlineData("리환", 0x674E, 0x6B61, "세상을 두루 아우르며 다스리는")] // 李歡
    [InlineData("율리", 0x5F8B, 0x674E, "올바른 이치로 세상을 다스리는")] // 律李
    [InlineData("주율", 0x67F1, 0x5F8B, "올바른 도리로 세상을 이끄는")] // 柱律
    [InlineData("범주", 0x6C4E, 0x67F1, "넓고 크게 세상을 이끄는")] // 汎柱
    [InlineData("리현", 0x674E, 0x70AB, "밝고 지혜롭게 세상을 이끄는")] // 李炫
    [InlineData("호원", 0x8C6A, 0x5143, "크고 빛나는 으뜸 영웅")] // 豪元
    [InlineData("보승", 0x4FDD, 0x52DD, "귀하고 빛나는 승리의 기운")] // 保勝
    [InlineData("이나", 0x674E, 0x7F85, "세상을 고르게 다스리는")] // 李羅
    [InlineData("세훈", 0x52E2, 0x8A13, "넓은 세상을 이끄는 큰 기운")] // 勢訓
    public void CreativeMeanings_Decision11_3_NoExaggeration(string name, int first, int second, string oldMeaning)
    {
        using var creativeDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "creative-name-meanings.json")));
        using var seoDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        var rec = seoDoc.RootElement.GetProperty("names").GetProperty(name);
        var top = rec.GetProperty("combos")[0];
        Assert.Equal((char.ConvertFromUtf32(first), char.ConvertFromUtf32(second)), (top[0].GetString(), top[1].GetString()));
        foreach (var (where, text) in new[]
                 {
                     ("creative-name-meanings", creativeDoc.RootElement.GetProperty(name).GetString()!),
                     ("name-seo mean", rec.GetProperty("mean").GetString()!),
                 })
        {
            Assert.NotEqual(oldMeaning, text);
            Assert.All(ExaggerationWords1208, w => Assert.False(text.Contains(w, StringComparison.Ordinal), $"{name} {where} '{text}' 에 '{w}'"));
            Assert.False(text.EndsWith('다') || text.EndsWith("처럼", StringComparison.Ordinal), $"{name} {where} '{text}' 맺음");
        }
    }

    [Theory]
    // 대표 뜻과 같은 과장 문장이던 1순위 조합 뜻 2쌍(예석 譽石, 이주·리주 理珠)도 함께 고쳤다 — 같은 /name 쪽에 옛 문장이 그대로 남지 않게
    [InlineData("\u8B7D\u77F3", "기림 받는 단단한 바위 같은", "예석")]       // 譽石
    [InlineData("\u7406\u73E0", "빛나는 지혜로 세상을 다스리는", "이주")]   // 理珠
    [InlineData("\u7406\u73E0", "빛나는 지혜로 세상을 다스리는", "리주")]   // 理珠
    public void ComboMeanings_Decision11_3_NoOldSentence(string combo, string oldMeaning, string name)
    {
        using var comboDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "combo-meanings.json")));
        Assert.NotEqual(oldMeaning, comboDoc.RootElement.GetProperty(combo).GetString());
        using var seoDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        Assert.Equal(comboDoc.RootElement.GetProperty(combo).GetString(), seoDoc.RootElement.GetProperty("names").GetProperty(name).GetProperty("mean").GetString());
    }

    // ── 2026-12-11 검토 지적: 결정 7·6-1·11-3 으로 조합·뜻이 바뀐 쪽에서, 새로 들어오거나 올라온 문장이 같은 쪽 다른 문장과 비유나 머리를 되풀이하던 12쪽
    // (이주·리주 '구슬처럼' 두 칸, 가야 '들판처럼·들 같은·들처럼·들녘처럼' 네 칸 등 11쪽과 예석의 같은 머리 '명예를')과 1순위로 올라온 리오 理娛. 이 쪽들만 본다 —
    // 다른 쪽에는 전부터 있던 겹침(지오 '오동나무처럼' 두 칸 등)이 남아 있다. ──

    /// <summary>같은 사물을 가리키는 비유 낱말 — 사람이 적은 묶음</summary>
    private static readonly Dictionary<string, string> SimileSynonyms1211 = new(StringComparer.Ordinal)
    {
        ["들판"] = "들", ["들녘"] = "들", ["오동나무"] = "오동", ["태산"] = "산",
    };

    /// <summary>문장 안의 비유 낱말 — 'N처럼'·'N 같은'·'N 닮은'의 N</summary>
    private static List<string> SimileNouns1211(string sentence)
    {
        var words = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var nouns = new List<string>();
        for (int i = 0; i < words.Length; i++)
        {
            string? noun = words[i].EndsWith("처럼", StringComparison.Ordinal) ? words[i][..^2]
                : i > 0 && words[i] is "같은" or "닮은" ? words[i - 1].TrimEnd('을', '를')
                : null;
            if (noun != null) nouns.Add(SimileSynonyms1211.GetValueOrDefault(noun, noun));
        }
        return nouns;
    }

    [Fact]
    public void SimileNouns1211_ReadsHandSamples()
    {
        // 고치기 전 이주·가야 문장 — 아래 검사가 실제로 잡는 꼴인지(빈 목록이면 늘 통과한다)
        Assert.Equal(["구슬"], SimileNouns1211("마음을 잘 다스려 구슬처럼 맑은"));
        Assert.Equal(["구슬"], SimileNouns1211("빛나는 구슬처럼 영롱한"));
        Assert.Equal(["들"], SimileNouns1211("노랫소리 울려 퍼지는 너른 들 같은"));
        Assert.Equal(["들"], SimileNouns1211("아리따움이 들녘처럼 펼쳐진"));
        Assert.Empty(SimileNouns1211("너른 들에 노랫소리가 울려 퍼지는"));
    }

    [Theory]
    [InlineData("리오")] [InlineData("이주")] [InlineData("리주")] [InlineData("가야")] [InlineData("경오")] [InlineData("대오")] [InlineData("마야")]
    [InlineData("사야")] [InlineData("완우")] [InlineData("유야")] [InlineData("인오")] [InlineData("주율")] [InlineData("예석")]
    public void ChangedPages_1211_NoRepeatedSimileOrHead(string name)
    {
        using var seoDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        var rec = seoDoc.RootElement.GetProperty("names").GetProperty(name);
        var comboMeans = seoDoc.RootElement.GetProperty("comboMeans");
        // 화면에 함께 보이는 문장 — 조합 뜻 네 칸 + 대표 뜻(1순위 조합 뜻과 같은 문장이면 한 번만)
        var sentences = rec.GetProperty("combos").EnumerateArray()
            .Select(c => comboMeans.GetProperty(c[0].GetString()! + c[1].GetString()!).GetString()!).ToList();
        Assert.Equal(4, sentences.Count);
        var mean = rec.GetProperty("mean").GetString()!;
        if (!sentences.Contains(mean)) sentences.Add(mean);

        var repeated = sentences.SelectMany(s => SimileNouns1211(s).Distinct().Select(n => (Noun: n, Sentence: s)))
            .GroupBy(x => x.Noun).Where(g => g.Count() > 1)
            .Select(g => $"'{g.Key}' 비유: {string.Join(" | ", g.Select(x => x.Sentence))}").ToList();
        Assert.True(repeated.Count == 0, $"{name} — {string.Join(" / ", repeated)}");
        var heads = sentences.GroupBy(s => s.Split(' ')[0]).Where(g => g.Count() > 1).Select(g => string.Join(" | ", g)).ToList();
        Assert.True(heads.Count == 0, $"{name} 같은 머리 — {string.Join(" / ", heads)}");
    }

    [Fact]
    public void Rio_TopCombo_1211_NoUnsupportedGloss()
    {
        // 五 가 약자가 되어 1순위로 올라온 理娛(다스릴 리 + 즐길 오)의 옛 문장 '이치를 깨닫고 즐기는 삶' — '깨닫'은 같은 쪽 悟(깨달을 오)의 훈이고 '이치'는 理 의 훈이 아니다
        using var seoDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        var top = seoDoc.RootElement.GetProperty("names").GetProperty("리오").GetProperty("combos")[0];
        Assert.Equal(("\u7406", "\u5A1B"), (top[0].GetString(), top[1].GetString())); // 理 娛
        using var comboDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "combo-meanings.json")));
        foreach (var text in new[]
                 {
                     comboDoc.RootElement.GetProperty("\u7406\u5A1B").GetString()!,
                     seoDoc.RootElement.GetProperty("comboMeans").GetProperty("\u7406\u5A1B").GetString()!,
                 })
        {
            Assert.All(new[] { "깨닫", "깨달", "깨우", "이치" }, w => Assert.DoesNotContain(w, text, StringComparison.Ordinal));
            Assert.Contains("다스", text, StringComparison.Ordinal); // 理
            Assert.Contains("즐", text, StringComparison.Ordinal);   // 娛
        }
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
}
