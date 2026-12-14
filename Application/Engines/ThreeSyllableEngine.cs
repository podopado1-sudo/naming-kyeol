using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Engines;

/// <summary>
/// 3글자 이름 추천 엔진 구현
/// 순우리말 모프 조합 + 한자 3글자 + 혼합 방식 지원
/// </summary>
public class ThreeSyllableEngine : IThreeSyllableEngine
{
    // ── 순우리말 앞 조각 (prefix, 2음절) ──
    // 2026-12-01 이름 품질: '온누'(온누리를 자른 조각 — 낱말이 아니다. 혼합 폴백 접두 중 가장 많아 온누주 175·온누혜 170줄)를 지우고,
    // 뜻의 '(고어)' 주석을 뺐다(조합 뜻에 '온 세상(고어) + …'로 그대로 실렸다). '다울'·'미나' 뜻은 검증에서 확인만으로 둔 것이라 그대로다
    private static readonly List<MorphemeEntry> _prefixes = new()
    {
        new("여울", "여울물, 물이 흐르는 곳", "female", "soft"),
        new("다소", "다소곳하다, 조용하고 얌전한", "female", "soft"),
        new("미나", "미나리, 들판의 식물", "female", "soft"),
        new("하늘", "하늘, 천공", "neutral", "neutral"),
        new("바다", "바다, 넓은 바다", "neutral", "strong"),
        new("가을", "가을, 풍요로운 계절", "female", "soft"),
        new("새벽", "새벽, 여명", "neutral", "strong"),
        new("나래", "날개, 비상", "neutral", "neutral"),
        new("아라", "바다, 아름다운 바다", "female", "soft"),
        new("다온", "좋은 일이 다 온다", "neutral", "soft"),
        new("가온", "가운데, 중심", "neutral", "neutral"),
        new("하루", "하루, 소중한 하루", "neutral", "neutral"),
        new("이슬", "이슬, 맑은 물방울", "female", "soft"),
        new("보라", "보라색, 고귀한 빛깔", "female", "soft"),
        new("누리", "세상, 온 세상", "neutral", "neutral"),
        new("채운", "채우다, 가득 채우다", "neutral", "strong"),
        new("한울", "큰 울타리, 하늘", "male", "strong"),
        new("노을", "노을, 저녁놀", "female", "soft"),
        new("마루", "꼭대기, 산마루", "male", "strong"),
        new("나린", "내리다, 하늘에서 내리는", "female", "soft"),
        new("다솜", "사랑", "female", "soft"),
        new("라온", "즐거운", "neutral", "soft"),
        new("바람", "바람, 자유로운 바람", "male", "strong"),
        new("소담", "생김새가 탐스러운", "female", "soft"),
        new("푸른", "푸르다, 청량한", "neutral", "strong"),
        new("별빛", "별의 빛", "female", "soft"),
        new("미르", "용", "male", "strong"),
        new("찬솔", "찬란한 소나무", "male", "strong"),
        new("다울", "다스리다, 다스림", "male", "strong"),
    };

    // ── 순우리말 뒤 조각 (suffix, 1음절) ──
    // 2026-12-01: '님'(존경하는 분)을 뺐다 — 이 조각은 '새벽님·라온님·하루님'처럼 이름 끝이 호칭 접미사로 읽히는 꼴만 만든다
    // (끝 '-요'를 거르는 것과 같은 부류 — 모든 성 × 성별 3 × 톤 3 × 50개 격자에서 591줄·최고 25위, 톤 중립 30개 덤프에는 0줄)
    private static readonly List<MorphemeEntry> _suffixes = new()
    {
        new("결", "결, 순수한 결", "neutral", "soft"),
        new("미", "아름답다", "female", "soft"),
        new("수", "수, 맑은 물", "neutral", "neutral"),
        new("빛", "빛, 밝은 빛", "neutral", "strong"),
        new("솔", "소나무, 곧은 나무", "neutral", "strong"),
        new("별", "별, 반짝이는 별", "female", "soft"),
        new("꽃", "꽃, 아름다운 꽃", "female", "soft"),
        new("비", "비, 촉촉한 비", "female", "soft"),
        new("달", "달, 밝은 달빛", "female", "soft"),
        new("봄", "봄, 시작의 계절", "female", "soft"),
        new("강", "강, 큰 강물", "male", "strong"),
        new("샘", "샘, 맑은 샘물", "neutral", "neutral"),
        new("울", "울타리, 울림", "neutral", "neutral"),
        new("힘", "힘, 강인한 힘", "male", "strong"),
    };

    // 금칙어
    private static readonly HashSet<string> _forbiddenWords = new()
    {
        "바보", "멍청", "못난", "나쁜", "악마", "흉측", "죽음", "병신", "고생", "불행",
        "개나", "씨발", "지랄", "미친"
    };

    // 생활어 충돌
    private static readonly HashSet<string> _collisionWords = new()
    {
        "사과", "바나나", "자동차", "의자", "책상", "침대", "신발", "가방"
    };

    // ── 조합 폴백 전용 거르기 (2026-12-01 이름 품질) ──
    // 조합 폴백은 조각을 이어 붙여 3음절을 만들어, 이름 전체가 낱말이 아니어도 안의 두 음절이 낱말로 읽혔다(김요태국·김원세태 — 11/27 런타임 검증,
    // 김·여아·강함·한자 30개의 11~30위). 공용 낱말 표(ForbiddenWordData)는 2음절 이름과 완전 일치로 보므로 3음절 폴백은 두 음절 창마다 본다.
    // 아래 표는 공용 표에 없지만 폴백 창으로 나온 낱말이다 — 모든 성 × 성별 3 × 톤 3 × 유형 3 × 50개 격자 출력의 창을 사람이 보고 골랐다.
    // 큐레이션 이름에는 창 검사를 하지 않는다(은하수 ⊃ 하수 — 손으로 고른 이름이다).

    /// <summary>공용 낱말 표 밖에서 폴백 두 음절 창으로 나온 낱말(나라 이름·부정·사물 — 격자 덤프 손 검수).</summary>
    private static readonly HashSet<string> FallbackWindowWords = new(StringComparer.Ordinal)
    {
        // 11/27 런타임 검증: 태국(나라 이름 — 실명 10명이라 공용 중립 표에 넣을 수 없다)·세태(世態)
        "태국", "세태",
        // 부정·형벌·죽음(2026-12-01 격자 — 괄호는 그 창이 든 폴백 이름): 수형 受刑(수형지)·태형 笞刑(태형리)·유형 流刑(유형지 = 유형지 流刑地)·
        // 승하 昇遐(승하태)·소복 素服(소복아)·요승 妖僧(요승태)·소인 小人(소인호)·원시 原始(원시중)·리기 利己(누리기)·운우 雲雨(채운우)
        "수형", "태형", "유형", "승하", "소복", "요승", "소인", "원시", "리기", "운우",
        // 낱말로 먼저 읽히는 말: 형태(형태호)·시중(윤시중)·원소(원소혜)·건수(준건수)·요철(요철리)·승리(희승리)·태세(광태세)·운하(채운하)·동태(동태희)·
        // 재건(현재건)·중유(규중유)·운세(채운세)·루주(하루주)·벽지(새벽지)·희소(희소태 — 稀少), 둘째 판(위를 막은 뒤 새로 나온 창): 요동(요동국)·정세(정세건)·소중(소중미)
        "형태", "시중", "원소", "건수", "요철", "승리", "태세", "운하", "동태", "재건", "중유", "운세", "루주", "벽지", "희소",
        "요동", "정세", "소중",
        // 셋째 판(폴백 성별 거르기 뒤): 경리 經理(경리태)·태동 胎動(태동국)
        "경리", "태동",
        // 말끝 조각(세요하)
        "세요",
        // 넷째 판(2026-12-14 사용자 결정 — 50개 요청 격자의 폴백 이름 1,191개를 모두 읽고 반박 검토한 것, 괄호는 그 창이 든 이름):
        // 하중 荷重(하중광·하중빈·하중미·윤하중 — 12개)·태중 胎中(희태중·광태중·호태중)·중수 重水(원중수·형중수·하중수)·명세 明細(명세건·명세원·지명세·명세형·명세련)·
        // 근태 勤怠(근태련·근태소·근태복·근태희)·중세 中世(원중세·하중세)·백원 [배권] '100원'(백원승)
        "하중", "태중", "중수", "명세", "근태", "중세", "백원",
        // 넷째 판 둘째 훑기(위 규칙으로 빈자리를 채우려 새로 올라온 118개): 인중 人中(인중결 — 코 밑 홈)·울울 鬱鬱(다울울·한울울 — '울울하다')
        "인중", "울울",
        // 2026-12-14 사용자 둘째 결정('추천대로' — 넷째 판에서 판정이 갈려 둔 것): 소태(소태나무 · '소태 같다' — 몹시 쓴 맛, 희소태를 막은 '희소'와 같은 창 기준) —
        // 50개 요청 격자 용소태 88·유소태 56(30개 보기 안 56 — 한자 여아 25~28위, 김 28위)·미소태 1줄 → 0. 대가 없는 정리(빈자리는 유하태·유련태·유혜태 — 1위·30개 채움 그대로)
        "소태",
    };

