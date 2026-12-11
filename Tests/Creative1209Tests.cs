using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-08 결정 5-2(창의 목록에 같은 끝 음절 2개까지)·6-4(성씨 낱말 이름에 성별 결) 회귀.
/// 옛 목록은 30개 안에 '-석'·'-수'(예석·인석·연석)가 셋 이상이었고(격자 837요청 중 814), 여아 박 씨 1위가 박달 '박달나무처럼 단단하고 굳센'이었다.
/// 기대값은 결과 문자열과 출생 통계 원자료(NameGenderData), 손으로 적은 옛 낱말 목록으로 센다.
/// </summary>
public class Creative1209Tests
{
    private readonly CreativeNamingEngine _engine = new();

    /// <summary>덤프 격자의 성 89개 + 검수 낱말이 있는 성.</summary>
    private static readonly string[] Surnames = ("감 강 경 고 공 곽 구 국 권 길 김 나 남 남궁 노 도 독고 두 류 마 모 문 민 박 방 배 백 변 봉 빈 사 사공 서 서문 석 선 선우 "
        + "설 성 소 손 송 신 심 안 양 어 엄 여 연 염 예 오 옥 용 우 원 위 유 윤 은 이 임 장 전 정 제 제갈 조 주 지 진 차 채 천 최 추 탁 편 표 피 하 한 함 허 현 홍 황 황보 "
        + "금 목 매 태").Split(' ');

    private static readonly string[] Genders = { "male", "female", "none" };
    private static readonly string[] Tones = { "neutral", "soft", "strong" };

    private static int MaxSame(IEnumerable<string> names, Func<string, char> at) => names.GroupBy(at).Max(g => g.Count());

    [Fact]
    public async Task EveryList_SameFirstOrLastSyllable_AtMostTwo_AndFull()
    {
        // 캡은 거르기 꼴이라 개수가 줄 수 있다 — 최대 요청(50)에서도 다 찬다(기점 64a0cf4 도 모두 50개였다)
        foreach (var s in Surnames)
        foreach (var g in Genders)
        foreach (var t in Tones)
        {
            var names = (await _engine.GenerateCandidatesAsync(s, g, t, 50)).Select(c => c.Name).ToList();
            Assert.True(names.Count == 50, $"{s}/{g}/{t}: {names.Count}개");
            Assert.True(MaxSame(names, n => n[^1]) <= 2, $"{s}/{g}/{t} 끝 음절: {string.Join(" ", names)}");
            Assert.True(MaxSame(names, n => n[0]) <= 2, $"{s}/{g}/{t} 첫 음절: {string.Join(" ", names)}");
            // 반대 결 낱말은 점수로만 겨뤄 50개 안에도 들지 않는다 — 한 글자 이름은 표시 점수가 100 이라 들면 바로 1위가 된다
            var opposite = g switch { "male" => "female", "female" => "male", _ => null };
            Assert.DoesNotContain(names, n => opposite != null && CreativeNamingEngine.VerifiedSurnameWordGenders.GetValueOrDefault(s + n) == opposite);
        }
    }

    [Theory]
    [InlineData(10)] // /smart 창의 탭
    [InlineData(30)] // /creative 화면
    public async Task ShorterLists_SameLastSyllable_AtMostTwo_AndFull(int count)
    {
        foreach (var s in new[] { "김", "이", "박", "한", "여", "남궁" })
        foreach (var g in Genders)
        foreach (var t in Tones)
        {
            var list = await _engine.GenerateCandidatesAsync(s, g, t, count);
            Assert.Equal(count, list.Count);
            Assert.True(MaxSame(list.Select(c => c.Name), n => n[^1]) <= 2, $"{s}/{g}/{t}/{count}: {string.Join(" ", list.Select(c => c.Name))}");
            // 표시 점수 내림차순 계약은 그대로(옛 세대 이름이 들지 않은 목록)
            Assert.Equal(list.Select(c => c.CreativityScore).OrderByDescending(x => x), list.Select(c => c.CreativityScore));
        }
    }

    // ===== 6-4 성씨 낱말 이름의 성별 결 =====

