namespace NameForm.Application.Engines.Data;

/// <summary>
/// 성과 이름을 이어 읽으면 생기는 낱말 — 생성 경로 공용 관문(<see cref="NamingPrinciples.SurnameWordRejectReason"/>)이 쓰는 손 표(2026-12-01 이름 품질 묶음).
/// <para>
/// 이름 단위 낱말 표(<see cref="ForbiddenWordData.GeneratedEverydayNouns"/>·<see cref="ForbiddenWordData.GeneratedNegativeOrKinshipWords"/>)를 성 경계에 통째로 걸지 않는다 —
/// 그렇게 하면 성명 474개·흔한 실명 49개가 걸렸다(검증 갈래 실측). 그래서 생성 결과 덤프(dump-gen — 엔진 9종 격자)를 사람이 보고 고른 쌍과 성명만 둔다.
/// 넣는 기준(결정표 R5): 부정·비하·놀림으로 읽히는 경계만. 큰 성 × 흔한 첫 음절(허 + 영X·강 + 도X·유 + 서X)은 막지 않고 <see cref="SurnameBoundaryCautions"/> 에만 둔다.
/// 중립 낱말로 읽히는 쌍(이 + 마루X '이마'·우 + 유X '우유')은 놀림·부정이 아니라 두지 않는다(사용자 결정 대기 목록).
/// </para>
/// 줄 주석 = 결정표(q1201 decisions.json)의 덤프 근거 — 2026-12-01 덤프(생년월일 2025-03-02)에서 그 성 + 이름이 오른 엔진과 순위.
/// </summary>
public static class SurnameBoundaryData
{
    /// <summary>(성, 이름 앞부분, 이어 읽은 말) — 성이 정확히 같고 이름이 앞부분으로 시작하면 막는다. 복성은 가운데 경계(황보 + 지X → '보지').</summary>
    public readonly record struct BoundaryWord(string Surname, string Prefix, string Reading);

