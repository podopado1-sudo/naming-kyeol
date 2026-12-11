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
}