    /// <summary>
    /// 조합 폴백이 만들면 안 되는 이름 — 큐레이션에서 지운 비표준 표기 '보라빛'(표준 '보랏빛')과 같은 꼴(사이시옷 자리 — '바닷빛').
    /// 접두 '보라'·'바다' + 접미 '빛' 조합이 같은 이름을 다시 만든다.
    /// </summary>
    private static readonly HashSet<string> FallbackExcludedNames = new(StringComparer.Ordinal)
    {
        "보라빛", "바다빛",
        // 2026-12-14 사용자 결정(넷째 판) — 이름 전체가 낱말·구절·말끝으로 먼저 읽히는 폴백 이름(창·끝 음절 규칙으로 묶이지 않는 것만 이름째로).
        // 낱말: 바다리(쌍살벌·말벌)·하늘소(곤충)·나래비(줄서기 속어 — 일본어 並び)·새벽종('새벽종이 울렸네')·아라시(일본 그룹 이름·'폭풍')·수원중(수원 + 중학교)
        "바다리", "하늘소", "나래비", "새벽종", "아라시", "수원중",
        // 구절: 하루세('하루 세 번')·바람세('바람의 세기'·'바람이 세다')·가을시('가을 시(詩)')·푸른소('푸른 소')
        "하루세", "바람세", "가을시", "푸른소",
        // 말끝·활용형: 보라지('해 보라지')·푸른지·채운지('채운 지 사흘')·푸른건·채운건('푸른 건')·원하건('원하건 말건')·누리세('누리세(요)')·소담하('소담하다')·
        // 유창혜('유창해' — ㅔ/ㅐ 같은 소리)·새벽임('지금 새벽임')·안세련('안 세련된')
        "보라지", "푸른지", "채운지", "푸른건", "채운건", "원하건", "누리세", "소담하", "유창혜", "새벽임", "안세련",
        // 같은 날 셋째 결정(저녁 점검 review1214): 누리시('누리시다' — 높임 어간, 소담하와 같은 꼴). 3글자 혼합 누리시 23위(덤프 6줄) · 50개 요청 격자 98줄(30개 보기 46 · 최고 15위)
        // 같은 날 넷째 결정(review1214 운영 확인 뒤 사용자 '누리지도 막아줘'): 누리지('누리지 못한' — 보라지와 같은 어간 + 어미 '-지', 누리세·누리시와 같은 '누리-' 활용형). 혼합만 —
        // 50개 요청 격자 94줄(30개 보기 43 = 누리시를 막은 뒤 그 자리에 든 39 + 전부터 4 · 최고 27위)
        "누리시", "누리지",
        // 조사 '-을'로 보이는 꼴: 하늘울[하느룰]·새벽울·바람울('하늘을'·'새벽을'·'바람을')
        "하늘울", "새벽울", "바람울",
        // 실존 인물 + 호칭: 건희샘(성 김·이 — 김건희·이건희 + '쌤')
        "건희샘",
        // 넷째 판 둘째 훑기: 윤창중(실존 인물 — 2013 청와대 대변인 경질), 가을철(낱말 — 지금 격자에는 없지만 조각 '가을'과 끝 '철'(누리철·채운철)이 함께 쓰여 예방)
        "윤창중", "가을철",
        // 2026-12-14 사용자 둘째 결정('추천대로' — 넷째 판에서 판정이 갈려 둔 것): 수혜중('수혜 중' 受惠中)과 같은 꼴(행위 명사 + 중 — 구절로 먼저 읽힌다) 수복중('수복 중' 修復中, 반박 검토).
        // 50개 요청 격자 수혜중 14줄(최고 46위)·수복중 28줄(최고 45위) — 30개 보기 밖. 창 '수혜'·'수복'으로 막지 않는다 — 실명(수혜 144·수복 20명)이라 인수혜·수혜인 같은 이름까지 빠진다
        "수혜중", "수복중",
    };

    /// <summary>
    /// 순우리말 두 음절 조각(<see cref="_prefixes"/>) 뒤에서 낱말 꼬리로 먼저 읽히는 끝 음절(2026-12-14 사용자 결정 — 넷째 판):
    /// '용' 쓰임새 ~용(用)(누리용·나래용·바다용 — '푸른용'은 '푸른 용(龍)'), '호' 배·발사체 이름 ~호(號)(누리호·새벽호·마루호), '형' 호칭·꼴(가온 형(兄)·새벽형(型)),
    /// '중' 학교 줄임(가온중 — 가온중학교가 실제로 있다). 조각이 이름이거나 명사라 앞 조각과 상관없이 같은 꼴로 읽힌다 — 한자 조합의 끝 '용·형'은 <see cref="TrailingAfterRealName"/>
    /// </summary>
    private static readonly HashSet<char> TrailingAfterKoreanPrefix = new() { '용', '호', '형', '중' };

    private static readonly HashSet<string> KoreanPrefixTexts = _prefixes.Select(p => p.Text).ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// 앞 두 글자가 실명(출생 <see cref="RankerEngine.RealNameMinBirths"/>명 이상)일 때 꼬리로 읽히는 끝 음절 — '정희 용(用)'(정희 것)·'정희 형(兄)'.
    /// 하리용·정희용·승희용·지상형·정희형(2026-12-14 넷째 판). 성을 붙이면 '김정희 + 용'으로 끊긴다
    /// </summary>
    private static readonly HashSet<char> TrailingAfterRealName = new() { '용', '형' };

    /// <summary>끝 음절이 인터넷 비하 접미사로 읽히는 것 — '-충(蟲)'(맘충·급식충 꼴: 새벽충·준하충·라온충). 앞 조각과 상관없다(2026-12-14 넷째 판)</summary>
    private static readonly HashSet<char> SlurSuffixSyllables = new() { '충' };

    /// <summary>받침이 장애음(대표음 ㄱ·ㄷ·ㅂ)인 음절 — 뒤 'ㄷ'은 된소리로(새벽동 [새벽똥]), 뒤 'ㄹ'은 [ㄴ]으로(새벽련 [새병년]) 소리 난다</summary>
    private static readonly HashSet<string> ObstruentFinals = new(StringComparer.Ordinal)
        { "ㄱ", "ㄲ", "ㄳ", "ㄺ", "ㄷ", "ㅅ", "ㅆ", "ㅈ", "ㅊ", "ㅌ", "ㅂ", "ㅄ", "ㄿ", "ㅍ", "ㅋ" };

    /// <summary>
    /// 끝 음절이 소리로 놀림말이 되는가(2026-12-14 넷째 판) — 장애음 받침 뒤 '동'은 [똥](새벽동), 받침 ㅁ·ㅇ·장애음 뒤 '련'은 [년](소담련 [소담년] — 여자를 낮잡는 말).
    /// 받침 ㄴ 뒤 '련'은 순우리말 두 음절 조각 뒤(혼합 P1 꼴 — 채운련·푸른련·가온련)에서만 [년]이다: 두 음절 낱말 + 한자 한 음절 경계는 표준 발음법 제20항 다만
    /// (생산량 [생산냥]·동원령 [동원녕])대로 ㄴ+ㄹ 이 [ㄴㄴ](둘째 훑기). 한자 세 음절 안(하윤련 [하율련])과 받침 ㄹ 뒤는 [ㄹㄹ]이라 걸지 않는다
    /// </summary>
    public static bool EndsWithSlurSound(string name)
    {
        if (name.Length < 2) return false;
        var prevFinal = KoreanUtils.Decompose(name[^2]).final;
        return name[^1] switch
        {
            '동' => ObstruentFinals.Contains(prevFinal),
            '련' => prevFinal is "ㅁ" or "ㅇ" || ObstruentFinals.Contains(prevFinal)
                    || (prevFinal == "ㄴ" && name.Length == 3 && KoreanPrefixTexts.Contains(name[..2])),
            _ => false,
        };
    }

    /// <summary>문장 어미·호칭으로 읽히는 끝 음절 — '…국요'처럼 이름 끝이 '-요'면 말끝처럼 들린다(11/27 런타임 검증).</summary>
    private static readonly HashSet<char> SentenceEndingSyllables = new() { '요' };

    /// <summary>
    /// 조합 폴백 '성 + 실명' 꼴의 첫 음절 — 성으로 먼저 읽히는 외자 성 82개(2026-12-02 사용자 결정 '추천대로' — 인계 12/01 '정해 주실 것'의 3글자 줄, '폴백만 막기').
    /// 원태호(원 + 태호 3,313명)·유소혜(유 + 소혜 303명)처럼 첫 음절이 성이고 뒤 두 글자가 실명이면 3음절 이름이 남의 성명으로 읽힌다 — 아이 성을 붙이면 성 두 개 + 이름처럼 들린다(김원태호).
    /// 목록 = dump-gen 격자의 성 89 가운데 외자(흔한 성 65 + 희귀 성 17 — `Api/Tools/GenerationDump.AllSurnames`, 복성 7 제외)이고, 큐레이션 한자 절 검사
    /// (`ThreeSyllableNameQualityTests.Curated_HanjaSection_NoDumpGridSurnamePlusRealName`)와 같은 목록이다 — 두 경로가 같은 꼴을 같은 기준으로 본다.
    /// 엔진은 덤프 도구를 참조하지 않으므로 여기 적고 테스트(`NameQualityTables1202Tests`)가 dump-gen 목록과 같은지 고정한다.
    /// 성씨 대표 한자 표(`SurnameData.RepresentativeHanja` — 외자 약 150)를 쓰지 않은 까닭: 아(阿)·미(米)·인(印)·호(扈)처럼 이름 첫 음절로 더 흔한 드문 성까지 담아
    /// 아라 + 혜·미나 + 혜처럼 순우리말 조각이 앞인 이름까지 잡는다(12/01 덤프 폴백 726줄 — 이 목록은 307줄). 큐레이션은 손으로 고른 이름이라 이 검사를 걸지 않는다.
    /// </summary>
    private static readonly HashSet<char> SurnameLikeFirstSyllableSet =
        ("김 이 박 최 정 강 조 윤 장 임 한 오 서 신 권 황 안 송 류 전 홍 고 문 양 손 배 백 허 유 남 " +
         "심 노 하 곽 성 차 주 우 구 민 나 진 지 엄 채 원 천 방 공 현 함 변 염 여 추 도 소 석 선 설 마 길 연 위 표 " +
         "탁 봉 피 옥 제 모 국 어 은 편 용 예 경 사 빈 두 감")
        .Split(' ').Select(s => s[0]).ToHashSet();

