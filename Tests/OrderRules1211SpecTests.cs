using System.Reflection;
using NameForm.Api.Tools;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;

namespace NameForm.Tests;

/// <summary>
/// 추천 순서 규칙 2(2026-12-11 사용자 결정) — 2음절 순우리말·3글자·/smart 3글자 탭에서 같은 첫 음절·같은 끝 음절을 각각 2개까지 먼저.
/// 순서만 바꾼다: 개수·점수·1위·'큐레이션 먼저'·'10개 요청 = 20개 요청의 앞 10개'·무관 상위 3 남녀 섞기(결정 6-3)는 그대로여야 한다.
/// 기대 순서는 SyllableSpread·NoneGenderTopMix 를 부르지 않고 테스트 안에서 따로 센다 — 규칙 전 순서는 점수 내림차순(같으면 사전·큐레이션 파일 차례)으로 따로 세운다
/// (순우리말은 사전 전체에서, 3글자는 50개 결과에서).
/// 격자 = 89성(dump-gen 의 성 목록) × 성별 3 × 톤 3(× 유형 3) — dump-gen 의 두 엔진 덤프는 기본 톤뿐이라 아래 주석의 수가 덤프에서는 나오지 않는다. 입력은 지어낸 값.
/// </summary>
public class OrderRules1211SpecTests
{
    private static readonly string[] Genders = { "male", "female", "none" };
    private static readonly string[] Tones = { "neutral", "soft", "strong" };
    private static readonly string[] Types = { "pure-korean", "hanja", "mixed" };

    private readonly ITestOutputHelper _out;

    public OrderRules1211SpecTests(ITestOutputHelper output)
    {
        _out = output;
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();
    }

    // ── 따로 세기 ───────────────────────────────────────────────────────────────

    /// <summary>같은 첫 음절 또는 같은 끝 음절이 셋 이상인가.</summary>
    internal static bool HasTriple(IEnumerable<string> names)
    {
        var list = names.ToList();
        return list.GroupBy(n => n[0]).Any(g => g.Count() > 2) || list.GroupBy(n => n[^1]).Any(g => g.Count() > 2);
    }

    /// <summary>앞에서부터 보며 같은 첫·끝 음절이 이미 둘 실렸으면 뒤로 — <paramref name="already"/> 는 먼저 실린 이름(이어 셀 때).</summary>
    private static (List<string> Front, List<string> Back) TwoEach(IEnumerable<string> order, IEnumerable<string>? already = null)
    {
        var loaded = already?.ToList() ?? new List<string>();
        var front = new List<string>();
        var back = new List<string>();
        foreach (var n in order)
        {
            if (loaded.Count(x => x[0] == n[0]) < 2 && loaded.Count(x => x[^1] == n[^1]) < 2) { loaded.Add(n); front.Add(n); }
            else back.Add(n);
        }
        return (front, back);
    }

    /// <summary>결정 6-3 만의 1~3위(2026-12-08, 규칙 2 전) — 태그(여·남·중)마다 점수순 첫 이름, 모자라면 점수순 다음 이름. 차례는 점수순.</summary>
    private static List<string> TagFirsts(IReadOnlyList<string> before, Func<string, string> tag)
    {
        var top = new[] { "female", "male", "neutral" }.Select(t => before.FirstOrDefault(n => tag(n) == t)).OfType<string>().ToList();
        top.AddRange(before.Where(n => !top.Contains(n)).Take(3 - top.Count).ToList());
        return before.Where(top.Contains).ToList();
    }

    /// <summary>새 규칙의 기대 순서 — 규칙 전 순서에서 2개씩 먼저. 무관이면 6-3 의 1~3위를 먼저 세고, 그 셋이 모두 같은 첫(끝) 음절일 때만 2개에 들지 못하는 이름을
    /// 앞에서부터 같은 태그의 2개 안 첫 이름으로 바꾼다(풀리면 멈춤).</summary>
    private static (List<string> Front, List<string> Back) Expected(IReadOnlyList<string> before, Func<string, string>? tag) => TwoEach(Mixed(before, tag));

    /// <summary>규칙 전 순서에 무관 1~3위만 손댄 차례(무관이 아니면 그대로).</summary>
    private static IReadOnlyList<string> Mixed(IReadOnlyList<string> before, Func<string, string>? tag)
    {
        if (tag == null) return before;
        var front = TwoEach(before).Front;
        var top = TagFirsts(before, tag);
        foreach (var n in top.Where(n => !front.Contains(n)).ToList())
            if (HasTriple(top) && front.FirstOrDefault(x => tag(x) == tag(n) && !top.Contains(x)) is { } next)
                top[top.IndexOf(n)] = next;
        return before.Where(top.Contains).Concat(before.Where(n => !top.Contains(n))).ToList();
    }

