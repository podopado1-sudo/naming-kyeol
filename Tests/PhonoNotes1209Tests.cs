using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 결정 10-1 — 이름 안 소리 바뀜 안내(감점 없음)를 3글자 엔진 밖으로.
///   standard(/smart 한자 이름 탭)·순우리말·창의·필수 글자 후보는 성 + 이름 전체, 희귀 성씨는 이름 안만(성씨 경계는 '발음 분석'·근거 줄이 말한다).
///   유음화 두 특성(ㄴ + ㄹ 건리 [걸리]·ㄹ + ㄴ 설나 [설라])이 새로 생겼다.
/// 기대 노트는 손으로 적은 표(7종성 받침 × 첫소리 → 특성, 같은 모음 세 번)로 테스트 안에서 따로 센다 — 엔진 표(phonology-joint.json)·KoreanUtils 를 부르지 않는다.
/// </summary>
public class PhonoNotes1209Tests
{
    // ── 손 표 ───────────────────────────────────────────────────────────

    private const string InitialJamo = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private static readonly string[] FinalJamo =
        { "", "ㄱ", "ㄲ", "ㄳ", "ㄴ", "ㄵ", "ㄶ", "ㄷ", "ㄹ", "ㄺ", "ㄻ", "ㄼ", "ㄽ", "ㄾ", "ㄿ", "ㅀ", "ㅁ", "ㅂ", "ㅄ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
    // 받침 대표음(표준 발음법 제9항 — 이름에 나오는 홑받침·쌍받침만)
    private static readonly Dictionary<string, string> Representative = new()
    {
        ["ㄲ"] = "ㄱ", ["ㅋ"] = "ㄱ", ["ㅅ"] = "ㄷ", ["ㅆ"] = "ㄷ", ["ㅈ"] = "ㄷ", ["ㅊ"] = "ㄷ", ["ㅌ"] = "ㄷ", ["ㅎ"] = "ㄷ", ["ㅍ"] = "ㅂ",
    };

    private static string Initial(char c) => InitialJamo[(c - 0xAC00) / 588].ToString();
    private static string Final(char c) => FinalJamo[(c - 0xAC00) % 28];
    private static int Vowel(char c) => (c - 0xAC00) % 588 / 28;

    /// <summary>받침 + 첫소리 경계의 특성 — 제19항(ㄱ·ㄷ·ㅂ·ㅁ·ㅇ + ㄹ → [ㄴ]) · 제20항(ㄴ + ㄹ, ㄹ + ㄴ → [ㄹㄹ])</summary>
    private static string? BoundaryKind(char front, char back)
    {
        var f = Final(front);
        if (f.Length == 0) return null;
        f = Representative.GetValueOrDefault(f, f);
        var i = Initial(back);
        if (i == "ㄹ" && f is "ㄱ" or "ㄷ" or "ㅂ" or "ㅁ" or "ㅇ") return "r_initial_after_final";
        if (f == "ㄴ" && i == "ㄹ") return "liquid_after_n";
        if (f == "ㄹ" && i == "ㄴ") return "liquid_n_after_l";
        return null;
    }

    /// <summary>text 의 기대 노트 (id, 위치) — 경계 특성은 처음 경계 하나씩, 그다음 같은 모음 세 번. offset 은 위치에 더할 값(이름만 볼 때 성 길이)</summary>
    private static List<(string Id, int Position)> Expected(string text, int offset = 0)
    {
        var list = new List<(string, int)>();
        for (int i = 0; i + 1 < text.Length; i++)
        {
            var k = BoundaryKind(text[i], text[i + 1]);
            if (k != null && !list.Any(x => x.Item1 == k)) list.Add((k, i + offset));
        }
        for (int i = 0; i + 2 < text.Length; i++)
            if (Vowel(text[i]) == Vowel(text[i + 1]) && Vowel(text[i + 1]) == Vowel(text[i + 2]))
            {
                list.Add(("same_vowel_three_streak", i + offset));
                break;
            }
        return list;
    }

    private static readonly Dictionary<string, string> HandMessage = new()
    {
        ["r_initial_after_final"] = "받침 뒤의 'ㄹ'이 [ㄴ]으로 소리 나 적은 글자와 발음이 달라져요",
        ["liquid_after_n"] = "받침 'ㄴ'이 뒤의 'ㄹ'을 만나 [ㄹ]로 소리 나 적은 글자와 발음이 달라져요",
        ["liquid_n_after_l"] = "받침 'ㄹ' 뒤의 'ㄴ'이 [ㄹ]로 소리 나 적은 글자와 발음이 달라져요",
    };

    private static void AssertNotes(string label, IEnumerable<(string Id, int Position, string Message)> actual, List<(string Id, int Position)> expected)
    {
        var got = actual.ToList();
        Assert.True(expected.SequenceEqual(got.Select(n => (n.Id, n.Position))),
            $"{label}: 기대 [{string.Join(", ", expected)}] · 실제 [{string.Join(", ", got.Select(n => (n.Id, n.Position)))}]");
        foreach (var n in got.Where(n => HandMessage.ContainsKey(n.Id)))
            Assert.Equal(HandMessage[n.Id], n.Message);
    }

    private static ServiceProvider BuildProvider()
    {
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
        var services = new ServiceCollection().AddLogging().AddNamingServices();
        services.AddScoped<IRecommendationRepository, InMemoryRecommendationRepository>();
        services.AddScoped<IUsageTracker, NameForm.Api.Tools.NoUsageTracker>();
        return services.BuildServiceProvider();
    }

    // ── 엔진 ────────────────────────────────────────────────────────────

    [Fact]
    public async Task PureKorean_AndCreative_NotesCoverFullName()
    {
        // 김라온 [김나온]·박라온 [방나온](제19항)·윤라온 [율라온](제20항 — 새 특성)·설노을 [설로을](제20항 — 새 특성)
        var pure = new PureKoreanNameEngine();
        var creative = new CreativeNamingEngine();
        var seen = new HashSet<string>();
        foreach (var s in new[] { "김", "박", "윤", "신", "설" })
            foreach (var g in new[] { "male", "female", "none" })
            {
                foreach (var c in await pure.GenerateCandidatesAsync(s, g, "neutral", 30))
                {
                    AssertNotes($"순우리말 {s}{c.Name}", c.PhonologyNotes.Select(n => (n.Id, n.Position, n.Message)), Expected(s + c.Name));
                    seen.UnionWith(c.PhonologyNotes.Select(n => "pure:" + n.Id));
                }
                foreach (var c in await creative.GenerateCandidatesAsync(s, g, "neutral", 30))
                {
                    AssertNotes($"창의 {s}{c.Name}", c.PhonologyNotes.Select(n => (n.Id, n.Position, n.Message)), Expected(s + c.Name));
                    seen.UnionWith(c.PhonologyNotes.Select(n => "creative:" + n.Id));
                }
            }
        // 표본이 빈 대조가 아니다 — 새 두 특성과 기존 특성이 실제로 붙는다
        Assert.Contains("pure:r_initial_after_final", seen);
        Assert.Contains("pure:liquid_after_n", seen);
        Assert.Contains("pure:liquid_n_after_l", seen);
        Assert.Contains("creative:liquid_after_n", seen);
        Assert.Contains("creative:r_initial_after_final", seen);
    }

    [Fact]
    public async Task RequiredChar_NotesCoverFullName()
    {
        // 김 + 끝 '령' — 김윤령 [김율령]·김 + 첫 '균' — 김균린 [김귤린]
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<IRequiredCharEngine>();
        var seen = new HashSet<string>();
        foreach (var (ch, pos) in new[] { ("령", "last"), ("균", "first"), ("라", "any") })
            foreach (var g in new[] { "male", "female" })
                foreach (var c in await engine.GenerateCandidatesAsync("김", ch, pos, new DateTime(2025, 3, 2), g, "neutral"))
                {
                    AssertNotes($"필수 글자 김{c.Name}", c.PhonologyNotes.Select(n => (n.Id, n.Position, n.Message)), Expected("김" + c.Name));
                    seen.UnionWith(c.PhonologyNotes.Select(n => n.Id));
                }
        Assert.Contains("liquid_after_n", seen);
        Assert.Contains("r_initial_after_final", seen);
    }

    [Fact]
    public async Task RareSurname_NotesInsideNameOnly()
    {
        // 희귀 성씨는 이름 안만 — 피건리 [피걸리]·탁건리 [탁걸리]. 성씨 끝 ↔ 이름 첫 경계(탁 + 라 [탕나]·길 + 나 [길라])는 싣지 않는다
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<IRareSurnameEngine>();
        var seen = new HashSet<string>();
        int boundaryKinds = 0;
        foreach (var s in new[] { "피", "탁", "봉", "길" })
            foreach (var g in new[] { "male", "female", "none" })
            {
                var analysis = await engine.AnalyzeAndRecommendAsync(s, new DateTime(2025, 3, 2), g, "neutral", 20);
                foreach (var c in analysis.Candidates)
                {
                    AssertNotes($"희귀 성씨 {s}{c.Name}", c.PhonologyNotes.Select(n => (n.Id, n.Position, n.Message)), Expected(c.Name, s.Length));
                    Assert.DoesNotContain(c.PhonologyNotes, n => n.Position < s.Length);
                    if (BoundaryKind(s[^1], c.Name[0]) != null) boundaryKinds++;
                    seen.UnionWith(c.PhonologyNotes.Select(n => n.Id));
                }
            }
        Assert.Contains("liquid_after_n", seen);
        Assert.True(boundaryKinds > 0, "성씨 경계에 특성이 있는 후보(길나하 [길라하] 등)가 표본에 있어 '경계 노트 없음'을 실제로 본다");
    }

    [Fact]
    public async Task Smart_EveryTab_CarriesNotes_StandardIncluded()
    {
        // /smart 응답 — standard(카드가 이미 PhonologyPill 을 그린다)·순우리말·창의·3글자·필수 글자는 성 + 이름 전체, 희귀 성씨 탭은 이름 안만.
        // 2026-01-20 은 dump-gen 날짜 — standard 상위 10 에 김강리·김영린·이강리·이은리·박강리가 든다(2026-12-08 덤프)
        using var provider = BuildProvider();
        var seen = new HashSet<string>();
        var inputs = new List<(string Surname, string Date, string Gender, string? Required)>();
        foreach (var s in new[] { "김", "이", "박" })
            foreach (var g in new[] { "male", "female", "none" })
                inputs.Add((s, "2026-01-20", g, null));
        inputs.Add(("피", "2025-03-02", "male", null));
        inputs.Add(("탁", "2025-03-02", "none", null));
        // 필수 글자 탭은 요청에 필수 글자가 있을 때만 나온다(dump-gen 의 smart 격자에도 없다) — 김 + 끝 '령'(윤령 [율령])
        inputs.Add(("김", "2025-03-02", "female", "령"));
        foreach (var (s, date, g, required) in inputs)
        {
            using var scope = provider.CreateScope();
            var smart = scope.ServiceProvider.GetRequiredService<ISmartRecommendationService>();
            var r = await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
            {
                LastName = s, BirthDate = date, Gender = g, Tone = "neutral",
                RequiredChar = required, RequiredCharPosition = required == null ? null : "last",
            });
            foreach (var cat in r.Categories)
                foreach (var n in cat.Names)
                {
                    var expected = cat.Type == "rare-surname" ? Expected(n.Name, s.Length) : Expected(n.FullName);
                    AssertNotes($"/smart {cat.Type} {n.FullName}", n.PhonologyNotes.Select(x => (x.Id, x.Position, x.Message)), expected);
                    seen.UnionWith(n.PhonologyNotes.Select(x => $"{cat.Type}:{x.Id}"));
                }
        }
        Assert.Contains("standard:r_initial_after_final", seen);
        Assert.Contains(seen, k => k.StartsWith("pure-korean:", StringComparison.Ordinal));
        Assert.Contains(seen, k => k.StartsWith("creative:", StringComparison.Ordinal));
        Assert.Contains("required-char:liquid_after_n", seen);
    }

