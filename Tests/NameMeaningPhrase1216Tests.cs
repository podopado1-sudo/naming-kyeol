using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using Xunit;
using static NameForm.Application.Engines.Data.HanjaData;
using static NameForm.Application.Engines.Data.NameMeaningData;

namespace NameForm.Tests;

/// <summary>
/// 평가·추천 결과의 이름 뜻 한 줄(2026-12-16) — 잇는 규칙(<see cref="NameMeaningPhrase"/>)과 데이터 두 벌
/// (data/hanja-name-phrases.json 글자 말 조각 · data/name-pair-phrases.json 이름 사전 페이지에서 뽑은 조합 뜻)의 계약.
/// </summary>
public class NameMeaningPhrase1216Tests
{
    private static CharPhrase P(string a, string b, string? n = null) => new(a, b, n, "풀이");

    private static List<HanjaInfo?> Hanja(string chars) => chars.EnumerateRunes().Select(r => FindByCharacter(r.ToString())).ToList();

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    // ── 잇는 규칙 ─────────────────────────────────────────────────
    [Fact]
    public void Compose_JoinsFirstLinkAndLastAdnominal()
    {
        Assert.Equal("윤택한", NameMeaningPhrase.Compose(new[] { P("윤택하고", "윤택한") }));
        Assert.Equal("상서롭고 윤택한", NameMeaningPhrase.Compose(new[] { P("상서롭고", "상서로운"), P("윤택하고", "윤택한") }));
        Assert.Equal("바르고 어질고 밝은", NameMeaningPhrase.Compose(new[] { P("바르고", "바른"), P("어질고", "어진"), P("밝고", "밝은") }));
        Assert.Null(NameMeaningPhrase.Compose(Array.Empty<CharPhrase>()));
        Assert.Null(NameMeaningPhrase.Compose(Enumerable.Repeat(P("밝고", "밝은"), 4).ToArray()));
    }

    [Fact]
    public void Compose_DoesNotRepeatTheSameMeaning()
    {
        Assert.Equal("거듭 밝은", NameMeaningPhrase.Compose(new[] { P("밝고", "밝은"), P("밝고", "밝은") }));
        Assert.Equal("거듭 환히 밝은", NameMeaningPhrase.Compose(new[] { P("밝고", "밝은"), P("환히 밝고", "환히 밝은") }));
        Assert.Equal("거듭 환히 밝은", NameMeaningPhrase.Compose(new[] { P("환히 밝고", "환히 밝은"), P("밝고", "밝은") }));
        Assert.Equal("옥에 옥을 더한", NameMeaningPhrase.Compose(new[] { P("옥처럼 맑고", "옥을 닮은", "옥"), P("옥처럼 곱고", "옥 같은", "옥") }));
        Assert.Equal("보배에 보배를 더한", NameMeaningPhrase.Compose(new[] { P("보배롭고", "보배로운", "보배"), P("귀하고", "귀한", "보배") }));
        // 같은 글자를 두 번 쓴 이름(나라 羅羅)
        Assert.Equal("거듭 가지런히 펼쳐진", NameMeaningPhrase.Compose(new[] { P("가지런히 펼쳐지고", "가지런히 펼쳐진"), P("가지런히 펼쳐지고", "가지런히 펼쳐진") }));
        // 끝 낱말이 같아도 둘 다 꾸밈이 붙은 말이면 그대로 잇는다 — '거듭 바다를 닮은' 은 앞 글자를 잃는다
        Assert.Equal("산처럼 높고 바다를 닮은", NameMeaningPhrase.Compose(new[] { P("산처럼 높고", "산을 닮은", "산"), P("바다처럼 넓고", "바다를 닮은", "바다") }));
        // 세 글자에서 같은 말이 겹치면 짓지 않는다
        Assert.Null(NameMeaningPhrase.Compose(new[] { P("밝고", "밝은"), P("어질고", "어진"), P("밝고", "밝은") }));
    }

