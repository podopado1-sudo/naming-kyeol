using System.Text.RegularExpressions;
using NameForm.Application.Engines.Data;

namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 간단한 형태소 분석기
/// 한국어 이름에서 부정적 의미를 만드는 형태소 패턴 탐지
/// </summary>
/// <remarks>
/// 2026-11-27 고친 규칙(버그 negative-pattern-culture-compare · surname-penalized-alone · negative-list-common-names):
/// <list type="bullet">
/// <item>모든 문자열 비교는 서수(<see cref="StringComparison.Ordinal"/>)다. 옛 StartsWith·IndexOf 는 현재 문화권(ICU) 비교라
///   완성형 한글을 자모로 풀어 '정'이 '저'로, '한'이 '하'로 시작한다고 봤다(최정우 → '최저', 박한결 → '박하다').</item>
/// <item>성 글자만으로는 걸리지 않는다. 규칙이 지어 내는 꼴(부정 어근 + 어미·해/지/되/한/할, 특정 두 음절 패턴)은 이름 안에 있을 때만 센다 —
///   성과 이름 경계의 감점은 성+이름 낱말 표(<see cref="SurnameNameNegativePatterns"/>)와 AestheticEngine 의 여러 음절 낱말 목록(<see cref="CountsAt"/> 규칙)으로만.
///   옛 규칙은 '어미'를 이름 어디서나, 어근을 성 글자에서 찾아 허지은·허다인·추다은이 '동사/형용사 형태', 허지우·추지호가 '어근+지'로 걸렸고,
///   첫 수정 뒤에도 외자 이름은 성+이름 전체가 지어 낸 두 음절 꼴과 같다고 허은·허인·추인·추은·허다 −30·허지 −25(김씨 0)였다(11/27 검토).</item>
/// <item>성+이름 첫 글자 접두 표(<see cref="SurnameNameNegativePatterns"/>)는 이름이 그 낱말을 실제로 이룰 때만 잡는다(사용자 결정 11/27 '추천대로'):
///   세 음절 이상 꼴(박하다·이상하·이상한·최하위·권태롭)로 시작하거나, 두 음절 낱말 자체(최악·권태·강제)와 성+이름 전체가 같을 때.
///   옛 규칙은 첫 두 글자만 봐 박하늘·박하준('박하'는 박하 풀), 이상현·이상민, 최하윤, 권태윤, 유해진, 오만석 같은 흔한 이름을 잡았다.</item>
/// </list>
/// </remarks>
public static class MorphemeAnalyzer
{
    // 동사/형용사 어미 패턴 — 부정적 어근 바로 뒤에 올 때만 본다
    private static readonly string[] VerbEndings = { "하다", "지다", "되다", "나다", "이다", "있다", "없다" };
    private static readonly string[] AdjectiveEndings = { "다", "한", "할", "된", "인", "은", "는" };

    // 부정적 어근
    private static readonly HashSet<string> NegativeRoots = new(StringComparer.Ordinal)
    {
        "추", "허", "헐", "썩", "썰", "쓰", "쓸", "궂", "궤", "궐"
    };

    // 어근 바로 뒤에 오면 동사/형용사로 읽히는 음절(허해·추해·허한 …)
    private static readonly string[] RootVerbalizers = { "해", "지", "되", "한", "할" };

    // 특정 부정적 패턴(두 음절 낱말) — 설명 문자열은 DetectNegativePatterns 가 그대로 돌려준다
    private static readonly (string Pattern, string Description)[] SpecificPatterns =
    {
        ("허해", "허해지다와_연상"),
        ("추광", "추하다와_연상"),
        ("허추", "부정적_어감"),
        ("추해", "추하다와_연상"),
    };

    /// <summary>성+이름 첫 글자가 부정적 낱말을 이루는 항목 — <see cref="Forms"/> 중 하나를 성+이름이 실제로 이룰 때만 걸린다.</summary>
    /// <param name="Combo">성 + 이름 첫 글자(옛 표의 키)</param>
    /// <param name="Word">연상되는 낱말(화면 노트·'참고할 점'에 나오는 말)</param>
    /// <param name="Meaning">뜻 풀이</param>
    /// <param name="Forms">세 음절 이상 꼴은 성+이름이 그것으로 시작할 때, 두 음절 꼴은 성+이름 전체가 같을 때 걸린다</param>
    public sealed record SurnameNameEntry(string Combo, string Word, string Meaning, IReadOnlyList<string> Forms);

