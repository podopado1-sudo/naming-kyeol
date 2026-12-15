using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Application.Engines;

/// <summary>
/// 특이/희귀 성씨 최적화 이름 추천 엔진
/// 희귀 성씨의 발음 특성을 분석하고, 성씨+이름 전체의 발음 리듬을 최적화한다.
/// </summary>
public class RareSurnameEngine : IRareSurnameEngine
{
    /// <summary>흔한 성씨 상위 약 30개</summary>
    private static readonly HashSet<string> CommonSurnames = new()
    {
        "김", "이", "박", "최", "정", "강", "조", "윤", "장", "임",
        "한", "오", "서", "신", "권", "황", "안", "송", "류", "전",
        "홍", "고", "문", "양", "손", "배", "백", "허", "유", "남"
    };

    /// <summary>보통 빈도 성씨 (상위 31~50위)</summary>
    private static readonly HashSet<string> ModerateSurnames = new()
    {
        "심", "노", "하", "곽", "성", "차", "주", "우", "구", "민",
        "원", "진", "나", "지", "함", "엄", "채", "변", "천", "방"
    };

    /// <summary>매우 희귀한 성씨</summary>
    private static readonly HashSet<string> VeryRareSurnames = new()
    {
        "봉", "빈", "탁", "편", "필", "감", "국", "궁", "근", "금",
        "내", "뇌", "돈", "두", "라", "로", "묘", "묵", "미", "반",
        "범", "복", "비", "삼", "상", "섭", "소", "승", "시", "아",
        "애", "옥", "옹", "완", "왕", "요", "용", "위", "육", "음",
        "자", "종", "증", "초", "탄", "후", "표", "태", "피", "화"
    };

    /// <summary>부드러운 초성 (성씨 받침 뒤에 자연스러운 연결)</summary>
    private static readonly HashSet<string> SoftInitials = new()
    {
        "ㅇ", "ㄴ", "ㅁ", "ㄹ"
    };

    /// <summary>강한 파열음 초성</summary>
    private static readonly HashSet<string> StrongPlosives = new()
    {
        "ㄱ", "ㄲ", "ㄷ", "ㄸ", "ㅂ", "ㅃ", "ㅈ", "ㅉ", "ㅊ", "ㅋ", "ㅌ", "ㅍ"
    };

    /// <summary>
    /// 발음 풀 크기 — 첫/둘째 음절 각각 <see cref="SelectReadingPool"/> 상위 N개 발음.
    /// N×N 전수 조합이 후보가 되므로, 옛 구현(150개 풀 + 후보 500개 상한)처럼 풀 앞쪽 3~4개
    /// 발음만 첫음절이 되는 절단이 없다. 64 = 인명 빈출 한자를 가진 발음 81개(2026-09-08 실측) 중
    /// 상위 — 서·우·윤·진은 물론 은·예·린까지 들어오는 크기.
    /// </summary>
    public const int ReadingPoolSize = 64;

    /// <summary>음절당 표시할 한자 옵션 수</summary>
    private const int HanjaOptionsPerSyllable = 3;

    /// <summary>
    /// 결과 안에서 같은 둘째 음절의 최대 개수 — NamePoolEngine의 둘째글자당 3개 캡과 동일.
    /// 채점이 순수 음운이라 받침 성씨(봉·탁)에서는 첫음절 그룹마다 1위가 전부 'X수'였다
    /// (20개 중 9~12개, 2026-09-08 실측). 라운드-로빈은 첫음절만 분산하므로 둘째 음절은 따로 캡을 둔다.
    /// </summary>
    private const int MaxPerSecondSyllable = 3;

    /// <summary>
    /// 종합 점수를 매길 후보 수 — 발음 조화로 넓게 고른 앞쪽(요청 개수의 4배, 최소 120)만 ScoringService 로 채점한다.
    /// 옛 크기(3배, 최소 30)는 받침 있는 성(김·남궁·봉·탁)마다 앞쪽 30개가 거의 같아, 종합 점수가 같은 30개의 순서만 바꿨다 —
    /// 김·남궁 상위 10 이 순서만 다른 같은 10개(9/10, 2026-11-27 검토). 120 이면 종합 점수(성씨 획수 수리·발음오행 사슬·성+이름 연음)가
    /// 성씨마다 다른 이름을 올리고, 그보다 넓혀도 10개 요청의 결과는 같다(실측 160·200). 요청 하나에 채점 120~200번(약 50ms)
    /// </summary>
    public static int ShortlistSize(int count) => Math.Max(count * 4, 120);

    /// <summary>
    /// 1~3위 자리(<see cref="TopSlotCount"/>)에 먼저 앉히는 이름의 출생 통계 문턱 — 남녀 합 30명 이상(<see cref="NameGenderData.NameCounts"/> — 2008~2019 출생신고, 10명 미만 이름은 통계에 없다).
    /// 2026-12-08 사용자 결정 11-6('추천대로'): 순서 열쇠(<see cref="RankKey"/>)는 그대로 두고 앞쪽 후보(<see cref="ShortlistSize"/>) 안에서 문턱을 넘는 후보를 열쇠 순으로 1~3위에 먼저 앉힌다.
    /// 거르지 않는다 — 모자라면 있는 만큼만 앉히고, 결과 개수와 카드 점수(종합·미학·출생 정보 조화)는 그대로라 1위 종합이 4위 아래보다 몇 점 낮을 수 있다.
    /// 옛 순서는 1~3위에 실명이 거의 없는 이름을 자주 올렸다(12/08 덤프 남아 1~3위 174칸 중 72칸이 30명 미만 — 우지 16·건리 16·형지 28명, 예용은 통계에 없음)
    /// </summary>
    public const int TopSlotMinBirths = 30;

    /// <summary>출생 통계 문턱(<see cref="TopSlotMinBirths"/>)을 넘는 이름을 먼저 앉히는 앞 자리 수 — 1~3위(2026-12-08 결정 11-6)</summary>
    public const int TopSlotCount = 3;

    private readonly IScoringService _scoring;

    /// <param name="scoringService">
    /// /evaluate 와 같은 채점 서비스(DI 가 넘긴다). 없으면(엔진을 직접 만드는 테스트·도구) 같은 구성의 기본 채점기를 만든다 —
    /// 어느 경로든 출생일이 실제로 순위·점수에 들어간다(2026-11-27 사용자 결정: 출생일을 쓴다).
    /// </param>
    public RareSurnameEngine(IScoringService? scoringService = null)
    {
        _scoring = scoringService ?? new ScoringService(
            new AestheticEngine(),
            new HarmonyEngine(new SajuCalculationService(), new YongshinCalculationService()),
            new RarityScoringEngine());
    }

