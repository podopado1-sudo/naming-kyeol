namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 상호 키워드로 넣은 말이 활용한 꼴인지 본다 — '맛있는'·'고운'(꾸미는 꼴), '맛있다'·'맛있게'·'좋아요'(문장에 쓰는 꼴).
///
/// 상호 엔진은 넣은 말 뒤에 우리말 한 마디(담·채·온·빛 …)를 붙인다. 활용한 꼴을 그대로 붙이면 '맛있는담'·'좋은채'·'맛있다온'처럼 어색한 이름이
/// 목록에 남는다 — 두 글자짜리는 1위까지 갔다(2026-12-28 사용자 결정 — 이름에 넣지 않고 까닭을 말한다).
///
/// 낱말의 끝 글자만으로는 가를 수 없다(고운 ↔ 행운, 작은 ↔ 보은, 멋진 ↔ 사진, 착한 ↔ 무한). 그래서
///   · 명사에는 오지 않는 끝만 규칙으로 보고(-는, 겹받침·ㅎ·ㅌ 같은 용언 받침 + 은/다, -있게 …)
///   · 나머지는 손으로 적은 표(<see cref="ModifierForms"/>·<see cref="SentenceForms"/>)로만 활용한 꼴로 본다. 표에 없으면 예전처럼 그대로 쓴다.
///     이름·명사로도 흔한 꼴은 표에 넣지 않는다(지은·채운·세운·세찬·어진·연한·맛나·발간).
/// 어미를 떼어 쓰는 꼴(따뜻한 → 따뜻, 정성스러운 → 정성, 사랑하는 → 사랑)은 엔진이 먼저 떼어 이름에 쓴다 — 결은 여기서도 명사형으로 본다(함께하는 → 함께함).
/// 한 글자(큰·새·첫·참)는 보지 않는다 — '큰누리'·'새빛'처럼 뒷말과 한 낱말로 굳는 꼴이라 어색하지 않다.
/// </summary>
public static class InflectedKeyword
{
    public enum Form
    {
        /// <summary>활용한 꼴이 아니다(또는 알 수 없다)</summary>
        None,
        /// <summary>뒤에 오는 말을 꾸미는 꼴 — 맛있는·맑은·고운·예쁜</summary>
        Modifier,
        /// <summary>문장에 쓰는 꼴 — 맛있다·맛있게·좋아요</summary>
        Sentence,
    }

    /// <summary>
    /// 용언의 어간에만 오는 받침 — 한자음 받침(ㄱㄴㄹㅁㅂㅇ)이 아니고, 뒤에 '은'·'다'가 붙은 명사가 없다(맑은·좋은·깊은·같은·낮은·웃은·볶은).
    /// 한자음 받침 뒤의 '은'(보은·영은 ↔ 작은·숨은)은 표로만 본다
    /// </summary>
    private static readonly HashSet<string> StemOnlyFinals = new(StringComparer.Ordinal)
    {
        "ㄲ", "ㄵ", "ㄶ", "ㄷ", "ㄺ", "ㄻ", "ㄼ", "ㄾ", "ㄿ", "ㅀ", "ㅄ", "ㅅ", "ㅆ", "ㅈ", "ㅊ", "ㅌ", "ㅍ", "ㅎ",
    };

    /// <summary>끝 글자만으로는 명사와 갈리지 않는 꾸미는 꼴 — 낱말 전체가 같을 때만 본다</summary>
    private static readonly HashSet<string> ModifierForms = new(StringComparer.Ordinal)
    {
        // -은 (한자음과 같은 받침 뒤)
        "작은", "적은", "익은", "녹은", "묵은", "굽은", "좁은", "입은", "담은", "품은", "숨은", "남은", "검은",

        // ㅂ 불규칙 -운
        "고운", "매운", "추운", "더운", "쉬운", "손쉬운", "미운", "구운", "갓구운", "즐거운", "귀여운", "반가운", "고마운",
        "그리운", "가벼운", "무거운", "정겨운", "흥겨운", "힘겨운", "눈물겨운", "가까운", "아까운", "아쉬운", "차가운", "뜨거운", "두려운", "무서운",
        "매서운", "어려운", "어두운", "놀라운", "외로운", "우스운", "미더운", "살가운", "따가운", "사나운", "키운",

        // -쁜 · -른 · -근 · -픈
        "예쁜", "이쁜", "어여쁜", "기쁜", "바쁜", "나쁜", "슬픈", "아픈", "고픈", "푸른", "짙푸른", "푸르른", "너른", "바른", "올바른", "빠른", "재빠른", "다른", "색다른", "남다른", "이른", "배부른",
        "둥근", "담근", "서툰", "오랜", "느린", "어린", "여린", "흐린", "열린", "내린",

        // 색·모양 (ㅎ 불규칙)
        "하얀", "새하얀", "뽀얀", "까만", "새까만", "빨간", "새빨간", "노란", "샛노란", "파란", "새파란", "말간", "동그란", "커다란", "기다란", "조그만", "자그만",
        "이런", "그런", "저런", "어떤", "모든",

        // -진 · -찬 · -난 · -신 · -린
        "멋진", "값진", "기름진", "찰진", "차진", "야무진", "건강해진", "힘찬", "알찬", "당찬", "벅찬", "활기찬", "희망찬", "가득찬", "꽉찬", "보람찬", "기운찬", "옹골찬", "빛난", "신난", "맛난", "별난", "잘난", "모난",
        "피어난", "태어난", "소문난", "이름난", "뛰어난", "재미난", "맛깔난", "눈부신", "어울린", "잘생긴", "만든", "물든", "정든", "깃든", "잠든",
        "튀긴", "말린", "절인", "끓인", "갓지은",

        // 두 글자 -한 (세 글자는 엔진이 '한'을 뗀다)
        "착한", "편한", "환한", "훤한", "귀한", "순한", "진한", "찐한", "강한", "약한", "선한", "친한", "흔한", "짠한", "쨍한", "찡한", "힙한", "핫한", "쿨한",

        // '-스런'은 엔진이 떼고, 그 밖의 준말
        "싱그런", "부드런",
    };

