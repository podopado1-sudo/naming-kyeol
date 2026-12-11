using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-02 사용자 결정 1('추천대로' — 희귀 성씨 재정렬에 성씨 발음 조화를 섞는다). 11/27 결정(종합 점수로 다시 정렬)만으로는 순서가 성씨 소리를 거의 보지 않아
/// 소리 부류가 같은 성(봉·편·빈·반·범·필 / 용·왕·옹 / 김·금·감)의 상위 10 이 8~10개씩 겹쳤다. 순서 열쇠 = 종합 점수 × 0.9 + 성씨 맞닿음 점수 × 0.1
/// (<see cref="RareSurnameEngine.RankKey"/>), 카드의 종합 점수 값은 /evaluate 그대로(<c>SpecialtyEngineFix1127Tests.Rare_FinalScore_IsSameAsEvaluate</c>).
/// 성씨 맞닿음 점수의 기대값은 손으로 셈한 값이다 — 성씨 끝소리 ↔ 이름 첫소리 표(표준 발음법 — 이름 첫소리가 바뀌면 0.5 이하, 성씨 받침만 바뀌면 0.85, 울림소리 받침 뒤 평음 0.75,
/// 받침 없는 성은 공용 표 — ㅅ 0.82), 음령오행 초성 표(ㄱㅋ 木 · ㄴㄷㄹㅌ 火 · ㅇㅎ 土 · ㅅㅈㅊ 金 · ㅁㅂㅍ 水)와 성씨 → 이름 관계 값(정방향 상생 1.0 · 같음 0.7 ·
/// 정방향 상극 0.15 · 그 밖 0.5 — 2026-12-08 결정 10-3 부터 역방향 상생·역방향 상극도 '그 밖'(옛 값 0.85 · 0.2)), 모음 끝소리 묶음(같으면 0.45 — 이중 모음은 끝소리).
/// 성·이름은 지어낸 조합이다.
/// </summary>
public class RareSurnameRankBlend1202Tests
{
    private static readonly DateTime Birth = new(2025, 3, 2);

    public RareSurnameRankBlend1202Tests() => HanjaData.LoadExternalData();

    [Theory]
    // 성, 이름, 연결(0~1), 성씨 → 이름 첫 글자 음령오행(0~1), 모음 소리가 같은가
    [InlineData("탁", "수아", 0.5, 0.15, false)]   // ㄱ 받침 + ㅅ — 이름 첫소리가 된소리로 [탁쑤] · 火 → 金 상극 · ㅏ/ㅜ
    [InlineData("탁", "나연", 0.85, 0.70, true)]   // ㄱ 받침 + ㄴ — 성씨 받침만 콧소리로 [탕나] · 火 → 火 · ㅏ/ㅏ
    [InlineData("봉", "하윤", 0.65, 0.5, false)]   // 울림소리 받침 + ㅎ — 그대로 · 水 → 土 역방향 상극(土克水) — 그 밖(옛 0.2) · ㅗ/ㅏ
    [InlineData("반", "하윤", 0.65, 0.5, true)]    // 봉과 소리 부류가 같고(ㅂ 水 + 울림소리 받침) 모음 소리만 다르다 · ㅏ/ㅏ
    [InlineData("봉", "서윤", 0.75, 0.5, false)]   // 울림소리 받침 + 평음 — 그대로 · 水 ← 金 역방향 상생(金生水) — 그 밖(옛 0.85) · ㅗ/ㅓ
    [InlineData("범", "서윤", 0.75, 0.5, true)]    // ㅓ/ㅓ
    [InlineData("마", "영주", 0.95, 0.5, false)]   // 받침 없음 + ㅇ(공용 표 0.95) · 水 → 土 역방향 상극 — 그 밖(결정 10-3 의 예, 옛 0.2 '상극') · ㅏ/ㅕ
    [InlineData("표", "민서", 0.90, 0.70, false)]  // 받침 없음 + ㅁ(공용 표 0.90) · 水 → 水 같음 · ㅛ(끝소리 ㅗ)/ㅣ
    [InlineData("봉", "나연", 0.9, 0.15, false)]   // 울림소리 받침 + ㄴ · 水 → 火 정방향 상극(水克火) · ㅗ/ㅏ
    [InlineData("김", "아인", 1.0, 0.15, false)]   // ㅁ 받침 + ㅇ — 이어 읽힘 [기마] · 木 → 土 상극 · ㅣ/ㅏ
    [InlineData("허", "수아", 0.82, 1.0, false)]   // 받침 없음 + ㅅ · 土 → 金 상생 · ㅓ/ㅜ
    [InlineData("남궁", "윤서", 1.0, 0.15, true)]  // 복성은 끝 글자 '궁' — ㅇ 받침 + ㅇ 그대로 · 木 → 土 상극 · ㅜ/ㅠ(끝소리 ㅜ)
    public void SurnameFitScore_HandComputed(string lastName, string name, double joint, double ohaeng, bool sameVowel)
    {
        // 발음 조화의 성씨 쪽 세 항목 — 연결 20점 · 음령오행 8점 · 모음 소리 6점(같으면 0.45배), 34점 만점을 100점 꼴로
        double expected = (joint * 20 + ohaeng * 8 + (sameVowel ? 0.45 : 1.0) * 6) / 34 * 100;
        Assert.Equal(expected, RareSurnameEngine.SurnameFitScore(lastName, name), 9);

        // 같은 세 항목이 카드 근거에도 그대로 보인다(모음 소리 줄)
        var reason = new RareSurnameEngine().ScoreCandidate(lastName, name).HarmonyReason;
        Assert.Equal(sameVowel, reason.Contains("모음 소리가 같아", StringComparison.Ordinal));
    }