    /// <summary>
    /// 세 단계 — ① 성씨와의 발음 조화(<see cref="ScoreCandidateCore"/>)로 첫 음절이 고루 퍼지게 <see cref="ShortlistSize"/> 개를 고르고,
    /// ② 그 후보를 /evaluate 와 같은 종합 점수(ScoringService — 출생일·시각·성별·톤)로 매긴 뒤, ③ 종합 점수에 성씨 맞닿음 점수를 조금 섞은 열쇠
    /// (<see cref="RankKey"/> — 종합 × 0.9 + <see cref="SurnameFitScore"/> × 0.1, 2026-12-02)로 같은 다양성 규칙을 다시 돌려 <paramref name="count"/> 개를 남긴다.
    /// 그때 1~3위에는 출생 통계 <see cref="TopSlotMinBirths"/>명 이상인 후보를 열쇠 순으로 먼저 앉힌다(2026-12-08 결정 11-6 — <see cref="PickTopSlots"/>).
    /// 카드의 종합 점수 값은 /evaluate 그대로이고 순서만 열쇠를 따른다 — 그래서 종합 점수가 몇 점 낮은 이름이 위에 올 수 있다
    /// (덤프 174호출의 상위 10 에서 아래 카드가 위 카드보다 높은 폭 — 12/02 최대 4점, 1위가 종합 최고점이 아닌 호출 26. 1~3위를 먼저 앉히는 결정 11-6 뒤 최대 7점
    /// (편·남 3위 은재 84 · 4위 건리 91), 그런 호출 45(1위와의 차 최대 5점). 4위 아래끼리는 그대로 최대 4점이다).
    /// 옛 구현은 birthDate 를 받기만 하고 읽지 않아(화면은 '(필수)'로 막았다) 날짜가 달라도 같은 10개였고, 발음 조화가 상한에 몰려
    /// 성이 달라도 같은 10개가 99~100점으로 나왔다(2026-11-26 버그 목록 rare-surname-birthdate-unused·rare-surname-score-saturated).
    /// </summary>
    public async Task<RareSurnameAnalysis> AnalyzeAndRecommendAsync(
        string lastName,
        DateTime birthDate,
        string gender,
        string tone,
        int count,
        TimeSpan? birthTime = null)
    {
        if (string.IsNullOrWhiteSpace(lastName))
            throw new ArgumentException("성씨는 필수입니다.", nameof(lastName));

        if (count < 1) count = 10;
        if (count > 50) count = 50;

        // 성별·톤은 채점과 같은 규칙으로 — 'Female'·'Neutral' 처럼 대문자로 와도 생성 풀과 채점이 같은 값을 본다
        var normalizedGender = ScoringService.NormalizeGender(gender);
        var normalizedTone = ScoringService.NormalizeTone(tone);

        var rarityLevel = DetermineRarityLevel(lastName);
        var isRare = rarityLevel >= 3;
        var phoneticAnalysis = AnalyzePhonetics(lastName);

        // 한자 기반 이름 후보 생성 (품질순 발음 풀 — 순서가 결정적이라 아래 안정 정렬의 동점 순서도 결정적)
        var rawCandidates = GenerateNameCandidates(lastName, normalizedGender, normalizedTone);

        // ① 발음 조화 점수 계산 및 정렬 — 한자 옵션은 최종 선발분에만 붙인다 (후보 수천 개 × 사전 조회 회피)
        var shortlist = BuildShortlist(lastName, rawCandidates, count);

        // ② 종합 점수 — /evaluate(같은 이름·생년월일·시각·성별·톤)와 같은 값. 배정 한자도 그 채점이 쓴 것(카드에 보이는 한자)
        var assigned = new Dictionary<RareSurnameCandidate, IReadOnlyList<HanjaData.HanjaInfo?>>();
        foreach (var candidate in shortlist)
        {
            var score = await _scoring.EvaluateAsync(candidate.Name, lastName, birthDate, normalizedGender, normalizedTone, birthTime);
            candidate.FinalScore = score.FinalScore;
            candidate.AestheticScore = score.AestheticScore;
            candidate.BirthHarmonyScore = score.HarmonyScore;
            assigned[candidate] = score.AssignedHanja;
        }

        // ③ 순서 — 종합 점수에 성씨 맞닿음 점수(SurnameFitScore)를 조금 섞은 열쇠(RankKey)로, 같은 다양성 규칙(첫 음절 라운드-로빈·둘째 음절 캡)을 다시.
        // 카드의 종합 점수 값은 그대로다(순서만). 동점은 종합 점수, 그다음 발음 조화, 그다음 ① 의 순서(안정 정렬)
        var surnameFit = shortlist.ToDictionary(c => c, c => SurnameFitScore(lastName, c.Name));
        double Key(RareSurnameCandidate c) => RankKey(c.FinalScore, surnameFit[c]);
        var byRank = shortlist
            .OrderByDescending(Key)
            .ThenByDescending(c => c.FinalScore)
            .ThenByDescending(c => c.HarmonyScore)
            .ToList();
        // 1~3위는 출생 통계 30명 이상인 후보 먼저(2026-12-08 결정 11-6), 4위부터는 나머지를 같은 열쇠·같은 다양성 규칙으로
        var topSlots = PickTopSlots(byRank, Math.Min(TopSlotCount, count));
        var rest = PickDiverse(byRank.Except(topSlots).ToList(), count - topSlots.Count, Key, topSlots)
            .OrderByDescending(Key)
            .ThenByDescending(c => c.FinalScore)
            .ThenByDescending(c => c.HarmonyScore);
        var scoredCandidates = topSlots.Concat(rest).ToList();

        var topCache = new Dictionary<string, List<HanjaData.HanjaInfo>>();
        foreach (var candidate in scoredCandidates)
            AttachHanjaOptions(candidate, assigned.GetValueOrDefault(candidate), topCache);

        // 음운 노트(2026-12-08 결정 10-1) — 이름 안만. 성씨 ↔ 이름 경계는 '발음 분석'·근거 줄이 이미 말한다. 순서를 정한 뒤라 점수·순서와 무관하다
        foreach (var candidate in scoredCandidates)
            candidate.PhonologyNotes = KoreanUtils.DescribeNamePhonology(lastName, candidate.Name);

        return new RareSurnameAnalysis
        {
            LastName = lastName,
            IsRareSurname = isRare,
            RarityLevel = rarityLevel,
            PhoneticAnalysis = phoneticAnalysis,
            Candidates = scoredCandidates
        };
    }

    /// <summary>
    /// 결과 순서에 섞는 성씨 맞닿음 점수(<see cref="SurnameFitScore"/>)의 무게 — 순서 열쇠 <see cref="RankKey"/> = 종합 점수 × 0.9 + 성씨 맞닿음 점수 × 0.1
    /// (2026-12-02 사용자 결정 1 '추천대로' — 재정렬에 성씨 발음 조화를 섞는다).
    /// 11/27 결정(종합 점수로 다시 정렬)만으로는 순서가 성씨 소리를 거의 보지 않았다 — 종합 점수는 미학 0.7 + 출생 정보 조화 0.3 이라 성씨는 연음·수리 정도로만 들어가,
    /// 소리 부류가 같은 성(봉·편·빈·반·범·필 / 용·왕·옹 / 김·금·감)의 상위 10 이 8~10개씩 겹쳤다. 섞는 것은 발음 조화 점수 전체가 아니라 성씨 쪽 세 항목뿐이다 —
    /// 이름 두 글자만의 항목(이름 안 음령오행·리듬·이름다움)은 어느 성에나 같아 섞어도 성씨마다 갈라지지 않았다(발음 조화 30% 섞기: 겹침 8개 이상 99 → 90).
    /// 0.1 은 측정으로 골랐다(2026-12-02 — 결정 10-3 전, 음령오행 역방향 값이 0.85 · 0.2 이던 때의 값이다) — 12개 성 66쌍 × 성별·톤 9 × 출생일 3(2025-03-02·2020-08-20·2023-11-20)에서 상위 10 이 8개 이상 겹치는 쌍: 종합만 99 →
    /// 0.1 71 · 0.15 67 · 0.2 75, 발음 조화 전체 30% 90(0.35 는 2025-03-02 하루만 — 종합만 34 → 31). 무게를 올릴수록 성씨 쪽 항목 가운데 같은 부류 성에 공통인 것(연결·음령오행)이 같은 이름을 함께 올려
    /// 겹침이 다시 늘고, 평균 종합 점수가 내려간다(29성 × 성별 3 × 시각 2 의 상위 10 평균 86.38 → 0.1 86.17 · 0.15 85.94 · 0.2 85.65, 실명 비율은 94% 그대로).
    /// 다른 출생일 3개(2019-05-15·2022-01-07·2024-12-31)에서도 97 → 0.1 73. 같은 10개인 쌍은 6일 54조합(출생일 6 × 성별·톤 9)에서 종합만 8 · 0.1 9(거의 용-옹).
    /// 결정 10-3(정방향만)·11-6(1~3위 출생 30명 이상 먼저) 뒤 같은 54조합을 다시 잰 값(2026-12-11): 8개 이상 겹치는 쌍이 종합만 176 · 0.1 159 · 0.15 187 · 0.2 212 — 0.1 이 여전히 가장 적다.
    /// 무게 0.1 의 전후는 두 결정 전(64a0cf4) 153 → 10-3 만 175 → 11-6 까지 159 이고, 편-범·용-옹 두 쌍을 빼면 81 → 119 → 105 로 늘었다(같은 10개는 8 → 8 → 8, 모두 이 두 쌍).
    /// 같은 소리 두 쌍(편-범·용-옹)은 이 세 항목이 엔진이 내는 모든 첫 글자에서 같아 섞어도 가르지 못하고, 빈-필은 이름 첫소리 ㄴ(필나 [필라])에서만 갈린다
    /// (테스트 Rare_SameFitSurnamePairs_AreOnlyTwo).
    /// 종합 점수 차이로 옮기면 이름 첫소리가 바뀌는 연결(탁수 [탁쑤] — 연결 20점 중 10점)은 약 3점, 성씨와 모음 소리가 같은 이름은 약 1점, 음령오행 상극(↔ 상생)은 약 2점 뒤로 간다 —
    /// 종합 점수가 그보다 크게 앞서면 그 이름이 그대로 위에 온다
    /// </summary>
    public const double SurnameFitRankWeight = 0.1;

    /// <summary>결과 순서의 열쇠 — 종합 점수(0~100) × (1 − <see cref="SurnameFitRankWeight"/>) + 성씨 맞닿음 점수(0~100) × <see cref="SurnameFitRankWeight"/>. 응답에는 싣지 않는다(카드 점수는 종합 그대로)</summary>
    public static double RankKey(int finalScore, double surnameFit)
        => finalScore * (1 - SurnameFitRankWeight) + surnameFit * SurnameFitRankWeight;

    // 발음 조화(ScoreCandidateCore)의 성씨 쪽 세 항목 배점 — 1 연결 · 2-2 성씨 → 이름 첫 글자 음령오행 · 2-3 모음 소리
    private const double JointPoints = 20;
    private const double SurnameOhaengPoints = 8;
    private const double VowelPoints = 6;

    /// <summary>
    /// 성씨 맞닿음 점수 0~100 — 발음 조화(<see cref="ScoreCandidateCore"/>)의 성씨 끝 글자 ↔ 이름 첫 글자 세 항목(연결 0~20 · 음령오행 0~8 · 모음 소리 0~6, 34점)을
    /// 같은 표(<see cref="BoundaryTerms"/> — <see cref="JointRule"/>·<see cref="SurnameOhaengRatio"/>(정방향만 — 2026-12-08 결정 10-3)·<see cref="SameVowelSound"/>)로 매겨 100점 꼴로. 카드 근거의 첫 줄들(첫소리 연결·
    /// '성씨와 이름 첫 글자 음령오행'·'모음 소리가 같아')이 이 세 항목이다. 한글 음절이 아닌 성·이름은 모음 항목이 없다(발음 조화와 같다 — 입력 검사가 막는다)
    /// </summary>
    public static double SurnameFitScore(string lastName, string name)
    {
        var b = BoundaryTerms(lastName, name);
        double points = b.JointRatio * JointPoints
                        + (b.SurnameOhaeng ?? 0) * SurnameOhaengPoints
                        + (b.SameVowel is bool same ? (same ? MonotonousVowelRatio : 1.0) * VowelPoints : 0);
        return points / (JointPoints + SurnameOhaengPoints + VowelPoints) * 100;
    }

