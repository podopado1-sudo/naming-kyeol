using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Engines;

/// <summary>
/// 한국어 이름의 보편 작명 원리 — 한자/순우리말/3글자 모든 이름에 공통 적용.
/// 발음(한글 자모)만 있으면 평가 가능. 한자 메타데이터(Category, FiveElement 필드 등) 의존 없음.
///
/// 호출 위치: NamePoolEngine, ThreeSyllableEngine, PureKoreanNameEngine 등
/// </summary>
public static class NamingPrinciples
{
    // 음령오행 상생: A → B 관계
    private static readonly Dictionary<string, string> ShengNext = new()
    {
        ["木"] = "火", ["火"] = "土", ["土"] = "金", ["金"] = "水", ["水"] = "木"
    };

    // 음령오행 상극: A가 B를 극함
    private static readonly Dictionary<string, string> KeTarget = new()
    {
        ["木"] = "土", ["土"] = "水", ["水"] = "火", ["火"] = "金", ["金"] = "木"
    };

    /// <summary>
    /// 유행 이름 — 후보 제외 (세대 중립 철학)
    /// </summary>
    public static readonly HashSet<string> TrendyNames = new()
    {
        "서준", "민준", "하준", "지호", "준서", "도윤", "예준",
        "서연", "하은", "지은", "채원", "지유", "서윤", "예은",
        "건우", "시우", "수호", "하린", "아린", "소율", "민서",
        "서아", "지아", "다은", "서은", "수아", "예린", "유나",
        "나윤", "하윤"
    };

    public static bool IsTrendyName(string name) => TrendyNames.Contains(name);

    /// <summary>
    /// 좋은 외자(1음절) 이름 화이트리스트 — 깨끗한 뜻 + 실제 외자명으로 쓰이는 음절만.
    /// 1음절은 음운상 멀쩡해도 단어 조각(활·펼·물·산)이 섞이므로 알고리즘 판정이
    /// 어려워 큐레이션. 보수적으로 운영하고 필요 시 확장한다.
    /// </summary>
    public static readonly HashSet<string> GoodSingleSyllableNames = new()
    {
        "별", "봄", "솔", "빛", "달", "샘", "결",       // 순우리말·자연
        "윤", "율", "린", "진", "빈", "현", "온", "단"  // 한 글자 한자명
    };

    public static bool IsGoodSingleSyllableName(string name) => GoodSingleSyllableNames.Contains(name);

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 0 — 이름다움 (Name-Likeness)
    // ═══════════════════════════════════════════════════════════════
    //
    // 음운론적으로 매끄러워도 "경타", "빈기"처럼 실제 이름에 쓰이지 않는
    // 음절 조합은 이름답지 않다. 실명에서 각 음절이 해당 위치(첫째/둘째)에
    // 등장하는 빈도를 3단계로 평가해 조합의 이름다움을 0~1로 반환한다.
    // 독창성(희귀한 "조합")은 장려하되, 비(非)이름 "음절"은 걸러내는 것이 목적.

    /// <summary>이름 첫째 음절로 흔히 쓰이는 음절</summary>
    private static readonly HashSet<string> CommonFirstSyllables = new()
    {
        "가", "건", "경", "규", "나", "다", "도", "동", "라", "민",
        "범", "보", "상", "서", "선", "성", "세", "소", "수", "승",
        "시", "연", "영", "예", "온", "우", "원", "유", "윤",
        "은", "이", "인", "재", "정", "주", "준", "지", "진", "채",
        "태", "하", "한", "해", "현", "호", "효", "희"
    };

    /// <summary>이름 첫째 음절로 가끔 쓰이는 음절</summary>
    private static readonly HashSet<string> AcceptableFirstSyllables = new()
    {
        // "아"는 아린/아인처럼 부드러운 어미와는 어울리지만
        // 아승/아수처럼 한자 어미와 붙으면 어색 → 가능 등급으로만 인정
        "아", "강", "근", "금", "기", "남", "노", "누", "단", "대",
        "란", "루", "리", "마", "명", "무", "미", "별", "비", "새",
        "슬", "애", "여", "오", "용", "율", "청", "초", "형", "환", "휘"
    };

    /// <summary>이름 끝(둘째) 음절로 흔히 쓰이는 음절</summary>
    private static readonly HashSet<string> CommonFinalSyllables = new()
    {
        "결", "경", "규", "나", "린", "람", "리", "미", "민", "빈",
        "비", "서", "석", "선", "성", "솔", "수", "승", "슬", "아",
        "안", "연", "영", "온", "우", "욱", "원", "유", "윤", "율",
        "은", "인", "재", "정", "주", "준", "지", "진", "찬", "하",
        "현", "혁", "호", "환", "훈", "희"
    };

    /// <summary>이름 끝(둘째) 음절로 가끔 쓰이는 음절 (순우리말 어미 포함)</summary>
    private static readonly HashSet<string> AcceptableFinalSyllables = new()
    {
        "기", "늘", "을", "름", "담", "솜", "랑", "산", "해", "별",
        "빛", "들", "래", "라", "루", "용", "든", "봄", "단", "새"
    };

    /// <summary>
    /// 2음절 이름의 이름다움 평가 (0~1).
    /// 첫째 음절 45% + 둘째 음절 55% 가중 (끝음절이 이름 인상을 더 좌우).
    /// 흔함 1.0 / 가능 0.6 / 이례적 0.2(첫째)·0.15(둘째).
    /// </summary>
    public static double EvalNameLikeness(string firstSyllable, string secondSyllable)
    {
        double first = CommonFirstSyllables.Contains(firstSyllable) ? 1.0
                     : AcceptableFirstSyllables.Contains(firstSyllable) ? 0.6
                     : 0.2;
        double second = CommonFinalSyllables.Contains(secondSyllable) ? 1.0
                      : AcceptableFinalSyllables.Contains(secondSyllable) ? 0.6
                      : 0.15;
        double score = first * 0.45 + second * 0.55;

        // 한쪽 음절이 이례적이면 다른 쪽이 아무리 흔해도 이름답지 않다
        // (예: "균비" — 균은 이름 첫음절로 안 쓰이는데 비가 흔하다고 통과되면 안 됨)
        if (first <= 0.2 || second <= 0.15)
        {
            score *= 0.6;
        }

        return score;
    }

    /// <summary>
    /// 이름 문자열 전체에 대한 이름다움 평가.
    /// 2음절만 평가 대상 — 그 외 길이는 중립값(0.7) 반환.
    /// </summary>
    public static double EvalNameLikeness(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length != 2) return 0.7;
        return EvalNameLikeness(name[0].ToString(), name[1].ToString());
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 0-2 — 성별 적합 (Gender Fit) — 실명 빈도 데이터 기반
    // ═══════════════════════════════════════════════════════════════
    //
    // 유주(여아 인기)가 남아 1위에 오는 문제를 막되, '배제'가 아니라 '강등'한다.
    // 수동 큐레이션 대신 NameGenderData(대법원 출생신고 2008~2019 실명 빈도)로 판정:
    //   1) 이름 전체 빈도비 우선 — 가장 구체적. 혼용(영주 0.61)이면 통과.
    //   2) 표본 부족 시 끝음절 빈도비로 폴백.
    // 반대 성별로 기울수록 점진 감점(바닥 0.55)하고, 소수 성별 실제 사용량이 많으면
    // (규민 여 863 등) 양성 공용으로 보고 완화. 라벨(주로 ○아 이름)은 0.70↑ 노출.
    // 데이터가 틀린 소수 케이스만 ManualGenderLean으로 보정(하이브리드).