    /// <summary>앞에 다른 말이 붙어도(세 글자부터) 꾸미는 꼴인 끝 — 꿈담은·해품은·갓만든·참예쁜</summary>
    private static readonly string[] ModifierEndings = { "담은", "품은", "만든", "구운", "물든", "예쁜", "푸른" };

    /// <summary>꾸미는 꼴 앞에 붙는 한 글자 — 참고운·더고운·잘익은</summary>
    private const string ModifierPrefixes = "참더늘잘갓푹덜꼭";

    /// <summary>'-다'로 끝나지만 명사·이름인 말 가운데 아래 규칙에 걸리는 것 — 붓다(Buddha)</summary>
    private static readonly HashSet<string> NounsEndingInDa = new(StringComparer.Ordinal) { "붓다" };

    /// <summary>끝 글자만으로는 명사(바다·수다·판다·소다)와 갈리지 않는 기본형 — 낱말 전체가 같을 때만 본다</summary>
    private static readonly HashSet<string> BaseForms = new(StringComparer.Ordinal)
    {
        "빛나다", "신나다", "맛나다", "피어나다", "자라다", "멋지다", "값지다", "힘차다", "알차다", "눈부시다", "담다", "품다", "숨다", "작다", "적다", "익다", "먹다",
        "놀다", "살다", "크다", "만들다", "물들다", "머물다", "둥글다", "꿈꾸다", "반짝이다", "하얗다", "되다", "하다",
        "그리다", "나누다", "만나다", "배우다", "채우다", "비우다", "피우다", "키우다", "가꾸다", "꾸미다", "지키다", "모으다", "즐기다", "달리다",
        "내리다", "어울리다", "빛내다", "쉬다", "열다", "피다", "알다", "달다",
    };

    /// <summary>명사에 오지 않는 기본형의 끝 — 따뜻하다·예쁘다·아프다·푸르다. '-르다'는 외래어(베르다·게르다·마르다)와 겹쳐 앞 글자까지 적는다</summary>
    private static readonly string[] BaseFormEndings =
    {
        "하다", "쁘다", "프다",
        "푸르다", "부르다", "흐르다", "오르다", "다르다", "빠르다", "바르다", "고르다", "기르다", "따르다", "무르다", "두르다", "구르다", "이르다",
    };

    /// <summary>끝 글자만으로는 명사·이름과 갈리지 않는 문장 꼴 — 낱말 전체가 같을 때만 본다</summary>
    private static readonly HashSet<string> SentenceForms = new(StringComparer.Ordinal)
    {
        // 말하는 꼴
        "좋아", "예뻐", "이뻐", "멋져", "맛있어", "재밌어", "재미있어", "사랑해", "행복해", "고마워", "반가워", "즐거워", "귀여워", "괜찮아", "그려요", "어울려요",

        // '-게' · '-히'
        "크게", "달게", "맵게", "길게",
        "포근히", "은은히", "고요히", "조용히", "천천히", "나란히", "가만히", "영원히", "소중히", "꾸준히", "든든히", "편안히", "넉넉히", "특별히", "열심히",
    };

    /// <summary>'-게' 꼴의 끝 — 꽃게·집게·무게·번개 같은 명사가 걸리지 않는 것만</summary>
    private static readonly string[] AdverbialEndings =
    {
        "있게", "없게", "하게", "롭게", "럽게", "겁게", "갑게", "겹게", "맙게", "엽게", "볍게", "쉽게", "곱게", "쁘게", "푸르게", "다르게", "빠르게", "바르게", "고르게", "나게", "답게", "좋게", "맑게", "밝게", "깊게", "높게", "넓게", "짧게", "얇게", "멋지게",
    };