    /// <summary>
    /// 성씨+이름 첫글자 조합이 부정적 단어를 형성하는 패턴(옛 키 + 낱말 꼴).
    /// 꼴은 <see cref="Entry"/> 가 만든다 — 낱말 자체(세 음절 이상이면 앞 세 음절), '…하다' 낱말의 관형형 '…한',
    /// 두 음절 키 자체가 홀로 부정적 낱말인 항목(comboIsWord — 최악·권태·강제·배신 …)은 그 키(외자 이름일 때만 성+이름 전체와 같다).
    /// 박하(박하 풀)·이상(理想)·천하(天下)·신경·정신·성가(聖歌)·전무(專務)·고약(膏藥)·유약(釉藥)·비열(比熱)·송구(送球)처럼 키만으로는 부정적 뜻이 아닌 항목은 키를 꼴에 넣지 않는다.
    /// </summary>
    private static readonly SurnameNameEntry[] SurnameNameNegativePatterns =
    {
        Entry("허하", "허하다", "기운이 없고 빈약하다"),
        Entry("허약", "허약하다", "몸이 약하다", comboIsWord: true),
        Entry("허접", "허접하다", "질이 낮다", comboIsWord: true),
        Entry("허술", "허술하다", "빈틈이 많다"),
        Entry("허전", "허전하다", "공허하다"),
        Entry("박하", "박하다", "인정이 없고 야박하다"),
        Entry("박약", "박약하다", "힘이 약하다", comboIsWord: true),
        Entry("이상", "이상하다", "정상적이지 않다"),
        Entry("이기", "이기적", "자기밖에 모른다"),
        Entry("안돼", "안되다", "부정적", comboIsWord: true),
        Entry("안됨", "안되다", "부정적", comboIsWord: true),
        Entry("배고", "배고프다", "배가 고프다", extra: new[] { "배고픈", "배고파" }),
        Entry("배아", "배아프다", "배가 아프다", extra: new[] { "배아픈", "배아파" }),
        Entry("오해", "오해하다", "잘못 이해하다", comboIsWord: true),
        Entry("유해", "유해하다", "해롭다", comboIsWord: true),
        Entry("무능", "무능하다", "능력이 없다", comboIsWord: true),
        Entry("무식", "무식하다", "아는 것이 없다", comboIsWord: true),
        Entry("신경", "신경질", "예민하다"),
        Entry("한심", "한심하다", "어이없다", comboIsWord: true),
        Entry("구질", "구질구질", "지저분하다"),
        Entry("구차", "구차하다", "초라하다", comboIsWord: true),
        Entry("추하", "추하다", "보기 싫다"),
        Entry("천하", "천하다", "품위가 없다"),
        Entry("최악", "최악", "가장 나쁘다", comboIsWord: true),
        Entry("장난", "장난", "진지하지 않다", comboIsWord: true),
        Entry("강제", "강제", "억지로", comboIsWord: true),
        Entry("공허", "공허하다", "텅 비다", comboIsWord: true),
        Entry("고약", "고약하다", "심술궂다"),
        Entry("고질", "고질적", "오래된 나쁜 버릇", comboIsWord: true),
        Entry("남루", "남루하다", "초라하다", comboIsWord: true),
        Entry("조잡", "조잡하다", "정교하지 않다"),
        // 추가 패턴 - 성씨별 자주 발생하는 부정 조합
        Entry("유치", "유치하다", "어리석고 수준이 낮다"),
        Entry("유약", "유약하다", "의지가 약하다"),
        Entry("비참", "비참하다", "슬프고 처참하다", comboIsWord: true),
        Entry("비겁", "비겁하다", "용기가 없다", comboIsWord: true),
        Entry("비열", "비열하다", "품성이 나쁘다"),
        Entry("못나", "못나다", "못생기다", extra: new[] { "못난" }),
        Entry("못된", "못되다", "성질이 나쁘다", comboIsWord: true),
        Entry("서먹", "서먹하다", "어색하다"),
        Entry("서투", "서투르다", "능숙하지 못하다", extra: new[] { "서툰" }),
        Entry("성급", "성급하다", "참을성이 없다"),
        Entry("성가", "성가시다", "귀찮다", extra: new[] { "성가신" }),
        Entry("심술", "심술궂다", "성질이 고약하다", comboIsWord: true),
        Entry("심약", "심약하다", "마음이 약하다"),
        Entry("정체", "정체되다", "발전이 없다", extra: new[] { "정체된" }),
        Entry("정신", "정신없다", "정신이 없다"),
        Entry("배반", "배반하다", "믿음을 저버리다", comboIsWord: true),
        Entry("배신", "배신하다", "신의를 저버리다", comboIsWord: true),
        Entry("오만", "오만하다", "건방지다", comboIsWord: true),
        Entry("오류", "오류", "잘못됨", comboIsWord: true),
        Entry("나약", "나약하다", "약하고 무력하다"),
        Entry("나태", "나태하다", "게으르다", comboIsWord: true),
        Entry("강박", "강박", "억지로 얽매이다", comboIsWord: true),
        Entry("강압", "강압적", "힘으로 억누르다", comboIsWord: true),
        Entry("안일", "안일하다", "편안함에 빠지다", comboIsWord: true),
        Entry("최하", "최하위", "가장 낮다", comboIsWord: true),
        Entry("최저", "최저", "가장 낮다", comboIsWord: true),
        Entry("하찮", "하찮다", "보잘것없다", extra: new[] { "하찮은" }),
        Entry("하극", "하극상", "아래가 위를 범하다"),
        Entry("임의", "임의적", "제멋대로"),
        Entry("조급", "조급하다", "서두르다"),
        Entry("전무", "전무하다", "전혀 없다"),
        Entry("황당", "황당하다", "어이없다", comboIsWord: true),
        Entry("민폐", "민폐", "다른 사람에게 피해", comboIsWord: true),
        Entry("민망", "민망하다", "창피하고 부끄럽다"),
        Entry("송구", "송구하다", "미안하다"),
        Entry("손해", "손해", "해를 입다", comboIsWord: true),
        Entry("권태", "권태롭다", "지루하고 싫증나다", comboIsWord: true),
    };