    // ── API 응답 칸 ──────────────────────────────────────────────────────

    [Fact]
    public async Task Api_PureKoreanAndRareSurname_ResponseCarriesNotes()
    {
        // 순우리말·희귀 성씨 응답 DTO 는 엔진 후보를 옮겨 싣는다 — 칸을 빠뜨리면 화면이 늘 빈 목록을 그린다
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        var sp = scope.ServiceProvider;
        var recs = new RecommendationsController(null!, null!, NullLogger<RecommendationsController>.Instance,
            null!, null!, null!, sp.GetRequiredService<IPureKoreanNameEngine>(), sp.GetRequiredService<IRareSurnameEngine>(),
            null!, null!, null!, null!, sp.GetRequiredService<IUsageTracker>());

        var pureOk = Assert.IsType<OkObjectResult>((await recs.GeneratePureKoreanNames(new PureKoreanRequestDto
        {
            LastName = "윤", Gender = "female", Tone = "neutral", Count = 30,
        })).Result);
        var pure = Assert.IsType<PureKoreanResponseDto>(pureOk.Value);
        foreach (var c in pure.Candidates)
            AssertNotes($"/pure-korean {c.FullName}", c.PhonologyNotes.Select(n => (n.Id, n.Position, n.Message)), Expected(c.FullName));
        Assert.Contains(pure.Candidates, c => c.PhonologyNotes.Any(n => n.Id == "liquid_after_n"));   // 윤라온 [율라온]

        var rareOk = Assert.IsType<OkObjectResult>((await recs.GenerateRareSurnameNames(new RareSurnameRequestDto
        {
            LastName = "피", BirthDate = "2025-03-02", Gender = "male", Tone = "neutral", Count = 20,
        })).Result);
        var rare = Assert.IsType<RareSurnameResponseDto>(rareOk.Value);
        foreach (var c in rare.Candidates)
            AssertNotes($"/rare-surname {c.FullName}", c.PhonologyNotes.Select(n => (n.Id, n.Position, n.Message)), Expected(c.Name, 1));
        Assert.Contains(rare.Candidates, c => c.PhonologyNotes.Any(n => n.Id == "liquid_after_n"));   // 피건리 [피걸리]
    }