    /// <summary>성씨 끝 글자 ↔ 이름 첫 글자 세 항목의 값 — 발음 조화(<see cref="ScoreCandidateCore"/>)와 순서 열쇠(<see cref="SurnameFitScore"/>)가 같은 값을 쓴다.
    /// <see cref="SurnameRelation"/> 은 음령오행 항목의 관계(성씨 → 이름 첫 글자, 정방향만) — 카드 근거 줄이 이 값으로 '상생'·'상극'을 쓴다</summary>
    private readonly record struct SurnameBoundary(
        double JointRatio, string? JointNote, double? SurnameOhaeng, KoreanUtils.EumryeongRelation SurnameRelation, bool? SameVowel);

    private static SurnameBoundary BoundaryTerms(string lastName, string name)
    {
        // 1. 성씨 끝소리 ↔ 이름 첫소리 (0~1, 소리가 바뀌면 그 까닭 문장)
        var (flowRatio, jointNote) = EvalSurnameJoint(lastName, name);
        double? surnameOhaeng = null;
        var relation = KoreanUtils.EumryeongRelation.Unknown;
        bool? sameVowel = null;
        if (name.Length >= 1)
        {
            var first = name[0].ToString();
            // 2-2. 성씨 끝 글자 → 이름 첫 글자 음령오행 — 다른 화면(조화 발음오행 점수·/evaluate 강점·참고 줄)과 같은 판정(정방향만, 2026-12-08 결정 10-3)
            relation = KoreanUtils.GetEumryeongRelation(
                KoreanUtils.GetEumryeongFiveElement(lastName[^1]), KoreanUtils.GetEumryeongFiveElement(first[0]));
            surnameOhaeng = SurnameOhaengRatio(relation);
            // 2-3. 성씨 끝 글자 ↔ 이름 첫 글자 모음 소리 — <see cref="SameVowelSound"/>
            if (IsHangulSyllable(lastName[^1]) && IsHangulSyllable(first[0]))
                sameVowel = SameVowelSound(lastName[^1], first[0]);
        }
        return new SurnameBoundary(flowRatio, jointNote, surnameOhaeng, relation, sameVowel);
    }

    /// <summary>
    /// 성씨 끝 글자 → 이름 첫 글자 음령오행 값(0~1) — 관계는 <see cref="KoreanUtils.GetEumryeongRelation"/>(조화 발음오행 점수 <c>HarmonyEngine</c>·
    /// 설명 <c>ExplanationEngine.AnalyzeOhaeng</c> 과 같은 판정 — 앞 → 뒤 정방향만 상생·상극). 값은 옛 산식(<see cref="NamingPrinciples.EvalOhaengSynergy"/>)의
    /// 정방향 상생 1.0 · 같은 오행 0.7 · 정방향 상극 0.15 · 그 밖 0.5 를 그대로 쓰고, 역방향(뒤가 앞을 낳거나 이기는 것 — 봉 + 서X 水 ← 金, 마 + 영X 水 ← 土)은
    /// '그 밖' 0.5 로 본다(옛 값 역방향 상생 0.85 · 역방향 상극 0.2). 순서는 조화 점수와 같다(상생 &gt; 같음 &gt; 그 밖 &gt; 상극 — 100 · 65 · 55 · 20).
    /// 2026-12-08 사용자 결정 10-3('추천대로'): 옛 산식은 역방향 극도 '상극'이라 써서(카드 근거 0.2 이하) 같은 성명이 standard 탭 '상생'·희귀 탭 '상극'이었다
    /// (마영주·표영주 — 12/08 덤프 /search 두 탭에 함께 나온 163성명 중 28). 이름 두 글자 항목(2)의 값은 공용 산식 그대로다(다른 엔진과 같은 이름 안 산식)
    /// </summary>
    private static double SurnameOhaengRatio(KoreanUtils.EumryeongRelation relation) => relation switch
    {
        KoreanUtils.EumryeongRelation.Generating => 1.0,
        KoreanUtils.EumryeongRelation.Same => 0.70,
        KoreanUtils.EumryeongRelation.Overcoming => 0.15,
        _ => 0.5, // 그 밖(역방향 포함)·모름 — 옛 산식의 '그 밖'·한글 아님 값
    };

    /// <summary>
    /// 다양성 보정 추출 — 같은 첫 글자가 결과를 도배하지 않도록 라운드-로빈.
    /// 첫 글자별 그룹(그룹 안 순서 = <paramref name="ordered"/> 순서) → 그룹 1위의 <paramref name="key"/> 순 → 한 바퀴에 그룹마다 하나씩.
    /// 둘째 글자는 <see cref="MaxPerSecondSyllable"/> 캡 — 캡에 걸린 후보는 버리고 그 그룹의 다음 후보로 넘어가므로 첫음절 다양성(그룹당 1개씩)은 그대로다.
    /// <paramref name="seated"/> = 이미 앞 자리에 앉힌 후보(<see cref="PickTopSlots"/> — <paramref name="ordered"/> 에는 없다): 둘째 글자 캡에 세고, 그 첫 글자 그룹은 앉힌 수만큼 바퀴를 거른다
    /// (첫 바퀴 몫을 쓴 것 — 앉힌 우진 뒤에 우지가 또 나오지 않는다).
    /// </summary>
    private static List<RareSurnameCandidate> PickDiverse(
        List<RareSurnameCandidate> ordered, int take, Func<RareSurnameCandidate, double> key,
        IReadOnlyList<RareSurnameCandidate> seated)
    {
        var groups = ordered
            .GroupBy(c => c.Name.Length > 0 ? c.Name[0] : default(char))
            .Select(g => g.ToList())
            .OrderByDescending(g => key(g[0]))
            .ToList();

        var picked = new List<RareSurnameCandidate>();
        var indices = new int[groups.Count];
        var secondSyllableCounts = new Dictionary<char, int>();
        foreach (var s in seated)
        {
            var second = s.Name.Length > 1 ? s.Name[1] : default(char);
            secondSyllableCounts[second] = secondSyllableCounts.GetValueOrDefault(second) + 1;
        }
        var skipRounds = groups.Select(g => seated.Count(s => s.Name[0] == g[0].Name[0])).ToArray();
        for (int round = 0; picked.Count < take; round++)
        {
            bool added = false;
            for (int g = 0; g < groups.Count && picked.Count < take; g++)
            {
                if (round < skipRounds[g])
                {
                    added = true; // 거른 바퀴 — 다음 바퀴에 이 그룹이 낸다
                    continue;
                }
                while (indices[g] < groups[g].Count)
                {
                    var cand = groups[g][indices[g]++];
                    var second = cand.Name.Length > 1 ? cand.Name[1] : default(char);
                    if (secondSyllableCounts.GetValueOrDefault(second) >= MaxPerSecondSyllable) continue;
                    secondSyllableCounts[second] = secondSyllableCounts.GetValueOrDefault(second) + 1;
                    picked.Add(cand);
                    added = true;
                    break;
                }
            }
            if (!added) break;
        }
        return picked;
    }

    /// <summary>① 앞쪽 후보 — 발음 조화(<see cref="ScoreCandidateCore"/>) 순으로 첫 음절이 고루 퍼지게 <see cref="ShortlistSize"/> 개</summary>
    private static List<RareSurnameCandidate> BuildShortlist(string lastName, List<string> rawCandidates, int count)
    {
        var scored = rawCandidates
            .Select(name => ScoreCandidateCore(lastName, name))
            .OrderByDescending(c => c.HarmonyScore)
            .ToList();
        return PickDiverse(scored, ShortlistSize(count), c => c.HarmonyScore, Array.Empty<RareSurnameCandidate>());
    }

    /// <summary>
    /// 1~3위 자리(2026-12-08 결정 11-6) — 열쇠 순(<paramref name="byRank"/>)으로 출생 통계(남녀 합) <see cref="TopSlotMinBirths"/>명 이상인 후보를 <paramref name="slots"/> 개까지.
    /// 첫 음절은 겹치지 않게 고른다(라운드-로빈 첫 바퀴와 같은 규칙 — 결과의 첫 음절은 전부터 서로 달랐다). 그렇게 모자라면 겹쳐도 채우고, 그래도 모자라면 있는 만큼만
    /// </summary>
    public static List<RareSurnameCandidate> PickTopSlots(List<RareSurnameCandidate> byRank, int slots)
    {
        var known = byRank.Where(c => NameGenderData.NameCounts(c.Name, TopSlotMinBirths) != null).ToList();
        var top = known.DistinctBy(c => c.Name[0]).Take(slots).ToList();
        top.AddRange(known.Except(top).Take(slots - top.Count).ToList());
        return top.OrderBy(byRank.IndexOf).ToList();
    }

    /// <summary>
    /// ① 앞쪽 후보의 이름 — 종합 점수를 매기기 전이라 출생일과 무관하다. 테스트가 1~3위 자리(결정 11-6)를 따로 셀 때 쓰는 후보 풀이다
    /// (성별·톤은 <see cref="AnalyzeAndRecommendAsync"/> 와 같이 정규화)
    /// </summary>
    public static IReadOnlyList<string> ShortlistNames(string lastName, string gender, string tone, int count)
        => BuildShortlist(lastName, GenerateNameCandidates(lastName, ScoringService.NormalizeGender(gender), ScoringService.NormalizeTone(tone)), count)
            .Select(c => c.Name).ToList();