    /// <summary>폴백 '성 + 실명' 꼴의 첫 음절 목록(읽기 전용 — 테스트가 dump-gen 격자와 대조한다).</summary>
    public static IReadOnlySet<char> SurnameLikeFirstSyllables => SurnameLikeFirstSyllableSet;

    /// <summary>폴백 '성 + 실명' 꼴의 실명 문턱 — 뒤 두 글자의 출생 수(2008~2019 남 + 여). 큐레이션 한자 절 검사와 같은 100명</summary>
    public const int SurnamePlusRealNameMinBirths = 100;

    // ── 큐레이션된 3글자 이름 DB ──
    // data/three-syllable-curated.json에서 로드. 하드코딩 제거 (2026-04, B-2 후속 옵션 B Step 1)
    private static IReadOnlyList<CuratedThreeSyllableEntry> _curatedNames
        => ThreeSyllableCuratedLoader.Entries;

    // 이하 기존 하드코딩 리스트는 데이터 파일로 이전됨. 참조용 주석만 보존.
    /*
        // ── 순우리말 3글자 (여성/부드러움) ──
        new("여울결", "여울물이 흐르는 맑은 결", "pure-korean", "female", "soft", 85),
        new("다소미", "다소곳하고 아름다운 사람", "pure-korean", "female", "soft", 83),
        new("이슬빛", "맑은 이슬의 빛", "pure-korean", "female", "soft", 82),
        new("노을빛", "저녁 노을의 빛", "pure-korean", "female", "soft", 84),
        new("봄나래", "봄날의 날개", "pure-korean", "female", "soft", 83),
        new("봄이슬", "봄날의 맑은 이슬", "pure-korean", "female", "soft", 81),
        new("이슬별", "이슬처럼 맑은 별", "pure-korean", "female", "soft", 82),
        new("별빛꽃", "별빛처럼 피어난 꽃", "pure-korean", "female", "soft", 80),
        new("가을별", "가을밤의 별", "pure-korean", "female", "soft", 83),
        new("노을결", "노을빛 고운 결", "pure-korean", "female", "soft", 82),
        new("나린별", "하늘에서 내려온 별", "pure-korean", "female", "soft", 81),
        new("보람빛", "보람찬 빛", "pure-korean", "female", "soft", 80),
        new("다솜빛", "사랑의 빛", "pure-korean", "female", "soft", 82),
        new("소담빛", "탐스러운 빛", "pure-korean", "female", "soft", 81),
        new("아라별", "바다(고어)의 별", "pure-korean", "female", "soft", 83),
        new("나래빛", "날개의 빛", "pure-korean", "female", "soft", 80),
        new("보라빛", "고귀한 보라색 빛", "pure-korean", "female", "soft", 81),
        new("라온별", "즐거운 별", "pure-korean", "female", "soft", 80),
        new("별빛결", "별빛의 고운 결", "pure-korean", "female", "soft", 82),
        new("물빛결", "맑은 물빛의 결", "pure-korean", "female", "soft", 80),

        // ── 순우리말 3글자 (중성/중립) ──
        new("가온빛", "가운데의 빛, 중심이 되는 빛", "pure-korean", "neutral", "neutral", 85),
        new("하늘빛", "하늘의 푸른 빛", "pure-korean", "neutral", "neutral", 86),
        new("가람빛", "강(가람)의 빛", "pure-korean", "neutral", "neutral", 82),
        new("나루빛", "나루터의 빛", "pure-korean", "neutral", "neutral", 80),
        new("누리빛", "온 세상의 빛", "pure-korean", "neutral", "neutral", 83),
        new("해오름", "해가 떠오르다", "pure-korean", "neutral", "neutral", 85),
        new("비나리", "빌다, 축복하다", "pure-korean", "neutral", "neutral", 82),
        new("다온결", "좋은 일이 다 오는 결", "pure-korean", "neutral", "neutral", 83),
        new("가온결", "가운데의 결, 중심의 결", "pure-korean", "neutral", "neutral", 84),
        new("한결빛", "한결같은 빛", "pure-korean", "neutral", "neutral", 82),
        new("하루빛", "소중한 하루의 빛", "pure-korean", "neutral", "neutral", 81),
        new("라온빛", "즐거운 빛", "pure-korean", "neutral", "neutral", 80),

        // ── 순우리말 3글자 (남성/강인함) ──
        new("한울빛", "큰 하늘의 빛", "pure-korean", "male", "strong", 84),
        new("바다솔", "바다의 소나무", "pure-korean", "male", "strong", 83),
        new("솔바람", "소나무 사이 바람", "pure-korean", "male", "strong", 85),
        new("마루빛", "꼭대기의 빛", "pure-korean", "male", "strong", 82),
        new("세찬빛", "세차고 힘찬 빛", "pure-korean", "male", "strong", 83),
        new("한빛솔", "큰 빛의 소나무", "pure-korean", "male", "strong", 81),
        new("미르빛", "용의 빛", "pure-korean", "male", "strong", 82),
        new("새벽별", "새벽의 별", "pure-korean", "neutral", "strong", 84),
        new("달빛솔", "달빛 아래 소나무", "pure-korean", "neutral", "neutral", 83),
        new("별빛솔", "별빛 아래 소나무", "pure-korean", "neutral", "neutral", 82),
        new("솔빛결", "소나무빛의 결", "pure-korean", "neutral", "neutral", 81),
        new("하늘솔", "하늘의 소나무", "pure-korean", "neutral", "strong", 83),
        new("바다별", "바다의 별", "pure-korean", "neutral", "strong", 82),
        new("풀빛결", "풀빛의 결", "pure-korean", "neutral", "soft", 79),
        new("하늘결", "하늘의 결", "pure-korean", "neutral", "soft", 83),
        new("달빛결", "달빛의 결", "pure-korean", "neutral", "soft", 82),
        new("가을빛", "가을의 빛", "pure-korean", "neutral", "soft", 83),
        new("봄빛솔", "봄빛의 소나무", "pure-korean", "neutral", "neutral", 80),
        new("가을솔", "가을의 소나무", "pure-korean", "neutral", "neutral", 80),
        new("나래솔", "날개의 소나무", "pure-korean", "neutral", "neutral", 81),

        // ── 한자 기반 3글자 (여성/부드러움) ──
        new("서연빈", "고운 연꽃의 빛", "hanja", "female", "soft", 84),
        new("하연주", "하늘 연꽃의 구슬", "hanja", "female", "soft", 83),
        new("지연서", "연못 연꽃의 서리", "hanja", "female", "soft", 82),
        new("예원빈", "예쁜 동산의 빛", "hanja", "female", "soft", 83),
        new("채연서", "빛깔 연꽃의 서광", "hanja", "female", "soft", 82),
        new("다인서", "많은 인연의 서광", "hanja", "female", "soft", 81),
        new("하윤서", "하늘 빛남의 서광", "hanja", "female", "soft", 84),
        new("예서윤", "예쁘고 빛나는 윤기", "hanja", "female", "soft", 83),
        new("수아린", "맑고 빛나는 아이", "hanja", "female", "soft", 82),
        new("소윤빈", "맑은 윤기의 빛", "hanja", "female", "soft", 81),
        new("나윤서", "나아가는 윤기 서광", "hanja", "female", "soft", 80),
        new("채윤서", "화사한 윤기 서광", "hanja", "female", "soft", 82),

        // ── 한자 기반 3글자 (남성/강인함) ──
        new("도현우", "도를 깨달은 현명한 씩씩함", "hanja", "male", "strong", 84),
        new("민서준", "영민한 서광의 준수함", "hanja", "male", "strong", 83),
        new("서현우", "서린 현명한 씩씩함", "hanja", "male", "strong", 82),
        new("민준서", "영민하고 준수한 서광", "hanja", "male", "strong", 83),
        new("도윤서", "도를 닦고 빛나는 서광", "hanja", "male", "strong", 82),
        new("지호연", "지혜와 호연지기의 인연", "hanja", "male", "strong", 81),
        new("현우진", "현명하고 씩씩한 진취력", "hanja", "male", "strong", 83),
        new("도준혁", "도를 닦은 준수한 혁신", "hanja", "male", "strong", 82),
        new("서준호", "서린 준수한 호연지기", "hanja", "male", "strong", 81),
        new("민호준", "영민한 호연지기 준수함", "hanja", "male", "strong", 80),

        // ── 한자 기반 3글자 (중성) ──
        new("민지혜", "영민한 지혜", "hanja", "neutral", "neutral", 83),
        new("하연서", "하늘 연꽃 서광", "hanja", "neutral", "neutral", 82),
        new("도하윤", "도를 닦은 하늘 윤기", "hanja", "neutral", "neutral", 81),
        new("서윤하", "서린 윤기 하늘", "hanja", "neutral", "neutral", 82),
        new("시우연", "시작하는 비의 인연", "hanja", "neutral", "neutral", 80),
        new("윤서하", "빛나는 서광 하늘", "hanja", "neutral", "neutral", 81),

        // ── 혼합형 3글자 ──
        new("하늘빈", "하늘의 빛(빈)", "mixed", "neutral", "soft", 82),
        new("별빛윤", "별빛의 윤기", "mixed", "neutral", "soft", 81),
        new("솔빛준", "소나무빛의 준수함", "mixed", "male", "strong", 80),
        new("가온서", "가운데의 서광", "mixed", "neutral", "neutral", 82),
        new("나래윤", "날개의 빛남", "mixed", "neutral", "soft", 81),
        new("다솜서", "사랑의 서광", "mixed", "female", "soft", 80),
        new("마루준", "꼭대기의 준수함", "mixed", "male", "strong", 81),
        new("이슬윤", "이슬의 윤기", "mixed", "female", "soft", 82),
        new("누리서", "세상의 서광", "mixed", "neutral", "neutral", 80),
        new("바람준", "바람의 준수함", "mixed", "male", "strong", 80),
    };
    */