    /// <summary>2음절 순우리말의 기대 목록 — 열 칸씩 끊어 칸마다 다시 2개씩 먼저(앞 칸에서 못 실린 이름은 다음 칸의 후보로 남는다).</summary>
    private static List<string> TenByTen(IReadOnlyList<string> order, int count)
    {
        var left = order.ToList();
        var list = new List<string>();
        while (list.Count < count && left.Count > 0)
        {
            var (front, back) = TwoEach(left);
            foreach (var n in front.Concat(back).Take(10).ToList()) { list.Add(n); left.Remove(n); }
        }
        return list.Take(count).ToList();
    }

    private static async Task ForEachSurname(Func<string, Task> run)
    {
        var surnames = GenerationDump.AllSurnames.ToList();
        Assert.Equal(89, surnames.Count);
        await run(surnames[0]); // 첫 호출은 혼자 — 정적 자료를 다 읽은 뒤 나란히
        await Parallel.ForEachAsync(surnames.Skip(1), new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (s, _) => await run(s));
    }

    // ── 공용 함수 ───────────────────────────────────────────────────────────────

    private static readonly Func<string, string>[] Both = { SyllableSpread.First, SyllableSpread.Last };
    private static readonly Func<string, string>[] LastOnly = { SyllableSpread.Last };

    [Fact]
    public void SyllableSpread_Split_HandCases()
    {
        // 끝 음절만 — 셋째 '-주'(예주)부터 뒤로. 미룬 것끼리는 원래 차례, 개수는 그대로
        var (kept, deferred) = SyllableSpread.Split(new[] { "영주", "한주", "예주", "하은", "유주", "하승" }, LastOnly);
        Assert.Equal(new[] { "영주", "한주", "하은", "하승" }, kept);
        Assert.Equal(new[] { "예주", "유주" }, deferred);

        // 첫·끝 둘 다 — 이룸('이-' 셋째)은 미루고, 미룬 이름은 세지 않으므로 '-룸' 은 다음 아룸이 첫째다
        (kept, deferred) = SyllableSpread.Split(new[] { "이슬", "이든", "이룸", "아룸", "한룸", "새룸", "구슬", "보슬" }, Both);
        Assert.Equal(new[] { "이슬", "이든", "아룸", "한룸", "구슬" }, kept);
        Assert.Equal(new[] { "이룸", "새룸", "보슬" }, deferred);

        // 첫 음절 '하'와 끝 음절 '하'는 따로 센다
        (kept, deferred) = SyllableSpread.Split(new[] { "하늘", "하솔", "은하", "라하" }, Both);
        Assert.Equal(new[] { "하늘", "하솔", "은하", "라하" }, kept);
        Assert.Empty(deferred);

        // 이어 세기 — 앞 묶음의 '-빛' 둘이 뒤 묶음의 '-빛'을 막는다. 새로 세면 막지 않는다
        var counter = new SyllableSpread.Counter();
        SyllableSpread.Split(new[] { "누리빛", "마루빛" }, Both, counter);
        Assert.Equal(new[] { "하늘결" }, SyllableSpread.Split(new[] { "노을빛", "하늘결" }, Both, counter).Kept);
        Assert.Equal(new[] { "노을빛", "하늘결" }, SyllableSpread.Split(new[] { "노을빛", "하늘결" }, Both).Kept);

        // 미루지 않는 이름(keep) — 찼어도 싣고, 센다
        (kept, deferred) = SyllableSpread.Split(new[] { "영주", "한주", "예주", "하은", "유주" }, LastOnly, keep: n => n == "예주");
        Assert.Equal(new[] { "영주", "한주", "예주", "하은" }, kept);
        Assert.Equal(new[] { "유주" }, deferred);
        (kept, _) = SyllableSpread.Split(new[] { "예주", "영주", "한주" }, LastOnly, keep: n => n == "예주"); // 차기 전에 실린 것도 하나로 센다
        Assert.Equal(new[] { "예주", "영주" }, kept);
        (kept, deferred) = SyllableSpread.Split(new[] { "영주", "은주", "하주", "하늘", "하솔" }, Both, keep: n => n == "하주"); // '-주'가 차서 예외로 실린 하주도 '하-' 하나다
        Assert.Equal(new[] { "영주", "은주", "하주", "하늘" }, kept);
        Assert.Equal(new[] { "하솔" }, deferred);

        // 빈 목록·빈 이름·한 글자 이름(첫 = 끝)
        Assert.Empty(SyllableSpread.Split(Array.Empty<string>(), Both).Kept);
        Assert.Equal("", SyllableSpread.First(""));
        Assert.Equal("", SyllableSpread.Last(""));
        Assert.Equal(("별", "별"), (SyllableSpread.First("별"), SyllableSpread.Last("별")));
    }