    /// <summary>
    /// 성씨 희귀도 레벨 판별
    /// 1=흔함 (상위 30), 2=보통 (상위 31~50), 3=희귀, 4=매우희귀
    /// </summary>
    public int DetermineRarityLevel(string surname)
    {
        if (string.IsNullOrWhiteSpace(surname)) return 1;

        if (CommonSurnames.Contains(surname)) return 1;
        if (ModerateSurnames.Contains(surname)) return 2;
        if (VeryRareSurnames.Contains(surname)) return 4;

        // 복성은 희귀
        if (SurnameData.IsTwoCharSurname(surname)) return 3;

        // 나머지 1자 성씨 중 목록에 없는 것은 희귀
        return 3;
    }

    /// <summary>
    /// 이름 첫 글자 초성 — 발음 분석 문장이 훑는 순서(문장에 나오는 순서). 울림소리(ㅇ·ㄴ·ㅁ·ㄹ)를 앞에,
    /// 평음 다섯은 된소리 예시가 거르기(같은 자음 겹침 — 탁가)에 걸리지 않게 ㅅ·ㅈ 을 앞에 둔다.
    /// ㄹ 은 2026-12-08 에 넣었다 — 옛 목록은 '생성 관문(두음 자모 규칙)이 ㄹ 로 시작하는 이름을 만들지 않는다'며 뺐지만, 문장 끝의
    /// '그 밖의 자음으로 시작하면 소리가 바뀌지 않아 무난합니다'가 목록에 없는 ㄹ 까지 덮어, 같은 표(<see cref="JointRule"/>)가 이름 첫소리 ㄹ 이
    /// [ㄴ]으로 바뀐다고 매기는 받침 ㄱ·ㄷ·ㅂ·ㅁ·ㅇ 성(김·탁·봉·남궁 …)에 거짓 문장이 됐다(김라 → [김나]). 이 문장은 성씨 설명이라 엔진이 내지 않는 꼴도 말한다
    /// </summary>
    private static readonly string[] PhoneticSampleInitials =
        { "ㅇ", "ㄴ", "ㅁ", "ㄹ", "ㅅ", "ㅈ", "ㄱ", "ㄷ", "ㅂ", "ㅎ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㄲ", "ㄸ", "ㅃ", "ㅆ", "ㅉ" };

    /// <summary>
    /// 성씨 발음 특성 분석 — /rare-surname '발음 분석' 문장. 점수와 같은 표(<see cref="JointRule"/>·<see cref="JointBand"/>)에서 만든다:
    /// 이름 첫 초성마다 성씨 끝 글자 + (초성 + ㅏ) 를 그 표로 매겨, 카드 근거(<see cref="ScoreCandidateCore"/>)와 같은 띠
    /// (0.85 이상 '부드럽게 이어짐' · 0.65 이상 '무난' · 그 아래 '딱딱함')로 묶고, 소리가 바뀌는 칸은 바뀐 소리를 적는다.
    /// 옛 문장은 받침 유무만 보고 받침 있는 성 모두에 'ㅇ/ㄴ/ㅁ 시작이면 부드럽다', 받침 없는 성에 '자음으로 시작하면 구분감이 생겨 좋다'고 했다 —
    /// 앞의 것은 설(ㄹ 받침 + ㄴ → [설라]) 카드의 감점 근거와, 뒤의 것은 점수(받침 없는 성은 ㅇ 시작이 가장 높다 — EvalSurnameFlow)와 반대였다(2026-11-27 재검토)
    /// </summary>
    public string AnalyzePhonetics(string surname)
    {
        if (string.IsNullOrWhiteSpace(surname))
            return "성씨가 비어 있습니다.";

        var lastChar = surname[^1];
        if (!IsHangulSyllable(lastChar))
            return $"성씨 '{surname}': 한글 성씨가 아니어서 발음을 나눠 보지 못했어요.";

        var (initial, vowel, rawFinal) = KoreanUtils.Decompose(lastChar);
        var final_ = PhonologyJointLoader.NormalizeFinal(rawFinal);
        // 복성은 이름과 맞닿는 끝 글자를 밝힌다(남궁 → '궁')
        var who = surname.Length > 1 ? $"성씨 '{surname}'(끝 글자 '{lastChar}')" : $"성씨 '{surname}'";
        var sentences = new List<string>
        {
            string.IsNullOrEmpty(final_)
                ? $"{who}: 초성 '{initial}', 받침 없음 — 이름 첫소리가 성씨 받침 때문에 바뀌는 일이 없습니다."
                : $"{who}: 초성 '{initial}', 받침 '{final_}'."
        };

        var rows = PhoneticSampleInitials
            .Select(ini =>
            {
                var sample = ComposeSyllable(ini, VowelA, "");
                var (ratio, change) = JointRule(lastChar, sample);
                return (Initial: ini, Sample: sample, Ratio: ratio, Change: change, Band: JointBand(ratio));
            })
            .ToList();

        // ① 부드럽게 이어짐(0.85 이상) — 연음·성씨 받침만 바뀌는 칸은 그 소리를 함께 적는다
        var smooth = rows.Where(r => r.Band == JointBandKind.Smooth).ToList();
        if (smooth.Count > 0)
        {
            var liaison = smooth.Where(r => r.Change == JointChange.Liaison).ToList();
            var surnameOnly = smooth.Where(r => r.Change is JointChange.SurnameNasal or JointChange.SurnameLiquid).ToList();
            var details = new List<string>();
            if (liaison.Count > 0)
                details.Add($"{JamoList(liaison.Select(r => r.Initial))} 앞에서는 받침이 넘어가 이어 읽{(surnameOnly.Count > 0 ? "히고" : "혀요")}" +
                            $"({Example(lastChar, liaison[0].Sample, JointChange.Liaison)})");
            if (surnameOnly.Count > 0)
            {
                var how = surnameOnly[0].Change == JointChange.SurnameNasal ? "콧소리로" : "'ㄹ'로";
                details.Add($"{JamoList(surnameOnly.Select(r => r.Initial))} 앞에서는 받침만 {how} 바뀌어" +
                            $"({Example(lastChar, surnameOnly[0].Sample, surnameOnly[0].Change)}) 이름 소리는 그대로예요");
            }
            var head = $"이름 첫 글자가 {JamoList(smooth.Select(r => r.Initial))}{JamoEuro(smooth[^1].Initial)} 시작하면 부드럽게 이어집니다";
            sentences.Add(details.Count == 0 ? head + "." : $"{head} — {string.Join(", ", details)}.");
        }

        // ② 이름 첫소리가 바뀜(딱딱함 띠) — 바뀐 소리마다 한 묶음
        var shifted = rows.Where(r => r.Band == JointBandKind.Rough && IsNameShift(r.Change)).ToList();
        if (shifted.Count > 0)
        {
            var parts = shifted
                .GroupBy(r => r.Change)
                .Select((g, i) => $"{JamoList(g.Select(r => r.Initial))}{JamoEuro(g.Last().Initial)} 시작하면 {(i == 0 ? "이름 첫소리가 " : "")}" +
                                  $"{ChangeLabel(g.Key)}({Example(lastChar, g.First().Sample, g.Key)})")
                .ToList();
            sentences.Add($"{string.Join(", ", parts)} 바뀌어 점수를 낮게 줍니다.");
        }

        // ③ 소리는 그대로인데 딱딱한 칸(받침 없는 성의 된소리 — 0.65 아래)
        var plainRough = rows.Where(r => r.Band == JointBandKind.Rough && !IsNameShift(r.Change)).ToList();
        if (plainRough.Count > 0)
            sentences.Add($"{JamoList(plainRough.Select(r => r.Initial))}{JamoEuro(plainRough[^1].Initial)} 시작하면 다소 딱딱하게 들려 점수를 낮게 줍니다.");

        // ④ 나머지 — 무난(0.65 이상, 소리 그대로). ①~③이 이미 적은 자음 밖이라 '그 밖의 자음'
        if (rows.Any(r => r.Band == JointBandKind.Ok))
            sentences.Add($"그 밖의 자음으로 시작하면 {(string.IsNullOrEmpty(final_) ? "" : "소리가 바뀌지 않아 ")}무난합니다.");

        // ⑤ 성씨 모음과 같은 모음 소리로 시작하는 이름(작명 스킬 10 — ScoreCandidateCore 2-3)
        var sameVowel = SameVowelExamples(lastChar);
        var label = VowelSoundLabel(vowel);
        sentences.Add(label.EndsWith("소리", StringComparison.Ordinal)
            ? $"성씨 모음과 같은 {label}로 시작하는 이름{(sameVowel.Length > 0 ? $"({sameVowel} …)" : "")}은 단조롭게 들려 점수를 조금 낮게 줍니다."
            : $"성씨 모음 {label}와 같은 모음으로 시작하는 이름{(sameVowel.Length > 0 ? $"({sameVowel} …)" : "")}은 단조롭게 들려 점수를 조금 낮게 줍니다.");

        return string.Join(" ", sentences);
    }

    // ═══════════════════════════════════════════════════════════════
    // 성씨 끝소리 ↔ 이름 첫소리 — 점수(EvalSurnameJoint)와 발음 분석 문장(AnalyzePhonetics)이 함께 쓰는 표
    // ═══════════════════════════════════════════════════════════════