    public async Task<List<ThreeSyllableCandidate>> GenerateCandidatesAsync(
        string lastName,
        string gender,
        string tone,
        string nameType,
        int count)
    {
        // count 범위 보정
        count = Math.Clamp(count, 1, 50);

        var candidates = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();
        // 큐레이션 이름 — 결과 순서에서 조합 폴백보다 늘 앞선다(아래 정렬). 후보 DTO(IThreeSyllableEngine.cs)는 그대로 두고 엔진 안에서만 가른다
        var curatedNames = new HashSet<string>(StringComparer.Ordinal);

        // 1단계: 큐레이션 DB에서 조건 맞는 이름 우선 선택
        var curatedCandidates = GetCuratedCandidates(lastName, gender, tone, nameType);
        foreach (var c in curatedCandidates)
        {
            if (!seen.Contains(c.Name))
            {
                seen.Add(c.Name);
                candidates.Add(c);
                curatedNames.Add(c.Name);
            }
        }

        // 2단계: 부족하면 기존 모프 조합으로 보충 — '부족'은 아래 거르기를 지난 큐레이션 수로 판단한다. 옛 판단은 거르기 전 수라
        // 큐레이션이 count 개 이상 있다가 거르기(금칙어·생활어·성 경계·음운·부정 연상)에서 빠지면 보충 없이 모자란 채로 냈다
        // (박·혼합·남아·부드러움 10개 요청 → 7개, 같은 조건 20개 요청은 20개 — 2026-11-27 검토 뒤 실측)
        if (candidates.Count(PassesNameFilters) < count)
        {
            List<ThreeSyllableCandidate> morphCandidates;
            switch (nameType.ToLower())
            {
                case "pure-korean":
                    morphCandidates = GeneratePureKoreanCandidates(lastName, gender, tone);
                    break;
                case "hanja":
                    morphCandidates = GenerateHanjaCandidates(lastName, gender, tone);
                    break;
                case "mixed":
                    morphCandidates = GenerateMixedCandidates(lastName, gender, tone);
                    break;
                default:
                    morphCandidates = GeneratePureKoreanCandidates(lastName, gender, tone);
                    break;
            }

            foreach (var c in morphCandidates)
            {
                if (!seen.Contains(c.Name))
                {
                    seen.Add(c.Name);
                    candidates.Add(c);
                }
            }
        }

        candidates = candidates.Where(PassesNameFilters).ToList();

        // 금칙어/부정적 발음 거르기 — 큐레이션 보충 판단(2단계)과 최종 목록이 같은 술어를 쓴다
        bool PassesNameFilters(ThreeSyllableCandidate c) =>
            !ContainsForbiddenWord(c.Name)
            && !ContainsCollisionWord(c.Name)
            // 생성 경로 공용 거르기(NamingPrinciples.SurnameRejectReason, 2026-11-27 BE-4): 성과 같은 첫 글자(이 + 이슬윤), 공용 금칙어(이름 안·성과 이름 경계)
            && NamingPrinciples.SurnameRejectReason(lastName, c.Name) == null
            // 이름 전체가 생성 전용 낱말·부정 동음(원형과 두음 꼴) — 큐레이션에도 건다(2026-12-01 R6 G7, 한자 조합 폴백의 CommonRejectReason 과 같은 판정).
            // 3음절은 지금 표와 거의 겹치지 않는다 — 표가 늘면 따라온다
            && WordNameReason(c.Name) == null
            // 음운 하드필터 (2026-04-21 옵션 C Phase 2):
            // 존재 불가 이름(박가/밥보/맛다류 동일자음 중복)만 배제.
            // 경음화/비음화/격음화 등 자연 변동은 통과.
            // 성 안의 경계는 보지 않는다 — 성 마지막 음절부터(성과 이름 경계 + 이름 안). 옛 검사는 성 + 이름 전체라 '독고'(ㄱ+ㄱ) 안에서 걸려 독고 씨 결과가 0개였다(2026-11-27)
            && !KoreanUtils.IsPhonologicallyBlocked(SurnameBoundaryAndName(lastName, c))
            // 형태소 부정연상 하드필터 (2026-04-21 옵션 C Phase 3):
            // "허하X", "박하X", "안돼X" 등 성+이름이 명백한 부정 의미 단어를 형성하면 배제.
            // 기존 AestheticEngine이 감점 처리하던 걸 ThreeSyllableEngine도 사전 필터로 공유.
            // DetectNegativePatterns가 "성명조합_부정연상:" 접두사로 반환하는 결과만 차단 대상.
            && !HasSurnameNameNegativeAssociation(c.FullName);

        // gender/tone 보너스를 발음 점수에 가산하여 정렬
        var normalizedGender = (gender ?? "none").ToLower();
        var normalizedTone = (tone ?? "neutral").ToLower();
        foreach (var c in candidates)
        {
            c.PronunciationScore += CalculateGenderToneBonus(
                c.GenderTag, c.ToneTag, normalizedGender, normalizedTone);
            c.PronunciationScore = Math.Min(c.PronunciationScore, 100);
        }

        // 큐레이션 먼저(발음 점수 내림차순), 조합 폴백은 그 뒤에서만(발음 점수 내림차순) 상위 count개.
        // 옛 정렬은 발음 점수 하나라 한자 조합(감점 없음 + 성별·톤 일치 +12)이 큐레이션을 이겨, '한자' 유형을 10개 → 20개로 늘리면
        // 앞에 보이던 큐레이션 이름(윤서하·민지혜)이 빠지고 '김요태빈·김요태국·김요하빈 …'(20개 중 15개가 '요')이 자리를 채웠다
        // (2026-11-27 three-syllable-hanja-combos-outrank). 감점만으로는 그 가산이 상쇄해 순서를 지킬 수 없어 갈래로 나눈다.
        // 화면 점수는 발음 점수 그대로라 큐레이션 끝 이름보다 높은 폴백 점수가 뒤에 올 수 있다
        var curated = candidates.Where(c => curatedNames.Contains(c.Name)).OrderByDescending(c => c.PronunciationScore).ToList();
        var fallback = candidates.Where(c => !curatedNames.Contains(c.Name)).OrderByDescending(c => c.PronunciationScore).ToList();

        // 성별 무관 요청의 순우리말 유형은 상위 3에 genderTag 마다 첫 후보를 하나씩(2026-12-08 결정 6-3 — 순서만, 점수·태그·개수 그대로).
        // 개수로 자르기 전에 건다(/smart 3글자 탭은 유형마다 몇 개라 자른 뒤에는 남자 태그가 없다). 태그 첫 후보는 큐레이션 묶음 안에서만 찾는다 —
        // 폴백이 큐레이션보다 앞서지 않게(위 '큐레이션 먼저' 계약). 큐레이션에 그 태그가 없으면 원래 순서의 다음 후보로 채운다. 한자·혼합 유형과 male·female 요청은 그대로
        if (normalizedGender == "none" && nameType.ToLower() is not ("hanja" or "mixed")) // 그 밖의 값은 위 switch 처럼 순우리말
            curated = NoneGenderTopMix.Arrange(curated, c => c.GenderTag, SpreadKeys);

        // 같은 첫 음절·같은 끝 음절을 각각 2개까지 먼저(2026-12-11 사용자 결정 — 순서만). 차례는 2개 안 큐레이션 → 미룬 큐레이션 → 2개 안 폴백 → 미룬 폴백이고
        // 셈은 하나다(큐레이션 '-빛' 둘이 앞에 있으면 폴백 '-빛'도 미룬다). 12/11 격자(89성 × 성별 3 × 톤 3 × 유형 3)에서 상위 10 에 같은 음절이 셋 이상인 호출이
        // 2,403 중 1,837 → 345 — 남는 것은 큐레이션이 모자란 곳(남아 '-빛', 혼합 '-윤'·'-준')이다. 폴백을 섞으면 풀리지만 '큐레이션 먼저'가 깨진다.
        // 어느 이름이 앞인지는 그보다 앞선 이름만으로 정해지므로 개수를 늘려도 앞의 이름은 그대로다(10개 요청 = 20개 요청의 앞 10개)
        var counter = new SyllableSpread.Counter();
        var (curatedKept, curatedDeferred) = SyllableSpread.Split(curated, SpreadKeys, counter);
        var (fallbackKept, fallbackDeferred) = SyllableSpread.Split(fallback, SpreadKeys, counter);
        // 폴백끼리는 같은 첫 음절의 셋째가 첫째·둘째보다 앞서지 않는다(2026-11-27 캡 — '여울X'·'요X' 같은 조각 조립 군집). 위에서 끝 음절 때문에 미룬 이름을
        // 점수순으로만 이으면 혼합 20개 요청에서 폴백의 같은 첫 음절이 셋 이상인 호출이 14 → 104 로 는다. 미루기는 순서의 선호이지 거르기가 아니다
        // (1차 수정은 거르기라 혼합 30개 요청이 흔한 성 대부분에서 25~26개·박 남아 부드러움 20개 요청이 17개로 줄었다 — 2026-11-27 검토)
        var (fallbackFront, fallbackBack) = SyllableSpread.Split(fallbackKept.Concat(fallbackDeferred), FirstSyllableKey);

        var top = curatedKept.Concat(curatedDeferred).Concat(fallbackFront).Concat(fallbackBack).Take(count).ToList();

        // 음운 특성 노트 부착 (감점 없음, Explanation 용도):
        // 상위 후보에만 생성해서 불필요한 연산 절감.
        foreach (var c in top)
        {
            c.PhonologyNotes = KoreanUtils.DescribePhonology(c.FullName);
        }

        return await Task.FromResult(top);
    }

