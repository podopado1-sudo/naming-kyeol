using System.Text.RegularExpressions;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Utils;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 음운 노트·희귀 성씨 발음 문장(nq1208 phono 갈래 — 근거 verify/PHONO 항목 2·completeness C2·C3·C4).
///   ① 3글자 음운 노트: 받침 ㅁ + ㄹ 이 r_initial_after_final 에 빠져 김라온하 [김나온하]에는 안내가 없고 박라온하 [방나온하]에는 있었다.
///   ② 희귀 성씨 '발음 분석': 이름 첫소리 표본에 ㄹ 이 없어 끝 문장 '그 밖의 자음으로 시작하면 소리가 바뀌지 않아 무난합니다'가
///      ㄹ 까지 덮었다 — 같은 표(JointRule)가 받침 ㄱ·ㄷ·ㅂ·ㅁ·ㅇ 뒤 ㄹ 을 [ㄴ]으로 바뀐다고 매기는데(김라 → [김나]).
/// 기대값은 손으로 적은 표(성씨 받침 종류 · 표준 발음)다 — 엔진의 표(JointRule·Example)를 부르지 않는다.
/// </summary>
public class PhonoNotes1208Tests
{
    // ═══════════════════════════════════════════════════════════════
    // ② 희귀 성씨 발음 분석 — ㄹ 로 시작하는 이름
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    // 받침 ㄱ·ㅂ(장애음) — 성씨 받침도 콧소리, 이름 첫소리 ㄹ → ㄴ (제19항 붙임)
    [InlineData("탁", "탁라 → [탕나]")]
    [InlineData("국", "국라 → [궁나]")]
    [InlineData("박", "박라 → [방나]")]
    [InlineData("옥", "옥라 → [옹나]")]
    [InlineData("섭", "섭라 → [섬나]")]
    // 받침 ㅁ·ㅇ — 이름 첫소리 ㄹ → ㄴ (제19항 본문)
    [InlineData("김", "김라 → [김나]")]
    [InlineData("감", "감라 → [감나]")]
    [InlineData("봉", "봉라 → [봉나]")]
    [InlineData("용", "용라 → [용나]")]
    [InlineData("경", "경라 → [경나]")]
    [InlineData("정", "정라 → [정나]")]
    [InlineData("남궁", "궁라 → [궁나]")]
    [InlineData("사공", "공라 → [공나]")]
    public void Rare_Phonetics_RieulAfterObstruentOrNasalFinal_SaysNameSoundChanges(string surname, string example)
    {
        var text = new RareSurnameEngine().AnalyzePhonetics(surname);

        // ㄹ 은 '이름 첫소리가 바뀌는' 묶음의 첫 묶음으로 나온다(표본 순서 ㅇ·ㄴ·ㅁ·ㄹ·ㅅ… — 장애음 받침은 그 뒤에 된소리·거센소리 묶음)
        Assert.Contains($"ㄹ로 시작하면 이름 첫소리가 'ㄴ'으로({example})", text, StringComparison.Ordinal);
        // 부드러운 묶음에는 ㄹ 이 없다
        Assert.DoesNotContain("ㄹ", SmoothList(text));
        // 끝 문장 '그 밖의 자음 … 소리가 바뀌지 않아'는 남는다(ㅊ·ㅋ·ㅌ·ㅍ·된소리는 받침 뒤에서도 소리 그대로)
        Assert.Contains("그 밖의 자음으로 시작하면 소리가 바뀌지 않아 무난합니다.", text, StringComparison.Ordinal);
    }