    /// <summary>성씨 끝 받침과 이름 첫 초성이 만날 때의 소리 변화 (표준 발음법 — 7종성으로 묶은 받침 기준)</summary>
    internal enum JointChange
    {
        /// <summary>소리 그대로 — 받침 없는 성, 울림소리 받침(ㄴ·ㄹ·ㅁ·ㅇ) 뒤 평음(김가 [김가]), ㅇ 받침 뒤 모음(봉아 [봉아])</summary>
        None,
        /// <summary>연음 — 받침이 이름 첫 글자로 넘어가 이어 읽힌다(김아 → [기마]). 이름 첫 자음이 다른 소리로 바뀌지는 않는다</summary>
        Liaison,
        /// <summary>성씨 받침만 콧소리로(탁나 → [탕나]) — 이름 첫소리는 그대로</summary>
        SurnameNasal,
        /// <summary>성씨 받침 ㄴ 만 ㄹ 로(편리 → [펼리]) — 이름 첫소리는 그대로</summary>
        SurnameLiquid,
        /// <summary>이름 첫소리가 된소리로(탁수 → [탁쑤])</summary>
        NameTense,
        /// <summary>이름 첫소리가 거센소리로(탁하 → [타카])</summary>
        NameAspirate,
        /// <summary>이름 첫소리 ㄹ 이 ㄴ 으로(김리 → [김니] · 탁리 → [탕니])</summary>
        NameNasal,
        /// <summary>이름 첫소리 ㄴ 이 ㄹ 로(설나 → [설라])</summary>
        NameLiquid,
    }

    private enum JointBandKind { Smooth, Ok, Rough }

    /// <summary>카드 근거와 발음 분석 문장이 같은 띠를 쓴다 — 0.85 이상 '매우 자연스러움' · 0.65 이상 '무난' · 그 아래 '다소 딱딱함'</summary>
    private static JointBandKind JointBand(double ratio)
        => ratio >= 0.85 ? JointBandKind.Smooth : ratio >= 0.65 ? JointBandKind.Ok : JointBandKind.Rough;

    private static bool IsNameShift(JointChange c)
        => c is JointChange.NameTense or JointChange.NameAspirate or JointChange.NameNasal or JointChange.NameLiquid;

    /// <summary>
    /// 성씨 끝 글자 ↔ 이름 첫 글자 (0~1, 소리 변화). 받침이 없으면 <see cref="NamingPrinciples.EvalSurnameFlow"/> 그대로(소리 변화 없음).
    /// 받침이 있으면 받침을 7종성으로 묶어(<see cref="PhonologyJointLoader.NormalizeFinal"/>) 표준 발음법의 소리 변화를 보고, 기준은 하나 —
    /// **이름 첫소리가 다른 소리로 바뀌면 딱딱함(0.5 이하), 성씨 받침만 바뀌고 이름 소리가 그대로면 부드러움(0.85)**.
    ///   장애음 받침(ㄱ·ㄷ·ㅂ — 탁·국·복·섭): ㄴ·ㅁ 앞 비음화는 성씨 받침만 바뀐다(탁민 → [탕민] — 0.85) · 평음 앞 경음화(탁수 → [탁쑤] — 0.5) ·
    ///     ㅎ 앞 격음화(탁하 → [타카] — 0.5) · ㄹ 앞 비음화는 둘 다 바뀐다(탁린 → [탕닌] — 0.35)
    ///   ㄴ 받침(편·반·빈): ㄹ 앞 유음화는 성씨 받침만(편리 → [펼리] — 0.85) / ㄹ 받침(설·필): ㄴ 앞 유음화는 이름 첫소리가(설나 → [설라] — 0.45) /
    ///   ㅁ·ㅇ 받침(김·남궁·봉): ㄹ 앞 비음화는 이름 첫소리가(김리 → [김니] — 0.5)
    ///   울림소리 받침(ㄴ·ㄹ·ㅁ·ㅇ) 뒤 평음은 그대로 난다(김가 [김가] — 0.75, 받침 없는 성의 평음과 같은 값).
    /// 이름 첫 초성이 ㅇ 이면 공용 함수와 같은 1.0, 격음·경음 초성은 공용 함수와 같은 0.65.
    /// 같은 날 1차 수정은 장애음 받침 + ㄴ·ㅁ(탁민·국미·복나)을 0.45 로 깎아(경음화 0.5 보다 낮게) '발음 분석'의 'ㄴ/ㅁ 시작이면 부드럽다'와 같은 화면에서 어긋났고,
    /// 작명 스킬 9(<see cref="NamingPrinciples.EvalConsonantAssimilation"/> — 받침 ㄱㄷㅂ + 초성 ㄴㅁ 비음화는 자연스러움 0.95, ㄴ+ㄹ 유음화 0.85)·
    /// /evaluate 강점 줄('성씨 받침 + 이름 초성 'ㄴ' → 부드러운 연결')과도 반대였다(2026-11-27 재검토) — 이름 소리가 그대로인 변화는 부드러운 띠로 돌렸다.
    /// 공용 함수(EvalSurnameFlow)는 받침 유무만 보고 '박강 → 박깡'(장애음 받침의 경음화)을 받침 있는 성 모두에 적용해, 김·남궁·봉·탁·편이 같은 이름에 같은 점수를 받았다
    /// (rare-surname-score-saturated) — 공용 함수는 다른 엔진도 써서 여기서만 세분한다. /evaluate 의 '성씨 연결' 문장
    /// (<see cref="ExplanationEngine"/>)도 이 표로 소리가 바뀌는지를 본다(2026-12-15 — 점수는 공용 함수 그대로).
    /// </summary>
    internal static (double Ratio, JointChange Change) JointRule(char surnameLast, char nameFirst)
    {
        var (_, _, rawFinal) = KoreanUtils.Decompose(surnameLast);
        if (string.IsNullOrEmpty(rawFinal))
            return (NamingPrinciples.EvalSurnameFlow(surnameLast.ToString(), nameFirst.ToString()), JointChange.None);

        var final_ = PhonologyJointLoader.NormalizeFinal(rawFinal);
        var (initial, _, _) = KoreanUtils.Decompose(nameFirst);
        bool obstruentFinal = final_ is "ㄱ" or "ㄷ" or "ㅂ";

        switch (initial)
        {
            case "ㅇ":
                return (1.0, final_ == "ㅇ" ? JointChange.None : JointChange.Liaison);
            case "ㄴ":
                if (obstruentFinal) return (0.85, JointChange.SurnameNasal);
                if (final_ == "ㄹ") return (0.45, JointChange.NameLiquid);
                return (0.9, JointChange.None);
            case "ㅁ":
                return obstruentFinal ? (0.85, JointChange.SurnameNasal) : (0.85, JointChange.None);
            case "ㄹ":
                if (obstruentFinal) return (0.35, JointChange.NameNasal);
                if (final_ == "ㄴ") return (0.85, JointChange.SurnameLiquid);
                if (final_ is "ㅁ" or "ㅇ") return (0.5, JointChange.NameNasal);
                return (0.85, JointChange.None);
            case "ㄱ" or "ㄷ" or "ㅂ" or "ㅅ" or "ㅈ":
                return obstruentFinal ? (0.5, JointChange.NameTense) : (0.75, JointChange.None);
            case "ㅎ":
                return obstruentFinal ? (0.5, JointChange.NameAspirate) : (0.65, JointChange.None);
            default:
                return (0.65, JointChange.None);
        }
    }

    /// <summary>카드 근거 한 줄 — 소리가 바뀌는 칸만(연음·소리 그대로는 null → 띠 문장 '매우 자연스러움'·'무난'·'다소 딱딱함')</summary>
    private static string? JointNote(char surnameLast, char nameFirst, JointChange change)
    {
        var (_, _, rawFinal) = KoreanUtils.Decompose(surnameLast);
        var final_ = PhonologyJointLoader.NormalizeFinal(rawFinal);
        var (initial, _, _) = KoreanUtils.Decompose(nameFirst);
        var example = Example(surnameLast, nameFirst, change);
        return change switch
        {
            JointChange.SurnameNasal => $"성씨 받침 '{final_}'이 '{initial}' 앞에서 콧소리로 남(비음화 — {example}) · 이름 첫소리는 그대로라 자연스러움",
            JointChange.SurnameLiquid => $"성씨 받침 'ㄴ'이 'ㄹ' 앞에서 'ㄹ'로 남(유음화 — {example}) · 이름 첫소리는 그대로라 자연스러움",
            JointChange.NameTense => $"이름 첫소리 '{initial}'이 성씨 받침 '{final_}' 뒤에서 된소리로 바뀜(경음화 — {example})",
            JointChange.NameAspirate => $"이름 첫소리 'ㅎ'이 성씨 받침 '{final_}'과 합쳐 거센소리로 바뀜(격음화 — {example})",
            JointChange.NameNasal => $"이름 첫소리 'ㄹ'이 성씨 받침 '{final_}' 뒤에서 'ㄴ'으로 바뀜(비음화 — {example})",
            JointChange.NameLiquid => $"이름 첫소리 'ㄴ'이 성씨 받침 'ㄹ' 뒤에서 'ㄹ'로 바뀜(유음화 — {example})",
            _ => null,
        };
    }

    private static string ChangeLabel(JointChange c) => c switch
    {
        JointChange.NameTense => "된소리로",
        JointChange.NameAspirate => "거센소리로",
        JointChange.NameNasal => "'ㄴ'으로",
        JointChange.NameLiquid => "'ㄹ'로",
        _ => "",
    };

