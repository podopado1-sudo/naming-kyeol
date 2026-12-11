using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;
using NameForm.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace NameForm.Tests;

/// <summary>
/// 2026-11-27 생성 엔진 2단계 — 특화 엔진(버그 목록 bughunt-1127):
///   rare-surname-birthdate-unused · rare-surname-score-saturated · rare-hanja-per-syllable (희귀 성씨 — 사용자 결정: 출생일을 실제로 쓴다),
///   parent-keywords-first-only (부모 기반 키워드 여러 개), three-syllable-hanja-combos-outrank (3글자 한자 조합),
///   creative-surname-tailored-missing (창의 성씨 특화), company-keyword-truncated (상호 키워드 자르기).
/// 기대값은 검사 대상 엔진 밖에서 따로 구한다 — 종합 점수는 ScoringService 를 직접 불러, 한자 옵션은 사전(FindByCharacter·GlossForReading)으로,
/// 큐레이션 여부는 큐레이션 파일(ThreeSyllableCuratedLoader)로 본다. 표본은 지어낸 값(김·이·허·남궁·봉·소, 2025-03-02).
/// </summary>
public class SpecialtyEngineFix1127Tests
{
    private static readonly SajuCalculationService Saju = new();
    private static readonly YongshinCalculationService Yongshin = new();
    private static readonly DateTime Birth = new(2025, 3, 2);

    public SpecialtyEngineFix1127Tests() => HanjaData.LoadExternalData();

    private static ScoringService NewScoring()
        => new(new AestheticEngine(), new HarmonyEngine(Saju, Yongshin), new RarityScoringEngine());