    /// <summary>성+이름 부정 연상 표(읽기 전용) — 테스트·검수용.</summary>
    public static IReadOnlyList<SurnameNameEntry> SurnameNameEntries => SurnameNameNegativePatterns;

    private static SurnameNameEntry Entry(string combo, string word, string meaning, bool comboIsWord = false, string[]? extra = null)
    {
        var forms = new List<string>();
        void Add(string f) { if (f.Length >= 2 && !forms.Contains(f)) forms.Add(f); }

        // 낱말 자체 — 네 음절 이상이면 앞 세 음절(이상하다 → 이상하 — 이 + 상하○ 도 '이상하'로 읽힌다)
        if (word.StartsWith(combo, StringComparison.Ordinal) && word.Length >= 3)
            Add(word.Length >= 4 ? word[..3] : word);
        // '…하다' 낱말의 관형형(이상한·허약한, 한 음절 어근은 외자 이름 '박한'·'허한' — 두 음절이라 성+이름 전체가 같을 때만)
        if (word.EndsWith("하다", StringComparison.Ordinal) && word.Length >= 3 && word.StartsWith(combo[..1], StringComparison.Ordinal))
            Add(word[..^2] + "한");
        if (comboIsWord) Add(combo);
        if (extra != null) foreach (var f in extra) Add(f);
        return new SurnameNameEntry(combo, word, meaning, forms);
    }

    /// <summary>탐지 종류 — AestheticEngine 이 종류마다 감점 크기를 정한다.</summary>
    public enum HitKind
    {
        /// <summary>이름 안 부정적 어근 바로 뒤 동사/형용사 어미(이름 '추한'·'허하다' …) — 옛 '동사/형용사_형태'</summary>
        VerbOrAdjectiveForm,
        /// <summary>이름 안 부정적 어근 바로 뒤 해·지·되·한·할 — 옛 '부정적_형태소_조합'</summary>
        NegativeMorphemeCombination,
        /// <summary>이름 안 특정 두 음절 패턴(허해·추광·허추·추해)</summary>
        SpecificPattern,
        /// <summary>성+이름이 부정적 낱말을 이룸(박하다·이상한·최하위 …) — 옛 '성명조합_부정연상'</summary>
        SurnameName,
    }