    // 한글 음절 조립 — 소리 변화 예시([탕나]·[탁쑤]·[타카])를 만든다. 음절 = 0xAC00 + (초성×21 + 중성)×28 + 종성
    private const string InitialJamo = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private static readonly string[] FinalJamo =
        { "", "ㄱ", "ㄲ", "ㄳ", "ㄴ", "ㄵ", "ㄶ", "ㄷ", "ㄹ", "ㄺ", "ㄻ", "ㄼ", "ㄽ", "ㄾ", "ㄿ", "ㅀ", "ㅁ", "ㅂ", "ㅄ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
    private const int VowelA = 0; // ㅏ

    private static char ComposeSyllable(string initial, int vowelIndex, string final_)
        => (char)(0xAC00 + (InitialJamo.IndexOf(initial, StringComparison.Ordinal) * 21 + vowelIndex) * 28 + Array.IndexOf(FinalJamo, final_));

    private static (string Initial, int Vowel, string Final) SplitSyllable(char syllable)
    {
        int i = syllable - 0xAC00;
        return (InitialJamo[i / 588].ToString(), i % 588 / 28, FinalJamo[i % 28]);
    }

    /// <summary>'탁나 → [탕나]' 꼴 — 두 글자(성씨 끝 글자 + 이름 첫 글자)와 표준 발음</summary>
    private static string Example(char surnameLast, char nameFirst, JointChange change)
    {
        var (si, sv, sf) = SplitSyllable(surnameLast);
        var (ni, nv, nf) = SplitSyllable(nameFirst);
        var f7 = PhonologyJointLoader.NormalizeFinal(sf);
        string nasal = f7 switch { "ㄱ" => "ㅇ", "ㄷ" => "ㄴ", "ㅂ" => "ㅁ", _ => f7 };
        bool obstruent = f7 is "ㄱ" or "ㄷ" or "ㅂ";
        (char s, char n) = change switch
        {
            JointChange.Liaison => (ComposeSyllable(si, sv, ""), ComposeSyllable(f7, nv, nf)),
            JointChange.SurnameNasal => (ComposeSyllable(si, sv, nasal), nameFirst),
            JointChange.SurnameLiquid => (ComposeSyllable(si, sv, "ㄹ"), nameFirst),
            JointChange.NameTense => (ComposeSyllable(si, sv, f7),
                ComposeSyllable(ni switch { "ㄱ" => "ㄲ", "ㄷ" => "ㄸ", "ㅂ" => "ㅃ", "ㅅ" => "ㅆ", "ㅈ" => "ㅉ", _ => ni }, nv, nf)),
            JointChange.NameAspirate => (ComposeSyllable(si, sv, ""),
                ComposeSyllable(f7 switch { "ㄱ" => "ㅋ", "ㄷ" => "ㅌ", "ㅂ" => "ㅍ", _ => ni }, nv, nf)),
            JointChange.NameNasal => (obstruent ? ComposeSyllable(si, sv, nasal) : surnameLast, ComposeSyllable("ㄴ", nv, nf)),
            JointChange.NameLiquid => (surnameLast, ComposeSyllable("ㄹ", nv, nf)),
            _ => (surnameLast, nameFirst),
        };
        return $"{surnameLast}{nameFirst} → [{SpokenDiphthong(s)}{SpokenDiphthong(n)}]";
    }

    /// <summary>자음을 첫소리로 가진 음절의 ㅢ 는 [ㅣ]로 적는다(표준 발음법 제5항 다만 3 — 탁희 → [타키], 옛 예시는 [타킈])</summary>
    private static char SpokenDiphthong(char syllable)
    {
        const int VowelUi = 19, VowelI = 20; // ㅢ·ㅣ 중성 순번
        var (initial, vowel, final_) = SplitSyllable(syllable);
        return vowel == VowelUi && initial != "ㅇ" ? ComposeSyllable(initial, VowelI, final_) : syllable;
    }

    private static string JamoList(IEnumerable<string> jamo) => string.Join("·", jamo);

    // 자모 이름(기역·니은 … 히읗)은 모두 받침으로 끝나고 'ㄹ'(리을)만 ㄹ 받침 — 조사는 그 소리로 고른다.
    // 모음 자모 이름(아·애 … 이)은 모두 받침이 없어 '와'
    private static string JamoEuro(string lastJamo) => lastJamo == "ㄹ" ? "로" : "으로";

    /// <summary>문장의 같은 모음 예시 — 이름 첫 글자로 흔한 음절(손으로 고른 표) 가운데 그 모음인 앞 셋. 없으면 빈 문자열</summary>
    private static readonly string[] CommonFirstSyllables =
        "서 지 민 하 도 수 예 시 주 유 윤 은 연 우 이 아 채 소 태 재 정 성 승 건 다 나 가 희 혜 원 영 경 진 호 보 세 제 율 휘 위 화 환 효 요 교 규 해 한 선 현 준 의 회 외 권 양 향 근 계"
            .Split(' ');

    // 성과 같은 글자로 시작하는 이름(정 + 정X)은 생성 관문이 거르므로 예시에 넣지 않는다(2026-11-27 재검토 — 정 '(서·연·정 …)')
    private static string SameVowelExamples(char surnameLast)
        => string.Join("·", CommonFirstSyllables
            .Where(s => s[0] != surnameLast && SameVowelSound(surnameLast, s[0]))
            .Distinct(StringComparer.Ordinal)
            .Take(3));

    // ═══════════════════════════════════════════════════════════════
    // 성씨 끝 글자 ↔ 이름 첫 글자 모음 소리 — 점수(ScoreCandidateCore 2-3)와 발음 분석 문장이 함께 쓴다
    // ═══════════════════════════════════════════════════════════════

    /// <summary>같은 모음 소리일 때의 값 — 작명 스킬 10(<see cref="NamingPrinciples.EvalVowelMonotony"/>)의 같은 모음 0.45 와 같다</summary>
    private const double MonotonousVowelRatio = 0.45;

    /// <summary>
    /// 모음의 끝소리(이중 모음은 반모음 뒤에 남는 소리) 묶음 — ㅏ·ㅑ·ㅘ [a] / ㅓ·ㅕ·ㅝ [ʌ] / ㅗ·ㅛ [o] / ㅜ·ㅠ [u] / ㅡ [ɨ] / ㅣ·ㅟ·ㅢ [i] /
    /// ㅐ·ㅒ·ㅔ·ㅖ·ㅙ·ㅞ·ㅚ [e]. ㅢ 는 자음 뒤에서 [ㅣ](표준 발음법 제5항 다만 3 — 희 [히]), ㅚ 는 [ㅞ]로도 발음한다(제4항 붙임),
    /// ㅐ·ㅔ 는 표준 발음에서는 다르지만 지금 말소리에서 거의 같아 한 묶음으로 본다
    /// </summary>
    private static string VowelSound(string vowel) => vowel switch
    {
        "ㅏ" or "ㅑ" or "ㅘ" => "ㅏ",
        "ㅓ" or "ㅕ" or "ㅝ" => "ㅓ",
        "ㅗ" or "ㅛ" => "ㅗ",
        "ㅜ" or "ㅠ" => "ㅜ",
        "ㅡ" => "ㅡ",
        "ㅣ" or "ㅟ" or "ㅢ" => "ㅣ",
        "ㅐ" or "ㅒ" or "ㅔ" or "ㅖ" or "ㅙ" or "ㅞ" or "ㅚ" => "ㅔ",
        _ => vowel,
    };

    /// <summary>
    /// 성씨 끝 글자와 이름 첫 글자의 모음 소리가 같은가 — 이웃한 두 음절에 같은 모음 소리가 이어지면 단조롭다(작명 스킬 10 — NamePoolEngine 이 이름 두 글자에 쓰는 규칙을
    /// 성과 이름 경계에). 이중 모음은 끝소리로 본다(왕하 [왕하] 의 ㅏ 소리 · 용소 의 ㅗ 소리). 옛 산식은 성씨의 모음을 보지 않아, 첫소리(음령)와 받침 부류가 같은 성
    /// (반·필 — ㅂ·ㅍ 水 + 울림소리 받침, 김·금, 용·왕·옹)이 같은 10개를 받았다(2026-11-27 재검토 — 31개 성 465쌍 가운데 10개 중 8개 이상 겹침 25~33쌍).
    /// 모음 조화(양성·음성)는 보지 않는다 — data/phonology-vowel-harmony.json v3 가 감점하지 않기로 한 것은 그대로다
    /// </summary>
    private static bool SameVowelSound(char surnameLast, char nameFirst)
        => VowelSound(KoreanUtils.Decompose(surnameLast).vowel) == VowelSound(KoreanUtils.Decompose(nameFirst).vowel);

    /// <summary>'ㅏ' 또는 'ㅏ·ㅑ·ㅘ 소리' — 성씨 모음이 묶음에서 혼자가 아니면 묶음 전체를 적는다</summary>
    private static string VowelSoundLabel(string surnameVowel)
    {
        var key = VowelSound(surnameVowel);
        var members = AllVowels.Where(v => VowelSound(v) == key).ToList();
        return members.Count <= 1 ? $"'{surnameVowel}'" : $"'{string.Join("·", members)}' 소리";
    }

    private static readonly string[] AllVowels =
        { "ㅏ", "ㅑ", "ㅘ", "ㅓ", "ㅕ", "ㅝ", "ㅗ", "ㅛ", "ㅜ", "ㅠ", "ㅡ", "ㅣ", "ㅟ", "ㅢ", "ㅐ", "ㅒ", "ㅔ", "ㅖ", "ㅙ", "ㅞ", "ㅚ" };

    /// <summary>
    /// 한자 기반 이름 후보 생성 — 품질순 발음 풀(<see cref="SelectReadingPool"/>) N×N 전수 조합.
    /// 순서가 결정적이므로(풀 순서 → 첫음절 순 → 둘째음절 순) 호출부의 안정 정렬 동점 순서도 결정적이다.
    /// </summary>
    private static List<string> GenerateNameCandidates(string lastName, string gender, string tone)
    {
        // 1음절 발음 + 불용한자 배제 (생성 경로 공통 규칙 — NamePoolEngine과 동일)
        var hanjaList = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1)
            .Where(h => !HanjaData.IsForbiddenNameHanja(h.Character))
            .ToList();

        // 성별 필터링
        var filtered = hanjaList.Where(h =>
        {
            if (gender == "male" && h.GenderPref == HanjaData.GenderPreference.Female) return false;
            if (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Male) return false;
            return true;
        }).ToList();

        // 톤 필터링 (톤 일치 우선, 나머지도 포함)
        var toneMatched = filtered.Where(h =>
        {
            if (tone == "soft" && h.TonePref == HanjaData.TonePreference.Soft) return true;
            if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Strong) return true;
            if (tone == "neutral") return true;
            return h.TonePref == HanjaData.TonePreference.Neutral;
        }).ToList();

