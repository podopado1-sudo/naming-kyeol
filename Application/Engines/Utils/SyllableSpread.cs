namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 같은 첫·끝 음절이 목록 앞에 몰리지 않게 하는 순서 손질(2026-12-11 사용자 결정 — 결정-1208.md 2-2·5-3).
/// 이미 정한 순서에서 같은 음절을 <see cref="Cap"/>개까지 먼저 싣고 셋째부터는 뒤로 미룬다. <b>거르지 않는다</b> — 개수·점수·1위는 그대로이고 순서만 바뀐다.
/// 쓰는 곳: 한자 이름(standard) 상위 10 의 끝 음절, 2음절 순우리말·3글자의 첫·끝 음절, /smart 3글자 탭.
/// </summary>
public static class SyllableSpread
{
    /// <summary>같은 음절을 먼저 싣는 개수.</summary>
    public const int Cap = 2;

    /// <summary><see cref="ByPage"/> 가 끊어 세는 칸 수 — 화면의 기본 개수(10개).</summary>
    public const int PageSize = 10;

    /// <summary>이름의 첫 음절(한 글자).</summary>
    public static string First(string name) => string.IsNullOrEmpty(name) ? "" : name[..1];

    /// <summary>이름의 끝 음절(한 글자).</summary>
    public static string Last(string name) => string.IsNullOrEmpty(name) ? "" : name[^1..];

    /// <summary>열쇠마다 지금까지 먼저 실은 수 — 묶음을 이어 셀 때(3글자: 큐레이션 → 조합 폴백) 같은 것을 넘긴다.</summary>
    public sealed class Counter
    {
        private readonly Dictionary<(int Key, string Syllable), int> _counts = new();

        internal bool IsFull(int key, string syllable) => _counts.GetValueOrDefault((key, syllable)) >= Cap;

        internal void Add(int key, string syllable) => _counts[(key, syllable)] = _counts.GetValueOrDefault((key, syllable)) + 1;
    }

    /// <summary>
    /// 차례를 지키며 둘로 나눈다 — 앞에서부터 보며 열쇠마다 <see cref="Cap"/>개 미만이면 Kept, 하나라도 찼으면 Deferred(미룬 것은 세지 않는다).
    /// Kept + Deferred = 입력 전부, 각각 입력 차례. 어느 쪽에 드는지는 앞선 원소만으로 정해지므로 요청 개수가 달라도 앞의 이름은 같다.
    /// </summary>
    /// <param name="keys">음절을 뽑는 열쇠(끝 음절 하나, 또는 첫·끝 둘).</param>
    /// <param name="counter">앞 묶음에서 이어 세는 수. null 이면 새로 센다.</param>
    /// <param name="keep">미루지 않는 원소(사용자가 직접 청한 이름) — 찼어도 Kept 에 싣고, 센다.</param>
    public static (List<T> Kept, List<T> Deferred) Split<T>(
        IEnumerable<T> ordered, IReadOnlyList<Func<T, string>> keys, Counter? counter = null, Func<T, bool>? keep = null)
    {
        counter ??= new Counter();
        var kept = new List<T>();
        var deferred = new List<T>();
        foreach (var item in ordered)
        {
            var syllables = keys.Select(k => k(item)).ToArray();
            bool full = Enumerable.Range(0, syllables.Length).Any(i => counter.IsFull(i, syllables[i]));
            if (full && keep?.Invoke(item) != true)
            {
                deferred.Add(item);
                continue;
            }
            for (int i = 0; i < syllables.Length; i++) counter.Add(i, syllables[i]);
            kept.Add(item);
        }
        return (kept, deferred);
    }

    /// <summary>
    /// 앞에서부터 <see cref="PageSize"/>칸씩 끊어 칸마다 새로 센 앞 <paramref name="count"/>개 — 한 칸에서 미룬 이름은 다음 칸의 후보로 돌아간다.
    /// 긴 목록(2음절 순우리말 20·30개)에 쓴다: 목록 전체에서 한 번만 세면 2개가 찬 음절의 이름은 영영 밀려나 그 자리를 점수 낮은 이름이 채운다.
    /// 앞 칸은 뒤 칸과 무관하게 정해지므로 요청 개수가 달라도 앞의 이름은 같다. 3글자는 목록 전체에서 한 번 센다(<see cref="Split"/> — 큐레이션 → 조합 폴백을 이어 센다).
    /// <para>2026-12-11 실측(순우리말 89성 × 성별 3 × 톤 3 = 801호출): 목록 전체에서 한 번 세면 규칙 전에 나오던 이름 가운데 30개 요청에서 15개(이슬비·우람찬 …), 50개 요청에서 35개가
    /// 어느 호출에도 나오지 않고, 30개 요청에서 옹이·거울·큰돌 같은 낱말 줄이 1,664 → 3,467 로 늘었다. 열 칸마다 세면 0개·2개(한·별찬)이고 낱말 줄은 1,762 다. 앞 10개는 두 방식이 같다.</para>
    /// </summary>
    public static List<T> ByPage<T>(IEnumerable<T> ordered, IReadOnlyList<Func<T, string>> keys, int count) where T : class
    {
        var rest = ordered.ToList();
        var result = new List<T>();
        while (rest.Count > 0 && result.Count < count)
        {
            var (kept, deferred) = Split(rest, keys);
            var page = kept.Concat(deferred).Take(PageSize).ToList();
            result.AddRange(page);
            rest = rest.Except(page).ToList();
        }
        return result.Take(count).ToList();
    }
}