    [Theory]
    // 받침 ㄴ — 성씨 받침만 ㄹ 로(유음화), 이름 첫소리 ㄹ 은 그대로
    [InlineData("편", "편라 → [펼라]")]
    [InlineData("은", "은라 → [을라]")]
    [InlineData("빈", "빈라 → [빌라]")]
    [InlineData("반", "반라 → [발라]")]
    [InlineData("서문", "문라 → [물라]")]
    public void Rare_Phonetics_RieulAfterNieunFinal_SaysOnlySurnameFinalChanges(string surname, string example)
    {
        var text = new RareSurnameEngine().AnalyzePhonetics(surname);

        Assert.Contains("ㄹ", SmoothList(text));
        Assert.Contains($"ㄹ 앞에서는 받침만 'ㄹ'로 바뀌어({example}) 이름 소리는 그대로예요", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ㄹ로 시작하면 이름 첫소리가", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("설")]     // 받침 ㄹ + ㄹ — 설라 [설라], 소리 그대로
    [InlineData("필")]
    [InlineData("제갈")]   // 끝 글자 '갈' — 받침 ㄹ
    [InlineData("표")]     // 받침 없음 — 표라 [표라]
    [InlineData("피")]
    [InlineData("두")]
    [InlineData("황보")]
    [InlineData("선우")]
    [InlineData("독고")]
    public void Rare_Phonetics_RieulAfterLiquidOrNoFinal_IsSmoothWithoutSoundChange(string surname)
    {
        var text = new RareSurnameEngine().AnalyzePhonetics(surname);

        Assert.Contains("ㄹ", SmoothList(text));
        // ㄹ 에 대해 소리가 바뀐다는 예시를 적지 않는다(예시는 '…라 → [' 꼴)
        Assert.DoesNotMatch(new Regex($"{Regex.Escape(surname[^1].ToString())}라 → \\["), text);
        Assert.DoesNotContain("ㄹ로 시작하면 이름 첫소리가", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("김")] [InlineData("탁")] [InlineData("봉")] [InlineData("남궁")] [InlineData("편")]
    [InlineData("설")] [InlineData("표")] [InlineData("제갈")] [InlineData("사공")] [InlineData("서문")]
    public void Rare_Phonetics_EveryInitialIsNamedOrTrulyUnchanged(string surname)
    {
        // '그 밖의 자음'이 덮는 초성은 문장 어디에도 이름이 없는 초성이다 — 첫소리 열아홉 가운데 ㄹ 은 늘 어느 묶음에 이름으로 나온다
        var text = new RareSurnameEngine().AnalyzePhonetics(surname);
        var named = Regex.Matches(text, @"([ㄱ-ㅎ](?:·[ㄱ-ㅎ])*)(?:으로|로) 시작하면")
            .SelectMany(m => m.Groups[1].Value.Split('·'))
            .ToHashSet();
        Assert.Contains("ㄹ", named);
    }

    /// <summary>'이름 첫 글자가 ㅇ·ㄴ·ㅁ…으로 시작하면 부드럽게 이어집니다'의 초성 목록(없으면 빈 목록)</summary>
    private static string[] SmoothList(string text)
    {
        var m = Regex.Match(text, @"이름 첫 글자가 ([ㄱ-ㅎ·]+)(?:으로|로) 시작하면 부드럽게 이어집니다");
        return m.Success ? m.Groups[1].Value.Split('·') : Array.Empty<string>();
    }

    // ═══════════════════════════════════════════════════════════════
    // ① 3글자 엔진 음운 노트 — 성 경계 받침 + 이름 첫소리 ㄹ
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData("김", "female", "mixed", true)]        // ㅁ 받침 — 김라온하 [김나온하] (2026-12-08 전에는 노트 없음)
    [InlineData("김", "none", "pure-korean", true)]    // 김라온별·김라온빛
    [InlineData("박", "female", "mixed", true)]        // ㄱ 받침 — 박라온하 [방나온하]
    [InlineData("정", "female", "mixed", true)]        // ㅇ 받침 — 정라온하 [정나온하]
    [InlineData("윤", "female", "mixed", false)]       // ㄴ 받침 — 윤라온하 [율라온하], 유음화라 이 노트가 아니다
    public async Task ThreeSyllable_RieulNameAfterSurname_NoteMatchesSurnameFinal(string surname, string gender, string type, bool expectNote)
    {
        var top = await new ThreeSyllableEngine().GenerateCandidatesAsync(surname, gender, "neutral", type, 30);
        var rieulNames = top.Where(c => InitialOf(c.Name[0]) == "ㄹ").ToList();
        Assert.NotEmpty(rieulNames);   // 라온하·라온빛 같은 이름이 표본에 든다(덤프 기준)
        foreach (var c in rieulNames)
        {
            bool has = c.PhonologyNotes.Any(n => n.Id == "r_initial_after_final" && n.Position == surname.Length - 1);
            Assert.True(has == expectNote, $"{c.FullName}: 성 경계 r_initial_after_final {(expectNote ? "없음" : "있음")}");
            if (expectNote)
                Assert.Contains(c.PhonologyNotes, n => n.Message == "받침 뒤의 'ㄹ'이 [ㄴ]으로 소리 나 적은 글자와 발음이 달라져요");
        }
    }

    // 음절의 초성 — 엔진 밖에서 따로 센다(유니코드 한글 음절 = 0xAC00 + (초성 × 21 + 중성) × 28 + 종성)
    private static string InitialOf(char syllable)
        => "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ"[(syllable - 0xAC00) / 588].ToString();
}