    [Fact]
    public void CharWithoutMeaning_ShowsOnlyItsNote()
    {
        // 훈에 뜻이 없는 글자(어조사·사람 이름)는 글자 풀이만 — 이름 뜻을 지어내지 않는다
        var bare = new CharPhrase(null, null, null, "말끝에 붙어 감탄을 나타내는 글자");
        Assert.Null(NameMeaningPhrase.Compose(new[] { bare }));
        Assert.Null(NameMeaningPhrase.Compose(new[] { P("밝고", "밝은"), bare }));
        Assert.Null(NameMeaningPhrase.Compose(new[] { bare, P("밝고", "밝은"), P("어질고", "어진") }));
        var jae = FindByCharacter("哉");
        Assert.Equal("말끝에 붙어 감탄을 나타내는 글자", NameMeaningPhrase.NoteFor(jae, "재"));
        Assert.Null(NameMeaningPhrase.ForEvaluation("재", new List<HanjaInfo?> { jae }, userHanja: true));
    }

    // ── 어느 문장을 고르나 ────────────────────────────────────────
    [Fact]
    public void PureKoreanName_ShowsKoreanMeaning_UntilUserPicksHanja()
    {
        var haneul = HanjaSelector.Select("하늘", "none", null, null, null);
        var auto = NameMeaningPhrase.ForEvaluation("하늘", haneul, userHanja: false);
        Assert.NotNull(auto);
        Assert.Equal(NameMeaningPhrase.SourceKorean, auto!.Source);
        Assert.Equal(PureKoreanNameEngine.SeoMeaning("하늘"), auto.Phrase);
        // 사용자가 한자를 정했으면 한글 뜻을 보이지 않는다(한자가 빈 칸이 있으면 줄 자체가 없다)
        Assert.NotEqual(NameMeaningPhrase.SourceKorean, NameMeaningPhrase.ForEvaluation("하늘", haneul, userHanja: true)?.Source);
        // 추천 카드는 순우리말 이름에 한자 뜻을 붙이지 않는다
        Assert.Null(NameMeaningPhrase.ForCard("하늘", haneul));
    }

    [Fact]
    public void MissingHanjaOrPhrase_ReturnsNull()
    {
        Assert.Null(NameMeaningPhrase.ForCard("서윤", new List<HanjaInfo?> { FindByCharacter("瑞"), null }));
        Assert.Null(NameMeaningPhrase.ForCard("서윤", new List<HanjaInfo?> { FindByCharacter("瑞") }));   // 음절 수와 다르다
        Assert.Null(NameMeaningPhrase.ForCard("서윤", (string?)null));
        Assert.Null(NameMeaningPhrase.ForCard("서윤", ""));
        Assert.Null(NameMeaningPhrase.NoteFor(null, "서"));
        Assert.Null(NameMeaningPhrase.ForEvaluation("", new List<HanjaInfo?>(), userHanja: false));
    }