    /// <summary>'-요' 꼴의 끝 — 고요·가요·동요·담요 같은 명사가 걸리지 않는 것만(세 글자부터)</summary>
    private static readonly string[] PoliteEndings = { "아요", "어요", "해요", "여요", "워요", "세요", "네요", "예요", "에요", "뻐요", "져요", "나요", "겨요" };

    /// <summary>
    /// 조사 '은/는'이 붙은 흔한 명사(우리는·꽃은) — 꾸미는 꼴과 끝이 같아 <see cref="FormOf"/> 가 함께 거른다. 이름에 넣지 않는 것은 같고, 까닭만 바르게 말하려고 가른다
    /// </summary>
    private static readonly HashSet<string> NounsBeforeTopicParticle = new(StringComparer.Ordinal)
    {
        "우리", "나무", "바다", "노래", "커피", "아이", "아기", "엄마", "아빠", "하루", "모두", "여기", "고기", "가게", "카페",
        "맛", "멋", "뜻", "옷", "꽃", "빛", "숲", "잎", "밭", "이웃", "꽃잎", "풀잎", "찻잎", "별빛", "달빛", "햇빛", "불빛", "눈빛",
    };

    /// <summary>명사에 조사 '은/는'이 붙은 말인지 — 우리는·맛은</summary>
    public static bool IsNounWithTopicParticle(string word)
        => word.Length >= 2 && word[^1] is '은' or '는' && NounsBeforeTopicParticle.Contains(word[..^1]);

    public static Form FormOf(string word)
    {
        if (word.Length < 2 || word.Any(ch => ch is < '가' or > '힣')) return Form.None;

        char last = word[^1];
        string beforeFinal = KoreanUtils.Decompose(word[^2]).final;

        if (last is '는' or '된') return Form.Modifier;
        if (last == '은' && StemOnlyFinals.Contains(beforeFinal)) return Form.Modifier;
        if (ModifierForms.Contains(word)) return Form.Modifier;
        if (word.Length >= 3 && (EndsWithAny(word, ModifierEndings)
                || (ModifierPrefixes.Contains(word[0]) && ModifierForms.Contains(word[1..]))))
            return Form.Modifier;

        if (SentenceForms.Contains(word)) return Form.Sentence;
        if (last == '다' && !NounsEndingInDa.Contains(word)
            && (beforeFinal == "ㅂ" || StemOnlyFinals.Contains(beforeFinal)
                || BaseForms.Contains(word) || (word.Length >= 3 && EndsWithAny(word, BaseFormEndings))))
            return Form.Sentence;
        if (last == '게' && EndsWithAny(word, AdverbialEndings)) return Form.Sentence;
        if (last == '고' && (StemOnlyFinals.Contains(beforeFinal) || (word.Length >= 3 && word[^2] == '하'))) return Form.Sentence;
        if (last == '요' && word.Length >= 3 && EndsWithAny(word, PoliteEndings)) return Form.Sentence;

        return Form.None;
    }

    /// <summary>
    /// 활용한 꼴의 명사형 — 맑은 → 맑음, 밝다 → 밝음, 빛나는 → 빛남, 푸른 → 푸름, 배우다 → 배움. 뜻풀이(淸 '맑음'·明 '밝음'·曜 '빛남')와 맞춰
    /// 결을 고를 때만 쓴다. 넣은 꼴을 뜻풀이에 그대로 대지 않는다 — '밝은'은 叡 '밝은 슬기'에만 닿아 빛 결이 움직이지 않았고, '빠른'은 여울
    /// '물살이 빠른 얕은 곳'에 닿아 "뜻이 닿는 '물 · 흐름' 결"이라고 말했다. 명사형을 알 수 없으면 null
    /// </summary>
    public static string? NounForm(string word)
    {
        if (FormOf(word) == Form.None) return null;
        if (word.StartsWith("빛나", StringComparison.Ordinal) || word == "빛난") return "빛남";
        if (word.EndsWith("푸른", StringComparison.Ordinal) || word is "푸르른" or "푸르다") return "푸름";

        var stem = word[..^1];
        return KoreanUtils.Decompose(stem[^1]).final switch
        {
            "ㄺ" or "ㅍ" or "ㄼ" when word[^1] is '은' or '다' or '게' or '고' => stem + "음",
            // 받침 없는 어간 + ㅁ (배우다·배우는 → 배움, 자라다 → 자람). 한 글자(나는 → 남)는 다른 말이 된다
            "" when word[^1] is '는' or '다' && stem.Length >= 2 => stem[..^1] + (char)(stem[^1] + MieumFinal),
            _ => null,
        };
    }

    /// <summary>받침 없는 음절에 더하면 받침 ㅁ 이 되는 값(종성 표의 자리)</summary>
    private const int MieumFinal = 16;

    private static bool EndsWithAny(string word, string[] endings) =>
        endings.Any(e => word.EndsWith(e, StringComparison.Ordinal));
}