    /// <summary>
    /// 큐레이션 DB에서 조건에 맞는 이름을 선택하여 ThreeSyllableCandidate로 변환
    /// </summary>
    private List<ThreeSyllableCandidate> GetCuratedCandidates(
        string lastName, string gender, string tone, string nameType)
    {
        var normalizedType = nameType.ToLower();
        var results = new List<ThreeSyllableCandidate>();

        var filtered = _curatedNames.Where(c =>
        {
            // 이름 타입 필터 (default -> pure-korean)
            var targetType = normalizedType;
            if (targetType != "pure-korean" && targetType != "hanja" && targetType != "mixed")
                targetType = "pure-korean";

            if (c.NameType != targetType) return false;

            // 성별 필터
            if (gender == "male" && c.Gender == "female") return false;
            if (gender == "female" && c.Gender == "male") return false;

            // 톤 필터
            if (tone == "soft" && c.Tone == "strong") return false;
            if (tone == "strong" && c.Tone == "soft") return false;

            // 3글자인지 확인
            if (c.Name.Length != 3) return false;

            return true;
        });

        foreach (var curated in filtered)
        {
            var fullName = lastName + curated.Name;
            var pronScore = EvaluateFourSyllablePronunciation(lastName, curated.Name);

            if (pronScore < 30) continue; // 발음이 어색하면 제외

            // 큐레이션 이름은 가산 적용 — 발음 평가가 주, 큐레이션 보너스가 보조
            // (Math.Max로 강제 끌어올리면 변별력 잃어 점수가 한 곳에 몰림)
            var curatedBonus = Math.Max(0, (curated.BaseScore - 70) * 0.4);
            var adjustedScore = pronScore + curatedBonus;

            // 큐레이션 이름의 Components: prefix(2글자) + suffix(1글자) 또는 한자 3글자 형태
            var components = BuildCuratedComponents(curated);

            results.Add(new ThreeSyllableCandidate
            {
                Name = curated.Name,
                FullName = fullName,
                Meaning = curated.Meaning,
                NameType = curated.NameType,
                Components = components,
                PronunciationScore = adjustedScore,
                GenderTag = curated.Gender,
                ToneTag = curated.Tone
            });
        }

        return results;
    }

    /// <summary>
    /// 큐레이션 이름의 Components 생성.
    /// 한자 열(<see cref="CuratedThreeSyllableEntry.Hanja"/>)이 있으면 그것으로 나눈다 — 한자 음절은 조합 폴백과 같은 '海(해)' 꼴, 이어진 한글 음절은 한 조각
    /// (하늘빈 '--彬' → 하늘 + 彬(빈), 별찬해 '-燦-' → 별 + 燦(찬) + 해). 화면(lib/specialty-candidates.ts)이 이 꼴의 한자를 카드 한자 자리와 평가 링크로 옮긴다.
    /// 한자 열이 없거나 꼴이 맞지 않으면 옛 규칙: hanja 타입은 1글자씩 3개, pure-korean·mixed 는 앞 두 음절 + 끝 음절
    /// </summary>
    public static List<string> BuildCuratedComponents(CuratedThreeSyllableEntry curated)
    {
        var byColumn = ComponentsFromHanjaColumn(curated.Name, curated.Hanja);
        if (byColumn != null) return byColumn;

        if (curated.NameType == "hanja")
        {
            // 한자 3글자: 각 글자를 독립 요소로
            return new List<string>
            {
                curated.Name[0].ToString(),
                curated.Name[1].ToString(),
                curated.Name[2].ToString()
            };
        }

        // pure-korean / mixed: prefix(2) + suffix(1)
        return new List<string>
        {
            curated.Name[..2],
            curated.Name[2..],
        };
    }