    /// <summary>
    /// 수동 성별 오버라이드 (하이브리드) — 실명 통계가 틀리거나 부족한 소수 이름만.
    /// 값은 그 이름이 실제로 기우는 성별("male"/"female"). 비어 있어도 정상 동작.
    /// </summary>
    private static readonly Dictionary<string, string> ManualGenderLean = new();

    private const double LeanStart = 0.60;      // 감점 시작 (반대 성별 비율)
    private const double LeanMaxPenalty = 0.45; // 최대 감점 (바닥 fit 0.55)
    private const double LabelThreshold = 0.70; // 라벨/탑픽 제외 기준
    /// <summary>생성 관문 성별 판정에서 이름 자체 통계를 (가운데로 당겨) 쓰는 최소 출생 수 — 10~19명 구간(<see cref="LeansOppositeGender"/>)</summary>
    public const long SmallSampleGenderMinBirths = 10;

    /// <summary>
    /// 요청 성별의 '반대'로 기우는 정도(0~1) + 요청 성별의 절대 사용량(양성 공용 판정).
    /// 이름 전체 빈도 우선, 표본 부족 시 끝음절 폴백. 데이터 없으면 null.
    /// </summary>
    private static (double oppositeLean, long requestedCount, bool fromName)? GenderLean(
        string firstSyllable, string secondSyllable, bool isFemale)
    {
        var name = firstSyllable + secondSyllable;
        if (ManualGenderLean.TryGetValue(name, out var manual))
            return ((manual == "female") == isFemale ? 0.0 : 1.0, 0, true);

        var counts = NameGenderData.NameCounts(name);
        if (counts.HasValue)
        {
            long m = counts.Value.m, f = counts.Value.f;
            double femaleRatio = (double)f / (m + f);
            return (isFemale ? 1.0 - femaleRatio : femaleRatio, isFemale ? f : m, true);
        }

        var lastRatio = NameGenderData.FemaleRatioForLastSyllable(secondSyllable);
        if (lastRatio.HasValue)
            return (isFemale ? 1.0 - lastRatio.Value : lastRatio.Value, 0, false);

        return null;
    }

    /// <summary>
    /// 음절 기반 성별 적합 평가 (0~1, 바닥 0.55). 실명 빈도 데이터로 판정.
    /// 반대 성별로 기우는 이름은 점진 감점하되 소수 성별 사용량이 많으면 완화.
    /// gender가 male/female이 아니면 항상 1.0.
    /// </summary>
    public static double EvalGenderSyllableFit(string firstSyllable, string secondSyllable, string gender)
    {
        if (gender != "male" && gender != "female") return 1.0;
        var gl = GenderLean(firstSyllable, secondSyllable, gender == "female");
        if (gl == null || gl.Value.oppositeLean < LeanStart) return 1.0;

        double baseP = Math.Min(1.0, (gl.Value.oppositeLean - LeanStart) / (1.0 - LeanStart));
        double penalty = baseP * LeanMaxPenalty;
        if (gl.Value.fromName)
            penalty -= Math.Min(0.15, gl.Value.requestedCount / 3000.0 * 0.15); // 양성 공용 완화
        return Math.Max(0.55, 1.0 - Math.Max(0.0, penalty));
    }

    /// <summary>이름 문자열 전체에 대한 성별 어미 적합 (2음절 외에는 중립 1.0)</summary>
    public static double EvalGenderSyllableFit(string name, string gender)
    {
        if (string.IsNullOrEmpty(name) || name.Length != 2) return 1.0;
        return EvalGenderSyllableFit(name[0].ToString(), name[1].ToString(), gender);
    }

    /// <summary>
    /// 요청 성별과 반대로 뚜렷이 기우는 이름이면 안내 라벨 반환(아니면 null).
    /// 예: 남아 요청 + '유주'(여아 우세) → "주로 여아 이름". TopPick 제외·UX 라벨용.
    /// </summary>
    public static string? GenderLeanLabel(string firstSyllable, string secondSyllable, string gender)
    {
        if (gender != "male" && gender != "female") return null;
        bool isFemale = gender == "female";
        var gl = GenderLean(firstSyllable, secondSyllable, isFemale);
        if (gl == null || gl.Value.oppositeLean < LabelThreshold) return null;
        return isFemale ? "주로 남자 이름" : "주로 여자 이름";
    }

