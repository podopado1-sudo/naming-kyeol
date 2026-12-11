using System.Text.RegularExpressions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Tests;

/// <summary>
/// 결과지 풀이 문장(2026-12-08 — 인계 §3 5번 '결과지 풀이 보강', <see cref="ScoreExplain"/>) 회귀.
/// 문장에 적힌 숫자가 그 행의 점수와 같은지를 이름 격자로 대조한다 — 기대값은 문장에서 숫자를 뽑아 산식(배점표)으로 다시 셈한 것이고,
/// 엔진이 넘긴 중간값을 쓰지 않는다. 점수 자체가 그대로인지는 기존 고정 테스트(HarmonyAutoPathPinTests · NameSeo_AestheticScores_MatchEngine 등)가 본다.
/// </summary>
public class ScoreExplain1208Tests
{
    private readonly SajuCalculationService _saju = new();
    private readonly YongshinCalculationService _yongshin = new();

    public ScoreExplain1208Tests()
    {
        HanjaData.LoadExternalData();
    }

    private NameEvaluationService CreateEvaluationService() => new(
        new ScoringService(new AestheticEngine(), new HarmonyEngine(_saju, _yongshin), new RarityScoringEngine()),
        new ExplanationEngine());

    // 외자·2음절·3음절·4음절, 받침 많은 이름, 같은 첫소리(나나), 딱딱한 첫소리 잇기(태균), 유행 이름(서윤·하준),
    // 옛 세대 끝 글자(영자·순자), 한자가 없는 음절(봄·쁨 — 빛나는 한 음절만), 낱말 이름(사과), 소망형(복남)
    private static readonly string[] Names =
    {
        "윤", "별", "서윤", "민준", "하준", "지우", "하늘", "나나", "태균", "영자", "순자", "철수", "복남", "사과",
        "봄", "쁨쁨", "빛나", "예린", "한결", "가온", "서하윤", "가온누리", "꽃님",
    };

    private static readonly string[] LastNames = { "김", "이", "남궁", "허" };
    private static readonly DateTime?[] BirthDates = { null, new DateTime(2024, 3, 15), new DateTime(1975, 6, 1) };
    private static readonly string[] Genders = { "male", "female", "none" };
    private static readonly string[] Tones = { "neutral", "soft", "strong" };

    private static IEnumerable<(string Name, string Last, DateTime? Birth, string Gender, string Tone)> Grid()
    {
        int i = 0;
        foreach (var name in Names)
            foreach (var birth in BirthDates)
                foreach (var gender in Genders)
                {
                    // 성·톤은 돌려 가며(격자 크기를 줄이되 모든 값이 여러 이름에 걸리게)
                    yield return (name, LastNames[i % LastNames.Length], birth, gender, Tones[i % Tones.Length]);
                    i++;
                }
    }

    private static int Int(Match m, string group) => int.Parse(m.Groups[group].Value);

