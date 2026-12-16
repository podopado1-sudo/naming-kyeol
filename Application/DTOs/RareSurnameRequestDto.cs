using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 희귀 성씨 최적화 이름 추천 요청 DTO
/// </summary>
public class RareSurnameRequestDto
{
    /// <summary>성씨 (예: "봉", "빈", "탁")</summary>
    [Required(ErrorMessage = "성씨는 필수입니다."), StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = string.Empty;

    /// <summary>생년월일 (YYYY-MM-DD, 필수) — 종합 점수의 출생 정보 조화(사주·오행)와 음절 한자 배정에 쓴다(2026-11-27 — 옛 엔진은 받기만 하고 읽지 않았다)</summary>
    [StringLength(10, ErrorMessage = "생년월일은 YYYY-MM-DD 형식이어야 합니다.")]
    public string BirthDate { get; set; } = string.Empty;

    /// <summary>출생 시각 (HH:mm, 선택) — 넣으면 /evaluate 와 같은 원국으로 종합 점수를 매긴다</summary>
    [StringLength(8, ErrorMessage = "출생 시각은 HH:mm 또는 HH:mm:ss 형식이어야 합니다.")]
    public string? BirthTime { get; set; }

    /// <summary>성별 ("male", "female", "none")</summary>
    [StringLength(10, ErrorMessage = "성별은 'male', 'female', 'none' 중 하나여야 합니다.")]
    public string Gender { get; set; } = "none";

    /// <summary>톤 ("neutral", "soft", "strong")</summary>
    [StringLength(10, ErrorMessage = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다.")]
    public string Tone { get; set; } = "neutral";

    /// <summary>추천 개수 (1~50, 기본 10)</summary>
    public int Count { get; set; } = 10;
}

/// <summary>
/// 희귀 성씨 최적화 이름 추천 응답 DTO
/// </summary>
public class RareSurnameResponseDto
{
    /// <summary>성씨</summary>
    public string LastName { get; set; } = string.Empty;

    /// <summary>희귀 성씨 여부</summary>
    public bool IsRareSurname { get; set; }

    /// <summary>희귀도 레벨 (1~4)</summary>
    public int RarityLevel { get; set; }

    /// <summary>성씨 발음 분석</summary>
    public string PhoneticAnalysis { get; set; } = string.Empty;

    /// <summary>추천 이름 후보 수</summary>
    public int TotalCount { get; set; }

    /// <summary>추천 이름 후보 목록</summary>
    public List<RareSurnameCandidateDto> Candidates { get; set; } = new();
}

/// <summary>
/// 희귀 성씨용 이름 후보 DTO
/// </summary>
public class RareSurnameCandidateDto
{
    /// <summary>전체 이름 (성+이름)</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>이름 부분</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>성씨와의 발음 조화 점수 (0~100) — 사주 조화가 아니다(<see cref="BirthHarmonyScore"/>)</summary>
    public int HarmonyScore { get; set; }

    /// <summary>발음 조화 이유</summary>
    public string HarmonyReason { get; set; } = string.Empty;

    /// <summary>
    /// 종합 점수 0~100 — /evaluate 와 같은 값(미학 0.7 + 출생 정보 조화 0.3). 후보 순서의 기준이 아니다 — 순서는 RareSurnameEngine.RankKey
    /// (종합 × 0.9 + 성씨 맞닿음 × 0.1, 2026-12-02 — 응답에 싣지 않는다)이고 1~3위는 출생 통계 30명 이상인 후보 먼저(2026-12-08)라 종합이 몇 점 낮은 후보가 앞에 올 수 있다
    /// </summary>
    public int FinalScore { get; set; }

    /// <summary>미학 점수 0~100</summary>
    public int AestheticScore { get; set; }

    /// <summary>출생 정보 조화 0~100 (사주·오행)</summary>
    public int BirthHarmonyScore { get; set; }

    /// <summary>종합 점수가 쓴 음절별 배정 한자(예: "元俊" — /evaluate 자동 배정과 같다). 배정할 한자가 없는 음절이 있으면 null</summary>
    public string? Hanja { get; set; }

    /// <summary>이름 뜻 한 줄 — <see cref="Hanja"/> 의 뜻을 이은 말. 지을 수 없으면 null(2026-12-16)</summary>
    public string? MeaningPhrase { get; set; }

    /// <summary>한자 옵션 목록 — 옛 평평한 꼴("元(으뜸 원)" 을 음절마다 최대 3개씩 이어 붙임). 호환을 위해 남긴다</summary>
    public List<string> HanjaOptions { get; set; } = new();

    /// <summary>음절별 한자 옵션(2026-11-27) — 이름 음절 순서, 음절마다 최대 3자, 첫 칸이 배정 한자(<see cref="Hanja"/> 의 그 음절)</summary>
    public List<RareSurnameSyllableHanjaDto> HanjaOptionsBySyllable { get; set; } = new();

    /// <summary>음운 노트 — 이름 안만(성씨 경계는 PhoneticAnalysis·HarmonyReason 이 말한다). 위치는 성 + 이름 기준. 점수·순서 무관(2026-12-08 결정 10-1)</summary>
    public List<PhonologyNoteDto> PhonologyNotes { get; set; } = new();
}

/// <summary>희귀 성씨 후보 한 음절의 한자 옵션</summary>
public class RareSurnameSyllableHanjaDto
{
    /// <summary>이름 음절(한글 한 글자)</summary>
    public string Syllable { get; set; } = string.Empty;

    /// <summary>그 음절의 한자 옵션 — 첫 칸이 배정 한자</summary>
    public List<RareSurnameHanjaOptionDto> Options { get; set; } = new();
}

/// <summary>한자 옵션 한 칸 — 글자와 그 음절 독음의 훈음</summary>
public class RareSurnameHanjaOptionDto
{
    /// <summary>한자 한 글자</summary>
    public string Char { get; set; } = string.Empty;

    /// <summary>훈음(예: '준걸 준') — 뜻이 없으면 빈 문자열</summary>
    public string Gloss { get; set; } = string.Empty;
}