    [Fact]
    public void SyllableSpread_ByPage_HandCase()
    {
        // 첫 칸(10개)에서 '이-' 셋째·넷째(이룸·이랑)를 미루고, 둘째 칸에서 다시 세어 맨 앞에 싣는다 — 목록 전체에서 한 번만 세면 이룸·이랑은 맨 끝(마루 뒤)이다
        var order = new[] { "이슬", "이든", "이룸", "이랑", "하늘", "노을", "라온", "새벽", "우람", "으뜸", "다올", "가람", "보람", "나래", "마루" };
        Assert.Equal(new[] { "이슬", "이든", "하늘", "노을", "라온", "새벽", "우람", "으뜸", "다올", "가람" }, SyllableSpread.ByPage(order, Both, 10));
        Assert.Equal(new[] { "이슬", "이든", "하늘", "노을", "라온", "새벽", "우람", "으뜸", "다올", "가람", "이룸", "이랑", "보람", "나래", "마루" }, SyllableSpread.ByPage(order, Both, 20));
        Assert.Equal(SyllableSpread.ByPage(order, Both, 20).Take(12), SyllableSpread.ByPage(order, Both, 12));

        // 2개 안의 이름이 칸을 못 채우면 미룬 이름으로 채운다 — 개수는 줄지 않는다
        Assert.Equal(new[] { "이슬", "이든", "이룸", "이랑" }, SyllableSpread.ByPage(new[] { "이슬", "이든", "이룸", "이랑" }, Both, 10));
        Assert.Empty(SyllableSpread.ByPage(Array.Empty<string>(), Both, 10));
    }

    // ── 2음절 순우리말 ──────────────────────────────────────────────────────────