    [Fact]
    public async Task Explain_EveryRowHasSentence_AndNumbersMatchScores()
    {
        var service = CreateEvaluationService();
        int checkedRows = 0;
        // 문장 꼴마다 실제로 대조한 횟수 — 정규식이 아무것도 잡지 못해 단언이 비는 것을 막는다
        int feChains = 0, strokeSums = 0, strokeAssumed = 0, peLinks = 0, suriPoints = 0, generationFits = 0, penalties = 0, noHanja = 0;

        foreach (var (name, last, birth, gender, tone) in Grid())
        {
            var r = await service.EvaluateNameAsync(name, last, birth, gender, tone);
            string ctx = $"{last}{name} {birth:yyyy-MM-dd} {gender} {tone}";
            var a = r.Aesthetic;
            var h = r.Harmony;

            // ── 문장이 빠진 행이 없다(조화는 출생일이 있을 때만 매기고 화면도 그때만 그린다 — 없으면 문장도 없다) ──
            var harmonyRows = new[]
            {
                ("자원오행 보완", h.Explain.FiveElement), ("획수 조화", h.Explain.ResourceElement), ("음양", h.Explain.YinYang),
                ("발음오행", h.Explain.PronunciationElement), ("수리", h.Explain.SuriSagyeok),
            };
            foreach (var (row, text) in new[]
            {
                ("발음", a.Explain.Pronunciation), ("리듬", a.Explain.Rhythm), ("음절", a.Explain.Syllable),
                ("세대 중립", a.Explain.Neutrality), ("의미", a.Explain.Meaning),
            }.Concat(birth.HasValue ? harmonyRows : Array.Empty<(string, string?)>()))
                Assert.False(string.IsNullOrWhiteSpace(text), $"{ctx}: {row} 풀이 없음");
            if (!birth.HasValue)
                Assert.All(harmonyRows, row => Assert.Null(row.Item2));

            // ── 미학 ──
            // 발음: 받침 수 × 10 + (글자 수 − 2) × 5 를 100 에서 뺀 원점수 ×0.3 — 문장이 센 받침 수로 다시 셈
            int finals = Regex.Matches(a.Explain.Pronunciation!, "‘.’의 [ㄱ-ㅎ]+").Count;
            int pronRaw = Math.Clamp(100 - 10 * finals - 5 * (name.Length - 2), 0, 100);
            Assert.True((int)(pronRaw * 0.3) == a.Pronunciation, $"{ctx}: 발음 받침 {finals}개 → {(int)(pronRaw * 0.3)} ≠ {a.Pronunciation}");
            Assert.Equal(name.Length >= 3, a.Explain.Pronunciation!.Contains("두 글자보다 길어"));
            Assert.Equal(name.Length == 1, a.Explain.Pronunciation!.Contains("외자는 글자가 하나라"));

            // 리듬: 외자는 점수를 그대로 적고, 만점이라 말하면 막대 만점과 같다
            if (name.Length == 1)
                Assert.Contains($"({a.Rhythm}점)", a.Explain.Rhythm);
            else if (a.Explain.Rhythm!.Contains("만점이에요"))
                Assert.Equal(a.RhythmMax, a.Rhythm);

            // 음절
            if (name.Length == 2)
            {
                Assert.Equal(15, a.Syllable);
                Assert.Contains("만점", a.Explain.Syllable);
            }
            else
                Assert.Contains($"{a.Syllable}점이에요", a.Explain.Syllable);

            // 세대 중립: 단계 점수 ± 세대 보정 = 행 점수
            var nm = Regex.Match(a.Explain.Neutrality!, @"(?<b>\d+)점이에요\.");
            Assert.True(nm.Success, $"{ctx}: 세대 중립 단계 점수 없음 — {a.Explain.Neutrality}");
            int neutral = Int(nm, "b");
            var plus = Regex.Match(a.Explain.Neutrality!, @"(?<d>\d+)점을 더했어요");
            var minus = Regex.Match(a.Explain.Neutrality!, @"(?<d>\d+)점을 덜었어요");
            if (plus.Success || minus.Success) generationFits++;
            if (plus.Success) neutral += Int(plus, "d");
            if (minus.Success) neutral -= Int(minus, "d");
            Assert.True(neutral == a.Neutrality, $"{ctx}: 세대 중립 문장 {neutral} ≠ {a.Neutrality} — {a.Explain.Neutrality}");
            Assert.Contains(Regex.Match(a.Explain.Neutrality!, @"\d+점이에요").Value.Replace("점이에요", ""),
                new[] { "3", "6", "7", "10", "12", "15" }); // 원점수 20·40·50·70·85·100 ×0.15

            // 감점: 항목 합 = 감점 행
            if (a.Penalty == 0)
                Assert.Null(a.Explain.Penalty);
            else
            {
                Assert.NotNull(a.Explain.Penalty);
                penalties++;
                var items = Regex.Matches(a.Explain.Penalty!, @"(?<!\d)(?<!모두 )(?<p>\d+)점(?= ·|,|을)").Select(m => Int(m, "p")).ToList();
                Assert.True(items.Sum() == a.Penalty, $"{ctx}: 감점 항목 합 {items.Sum()} ≠ {a.Penalty} — {a.Explain.Penalty}");
                var total = Regex.Match(a.Explain.Penalty!, @"모두 (?<t>\d+)점");
                if (total.Success) Assert.Equal(a.Penalty, Int(total, "t"));
            }

            // 톤: 중립 톤에는 문장이 없다
            if (tone == "neutral") Assert.Null(a.Explain.Tone);
            if (a.ToneBonus != 0) Assert.NotNull(a.Explain.Tone);

            // ── 조화 ──
            if (!birth.HasValue)
            {
                checkedRows++;
                continue;
            }
            // 자원오행 보완: 기준 50 + 가감 = 합, 0~100 으로 맞춘 값 ×0.3 = 행 점수
            string fe = h.Explain.FiveElement!;
            Assert.EndsWith($"{h.FiveElement}점이에요.", fe);
            var chain = Regex.Match(fe, @"기준 50 (?<c>.+?) = (?<s>\d+)(\(0~100으로 맞춰 (?<r>\d+)\))? →");
            if (fe.Contains("배정할 한자가 없어")) noHanja++;
            if (chain.Success)
            {
                feChains++;
                int sum = 50 + Regex.Matches(chain.Groups["c"].Value, @"(?<sign>[+−]) [^+−]+? (?<v>\d+)(?= [+−]|$)")
                    .Sum(m => (m.Groups["sign"].Value == "+" ? 1 : -1) * Int(m, "v"));
                Assert.True(sum == Int(chain, "s"), $"{ctx}: 자원오행 가감 합 {sum} — {fe}");
                int raw = chain.Groups["r"].Success ? Int(chain, "r") : sum;
                Assert.Equal(Math.Clamp(sum, 0, 100), raw);
                Assert.True((int)(raw * 0.3) == h.FiveElement, $"{ctx}: 자원오행 {raw}×0.3 ≠ {h.FiveElement} — {fe}");
            }
            else if (fe.Contains("기준 50 그대로"))
                Assert.Equal(15, h.FiveElement);

            // 획수 조화: 앞 두 글자 획수 합 → 구간 점수(×0.2), 모르는 획수가 있으면 ×0.75
            string st = h.Explain.ResourceElement!;
            Assert.Contains($"{h.ResourceElement}점이에요", st);
            var sm = Regex.Match(st, @"= (?<t>\d+)획이라 (?<b>\d+)점");
            if (sm.Success)
            {
                int total = Int(sm, "t");
                strokeSums++;
                if (st.Contains("획수를 몰라")) strokeAssumed++;
                // 항마다 첫 'N획'(모르는 글자는 '‘빛’ 5획(획수를 몰라 5획으로 셈)' — 괄호 안 숫자는 같은 값)
                var strokes = st[..sm.Index].Split(" + ").Select(t => Int(Regex.Match(t, @"(?<n>\d+)획"), "n")).ToList();
                Assert.Equal(2, strokes.Count);
                Assert.Equal(total, strokes.Sum());
                int band = (int)(FortuneUtils.EvaluateStrokeCount(strokes[0], strokes[1]) * 0.2);
                Assert.Equal(band, Int(sm, "b"));
                int expected = st.Contains("0.75를 곱해") ? (int)Math.Round(band * 0.75) : band;
                Assert.True(expected == h.ResourceElement, $"{ctx}: 획수 조화 {expected} ≠ {h.ResourceElement} — {st}");
            }

            // 음양: 만점이라 말하면 10, 아니면 점수를 적는다
            string yy = h.Explain.YinYang!;
            if (yy.Contains("만점이에요")) Assert.Equal(10, h.YinYang);
            else Assert.Contains($"{h.YinYang}점이에요", yy);
            var yyItems = Regex.Matches(yy, @"(?<n>\d+)획 (?<y>[陰陽])");
            foreach (Match m in yyItems)
                Assert.Equal(Int(m, "n") % 2 == 1 ? "陽" : "陰", m.Groups["y"].Value);

            // 발음오행: 이음 점수의 평균(+ 모두 상생이면 10) ×0.25 = 행 점수
            string pe = h.Explain.PronunciationElement!;
            Assert.Contains($"{h.PronunciationElement}점이에요", pe);
            var links = Regex.Matches(pe, @"→[^ ]+ (?<v>\d+)\(").Select(m => Int(m, "v")).ToList();
            if (links.Count > 0)
            {
                // 사슬 = 성씨 끝 글자 + 이름이라 이음 수는 이름 글자 수와 같다(복성 남궁도 — 2026-12-08 결정 10-2)
                Assert.Equal(name.Length, links.Count);
                Assert.StartsWith(last.Length > 1 ? $"성씨 끝 글자와 이름의 첫소리 오행을 이으면 {last[^1]} " : $"성과 이름의 첫소리 오행을 이으면 {last} ", pe);
                peLinks++;
                double avg = links.Average();
                if (pe.Contains("모두 상생")) avg = Math.Min(100, avg + 10);
                Assert.Equal(Math.Clamp((int)(avg * 0.25), 0, 25), h.PronunciationElement);
            }

            // 수리: 네 격 분류 합 /16 → ×15/16 반올림
            string su = h.Explain.SuriSagyeok!;
            Assert.Contains($"{h.SuriSagyeok}점", su);
            var pm = Regex.Match(su, @"(?<p>\d+)/16");
            if (pm.Success) suriPoints++;
            if (pm.Success) Assert.Equal((int)Math.Round(Int(pm, "p") * (15.0 / 16.0)), h.SuriSagyeok);

            checkedRows++;
        }

        Assert.Equal(Names.Length * BirthDates.Length * Genders.Length, checkedRows);
        Assert.True(feChains > 0 && strokeSums > 0 && strokeAssumed > 0 && peLinks > 0 && suriPoints > 0 && generationFits > 0 && penalties > 0 && noHanja > 0,
            $"대조 횟수 — 자원오행 {feChains} · 획수 {strokeSums}(모름 {strokeAssumed}) · 발음오행 {peLinks} · 수리 {suriPoints} · 세대 보정 {generationFits} · 감점 {penalties} · 한자 없음 {noHanja}");
    }