    /// <summary>이름 전체에 대한 성별 안내 라벨 (2음절 외에는 null).</summary>
    public static string? GenderLeanLabel(string name, string gender)
    {
        if (string.IsNullOrEmpty(name) || name.Length != 2) return null;
        return GenderLeanLabel(name[0].ToString(), name[1].ToString(), gender);
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 1 — 성씨 연음
    // ═══════════════════════════════════════════════════════════════
    //
    // 한국어 이름은 성씨+이름이 연속 발음됨.
    // 성씨 받침(종성)과 이름 첫글자 초성의 조합에 따라 자연스러움이 다름.

    public static double EvalSurnameFlow(string lastName, string firstReading)
    {
        if (string.IsNullOrEmpty(lastName) || string.IsNullOrEmpty(firstReading)) return 0.5;

        char lastSurnameChar = lastName[^1];
        char firstNameChar   = firstReading[0];

        bool hasBatchim = KoreanUtils.HasFinalConsonant(lastSurnameChar);
        var (initial, _, _) = KoreanUtils.Decompose(firstNameChar);

        if (!hasBatchim)
        {
            // 받침 없는 성씨도 이름 첫 초성에 따라 자연스러움이 다름
            return initial switch
            {
                "ㅇ" => 0.95, // 모음 시작 — 가장 부드러움 (허+아름 → 부드럽게)
                "ㄴ" => 0.92, // 비음
                "ㅁ" => 0.90,
                "ㄹ" => 0.88, // 유음
                "ㅎ" => 0.85, // 후음
                "ㅅ" or "ㅈ" => 0.82,
                "ㄱ" or "ㄷ" or "ㅂ" => 0.75, // 평음
                "ㅊ" or "ㅋ" or "ㅌ" or "ㅍ" => 0.65, // 격음
                "ㄲ" or "ㄸ" or "ㅃ" or "ㅆ" or "ㅉ" => 0.55, // 된소리
                _    => 0.75
            };
        }

        return initial switch
        {
            "ㅇ" => 1.0,  // 연음 현상: 박+아름 → 바+가름
            "ㄴ" => 0.90, // 비음
            "ㄹ" => 0.85, // 유음
            "ㅁ" => 0.80,
            "ㄱ" => 0.45, // 경음화: 박강 → 박깡
            "ㄷ" => 0.50,
            "ㅂ" => 0.50,
            _    => 0.65
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 2 — 음령오행 상생 (한글 초성 기반)
    // ═══════════════════════════════════════════════════════════════
    //
    // 이름 두 글자의 초성으로부터 음령오행을 구해 상생/상극 평가.
    // 한자/순우리말 모두 적용 가능.

    public static double EvalOhaengSynergy(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 0.5;
        var e1 = KoreanUtils.GetEumryeongFiveElement(r1[0]);
        var e2 = KoreanUtils.GetEumryeongFiveElement(r2[0]);
        if (string.IsNullOrEmpty(e1) || string.IsNullOrEmpty(e2)) return 0.5;

        if (ShengNext.TryGetValue(e1, out var next) && next == e2) return 1.0;   // 상생 정방향
        if (ShengNext.TryGetValue(e2, out var prev) && prev == e1) return 0.85;  // 상생 역방향
        if (e1 == e2) return 0.70;                                                // 동일 오행
        if (KeTarget.TryGetValue(e1, out var target) && target == e2) return 0.15; // 상극
        if (KeTarget.TryGetValue(e2, out var t2) && t2 == e1) return 0.20;        // 상극 역방향
        return 0.50;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 3 — 받침 리듬 패턴
    // ═══════════════════════════════════════════════════════════════
    //
    // 받침없음+받침있음(서현, 나린): 경쾌, 최고
    // 받침있음+받침없음(민서, 준아): 안정감
    // 받침없음+받침없음(서아, 나라): 부드러움
    // 받침있음+받침있음(민준, 건희): 묵직 (strong 톤 적합)

    public static double EvalRhythm(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 0.5;
        bool b1 = KoreanUtils.HasFinalConsonant(r1[0]);
        bool b2 = KoreanUtils.HasFinalConsonant(r2[0]);

        return (b1, b2) switch
        {
            (false, true)  => 1.00,
            (true,  false) => 0.90,
            (false, false) => 0.70,
            (true,  true)  => 0.60
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 4 — 초성 다양성
    // ═══════════════════════════════════════════════════════════════
    //
    // 두 글자 초성이 같으면 단조로움 (강근, 민명, 서선 등).

    public static double EvalInitialDiversity(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 0.5;
        var (i1, _, _) = KoreanUtils.Decompose(r1[0]);
        var (i2, _, _) = KoreanUtils.Decompose(r2[0]);

        if (string.IsNullOrEmpty(i1) || string.IsNullOrEmpty(i2)) return 0.5;
        if (i1 == i2) return 0.0;
        return 1.0;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 5 — 어색한 자음 결합 회피
    // ═══════════════════════════════════════════════════════════════
    //
    // 한국어에서 격음(ㅊㅋㅌㅍ) + 된소리(ㄲㄸㅃㅆㅉ) 같은 연속은 어색.
    // 또한 같은 조음 위치 자음의 연속도 불쾌감 (양순음+양순음 등).

    private static readonly HashSet<string> Aspirated = new() { "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
    private static readonly HashSet<string> Tensed = new() { "ㄲ", "ㄸ", "ㅃ", "ㅆ", "ㅉ" };

    public static double EvalAwkwardCombination(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 0.5;
        var (i1, _, _) = KoreanUtils.Decompose(r1[0]);
        var (i2, _, _) = KoreanUtils.Decompose(r2[0]);
        if (string.IsNullOrEmpty(i1) || string.IsNullOrEmpty(i2)) return 0.5;

        // 격음 + 된소리 또는 된소리 + 격음 — 가장 어색
        bool combo1 = Aspirated.Contains(i1) && Tensed.Contains(i2);
        bool combo2 = Tensed.Contains(i1) && Aspirated.Contains(i2);
        if (combo1 || combo2) return 0.1;

        // 격음 + 격음 — 딱딱함
        if (Aspirated.Contains(i1) && Aspirated.Contains(i2)) return 0.4;

        // 된소리 + 된소리 — 강한 톤이라면 OK, 일반적으로는 거침
        if (Tensed.Contains(i1) && Tensed.Contains(i2)) return 0.35;

        return 1.0;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 6 — 동음 받침/초성 반복 감점 (EvalInitialDiversity 보완)
    // ═══════════════════════════════════════════════════════════════
    //
    // 두 글자가 같은 받침이면 단조 (예: 민준 - ㄴㄴ).
    // EvalInitialDiversity는 초성만 보지만 이건 종성(받침)까지 본다.

    public static double EvalConsonantEcho(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 0.5;
        var (_, _, f1) = KoreanUtils.Decompose(r1[0]);
        var (_, _, f2) = KoreanUtils.Decompose(r2[0]);

        // 둘 다 받침 없음 — 중립
        if (string.IsNullOrEmpty(f1) && string.IsNullOrEmpty(f2)) return 1.0;
        // 한 쪽만 받침 — 다양성 있음
        if (string.IsNullOrEmpty(f1) || string.IsNullOrEmpty(f2)) return 1.0;
        // 같은 받침 연속 — 단조 (ㄴㄴ, ㅁㅁ, ㄹㄹ 등)
        if (f1 == f2) return 0.3;
        return 0.85;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 7 — 외래어 발음 회피
    // ═══════════════════════════════════════════════════════════════
    //
    // 한국어로 발음했을 때 외국인 이름·외래어 느낌이 강한 패턴.
    // 예: "조지(George)", "줄리(Julie)" 등.

    private static readonly HashSet<string> ForeignSoundingPatterns = new()
    {
        // 영어권 이름 발음 유사
        "조지", "줄리", "데이", "안나", "에밀",
        "마리", "아담", "이브", "리사", "사라",
        "마이", "주디", "케빈", "토마", "다니",
        // 일본 발음 유사
        "유키", "히로", "사쿠", "아키", "유리",
        "타로", "리코", "모모",
        // 중국식 발음 (한자 음역이 아닌 음 자체가 외래어)
        "샤오", "리리", "메이"
    };

    public static double EvalForeignPhonotactics(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2) return 1.0;
        // 이름 자체 또는 부분 매칭
        if (ForeignSoundingPatterns.Contains(name)) return 0.2;
        // 첫 두 글자만 매칭되는 경우도 약한 감점
        if (name.Length > 2 && ForeignSoundingPatterns.Contains(name[..2])) return 0.6;
        return 1.0;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 8 — 성씨+이름 음절 길이 균형
    // ═══════════════════════════════════════════════════════════════
    //
    // 1+2 (김민준) → 가장 보편, 자연스러움
    // 1+3 (김민준호) → 4음절, 부담스러움
    // 2+1 (남궁민) → 복성 짧은이름, 끝맺음 강함
    // 2+2 (남궁민준) → 4음절, 정중하지만 길음
    // 2+3 (남궁민준호) → 5음절, 거의 회피

    public static double EvalSyllableLengthBalance(string lastName, string firstName)
    {
        if (string.IsNullOrEmpty(lastName) || string.IsNullOrEmpty(firstName)) return 0.5;
        int ln = lastName.Length;
        int fn = firstName.Length;

        return (ln, fn) switch
        {
            (1, 2) => 1.0,   // 김민준 — 표준
            (1, 1) => 0.75,  // 김준 — 짧은 외자 이름 (옛 양식)
            (1, 3) => 0.70,  // 김민준호 — 길지만 가능
            (2, 1) => 0.70,  // 남궁민 — 복성+외자
            (2, 2) => 0.65,  // 남궁민준
            (2, 3) => 0.25,  // 남궁민준호 — 5음절
            _      => 0.40
        };
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 9 — 종성-초성 동화 (자음 동화)
    // ═══════════════════════════════════════════════════════════════
    //
    // 한국어 발음에서 받침과 다음 초성이 만나면 동화/탈락/경음화가 일어남.
    // 신라(信羅) → 실라, 박력 → 방녁 같은 변화. 발음 결과가 어색하지 않은지 평가.
    //
    // 기준:
    // - ㄴ+ㄹ → ㄹㄹ 동화 (자연스러움) — 권장
    // - 비음+ㄱㄷㅂㅈ → 격음화 가능성 (어색)
    // - 받침 ㄱㄷㅂ + 초성 ㄴㅁ → 비음화 (자연스러움, 약감점 없음)
    // - 받침 ㄱㄷㅂ + 초성 ㄱㄷㅂㅅㅈ → 경음화 (어색, 감점)

    public static double EvalConsonantAssimilation(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 1.0;
        var (_, _, f1) = KoreanUtils.Decompose(r1[0]);
        var (i2, _, _) = KoreanUtils.Decompose(r2[0]);

        if (string.IsNullOrEmpty(f1) || string.IsNullOrEmpty(i2)) return 1.0;

        // 받침 ㄱㄷㅂ + 초성 ㄱㄷㅂㅅㅈ → 경음화 (어색)
        var hardFinals = new HashSet<string> { "ㄱ", "ㄷ", "ㅂ" };
        var hardenable = new HashSet<string> { "ㄱ", "ㄷ", "ㅂ", "ㅅ", "ㅈ" };
        if (hardFinals.Contains(f1) && hardenable.Contains(i2))
            return 0.4; // 박강 → 박깡 같은 경음화

        // ㄴ+ㄹ → 유음화 (자연스러움)
        if (f1 == "ㄴ" && i2 == "ㄹ")
            return 0.85;

        // 받침 ㄱㄷㅂ + 초성 ㄴㅁ → 비음화 (자연스러움, 신경 안 씀)
        if (hardFinals.Contains(f1) && (i2 == "ㄴ" || i2 == "ㅁ"))
            return 0.95;

        return 1.0;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 10 — 모음 단조성 회피
    // ═══════════════════════════════════════════════════════════════
    //
    // 같은 모음이 반복되면 단조롭게 들림.
    // 예: 사사(ㅏㅏ), 미미(ㅣㅣ), 보보(ㅗㅗ).

    public static double EvalVowelMonotony(string r1, string r2)
    {
        if (string.IsNullOrEmpty(r1) || string.IsNullOrEmpty(r2)) return 1.0;
        var (_, v1, _) = KoreanUtils.Decompose(r1[0]);
        var (_, v2, _) = KoreanUtils.Decompose(r2[0]);

        if (string.IsNullOrEmpty(v1) || string.IsNullOrEmpty(v2)) return 1.0;

        if (v1 == v2) return 0.45; // 동일 모음 반복 — 단조
        return 1.0;
    }

    // ═══════════════════════════════════════════════════════════════
    // 작명 스킬 11 — 두음법칙 변환 (표기 정규화)
    // ═══════════════════════════════════════════════════════════════
    //
    // 한국어 표기에서 단어 첫머리의 'ㄹ'은 'ㅇ'/'ㄴ'으로 바뀜 (이→리, 림→임 등).
    // 작명에서는 이름 첫 글자에 두음법칙 적용 음절이 오면 같은 한자의 두 표기를 동등하게 처리.

    private static readonly Dictionary<string, string> DueumMap = new()
    {
        // 'ㄹ' → 'ㄴ' (예: 류→유, 락→낙)
        ["라"] = "나", ["래"] = "내", ["로"] = "노", ["루"] = "누",
        ["리"] = "이", ["량"] = "양", ["력"] = "역", ["련"] = "연",
        ["렬"] = "열", ["령"] = "영", ["례"] = "예", ["로"] = "노",
        ["록"] = "녹", ["룡"] = "용", ["륜"] = "윤", ["률"] = "율",
        ["릉"] = "능", ["리"] = "이", ["림"] = "임", ["립"] = "입",
        ["류"] = "유",
    };

    /// <summary>
    /// 두음법칙에 의해 변환된 음절 표기를 반환. 적용 대상이 아니면 원본 그대로.
    /// 이름 첫 글자에만 적용.
    /// </summary>
    public static string ApplyDueum(string syllable)
    {
        if (string.IsNullOrEmpty(syllable)) return syllable;
        return DueumMap.TryGetValue(syllable, out var converted) ? converted : syllable;
    }

    /// <summary>
    /// 두음법칙 적용이 필요한 음절인지 검사.
    /// </summary>
    public static bool RequiresDueum(string syllable)
    {
        return !string.IsNullOrEmpty(syllable) && DueumMap.ContainsKey(syllable);
    }

    // ═══════════════════════════════════════════════════════════════
    // 두음법칙 — 자모 규칙 (2026-11-27 BE-4: RequiredCharEngine 에서 옮김)
    // ═══════════════════════════════════════════════════════════════
    //
    // 위 DueumMap 은 린·려·료·뇨·녀·랑·락·란·람·뢰 등이 빠져 있다(옛 표 — 상호 엔진·희귀 성씨가 그대로 쓴다).
    // 생성 경로 공용 거르기는 자모로 판정한다: 초성 ㄹ, 또는 ㄴ + ㅣ·ㅑ·ㅕ·ㅖ·ㅛ·ㅠ. 음절 = 0xAC00 + (초성×21 + 중성)×28 + 종성.

    private const int InitialNieun = 2, InitialRieul = 5, InitialIeung = 11;
    private static readonly int[] IotizedVowels = { 2 /*ㅑ*/, 6 /*ㅕ*/, 7 /*ㅖ*/, 12 /*ㅛ*/, 17 /*ㅠ*/, 20 /*ㅣ*/ };

    /// <summary>이름 첫 음절로 쓰면 두음법칙에 걸리는 음절인가 (룡·린·라·뢰 / 녀·뇨·뉴·니·녜).</summary>
    public static bool ViolatesInitialDueum(char syllable)
    {
        if (syllable < 0xAC00 || syllable > 0xD7A3) return false;
        int code = syllable - 0xAC00;
        int initial = code / 588;
        int vowel = code % 588 / 28;
        return initial == InitialRieul
            || (initial == InitialNieun && Array.IndexOf(IotizedVowels, vowel) >= 0);
    }

    /// <summary>두음 적용형 첫 음절 — ㄹ/ㄴ + ㅣ계 모음 → ㅇ(룡→용·녀→여), 그 밖의 ㄹ → ㄴ(라→나·뢰→뇌). 걸리지 않으면 그대로.</summary>
    public static char ApplyInitialDueum(char syllable)
    {
        if (!ViolatesInitialDueum(syllable)) return syllable;
        int rest = (syllable - 0xAC00) % 588; // 중성·종성은 그대로
        int vowel = rest / 28;
        int initial = Array.IndexOf(IotizedVowels, vowel) >= 0 ? InitialIeung : InitialNieun;
        return (char)(0xAC00 + initial * 588 + rest);
    }

    // ═══════════════════════════════════════════════════════════════
    // 생성 경로 공용 거르기 (2026-11-27 BE-4, 2026-12-01 이름 품질 묶음)
    // ═══════════════════════════════════════════════════════════════
    //
    // 옛 코드는 같은 규칙을 엔진마다 따로 두거나 빠뜨렸다 — 성과 같은 첫 글자(이 + 이X)는 부모 기반에만, 두음·부정 동음은 기본 추천에만 있었고,
    // 성+이름 전체를 한 글자 금칙어(피·화·독)로 검사해 성 '피'·'독고'의 순우리말·쌍둥이·필수 글자가 0개였다.
    // 단계와 쓰는 곳(호출부 그대로 — CLAUDE.md '생성 경로 공용 관문'과 같게 유지):
    // ① SurnameRejectReason — 성 관련 검사(성과 같은 첫 글자·금칙어 이름 안/성 경계·성 경계 손 표·성명 전체 표). 기본 추천(외자·3음절 경로 포함)·
    //    순우리말·3글자 큐레이션·창의, 그리고 ②·③ 안에서. 이중 이름(기본 목록)은 이름 안 한 글자 금칙어만 뺀 ChosenNameSurnameRejectReason(음역 소피아·피터),
    //    부모 기반은 성 경계·성명 전체 손 표만 SurnameWordRejectReason 으로 따로 부른다(나머지는 그 엔진의 QualityRejectReason 이 이미 본다)
    // ② CommonRejectReason — ① + 독음을 이어 붙인 이름의 두음·생활어·낱말 이름(WordNameRejectReason)·'-자'/'-숙' 검사. 기본 추천·3글자 조합 폴백
    // ③ CompletedNameRejectReason — ② + 완성 이름 품질(어색한 짝 음절·이름 단위 성별). 쌍둥이·필수 글자·희귀 성씨
    // 낱말 이름(WordNameRejectReason — 원형과 두음 꼴)은 ②·③ 밖에서 창의(실명 풀·낱말 패턴)·부모 기반이 따로 부른다(2026-12-01).
    // 이중 이름 기본 목록은 낱말 표를 원형으로만 본다(음역은 두음이 없다 — DualNameEngine.DefaultListRejectReason).
    // 순우리말은 ②·③ 을 부르지 않는다 — PureKoreanNameEngine.RejectReason 이 ① 에 부정 동음·생성 전용 낱말 표(원형과 첫 음절 두음 꼴)와
    // 출생 20명 이상 2음절 실명의 LeansOppositeGender 만 더하고, 그 앞에서 overrides exclude 를 런타임 제외한다(2026-12-01).
    // 반환은 이유 코드(통과면 null) — 테스트·덤프가 어느 검사에서 걸렸는지 본다.

    /// <summary>
    /// 이름 첫 글자가 아이 성의 어느 음절과 같은가 — 이 + 이준, 윤 + 윤호, 복성은 두 음절 모두(남궁 + 궁X·남X, 제갈 + 제X).
    /// 부모 기반 엔진의 옛 검사(surname.Contains(name[0]))와 같은 규칙이다.
    /// </summary>
    public static bool StartsWithChildSurname(string? lastName, string? name)
        => !string.IsNullOrEmpty(lastName) && !string.IsNullOrEmpty(name) && lastName.Contains(name[0]);

    /// <summary>
    /// ① 성 관련 공용 검사 — 성과 같은 첫 글자, 이름 안의 금칙어, 성과 이름 경계에 걸친 금칙어(천 + 민X = 천민 — 받침 연음 소리로도: 김 + 우식 [기무식], 2026-12-08 결정 9-3),
    /// 성 경계 손 표·성명 전체 표(<see cref="SurnameWordRejectReason"/> — 노 + 예X '노예'·이 + 호선 '이호선'·김정은, 2026-12-01).
    /// 성 글자 안에만 있는 금칙어(피·화·독)는 성 탓이라 세지 않는다(<see cref="ForbiddenWordData.ForbiddenAcrossSurname"/>).
    /// </summary>
    /// <param name="allowSurnameStart">성과 같은 첫 글자를 허용 — 사용자가 그 글자를 첫 자리에 두라고 직접 고른 경우(필수 글자 '첫 글자' 모드)뿐</param>
    /// <param name="fixedIndex">사용자가 고른 음절의 자리(필수 글자) — 첫 자리에 고른 음절이 만든 성 경계(이 + 별을 고른 '이별수')는 보지 않는다(그 글자를 넣으라는 것이 요청이다 — 끝 자리를 고르면 성 경계는 그대로 본다).
    /// 그 음절 하나가 한 글자 금칙어인 것은 화·병이 든 실명일 때만 보지 않는다(<see cref="ForbiddenExemptIndex"/> — 화영·병준 통과, 화재·병원·年 끝 자리 '년'은 그대로 막음).
    /// 성명 전체 표는 그래도 막는다(이 + '호'를 골라도 이호선 하나만 빠진다). 없으면 -1</param>
    /// <param name="gender">요청 성별(male·female) — 성별 한정 성명(여아의 남성미)에만 쓴다. 모르면 null(성별 한정 항목은 막지 않는다)</param>
    public static string? SurnameRejectReason(string? lastName, string name, bool allowSurnameStart = false, int fixedIndex = -1, string? gender = null)
    {
        if (string.IsNullOrEmpty(name)) return "empty";
        if (!allowSurnameStart && StartsWithChildSurname(lastName, name)) return "child-surname";
        if (ForbiddenWordData.ContainsForbiddenWord(name, ForbiddenExemptIndex(name, fixedIndex)) || ForbiddenWordData.ForbiddenAcrossSurname(lastName, name)) return "forbidden";
        return SurnameWordRejectReason(lastName, name, fixedIndex, gender);
    }

    /// <summary>
    /// ① 에서 이름 안 한 글자 금칙어(피·화·독)만 뺀 성 관련 검사 — 영어 이름의 소리를 옮긴 이름에 쓴다(2026-12-01 이중 이름 기본 목록:
    /// 소피아·피터 — 한 글자 금칙어 '피'). 성과 같은 첫 글자·두 글자 이상 금칙어(이름 안)·성 경계 금칙어·성 경계 손 표·성명 전체 표는 그대로 본다.
    /// </summary>
    public static string? ChosenNameSurnameRejectReason(string? lastName, string name, string? gender = null)
    {
        if (string.IsNullOrEmpty(name)) return "empty";
        if (StartsWithChildSurname(lastName, name)) return "child-surname";
        if (ForbiddenWordData.ContainsMultiSyllableForbiddenWord(name) || ForbiddenWordData.ForbiddenAcrossSurname(lastName, name)) return "forbidden";
        return SurnameWordRejectReason(lastName, name, -1, gender);
    }

    /// <summary>
    /// 성 + 이름을 이어 읽은 말의 손 표(<see cref="SurnameBoundaryData"/>, 2026-12-01 이름 품질 묶음) — 통과면 null.
    /// surname-boundary = (성, 이름 앞부분) 쌍(노 + 예X '노예'·황보 + 지X '보지'·이 + 별X '이별' — 사용자가 고른 음절이 이름 첫 음절이면 건너뜀, 끝 음절이면 그대로 막음(황보 + '우' → 진우)),
    /// full-name-word = 성명 전체가 낱말이거나 성명 전체 소리가 낱말(이호선·이하선·이유식·최대한, 여아 남성미, 박아지 [바가지]), full-name-block = 악명 인물·현직·전직 대통령과 같은 성명(김정은·이완용·이재명),
    /// full-name-prefix = 세 글자 이상 이름이 널리 알려진 성명이나 막는 성명(대통령·악명 인물)으로 시작(박 + 나래솔·박 + 정희X — <see cref="SurnameBoundaryData.StartsWithKnownFullName"/>, 2026-12-14. 두 글자 박나래·김건희는 9-4 그대로 통과),
    /// full-name-word-prefix = 세 글자 이상 이름이 성명 전체 낱말로 시작(이 + 태원수·소 + 원지세 — <see cref="SurnameBoundaryData.StartsWithFullNameWord"/>, 2026-12-14 둘째 결정. 성 경계 쌍 뒤에 보므로 지 + 하철X 는 surname-boundary).
    /// 성 경계 쌍에는 소리 기준 항목도 있다(함 + 아X [하마] — <see cref="SurnameBoundaryData.BoundaryWord.BySound"/>, 같은 앞부분 맞추기로 막는다 — 2026-12-08 결정 9-3).
    /// 이름 단위 낱말 표는 경계에 걸지 않는다(검증 실측: 걸면 성명 474개·흔한 실명 49개가 빠졌다). 부모 기반(QualityRejectReason)·이중 이름 기본 목록이 직접 부른다.
    /// </summary>
    public static string? SurnameWordRejectReason(string? lastName, string name, int fixedIndex = -1, string? gender = null)
    {
        if (string.IsNullOrEmpty(lastName) || string.IsNullOrEmpty(name)) return null;
        if (SurnameBoundaryData.IsFullNameBlocked(lastName, name)) return "full-name-block";
        if (SurnameBoundaryData.IsFullNameWord(lastName, name, gender)) return "full-name-word";
        if (SurnameBoundaryData.StartsWithKnownFullName(lastName, name)) return "full-name-prefix";
        if (SurnameBoundaryData.BoundaryWordFor(lastName, name, fixedIndex) != null) return "surname-boundary";
        if (SurnameBoundaryData.StartsWithFullNameWord(lastName, name, gender)) return "full-name-word-prefix";
        return null;
    }

    /// <summary>
    /// 이름이 생성 전용 낱말 이름이거나 부정 동음 이름인가 — 원형과 두음 적용형(련민 → 연민·룡도 → 용도) 둘 다(통과면 null).
    /// negative-homophone = <see cref="ForbiddenWordData.IsNegativeHomophoneName"/>(원형), word-name = <see cref="ForbiddenWordData.IsGeneratedWordName"/>(원형) 또는 두음 꼴이 둘 중 하나.
    /// 두음 꼴은 원형이 실명(출생 10명 이상 — <see cref="DueumWordFormRealNameMin"/>)이 아닐 때만 본다.
    /// ②(<see cref="CommonRejectReason"/>) 안에서 쓰고, 사전·실명에서 이름을 고르는 창의·부모 기반이 따로 부른다(2026-12-01).
    /// </summary>
    public static string? WordNameRejectReason(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (ForbiddenWordData.IsNegativeHomophoneName(name)) return "negative-homophone";
        if (ForbiddenWordData.IsGeneratedWordName(name)) return "word-name";
        var dueumName = ApplyInitialDueum(name[0]) + name[1..];
        if (dueumName != name && !IsRealNameForDueumWordForm(name)
            && (ForbiddenWordData.IsGeneratedWordName(dueumName) || ForbiddenWordData.IsNegativeHomophoneName(dueumName)))
            return "word-name";
        return null;
    }

    /// <summary>
    /// 두음 꼴 낱말 대조를 건너뛰는 실명 문턱 — 출생신고 10명 이상(생성 전용 중립 낱말 표의 기준·한 글자 생활어 문턱과 같다, 2026-12-01 반박 검토).
    /// 부모가 ㄹ·ㄴ 첫소리 그대로 신고한 이름은 적힌 대로 읽는다 — 로하(1,530명)를 노하('노하다')로, 리하(1,165)를 이하(以下)로, 리유(264)를 이유로, 로원(134)을 노원으로
    /// 읽지 않는다. 같은 날 낱말 표를 넓히자 두음 꼴 대조가 이런 실명 14개(4,018명 — 필수 글자 로·리 첫 자리 2~6위, 창의 실명 풀의 리하)를 새로 막았다.
    /// 그 전부터 막히던 실명 10개(류아 99·령아 43·로지 36·래연 36·리자 22·리민 21·려아 19·래한 18·류신 12·래진 10)도 함께 풀린다.
    /// 실명이 아닌 조합(련민 → 연민·룡도 → 용도·리복 → 이복)은 그대로 막는다. 필수 글자 엔진의 앞 거르기(RequiredCharEngine.IsExcludedName)도 같은 규칙이다.
    /// </summary>
    public const long DueumWordFormRealNameMin = 10;

    /// <summary>원형 이름이 실명(출생 <see cref="DueumWordFormRealNameMin"/>명 이상)이라 두음 꼴 낱말 대조를 건너뛰는가. 통계 파일이 없으면 false(옛 규칙 — 두음 꼴도 본다).</summary>
    public static bool IsRealNameForDueumWordForm(string name)
        => NameGenderData.NameCounts(name, DueumWordFormRealNameMin) != null;

    /// <summary>
    /// 옛 세대 끝 음절 — '-자(子)'(윤자·영자)와 '-숙(淑)'(호숙·예숙 — 2026-12-01, 실명 0명이 필수 글자·쌍둥이에 나왔다). 출생 통계 2008~2019 에서
    /// 끝 '숙'은 589명으로 '자' 1,030명보다 적다. 끝 '철'(4,160명)·'순'(940명)은 지금도 쓰여 거르지 않는다.
    /// </summary>
    public static bool HasOldGenerationLastSyllable(string name)
        => name.Length == 2 && name[1] is '자' or '숙';

    /// <summary>
    /// ② 독음을 이어 붙여 만든 이름의 공용 검사 — ① + 두음 위반 첫 음절(자모 규칙) + 생활어 충돌(한 글자 생활어는 고른 자리 밖에 들고 실명이 아니면 —
    /// <see cref="HasLooseOneSyllableCommonWord"/>) + 부정 동음 이름·생성 전용 낱말 이름(<see cref="WordNameRejectReason"/> — 우천·남아·유아·용서·내용, 원형과 두음 적용형 둘 다)
    /// + 끝 음절 '자'·'숙'(옛 세대 꼴 — 윤자·영자·호숙, <see cref="HasOldGenerationLastSyllable"/>).
    /// </summary>
    /// <param name="fixedIndex">사용자가 고른 음절의 자리(필수 글자) — 그 음절의 두음·'자'·'숙'·한 글자 금칙어·(첫 자리면) 성 경계 검사는 건너뛴다. 없으면 -1</param>
    /// <param name="gender">요청 성별 — ① 의 성별 한정 성명(여아의 남성미)에만. 모르면 null</param>
    public static string? CommonRejectReason(string? lastName, string name, int fixedIndex = -1, bool allowSurnameStart = false, string? gender = null)
    {
        var reason = SurnameRejectReason(lastName, name, allowSurnameStart, fixedIndex, gender);
        if (reason != null) return reason;
        if (fixedIndex != 0 && ViolatesInitialDueum(name[0])) return "dueum";
        if (ForbiddenWordData.IsCollisionWithCommonWord(name) || HasLooseOneSyllableCommonWord(name, fixedIndex)) return "common-word";
        reason = WordNameRejectReason(name);
        if (reason != null) return reason;
        if (HasOldGenerationLastSyllable(name) && fixedIndex != 1) return "old-generation";
        return null;
    }

    /// <summary>한 글자 생활어가 든 이름을 받아 주는 실명 문턱 — 출생신고 10명 이상(정문 51·영문 24·재무 42·문수·무진). 생성 전용 중립 낱말 표의 기준(실명 10명 미만)과 같다.</summary>
    public const long OneSyllableCommonWordRealNameMin = 10;

    /// <summary>
    /// 고른 자리(<paramref name="fixedIndex"/>) 밖 음절이 한 글자 생활어(문·무·파·책·칼·옷 — <see cref="ForbiddenWordData.OneSyllableCollisionWords"/>)이고
    /// 이름 전체가 실명(출생 10명 이상 — <see cref="OneSyllableCommonWordRealNameMin"/>)이 아닌가.
    /// 생활어 판정(<see cref="ForbiddenWordData.IsCollisionWithCommonWord"/>)을 미학 감점과 같은 규칙(같거나 두 글자 이상 생활어를 품을 때만)으로 고친 뒤(2026-11-27),
    /// 한 글자 생활어가 짝 음절로 들어간 한자어가 필수 글자 결과에 다시 나왔다 — '추' 첫 자리 → 추문 17/50, '고' → 고문, '심'·'검'·'질' → 심문·검문·질문,
    /// '구'·'죄'·'초'·'란' 끝 자리 → 문구·문죄·문초·문란, 남아 '항'·'음' → 항문·음문(김·이·박, 2025-03-02 재검토 실측). 옛 규칙(이름이 한 글자 생활어를 품으면 거름)은
    /// 이런 이름을 0개로 막았지만 문수·무진·정문 같은 실명과 사용자가 직접 넣은 '문'·'무'까지 막았다. 그래서 사용자가 넣은 자리는 보지 않고(그 글자를 넣으라는 것이 요청이다 —
    /// 두음·'자'·어색함과 같은 원칙), 그 밖의 자리에 든 한 글자 생활어는 이름이 실명일 때만 받는다. 고른 자리가 없으면(-1 — 기본 추천·쌍둥이·희귀 성씨·부모 기반) 모든 음절을 본다.
    /// 통계 파일이 없으면 실명을 알 수 없어 거른다(옛 규칙과 같다). 미학 감점(AestheticEngine)은 이 판정을 쓰지 않는다.
    /// </summary>
    public static bool HasLooseOneSyllableCommonWord(string name, int fixedIndex = -1)
    {
        if (string.IsNullOrEmpty(name)) return false;
        bool hit = false;
        for (int i = 0; i < name.Length && !hit; i++)
            hit = i != fixedIndex && ForbiddenWordData.OneSyllableCollisionWords.Contains(name[i]);
        return hit && NameGenderData.NameCounts(name, OneSyllableCommonWordRealNameMin) == null;
    }

    // 고른 음절의 한 글자 금칙어 면제 (2026-12-01 이름 품질 묶음 required.Q1 — 규칙은 여기 한 곳, 필수 글자 엔진의 앞 거르기 IsExcludedName 도 이 함수를 쓴다)
    //
    // 공용 금칙어 표(ForbiddenWordData.ForbiddenWords)는 한 글자 '화'·'병'을 이름 어디에 있든 막는다(부분 일치). 그래서 필수 글자 화·병과 항렬자 炳(독음 병)은
    // 모든 위치·성별에서 0개였다(덤프 8b8449c — 각 18/18 호출). 두 음절은 실제 이름에 흔하다(출생신고 2008~2019: 화 든 이름 113개 9,953명 — 동화 613·연화 422·화영 359,
    // 병 61개 6,928명 — 병준 1,073·병찬 578). 사용자가 그 글자를 넣으라고 고른 것이 요청이라(두음·'자'·어색함을 그 자리에서 보지 않는 것과 같은 원칙) 그 자리의
    // 한 글자 매칭을 건너뛴다. 두 글자 이상 금칙어(화병·병신·병든)·다른 자리의 한 글자 금칙어·성 경계 금칙어는 그대로 본다. 공용 표는 고치지 않는다(상호 키워드 거절·미학이 함께 쓴다).
    // 결정표 문구('고른 자리 한 글자 매칭만 건너뛴다')보다 좁힌 두 조건 — 둘 다 출생 통계로 정한다(사용자 확인 대기 — 결정 기록에 올림):
    //   ① 음절 — 한 글자 금칙어 가운데 첫·끝 어느 자리든 출생신고 300건 이상 쓰인 음절(NameLikeSyllableMinBirths — 어색한 짝 음절 판정과 같은 문턱). 지금 통계로는
    //      화(첫 3,017·끝 7,563)·병(첫 7,159·끝 125) 둘뿐이다. 년(첫 12·끝 79)·개(17·56)·피(26·21)·침(0·11)·독(13·2)은 면제하지 않는다 — 年·撚·碾·秊 끝 자리(본음 '년')는
    //      지금처럼 0개다(화면이 까닭을 알린다 — frontend/src/app/required-char/empty-reason.ts).
    //   ② 이름 — 이름 전체가 실명(출생신고 10명 이상 — OneSyllableCommonWordRealNameMin, 한 글자 생활어를 받아 주는 문턱과 같다)일 때만. 음절만으로 풀면(2026-12-01 1차 덤프)
    //      화 실명 아닌 68개·병 88개가 나왔고 대부분 낱말이었다 — 화재·화남·화기·화학·노화·담화·한화, 지병·유병·병원·병사·병영·해병·사병(끝 자리 병의 실명은 준병 하나뿐이라
    //      결과가 거의 다 낱말). 그래서 병·炳 끝 자리 + 여아는 0개다(준병 24명은 모두 남자).

    /// <summary>
    /// 고른 자리에 두면 한 글자 금칙어 검사를 건너뛸 수 있는 음절인가 — 공용 금칙어 표의 한 글자 낱말이면서 첫·끝 어느 자리든 출생신고 300건 이상 쓰인 음절(화·병).
    /// 출생 통계 파일이 없으면 면제하지 않는다(옛 규칙).
    /// </summary>
    public static bool IsExemptForbiddenSyllable(string? syllable)
    {
        if (syllable is not { Length: 1 } || !ForbiddenWordData.ForbiddenWords.Contains(syllable)) return false;
        return NameGenderData.FemaleRatioForFirstSyllable(syllable, NameLikeSyllableMinBirths) != null
               || NameGenderData.FemaleRatioForLastSyllable(syllable, NameLikeSyllableMinBirths) != null;
    }

    /// <summary>
    /// 이름 안 금칙어 검사(<see cref="ForbiddenWordData.ContainsForbiddenWord(string,int)"/>)에서 한 글자 매칭을 건너뛸 자리 — 고른 자리(<paramref name="fixedIndex"/>)의 음절이
    /// 면제 음절(<see cref="IsExemptForbiddenSyllable"/> — 화·병)이고 이름 전체가 실명(출생 10명 이상)이면 그 자리, 아니면 -1(공용 검사 그대로).
    /// </summary>
    public static int ForbiddenExemptIndex(string name, int fixedIndex)
        => !string.IsNullOrEmpty(name) && fixedIndex >= 0 && fixedIndex < name.Length
           && IsExemptForbiddenSyllable(name[fixedIndex].ToString())
           && NameGenderData.NameCounts(name, OneSyllableCommonWordRealNameMin) != null
            ? fixedIndex
            : -1;

    /// <summary>이름 자리 음절로 '흔히 쓰인다'고 보는 출생신고 수 — 그 자리(첫·끝)에 이 수 이상 쓰인 음절(첫 168개·끝 210개, 2008~2019 합산).</summary>
    public const long NameLikeSyllableMinBirths = 300;

    /// <summary>
    /// 짝 음절이 그 자리에 어색한가 — 2음절 이름에서 <paramref name="fixedIndex"/> 밖의 음절이 그 자리(첫·끝)에 출생신고 300건 미만이면 어색하다
    /// (서팽 팽 끝 0 · 서박 박 끝 97 · 준패 패 5 · 준묘 묘 30 · 현농 농 11 · 현뇌 뇌 0 · 야하 야 첫 114 · 탕하 탕 1 · 탁아 탁 215 · 윤치 치 150).
    /// 이름 전체가 실명(출생신고 20건 이상 — <see cref="NameGenderData.NameCounts"/>)이면 통과한다(호철·윤철·서혜). 손으로 적은 음절 표(<see cref="EvalNameLikeness(string,string)"/>)는
    /// 기본 추천의 하한으로 그대로 두고, 완성 이름 검사는 출생 통계로 본다 — 표에 없는 철·혜·태가 실명에서 흔하다.
    /// 통계가 없으면(파일 없음) 판정하지 않는다.
    /// </summary>
    public static bool HasAwkwardSyllable(string name, int fixedIndex = -1)
    {
        if (string.IsNullOrEmpty(name) || name.Length != 2 || !NameGenderData.HasData) return false;
        if (NameGenderData.NameCounts(name) != null) return false;
        if (fixedIndex != 0 && NameGenderData.FemaleRatioForFirstSyllable(name[..1], NameLikeSyllableMinBirths) == null) return true;
        if (fixedIndex != 1 && NameGenderData.FemaleRatioForLastSyllable(name[1..], NameLikeSyllableMinBirths) == null) return true;
        return false;
    }

    /// <summary>
    /// ③ 완성 이름 품질 — ② + 어색한 짝 음절(<see cref="HasAwkwardSyllable"/>) + 이름 단위 성별(요청 성별과 반대로 뚜렷이 기우는 이름 —
    /// <see cref="LeansOppositeGender"/>, 고른 음절이 없거나 첫 자리면 기본 추천 standard 탭의 GenderNote·부모 기반과 같은 판정(<see cref="GenderLeanLabel(string,string)"/>).
    /// 여아 요청의 윤철·호철·강태).
    /// 개수를 채우려 걸린 이름을 되살리지 않는다(적으면 적게 — 2026-11-27 조율 결정).
    /// </summary>
    public static string? CompletedNameRejectReason(string? lastName, string name, string? gender, int fixedIndex = -1, bool allowSurnameStart = false)
    {
        var reason = CommonRejectReason(lastName, name, fixedIndex, allowSurnameStart, gender);
        if (reason != null) return reason;
        if (HasAwkwardSyllable(name, fixedIndex)) return "awkward-syllable";
        if (gender is "male" or "female" && LeansOppositeGender(name, gender, fixedIndex)) return "opposite-gender";
        return null;
    }

    /// <summary>
    /// 완성 이름이 요청 성별과 반대로 뚜렷이 기우는가 — 실명(출생 20명 이상)이면 이름 전체 통계, 아니면 짝 음절의 그 자리 통계(출생 300명 이상, 70% 기준 —
    /// <see cref="GenderLeanLabel(string,string)"/> 과 같은 문턱). 짝 음절 = 고른 음절(<paramref name="fixedIndex"/>) 밖의 음절:
    /// 고른 음절이 없거나 첫 자리면 끝 음절(GenderLeanLabel 과 같다), 고른 음절이 끝 자리면 첫 음절 통계로 본다.
    /// 옛 판정(늘 끝 음절)은 필수 글자 '끝' 모드에서 사용자가 고른 음절의 성별 결만 봐서 결과 전체를 지웠다(김·끝: 봄 + 남아 0개·烈 + 여아 0개·자 + 남아 0개 —
    /// 2026-11-27 검토). 고른 음절의 두음·'자'·어색함을 보지 않는 것과 같은 원칙이다 — 그 글자를 넣으라는 것이 요청이다.
    /// </summary>
    public static bool LeansOppositeGender(string name, string gender, int fixedIndex = -1)
    {
        if (gender is not ("male" or "female") || string.IsNullOrEmpty(name) || name.Length != 2) return false;
        // 출생 10~19명 이름 — 이름 통계 문턱(20)에 못 미쳐 음절 통계로 판정했는데, 실명 먼저 순서(필수 글자 RealNameMinBirths 10)가 이 구간을 앞으로 올리자
        // 남아 요청 상위에 여성 90% 이름이 왔다(2026-12-01 합친 뒤 런타임 검증). 이 구간만 이름 자체 통계를 가운데로 당겨((f+2)/(n+4)) 같은 70% 문턱으로 본다.
        // 미학 성별 적합(GenderLean — /name 점수)은 그대로다 — 이 판정은 생성 관문에서만 쓴다.
        // 사용자가 끝 음절을 고른 경우(fixedIndex 1)는 아래 11/27 원칙(짝 음절 통계) 그대로 — 고른 음절의 성별 결로 결과가 비지 않게(여아 + '준' 끝·烈 끝)
        if (fixedIndex != 1 && !ManualGenderLean.ContainsKey(name) && NameGenderData.NameCounts(name) == null
            && NameGenderData.NameCounts(name, SmallSampleGenderMinBirths) is { } small)
        {
            double smoothedFemale = (small.f + 2.0) / (small.m + small.f + 4.0);
            double oppositeSmall = gender == "female" ? 1.0 - smoothedFemale : smoothedFemale;
            return oppositeSmall >= LabelThreshold;
        }
        if (fixedIndex != 1 || NameGenderData.NameCounts(name) != null || ManualGenderLean.ContainsKey(name))
            return GenderLeanLabel(name, gender) != null;
        var femaleRatio = NameGenderData.FemaleRatioForFirstSyllable(name[..1]);
        if (femaleRatio == null) return false;
        double opposite = gender == "female" ? 1.0 - femaleRatio.Value : femaleRatio.Value;
        return opposite >= LabelThreshold;
    }
}