        // 의미 있는 한자 우선
        var meaningfulHanja = toneMatched
            .Where(h => !string.IsNullOrEmpty(h.Meaning))
            .ToList();
        var pool = meaningfulHanja.Count >= 20 ? meaningfulHanja : toneMatched;

        // 발음 단위 풀 — 같은 발음 한자(剛/康/强 등)가 풀을 점령하지 않게 발음당 대표 1개
        var readings = SelectReadingPool(pool, ReadingPoolSize);

        // 두음법칙 위반 음절(룡/림/량 등)은 이름 첫음절로 쓸 수 없다 (같은 한자의 두음 적용 발음이 사전에 별도 존재)
        var firstChars = readings.Where(h => !NamingPrinciples.RequiresDueum(h.Reading)).ToList();

        var candidates = new List<string>(firstChars.Count * readings.Count);
        foreach (var first in firstChars)
        {
            foreach (var second in readings)
            {
                if (first.Reading == second.Reading) continue;
                var name = first.Reading + second.Reading;

                if (KoreanUtils.HasSameConsonantRepetition(lastName + name)) continue;
                // 이름 유효성 공통 필터 (NamePoolEngine과 동일) — 유행 이름·이름다움
                if (NamingPrinciples.IsTrendyName(name)) continue;
                if (NamingPrinciples.EvalNameLikeness(first.Reading, second.Reading) < 0.5) continue;
                // 생성 경로 공용 관문(NamingPrinciples.CompletedNameRejectReason — 2026-11-27 gen-pool 이 만든 것을 그대로): 성과 같은 첫 글자(봉 + 봉X)·
                // 금칙어(이름 안·성과 이름 경계)·두음(자모 규칙)·생활어 충돌·부정 동음·생성 전용 낱말(우천·용서)·끝 '-자'·어색한 짝 음절·
                // 요청 성별과 반대로 뚜렷이 기우는 이름. 옛 코드는 금칙어(이름 안)·생활어·부정 동음만 따로 봤다
                if (NamingPrinciples.CompletedNameRejectReason(lastName, name, gender) != null) continue;

                candidates.Add(name);
            }
        }