    /// <summary>
    /// 탐지 한 건. <paramref name="Start"/>·<paramref name="Length"/> 는 성+이름 문자열 안의 자리(성 글자 수만큼 앞에서 센다).
    /// <paramref name="Word"/> 는 걸린 글자(박하다·이상한), <paramref name="Evoked"/> 는 연상되는 낱말(이상하다), <paramref name="Label"/> 은
    /// <see cref="DetectNegativePatterns(string)"/> 가 돌려주는 옛 꼴 문자열.
    /// </summary>
    public sealed record MorphemeHit(HitKind Kind, string Word, string Evoked, int Start, int Length, string Label);

    /// <summary>
    /// 성+이름 안 자리 [start, start+length) 의 낱말을 셀지 — 성 안에만 있으면 세지 않는다(성 글자 자체의 연상은 이름 탓이 아니다).
    /// 이름 안에 있으면 센다. 성과 이름 경계에 걸치면 세 음절 이상 낱말이거나 성+이름 전체가 그 낱말일 때만 센다 —
    /// 두 음절 낱말은 '성 + 이름 첫 글자' 접두일 뿐이라(허약·고난·도주 + 윤) 이름이 그 낱말을 이룬다고 보지 않는다(사용자 결정 11/27).
    /// 낱말 목록(부정 용언·구 — 실제 낱말)에만 쓴다. 규칙이 지어 내는 형태소 꼴은 경계에서 아예 세지 않는다(<see cref="FindNegativeMorphemes"/>).
    /// </summary>
    public static bool CountsAt(int fullLength, int surnameLength, int start, int length)
    {
        int end = start + length;
        if (end <= surnameLength) return false;
        if (start >= surnameLength) return true;
        return length >= 3 || (start == 0 && length == fullLength);
    }