    /// <summary>
    /// 막는 성 경계 47쌍. 필수 글자에서 사용자가 그 앞부분 음절을 직접 고른 경우는 막지 않는다(이 + 별을 넣으라는 요청의 '이별수' — 결정표 R5).
    /// </summary>
    public static readonly IReadOnlyList<BoundaryWord> SurnameBoundaryWords = new BoundaryWord[]
    {
        new("노", "예", "노예"),     // 奴隸 — 3갈래 검증 모두 막음(첫 음절 '예' 5위라 손실이 크지만 비하 강도가 가장 크다). 3글자 노+예준서 1위·순우리말 노+예린 5위·창의 노+예현 8위
        new("황보", "지", "보지"),   // 복성 가운데 경계 비속어 — 3글자 황보+지윤하 3위·희귀 성씨 황보+지미 4위
        new("제갈", "보", "갈보"),   // 비속어(복성 가운데 경계) — 3글자 제갈+보슬비 19위
        new("피", "해", "피해"),     // 被害 — 순우리말 피+해찬 4위·해솔 6위, 기본 추천 피+해진 9위
        new("추", "해", "추해"),     // '추하다' — 창의 추+해람 2위, 순우리말 추+해찬 5위
        new("추", "한", "추한"),     // '추하다' 관형형 — 기본 추천 추+한주 3위, 3글자 추+한솔이 4위
        new("추", "태", "추태"),     // 醜態 — 기본 추천 추+태유 4위·태윤 10위
        new("추", "남", "추남"),     // 醜男 — 창의 추+남훈 29위
        new("사", "형", "사형"),     // 死刑 — 희귀 성씨 사+형지 1위
        new("사", "채", "사채"),     // 私債 — 3글자 사+채연서 13위, 창의 사+채미 17위
        new("사", "별", "사별"),     // 死別 — 3글자 사+별찬해 5위(사는 아주 작은 성, 별X 드묾)
        new("사", "지", "사지"),     // 死地·四肢 — 3글자 사+지윤하 3위, 희귀 성씨 사+지용 4위
        new("빈", "소", "빈소"),     // 殯所 — 희귀 성씨 빈+소호 3위·소미 8위
        new("빈", "민", "빈민"),     // 貧民 — 3글자 빈+민지혜 6위
        new("변", "소", "변소"),     // 便所 — 순우리말 변+소망 17위
        new("변", "비", "변비"),     // 便祕 — 3글자 변+비나리 24위
        new("모", "유", "모유"),     // 母乳 — 창의 모+유슬 1위, 3글자 모+유진하 1위, 기본 추천 모+유수 2위
        new("고", "인", "고인"),     // 故人 — 창의 고+인주 2위(고는 큰 성이지만 인X 첫 음절 49위)
        new("독고", "인", "고인"),   // 故人(복성 가운데 경계) — 희귀 성씨 독고+인주 1위
        new("고", "환", "고환"),     // 睾丸 — 창의 고+환서 10위, 기본 추천 고+환주 10위(환X 84위)
        new("독고", "환", "고환"),   // 睾丸(복성 가운데 경계) — 희귀 성씨 독고+환나 13위
        new("위", "선", "위선"),     // 僞善 — 희귀 성씨 위+선주 1위
        new("이", "별", "이별"),     // 離別 — 3글자 이+별찬해 5위·별이슬 8위(필수 글자에서 '별'을 고른 186줄은 그대로)
        new("노", "환", "노환"),     // 老患 — 기본 추천 노+환주 5위
        new("나", "환", "나환"),     // 癩患 — 기본 추천 나+환주 8위(이름 단위 '나환'과 같은 판단)
        new("도", "태", "도태"),     // 淘汰('도태남') — 기본 추천 도+태유 4위·태연 8위
        new("장", "애", "장애"),     // 障礙 — 기본 추천 장+애준 7위(애X 첫 음절 103위)
        new("원", "한", "원한"),     // 怨恨 — 기본 추천 원+한리 4위·한주 10위
        new("예", "수", "예수"),     // 예수(Jesus) — 기본 추천 예+수민 9위(예는 아주 작은 성)
        new("제", "수", "제수"),     // 弟嫂(친족 호칭) — 기본 추천 제+수민 9위, 3글자 제+수아린 10위
        new("차", "별", "차별"),     // 差別 — 3글자 차+별찬해 5위
        new("채", "무", "채무"),     // 債務 — 창의 채+무결 7위
        new("구", "라", "구라"),     // '구라'(거짓말 속어) — 창의 구+라영 1위, 3글자 구+라온하 1위
        new("소", "주", "소주"),     // 燒酒 — 기본 추천 소+주선 2위
        new("탁", "주", "탁주"),     // 濁酒 — 기본 추천 탁+주선 5위
        new("탁", "한", "탁한"),     // '탁하다' 관형형 — 희귀 성씨 탁+한주 1위(탁 + 하X 는 낱말을 이루지 않아 막지 않는다 — 11/27 결정)
        new("탁", "아", "탁아"),     // 託兒(아이를 가리키는 말) — 3글자 탁+아라별 2위, 희귀 성씨 탁+아서 3위
        new("봉", "건", "봉건"),     // 封建 — 희귀 성씨 봉+건리 2위
        new("봉", "지", "봉지"),     // '봉지'(속어) — /search 희귀 성씨 탭 봉+지하 2위
        new("엄", "마", "엄마"),     // 엄마 — 3글자 엄+마루빛 2위(마X 첫 음절 109위)
        new("임", "마", "임마"),     // '임마'(이놈아) — 3글자 임+마루빛 2위
        new("하", "마", "하마"),     // 河馬(체형 놀림) — 3글자 하+마루준 1위
        new("안", "마", "안마"),     // 按摩 — 순우리말 안+마루빛 2위, 3글자 안+마루준 2위
        new("노", "비", "노비"),     // 奴婢 — 3글자 노+비나리 24위
        new("피", "고", "피고"),     // 被告 — 순우리말 피+고른 24위
        new("하", "인", "하인"),     // 下人 — 창의 하+인주 2위·인석 5위(인X 첫 음절 49위라 '큰 성 × 흔한 첫 음절'이 아니다)
        new("허", "무", "허무"),     // 虛無 — 창의 허+무결 7위(무X 첫 음절 78위)
    };