    /// <summary>리듬 원점수 = 70 + 경계별 가감(같은 첫소리 −20 · 딱딱한 첫소리 잇기 −25 · 받침 없이 자음 첫소리로 이어짐 +5) — 옛 산식을 테스트 안에서 따로 셈</summary>
    [Theory]
    [InlineData("서윤")]
    [InlineData("민준")]
    [InlineData("나나")]
    [InlineData("태균")]
    [InlineData("차키")]
    [InlineData("가온누리")]
    [InlineData("하늘빛")]
    [InlineData("윤")]
    public void RhythmBoundaries_SumMatchesRhythmScore(string name)
    {
        var strong = NegativePatternLoader.Data.StrongPlosives;
        int raw = 70;
        for (int i = 0; i < name.Length - 1; i++)
        {
            var (i1, _, f1) = KoreanUtils.Decompose(name[i]);
            var (i2, _, _) = KoreanUtils.Decompose(name[i + 1]);
            if (i1 == i2 && i1 != "ㅇ") raw -= NegativePatternLoader.Data.SameConsonantRepetitionPenalty;
            if (strong.Contains(i1) && strong.Contains(i2)) raw -= NegativePatternLoader.Data.ConsecutiveStrongPlosivesPenalty;
            if (f1 == "" && i2 != "ㅇ") raw += 5;
        }
        int expected = name.Length < 2 ? 50 : Math.Clamp(raw, 0, 100);
        Assert.Equal(expected, KoreanUtils.EvaluateRhythm(name));
        Assert.Equal(Math.Max(0, name.Length - 1), KoreanUtils.RhythmBoundaries(name).Count);
    }