    [Fact]
    public void Api_CreativeAndRequiredChar_SerializeNotesLikeThreeSyllable()
    {
        // 창의·필수 글자 엔드포인트는 엔진 후보를 그대로 돌려준다 — 직렬화 이름이 3글자와 같은 phonologyNotes[{id,name,message,position}] 여야 화면이 읽는다
        var note = new NameForm.Application.Engines.Utils.PhonologyNote { Id = "liquid_after_n", Name = "n", Message = "m", Position = 1 };
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        foreach (var json in new[]
                 {
                     JsonSerializer.Serialize(new CreativeNameCandidate { Name = "라하", PhonologyNotes = { note } }, web),
                     JsonSerializer.Serialize(new RequiredCharCandidate { Name = "윤령", PhonologyNotes = { note } }, web),
                     JsonSerializer.Serialize(new ThreeSyllableCandidate { Name = "라온하", PhonologyNotes = { note } }, web),
                 })
        {
            using var doc = JsonDocument.Parse(json);
            var first = doc.RootElement.GetProperty("phonologyNotes")[0];
            Assert.Equal("liquid_after_n", first.GetProperty("id").GetString());
            Assert.Equal("m", first.GetProperty("message").GetString());
            Assert.Equal(1, first.GetProperty("position").GetInt32());
        }
    }
}