    /// <summary>
    /// 막지 않고 주의만 둘 성 경계 20쌍 — 큰 성 × 흔한 첫 음절이라 막으면 실명이 많이 빠진다(허 + 영X·강 + 도X '강도윤'·유 + 서X).
    /// 생성 관문은 이 표를 보지 않는다. 후보 카드의 '참고할 점'(BuildCautions)이 같은 자리에 싣도록 둔 표다(뜻 갈래 몫 — 2026-12-01 결정표 meaning).
    /// </summary>
    public static readonly IReadOnlyList<BoundaryWord> SurnameBoundaryCautions = new BoundaryWord[]
    {
        new("허", "영", "허영"),     // 虛榮 — 영X 실명이 많고 필수 글자 1,351줄은 사용자 선택
        new("허", "세", "허세"),     // 虛勢 — 세 첫 음절 24위
        new("허", "수", "허수"),     // 虛數 — 수 9위
        new("원", "수", "원수"),     // 怨讐 — 수 9위
        new("하", "수", "하수"),     // 下水 — 수 9위, 은하수 보호
        new("고", "아", "고아"),     // 孤兒 — 아 25위(고아라·고아성)
        new("독고", "아", "고아"),   // 孤兒(복성 가운데 경계)
        new("강", "도", "강도"),     // 强盜 — 도 17위(강도윤·강도현)
        new("백", "수", "백수"),     // 白手
        new("유", "서", "유서"),     // 遺書 — 서 2위
        new("안", "주", "안주"),     // 按酒 — 주 16위
        new("손", "해", "손해"),     // 損害
        new("양", "주", "양주"),     // 洋酒
        new("공", "주", "공주"),     // 公主 — 남아 요청에서 특히
        new("여", "우", "여우"),     // 가벼운 놀림 — 우정 585명 보호
        new("어", "미", "어미"),     // '어미'
        new("나", "태", "나태"),     // 懶怠 — 권태윤 허용(11/27)과 같은 꼴
        new("남", "용", "남용"),     // 濫用 — 남은 큰 성
        new("김", "치", "김치"),     // 사용자가 고른 '치'(필수 글자)에서만 나온다
        new("남궁", "상", "궁상"),   // 窮狀(복성 가운데 경계) — 사용자가 고른 '상'에서만 나온다
    };

