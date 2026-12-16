using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Engines;

/// <summary>
/// 특이/희귀 성씨 최적화 이름 추천 엔진 인터페이스
/// 희귀 성씨의 발음 특성을 분석하고, 성씨와 조화로운 이름을 추천한다.
/// </summary>
public interface IRareSurnameEngine
{
    /// <summary>
    /// 성씨 분석 및 최적화된 이름 추천.
    /// 후보는 성씨와의 발음 조화(<see cref="RareSurnameCandidate.HarmonyScore"/>)로 먼저 넓게 고른 뒤,
    /// /evaluate 와 같은 종합 점수(ScoringService — 출생일·시각·성별·톤 반영, <see cref="RareSurnameCandidate.FinalScore"/>, 2026-11-27)를 매기고,
    /// <see cref="RareSurnameEngine.RankKey"/>(종합 × 0.9 + 성씨 맞닿음 <see cref="RareSurnameEngine.SurnameFitScore"/> × 0.1, 2026-12-02) 순으로 준다 —
    /// FinalScore 값은 /evaluate 그대로이고 순서의 기준이 아니다(종합이 몇 점 낮은 후보가 앞에 올 수 있다).
    /// 1~3위에는 출생 통계 <see cref="RareSurnameEngine.TopSlotMinBirths"/>명 이상인 후보를 그 열쇠 순으로 먼저 놓는다(2026-12-08 결정 11-6 — 거르지 않는다).
    /// </summary>
    /// <param name="lastName">성씨</param>
    /// <param name="birthDate">생년월일 — 종합 점수의 출생 정보 조화(사주·오행)와 음절 한자 배정(용신)에 쓴다</param>
    /// <param name="gender">성별 (male, female, none)</param>
    /// <param name="tone">톤 (soft, strong, neutral)</param>
    /// <param name="count">추천 개수</param>
    /// <param name="birthTime">출생 시각(선택) — /evaluate 와 같은 원국을 쓰도록 그대로 넘긴다</param>
    Task<RareSurnameAnalysis> AnalyzeAndRecommendAsync(
        string lastName,
        DateTime birthDate,
        string gender,
        string tone,
        int count,
        TimeSpan? birthTime = null);

    /// <summary>
    /// 성씨 희귀도 레벨 — 1=흔함(상위 30), 2=보통(31~50위), 3=희귀, 4=매우 희귀.
    /// /search 는 이 값으로 특이 성씨 탭을 열지 정하고, 열 때만 <see cref="AnalyzeAndRecommendAsync"/> 를 부른다(종합 채점 비용).
    /// </summary>
    int DetermineRarityLevel(string surname);
}

/// <summary>
/// 희귀 성씨 분석 결과 및 추천 이름 목록
/// </summary>
public class RareSurnameAnalysis
{
    /// <summary>성씨</summary>
    public string LastName { get; set; } = string.Empty;

    /// <summary>희귀 성씨 여부</summary>
    public bool IsRareSurname { get; set; }

    /// <summary>희귀도 레벨: 1=흔함, 2=보통, 3=희귀, 4=매우희귀</summary>
    public int RarityLevel { get; set; }

    /// <summary>성씨 발음 분석 설명</summary>
    public string PhoneticAnalysis { get; set; } = string.Empty;

    /// <summary>
    /// 추천 이름 후보 목록 — <see cref="RareSurnameEngine.RankKey"/>(종합 × 0.9 + 성씨 맞닿음 × 0.1, 2026-12-02) 내림차순이되,
    /// 1~3위에는 출생 통계 <see cref="RareSurnameEngine.TopSlotMinBirths"/>명 이상인 후보가 먼저다(2026-12-08 결정 11-6 — 1~3위 안·4위부터가 각각 내림차순).
    /// 종합 점수(<see cref="RareSurnameCandidate.FinalScore"/>) 내림차순이 아니다
    /// </summary>
    public List<RareSurnameCandidate> Candidates { get; set; } = new();
}

/// <summary>
/// 희귀 성씨용 이름 후보
/// </summary>
public class RareSurnameCandidate
{
    /// <summary>이름 (예: "서연")</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 성씨와의 발음 조화 점수 (0~100) — 성 끝소리와 이름 첫소리 연결·음령오행·초성 다양성·리듬·이름다움·받침 수.
    /// 사주 조화가 아니다(그것은 <see cref="BirthHarmonyScore"/>). 후보를 넓게 고르는 1단계 기준
    /// </summary>
    public int HarmonyScore { get; set; }