    [Fact]
    public async Task PureKorean_Grid_TopTenTwoEach_OrderOnly()
    {
        // 규칙 전 순서는 사전 전체에서 다시 세운다 — 미룬 이름은 50개 안에도 안 남는 곳이 많아 결과만으로는 되돌릴 수 없다. 점수 함수는 이번에 바뀌지 않은 엔진의 것(비공개라 리플렉션)
        var engine = new PureKoreanNameEngine();
        var evaluate = typeof(PureKoreanNameEngine).GetMethod("EvaluatePronunciation", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(evaluate);
        var genderFit = PureKoreanNameEngine.DictionaryEntries.ToDictionary(e => e.Name, e => e.GenderFit, StringComparer.Ordinal);
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        int calls = 0, tripleBefore = 0, topSame = 0, topSwapped = 0;
        await ForEachSurname(async s =>
        {
            var scores = genderFit.Keys.ToDictionary(n => n, n => (int)evaluate!.Invoke(null, new object[] { s, n })!, StringComparer.Ordinal);
            foreach (var g in Genders)
            {
                var passing = PureKoreanNameEngine.DictionaryEntries
                    .Where(e => !PureKoreanNameEngine.RuntimeExcludedNames.Contains(e.Name) && (g == "none" || e.GenderFit == "neutral" || e.GenderFit == g))
                    .Where(e => PureKoreanNameEngine.RejectReason(s, e.Name, g) == null).ToList();
                foreach (var t in Tones)
                {
                    var at = $"{s}/{g}/{t}";
                    var inTone = passing.Where(e => t == "neutral" || e.ToneFit == t || e.ToneFit == "neutral").ToList();
                    if (inTone.Count < 50) problems.Add($"{at}: 톤에 맞는 이름 {inTone.Count}개 — 엔진이 톤을 푸는 조건이라 기대 순서를 다시 세워야 한다");
                    var before = inTone.Select(e => e.Name).OrderByDescending(n => scores[n]).ToList(); // 안정 정렬 — 같은 점수는 사전 차례
                    var expected = TenByTen(Mixed(before, g == "none" ? n => genderFit[n] : null), 50);
                    Interlocked.Increment(ref calls);
                    if (HasTriple(before.Take(10))) Interlocked.Increment(ref tripleBefore);
                    var tagFirsts = g == "none" ? TagFirsts(before, n => genderFit[n]) : null;
                    if (tagFirsts != null) Interlocked.Increment(ref HasTriple(tagFirsts) ? ref topSwapped : ref topSame);

                    foreach (var count in new[] { 10, 20, 30, 50 }) // 네 요청이 같은 기대 목록의 앞 N개 — 개수에 따라 앞이 바뀌지 않는다
                    {
                        var list = await engine.GenerateCandidatesAsync(s, g, t, count);
                        var names = list.Select(c => c.Name).ToList();
                        if (names.Count != count) problems.Add($"{at}: {count}개 요청에 {names.Count}개");
                        if (names[0] != before[0]) problems.Add($"{at}: 1위 {before[0]} → {names[0]}");
                        foreach (var page in names.Take(30).Chunk(10).Where(HasTriple)) problems.Add($"{at}: 열 칸에 셋 {string.Join(" ", page)}"); // 화면이 고르는 개수는 30까지
                        if (tagFirsts != null && !HasTriple(tagFirsts) && !names.Take(3).SequenceEqual(tagFirsts)) problems.Add($"{at}: 겹치지 않는 1~3위가 바뀜 {string.Join(" ", tagFirsts)} → {string.Join(" ", names.Take(3))}");
                        if (tagFirsts != null && !names.Take(3).Select(n => genderFit[n]).Order().SequenceEqual(tagFirsts.Select(n => genderFit[n]).Order())) problems.Add($"{at}: 1~3위 태그 구성이 바뀜");
                        if (!names.SequenceEqual(expected.Take(count))) problems.Add($"{at}: {count}개 차례 {string.Join(" ", names)} ≠ {string.Join(" ", expected.Take(count))}");
                        foreach (var c in list.Where(c => c.PronunciationScore != scores[c.Name])) problems.Add($"{at}: {c.Name} 점수 {scores[c.Name]} → {c.PronunciationScore}");
                    }
                }
            }
        });
        _out.WriteLine($"호출 {calls} · 규칙 전 순서라면 상위 10 에 셋 이상 {tripleBefore} · 무관 1~3위 그대로 {topSame} · 셋이 겹쳐 바뀜 {topSwapped}");
        Assert.True(problems.IsEmpty, $"{problems.Count}건: " + string.Join(" | ", problems.Take(10)));
        Assert.Equal(801, calls);
        Assert.True(tripleBefore > 400, $"격자가 규칙을 가르지 못함({tripleBefore})"); // 12/11 이 격자 661/801(기본 톤만이면 261/267)
        Assert.True(topSame > 0 && topSwapped > 0, $"무관 1~3위의 두 갈래가 다 나오지 않음({topSame}·{topSwapped})"); // 12/11 105·162
    }

    // ── 3글자 ──────────────────────────────────────────────────────────────────

    private static List<CuratedThreeSyllableEntry> CuratedFor(string type, string gender, string tone) => ThreeSyllableCuratedLoader.Entries
        .Where(e => e.NameType == type && e.Name.Length == 3
            && !(gender == "male" && e.Gender == "female") && !(gender == "female" && e.Gender == "male")
            && !(tone == "soft" && e.Tone == "strong") && !(tone == "strong" && e.Tone == "soft"))
        .ToList();

    [Fact]
    public async Task ThreeSyllable_Grid_TwoEachExceptWhereCuratedRunsOut()
    {
        // 차례 = 2개 안 큐레이션 → 미룬 큐레이션 → 폴백(2개 안 → 첫 음절 셋째 전까지 → 나머지). 폴백이 큐레이션을 앞서지 않는 계약이 먼저라,
        // 상위 10 에 셋 이상이 남는 호출은 '2개 안 큐레이션이 10개가 안 되는 곳'뿐이어야 한다
        var engine = new ThreeSyllableEngine();
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        var left = new System.Collections.Concurrent.ConcurrentBag<(string Type, int CuratedFront)>();
        int calls = 0, tripleBefore = 0, topSame = 0, topSwapped = 0;
        await ForEachSurname(async s =>
        {
            foreach (var g in Genders)
            foreach (var t in Tones)
            foreach (var type in Types)
            {
                var at = $"{s}/{g}/{t}/{type}";
                var file = CuratedFor(type, g, t).Select((e, i) => (e.Name, e.Gender, i)).ToDictionary(x => x.Name, x => (x.Gender, Order: x.i), StringComparer.Ordinal);
                var fifty = await engine.GenerateCandidatesAsync(s, g, t, type, 50);
                var names = fifty.Select(c => c.Name).ToList();
                Interlocked.Increment(ref calls);

                // 큐레이션 먼저, 큐레이션 안의 차례는 따로 센 기대와 같다(1위 포함)
                var curated = fifty.Where(c => file.ContainsKey(c.Name)).ToList();
                var curatedNames = curated.Select(c => c.Name).ToList();
                if (!names.Take(curated.Count).SequenceEqual(curatedNames)) problems.Add($"{at}: 폴백이 큐레이션보다 앞");
                var before = curated.OrderByDescending(c => c.PronunciationScore).ThenBy(c => file[c.Name].Order).Select(c => c.Name).ToList();
                if (names[0] != before[0]) problems.Add($"{at}: 1위 {before[0]} → {names[0]}");
                var (front, back) = Expected(before, g == "none" && type == "pure-korean" ? n => file[n].Gender : null);
                if (!curatedNames.SequenceEqual(front.Concat(back))) problems.Add($"{at}: 큐레이션 차례 {string.Join(" ", curatedNames)} ≠ {string.Join(" ", front.Concat(back))}");
                if (g == "none" && type == "pure-korean")
                {
                    // 6-3 의 1~3위가 서로 겹치지 않으면 그대로다 — 까닭과 잰 값은 NoneGenderTopMix 요약
                    var tagFirsts = TagFirsts(before, n => file[n].Gender);
                    if (HasTriple(tagFirsts)) Interlocked.Increment(ref topSwapped); else Interlocked.Increment(ref topSame);
                    if (!HasTriple(tagFirsts) && !names.Take(3).SequenceEqual(tagFirsts)) problems.Add($"{at}: 겹치지 않는 1~3위가 바뀜 {string.Join(" ", tagFirsts)} → {string.Join(" ", names.Take(3))}");
                    if (!names.Take(3).Select(n => file[n].Gender).Order().SequenceEqual(tagFirsts.Select(n => file[n].Gender).Order())) problems.Add($"{at}: 1~3위 태그 구성이 바뀜");
                }

                // 폴백 — 큐레이션에서 이어 센 2개 안의 이름이 먼저, 그 뒤는 폴백 안 첫 음절의 첫째·둘째, 끝으로 셋째부터. 각 묶음 안은 점수순
                var fallback = fifty.Skip(curated.Count).ToList();
                var score = fallback.ToDictionary(c => c.Name, c => c.PronunciationScore, StringComparer.Ordinal);
                var inOrder = fallback.Select(c => c.Name).ToList();
                var tier = TwoEach(fallback.OrderByDescending(c => c.PronunciationScore).Select(c => c.Name), front).Front.ToHashSet(StringComparer.Ordinal);
                var seen = new List<string>();
                var ranks = inOrder.Select(n => { int rank = tier.Contains(n) ? 0 : seen.Count(x => x[0] == n[0]) < 2 ? 1 : 2; seen.Add(n); return rank; }).ToList();
                for (int i = 1; i < inOrder.Count; i++)
                    if (ranks[i - 1] > ranks[i] || (ranks[i - 1] == ranks[i] && score[inOrder[i - 1]] < score[inOrder[i]]))
                        problems.Add($"{at}: 폴백 차례 {inOrder[i - 1]}({ranks[i - 1]}) → {inOrder[i]}({ranks[i]})");

                if (HasTriple(before.Concat(inOrder).Take(10))) Interlocked.Increment(ref tripleBefore);
                if (HasTriple(names.Take(10)))
                {
                    left.Add((type, front.Count));
                    if (front.Count >= 10) problems.Add($"{at}: 2개 안 큐레이션이 {front.Count}개인데 상위 10 에 셋 이상 — {string.Join(" ", names.Take(10))}");
                }

                foreach (var count in GenerationDump.CommonSurnames.Take(10).Contains(s) ? new[] { 10, 20, 30 } : new[] { 10 })
                {
                    var shorter = (await engine.GenerateCandidatesAsync(s, g, t, type, count)).Select(c => c.Name).ToList();
                    if (shorter.Count != count) problems.Add($"{at}: {count}개 요청에 {shorter.Count}개");
                    if (!names.Take(count).SequenceEqual(shorter)) problems.Add($"{at}: {count}개 요청이 50개 요청의 앞 {count}개와 다르다");
                }
            }
        });
        _out.WriteLine($"무관 순우리말 1~3위 그대로 {topSame} · 셋이 겹쳐 바뀜 {topSwapped}");
        _out.WriteLine($"호출 {calls} · 규칙 전 순서라면 셋 이상 {tripleBefore} · 남은 호출 {left.Count}: "
            + string.Join(" ", left.GroupBy(x => x).OrderBy(x => x.Key).Select(x => $"{x.Key.Type}(2개 안 큐레이션 {x.Key.CuratedFront}개) {x.Count()}")));
        Assert.True(problems.IsEmpty, $"{problems.Count}건: " + string.Join(" | ", problems.Take(10)));
        Assert.Equal(801 * 3, calls);
        Assert.True(tripleBefore > 1000, $"격자가 규칙을 가르지 못함({tripleBefore})"); // 12/11 따로 세운 옛 순서 1,750/2,403 → 345. 옛 엔진의 실제 출력은 1,837(옛 첫 음절 캡·1~3위 섞기까지 든 순서 — ThreeSyllableEngine 주석)
        Assert.True(topSame > 0 && topSwapped > 0, $"무관 1~3위의 두 갈래가 다 나오지 않음({topSame}·{topSwapped})"); // 12/11 262·5
    }

    [Fact]
    public async Task ThreeSyllable_None_MaleTagOnlyInDeferred_StillInTopThree()
    {
        // 사·무관·기본 톤(격자에서 하나뿐): 남자 태그 큐레이션이 모두 '셋째'다(마루빛·미르빛 '-빛', 바다솔 '-솔', 솔바람 '-람') — 2개 안에서만 고르면 1~3위에서 남자 태그가 사라진다(결정 6-3).
        // 점수순 태그 첫 후보가 노을빛·하늘빛·마루빛으로 모두 '-빛'이라 중성 자리를 나래솔로 바꾸고 마루빛은 둔다. 먼저 세어진 마루빛 대신 이슬빛이 뒤로 가 '-빛'은 그래도 둘이다
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync("사", "none", "neutral", "pure-korean", 50);
        var curated = CuratedFor("pure-korean", "none", "neutral").Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var before = list.Where(c => curated.Contains(c.Name)).OrderByDescending(c => c.PronunciationScore).ToList();
        var alone = TwoEach(before.Select(c => c.Name)).Front; // 섞기 없이 2개씩만 세면
        Assert.DoesNotContain(before, c => c.GenderTag == "male" && alone.Contains(c.Name));
        Assert.Equal("마루빛", before.First(c => c.GenderTag == "male").Name);

        var top = list.Take(10).ToList();
        Assert.Equal(new[] { "female", "male", "neutral" }, top.Take(3).Select(c => c.GenderTag).OrderBy(t => t, StringComparer.Ordinal));
        Assert.Contains("마루빛", top.Take(3).Select(c => c.Name));
        Assert.Equal(new[] { "노을빛", "마루빛" }, top.Select(c => c.Name).Where(n => n.EndsWith('빛')));
        Assert.DoesNotContain("이슬빛", top.Select(c => c.Name));
    }

    [Theory]
    // 점수순 태그 첫 후보 셋이 서로 겹치지 않는다('-빛' 둘) — 마루빛은 앞의 이슬빛까지 세면 '-빛' 셋째지만 그대로 3위다. 2개 안에서만 찾으면 점수가 훨씬 낮은 한별찬이 3위가 된다(NoneGenderTopMix 요약)
    [InlineData("신", "아라별 누리빛 마루빛")]
    [InlineData("송", "아라별 누리빛 마루빛")]
    [InlineData("석", "아라별 누리빛 마루빛")]
    // 노을빛·하늘빛·마루빛이 모두 '-빛' — 앞선 하늘빛 한 자리만 나래솔(76.4)로 바꾸면 풀린다. 둘 다 바꾸면 남자 자리가 마루빛(71.9) 대신 한별찬(56.9)이다
    [InlineData("서", "노을빛 나래솔 마루빛")]
    [InlineData("소", "노을빛 나래솔 마루빛")]
    public async Task ThreeSyllable_None_TopThree_KeepsTagFirstsUnlessAllThreeClash(string lastName, string expected)
    {
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync(lastName, "none", "neutral", "pure-korean", 10);
        Assert.Equal(expected, string.Join(" ", list.Take(3).Select(c => c.Name)));
        Assert.False(HasTriple(list.Select(c => c.Name)));
    }

    // ── /smart ─────────────────────────────────────────────────────────────────

    /// <summary>한자 이름 탭은 이 테스트와 무관하다 — 빈 결과로 대신해 격자를 빨리 돈다.</summary>
    private sealed class NoStandard : IRecommendationService
    {
        public Task<RecommendationResponseDto> CreateRecommendationAsync(CreateRecommendationRequestDto request) => Task.FromResult(new RecommendationResponseDto());
        public Task<RecommendationResponseDto?> GetRecommendationAsync(string id) => Task.FromResult<RecommendationResponseDto?>(null);
    }

    private static SmartRecommendationService Smart()
    {
        var saju = new SajuCalculationService();
        var yongshin = new YongshinCalculationService();
        var pool = new NamePoolEngine(saju);
        var scoring = new ScoringService(new AestheticEngine(), new HarmonyEngine(saju, yongshin), new RarityScoringEngine());
        var twin = new TwinNameService(new TwinNameEngine(saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        return new SmartRecommendationService(new NoStandard(), new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(), new RareSurnameEngine(),
            new ParentBasedNamingEngine(pool, new NameReversalEngine()), twin, new RequiredCharEngine(saju), new DualNameEngine(saju, yongshin));
    }

    [Fact]
    public async Task Smart_Grid_ThreeSyllableTab15_AllTypes_TwoEach()
    {
        var smart = Smart();
        var three = new ThreeSyllableEngine();
        var pure = new PureKoreanNameEngine();
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        var perType = new System.Collections.Concurrent.ConcurrentBag<(string Type, int Cards)>();
        int calls = 0, maleCalls = 0, failedWithClash = 0;
        await ForEachSurname(async s =>
        {
            foreach (var g in Genders)
            foreach (var t in Tones)
            {
                var at = $"{s}/{g}/{t}";
                var r = await smart.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
                    { LastName = s, BirthDate = "2025-03-02", Gender = g, Tone = t, IncludeCreative = false });
                Interlocked.Increment(ref calls);

                var pureTab = r.Categories.Single(c => c.Type == "pure-korean").Names.Select(n => n.Name).ToList();
                if (!pureTab.SequenceEqual((await pure.GenerateCandidatesAsync(s, g, t, 10)).Select(c => c.Name))) problems.Add($"{at}: 순우리말 탭이 엔진 10개와 다르다");

                var tab = r.Categories.Single(c => c.Type == "three-syllable").Names;
                var names = tab.Select(n => n.Name).ToList();
                if (names.Count != 15 || names.Distinct().Count() != 15) problems.Add($"{at}: 3글자 탭 {names.Count}장");
                if (HasTriple(names)) problems.Add($"{at}: 3글자 탭에 같은 첫·끝 음절 셋 — {string.Join(" ", names)}"); // 15장 전체(상위 10 도 그 안)
                for (int i = 1; i < tab.Count; i++)
                    if (tab[i - 1].Score < tab[i].Score) problems.Add($"{at}: {i + 1}위가 {i}위보다 점수가 높다");

                var parts = new List<List<ThreeSyllableCandidate>>();
                foreach (var type in Types) parts.Add(await three.GenerateCandidatesAsync(s, g, t, type, 7));
                foreach (var (type, cards) in Types.Select(type => (type, tab.Count(n => n.Tags[0] == type))))
                {
                    perType.Add((type, cards));
                    if (cards == 0) problems.Add($"{at}: {type} 0장");
                }
                // 1위 = 세 유형을 통틀어 최고점(같으면 유형 차례) — 규칙 전 탭과 같은 첫 카드
                var best = parts.SelectMany(p => p).OrderByDescending(c => Math.Round(c.PronunciationScore, 1)).First();
                if (names[0] != best.Name || tab[0].Score != Math.Round(best.PronunciationScore, 1)) problems.Add($"{at}: 1위 {best.Name} → {names[0]}");
                foreach (var n in tab)
                    if (parts.SelectMany(p => p).First(c => c.Name == n.Name).PronunciationScore is var raw && Math.Round(raw, 1) != n.Score) problems.Add($"{at}: {n.Name} 점수 {raw} → {n.Score}");
                // 유형 하나가 실패해도(나머지 14장이 모두 나온다) 탭의 #N 은 점수 순위다 — 2개 안의 이름이 모자라 채운 이름도 제 점수 자리에 선다
                for (int failed = 0; failed < Types.Length; failed++)
                {
                    var rest = SmartRecommendationService.MergeThreeSyllable(parts.Select((p, i) => i == failed ? null
                        : p.Select(c => new SmartNameCandidateDto { Name = c.Name, FullName = c.FullName, Score = Math.Round(c.PronunciationScore, 1) }).ToList()));
                    if (rest.Count != parts.Where((_, i) => i != failed).SelectMany(p => p).Select(c => c.FullName).Distinct().Count()) problems.Add($"{at}: {Types[failed]} 실패 때 {rest.Count}장");
                    if (HasTriple(rest.Select(n => n.Name))) Interlocked.Increment(ref failedWithClash);
                    for (int i = 1; i < rest.Count; i++)
                        if (rest[i - 1].Score < rest[i].Score) problems.Add($"{at}: {Types[failed]} 실패 때 {i + 1}위가 {i}위보다 점수가 높다");
                }
                // 엔진이 무관 1~3위로 올린 남자 태그 순우리말은 15장에도 남는다(결정 6-3 — 점수로만 고르면 주는 호출 수는 MergeThreeSyllable 요약)
                if (g == "none" && parts[0].Take(3).Any(c => c.GenderTag == "male"))
                {
                    Interlocked.Increment(ref maleCalls);
                    if (!parts[0].Any(c => c.GenderTag == "male" && names.Contains(c.Name))) problems.Add($"{at}: 3글자 탭에 남자 태그 순우리말 없음");
                }
            }
        });
        _out.WriteLine($"호출 {calls} · 남자 태그가 든 무관 탭 {maleCalls} · " + string.Join(" · ", perType.GroupBy(x => x.Type).Select(x => $"{x.Key} 평균 {x.Average(y => y.Cards):F2}·최소 {x.Min(y => y.Cards)}")));
        Assert.True(problems.IsEmpty, $"{problems.Count}건: " + string.Join(" | ", problems.Take(10)));
        Assert.Equal(801, calls);
        Assert.True(failedWithClash > 1000, $"실패 때 채우는 경우가 격자에 드묾({failedWithClash})");
        Assert.Equal(178, maleCalls); // 89성 × 기본·강함 톤 — 부드러움 톤은 큐레이션 순우리말에 남자 태그가 없다
    }

    [Fact]
    public void MergeThreeSyllable_HandCases()
    {
        static SmartNameCandidateDto C(string name, double score) => new() { Name = name, FullName = "김" + name, Score = score };
        static List<string> Run(params List<SmartNameCandidateDto>?[] parts) => SmartRecommendationService.MergeThreeSyllable(parts).Select(n => n.Name).ToList();

        // 유형마다 1~3위를 먼저 세고 나머지를 점수순으로 — 혼합 3위 '바람빛'(60)이 먼저 세어져 한자 4위 '고은빛'(90)이 '-빛' 셋째로 빠진다. 보이는 차례는 점수순
        var pure = new List<SmartNameCandidateDto> { C("누리빛", 80), C("나래솔", 79), C("해오름", 78) };
        var hanja = new List<SmartNameCandidateDto> { C("의진서", 95), C("태하윤", 94), C("효주아", 93), C("고은빛", 90), C("재민우", 89), C("도현수", 88), C("채원호", 87), C("민지혜", 86) };
        var mixed = new List<SmartNameCandidateDto> { C("라온하", 70), C("별찬해", 65), C("바람빛", 60), C("솔지안", 59), C("가람준", 58), C("다온율", 57) };
        Assert.Equal(new[] { "의진서", "태하윤", "효주아", "재민우", "도현수", "채원호", "민지혜", "누리빛", "나래솔", "해오름", "라온하", "별찬해", "바람빛", "솔지안", "가람준" }, Run(pure, hanja, mixed));

        // 2개 안의 이름이 15장에 모자라면 미룬 이름으로 채운다 — 거르지 않고, 채운 이름도 점수 자리에 선다('-빛' 셋째 고은빛 90 이 4위)
        Assert.Equal(new[] { "의진서", "태하윤", "효주아", "고은빛", "누리빛", "나래솔", "해오름", "라온하", "별찬해", "바람빛" }, Run(pure, hanja.Take(4).ToList(), mixed.Take(3).ToList()));

        // 실패한 유형(null)은 건너뛴다
        Assert.Equal(new[] { "누리빛", "마루빛", "나래빛", "하늘빛" }, Run(new() { C("누리빛", 80), C("마루빛", 79), C("나래빛", 78), C("하늘빛", 77) }, null, null));
        Assert.Empty(Run(null, null, null));

        // 15장까지 — 2개 안의 이름이 15개면 '-솔' 셋째(하늘솔 — 점수 99 라도)는 빠진다
        var many = Enumerable.Range(0, 15).Select(i => C($"{(char)('가' + i * 588)}나{(char)('각' + i * 588)}", 50 - i)).ToList();
        var lights = new List<SmartNameCandidateDto> { C("누리솔", 100), C("마루솔", 99.5), C("해오름", 99.2), C("하늘솔", 99) };
        var run = Run(lights, null, many);
        Assert.Equal(15, run.Count);
        Assert.Equal(new[] { "누리솔", "마루솔", "해오름" }, run.Take(3));
        Assert.DoesNotContain("하늘솔", run);
    }
}