    /// <summary>
    /// 성명 전체가 낱말인 것(완전 일치) — 값은 그 성별 요청에서만 막을 때의 성별(null 이면 늘). 필수 글자에서 그 음절을 골라도 막는다(이 + '호'를 골라도 이호선 하나만 빠진다 — R3).
    /// 이름 단위 표에 넣으면 그 이름이 모든 성에서 빠지므로(하선·호선·유식·대한) 성명으로만 둔다.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string?> FullNameWords = new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["이하선"] = null,     // 耳下腺 — 필수 글자 이+하(첫) 1위, 기본 추천 7줄·쌍둥이 5줄
        ["이호선"] = null,     // 2호선 — 기본 추천 1위(41줄)
        ["오호선"] = null,     // 5호선 — 기본 추천 1위(6줄)
        ["사호선"] = null,     // 4호선 — 기본 추천 2위(6줄)
        ["구호선"] = null,     // 9호선 — 쌍둥이 4위(5줄)
        ["육호선"] = null,     // 6호선 — 덤프 0줄, 같은 꼴 예방
        ["이유식"] = null,     // 離乳食 — 필수 글자 이+식(끝) 1위(8줄)
        ["지하철"] = null,     // 지하철 — 쌍둥이 5위(하철은 낱말이 아니라 이름 단위로는 거르지 않는다)
        ["최대한"] = null,     // 最大限 — 필수 글자 최+대(첫) 4위(대한 실명 1,001명 — 이름은 남긴다)
        ["유원지"] = null,     // 遊園地 — 창의 3위, 기본 추천 1줄
        ["이상한"] = null,     // '이상하다' — 필수 글자 이+상(첫) 8위(미학 접두 표는 감점만 했다)
        ["박하다"] = null,     // 薄하다 — 필수 글자 박+다(끝) 8위(4줄)
        ["박치기"] = null,     // 박치기 — 필수 글자 박+치(첫) 22위(5줄)
        ["심해진"] = null,     // '심해지다' — 기본 추천 7위, 창의 21위(허해진·추해진 선례)
        ["남성미"] = "female", // 男性美 — 여아 요청에서만(창의 남+성미 여아 5위)
        ["정해진"] = null,     // '정해진'(정하다 관형형) — 2026-12-02 사용자 결정('추천대로'): 해진 697명은 다른 성에서 그대로, 정 + 해X(정해인 등)는 막지 않는다. 12/01 덤프 0줄 — 예방
    };

    /// <summary>
    /// 악명 인물과 같은 성명(완전 일치) — 늘 막는다. 이름만으로는 막지 않는다(정은 2,452명은 다른 성에서 그대로). 그 밖의 정치인·연예인 이름은 막지 않는다(사용자 결정 대기).
    /// </summary>
    public static readonly IReadOnlySet<string> FullNameBlock = new HashSet<string>(StringComparer.Ordinal)
    {
        "김정은", // 부모 기반 parent-syllables 1위(어머니 은정 뒤집기, 38줄)
        "김정일", // 필수 글자 김+정(첫)·일(끝) 32위
        "김일성", // 덤프 0줄 — 예방
        "이완용", // 필수 글자 이+완(첫) 32위
        "고유정", // 기본 추천 고 9위
        "이영학", // 필수 글자 이+영(첫) 10위(12줄)
    };

    /// <summary>
    /// 막는 성 경계 — 성이 같고 이름이 앞부분으로 시작하면 그 쌍(없으면 null). <paramref name="fixedIndex"/>(필수 글자에서 사용자가 고른 음절 자리)가
    /// 앞부분 안이면 건너뛴다 — 그 글자를 넣으라는 것이 요청이다(두음·'-자'·어색함과 같은 원칙).
    /// </summary>
    public static BoundaryWord? BoundaryWordFor(string? lastName, string name, int fixedIndex = -1)
        => Find(SurnameBoundaryWords, lastName, name, fixedIndex);

    /// <summary>주의만 둘 성 경계(<see cref="SurnameBoundaryCautions"/>) — 없으면 null. 고른 음절이 앞부분이면 사용자 선택이라 null.</summary>
    public static BoundaryWord? BoundaryCautionFor(string? lastName, string name, int fixedIndex = -1)
        => Find(SurnameBoundaryCautions, lastName, name, fixedIndex);

    /// <summary>성명 전체가 낱말인가 — 성별 한정 항목(남성미)은 그 성별 요청에서만.</summary>
    public static bool IsFullNameWord(string? lastName, string name, string? gender)
        => !string.IsNullOrEmpty(lastName) && FullNameWords.TryGetValue(lastName + name, out var only)
           && (only == null || only == gender);

    /// <summary>악명 인물과 같은 성명인가.</summary>
    public static bool IsFullNameBlocked(string? lastName, string name)
        => !string.IsNullOrEmpty(lastName) && FullNameBlock.Contains(lastName + name);

    private static BoundaryWord? Find(IReadOnlyList<BoundaryWord> table, string? lastName, string name, int fixedIndex)
    {
        if (string.IsNullOrEmpty(lastName) || string.IsNullOrEmpty(name)) return null;
        foreach (var w in table)
        {
            if (w.Surname != lastName || !name.StartsWith(w.Prefix, StringComparison.Ordinal)) continue;
            if (fixedIndex >= 0 && fixedIndex < w.Prefix.Length) continue;
            return w;
        }
        return null;
    }
}