    [Fact]
    public void RankKey_FinalNinetyPercent_SurnameFitTenPercent()
    {
        Assert.Equal(0.1, RareSurnameEngine.SurnameFitRankWeight);
        Assert.Equal(90 * 0.9 + 50 * 0.1, RareSurnameEngine.RankKey(90, 50), 9);

        // 성씨 맞닿음 점수가 만점인 이름과, 이름 첫소리가 바뀌는 연결만 모자란 이름(연결 20점 중 10점 — 맞닿음 약 29.4점 낮음):
        // 종합 점수 3점 차까지는 첫소리가 그대로인 쪽이 앞이고, 4점 차부터는 종합 점수가 높은 쪽이 앞이다
        double shifted = 100 - 10.0 / 34 * 100;
        Assert.True(RareSurnameEngine.RankKey(87, 100) > RareSurnameEngine.RankKey(90, shifted));
        Assert.True(RareSurnameEngine.RankKey(86, 100) < RareSurnameEngine.RankKey(90, shifted));
        // 모음 소리만 같은 이름(6점 중 3.3점 — 맞닿음 약 9.7점 낮음)은 종합 1점 차까지만 뒤로
        double sameVowel = 100 - 3.3 / 34 * 100;
        Assert.True(RareSurnameEngine.RankKey(89, 100) > RareSurnameEngine.RankKey(90, sameVowel));
        Assert.True(RareSurnameEngine.RankKey(88, 100) < RareSurnameEngine.RankKey(90, sameVowel));
    }

    [Fact]
    public async Task ObstruentFinalSurnames_FewerNameSoundShiftsInTop10()
    {
        // 장애음 받침 성(ㄱ·ㅂ 받침) 6 × 성별 3, 2025-03-02 · 톤 neutral · 10개 — 카드 첫 근거가 '이름 첫소리가 … 바뀜'(경음화·격음화·비음화·유음화)인 이름 수.
        // 종합 점수만으로 줄 세우던 bb1787c 는 90개(18호출 × 10 의 절반 — 탁 12·국 16·복 16·섭 15·옥 17·석 14), 섞은 뒤 52개(탁 8·국 6·복 13·섭 8·옥 9·석 8).
        // 종합 점수가 3점 넘게 앞서는 이름은 그대로 위에 남는다(위 RankKey 테스트) — 0 이 목표가 아니다
        int shifts = 0;
        var detail = new List<string>();
        foreach (var ln in new[] { "탁", "국", "복", "섭", "옥", "석" })
        foreach (var g in new[] { "none", "male", "female" })
        {
            var r = await new RareSurnameEngine().AnalyzeAndRecommendAsync(ln, Birth, g, "neutral", 10);
            Assert.Equal(10, r.Candidates.Count);
            var shifted = r.Candidates.Where(c => c.HarmonyReason.Split("; ")[0].Contains("바뀜", StringComparison.Ordinal)).ToList();
            shifts += shifted.Count;
            detail.Add($"{ln}/{g} {shifted.Count}");
        }
        Assert.True(shifts <= 60, $"이름 첫소리가 바뀌는 이름 {shifts}개(종합 점수만: 90) — {string.Join(" · ", detail)}");
    }
}