    [Fact]
    public void PairOnNamePage_IsShownAsIs()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "name-pair-phrases.json")));
        int seen = 0;
        foreach (var name in doc.RootElement.EnumerateObject().Where((_, i) => i % 50 == 0))
        {
            if (PureKoreanNameEngine.IsPureKoreanSeoName(name.Name)) continue;
            foreach (var pair in name.Value.EnumerateObject())
            {
                Assert.Equal(pair.Value.GetString(), NameMeaningPhrase.ForCard(name.Name, pair.Name));
                Assert.Equal(new NameMeaningPhrase.Result(pair.Value.GetString()!, NameMeaningPhrase.SourcePair),
                    NameMeaningPhrase.ForEvaluation(name.Name, Hanja(pair.Name), userHanja: true));
                seen++;
            }
        }
        Assert.True(seen > 100, $"본 조합 {seen}");
    }

    [Fact]
    public void ComposedFromRealData_UsesEachSyllablesOwnGloss()
    {
        // 조합표에 없는 조합 — 앞 글자의 잇는 말 + 뒤 글자의 꾸미는 말, 글자 풀이는 그 음절로 읽은 훈의 것
        var (seo, yun) = (FindByCharacter("書")!, FindByCharacter("潤")!);
        Assert.Null(ForPair("윤서", "潤書"));
        string Key(HanjaInfo h, string syllable) => GlossForReading(h.Meaning, syllable);
        var (first, second) = (ForChar("潤", Key(yun, "윤"))!, ForChar("書", Key(seo, "서"))!);
        var result = NameMeaningPhrase.ForEvaluation("윤서", new List<HanjaInfo?> { yun, seo }, userHanja: true);
        Assert.Equal(new NameMeaningPhrase.Result($"{first.Link} {second.Adnominal}", NameMeaningPhrase.SourceComposed), result);
        Assert.Equal(first.Note, NameMeaningPhrase.NoteFor(yun, "윤"));
        // 두 소리로 읽는 글자(葉 잎 엽 · 땅 이름 섭) — 소리마다 다른 훈의 풀이
        var yeop = FindByCharacter("葉")!;
        Assert.NotEqual(Key(yeop, "엽"), Key(yeop, "섭"));
        Assert.Equal(ForChar("葉", Key(yeop, "엽"))!.Note, NameMeaningPhrase.NoteFor(yeop, "엽"));
        Assert.Equal(ForChar("葉", Key(yeop, "섭"))?.Note, NameMeaningPhrase.NoteFor(yeop, "섭"));
    }

    [Fact]
    public void GlossesGivenByCard_AreUsedInsteadOfTheFirstGloss()
    {
        // 부모 기반 키워드 카드 — 설명이 '하늘 민'으로 푼 旼 을 뜻 줄이 첫 훈 '화할 민'으로 풀면 한 카드 안에서 두 말이 갈린다. 그 훈의 조각이 없으면 줄이 없다
        Assert.Null(ForPair("민호", "旼昊"));
        var min = FindByCharacter("旼")!;
        Assert.Contains("하늘 민", min.Meaning);
        var firstGloss = NameMeaningPhrase.ForCard("민호", "旼昊");
        Assert.NotNull(firstGloss);
        Assert.Equal(firstGloss, NameMeaningPhrase.ForCard("민호", "旼昊", new[] { GlossForReading(min.Meaning, "민"), GlossForReading(FindByCharacter("昊")!.Meaning, "호") }));
        if (ForChar("旼", "하늘 민") is not { Link: not null } heaven) Assert.Null(NameMeaningPhrase.ForCard("민호", "旼昊", new[] { "하늘 민", "하늘 호" }));
        else Assert.StartsWith(heaven.Link, NameMeaningPhrase.ForCard("민호", "旼昊", new[] { "하늘 민", "하늘 호" })!);
        // 이름 사전에 실린 조합은 그 문장 그대로
        Assert.Equal(ForPair("요환", "耀煥"), NameMeaningPhrase.ForCard("요환", "耀煥", new[] { "빛날 요", "빛날 환" }));
    }

    // ── 응답에 실린다 ─────────────────────────────────────────────
    [Fact]
    public async Task TwinCards_CarryHanjaAndItsPhrase()
    {
        LoadExternalData();
        NameGenderData.LoadExternalData();
        var (saju, yongshin) = (new SajuCalculationService(), new YongshinCalculationService());
        var service = new TwinNameService(new TwinNameEngine(saju, yongshin),
            new ScoringService(new AestheticEngine(), new HarmonyEngine(saju, yongshin), new RarityScoringEngine()),
            new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        var result = await service.GenerateTwinNamesAsync(new TwinNameRequestDto { LastName = "김", BirthDate = "2025-03-02", Gender = "female", Tone = "neutral", ChildCount = 2 });
        var cards = result.NameSets.SelectMany(s => s.Names).ToList();
        Assert.NotEmpty(cards);
        foreach (var card in cards)
        {
            if (PureKoreanNameEngine.IsPureKoreanSeoName(card.Name)) { Assert.Null(card.Hanja); Assert.Null(card.MeaningPhrase); continue; }
            Assert.Equal(NameMeaningPhrase.ForCard(card.Name, card.Hanja), card.MeaningPhrase);
            if (card.Hanja != null) Assert.Contains(card.Reasons, r => card.Hanja.EnumerateRunes().All(ch => r.Contains(ch.ToString())));
        }
        Assert.Contains(cards, c => c.MeaningPhrase != null);
    }

    [Fact]
    public void ParentCard_PhraseFollowsItsHanjaAndGlosses()
    {
        var card = new ParentBasedNameCandidate { Name = "요환", Hanja = "耀煥", HanjaGlosses = new[] { "빛날 요", "빛날 환" } };
        Assert.Equal(ForPair("요환", "耀煥"), card.MeaningPhrase);
        Assert.Null(new ParentBasedNameCandidate { Name = "요환" }.MeaningPhrase);
        // 훈 목록은 계산에만 쓰고 응답에는 싣지 않는다
        var json = JsonSerializer.Serialize(card, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Contains("\"meaningPhrase\"", json);
        Assert.DoesNotContain("hanjaGlosses", json);
    }

    // ── 데이터 ────────────────────────────────────────────────────
    // 부풀림·장담 — scripts/build_name_pair_phrases.py 의 EXAGGERATED 와 같은 뜻의 최소 목록
    private static readonly Regex Exaggerated = new(
        "세상|다스리|다스린|영웅|(?<!실)천하|제왕|임금|행운|성공|부귀|출세|운명|최고|완벽|기운|오행|사주|길하|흉한|복을 부르");

    // 글자 조각에서는 '세상'(世 인간 세 '너른 세상 같은')까지 막지 않는다 — 세상을 어떻게 한다는 말만. '다스리는'은 훈이 '다스릴'인 글자(理·尹)만
    private static readonly Regex ExaggeratedChar = new(
        "세상을 (다스|밝히|이끄|구하|바꾸)|영웅|(?<!실)천하|제왕|행운|성공|출세|운명|최고|완벽|기운|오행|사주|길하|흉한|복을 부르");

    [Fact]
    public void CharPhrases_WellFormed_AndKeyedByCurrentGloss()
    {
        var all = AllChars.ToList();
        Assert.True(all.Count >= 4000, $"글자 조각 {all.Count}");
        var bad = new List<string>();
        foreach (var ((ch, gloss), p) in all)
        {
            var where = $"{ch} {gloss}";
            var info = FindByCharacter(ch);
            if (info == null) { bad.Add($"{where}: 사전에 없는 글자"); continue; }
            if (IsForbiddenNameHanja(ch)) bad.Add($"{where}: 이름에 피하는 글자");
            // 열쇠의 훈이 지금 사전에서 그 글자가 낼 수 있는 훈이어야 한다 — 아니면 화면에 나올 수 없는 낡은 줄이다
            if (!GlossesOf(info).Contains(gloss)) bad.Add($"{where}: 지금 훈에 없음({info.Meaning})");
            if ((p.Link == null) != (p.Adnominal == null)) bad.Add($"{where}: a·b 중 하나만 있음");
            if (p.Link?.EndsWith('고') == false) bad.Add($"{where}: a '{p.Link}'");
            if (p.Adnominal != null && (p.Adnominal[^1] - 0xAC00) % 28 is not (4 or 8)) bad.Add($"{where}: b '{p.Adnominal}'");
            if (p.Adnominal != null && Regex.IsMatch(p.Adnominal, "처럼|(?<!한결)같이")) bad.Add($"{where}: b 에 처럼 '{p.Adnominal}'");
            // 훈이 사람 이름·어조사뿐인 글자에 뜻을 지어 붙이지 않는다
            if (p.Link != null && Regex.IsMatch(gloss, "^(사람 이름|여자의 자|어조사|어찌|성씨|음차) ")) bad.Add($"{where}: 뜻이 없는 글자인데 '{p.Adnominal}'");
            if (Regex.IsMatch(p.Note, "((?<!바)다|요)$") || p.Note.Length is < 4 or > 45) bad.Add($"{where}: d '{p.Note}'");
            foreach (var text in new[] { p.Link ?? "", p.Adnominal ?? "", p.Noun ?? "", p.Note })
            {
                if (Regex.IsMatch(text, @"[^가-힣 ,·]")) bad.Add($"{where}: 한글이 아닌 글자 '{text}'");
                if (text != p.Note && (ExaggeratedChar.IsMatch(text) || (Regex.IsMatch(text, "다스(리|린)") && !gloss.StartsWith("다스릴")))) bad.Add($"{where}: 부풀림 '{text}'");
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count}건\n" + string.Join("\n", bad.Take(40)));
    }

    /// <summary>그 글자가 어느 음절로든 낼 수 있는 훈 조각 — 화면이 열쇠를 만드는 것과 같은 함수로</summary>
    private static HashSet<string> GlossesOf(HanjaInfo info)
    {
        var syllables = new HashSet<string>(StringComparer.Ordinal) { info.Reading };
        foreach (Match m in Regex.Matches(info.Meaning ?? "", @"[가-힣](?=[\s,/;·)(]|$)")) syllables.Add(m.Value);
        foreach (var s in syllables.ToList()) syllables.Add(NamingPrinciples.ApplyInitialDueum(s[0]).ToString());
        return syllables.Select(s => GlossForReading(info.Meaning ?? "", s)).ToHashSet(StringComparer.Ordinal);
    }

    [Fact]
    public void NamePageCombos_AlmostAllHavePhrase()
    {
        // 이름 사전에 실린 조합(한자를 고르는 엔진이 내는 조합)은 거의 다 뜻 줄이 나와야 한다 — 새 글자가 1순위로 올라오거나 대표 훈을 바꿨는데
        // 글자 조각을 안 썼으면 여기서 드러난다(2026-12-16 기준 빠진 것은 재갈 啣·사람 이름 垞·음차 乻 이 든 10여 쌍)
        using var seo = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        var missing = new List<string>();
        int total = 0;
        foreach (var name in seo.RootElement.GetProperty("names").EnumerateObject())
        {
            if (name.Name.Length is < 1 or > 3 || PureKoreanNameEngine.IsPureKoreanSeoName(name.Name)) continue;
            if (!name.Value.TryGetProperty("combos", out var combos)) continue;
            foreach (var combo in combos.EnumerateArray())
            {
                var hanja = string.Concat(combo.EnumerateArray().Select(h => h.GetString()));
                total++;
                if (NameMeaningPhrase.ForCard(name.Name, hanja) == null) missing.Add($"{name.Name} {hanja}");
            }
        }
        Assert.True(total > 18000, $"조합 {total}");
        Assert.True(missing.Count <= 30, $"뜻 줄이 없는 조합 {missing.Count}\n" + string.Join(", ", missing.Take(60)));
    }

    [Fact]
    public void PairPhrases_AreInSyncWithNamePageData()
    {
        // data/name-pair-phrases.json = 이름 사전 페이지의 조합 뜻 중 일부. /name 데이터를 다시 만들고 이 표를 안 만들면 두 화면이 갈린다
        // → python -X utf8 scripts/build_name_pair_phrases.py
        using var seo = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "data", "name-pair-phrases.json")));
        var means = seo.RootElement.GetProperty("comboMeans");
        var names = seo.RootElement.GetProperty("names");
        var bad = new List<string>();
        int pairs = 0;
        foreach (var name in doc.RootElement.EnumerateObject())
        {
            var combos = names.TryGetProperty(name.Name, out var entry) && entry.TryGetProperty("combos", out var c)
                ? c.EnumerateArray().Select(x => string.Concat(x.EnumerateArray().Select(h => h.GetString()))).ToHashSet()
                : new HashSet<string>();
            foreach (var pair in name.Value.EnumerateObject())
            {
                pairs++;
                if (!combos.Contains(pair.Name)) bad.Add($"{name.Name} {pair.Name}: 이름 사전에 없는 조합");
                else if (!means.TryGetProperty(pair.Name, out var m) || m.GetString() != pair.Value.GetString()) bad.Add($"{name.Name} {pair.Name}: 문장이 다름");
                if (Exaggerated.IsMatch(pair.Value.GetString()!)) bad.Add($"{name.Name} {pair.Name}: 부풀림 '{pair.Value.GetString()}'");
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count}건\n" + string.Join("\n", bad.Take(40)));
        Assert.True(pairs > 9000, $"조합 {pairs}");

        // 반대 방향 — 이름 사전의 조합이 표에 없으면 까닭이 있어야 하고(아래 규칙 셋은 스크립트와 같다), 제외 목록에 적은 조합은 표에 없어야 한다
        var excluded = File.ReadAllLines(Path.Combine(RepoRoot(), "scripts", "name-pair-exclusions.txt"))
            .Where(l => l.Trim().Length > 0 && !l.StartsWith('#')).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Select(x => (Name: x[0], Pair: x[1])).ToHashSet();
        var known = new HashSet<(string, string)>();
        foreach (var name in names.EnumerateObject())
        {
            if (!name.Value.TryGetProperty("combos", out var combos)) continue;
            foreach (var pair in combos.EnumerateArray().Select(x => string.Concat(x.EnumerateArray().Select(h => h.GetString()))))
            {
                known.Add((name.Name, pair));
                bool shown = ForPair(name.Name, pair) != null;
                if (excluded.Contains((name.Name, pair))) { if (shown) bad.Add($"{name.Name} {pair}: 제외 목록에 있는데 표에 남음"); continue; }
                if (shown || !means.TryGetProperty(pair, out var m)) continue;
                var text = m.GetString()!;
                var last = text.Split(' ')[^1];
                bool adnominal = "는은닌한운춘된른긴든쁜센큰찬룬랜띤친란힌핀킨".Contains(last[^1]) && last is not ("은" or "본은");
                if (adnominal && !text.Contains("이름") && !ExaggeratedPair.IsMatch(text)) bad.Add($"{name.Name} {pair}: 표에 빠짐 '{text}'");
            }
        }
        bad.AddRange(excluded.Where(e => !known.Contains(e)).Select(e => $"{e.Name} {e.Pair}: 제외 목록에 있지만 이름 사전에 없는 조합"));
        // 두음만 다른 두 이름(려원·여원)은 같은 조합이면 같은 문장이다 — 글자마다 같은 훈으로 읽히는데 한쪽만 빼지 않는다
        foreach (var (name, pair) in excluded)
        {
            var twin = string.Concat(NamingPrinciples.ApplyInitialDueum(name[0]).ToString(), name.AsSpan(1));
            if (twin == name) twin = known.Where(k => k.Item2 == pair && k.Item1 != name && NamingPrinciples.ApplyInitialDueum(k.Item1[0]) == name[0] && k.Item1[1..] == name[1..]).Select(k => k.Item1).FirstOrDefault() ?? name;
            if (twin == name || ForPair(twin, pair) == null) continue;
            var head = FindByCharacter(pair.EnumerateRunes().First().ToString())!;
            if (GlossForReading(head.Meaning, name[..1]) == GlossForReading(head.Meaning, twin[..1])) bad.Add($"{name} {pair}: 뺐는데 {twin} 에는 남음 '{ForPair(twin, pair)}'");
        }
        Assert.True(bad.Count == 0, $"{bad.Count}건 — 이름 사전을 고쳤으면 scripts/build_name_pair_phrases.py 를 돌린다\n" + string.Join("\n", bad.Take(40)));
    }

    // scripts/build_name_pair_phrases.py 의 EXAGGERATED 와 같은 식 — 한쪽을 고치면 위 시험이 '표에 빠짐'으로 알린다
    private static readonly Regex ExaggeratedPair = new(
        "세상|다스리|다스린|영웅|(?<!실)천하|만백성|뭇사람|제왕|왕도|왕비|임금|행운|성공|부귀|최고|완벽"
        + "|하늘이 (내|낸|돕)|(복|경사)을?를? ?(부르|불러)|기상|기운|존재|이끄|이끌|인물|호걸|길하|길한|흉");

    [Fact]
    public void DataFiles_AreCopiedToOutput()
    {
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "data", "hanja-name-phrases.json")));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "data", "name-pair-phrases.json")));
        Assert.True(Counts.Chars > 0 && Counts.Names > 0);
    }
}