    [Fact]
    public void BadStrokeTotals_SameAsFortuneUtils()
    {
        for (int total = 2; total <= 120; total++)
            Assert.Equal(FortuneUtils.EvaluateStrokeCount(1, total - 1) == 30, ScoreExplain.BadStrokeTotals.Contains(total));
    }

    [Fact]
    public void Josa_FollowsBatchim()
    {
        // ‘윤’이(받침) · ‘서’는(받침 없음) · ㄹ로 / ㄴ으로
        Assert.Contains("‘서’ 뒤의 ‘윤’이 소리 없는 ㅇ으로", ScoreExplain.Rhythm("서윤", 18, 18));
        Assert.Contains("‘윤’이 받침(ㄴ)으로 끝나", ScoreExplain.Rhythm("윤서", 17, 18));
        Assert.Contains("‘서’는 받침 없이 끝나", ScoreExplain.Rhythm("서하", 18, 18));
        Assert.Contains("같은 첫소리 ㄹ로", ScoreExplain.Rhythm("라리", 13, 18));
        Assert.Contains("같은 첫소리 ㄴ으로", ScoreExplain.Rhythm("나나", 13, 18));
        Assert.Contains("‘하’와 ‘하’가 같은 첫소리 ㅎ으로", ScoreExplain.Rhythm("하하", 13, 18));
        Assert.Contains("‘민’과 ‘문’이 같은 첫소리 ㅁ으로", ScoreExplain.Rhythm("민문", 7, 18));

        // 오행 서술격 — 木 목·金 금 '이에요', 火 화·土 토·水 수 '예요'
        Assert.Contains("倫 木이에요", ScoreExplain.FiveElement(("書 火 · 倫 木", "木"), Array.Empty<(string, int)>(), 50, 15));
        Assert.Contains("倫 火예요", ScoreExplain.FiveElement(("書 木 · 倫 火", "火"), Array.Empty<(string, int)>(), 50, 15));
        Assert.Contains("金이에요", ScoreExplain.PronunciationElement("김윤", new[] { "木", "金" }, new[] { 20 }, false, 5));
        Assert.Contains("水예요", ScoreExplain.PronunciationElement("김미", new[] { "木", "水" }, new[] { 55 }, false, 13));

        // 받침 수 서술격 — 하나예요 · 둘이에요
        Assert.Contains("하나예요", ScoreExplain.Pronunciation("서윤"));
        Assert.Contains("둘이에요", ScoreExplain.Pronunciation("민준"));
        Assert.Contains("받침이 없어", ScoreExplain.Pronunciation("서하"));
    }

