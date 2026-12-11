namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 성별 '무관' 요청의 상위 3 남녀 섞기(2026-12-08 결정 6-3, 사용자 '추천대로' — 결정-1208.md 6-3, 근거 GENDER[2]).
/// 쓰는 곳: 2음절 순우리말(<see cref="PureKoreanNameEngine"/> — 사전 genderFit)·3글자 순우리말 유형(<see cref="ThreeSyllableEngine"/> type pure-korean — genderTag).
/// 12/08 덤프(64a0cf4)에서 3글자 순우리말 무관 상위 10 의 남자 태그가 890줄 중 6줄·1~3위 0줄이었다(큐레이션 순우리말이 여 28·중 25·남 8 이고 발음 점수 순서상 남자 태그가 뒤에 섰다).
/// <para>
/// 규칙: 이미 정한 점수 순서에서 태그(female·male·neutral)마다 첫 후보를 하나씩 골라 1~3위에 두고(그 셋은 원래 순서대로), 그 태그 후보가 없으면
/// 원래 순서의 다음 후보로 채운다. 나머지는 원래 순서(올린 후보만 뺀다). 점수·태그는 그대로이고 거르지 않는다.
/// 원래 1위의 태그 첫 후보는 원래 1위 자신이라 1위는 바뀌지 않는다(순우리말 무관 1위 이슬 쏠림은 그대로 — 1위를 성씨별로 돌리는 일은 결정 5-3 몫).
/// 개수(count)로 자르기 전 전체 목록에 건다 — 자른 뒤에 걸면 /smart 3글자 탭(유형마다 몇 개)처럼 짧은 목록에 남자 태그가 아예 없다.
/// </para>
/// <para>
/// 2026-12-11: 같은 첫·끝 음절 2개까지(<see cref="SyllableSpread"/>) 앞에 건다 — 섞은 차례에서 다시 세므로 1~3위로 올린 이름까지 합쳐 2개가 지켜진다
/// (올린 이름이 먼저 세어져 같은 음절의 다른 이름이 대신 뒤로 간다). 고른 셋이 모두 같은 첫(끝) 음절일 때만(이슬·이삭·이룸) 손댄다: '2개 안'에 들지 못하는 이름을
/// 앞 순위부터 그 태그의 2개 안 첫 후보로 바꾸고, 셋이 풀리면 멈춘다.
/// 태그 첫 후보를 처음부터 2개 안에서만 찾으면 겹치지 않는 셋까지 바뀐다 — 3글자 무관 267호출(89성 × 톤 3) 중 206호출의 1~3위가 바뀌고 18호출에서 남자 태그 이름의 점수가
/// 10~18점 떨어졌다(신·기본 톤: 마루빛 65.4 → 한별찬 46.9, 같은 날 반박 검토). 지금 3글자에서 옛 1~3위와 다른 곳은 옛 셋이 모두 '-빛'이던 5호출뿐이다.
/// </para>
/// </summary>
public static class NoneGenderTopMix
{
    /// <summary>섞는 자리 수 — 1~3위.</summary>
    public const int Slots = 3;

    /// <summary>한 자리씩 고르는 태그(사전·큐레이션의 성별 칸 값).</summary>
    public static readonly IReadOnlyList<string> Tags = new[] { "female", "male", "neutral" };

    /// <summary>
    /// <paramref name="ordered"/>(점수 순서) 앞 3자리를 태그마다 첫 후보로 채운 새 목록 — 부르는 쪽이 이 차례에 <see cref="SyllableSpread.Split"/> 을 건다.
    /// 3글자 엔진은 큐레이션 묶음만 넘긴다(조합 폴백이 큐레이션보다 앞서지 않게 — '큐레이션 먼저' 계약).
    /// </summary>
    /// <param name="spreadKeys">뒤이어 걸 SyllableSpread 의 열쇠 — 고른 셋이 같은 음절 셋인지, 어느 이름이 2개 안인지 본다.</param>
    public static List<T> Arrange<T>(IReadOnlyList<T> ordered, Func<T, string?> tag, IReadOnlyList<Func<T, string>> spreadKeys)
    {
        var top = new SortedSet<int>();
        foreach (var t in Tags)
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                if (tag(ordered[i]) != t) continue;
                top.Add(i);
                break;
            }
        }
        for (int i = 0; top.Count < Slots && i < ordered.Count; i++)
            top.Add(i); // 이미 고른 자리는 SortedSet 이 무시한다

        // 고른 셋이 모두 같은 첫(끝) 음절이면 풀릴 때까지 바꾼다
        var picked = top.ToList();
        bool Crowded() => SyllableSpread.Split(picked.Select(i => ordered[i]), spreadKeys).Deferred.Count > 0;
        var indexKeys = spreadKeys.Select(key => (Func<int, string>)(i => key(ordered[i]))).ToList();
        var kept = SyllableSpread.Split(Enumerable.Range(0, ordered.Count), indexKeys).Kept;
        for (int n = 1; n < picked.Count && Crowded(); n++) // 원래 1위(0)는 늘 2개 안이라 바뀌지 않는다
        {
            if (kept.Contains(picked[n])) continue;
            int at = kept.FindIndex(i => !picked.Contains(i) && tag(ordered[i]) == tag(ordered[picked[n]]));
            if (at >= 0) picked[n] = kept[at]; // 2개 안에 그 태그가 없으면 그대로 둔다 — 상위 3의 태그는 줄지 않는다
        }
        picked.Sort();
        return picked.Select(i => ordered[i])
            .Concat(ordered.Where((_, i) => !picked.Contains(i)))
            .ToList();
    }
}