    /// <summary>발음 조화 이유 설명('; '로 이은 근거 문장)</summary>
    public string HarmonyReason { get; set; } = string.Empty;

    /// <summary>
    /// 종합 점수 0~100 — /evaluate 와 같은 ScoringService.FinalScore(미학 0.7 + 출생 정보 조화 0.3, 같은 이름·생년월일·시각·성별·톤이면 같은 값).
    /// 결과 순서의 기준이 아니다 — 순서는 <see cref="RareSurnameEngine.RankKey"/>(종합 × 0.9 + 성씨 맞닿음 × 0.1, 2026-12-02 — 11/27 에는 이 값이 순서였다).
    /// 채점 전(<see cref="RareSurnameEngine.ScoreCandidate"/> 단독 호출)에는 0
    /// </summary>
    public int FinalScore { get; set; }

    /// <summary>미학 점수 0~100 (ScoringService.AestheticScore)</summary>
    public int AestheticScore { get; set; }

    /// <summary>출생 정보 조화 0~100 (ScoringService.HarmonyScore — 사주·오행). 발음 조화(<see cref="HarmonyScore"/>)와 다르다</summary>
    public int BirthHarmonyScore { get; set; }

    /// <summary>
    /// 종합 점수가 쓴 음절별 배정 한자(예: "元俊") — /evaluate(같은 생년월일·시각·성별)의 자동 배정과 같은 글자.
    /// 한 음절이라도 배정할 한자가 없으면 null(카드는 음절별 옵션으로 그린다)
    /// </summary>
    public string? Hanja { get; set; }

    /// <summary>이름 뜻 한 줄 — <see cref="Hanja"/> 의 뜻을 이은 말. 지을 수 없으면 null(2026-12-16)</summary>
    public string? MeaningPhrase => Utils.NameMeaningPhrase.ForCard(Name, Hanja);

    /// <summary>
    /// 한자 옵션 목록(옛 평평한 꼴 — "元(으뜸 원)" 을 음절마다 최대 3개씩 음절 순서대로 이어 붙임). 호환을 위해 남긴다 —
    /// 음절 구분이 필요하면 <see cref="HanjaOptionsBySyllable"/> 를 쓴다
    /// </summary>
    public List<string> HanjaOptions { get; set; } = new();

    /// <summary>
    /// 음절별 한자 옵션(2026-11-27) — 이름 음절 순서, 음절마다 최대 3자. 첫 옵션은 <see cref="Hanja"/> 의 그 음절 글자(배정 한자)이고,
    /// 나머지는 표시 순서(HanjaSelector.TopForDisplay). 쓸 한자가 없는 음절은 빈 목록
    /// </summary>
    public List<RareSyllableHanja> HanjaOptionsBySyllable { get; set; } = new();

    /// <summary>
    /// 음운 노트 — 이름 안만(<c>KoreanUtils.DescribeNamePhonology</c> — 위치는 성 + 이름 기준). 성씨 ↔ 이름 경계는 이 엔진의 '발음 분석'·근거 줄(HarmonyReason)이
    /// 이미 말해 싣지 않는다(같은 말 두 번 금지). 점수·순서와 무관한 참고 안내(2026-12-08 결정 10-1)
    /// </summary>
    public List<PhonologyNote> PhonologyNotes { get; set; } = new();
}

/// <summary>희귀 성씨 후보 한 음절의 한자 옵션</summary>
public class RareSyllableHanja
{
    /// <summary>이름 음절(한글 한 글자)</summary>
    public string Syllable { get; set; } = string.Empty;

    /// <summary>그 음절의 한자 옵션 — 첫 칸이 배정 한자(카드에 보이는 글자)</summary>
    public List<RareHanjaOption> Options { get; set; } = new();
}

/// <summary>한자 옵션 한 칸</summary>
public class RareHanjaOption
{
    /// <summary>한자 한 글자</summary>
    public string Char { get; set; } = string.Empty;

    /// <summary>그 음절 독음의 훈음(HanjaData.GlossForReading — 예: '준걸 준'). 뜻이 없으면 빈 문자열</summary>
    public string Gloss { get; set; } = string.Empty;
}
