namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 성별 '무관' 요청의 상위 3 남녀 섞기(2026-12-08 결정 6-3, 사용자 '추천대로' — 결정-1208.md 6-3, 근거 GENDER[2]).
/// 쓰는 곳: 2음절 순우리말(<see cref="PureKoreanNameEngine"/> — 사전 genderFit)·3글자 순우리말 유형(<see cref="ThreeSyllableEngine"/> type pure-korean — genderTag).
/// 12/08 덤프(64a0cf4)에서 3글자 순우리말 무관 상위 10 의 남자 태그가 890줄 중 6줄·1~3위 0줄이었다(큐레이션 순우리말이 여 29·중 25·남 8 이고 발음 점수 순서상 남자 태그가 뒤에 섰다).
/// <para>
/// 규칙: 이미 정한 점수 순서에서 태그(female·male·neutral)마다 첫 후보를 하나씩 골라 1~3위에 두고(그 셋은 원래 순서대로), 그 태그 후보가 없으면
/// 원래 순서의 다음 후보로 채운다. 나머지는 원래 순서(올린 후보만 뺀다). 점수·태그는 그대로이고 거르지 않는다.
/// 원래 1위의 태그 첫 후보는 원래 1위 자신이라 1위는 바뀌지 않는다(순우리말 무관 1위 이슬 쏠림은 그대로 — 1위를 성씨별로 돌리는 일은 결정 5-3 몫).
/// 개수(count)로 자르기 전 전체 목록에 건다 — 자른 뒤에 걸면 /smart 3글자 탭(유형마다 5개)처럼 짧은 목록에 남자 태그가 아예 없다.
/// </para>
/// </summary>
public static class NoneGenderTopMix
{
    /// <summary>섞는 자리 수 — 1~3위.</summary>
    public const int Slots = 3;

    /// <summary>한 자리씩 고르는 태그(사전·큐레이션의 성별 칸 값).</summary>
    public static readonly IReadOnlyList<string> Tags = new[] { "female", "male", "neutral" };

    /// <summary>
    /// <paramref name="ordered"/>(점수 순서) 앞 3자리를 태그마다 첫 후보로 채운 새 목록.
    /// <paramref name="pickWindow"/> = 태그 첫 후보를 찾는 앞쪽 범위(원래 순서의 앞 N개, null 이면 전체) — 3글자 엔진은 큐레이션 묶음만 넘겨
    /// 조합 폴백이 큐레이션보다 앞서지 않게 한다('큐레이션 먼저' 계약). 빈칸 채우기는 범위와 무관하게 원래 순서의 다음 후보다.
    /// </summary>
    public static List<T> Arrange<T>(IReadOnlyList<T> ordered, Func<T, string?> tag, int? pickWindow = null)
    {
        int window = Math.Min(pickWindow ?? ordered.Count, ordered.Count);
        var picked = new SortedSet<int>();
        foreach (var t in Tags)
        {
            for (int i = 0; i < window; i++)
            {
                if (tag(ordered[i]) != t) continue;
                picked.Add(i);
                break;
            }
        }
        for (int i = 0; picked.Count < Slots && i < ordered.Count; i++)
            picked.Add(i); // 이미 고른 자리는 SortedSet 이 무시한다
        return picked.Select(i => ordered[i])
            .Concat(ordered.Where((_, i) => !picked.Contains(i)))
            .ToList();
    }
}