    [Theory]
    [InlineData("박", "female", "달")] // 옛 여아 박 씨 1위
    [InlineData("은", "male", "빛")]   // 옛 남아 은 씨 1위 — '은빛'이 이름으로 쓰인 출생은 여 206·남 15
    [InlineData("금", "male", "빛")]   // 옛 남아 금 씨 1위 — '금빛'은 여 46·남 10
    public async Task OppositeLeaningWord_IsNotFirst(string surname, string gender, string name)
    {
        foreach (var tone in Tones)
        {
            var opposite = await _engine.GenerateCandidatesAsync(surname, gender, tone, 30);
            Assert.NotEqual(name, opposite[0].Name);
            Assert.DoesNotContain(opposite.Take(3), c => c.Name == name);
        }
        // 같은 성별·무관 요청에서는 그대로 1위다(거르지 않는다 — 성별 결만 본다)
        var same = gender == "female" ? "male" : "female";
        Assert.Equal(name, (await _engine.GenerateCandidatesAsync(surname, same, "neutral", 30))[0].Name);
        Assert.Equal(name, (await _engine.GenerateCandidatesAsync(surname, "none", "neutral", 30))[0].Name);
    }

    [Theory]
    [InlineData("한", "솔")]
    [InlineData("조", "율")]
    [InlineData("정", "온")]
    [InlineData("어", "진")]
    public async Task NeutralWord_StaysFirst_ForBothGenders(string surname, string name)
    {
        foreach (var gender in Genders)
            Assert.Equal(name, (await _engine.GenerateCandidatesAsync(surname, gender, "neutral", 30))[0].Name);
    }

    [Fact]
    public void WordGenders_CoverSameWords_AndFollowBirthStatistics()
    {
        // 낱말 목록은 2026-11-27 검수 표 47개 그대로(성별 칸만 더했다)
        var words = ("하늘 이슬 강산 강물 신비 한결 한빛 한울 한솔 백합 백설 오름 오늘 조율 박하 박달 정결 정온 유리 송이 송림 윤슬 안온 홍익 문채 성찬 공명 금빛 "
            + "마루 마음 목련 방울 선율 어진 여울 여명 옥빛 노을 구름 나래 매화 은빛 은하 은결 태양 한가람 한마루").Split(' ');
        var table = CreativeNamingEngine.VerifiedSurnameWordGenders;
        Assert.Equal(47, words.Length);
        Assert.Equal(words.OrderBy(w => w, StringComparer.Ordinal), table.Keys.OrderBy(w => w, StringComparer.Ordinal));
        Assert.True(CreativeNamingEngine.VerifiedSurnameWords.SetEquals(words));

        // 통계로 정할 수 없는 낱말 — 패턴 표가 전부터 female 로 둔 꽃·장식 낱말과 뜻 문장이 뚜렷한 박달
        var byHand = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["백합"] = "female", ["백설"] = "female", ["목련"] = "female", ["매화"] = "female", ["방울"] = "female", ["박달"] = "male",
        };
        foreach (var (word, gender) in table)
        {
            // 두 글자 낱말은 낱말 그대로, 한가람·한마루는 이름(가람·마루)의 출생신고 — 20명 이상이고 한쪽이 70% 이상이면 그 성별, 아니면 중성(문채 19/27 = 70.4%, 은결 1,303/1,942 = 67.1%)
            var name = word.Length == 2 ? word : word[1..];
            var expected = "neutral";
            if (NameGenderData.NameCounts(name, 20) is { } n)
            {
                var total = n.m + n.f;
                expected = n.m * 10 >= total * 7 ? "male" : n.f * 10 >= total * 7 ? "female" : "neutral";
                // 다른 탭의 '주로 ○자 이름' 안내와 같은 문턱 — 그쪽 문턱이 바뀌면 이 표도 다시 매긴다
                Assert.Equal(gender == "male", NamingPrinciples.GenderLeanLabel(name, "female") != null);
                Assert.Equal(gender == "female", NamingPrinciples.GenderLeanLabel(name, "male") != null);
            }
            else if (byHand.TryGetValue(word, out var hand)) expected = hand;
            Assert.True(expected == gender, $"{word}: 표 {gender} · 기대 {expected}");
        }
    }
}