    /// <summary>
    /// 한자 열 → 조각. 열은 이름과 같은 수의 표시(한자 한 글자 또는 '-')여야 하고 한자가 하나 이상이어야 한다 — 아니면 null(옛 규칙으로).
    /// 한자는 Rune 으로 센다(확장 영역 글자도 한 칸).
    /// </summary>
    private static List<string>? ComponentsFromHanjaColumn(string name, string? hanja)
    {
        if (string.IsNullOrEmpty(hanja)) return null;
        var marks = hanja.EnumerateRunes().Select(r => r.ToString()).ToList();
        if (marks.Count != name.Length || marks.All(m => m == "-")) return null;

        var pieces = new List<string>();
        var korean = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (marks[i] == "-")
            {
                korean.Append(name[i]);
                continue;
            }
            if (!HanjaData.IsHanCodePoint(marks[i])) return null;
            if (korean.Length > 0) { pieces.Add(korean.ToString()); korean.Clear(); }
            pieces.Add($"{marks[i]}({name[i]})");
        }
        if (korean.Length > 0) pieces.Add(korean.ToString());
        return pieces;
    }

    /// <summary>
    /// 순우리말 모프 폴백 감점 (Step 3, 2026-04-21).
    /// 기계적 prefix+suffix 조합("허다소결")이 큐레이션(BaseScore~80)을 이기지 못하도록
    /// 발음 점수에서 차감. 단, 발음 자체가 매우 좋은 조합은 감점 후에도 충분히 경쟁력 유지.
    /// </summary>
    private const double PureKoreanFallbackPenalty = 15.0;

    /// <summary>
    /// 혼합형 폴백 감점 — 순수 조합이라 신뢰도가 낮아 pure-korean과 유사하게 감점.
    /// </summary>
    private const double MixedFallbackPenalty = 12.0;

    /// <summary>
    /// 한자 3글자 조합 폴백 감점 (2026-11-27) — 혼합형과 같은 강도. 옛 한자 조합만 감점이 없어 발음 점수 그대로(83~88) 큐레이션과 겨뤘다.
    /// 순서는 감점이 아니라 '큐레이션 먼저' 정렬이 지킨다(GenerateCandidatesAsync) — 감점은 화면 점수를 다른 유형의 조합과 같은 기준으로 맞춘다.
    /// </summary>
    private const double HanjaFallbackPenalty = 12.0;

    /// <summary>순서 손질이 세는 음절 — 첫 음절·끝 음절(<see cref="SyllableSpread"/>). 옛 폴백 첫 음절 캡(2)도 같은 개수라 여기로 합쳤다(2026-12-11)</summary>
    private static readonly Func<ThreeSyllableCandidate, string>[] SpreadKeys = { c => SyllableSpread.First(c.Name), c => SyllableSpread.Last(c.Name) };

    private static readonly Func<ThreeSyllableCandidate, string>[] FirstSyllableKey = { c => SyllableSpread.First(c.Name) };

    /// <summary>
    /// 순우리말 3글자 생성: prefix(2음절) + suffix(1음절)
    /// 큐레이션 DB에 없는 조합은 기계적 폴백이므로 <see cref="PureKoreanFallbackPenalty"/> 감점.
    /// </summary>
    private List<ThreeSyllableCandidate> GeneratePureKoreanCandidates(
        string lastName, string gender, string tone)
    {
        var results = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();

        var filteredPrefixes = FilterMorphemes(_prefixes, gender, tone);
        var filteredSuffixes = FilterMorphemes(_suffixes, gender, tone);

        foreach (var prefix in filteredPrefixes)
        {
            foreach (var suffix in filteredSuffixes)
            {
                var name = prefix.Text + suffix.Text;
                if (name.Length != 3) continue;
                if (seen.Contains(name)) continue;
                seen.Add(name);
                if (FallbackRejectReason(name, gender) != null) continue; // 낱말 창·말끝·지운 표기(보라빛)

                var fullName = lastName + name;
                var pronScore = EvaluateFourSyllablePronunciation(lastName, name);

                if (pronScore < 30) continue; // 발음이 너무 어색하면 제외

                // 폴백 감점 적용 — 큐레이션보다 아래로 내림
                var adjustedScore = Math.Max(pronScore - PureKoreanFallbackPenalty, 25.0);

                results.Add(new ThreeSyllableCandidate
                {
                    Name = name,
                    FullName = fullName,
                    Meaning = $"{prefix.Meaning} + {suffix.Meaning}",
                    NameType = "pure-korean",
                    Components = new List<string> { prefix.Text, suffix.Text },
                    PronunciationScore = adjustedScore,
                    GenderTag = ResolveCombinedGender(prefix.Gender, suffix.Gender),
                    ToneTag = ResolveCombinedTone(prefix.Tone, suffix.Tone)
                });
            }
        }

        return results;
    }

    /// <summary>
    /// 한자 3글자 생성: Core Dataset(Core_v1) 티어 기반 결정론적 조합.
    /// 2026-04 B-2 후속 옵션 B Step 2 — 랜덤 샘플링 제거, NamePoolEngine과 같은 패턴.
    /// Tier1: Core_v1 × Core_v1 × Core_v1 (검수 완료)
    /// Tier2: Core × Tier2(대법원+CJK Basic) 폴백
    /// </summary>
    private List<ThreeSyllableCandidate> GenerateHanjaCandidates(
        string lastName, string gender, string tone)
    {
        var results = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();

        // 1음절 Reading 한자만 (3한자=3음절 이름). 불용(ForbiddenNameHanjaSet)·뜻 없는 글자는 생성 풀에서 뺀다 — /name·/evaluate 와 같은 술어(HanjaSelector.IsUsableNameHanja, 2026-10-27).
        // 코어셋(Core_v1)은 오행 검수 커버리지라 불용 글자도 들어 있어 Tier 1 도 거른다
        var allHanja = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1 && HanjaSelector.IsUsableNameHanja(h))
            .ToList();

        // 성별/톤 필터
        allHanja = FilterHanjaByGenderTone(allHanja, gender, tone);
        // 약자 양보 — 같은 독음에 약자 아닌 글자가 이 풀에 있으면 약자를 뺀다(HanjaSelector.Select 와 같은 규칙, 2026-12-01).
        // 옛 풀은 불용만 걸러 嬪 '아내 빈'(彬 이 있는데)·主 '임금 주/주인 주'·虎 '범 호'가 조합에 그대로 들어갔다(11/27 런타임 검증 — 요태빈 耀太嬪)
        allHanja = YieldWeakToAlternatives(allHanja);

        // ── Tier 1: Core Dataset v1 (검수 완료) ─────────────────────────
        var coreHanja = allHanja.Where(h => h.Source == "Core_v1").ToList();
        var natureCore  = SortByQuality(coreHanja.Where(h => h.Category == "자연").ToList());
        var virtueCore  = SortByQuality(coreHanja.Where(h => h.Category == "덕목").ToList());
        var conceptCore = SortByQuality(coreHanja.Where(h => h.Category == "개념").ToList());
        var otherCore   = SortByQuality(coreHanja.Where(h =>
            h.Category == "기타" || string.IsNullOrEmpty(h.Category)).ToList());

        // ── Tier 2: 대법원 등재 + CJK Basic + 뜻 있음 (Core 외 보충) ─────
        var tier2 = allHanja.Where(h =>
            h.Source != "Core_v1" &&
            h.IsGovernmentListed &&
            HanjaData.IsInCjkBasicRange(h.Character) &&
            !string.IsNullOrEmpty(h.Meaning)).ToList();

        var natureTier2  = SortByQuality(tier2.Where(h => h.Category == "자연").ToList());
        var virtueTier2  = SortByQuality(tier2.Where(h => h.Category == "덕목").ToList());
        var conceptTier2 = SortByQuality(tier2.Where(h => h.Category == "개념").ToList());

        // ── 1순위: Core × Core × Core 조합 ───────────────────────────────
        GenerateThreeHanjaCombos(natureCore,  virtueCore,  conceptCore, lastName, gender, results, seen, maxPerList: 10);
        GenerateThreeHanjaCombos(virtueCore,  conceptCore, natureCore,  lastName, gender, results, seen, maxPerList: 10);
        GenerateThreeHanjaCombos(conceptCore, natureCore,  virtueCore,  lastName, gender, results, seen, maxPerList: 10);
        GenerateThreeHanjaCombos(natureCore,  natureCore,  virtueCore,  lastName, gender, results, seen, maxPerList: 8);
        GenerateThreeHanjaCombos(virtueCore,  virtueCore,  conceptCore, lastName, gender, results, seen, maxPerList: 8);

        // Core "기타"도 검수 완료자이므로 허용 (NamePoolEngine과 동일 정책)
        if (results.Count < 80)
        {
            GenerateThreeHanjaCombos(natureCore, virtueCore,  otherCore, lastName, gender, results, seen, maxPerList: 8);
            GenerateThreeHanjaCombos(natureCore, otherCore,   virtueCore, lastName, gender, results, seen, maxPerList: 6);
        }

        // ── 2순위: Core × Tier2 (Core 풀이 모자랄 때 보충) ───────────────
        if (results.Count < 50)
        {
            GenerateThreeHanjaCombos(natureCore, virtueCore, conceptTier2, lastName, gender, results, seen, maxPerList: 6);
            GenerateThreeHanjaCombos(virtueCore, natureCore, virtueTier2,  lastName, gender, results, seen, maxPerList: 6);
            GenerateThreeHanjaCombos(natureCore, virtueTier2, conceptCore, lastName, gender, results, seen, maxPerList: 6);
        }

        // ── 3순위: Tier2 × Tier2 × Tier2 폴백 (매우 드물게 발동) ────────
        if (results.Count < 20)
        {
            GenerateThreeHanjaCombos(natureTier2, virtueTier2, conceptTier2, lastName, gender, results, seen, maxPerList: 6);
        }

        return results;
    }

    /// <summary>
    /// 3한자 조합 생성 헬퍼. 품질 순 리스트에서 상위 maxPerList개씩 전수 조합.
    /// 같은 한자 중복 배제, 발음 점수 30 미만 제외, seen HashSet으로 중복 방지.
    /// </summary>
    private void GenerateThreeHanjaCombos(
        List<HanjaData.HanjaInfo> list1,
        List<HanjaData.HanjaInfo> list2,
        List<HanjaData.HanjaInfo> list3,
        string lastName,
        string gender,
        List<ThreeSyllableCandidate> results,
        HashSet<string> seen,
        int maxPerList)
    {
        if (list1.Count == 0 || list2.Count == 0 || list3.Count == 0) return;

        foreach (var h1 in list1.Take(maxPerList))
        {
            // 이름 첫 음절 두음(룡·림·녀 — 자모 규칙, NamingPrinciples.ViolatesInitialDueum). 옛 조합은 '김룡요호'를 냈다
            if (h1.Reading.Length != 1 || NamingPrinciples.ViolatesInitialDueum(h1.Reading[0])) continue;

            foreach (var h2 in list2.Take(maxPerList))
            {
                // 같은 독음 — 옛 검사는 글자 객체 비교라 元·園 처럼 다른 글자의 같은 소리('원원X')를 거르지 못했다
                if (h1.Reading == h2.Reading) continue;

                foreach (var h3 in list3.Take(maxPerList))
                {
                    if (h3.Reading == h1.Reading || h3.Reading == h2.Reading) continue;

                    var name = h1.Reading + h2.Reading + h3.Reading;
                    if (name.Length != 3) continue;
                    if (seen.Contains(name)) continue;
                    seen.Add(name);

                    // 생성 경로 공용 관문(NamingPrinciples.CommonRejectReason — 성과 같은 첫 글자·금칙어(이름 안·성 경계)·생활어·부정 동음·생성 전용 낱말).
                    // 옛 조합은 엔진 안 금칙어 14단어만 봤다
                    if (NamingPrinciples.CommonRejectReason(lastName, name) != null) continue;
                    // 3음절 폴백 전용 — 두 음절 창의 낱말(태국·세태)·말끝 '-요'(2026-12-01)
                    if (FallbackRejectReason(name, gender) != null) continue;

                    var pronScore = EvaluateFourSyllablePronunciation(lastName, name);
                    if (pronScore < 30) continue;

                    results.Add(new ThreeSyllableCandidate
                    {
                        Name = name,
                        FullName = lastName + name,
                        Meaning = BuildHanjaMeaning(h1, h2, h3),
                        NameType = "hanja",
                        Components = new List<string>
                        {
                            $"{h1.Character}({h1.Reading})",
                            $"{h2.Character}({h2.Reading})",
                            $"{h3.Character}({h3.Reading})"
                        },
                        // 폴백 감점(혼합형과 같은 강도) — 하한 28 도 혼합형과 같다
                        PronunciationScore = Math.Max(pronScore - HanjaFallbackPenalty, 28.0),
                        GenderTag = ResolveHanjaGender(h1, h2, h3),
                        ToneTag = ResolveHanjaTone(h1, h2, h3)
                    });
                }
            }
        }
    }

    /// <summary>
    /// 한자 목록을 관련성 점수 내림차순 + Character Ordinal(동점시) 정렬.
    /// NamePoolEngine의 SortByQuality와 동일 로직. Core_v1/S등급 가점 자동 반영.
    /// </summary>
    private static List<HanjaData.HanjaInfo> SortByQuality(List<HanjaData.HanjaInfo> list)
    {
        return list
            .Where(h => !string.IsNullOrEmpty(h.Reading))
            .OrderByDescending(HanjaData.CalculateRelevanceScore)
            .ThenBy(h => h.Character, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// 혼합형: 순우리말 prefix + 한자 suffix 또는 한자 prefix + 순우리말 suffix.
    /// Step 3 (2026-04-21): 결정론화 — OrderBy(Guid.NewGuid()) + Random 제거,
    /// SortByQuality 기반 상위 N개 한자로 전수 조합. 폴백 감점 <see cref="MixedFallbackPenalty"/> 적용.
    /// </summary>
    private List<ThreeSyllableCandidate> GenerateMixedCandidates(
        string lastName, string gender, string tone)
    {
        var results = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();

        var filteredPrefixes = FilterMorphemes(_prefixes, gender, tone);
        var filteredSuffixes = FilterMorphemes(_suffixes, gender, tone);

        // 불용(ForbiddenNameHanjaSet)·뜻 없는 글자는 생성 풀에서 뺀다 — /name·/evaluate 와 같은 술어(HanjaSelector.IsUsableNameHanja, 2026-10-27) — 결과에 {Character}({Meaning}) 로 그대로 보인다
        var hanjaList = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1 && HanjaSelector.IsUsableNameHanja(h))
            .ToList();
        hanjaList = FilterHanjaByGenderTone(hanjaList, gender, tone);
        hanjaList = YieldWeakToAlternatives(hanjaList); // 약자 양보(한자 조합과 같은 규칙 — 主·虎)

        // 결정론적 정렬: Core_v1/S등급/대법원 가점 순, 동점은 Character Ordinal
        var meaningfulHanja = SortByQuality(
            hanjaList.Where(h => !string.IsNullOrEmpty(h.Meaning)).ToList())
            .Take(60)
            .ToList();

        // 패턴 1: 순우리말 prefix(2) + 한자 suffix(1)
        foreach (var prefix in filteredPrefixes)
        {
            foreach (var hanja in meaningfulHanja)
            {
                // 2음절 순우리말 낱말 뒤 '아'(娥·雅) — 받침 뒤는 부르는 말(새벽아·소담아), 모음 뒤는 모음이 이어진 어색한 꼴(누리아·나래아·미나아)이다
                // (2026-12-01 검증 — 받침 유무와 관계없이 막는다. 덤프 25~30위)
                if (hanja.Reading == "아") continue;
                var name = prefix.Text + hanja.Reading;
                if (name.Length != 3) continue;
                if (seen.Contains(name)) continue;
                seen.Add(name);
                if (FallbackRejectReason(name, gender) != null) continue;

                var fullName = lastName + name;
                var pronScore = EvaluateFourSyllablePronunciation(lastName, name);
                if (pronScore < 30) continue;

                var adjustedScore = Math.Max(pronScore - MixedFallbackPenalty, 28.0);

                results.Add(new ThreeSyllableCandidate
                {
                    Name = name,
                    FullName = fullName,
                    // 한자 뜻은 그 독음의 훈 하나(GlossForReading — 옛 뜻은 사전 Meaning 통째라 '임금 주/주인 주/심지 주'·'바꿀 태/기쁠 태, 날카로울 예'가 실렸다)
                    Meaning = $"{prefix.Meaning} + {GlossOf(hanja)}",
                    NameType = "mixed",
                    Components = new List<string> { prefix.Text, $"{hanja.Character}({hanja.Reading})" },
                    PronunciationScore = adjustedScore,
                    GenderTag = prefix.Gender,
                    ToneTag = prefix.Tone
                });
            }
        }

        // 패턴 2: 한자 2글자 prefix + 순우리말 suffix(1) — 결정론적 상위 조합
        // 상위 품질 한자만 쓰도록 Take(20) × Take(20)으로 제한 (최대 400 조합 × suffix)
        var topHanjaForPrefix = meaningfulHanja.Take(20).ToList();
        foreach (var h1 in topHanjaForPrefix)
        {
            foreach (var h2 in topHanjaForPrefix)
            {
                if (h1 == h2) continue;

                var hanjaPrefix = h1.Reading + h2.Reading;
                if (hanjaPrefix.Length != 2) continue;

                foreach (var suffix in filteredSuffixes)
                {
                    var name = hanjaPrefix + suffix.Text;
                    if (name.Length != 3) continue;
                    if (seen.Contains(name)) continue;
                    seen.Add(name);
                    if (FallbackRejectReason(name, gender) != null) continue;

                    var fullName = lastName + name;
                    var pronScore = EvaluateFourSyllablePronunciation(lastName, name);
                    if (pronScore < 30) continue;

                    var adjustedScore = Math.Max(pronScore - MixedFallbackPenalty, 28.0);

                    results.Add(new ThreeSyllableCandidate
                    {
                        Name = name,
                        FullName = fullName,
                        Meaning = $"{GlossOf(h1)} + {GlossOf(h2)} + {suffix.Meaning}",
                        NameType = "mixed",
                        Components = new List<string>
                        {
                            $"{h1.Character}({h1.Reading})",
                            $"{h2.Character}({h2.Reading})",
                            suffix.Text
                        },
                        PronunciationScore = adjustedScore,
                        GenderTag = suffix.Gender,
                        ToneTag = suffix.Tone
                    });

                    if (results.Count >= 300) return results;
                }
            }
        }

        return results;
    }

    /// <summary>
    /// 4음절(성+이름3) 발음 조화 평가
    /// 보편 작명 원리(NamingPrinciples) + 3글자 특화(받침 개수, 파열음 연속) 결합.
    /// </summary>
    private double EvaluateFourSyllablePronunciation(string lastName, string name)
    {
        if (string.IsNullOrEmpty(lastName) || name.Length < 3) return 60.0;

        var fullName = lastName + name;
        double score = 0;

        // 보편 원리 — 성씨 연음 (0~25)
        score += NamingPrinciples.EvalSurnameFlow(lastName, name) * 25;

        // 보편 원리 — 이름 첫-둘째 글자 페어 (0~12)
        var r1 = name[0].ToString();
        var r2 = name[1].ToString();
        var r3 = name[2].ToString();
        score += NamingPrinciples.EvalRhythm(r1, r2) * 12;

        // 보편 원리 — 초성 다양성: 3 페어 평균 (0~12)
        double initDiv = (
            NamingPrinciples.EvalInitialDiversity(r1, r2)
            + NamingPrinciples.EvalInitialDiversity(r2, r3)
            + NamingPrinciples.EvalInitialDiversity(r1, r3)
        ) / 3.0;
        score += initDiv * 12;

        // 보편 원리 — 음령오행 상생: 첫-둘째 글자 (0~8)
        score += NamingPrinciples.EvalOhaengSynergy(r1, r2) * 8;

        // 3글자 특화 — 받침 개수 (4음절 중 받침 2개 이하가 이상적, 최대 +8)
        var finalCount = KoreanUtils.CountFinalConsonants(fullName);
        if (finalCount <= 1) score += 8;
        else if (finalCount == 2) score += 4;
        else if (finalCount >= 3) score -= (finalCount - 2) * 5;

        // 3글자 특화 — 강한 파열음 연속 패널티
        if (KoreanUtils.HasConsecutiveStrongPlosives(fullName)) score -= 10;

        // 동일 자음 반복 패널티
        if (KoreanUtils.HasSameConsonantRepetition(fullName)) score -= 8;

        score += 15; // 기본 보정 (이전 25 → 15로 축소)

        return Math.Max(0, Math.Min(100, score));
    }

    /// <summary>
    /// 성별/톤 기준으로 모프 조각 필터링
    /// </summary>
    private List<MorphemeEntry> FilterMorphemes(
        List<MorphemeEntry> morphemes, string gender, string tone)
    {
        return morphemes.Where(m =>
        {
            // 성별 필터
            if (gender == "male" && m.Gender == "female") return false;
            if (gender == "female" && m.Gender == "male") return false;

            // 톤 필터
            if (tone == "soft" && m.Tone == "strong") return false;
            if (tone == "strong" && m.Tone == "soft") return false;

            return true;
        }).ToList();
    }

    /// <summary>
    /// 한자 성별/톤 필터링
    /// </summary>
    private List<HanjaData.HanjaInfo> FilterHanjaByGenderTone(
        List<HanjaData.HanjaInfo> hanjaList, string gender, string tone)
    {
        return hanjaList.Where(h =>
        {
            if (gender == "male" && h.GenderPref == HanjaData.GenderPreference.Female) return false;
            if (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Male) return false;
            if (tone == "soft" && h.TonePref == HanjaData.TonePreference.Strong) return false;
            if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft) return false;
            return true;
        }).ToList();
    }

    /// <summary>
    /// 한자 3글자 의미 조합 — 글자마다 '柔(부드러울 유)' 꼴, 훈은 그 독음의 훈 하나(<see cref="GlossOf"/>).
    /// 옛 조합은 사전 Meaning 통째라 다른 독음의 훈·부정 훈까지 보였다(유창주 '創(비롯할 창/다칠 창)' 87줄 — 2026-12-01 덤프)
    /// </summary>
    private static string BuildHanjaMeaning(
        HanjaData.HanjaInfo h1,
        HanjaData.HanjaInfo h2,
        HanjaData.HanjaInfo h3)
        => string.Join(" + ", new[] { h1, h2, h3 }.Select(h => $"{h.Character}({GlossOf(h)})"));

    /// <summary>
    /// 한자 한 글자의 훈 — 그 독음으로 읽히는 조각 하나(<see cref="HanjaData.GlossForReading"/> — /evaluate 의미 메모·/name 조합 카드와 같은 헬퍼).
    /// 다중 훈 글자는 조각 안의 빗금 갈래(兌 '바꿀 태/기쁠 태')까지 나뉘어 첫 갈래만 남는다. 뜻이 없으면 독음
    /// </summary>
    public static string GlossOf(HanjaData.HanjaInfo h)
    {
        var gloss = HanjaData.GlossForReading(h.Meaning, h.Reading);
        return string.IsNullOrEmpty(gloss) ? h.Reading : gloss;
    }

    /// <summary>
    /// 약자 양보 — 같은 독음에 약자(<see cref="HanjaData.IsWeakGivenNameHanja"/>)가 아닌 글자가 풀에 있으면 약자를 뺀다.
    /// 대안이 없는 독음의 약자는 남는다(배제가 아니라 양보 — HanjaSelector.Select 와 같은 규칙). 풀은 성별·톤을 거른 뒤의 것이라 대안도 그 요청에서 쓸 수 있는 글자다
    /// </summary>
    public static List<HanjaData.HanjaInfo> YieldWeakToAlternatives(List<HanjaData.HanjaInfo> pool)
    {
        var readingsWithStrong = pool
            .Where(h => !HanjaData.IsWeakGivenNameHanja(h.Character))
            .Select(h => h.Reading)
            .ToHashSet(StringComparer.Ordinal);
        return pool.Where(h => !HanjaData.IsWeakGivenNameHanja(h.Character) || !readingsWithStrong.Contains(h.Reading)).ToList();
    }

    /// <summary>
    /// 조합 폴백 이름만의 거르기(2026-12-01) — 큐레이션에서 지운 꼴(보라빛)과 이름째 낱말·구절(<see cref="FallbackExcludedNames"/>), 말끝 '-요', 두 음절 창이 낱말(공용 생성 전용 낱말 표·부정 동음·생활어·
    /// <see cref="FallbackWindowWords"/>), 낱말 꼬리(순우리말 조각 + 용·호·형·중, 실명 + 용·형 — 2026-12-14), 놀림 끝(-충·[똥]·[년] — 2026-12-14),
    /// 성 + 실명 꼴(<see cref="ReadsAsSurnamePlusRealName"/> — 2026-12-02). 걸리면 이유 코드, 아니면 null.
    /// 큐레이션 이름에는 쓰지 않는다(창 검사는 조각을 이어 만든 이름의 문제다 — 큐레이션의 성 + 실명 꼴은 손으로 고른 것이라 그대로 둔다, 사용자 결정 12/02)
    /// </summary>
    public static string? FallbackRejectReason(string name, string? gender = null)
    {
        if (string.IsNullOrEmpty(name)) return "empty";
        if (FallbackExcludedNames.Contains(name)) return "excluded-name";
        if (SentenceEndingSyllables.Contains(name[^1])) return "sentence-ending";
        for (int i = 0; i + 2 <= name.Length; i++)
        {
            var window = name.Substring(i, 2);
            if (FallbackWindowWords.Contains(window)
                || ForbiddenWordData.IsGeneratedWordName(window)
                || ForbiddenWordData.IsNegativeHomophoneName(window)
                || ForbiddenWordData.IsCollisionWithCommonWord(window))
                return "word-window";
        }
        if (name.Length == 3 && TrailingAfterKoreanPrefix.Contains(name[2]) && KoreanPrefixTexts.Contains(name[..2])) return "korean-prefix-tail";
        if (name.Length == 3 && TrailingAfterRealName.Contains(name[2]) && NameGenderData.NameCounts(name[..2], RankerEngine.RealNameMinBirths) != null) return "real-name-tail";
        if (SlurSuffixSyllables.Contains(name[^1]) || EndsWithSlurSound(name)) return "slur-tail";
        if (ReadsAsSurnamePlusRealName(name)) return "surname-plus-real-name";
        if (LeansOppositeByBothHalves(name, gender)) return "opposite-gender";
        return null;
    }

    /// <summary>
    /// 3음절 이름이 '성 + 실명'으로 읽히는가 — 첫 음절이 <see cref="SurnameLikeFirstSyllables"/>(dump-gen 격자 외자 성 82)이고 뒤 두 글자가
    /// 출생 <see cref="SurnamePlusRealNameMinBirths"/>명 이상 실명(<see cref="NameGenderData.NameCounts"/>). 원태호·안태호(태호)·유소혜·채운호(운호) —
    /// 12/01 덤프 폴백 307줄(한자 277·혼합 30). 조합 폴백만 쓴다(2026-12-02 사용자 결정)
    /// </summary>
    public static bool ReadsAsSurnamePlusRealName(string name)
        => name.Length == 3
           && SurnameLikeFirstSyllableSet.Contains(name[0])
           && NameGenderData.NameCounts(name[1..], SurnamePlusRealNameMinBirths) != null;

    /// <summary>3글자 이름의 성별 결로 보는 출생 통계 문턱 — 두 글자 실명이 한쪽으로 이만큼 기울면 그 성별(NamingPrinciples 라벨 문턱과 같은 70%)</summary>
    private const double HalfLeanThreshold = 0.70;

    /// <summary>
    /// 앞 두 글자·뒤 두 글자가 모두 출생 통계(20명 이상 — <see cref="NameGenderData.NameCounts"/>)에서 요청 성별의 반대쪽으로 70% 이상 기우는가 —
    /// 큐레이션 성별 태그와 같은 규칙(2026-12-01). 갈리거나 통계가 없으면 거르지 않는다. 조합 폴백만 쓴다 — 큐레이션은 태그가 이 규칙을 따른다
    /// (Tests/ThreeSyllableNameQualityTests). 큐레이션 한자 절이 성별마다 20개 남짓이 되며 30개 요청의 뒤쪽이 폴백으로 차서, 여아 요청에
    /// 인태하(인태·태하 모두 남 96% 이상)가 85줄 나왔다(같은 날 덤프)
    /// </summary>
    private static bool LeansOppositeByBothHalves(string name, string? gender)
    {
        if (gender is not ("male" or "female") || name.Length != 3) return false;
        var front = HalfLean(name[..2]);
        return front != null && front != gender && front == HalfLean(name[1..]);
    }

    private static string? HalfLean(string twoSyllables)
    {
        if (NameGenderData.NameCounts(twoSyllables) is not { } n) return null;
        double female = (double)n.f / (n.m + n.f);
        return female >= HalfLeanThreshold ? "female" : female <= 1 - HalfLeanThreshold ? "male" : null;
    }

    /// <summary>
    /// 이름 전체가 생성 전용 낱말(<see cref="ForbiddenWordData.IsGeneratedWordName"/>)·부정 동음(<see cref="ForbiddenWordData.IsNegativeHomophoneName"/>)인가 —
    /// 원형과 첫 음절 두음 꼴(<see cref="NamingPrinciples.ApplyInitialDueum"/>) 둘 다(NamingPrinciples.CommonRejectReason 과 같은 판정). 큐레이션·폴백 모두에 건다(2026-12-01 R6 G7)
    /// </summary>
    public static string? WordNameReason(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (ForbiddenWordData.IsNegativeHomophoneName(name)) return "negative-homophone";
        if (ForbiddenWordData.IsGeneratedWordName(name)) return "word-name";
        var dueumName = NamingPrinciples.ApplyInitialDueum(name[0]) + name[1..];
        if (dueumName != name && (ForbiddenWordData.IsGeneratedWordName(dueumName) || ForbiddenWordData.IsNegativeHomophoneName(dueumName)))
            return "word-name";
        return null;
    }

    /// <summary>
    /// prefix와 suffix의 성별 태그를 합산하여 최종 성별 결정
    /// 둘 다 neutral이면 neutral, 하나라도 specific이면 그 값 사용
    /// </summary>
    private static string ResolveCombinedGender(string g1, string g2)
    {
        if (g1 != "neutral") return g1;
        return g2;
    }

    /// <summary>
    /// prefix와 suffix의 톤 태그를 합산하여 최종 톤 결정
    /// </summary>
    private static string ResolveCombinedTone(string t1, string t2)
    {
        if (t1 != "neutral") return t1;
        return t2;
    }

    /// <summary>
    /// 한자 3글자의 GenderPref를 종합하여 gender 태그 결정
    /// </summary>
    private static string ResolveHanjaGender(
        HanjaData.HanjaInfo h1, HanjaData.HanjaInfo h2, HanjaData.HanjaInfo h3)
    {
        int maleCount = 0, femaleCount = 0;
        foreach (var h in new[] { h1, h2, h3 })
        {
            if (h.GenderPref == HanjaData.GenderPreference.Male) maleCount++;
            else if (h.GenderPref == HanjaData.GenderPreference.Female) femaleCount++;
        }
        if (maleCount > femaleCount) return "male";
        if (femaleCount > maleCount) return "female";
        return "neutral";
    }

    /// <summary>
    /// 한자 3글자의 TonePref를 종합하여 tone 태그 결정
    /// </summary>
    private static string ResolveHanjaTone(
        HanjaData.HanjaInfo h1, HanjaData.HanjaInfo h2, HanjaData.HanjaInfo h3)
    {
        int softCount = 0, strongCount = 0;
        foreach (var h in new[] { h1, h2, h3 })
        {
            if (h.TonePref == HanjaData.TonePreference.Soft) softCount++;
            else if (h.TonePref == HanjaData.TonePreference.Strong) strongCount++;
        }
        if (softCount > strongCount) return "soft";
        if (strongCount > softCount) return "strong";
        return "neutral";
    }

    /// <summary>
    /// gender/tone 정확 매칭 시 보너스 점수 부여 (neutral 제외)
    /// </summary>
    private static double CalculateGenderToneBonus(
        string entryGender, string entryTone,
        string requestedGender, string requestedTone)
    {
        double bonus = 0;

        // gender 정확 매칭 보너스
        if (requestedGender != "none" && entryGender == requestedGender)
            bonus += 7;

        // tone 정확 매칭 보너스
        if (requestedTone != "neutral" && entryTone == requestedTone)
            bonus += 5;

        return bonus;
    }

    /// <summary>음운 하드필터에 넘길 문자열 — 성 마지막 음절 + 이름(성 글자 사이의 경계는 성 탓이라 보지 않는다). 성이 없으면 이름.</summary>
    private static string SurnameBoundaryAndName(string? lastName, ThreeSyllableCandidate c)
        => string.IsNullOrEmpty(lastName) ? c.Name : lastName[^1] + c.Name;

    /// <summary>
    /// 금칙어 포함 체크
    /// </summary>
    private bool ContainsForbiddenWord(string name)
    {
        foreach (var word in _forbiddenWords)
        {
            if (name.Contains(word)) return true;
        }
        return false;
    }

    /// <summary>
    /// 생활어 충돌 체크
    /// </summary>
    private bool ContainsCollisionWord(string name)
    {
        foreach (var word in _collisionWords)
        {
            if (name.Contains(word) || word.Contains(name)) return true;
        }
        return false;
    }

    /// <summary>
    /// 성+이름이 명백한 부정 의미 단어를 형성하는지 체크.
    /// MorphemeAnalyzer.DetectNegativePatterns의 "성명조합_부정연상:" 결과만 필터링 대상.
    /// 나머지(동사/형용사_형태, 부정적_형태소_조합)는 AestheticEngine 감점으로 위임.
    /// 2026-04-21 옵션 C Phase 3.
    /// </summary>
    private static bool HasSurnameNameNegativeAssociation(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return false;

        var patterns = MorphemeAnalyzer.DetectNegativePatterns(fullName);
        foreach (var p in patterns)
        {
            if (p.StartsWith("성명조합_부정연상:", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 순우리말 모프 조각 데이터 클래스
    /// </summary>
    private class MorphemeEntry
    {
        public string Text { get; }
        public string Meaning { get; }
        public string Gender { get; } // male, female, neutral
        public string Tone { get; }   // soft, strong, neutral

        public MorphemeEntry(string text, string meaning, string gender, string tone)
        {
            Text = text;
            Meaning = meaning;
            Gender = gender;
            Tone = tone;
        }
    }

    // CuratedThreeSyllableName 내부 클래스는 삭제됨.
    // 이제 Data.CuratedThreeSyllableEntry (three-syllable-curated.json 로더)를 사용.
}