    /// <summary>text 안 word 의 모든 시작 자리(서수 비교, 겹침 허용).</summary>
    public static IEnumerable<int> OrdinalIndexes(string text, string word)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(word)) yield break;
        int i = text.IndexOf(word, StringComparison.Ordinal);
        while (i >= 0)
        {
            yield return i;
            if (i + 1 >= text.Length) yield break;
            i = text.IndexOf(word, i + 1, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// 성 칸이 따로 없는 '성+이름' 문자열의 성 글자 수 — 앞 두 글자가 복성(SurnameData)이고 이름이 한 글자 이상 남으면 2, 아니면 1.
    /// 옛 한 인자 호출부(ExplanationEngine·ThreeSyllableEngine — 늘 성+이름을 넘긴다)를 위한 추정이다.
    /// </summary>
    public static int InferSurnameLength(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return 0;
        if (fullName.Length >= 3 && SurnameData.IsTwoCharSurname(fullName[..2])) return 2;
        return 1;
    }

    /// <summary>
    /// 형태소 패턴 매칭 (와일드카드 지원) — '*' 는 아무 글자(0개 이상). 한글 글자 그대로 견준다(문화권 무관).
    /// </summary>
    public static bool MatchesMorphemePattern(string text, string pattern)
    {
        if (string.IsNullOrEmpty(pattern))
            return false;

        // 와일드카드 패턴을 정규식으로 변환
        var regexPattern = "^" + Regex.Escape(pattern)
            .Replace("\\*", ".*", StringComparison.Ordinal) + "$";

        return Regex.IsMatch(text, regexPattern, RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// 성(lastName — 없으면 빈 문자열)과 이름(name)의 부정 형태소 탐지 — 걸린 자리와 함께 돌려준다.
    /// 같은 자리가 여러 규칙에 걸릴 수 있다(이름 속 '추한' = 어근+어미·어근+한) — 겹침 정리는 부르는 쪽(AestheticEngine)이 한다.
    /// 1~3(지어 낸 꼴)은 이름 안에서만, 4(성+이름 낱말 표)만 성과 이름 경계에서 찾는다.
    /// </summary>
    public static List<MorphemeHit> FindNegativeMorphemes(string? lastName, string name)
    {
        var hits = new List<MorphemeHit>();
        var surname = lastName ?? string.Empty;
        if (string.IsNullOrEmpty(name)) return hits;
        var full = surname + name;
        int s = surname.Length;

        // 1~3 은 규칙이 지어 낸 꼴(부정 어근 + 어미·해/지/되/한/할, 특정 두 음절 패턴)이지 낱말 목록이 아니다 — 이름 안에 있을 때만 센다.
        // 성과 이름 경계에 걸친 꼴은 성 글자 + 이름 글자를 이어 붙였을 뿐이라(허 + 은 → '허은', 허 + 다 → '허다'(許多), 허 + 이다 → '허이다')
        // 세지 않는다. 경계의 실제 낱말은 4(성+이름 낱말 표 — 허한·추한·허약·허하다)와 AestheticEngine 의 낱말 목록(허하다·허해진·추해진·허해·추해)이 잡는다
        // (조율자 지시 '성+이름 경계는 SurnameNameNegativePatterns·여러 음절 낱말로만', 11/27 검토 지적 — 옛: 허은·허인·추인·추은·허다 −30, 허지 −25, 허이다·추이다 −30).
        void AddWord(HitKind kind, string word, string evoked, string label)
        {
            foreach (var at in OrdinalIndexes(full, word))
                if (at >= s)
                    hits.Add(new MorphemeHit(kind, word, evoked, at, word.Length, label));
        }

        // 1. 동사/형용사 형태 — 부정적 어근 바로 뒤의 어미(옛: 어미를 이름 어디서나, 어근을 나머지 어디서나 찾았다)
        foreach (var root in NegativeRoots)
        {
            foreach (var ending in VerbEndings) AddWord(HitKind.VerbOrAdjectiveForm, root + ending, root + ending, "동사/형용사_형태");
            foreach (var ending in AdjectiveEndings) AddWord(HitKind.VerbOrAdjectiveForm, root + ending, root + ending, "동사/형용사_형태");
        }

        // 2. 부정적 형태소 조합 — 어근 바로 뒤 해·지·되·한·할
        foreach (var root in NegativeRoots)
            foreach (var v in RootVerbalizers)
                AddWord(HitKind.NegativeMorphemeCombination, root + v, root + v, "부정적_형태소_조합");

        // 3. 특정 부정적 패턴
        foreach (var (pattern, description) in SpecificPatterns)
            AddWord(HitKind.SpecificPattern, pattern, pattern, description);

        // 4. 성씨+이름 첫글자가 부정적 낱말을 이룸 — 성이 있을 때만, 성+이름 맨 앞에서
        if (s > 0)
        {
            foreach (var entry in SurnameNameNegativePatterns)
            {
                foreach (var form in entry.Forms)
                {
                    bool formed = form.Length >= 3
                        ? full.StartsWith(form, StringComparison.Ordinal)
                        : string.Equals(full, form, StringComparison.Ordinal);
                    if (!formed) continue;
                    hits.Add(new MorphemeHit(HitKind.SurnameName, form, entry.Word, 0, form.Length, $"성명조합_부정연상:{entry.Word}"));
                    break;
                }
            }
        }

        return hits;
    }

    /// <summary>
    /// 성과 이름에서 부정적 의미를 만드는 패턴 탐지 — 옛 꼴 문자열(동사/형용사_형태 · 부정적_형태소_조합 · …_연상 · 성명조합_부정연상:낱말), 중복 없이.
    /// </summary>
    public static List<string> DetectNegativePatterns(string? lastName, string name)
        => FindNegativeMorphemes(lastName, name).Select(h => h.Label).Distinct(StringComparer.Ordinal).ToList();

    /// <summary>
    /// 전체 이름(성+이름)에서 부정적 의미를 만드는 패턴 탐지 — 성 글자 수는 <see cref="InferSurnameLength"/> 로 추정한다
    /// (복성이면 2, 아니면 1). 성을 따로 아는 호출부는 두 인자 오버로드를 쓸 것.
    /// </summary>
    public static List<string> DetectNegativePatterns(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return new List<string>();
        int s = InferSurnameLength(fullName);
        return DetectNegativePatterns(fullName[..s], fullName[s..]);
    }
}
