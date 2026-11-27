namespace NameForm.Application.Engines;

/// <summary>
/// 이름 뒤집기/변형 엔진 구현
/// 반전(이수지→지수이), 재조합(글자 조합), 음절교환(민준→준민) 지원
///
/// ⚠️ 입력 길이 상한 <see cref="MaxNameLength"/>(2026-11-27 BE-3 parent-based-unbounded-input): 재조합이 n(n−1)개를 만들고 옛 설명은 변형마다
/// 원래 이름 전체를 담아(중복 제거는 다 만든 뒤) n자 이름 하나가 n² × n 글자를 썼다 — 길이 제한 없는 /parent-based 부모 이름 200자 요청 하나가
/// 약 3초·수백 MB 였다(Render Free 512MB). 이름 칸은 어디서나 10자까지라(NameAnalysisRequestDto·ParentBasedRequestDto·프런트 칸) 그보다 길면
/// 빈 목록을 돌려준다. 설명은 원래 이름을 되풀이하지 않고(글자 자리만), 중복은 만들면서 바로 거른다.
/// </summary>
public class NameReversalEngine : INameReversalEngine
{
    /// <summary>변형을 만드는 가장 긴 이름(글자 수) — 넘으면 빈 목록</summary>
    public const int MaxNameLength = 10;

    private static readonly HashSet<string> ForbiddenWords = new()
    {
        "바보", "멍청", "못난", "나쁜", "악", "흉", "죽", "병"
    };

    public Task<List<NameVariant>> GenerateVariantsAsync(string name)
    {
        var variants = new List<NameVariant>();

        if (string.IsNullOrEmpty(name) || name.Length < 2 || name.Length > MaxNameLength)
            return Task.FromResult(variants);

        // 원본과 같은 것·이미 만든 이름은 바로 거른다(먼저 만든 쪽이 남는다 — 옛 GroupBy(...).First() 와 같은 순서)
        var seen = new HashSet<string>(StringComparer.Ordinal) { name };

        // 1. 반전 (전체 글자 순서 뒤집기)
        AddReversalVariants(name, variants, seen);

        // 2. 음절교환 (인접 음절 swap)
        AddSyllableSwapVariants(name, variants, seen);

        // 3. 재조합 (글자 조합으로 새 이름)
        AddRecombinationVariants(name, variants, seen);

        return Task.FromResult(variants);
    }

    private static void Add(List<NameVariant> variants, HashSet<string> seen, string variantName, string type, string description)
    {
        if (!seen.Add(variantName)) return;
        variants.Add(new NameVariant { Name = variantName, VariationType = type, Description = description });
    }

    /// <summary>
    /// 반전: 글자 순서를 완전히 뒤집기
    /// 예: "수지" → "지수", "민서준" → "준서민"
    /// </summary>
    private static void AddReversalVariants(string name, List<NameVariant> variants, HashSet<string> seen)
    {
        var reversed = new string(name.Reverse().ToArray());
        if (IsValidKoreanName(reversed))
            Add(variants, seen, reversed, "반전", "전체 글자 순서를 뒤집은 이름");
    }

    /// <summary>
    /// 음절교환: 인접한 음절 쌍을 교환
    /// 예: "민준" → "준민", "서연아" → "연서아", "서아연"
    /// </summary>
    private static void AddSyllableSwapVariants(string name, List<NameVariant> variants, HashSet<string> seen)
    {
        var chars = name.ToCharArray();

        for (int i = 0; i < chars.Length - 1; i++)
        {
            var swapped = (char[])chars.Clone();
            (swapped[i], swapped[i + 1]) = (swapped[i + 1], swapped[i]);
            var swappedName = new string(swapped);

            if (IsValidKoreanName(swappedName))
                Add(variants, seen, swappedName, "음절교환", $"{i + 1}번째와 {i + 2}번째 음절을 맞바꾼 이름");
        }
    }

    /// <summary>
    /// 재조합: 글자들의 부분 조합으로 새 이름 생성
    /// 예: "민서준" → "민준", "서준", "준민" 등
    /// </summary>
    private static void AddRecombinationVariants(string name, List<NameVariant> variants, HashSet<string> seen)
    {
        if (name.Length < 3)
            return;

        // 2글자 조합 생성
        for (int i = 0; i < name.Length; i++)
        {
            for (int j = 0; j < name.Length; j++)
            {
                if (i == j) continue;
                var combo = new string(new[] { name[i], name[j] });
                if (IsValidKoreanName(combo))
                    Add(variants, seen, combo, "재조합", $"{i + 1}번째와 {j + 1}번째 글자를 골라 이은 이름");
            }
        }
    }

    private static bool IsValidKoreanName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2)
            return false;

        if (ForbiddenWords.Any(f => name.Contains(f)))
            return false;

        // 한글 완성형만 허용
        return name.All(c => c >= 0xAC00 && c <= 0xD7A3);
    }
}