        return candidates;
    }

    /// <summary>
    /// 발음 단위 풀 선별 — 사전 삽입 순서와 무관하게 결정적.
    /// 각 발음의 대표 한자 = 관련도(약자 −3000) 최고, 동점은 Character Ordinal
    /// (ThreeSyllableEngine.SortByQuality와 같은 규칙).
    /// 발음의 순서 = 1) 인명 빈출 한자(약자 제외) 수 ↓ → 2) 대표 관련도 ↓ → 3) 발음 Ordinal.
    /// 빈출 수를 앞세우는 이유: 대표 관련도만으로 자르면 성별·톤 선호 유무의 ±5점 잡음이
    /// 서·우·민·진(빈출 5~6자) 같은 핵심 발음을 60위 밖으로 밀어낸다(2026-09-08 실측).
    /// </summary>
    public static List<HanjaData.HanjaInfo> SelectReadingPool(IEnumerable<HanjaData.HanjaInfo> hanja, int take)
    {
        return hanja
            .Where(h => !string.IsNullOrEmpty(h.Reading))
            .GroupBy(h => h.Reading)
            .Select(g => new
            {
                Representative = g
                    .OrderByDescending(QualityScore)
                    .ThenBy(h => h.Character, StringComparer.Ordinal)
                    .First(),
                CommonCount = g.Count(h =>
                    HanjaData.IsCommonNameHanja(h.Character) && !HanjaData.IsWeakGivenNameHanja(h.Character)),
            })
            .OrderByDescending(x => x.CommonCount)
            .ThenByDescending(x => QualityScore(x.Representative))
            .ThenBy(x => x.Representative.Reading, StringComparer.Ordinal)
            .Take(take)
            .Select(x => x.Representative)
            .ToList();
    }

    /// <summary>
    /// 한자 품질 점수 — 관련도에 약자 감점 −3000 (Core_v1 가점 +2000을 지배해야 하는 계약,
    /// HanjaSelector.ComboBaseScore·NamePoolEngine.CalcPersonalizedScore와 동일 강도).
    /// </summary>
    private static int QualityScore(HanjaData.HanjaInfo h)
        => HanjaData.CalculateRelevanceScore(h) - (HanjaData.IsWeakGivenNameHanja(h.Character) ? 3000 : 0);

    /// <summary>
    /// 이름 후보에 대한 발음 조화 점수 계산 (+ 표시용 한자 옵션). 종합 점수는 매기지 않는다(FinalScore 0) —
    /// 종합 점수·배정 한자는 <see cref="AnalyzeAndRecommendAsync"/> 가 ScoringService 로 매긴다
    /// </summary>
    public RareSurnameCandidate ScoreCandidate(string lastName, string name)
    {
        var candidate = ScoreCandidateCore(lastName, name);
        AttachHanjaOptions(candidate, null, new Dictionary<string, List<HanjaData.HanjaInfo>>());
        return candidate;
    }

    /// <summary>
    /// 발음 조화 점수만 계산 — 한자 옵션은 비워 둔다 (전체 후보 채점용). 0~100, 항목마다 연속값이라 상한에 몰리지 않는다:
    ///   기본 26 + 성씨 끝소리 ↔ 이름 첫소리 연결 0~20(받침 종류별 소리 변화 — <see cref="EvalSurnameJoint"/>) + 이름 두 글자 음령오행 0~8
    ///   + 성씨 끝 글자 → 이름 첫 글자 음령오행 0~8 + 성씨 끝 글자 ↔ 이름 첫 글자 모음 0~6 + 성+이름 초성 다양성 0~10
    ///   + 리듬 0~10(성+이름 전체 6 · 이름 안 받침 리듬 4) + 이름다움(이름 자리 음절의 흔함) 0~8 + 받침 수 0~4.
    /// 1차 수정(기본 40, 성씨 쪽은 받침 유무뿐)은 받침 있는 성끼리 앞쪽 후보가 거의 같아 김·남궁이 순서만 다른 같은 10개였다 —
    /// 받침 종류와 성씨 초성의 음령오행을 더해(기본 40 → 32) 성씨마다 앞쪽이 갈리게 했다(같은 날 검토). 재검토에서 첫소리·받침 부류가 같은 성(반·필·김·금)이
    /// 여전히 같은 10개라 성씨 모음을 더했다(기본 32 → 26).
    /// 옛 산식은 항목마다 구간 점수(+15/+8/−5 등)라 조건을 다 채운 조합 수백 개가 100(받침 없는 성 99·복성 98)에 몰려,
    /// 성이 달라도 같은 이름 10개가 같은 점수·같은 순서였다(rare-surname-score-saturated, 2026-11-27 — 김·봉 2025-03-02 10개 모두 100).
    /// 음절 길이 가산(3음절 +5·4음절 +3)은 한 요청 안 후보가 모두 같은 길이라 가르지 못해 뺐다.
    /// </summary>
    private static RareSurnameCandidate ScoreCandidateCore(string lastName, string name)
    {
        var fullName = lastName + name;
        double score = 26; // 기준점
        var reasons = new List<string>();
        // 성씨 쪽 세 항목(1·2-2·2-3)은 순서 열쇠(SurnameFitScore)와 같은 값 — 더하는 차례는 옛 산식 그대로(1 → 2 → 2-2 → 2-3)
        var boundary = BoundaryTerms(lastName, name);

        // 1. 성씨 끝소리 ↔ 이름 첫소리 (0~20) — 받침이 있으면 받침 종류(7종성)마다 실제 소리 변화(비음화·유음화·경음화·격음화)를 본다
        var (flowRatio, jointNote) = (boundary.JointRatio, boundary.JointNote);
        score += flowRatio * JointPoints;
        if (jointNote != null) reasons.Add(jointNote);
        else if (flowRatio >= 0.85) reasons.Add("성씨와 이름 첫소리 연결이 매우 자연스러움");
        else if (flowRatio >= 0.65) reasons.Add("성씨와 이름 첫소리 연결 무난");
        else reasons.Add("성씨와 이름 첫소리 연결이 다소 딱딱함");

        string? first = name.Length >= 1 ? name[0].ToString() : null;
        string? second = name.Length >= 2 ? name[1].ToString() : null;

        // 2. 이름 두 글자 음령오행 (0~8) — 값은 공용 산식(EvalOhaengSynergy — 역방향 상생 0.85·역방향 상극 0.2 를 따로 매긴다) 그대로.
        // 근거 줄의 '상생'·'상극'은 다른 화면(ExplanationEngine 강점·참고 — 성 + 이름 사슬의 정방향만)과 같은 판정으로 앞 → 뒤 정방향일 때만 쓴다
        // (2026-12-08 결정 10-3 — 옛 줄은 0.85 이상·0.2 이하로 갈라 역방향도 '상생'·'상극'이라 했다. 값은 그대로라 순서는 이 항목 때문에 바뀌지 않는다)
        if (first != null && second != null)
        {
            double ohaengRatio = NamingPrinciples.EvalOhaengSynergy(first, second);
            score += ohaengRatio * 8;
            var nameRelation = KoreanUtils.GetEumryeongRelation(
                KoreanUtils.GetEumryeongFiveElement(first[0]), KoreanUtils.GetEumryeongFiveElement(second[0]));
            if (nameRelation == KoreanUtils.EumryeongRelation.Generating) reasons.Add("이름 두 글자 음령오행 상생");
            else if (nameRelation == KoreanUtils.EumryeongRelation.Overcoming) reasons.Add("이름 두 글자 음령오행 상극");
        }

        // 2-2. 성씨 끝 글자 → 이름 첫 글자 음령오행 (0~8) — 성과 이름 경계를 조화 발음오행 점수(HarmonyEngine — 성+이름 전체 사슬)·/evaluate 강점·참고 줄과
        // 같은 판정(정방향만 — <see cref="SurnameOhaengRatio"/>, 2026-12-08 결정 10-3)으로. 옛 산식은 이름 두 글자만 봐서 성씨의 초성(봉 ㅂ 水·탁 ㅌ 火·김 ㄱ 木)이 순위를 가르지 못했다
        if (boundary.SurnameOhaeng is double surnameOhaeng)
        {
            score += surnameOhaeng * SurnameOhaengPoints;
            if (boundary.SurnameRelation == KoreanUtils.EumryeongRelation.Generating) reasons.Add("성씨와 이름 첫 글자 음령오행 상생");
            else if (boundary.SurnameRelation == KoreanUtils.EumryeongRelation.Overcoming) reasons.Add("성씨와 이름 첫 글자 음령오행 상극");
        }

        // 2-3. 성씨 끝 글자 ↔ 이름 첫 글자 모음 소리 (0~6) — <see cref="SameVowelSound"/>
        if (boundary.SameVowel is bool same)
        {
            score += (same ? MonotonousVowelRatio : 1.0) * VowelPoints;
            if (same)
                reasons.Add($"성씨와 이름 첫 글자의 모음 소리가 같아 단조롭게 들림({VowelSoundLabel(KoreanUtils.Decompose(lastName[^1]).vowel)} — {lastName[^1]}{first})");
        }

        // 3. 성+이름 초성 다양성 (0~10)
        var allInitials = fullName.Select(c =>
        {
            var (init, _, _) = KoreanUtils.Decompose(c);
            return init;
        }).Where(i => !string.IsNullOrEmpty(i)).ToList();
        var uniqueRatio = allInitials.Count == 0 ? 0.5 : allInitials.Distinct().Count() / (double)allInitials.Count;
        score += uniqueRatio * 10;
        if (uniqueRatio >= 0.8) reasons.Add("초성이 다양하여 리듬감 좋음");
        else if (uniqueRatio >= 0.5) reasons.Add("초성 다양성 보통");
        else reasons.Add("초성 반복이 많아 단조로움");

        // 4. 리듬 (0~10) — 성+이름 전체(파열음 연속·같은 자음 반복 감점, KoreanUtils.EvaluateRhythm) 6 + 이름 안 받침 리듬(서현 > 민서 > 서아 > 민준) 4
        var rhythmScore = KoreanUtils.EvaluateRhythm(fullName);
        double innerRhythm = first != null && second != null ? NamingPrinciples.EvalRhythm(first, second) : 0.7;
        score += rhythmScore / 100.0 * 6 + innerRhythm * 4;
        if (rhythmScore >= 70) reasons.Add("전체 발음 리듬 우수");
        else if (rhythmScore >= 50) reasons.Add("전체 발음 리듬 보통");
        else reasons.Add("전체 발음 리듬 개선 필요");

        // 5. 이름다움 (0~8) — 이름 자리에 흔히 쓰는 음절인지(NamingPrinciples.EvalNameLikeness, 생성 단계 하한 0.5)
        if (first != null && second != null)
        {
            double likeness = NamingPrinciples.EvalNameLikeness(first, second);
            score += Math.Clamp((likeness - 0.5) / 0.5, 0, 1) * 8;
            if (likeness >= 0.9) reasons.Add("이름 자리에 흔히 쓰는 소리");
        }

        // 6. 받침 수 (0~4) — 성+이름 받침이 적을수록 또렷하게 읽힌다(3글자 엔진과 같은 기준: 1개 이하·2개·3개 이상)
        var finals = KoreanUtils.CountFinalConsonants(fullName);
        if (finals <= 1)
        {
            score += 4;
            reasons.Add("받침이 적어 또렷하게 읽힘");
        }
        else if (finals == 2)
        {
            score += 2;
        }
        else
        {
            reasons.Add("받침이 많아 소리가 무거움");
        }

        return new RareSurnameCandidate
        {
            Name = name,
            HarmonyScore = (int)Math.Clamp(Math.Round(score, MidpointRounding.AwayFromZero), 0, 100),
            HarmonyReason = string.Join("; ", reasons)
        };
    }

    /// <summary>
    /// 성씨 끝 받침 ↔ 이름 첫 초성 (0~1, 소리가 바뀌면 그 까닭 문장) — 규칙은 <see cref="JointRule"/> 한 표, 문장은 <see cref="JointNote"/>.
    /// 같은 표로 '발음 분석'(<see cref="AnalyzePhonetics"/>)을 만든다 — 카드 근거와 성씨 설명이 같은 근거를 말한다
    /// </summary>
    private static (double Ratio, string? Note) EvalSurnameJoint(string lastName, string name)
    {
        if (string.IsNullOrEmpty(lastName) || string.IsNullOrEmpty(name)
            || !IsHangulSyllable(lastName[^1]) || !IsHangulSyllable(name[0]))
            return (NamingPrinciples.EvalSurnameFlow(lastName, name), null);

        var (ratio, change) = JointRule(lastName[^1], name[0]);
        return (ratio, JointNote(lastName[^1], name[0], change));
    }

    internal static bool IsHangulSyllable(char c) => c >= 0xAC00 && c <= 0xD7A3;

    /// <summary>
    /// 이름 각 음절의 한자 옵션 — 음절마다 최대 3자(<see cref="HanjaOptionsPerSyllable"/>). 첫 칸은 종합 점수가 쓴 배정 한자(<paramref name="assigned"/> —
    /// 카드에 보이는 글자, /evaluate 자동 배정과 같다), 나머지는 <see cref="HanjaSelector.TopForDisplay"/> 순서
    /// (불용 배제 · 빈출 우선 · CJK 기본 영역 우선 · 약자 감점 · Ordinal 동점 처리). 배정이 없으면(<see cref="ScoreCandidate"/>) 표시 순서 그대로.
    /// 음절별 묶음(<see cref="RareSurnameCandidate.HanjaOptionsBySyllable"/>)과 옛 평평한 목록(HanjaOptions — 같은 글자를 같은 순서로 이어 붙임)을 함께 채운다.
    /// 옛 구현은 평평한 목록만 줘서 화면이 첫 칸(첫 음절 대표 한자) 하나만 보였고 두 음절의 글자가 한 줄에 섞였다(rare-hanja-per-syllable).
    /// </summary>
    /// <param name="topCache">음절 → 표시 순서 상위 글자 (한 요청 안에서 같은 음절을 여러 후보가 공유)</param>
    private static void AttachHanjaOptions(
        RareSurnameCandidate candidate,
        IReadOnlyList<HanjaData.HanjaInfo?>? assigned,
        Dictionary<string, List<HanjaData.HanjaInfo>> topCache)
    {
        var name = candidate.Name;
        var bySyllable = new List<RareSyllableHanja>(name.Length);
        var flat = new List<string>();
        var assignedChars = new System.Text.StringBuilder();
        bool allAssigned = assigned != null && name.Length > 0;

        for (int i = 0; i < name.Length; i++)
        {
            var syllable = name[i].ToString();
            if (!topCache.TryGetValue(syllable, out var top))
                topCache[syllable] = top = HanjaSelector.TopForDisplay(syllable, HanjaOptionsPerSyllable);

            var chosen = assigned != null && i < assigned.Count ? assigned[i] : null;
            if (chosen == null) allAssigned = false;
            else assignedChars.Append(chosen.Character);

            var options = new List<HanjaData.HanjaInfo>(HanjaOptionsPerSyllable);
            if (chosen != null) options.Add(chosen);
            options.AddRange(top.Where(h => chosen == null || h.Character != chosen.Character));
            if (options.Count > HanjaOptionsPerSyllable) options.RemoveRange(HanjaOptionsPerSyllable, options.Count - HanjaOptionsPerSyllable);

            bySyllable.Add(new RareSyllableHanja
            {
                Syllable = syllable,
                Options = options
                    .Select(h => new RareHanjaOption { Char = h.Character, Gloss = HanjaData.GlossForReading(h.Meaning, syllable) })
                    .ToList(),
            });
            flat.AddRange(options.Select(h => $"{h.Character}({h.Meaning})"));
        }

        candidate.HanjaOptionsBySyllable = bySyllable;
        candidate.HanjaOptions = flat;
        candidate.Hanja = allAssigned ? assignedChars.ToString() : null;
    }
}