    // ═══════════════════════════════════════════════════════════════
    // 희귀 성씨 — 출생일을 실제로 쓴다(종합 점수로 매기고, 2026-12-02 부터 종합 × 0.9 + 성씨 맞닿음 × 0.1 로 정렬)
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("남궁", "none", "neutral", null)]
    [InlineData("봉", "male", "strong", null)]
    [InlineData("허", "female", "soft", "09:30")]
    [InlineData("소", "none", "neutral", "23:40")]
    public async Task Rare_FinalScore_IsSameAsEvaluate(string lastName, string gender, string tone, string? time)
    {
        // 카드 점수 = /evaluate(같은 이름·생년월일·시각·성별·톤)의 종합 점수. 배정 한자도 그 채점이 쓴 글자
        TimeSpan? birthTime = time == null ? null : TimeSpan.Parse(time, CultureInfo.InvariantCulture);
        var scoring = NewScoring();
        var engine = new RareSurnameEngine(scoring);
        var result = await engine.AnalyzeAndRecommendAsync(lastName, Birth, gender, tone, 10, birthTime);

        Assert.Equal(10, result.Candidates.Count);
        foreach (var c in result.Candidates)
        {
            var expected = await NewScoring().EvaluateAsync(c.Name, lastName, Birth, gender, tone, birthTime);
            Assert.Equal(expected.FinalScore, c.FinalScore);
            Assert.Equal(expected.AestheticScore, c.AestheticScore);
            Assert.Equal(expected.HarmonyScore, c.BirthHarmonyScore);
            var assigned = expected.AssignedHanja;
            var shown = assigned.All(h => h != null) ? string.Concat(assigned.Select(h => h!.Character)) : null;
            Assert.Equal(shown, c.Hanja);
        }
    }

    [Fact]
    public async Task Rare_Candidates_SortedByRankKey_ThenFinal_ThenHarmony()
    {
        // 2026-12-02 사용자 결정 1('추천대로' — 재정렬에 성씨 발음 조화를 섞는다): 순서 = 종합 점수 × 0.9 + 성씨 맞닿음 점수 × 0.1
        // (옛 순서는 종합 점수, 동점은 발음 조화). 성씨 맞닿음 점수의 손 계산 대조는 RareSurnameRankBlend1202Tests
        // 2026-12-08 결정 11-6 뒤로는 1~3위(출생 통계 30명 이상 먼저)와 4위부터가 각각 이 순서다 — 3위와 4위 사이는 비교하지 않는다(자리 규칙은 RareSurnameRank1208Tests)
        var result = await new RareSurnameEngine().AnalyzeAndRecommendAsync("탁", Birth, "none", "neutral", 20);
        double Key(RareSurnameCandidate c) => c.FinalScore * 0.9 + RareSurnameEngine.SurnameFitScore("탁", c.Name) * 0.1;
        Assert.Equal(20, result.Candidates.Count);
        for (int i = 1; i < result.Candidates.Count; i++)
        {
            if (i == 3) continue;
            var (a, b) = (result.Candidates[i - 1], result.Candidates[i]);
            Assert.True(Key(a) > Key(b)
                        || (Key(a) == Key(b) && (a.FinalScore > b.FinalScore || (a.FinalScore == b.FinalScore && a.HarmonyScore >= b.HarmonyScore))),
                $"{a.Name}({Key(a):F2} — {a.FinalScore}/{a.HarmonyScore}) 다음 {b.Name}({Key(b):F2} — {b.FinalScore}/{b.HarmonyScore})");
        }
    }

    [Fact]
    public async Task Rare_BirthDate_ChangesResult()
    {
        // 옛 엔진은 birthDate 를 읽지 않아 봉 · 2025-03-02 와 2020-08-20 의 결과가 글자 하나까지 같았다(성·날짜가 달라도 원준·영수·유수 … 100점)
        var engine = new RareSurnameEngine();
        var a = await engine.AnalyzeAndRecommendAsync("봉", Birth, "none", "neutral", 10);
        var b = await engine.AnalyzeAndRecommendAsync("봉", new DateTime(2020, 8, 20), "none", "neutral", 10);

        static string Key(RareSurnameAnalysis r) => string.Join(" ", r.Candidates.Select(c => $"{c.Name}:{c.FinalScore}:{c.Hanja}"));
        Assert.NotEqual(Key(a), Key(b));
    }

    [Theory]
    [InlineData("none", "neutral")]
    [InlineData("female", "neutral")]
    [InlineData("male", "strong")]
    public async Task Rare_DifferentSurnames_DifferentNameSets(string gender, string tone)
    {
        // 옛 결과: 김·봉·남궁 모두 원준·영수·유수·연수·윤정·예선·우정·아정·용준·은준(같은 순서).
        // 순서가 아니라 이름 집합으로 본다 — 1차 수정 뒤에도 김·남궁은 순서만 다른 같은 10개(9~10/10)였고 순서 비교 테스트는 그것을 통과시켰다(2026-11-27 검토).
        // 받침 있는 성 넷(ㅁ·ㅇ·ㅇ·ㄱ 받침)끼리 짝마다 겹침 6개 이하(재검토 반영 뒤 none 5·female 3·male 4 — 옛 3배·최소 30 후보에서는 김·남궁 9~10)
        var engine = new RareSurnameEngine();
        var sets = new Dictionary<string, HashSet<string>>();
        foreach (var ln in new[] { "김", "남궁", "봉", "탁" })
        {
            var r = await engine.AnalyzeAndRecommendAsync(ln, Birth, gender, tone, 10);
            Assert.Equal(10, r.Candidates.Count);
            sets[ln] = r.Candidates.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        }
        var names = sets.Keys.ToList();
        for (int i = 0; i < names.Count; i++)
        for (int j = i + 1; j < names.Count; j++)
        {
            var overlap = sets[names[i]].Intersect(sets[names[j]]).Count();
            Assert.True(overlap <= 6, $"{gender}/{tone} {names[i]}-{names[j]}: 겹침 {overlap}/10 ({string.Join(" ", sets[names[i]].Intersect(sets[names[j]]))})");
        }
    }

    [Theory]
    [InlineData("2025-03-02", "none", "neutral")]
    [InlineData("2025-03-02", "female", "soft")]
    [InlineData("2025-03-02", "male", "strong")]
    [InlineData("2025-03-02", "female", "strong")]
    [InlineData("2023-11-20", "male", "strong")]
    [InlineData("2023-11-20", "female", "strong")]
    public async Task Rare_SameSoundClassSurnames_NoLongerIdentical(string birth, string gender, string tone)
    {
        // 재검토(2026-11-27): 첫소리 음령·받침 부류가 같은 성끼리는 여전히 같은 10개였다 — 반-필(none), 김-금·봉-반·용-왕(female/soft) 10/10,
        // ㅂ·ㅍ 첫소리 + 울림소리 받침(봉·편·빈·반·범·필)·ㅇ 첫소리(용·왕·옹)·김·금·감 묶음이 서로 8~10.
        // 성씨 모음 소리(작명 스킬 10 — 같은 모음 소리 이웃 단조)를 더한 뒤: 이 12개 성 66쌍에서 같은 10개는 0, 그 네 쌍은 7 이하.
        // 남는 8~9 쌍: 편-범·용-옹은 첫소리 음령·받침 부류에 모음 소리까지 같아(ㅓ·ㅗ) 이 채점에서 소리가 같은 성이고, 빈-필도 모음 소리(ㅣ)까지 같지만
        // 받침(ㄴ·ㄹ)이 달라 이름 첫소리 ㄴ 에서만 갈린다(필나 [필라] — 아래 Rare_SameFitSurnamePairs_AreOnlyTwo),
        // 금-감(ㄱ 木 + ㅁ 받침)은 모음이 달라도 모음 항목(0~6)이 종합 점수 상위 후보(우지·동나·나우 …)를 앞쪽 120 밖으로 밀 만큼 크지 않다.
        // 2026-12-02 사용자 결정 1(순서에 성씨 맞닿음 점수를 섞는다 — RareSurnameEngine.RankKey): 종합 점수만으로 줄 세우던 bb1787c 에서 이 표의 8개 이상 겹치는 쌍은
        // 2025-03-02 none/neutral 2 · female/soft 3 · male/strong 3 · female/strong 9(빈-필 같은 10개) · 2023-11-20 male/strong 11 · female/strong 9,
        // 섞은 뒤 2 · 2 · 3 · 6 · 0 · 4. 뒤의 세 줄이 섞기 전에는 이 테스트를 통과하지 못한다(그때 기준 — 같은 10개 금지·8개 이상 쌍 6 이하·네 쌍 8 이하)
        //
        // 2026-12-08 사용자 결정 10-3(성씨 ↔ 이름 첫 글자 음령오행을 정방향만 세기) 뒤 다시 잰 값 — 8개 이상 쌍 수(괄호 = 편-범·용-옹 두 쌍을 뺀 수):
        //   바꾸기 전(64a0cf4)  2(1) · 2(0) · 1(0) · 2(1) · 2(2) · 5(4)
        //   10-3                0(0) · 5(3) · 1(0) · 3(1, 용-옹 같은 10개) · 4(3) · 7(5)
        //   + 11-6(1~3위 출생 30) 0(0) · 4(2) · 1(0) · 3(1, 용-옹 같은 10개) · 1(1) · 7(5)
        // 옛 규칙은 역방향을 상극 0.2·상생 0.85 로 따로 매겨 ㅂ·ㅍ 성의 'ㅇ·ㅎ'(土克水 역방향)을 낮추고 'ㅅ·ㅈ'(金生水 역방향)을 올렸는데, 이제 둘 다 '그 밖' 0.5 라
        // 종합이 높은 ㅇ 첫소리 이름이 水 성 여섯의 상위 10 에 함께 들어온다(첫소리 ㅇ 29.5 → 42.5%). 여성·강함 두 조합이 옛 기준을 넘어 기준을 둘로 나눴다:
        // ① 편-범·용-옹은 성씨 맞닿음 점수가 엔진이 내는 모든 첫 글자에서 같아(Rare_SameFitSurnamePairs_AreOnlyTwo) 이 채점으로는 갈리지 않는다 — 세지 않는다(같은 10개는 바꾸기 전에도 54조합
        //    (출생일 6 × 성별·톤 9) 중 8번 났고 지금도 8번이다 — 이 표에 없던 조합이었다). ② 나머지 64쌍은 같은 10개 금지 그대로, 8개 이상 쌍 5 이하(옛 기준 = 66쌍에서 6 이하).
        // 54조합 전체의 8개 이상 쌍은 153 → 175 → 159(11-6 뒤), 그 가운데 편-범·용-옹 밖은 81 → 119 → 105 로 늘었다. 66쌍 평균 겹침은 4.01 → 3.94 → 3.86
        string[] surnames = { "봉", "편", "빈", "반", "범", "필", "용", "왕", "옹", "김", "금", "감" };
        var sameSound = new HashSet<(string, string)> { ("편", "범"), ("용", "옹") };
        var birthDate = DateTime.ParseExact(birth, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var engine = new RareSurnameEngine();
        var sets = new Dictionary<string, HashSet<string>>();
        foreach (var ln in surnames)
        {
            var r = await engine.AnalyzeAndRecommendAsync(ln, birthDate, gender, tone, 10);
            Assert.Equal(10, r.Candidates.Count);
            sets[ln] = r.Candidates.Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        }
        int Overlap(string a, string b) => sets[a].Intersect(sets[b]).Count();

        var high = new List<string>();
        for (int i = 0; i < surnames.Length; i++)
        for (int j = i + 1; j < surnames.Length; j++)
        {
            if (sameSound.Contains((surnames[i], surnames[j]))) continue;
            var o = Overlap(surnames[i], surnames[j]);
            Assert.True(o <= 9, $"{birth} {gender}/{tone} {surnames[i]}-{surnames[j]}: 같은 10개");
            if (o >= 8) high.Add($"{surnames[i]}-{surnames[j]}:{o}");
        }
        // 2026-12-01 합친 뒤 잠깐 남아 있던 완화(용-왕 9 · male/strong 8개 이상 쌍 12)는 11/27 기준(네 쌍 8 이하 · 8개 이상 쌍 6 이하)으로 되돌렸다(2026-12-02).
        // 그 완화 값은 합친 직후(694a161) 측정이라 2c8017b(출생 10~19명 성별)·9e2836c(낱말 표 +1,323)를 거친 bb1787c 에서는 이미 male/strong 3 · 용-왕 5 였고,
        // 넘던 것은 이 테스트가 보지 않던 성별·톤·출생일(위 섞기 전 값)이었다.
        // 네 쌍은 소리 부류가 같고 모음 소리만 다른 성이다(반 ㅏ·필 ㅣ, 김 ㅣ·금 ㅡ, 봉 ㅗ·반 ㅏ, 용 ㅗ·왕 ㅏ 소리) — 순서에 섞은 모음 항목이 이 쌍을 가른다
        foreach (var (a, b, max) in new[] { ("반", "필", 8), ("김", "금", 8), ("봉", "반", 8), ("용", "왕", 8) })
            Assert.True(Overlap(a, b) <= max, $"{birth} {gender}/{tone} {a}-{b}: 겹침 {Overlap(a, b)}/10");
        Assert.True(high.Count <= 5, $"{birth} {gender}/{tone} 8개 이상 겹치는 쌍(편-범·용-옹 밖) {high.Count}: {string.Join(" ", high)}");
    }

    [Fact]
    public void Rare_SameFitSurnamePairs_AreOnlyTwo()
    {
        // 위 테스트가 세지 않는 두 쌍의 근거 — 성씨 맞닿음 점수는 이름 첫 글자만 보므로 초성 13(평음·거센소리) × 중성 21 로 첫 글자를 대신한다.
        // ㄹ 은 뺀다 — 생성 관문(두음 규칙)이 ㄹ 첫 글자 이름을 만들지 않는다(편라 [펼라]·범라 [범나] 로 거기서만 갈린다).
        // 편-범·용-옹은 모두 같고, 나머지 64쌍은 어딘가에서 다르다(빈-필은 받침 ㄹ 뒤 ㄴ 이 [ㄹ] 로 바뀌는 첫소리 ㄴ 에서만 갈린다 — 필나 [필라])
        string[] surnames = { "봉", "편", "빈", "반", "범", "필", "용", "왕", "옹", "김", "금", "감" };
        int[] initials = { 0, 2, 3, 6, 7, 9, 11, 12, 14, 15, 16, 17, 18 };
        var names = initials.SelectMany(i => Enumerable.Range(0, 21).Select(v => $"{(char)(0xAC00 + (i * 21 + v) * 28)}윤")).ToList();
        var same = new List<string>();
        for (int i = 0; i < surnames.Length; i++)
        for (int j = i + 1; j < surnames.Length; j++)
        {
            var differ = names.Where(n => RareSurnameEngine.SurnameFitScore(surnames[i], n) != RareSurnameEngine.SurnameFitScore(surnames[j], n)).ToList();
            if (differ.Count == 0) same.Add($"{surnames[i]}-{surnames[j]}");
            if ((surnames[i], surnames[j]) == ("빈", "필"))
                Assert.All(differ, n => Assert.InRange(n[0], '나', '닣'));
        }
        Assert.Equal(new[] { "편-범", "용-옹" }, same);
    }

    [Theory]
    [InlineData("탁", "나연", "비음화", "[탕나]", false)]   // ㄱ 받침 + ㄴ — 성씨 받침만 바뀐다
    [InlineData("탁", "민서", "비음화", "[탕민]", false)]   // ㄱ 받침 + ㅁ — 성씨 받침만
    [InlineData("국", "미기", "비음화", "[궁미]", false)]
    [InlineData("복", "나환", "비음화", "[봉나]", false)]
    [InlineData("섭", "나연", "비음화", "[섬나]", false)]   // ㅂ 받침 + ㄴ
    [InlineData("탁", "라온", "비음화", "[탕나]", true)]    // ㄱ 받침 + ㄹ — 이름 첫소리 ㄹ → ㄴ
    [InlineData("탁", "수아", "경음화", "[탁쑤]", true)]
    [InlineData("탁", "하윤", "격음화", "[타카]", true)]
    [InlineData("탁", "희정", "격음화", "[타키]", true)]    // 자음 뒤 ㅢ 는 [ㅣ](표준 발음법 제5항 다만 3 — 옛 예시 [타킈])
    [InlineData("편", "라온", "유음화", "[펼라]", false)]   // ㄴ 받침 + ㄹ — 성씨 받침만
    [InlineData("설", "나연", "유음화", "[설라]", true)]    // ㄹ 받침 + ㄴ — 이름 첫소리 ㄴ → ㄹ
    [InlineData("김", "라온", "비음화", "[김나]", true)]    // ㅁ 받침 + ㄹ — 이름 첫소리 ㄹ → ㄴ
    [InlineData("봉", "라온", "비음화", "[봉나]", true)]
    [InlineData("김", "수아", null, null, false)]           // 울림소리 받침 뒤 평음은 그대로 [김수]
    [InlineData("봉", "가온", null, null, false)]
    [InlineData("김", "나연", null, null, false)]
    [InlineData("허", "수아", null, null, false)]           // 받침 없는 성 — 공용 산식 그대로
    public void Rare_SurnameJoint_SoundChangeByFinalType(string lastName, string name, string? change, string? sound, bool nameShifts)
    {
        // 옛 산식(NamingPrinciples.EvalSurnameFlow)은 받침 유무만 봐 '박강 → 박깡'(장애음 받침의 경음화)을 받침 있는 성 모두에 매겼다.
        // 받침 종류(7종성)마다 표준 발음법의 소리 변화를 보고, 이름 첫소리가 바뀌는지(딱딱함)·성씨 받침만 바뀌는지(자연스러움)를 가른다 —
        // 1차 수정은 성씨 받침만 바뀌는 비음화(탁나 [탕나])도 경음화보다 낮게 깎아 '발음 분석'·작명 스킬 9 와 어긋났다(2026-11-27 재검토)
        var joint = JointReason(lastName, name);
        string[] changes = { "비음화", "유음화", "경음화", "격음화" };
        if (change == null)
        {
            Assert.DoesNotContain(changes, c => joint.Contains(c, StringComparison.Ordinal));
            return;
        }
        Assert.Contains(change, joint, StringComparison.Ordinal);
        Assert.Contains($"{lastName[^1]}{name[0]} → {sound}", joint, StringComparison.Ordinal);
        if (nameShifts)
        {
            Assert.Contains("이름 첫소리", joint, StringComparison.Ordinal);
            Assert.Contains("바뀜", joint, StringComparison.Ordinal);
            Assert.DoesNotContain("자연스러움", joint, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("이름 첫소리는 그대로라 자연스러움", joint, StringComparison.Ordinal);
        }
    }

    /// <summary>카드 근거의 첫 줄 = 성씨 끝소리 ↔ 이름 첫소리 연결(ScoreCandidateCore 1번 항목)</summary>
    private static string JointReason(string lastName, string name)
        => new RareSurnameEngine().ScoreCandidate(lastName, name).HarmonyReason.Split("; ")[0];

    private static string SampleName(string initial)
    {
        // 초성 + ㅏ + '윤' — 연결 판정은 이름 첫 글자의 초성만 본다
        const string initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        return $"{(char)(0xAC00 + initials.IndexOf(initial, StringComparison.Ordinal) * 21 * 28)}윤";
    }

    [Theory]
    // 2026-12-08: 발음 분석이 이름 첫소리 ㄹ 도 훑는다(PhoneticSampleInitials — 옛 문장은 ㄹ 을 '그 밖의 자음 … 소리가 바뀌지 않아 무난'에 넣어
    // 받침 ㄱ·ㄷ·ㅂ·ㅁ·ㅇ 성에서 거짓이었다 — 김라 [김나]). 장애음·ㅁ·ㅇ 받침은 ㄹ 이 바뀌는 묶음 맨 앞, ㄴ·ㄹ 받침과 받침 없는 성은 부드러운 묶음
    [InlineData("탁", "ㅇ·ㄴ·ㅁ", "ㄹ|ㅅ·ㅈ·ㄱ·ㄷ·ㅂ|ㅎ")]
    [InlineData("국", "ㅇ·ㄴ·ㅁ", "ㄹ|ㅅ·ㅈ·ㄱ·ㄷ·ㅂ|ㅎ")]
    [InlineData("설", "ㅇ·ㅁ·ㄹ", "ㄴ")]
    [InlineData("제갈", "ㅇ·ㅁ·ㄹ", "ㄴ")]
    [InlineData("김", "ㅇ·ㄴ·ㅁ", "ㄹ")]
    [InlineData("봉", "ㅇ·ㄴ·ㅁ", "ㄹ")]
    [InlineData("남궁", "ㅇ·ㄴ·ㅁ", "ㄹ")]
    [InlineData("반", "ㅇ·ㄴ·ㅁ·ㄹ", "")]
    [InlineData("허", "ㅇ·ㄴ·ㅁ·ㄹ·ㅎ", "")]
    public void Rare_PhoneticAnalysis_SameBasisAsCardReasons(string lastName, string smoothExpected, string shiftedExpected)
    {
        // 같은 화면의 '발음 분석'(PhoneticAnalysis)과 카드 근거가 같은 근거를 말한다(2026-11-27 재검토 must — 옛 문장은 받침 있는 성 모두에
        // 'ㅇ/ㄴ/ㅁ 시작이면 부드럽다'고 했는데, 1차 수정 뒤 카드는 탁미·국미·복나에 비음화 감점을 달았다. 받침 없는 성에는 '자음으로 시작하면 좋다'였는데 점수는 ㅇ 시작이 가장 높다).
        // 기대 묶음은 손으로 적은 값(받침 종류별 표준 발음) — 문장에서 읽은 묶음의 초성마다 카드 근거가 그 띠인지 엔진으로 다시 본다
        var text = new RareSurnameEngine().AnalyzePhonetics(lastName);

        var smooth = Regex.Match(text, @"이름 첫 글자가 ([ㄱ-ㅎ·]+)(?:으로|로) 시작하면 부드럽게 이어집니다");
        Assert.True(smooth.Success, text);
        Assert.Equal(smoothExpected, smooth.Groups[1].Value);

        var shiftedSentence = text.Split(". ").FirstOrDefault(s => s.Contains("바뀌어 점수를 낮게 줍니다", StringComparison.Ordinal)) ?? "";
        var shifted = string.Join("|", Regex.Matches(shiftedSentence, @"([ㄱ-ㅎ·]+)(?:으로|로) 시작하면").Select(m => m.Groups[1].Value));
        Assert.Equal(shiftedExpected, shifted);

        foreach (var ini in smooth.Groups[1].Value.Split('·'))
        {
            var joint = JointReason(lastName, SampleName(ini));
            Assert.True(joint.Contains("자연스러움", StringComparison.Ordinal) && !joint.Contains("바뀜", StringComparison.Ordinal),
                $"{lastName} + {SampleName(ini)}: 문장은 '부드럽게 이어진다', 카드는 '{joint}'");
        }
        foreach (var ini in shifted.Split('|', StringSplitOptions.RemoveEmptyEntries).SelectMany(g => g.Split('·')))
        {
            var joint = JointReason(lastName, SampleName(ini));
            Assert.True(joint.Contains("이름 첫소리", StringComparison.Ordinal) && joint.Contains("바뀜", StringComparison.Ordinal),
                $"{lastName} + {SampleName(ini)}: 문장은 '이름 첫소리가 바뀐다', 카드는 '{joint}'");
        }
        // 나머지 초성(문장의 '그 밖의 자음')은 카드도 '무난' 또는 받침 없는 성의 된소리 '딱딱함' — 소리가 바뀐다고 말하지 않는다
        // (ㄹ 포함 — 2026-12-08 전에는 ㄹ 이 문장 목록에도 이 검사에도 없어, 김·탁 + 라윤 카드의 '바뀜'과 문장의 '소리가 바뀌지 않아'가 어긋난 것을 놓쳤다)
        var listed = smooth.Groups[1].Value.Split('·').Concat(shifted.Split(new[] { '|', '·' }, StringSplitOptions.RemoveEmptyEntries)).ToHashSet();
        foreach (var ini in new[] { "ㄹ", "ㅅ", "ㅈ", "ㄱ", "ㄷ", "ㅂ", "ㅎ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㄲ", "ㄸ", "ㅃ", "ㅆ", "ㅉ" }.Where(i => !listed.Contains(i)))
        {
            var joint = JointReason(lastName, SampleName(ini));
            Assert.False(joint.Contains("바뀜", StringComparison.Ordinal) || joint.Contains("매우 자연스러움", StringComparison.Ordinal),
                $"{lastName} + {SampleName(ini)}: '{joint}'");
        }
        // 받침 없는 성: 옛 문장 '자음으로 시작하면 구분감이 생겨 좋다'는 점수(ㅇ 시작이 가장 높다)와 반대였다
        Assert.DoesNotContain("구분감", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("왕", "하윤", true)]    // ㅘ — 끝소리 ㅏ
    [InlineData("왕", "아인", true)]
    [InlineData("반", "하윤", true)]
    [InlineData("용", "소윤", true)]    // ㅛ — 끝소리 ㅗ
    [InlineData("편", "서윤", true)]    // ㅕ — 끝소리 ㅓ
    [InlineData("김", "지호", true)]
    [InlineData("필", "민서", true)]
    [InlineData("금", "은서", true)]
    [InlineData("배", "세아", true)]    // ㅐ·ㅔ
    [InlineData("왕", "서윤", false)]
    [InlineData("용", "하윤", false)]
    [InlineData("김", "금비", false)]   // ㅣ ↔ ㅡ
    [InlineData("반", "지호", false)]
    public void Rare_SurnameVowelSound_ScoredAndExplained(string lastName, string name, bool same)
    {
        // 성씨 끝 글자와 이름 첫 글자의 모음 소리가 같으면 단조롭다(작명 스킬 10 — EvalVowelMonotony 를 성과 이름 경계에, 이중 모음은 끝소리로).
        // 첫소리(음령)·받침 부류가 같은 성(반·필, 김·금, 용·왕)이 성씨 모음까지 같은 점수를 받아 같은 10개가 되던 것을 가른다
        var engine = new RareSurnameEngine();
        var reason = engine.ScoreCandidate(lastName, name).HarmonyReason;
        Assert.Equal(same, reason.Contains("모음 소리가 같아", StringComparison.Ordinal));

        // 같은 화면의 '발음 분석'도 그 모음을 말한다 — 이중 모음 성씨는 묶음 전체('ㅏ·ㅑ·ㅘ' 소리)
        var text = engine.AnalyzePhonetics(lastName);
        Assert.Contains("단조롭게 들려 점수를 조금 낮게 줍니다", text, StringComparison.Ordinal);
        if (lastName == "왕") Assert.Contains("'ㅏ·ㅑ·ㅘ' 소리", text, StringComparison.Ordinal);
        if (lastName == "김") Assert.Contains("'ㅣ·ㅟ·ㅢ' 소리", text, StringComparison.Ordinal);
        if (lastName == "금") Assert.Contains("성씨 모음 'ㅡ'와 같은 모음", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("정")]
    [InlineData("유")]
    [InlineData("하")]
    [InlineData("서")]
    public void Rare_SameVowelExamples_ExcludeSurnameSyllable(string lastName)
    {
        // 성과 같은 글자로 시작하는 이름은 생성 관문이 거른다 — '발음 분석' 모음 예시에 성씨 글자를 넣지 않는다(정 '(서·연·정 …)'이었다)
        var text = new RareSurnameEngine().AnalyzePhonetics(lastName);
        var m = System.Text.RegularExpressions.Regex.Match(text, @"\(([가-힣](?:·[가-힣])*) …\)");
        Assert.True(m.Success, text);
        Assert.DoesNotContain(lastName, m.Groups[1].Value.Split('·'));
    }

    [Fact]
    public void Rare_SameVowelSound_LowersHarmonyOnlyByThatTerm()
    {
        // 같은 이름에서 성씨 모음만 다를 때(초성·받침·음령이 같은 반 ↔ 번은 없어 범(ㅂ·ㅓ·ㅁ)과 밤(ㅂ·ㅏ·ㅁ) — 둘 다 ㅂ 水, 울림소리 받침 ㅁ):
        // 하윤은 밤(ㅏ)에서, 서윤은 범(ㅓ)에서 모음 소리가 같다 — 그쪽 점수가 낮다
        var engine = new RareSurnameEngine();
        Assert.True(engine.ScoreCandidate("밤", "하윤").HarmonyScore < engine.ScoreCandidate("범", "하윤").HarmonyScore);
        Assert.True(engine.ScoreCandidate("범", "서윤").HarmonyScore < engine.ScoreCandidate("밤", "서윤").HarmonyScore);
    }

    [Fact]
    public void Rare_SurnameJoint_SonorantFinalNotPenalizedLikeObstruent()
    {
        // 같은 이름에서 성씨 받침만 다를 때 — 울림소리 받침(김 ㅁ) 뒤 'ㄱ·ㅅ'은 소리가 바뀌지 않아, 장애음 받침(국 ㄱ — 둘 다 초성 ㄱ·음령 木)보다 낮지 않다
        var engine = new RareSurnameEngine();
        foreach (var name in new[] { "가온", "서윤", "지호" })
        {
            var sonorant = engine.ScoreCandidate("김", name).HarmonyScore;
            var obstruent = engine.ScoreCandidate("국", name).HarmonyScore;
            Assert.True(sonorant > obstruent, $"{name}: 김 {sonorant} · 국 {obstruent}");
        }
    }

    [Theory]
    [InlineData("김")]
    [InlineData("봉")]
    [InlineData("남궁")]
    [InlineData("소")]
    public async Task Rare_HarmonyScore_NotSaturated(string lastName)
    {
        // 옛 산식은 구간 점수라 상위 후보가 모두 상한(100·받침 없는 성 99·복성 98)에 닿았다 — 10개가 모두 같은 점수
        var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(lastName, Birth, "none", "neutral", 20);
        var harmony = r.Candidates.Select(c => c.HarmonyScore).ToList();
        Assert.True(harmony.Distinct().Count() >= 3, $"{lastName}: 발음 조화 {string.Join(",", harmony)}");
        Assert.True(harmony.Count(h => h >= 99) <= 2, $"{lastName}: 상한 근처 {string.Join(",", harmony)}");
        Assert.True(r.Candidates.Select(c => c.FinalScore).Distinct().Count() >= 3);
    }

    [Theory]
    [InlineData("남궁", "none")]
    [InlineData("탁", "female")]
    [InlineData("봉", "male")]
    public async Task Rare_HanjaOptions_BySyllable(string lastName, string gender)
    {
        // 옛 응답은 음절마다 3자를 평평한 목록에 이어 붙여 화면이 첫 칸(첫 음절) 하나만 보였고 두 음절의 글자가 한 줄에 섞였다
        var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(lastName, Birth, gender, "neutral", 10);
        foreach (var c in r.Candidates)
        {
            Assert.Equal(c.Name.Length, c.HanjaOptionsBySyllable.Count);
            var flat = new List<string>();
            for (int i = 0; i < c.Name.Length; i++)
            {
                var syllable = c.Name[i].ToString();
                var group = c.HanjaOptionsBySyllable[i];
                Assert.Equal(syllable, group.Syllable);
                Assert.InRange(group.Options.Count, 1, 3);
                Assert.Equal(group.Options.Count, group.Options.Select(o => o.Char).Distinct().Count());
                foreach (var o in group.Options)
                {
                    var info = HanjaData.FindByCharacter(o.Char);
                    Assert.NotNull(info);
                    Assert.True(info!.Reading == syllable || info.AlternateReadings.Contains(syllable), $"{c.Name}/{syllable}: 독음이 다른 {o.Char}");
                    Assert.False(HanjaData.IsForbiddenNameHanja(o.Char), $"불용 {o.Char}");
                    Assert.Equal(HanjaData.GlossForReading(info.Meaning, syllable), o.Gloss);
                    flat.Add($"{o.Char}({info.Meaning})");
                }
                // 첫 칸 = 카드에 보이는 배정 한자(Hanja 의 그 음절)
                if (c.Hanja != null) Assert.Equal(c.Hanja[i].ToString(), group.Options[0].Char);
            }
            // 옛 평평한 목록은 같은 글자를 같은 순서로(호환)
            Assert.Equal(flat, c.HanjaOptions);
        }
    }

    [Theory]
    [InlineData("봉", "none")]
    [InlineData("소", "male")]
    [InlineData("남궁", "female")]
    public async Task Rare_Generation_UsesCommonGate(string lastName, string gender)
    {
        // 생성 경로 공용 관문(gen-pool 의 NamingPrinciples.CompletedNameRejectReason) — 성과 같은 첫 글자·두음·생성 전용 낱말·반대 성별 등
        var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(lastName, Birth, gender, "neutral", 30);
        Assert.NotEmpty(r.Candidates);
        Assert.All(r.Candidates, c =>
            Assert.Null(NamingPrinciples.CompletedNameRejectReason(lastName, c.Name, gender)));
    }

    [Fact]
    public void Rare_ScoreCandidate_HasNoTotalScore_AndTopForDisplayOptions()
    {
        // 단독 채점(ScoreCandidate)은 종합 점수를 매기지 않는다 — 한자 옵션은 표시 순서 그대로(배정 없음)
        var c = new RareSurnameEngine().ScoreCandidate("하", "은서");
        Assert.Equal(0, c.FinalScore);
        Assert.Null(c.Hanja);
        var expected = new[] { "은", "서" }
            .SelectMany(s => HanjaSelector.TopForDisplay(s, 3).Select(h => $"{h.Character}({h.Meaning})"))
            .ToList();
        Assert.Equal(expected, c.HanjaOptions);
    }

    [Fact]
    public async Task Smart_RareTab_CarriesFinalScore_AndAssignedHanja()
    {
        // /search 특이 성씨 탭 = 같은 엔진·같은 입력. Score = 종합(옛 값은 발음 조화), 미학·조화는 그 채점의 값, 칩에는 발음 조화와 '희귀성씨'만
        var scoring = NewScoring();
        var service = BuildSmartService(scoring);
        var response = await service.GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
        {
            LastName = "봉", BirthDate = "2025-03-02", BirthTime = "09:30", Gender = "none", Tone = "neutral",
        });
        var tab = Assert.Single(response.Categories, c => c.Type == "rare-surname");
        var expected = await new RareSurnameEngine(NewScoring())
            .AnalyzeAndRecommendAsync("봉", Birth, "none", "neutral", 5, new TimeSpan(9, 30, 0));

        Assert.Equal(expected.Candidates.Select(c => c.Name), tab.Names.Select(n => n.Name));
        for (int i = 0; i < tab.Names.Count; i++)
        {
            var (n, c) = (tab.Names[i], expected.Candidates[i]);
            Assert.Equal(c.FinalScore, n.Score);
            Assert.Equal(c.AestheticScore, n.AestheticScore);
            Assert.Equal(c.BirthHarmonyScore, n.HarmonyScore);
            Assert.Equal(c.Hanja, n.Hanja);
            Assert.Equal(new[] { "희귀성씨", $"발음 조화:{c.HarmonyScore}" }, n.Tags);
            Assert.Equal($"성씨와의 발음 조화 {c.HarmonyScore}점", n.Reasons[0]);
        }
    }

    [Fact]
    public async Task Smart_CommonSurname_HasNoRareTab()
    {
        var response = await BuildSmartService(NewScoring()).GenerateSmartRecommendationsAsync(new SmartRecommendationRequestDto
        {
            LastName = "김", BirthDate = "2025-03-02", Gender = "none", Tone = "neutral",
        });
        Assert.False(response.IsRareSurname);
        Assert.Equal(1, response.RarityLevel);
        Assert.DoesNotContain(response.Categories, c => c.Type == "rare-surname");
    }

    private static SmartRecommendationService BuildSmartService(ScoringService scoring)
    {
        var pool = new NamePoolEngine(Saju);
        var parent = new ParentBasedNamingEngine(pool, new NameReversalEngine(), Saju, Yongshin);
        var recommendation = new RecommendationService(
            new InMemoryRecommendationRepository(), pool, scoring, new RankerEngine(), new ExplanationEngine(), parent,
            new DualNameEngine(Saju, Yongshin), NullLogger<RecommendationService>.Instance);
        var twin = new TwinNameService(new TwinNameEngine(Saju), scoring, new ExplanationEngine(), NullLogger<TwinNameService>.Instance);
        return new SmartRecommendationService(recommendation, new PureKoreanNameEngine(), new CreativeNamingEngine(), new ThreeSyllableEngine(),
            new RareSurnameEngine(scoring), parent, twin, new RequiredCharEngine(Saju), new DualNameEngine(Saju, Yongshin));
    }

    // ═══════════════════════════════════════════════════════════════
    // 부모 기반 — 키워드 여러 개는 낱말마다 몫
    // ═══════════════════════════════════════════════════════════════

    private static ParentBasedNamingEngine NewParent() => new(new NamePoolEngine(Saju), new NameReversalEngine(), Saju, Yongshin);

    /// <summary>카드 설명이 인용한 키워드 낱말('키워드 'X'의 뜻' / 'X'과·와 이어지는 관용구) — 뜻 방식 카드만</summary>
    private static string? QuotedMeaningWord(ParentBasedNameCandidate c)
    {
        if (c.NamingModel != ParentNamingModels.KeywordMeaning) return null;
        var m = System.Text.RegularExpressions.Regex.Match(c.Description, @"^키워드 '([^']+)'");
        return m.Success ? m.Groups[1].Value : null;
    }

    [Theory]
    [InlineData("ko-KR")]
    [InlineData("")]
    public async Task Parent_MultiKeyword_EachWordGetsShare(string culture)
    {
        // 옛 결과(김·'사랑, 희망, 빛'·2025-03-02): 15장 중 14장이 '빛' 한자(철호·명철 …), 사랑·희망 0장, 설명은 "키워드 '사랑, 희망, 빛'의 뜻을 담은"
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            var list = await NewParent().GenerateCandidatesAsync("김", null, null, null, null, "사랑, 희망, 빛", Birth, "none", "neutral");
            var byWord = list.Select(QuotedMeaningWord).Where(w => w != null).GroupBy(w => w!).ToDictionary(g => g.Key, g => g.Count());

            foreach (var word in new[] { "사랑", "희망", "빛" })
                Assert.True(byWord.GetValueOrDefault(word) >= 3, $"'{word}' 카드 {byWord.GetValueOrDefault(word)}장: {string.Join(" ", list.Select(c => c.Name))}");
            Assert.DoesNotContain(list, c => c.Description.Contains("'사랑, 희망, 빛'", StringComparison.Ordinal));
            // 낱말 차례로 한 장씩 — 앞 세 장의 뜻 카드가 세 낱말
            var firstThree = list.Select(QuotedMeaningWord).Where(w => w != null).Take(3).ToHashSet();
            Assert.Equal(new HashSet<string?> { "사랑", "희망", "빛" }, firstThree);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public async Task Parent_MultiKeyword_UnmatchedWord_IsAnnounced()
    {
        // '지혜, 건강' — '건강'은 뜻이 맞는 한자로 이름을 만들지 못한다. 옛 설명은 "키워드 '지혜, 건강'의 뜻"이라 적고 말없이 버렸다
        var list = await NewParent().GenerateCandidatesAsync("김", null, null, null, null, "지혜, 건강", Birth, "none", "neutral");
        Assert.NotEmpty(list);
        const string notice = "(키워드 '건강'은 뜻이 맞는 한자로 이름을 만들지 못했어요)";
        var noticed = list.Where(c => c.Description.Contains(notice, StringComparison.Ordinal)).ToList();
        var one = Assert.Single(noticed);
        Assert.Same(list.First(c => c.NamingModel is ParentNamingModels.KeywordMeaning or ParentNamingModels.KeywordSound), one);
        Assert.DoesNotContain(list, c => QuotedMeaningWord(c) == "건강");
        Assert.All(list.Select(QuotedMeaningWord).Where(w => w != null), w => Assert.Equal("지혜", w));
    }

    [Theory]
    [InlineData("사랑")]
    [InlineData("신의 손")]
    [InlineData("바다처럼")]
    public async Task Parent_SingleKeyword_QuotesInputAsBefore(string keyword)
    {
        // 낱말이 하나면(띄어쓰기는 한 키워드 — '신의 손') 옛 동작 그대로: 설명은 입력을 인용하고 안내는 붙지 않는다
        var list = await NewParent().GenerateCandidatesAsync("김", null, null, null, null, keyword, Birth, "none", "neutral");
        Assert.NotEmpty(list);
        Assert.All(list.Where(c => c.NamingModel is ParentNamingModels.KeywordMeaning or ParentNamingModels.KeywordSound),
            c => Assert.StartsWith($"키워드 '{keyword}'", c.Description, StringComparison.Ordinal));
        Assert.DoesNotContain(list, c => c.Description.Contains("만들지 못했어요", StringComparison.Ordinal));
    }

    // ═══════════════════════════════════════════════════════════════
    // 3글자 — 큐레이션 먼저, 조합은 뒤에서만
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// 이 요청이 받을 수 있는 큐레이션 이름 — 큐레이션 파일에서 유형이 같고 성별·톤이 반대가 아닌 3글자(엔진의 큐레이션 거르기와 같은 조건을 파일에서 따로 고른다).
    /// 파일 전체로 보면 다른 성별 큐레이션 이름을 조합이 다시 만든 것(남아 요청의 '라온하' — 여아 큐레이션)을 큐레이션으로 잘못 센다
    /// </summary>
    private static HashSet<string> CuratedNames(string type, string gender, string tone) => ThreeSyllableCuratedLoader.Entries
        .Where(e => e.NameType == type && e.Name.Length == 3
            && !(gender == "male" && e.Gender == "female") && !(gender == "female" && e.Gender == "male")
            && !(tone == "soft" && e.Tone == "strong") && !(tone == "strong" && e.Tone == "soft"))
        .Select(e => e.Name)
        .ToHashSet(StringComparer.Ordinal);

    [Theory]
    [InlineData("김", "female", "strong", "hanja")]
    [InlineData("김", "male", "strong", "hanja")]
    [InlineData("김", "male", "soft", "hanja")]
    [InlineData("이", "none", "neutral", "pure-korean")]
    [InlineData("박", "female", "soft", "mixed")]
    [InlineData("박", "male", "soft", "mixed")]    // 큐레이션이 거르기에서 빠져 10개 요청에 보충이 들어가는 조건
    [InlineData("김", "male", "soft", "mixed")]    // 캡에 걸려 미룬 조합이 30개 안에 채워지는 조건
    public async Task ThreeSyllable_MoreCount_KeepsSameTop(string lastName, string gender, string tone, string type)
    {
        // 옛 결과(김·여·강함·한자): 10개 = 윤서하·민지혜 … 큐레이션, 20개 = '김요태빈·김요태국 …' 조합 20개(큐레이션 0)
        var engine = new ThreeSyllableEngine();
        var ten = (await engine.GenerateCandidatesAsync(lastName, gender, tone, type, 10)).Select(c => c.Name).ToList();
        var twenty = (await engine.GenerateCandidatesAsync(lastName, gender, tone, type, 20)).Select(c => c.Name).ToList();
        var thirty = (await engine.GenerateCandidatesAsync(lastName, gender, tone, type, 30)).Select(c => c.Name).ToList();

        Assert.Equal(ten, twenty.Take(ten.Count));
        Assert.Equal(twenty, thirty.Take(twenty.Count));
        // 큐레이션 이름은 조합보다 늘 앞
        var curated = CuratedNames(type, gender, tone);
        var firstFallback = thirty.FindIndex(n => !curated.Contains(n));
        if (firstFallback >= 0) Assert.All(thirty.Skip(firstFallback), n => Assert.DoesNotContain(n, curated));
    }

    [Theory]
    [InlineData("김", "female", "strong")]
    [InlineData("김", "male", "strong")]
    [InlineData("김", "male", "soft")]
    [InlineData("남궁", "none", "neutral")]
    [InlineData("박", "female", "strong")]
    public async Task ThreeSyllable_HanjaFallback_PassesGates_AndFirstSyllableCap(string lastName, string gender, string tone)
    {
        // 조합 폴백: 두음 첫 음절(옛 '김룡요호') 없음, 같은 독음 반복 없음, 공용 관문 통과, 같은 첫 음절 2개까지(옛 20개 중 15개 '요')
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync(lastName, gender, tone, "hanja", 50);
        var curated = CuratedNames("hanja", gender, tone);
        var fallback = list.Where(c => !curated.Contains(c.Name)).ToList();
        Assert.NotEmpty(fallback);
        foreach (var c in fallback)
        {
            Assert.False(NamingPrinciples.ViolatesInitialDueum(c.Name[0]), $"두음: {c.Name}");
            Assert.Equal(3, c.Name.Distinct().Count());
            Assert.Null(NamingPrinciples.CommonRejectReason(lastName, c.Name));
        }
        // 첫 음절 캡은 순서의 선호 — 같은 첫 음절의 셋째부터는 캡 안의 조합(첫·둘째)이 모두 나온 뒤에만(모자랄 때 채우는 몫)
        AssertFallbackCapIsPreference(fallback.Select(c => c.Name).ToList(), $"{lastName}/{gender}/{tone}");
    }

    /// <summary>폴백 목록(순서 그대로)에서 같은 첫 음절의 셋째 이후 이름이 캡 안 이름(첫·둘째)보다 앞에 오지 않는다</summary>
    private static void AssertFallbackCapIsPreference(List<string> fallbackInOrder, string label)
    {
        var seenFirst = new Dictionary<char, int>();
        int firstOverflow = -1;
        for (int i = 0; i < fallbackInOrder.Count; i++)
        {
            var first = fallbackInOrder[i][0];
            seenFirst[first] = seenFirst.GetValueOrDefault(first) + 1;
            bool overflow = seenFirst[first] > 2;
            if (overflow && firstOverflow < 0) firstOverflow = i;
            if (!overflow && firstOverflow >= 0)
                Assert.Fail($"{label}: 캡 안 '{fallbackInOrder[i]}'({i}번)이 캡을 넘은 '{fallbackInOrder[firstOverflow]}'({firstOverflow}번) 뒤");
        }
    }

    [Theory]
    [InlineData("김", "male", "soft", "mixed", 30)]
    [InlineData("박", "male", "soft", "mixed", 20)]
    [InlineData("박", "male", "soft", "mixed", 10)]
    [InlineData("박", "female", "strong", "mixed", 30)]
    [InlineData("최", "none", "neutral", "mixed", 20)]
    [InlineData("박", "male", "soft", "pure-korean", 30)]
    [InlineData("박", "female", "strong", "pure-korean", 20)]
    [InlineData("박", "female", "strong", "hanja", 50)]
    [InlineData("최", "female", "strong", "hanja", 10)]
    public async Task ThreeSyllable_RequestedCount_IsFilled(string lastName, string gender, string tone, string type, int count)
    {
        // 1차 수정의 첫 음절 캡은 거르기라 요청보다 적게 냈다(김·혼합·남아·부드러움 30 → 25~26, 박 20 → 17, 박·한자·여아·강함 50 → 45 — 2026-11-27 검토).
        // 큐레이션이 거르기 전에 count 개 이상이면 보충하지 않던 옛 판단도 모자라게 냈다(박·혼합·남아·부드러움 10 → 7 — 같은 조건 20 은 20).
        // 캡은 순서의 선호, 보충 판단은 거르기 뒤 수 — 앞의 이름은 그대로(ThreeSyllable_MoreCount_KeepsSameTop)
        var list = await new ThreeSyllableEngine().GenerateCandidatesAsync(lastName, gender, tone, type, count);
        Assert.Equal(count, list.Count);
        Assert.Equal(count, list.Select(c => c.Name).Distinct().Count());
        var curated = CuratedNames(type, gender, tone);
        AssertFallbackCapIsPreference(list.Where(c => !curated.Contains(c.Name)).Select(c => c.Name).ToList(), $"{lastName}/{gender}/{tone}/{type}");
    }

    [Fact]
    public void ThreeSyllable_StringPrefixChecks_AreOrdinal()
    {
        // 재검토(2026-11-27 — aesthetic 갈래 neededOutside): 부정 연상 라벨 '성명조합_부정연상:' 비교가 문화권 비교(StartsWith(string))였다.
        // 지금 라벨로는 결과가 같지만 문화권 비교는 무시 문자(소프트 하이픈 U+00AD 등)를 건너뛰어 다른 글과도 맞을 수 있다 — 글자 그대로(Ordinal) 비교한다.
        // 엔진 원문에서 문자열 상수 하나만 받는 StartsWith·EndsWith 가 남지 않았는지 본다
        var src = File.ReadAllText(Path.Combine(RepoRoot(), "Application", "Engines", "ThreeSyllableEngine.cs"));
        var bare = Regex.Matches(src, @"\.(?:StartsWith|EndsWith)\(""[^""]*""\)").Select(m => m.Value).ToList();
        Assert.True(bare.Count == 0, "문화권 비교: " + string.Join(" ", bare));
        Assert.Contains("StartsWith(\"성명조합_부정연상:\", StringComparison.Ordinal)", src, StringComparison.Ordinal);
        // 문화권 비교라면 소프트 하이픈이 낀 글도 같은 머리로 본다 — Ordinal 은 보지 않는다(이 차이가 바꾼 까닭)
        Assert.False("성명조합­_부정연상:x".StartsWith("성명조합_부정연상:", StringComparison.Ordinal));
    }

    private static string RepoRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }

    // ═══════════════════════════════════════════════════════════════
    // 창의 — 성씨와 이어 읽어 낱말이 되는 이름에 먼저 자리
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("한", 3)]
    [InlineData("정", 2)]
    [InlineData("박", 1)]
    public async Task Creative_VerifiedSurnameWords_GetReservedSlots(string lastName, int atLeast)
    {
        // 옛 결과: 성 19개 × 톤 3 × 50개에서 성씨 특화 후보 0(실명 풀의 시드 지터 ×35 가 늘 이겼다)
        var list = await new CreativeNamingEngine().GenerateCandidatesAsync(lastName, "none", "neutral", 10);
        Assert.Equal(10, list.Count);
        var tailored = list.Where(c => c.SurnameTailored && CreativeNamingEngine.VerifiedSurnameWords.Contains(c.FullName)).ToList();
        Assert.True(tailored.Count >= atLeast, $"{lastName}: {string.Join(" ", list.Select(c => c.FullName))}");
        Assert.True(tailored.Count <= CreativeNamingEngine.ReservedTailoredSlots + 1);
    }

    [Fact]
    public async Task Creative_UnverifiedPatterns_AreNotPromoted()
    {
        // 표의 '김솔'·'김빛'·'김결'·'김나래'는 낱말이 아니다('단어/구절을 이룸'이라 적혀 있다) — 자리를 주지 않는다
        var list = await new CreativeNamingEngine().GenerateCandidatesAsync("김", "none", "neutral", 10);
        Assert.DoesNotContain(list, c => c.FullName is "김솔" or "김빛" or "김결" or "김나래");
        // 성씨 특화 표에 낱말이 없는 성은 예전처럼 실명 풀 — 화면 문구가 그 경우를 적는다
        Assert.All(list, c => Assert.False(c.SurnameTailored && !CreativeNamingEngine.VerifiedSurnameWords.Contains(c.FullName)));
    }

    [Fact]
    public async Task Creative_CountOne_TakesTailoredFirst()
    {
        var list = await new CreativeNamingEngine().GenerateCandidatesAsync("한", "none", "neutral", 1);
        var only = Assert.Single(list);
        Assert.True(only.SurnameTailored);
        Assert.Contains(only.FullName, CreativeNamingEngine.VerifiedSurnameWords);
    }

    // ═══════════════════════════════════════════════════════════════
    // 상호 — 3음절 이상 명사를 앞 두 글자로 자르지 않는다
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("강아지")]
    [InlineData("고양이")]
    [InlineData("오렌지")]
    // 끝 음절이 한 음절 어미와 글자가 같은 명사 — 1차 수정은 '기'·'함'을 떼어 옛 절단과 같았다('물고기' → '물고담·물고뜰' + "'물고'만 따서 썼어요")
    [InlineData("물고기")]
    [InlineData("이야기")]
    [InlineData("꽃향기")]
    [InlineData("달리기")]
    [InlineData("보물함")]
    [InlineData("잠수함")]
    [InlineData("말싸움")]
    // 재검토(2026-11-27): 상자·배 명사와 한자어가 어미처럼 잘렸다 — 보관함 → '보관'·전투함 → '전투'·최소한 → '최소'·무책임 → '무책'·아리움 → '아리'
    [InlineData("보관함")]
    [InlineData("전투함")]
    [InlineData("최소한")]
    [InlineData("무책임")]
    [InlineData("아리움")]
    public async Task Company_ThreeSyllableNoun_UsedWhole(string keyword)
    {
        // 옛 결과: '강아지' → '강아솔'·'고양이' → '고양담' + "'강아'만 따서 썼어요"
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { keyword }, "warm", "all", 0, 12);
        Assert.Contains(r.Candidates, c => c.Name.Contains(keyword, StringComparison.Ordinal));
        Assert.All(r.Candidates, c => Assert.True(!c.Name.Contains(keyword[..2], StringComparison.Ordinal) || c.Name.Contains(keyword, StringComparison.Ordinal),
            $"잘린 조각: {c.Name}"));
        Assert.DoesNotContain(r.KeywordNotices, n => n.Contains("따서 썼어요", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("pet", "따뜻한", "따뜻")]   // 하다 어근 + 한
    [InlineData("pet", "다정함", "다정")]   // 하다 어근 + 함
    [InlineData("pet", "즐거움", "즐거")]   // ㅂ 불규칙 + 움
    [InlineData("pet", "새로움", "새로")]
    [InlineData("pet", "반짝임", "반짝")]   // 받침 있는 어간 + 임(-이다)
    [InlineData("cafe", "사랑의", "사랑")]  // 명사 + 조사
    [InlineData("cafe", "정성스러운", "정성")]
    public async Task Company_InflectedKeyword_StillClipped(string industry, string keyword, string root)
    {
        // 꾸미는 말은 그대로 어미를 뗀다 — 명사 보호(물고기·보물함)가 '따뜻한담' 같은 원형 조립으로 번지지 않게
        var r = await new CompanyNamingEngine().GenerateAsync(industry, new[] { keyword }, "warm", "all", 0, 12);
        Assert.Contains(r.Candidates, c => c.Name.Contains(root, StringComparison.Ordinal));
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(keyword, StringComparison.Ordinal));
        Assert.Contains(r.KeywordNotices, n => n.Contains($"'{root}'만 따서 썼어요", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("pet", "따뜻한", "'따뜻한'은 '따뜻하다'를 꾸미는 말로 쓴 꼴이라 '따뜻'만 따서 썼어요.")]
    [InlineData("cafe", "정성스러운", "'정성스러운'은 '정성스럽다'를 꾸미는 말로 쓴 꼴이라 '정성'만 따서 썼어요.")]
    [InlineData("cafe", "향기로운", "'향기로운'은 '향기롭다'를 꾸미는 말로 쓴 꼴이라 '향기'만 따서 썼어요.")]
    [InlineData("cafe", "꽃다운", "'꽃다운'은 '꽃답다'를 꾸미는 말로 쓴 꼴이라 '꽃'만 따서 썼어요.")]
    [InlineData("cafe", "사랑하는", "'사랑하는'은 '사랑하다'를 꾸미는 말로 쓴 꼴이라 '사랑'만 따서 썼어요.")]
    [InlineData("pet", "다정함", "'다정함'은 '다정하다'의 명사형이라 '다정'만 따서 썼어요.")]
    [InlineData("pet", "즐거움", "'즐거움'은 '즐겁다'의 명사형이라 '즐거'만 따서 썼어요.")]
    [InlineData("pet", "새로움", "'새로움'은 '새롭다'의 명사형이라 '새로'만 따서 썼어요.")]
    [InlineData("pet", "반짝임", "'반짝임'은 '반짝이다'의 명사형이라 '반짝'만 따서 썼어요.")]
    [InlineData("cafe", "사랑의", "'사랑의'는 '사랑'에 조사 '의'가 붙은 말이라 '사랑'만 따서 썼어요.")]
    public async Task Company_ClippedNotice_SaysWhy(string industry, string keyword, string expected)
    {
        // 재검토(2026-11-27): 옛 안내 "'따뜻한'은 그대로 넣기엔 길어 '따뜻'만 따서 썼어요"는 세 글자 낱말을 통째로 쓰는 규칙(물고기담)과 맞지 않았다 —
        // 길어서가 아니라 활용한 꼴(꾸미는 말·명사형)이나 조사가 붙은 말이라 뗐다. 기대 문장은 손으로 적은 기본형
        var r = await new CompanyNamingEngine().GenerateAsync(industry, new[] { keyword }, "warm", "all", 0, 12);
        Assert.Contains(expected, r.KeywordNotices);
    }

    [Fact]
    public async Task Company_ClippedAndLongNotices_DoNotContradict()
    {
        // '따뜻한, 해바라기' — 한 안내는 '세 글자까지의 우리말이 들어갈 수 있어요', 다른 안내는 세 글자 '따뜻한'을 '길어' 잘랐다고 했다
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { "따뜻한", "해바라기" }, "warm", "all", 0, 12);
        var clipped = Assert.Single(r.KeywordNotices, n => n.Contains("따서 썼어요", StringComparison.Ordinal));
        Assert.DoesNotContain("길어", clipped, StringComparison.Ordinal);
        var tooLong = Assert.Single(r.KeywordNotices, n => n.Contains("해바라기", StringComparison.Ordinal));
        Assert.Contains("세 글자까지의 우리말이 들어갈 수 있어요", tooLong, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("해바라기")]
    [InlineData("바이올린")]
    public async Task Company_LongNoun_NotTruncated_Announced(string keyword)
    {
        // 어미 없는 4음절 이상 — 넣지 않고 '길어서 넣지 못했어요'(옛 '해바솔'·'바이담' + "'해바'만 따서 썼어요")
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { keyword }, "warm", "all", 0, 12);
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(keyword[..2], StringComparison.Ordinal));
        var notice = Assert.Single(r.KeywordNotices);
        Assert.Contains("길어", notice, StringComparison.Ordinal);
        Assert.Contains("넣지 못했어요", notice, StringComparison.Ordinal);
        Assert.DoesNotContain("따서 썼어요", notice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Company_Rainbow_ForbiddenSyllableJudgedOnWholeWord()
    {
        // '무지개' — 원형으로 보면 금칙어 '개'가 든다(옛 절단 '무지'는 그것을 감춰 '무지담'을 첫 자리에 앉혔다). '조화' → '화' 와 같은 안내
        var plain = await new CompanyNamingEngine().GenerateAsync("pet", Array.Empty<string>(), "warm", "all", 0, 12);
        var r = await new CompanyNamingEngine().GenerateAsync("pet", new[] { "무지개" }, "warm", "all", 0, 12);
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains("무지", StringComparison.Ordinal));
        var notice = Assert.Single(r.KeywordNotices);
        Assert.Contains("'개'", notice, StringComparison.Ordinal);
        Assert.Contains("키워드 전체를 쓰지 않았어요", notice, StringComparison.Ordinal);
        Assert.Equal(plain.Candidates.Select(c => c.Name), r.Candidates.Select(c => c.Name));
    }
}

/// <summary>POST /api/v1/recommendations/rare-surname — 출생 시각을 읽고 음절별 한자·종합 점수를 싣는다(Program.cs 그대로 띄움)</summary>
public class RareSurnameApiFix1127Tests : IClassFixture<RateLimitAppFactory>
{
    private readonly RateLimitAppFactory _factory;
    public RareSurnameApiFix1127Tests(RateLimitAppFactory factory) => _factory = factory;

    [Fact]
    public async Task RareSurname_Response_HasFinalScoreAndHanjaBySyllable_UsingBirthTime()
    {
        HanjaData.LoadExternalData();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "203.0.113.201");
        var res = await client.PostAsJsonAsync("/api/v1/recommendations/rare-surname", new
        {
            lastName = "남궁", birthDate = "2025-03-02", birthTime = "23:40", gender = "Female", tone = "Soft", count = 5,
        });
        Assert.Equal(200, (int)res.StatusCode);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var candidates = doc.RootElement.GetProperty("candidates");
        Assert.Equal(5, candidates.GetArrayLength());

        var scoring = new ScoringService(new AestheticEngine(),
            new HarmonyEngine(new SajuCalculationService(), new YongshinCalculationService()), new RarityScoringEngine());
        foreach (var c in candidates.EnumerateArray())
        {
            var name = c.GetProperty("name").GetString()!;
            var bySyllable = c.GetProperty("hanjaOptionsBySyllable");
            Assert.Equal(name.Length, bySyllable.GetArrayLength());
            var first = bySyllable[0].GetProperty("options")[0];
            Assert.False(string.IsNullOrEmpty(first.GetProperty("char").GetString()));
            Assert.True(first.TryGetProperty("gloss", out _));
            Assert.Equal(name[0].ToString(), bySyllable[0].GetProperty("syllable").GetString());
            Assert.True(c.GetProperty("hanjaOptions").GetArrayLength() > 0); // 옛 평평한 목록도 그대로

            // 출생 시각 23:40 을 그대로 썼다(옛 컨트롤러는 BirthTime 을 읽지 않았다) — /evaluate 와 같은 값
            var expected = await scoring.EvaluateAsync(name, "남궁", new DateTime(2025, 3, 2), "female", "soft", new TimeSpan(23, 40, 0));
            Assert.Equal(expected.FinalScore, c.GetProperty("finalScore").GetInt32());
            Assert.Equal(expected.HarmonyScore, c.GetProperty("birthHarmonyScore").GetInt32());
        }
    }
}