    /// <summary>문구 규칙 — 길흉 단정·사람 검수 주장이 없다</summary>
    [Fact]
    public void Sentences_NoFortuneVerdictOrHumanReviewClaim()
    {
        var samples = new List<string>
        {
            ScoreExplain.Suri(12, 11), ScoreExplain.SuriSkipped(7), ScoreExplain.NoHanjaDefault(false, 14), ScoreExplain.NoHanjaDefault(true, 14),
            ScoreExplain.Strokes(new[] { ('서', (string?)"書", 10, false), ('윤', (string?)"潤", 16, false) }, 2, 16, 16),
            ScoreExplain.Strokes(new[] { ('서', (string?)"書", 10, false), ('봄', (string?)null, 5, true) }, 3, 16, 12),
            ScoreExplain.FiveElement(("書 火", "火"), new[] { ("용신 火", 30), ("기신 水", -25) }, 55, 16),
            ScoreExplain.FiveElementDefault(true, 15), ScoreExplain.FiveElementDefault(false, 18),
            ScoreExplain.YinYang(new[] { ("書", 10, "陰"), ("潤", 16, "陰") }, 2, 0, 5),
        };
        foreach (var s in samples)
        {
            Assert.DoesNotMatch("대길|대흉|흉하|불길|운명|작명가|전문가|검수|감수", s);
            Assert.EndsWith(".", s.TrimEnd());
        }
    }
}
