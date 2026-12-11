using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 순우리말 이름 추천 요청 DTO
/// </summary>
public class PureKoreanRequestDto
{
    /// <summary>성 (예: "이", "김")</summary>
    [Required(ErrorMessage = "성씨는 필수입니다."), StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = string.Empty;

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
/// 순우리말 이름 추천 응답 DTO
/// </summary>
public class PureKoreanResponseDto
{
    /// <summary>요청한 성씨</summary>
    public string LastName { get; set; } = string.Empty;

    /// <summary>추천된 순우리말 이름 목록</summary>
    public List<PureKoreanCandidateDto> Candidates { get; set; } = new();

    /// <summary>총 후보 수</summary>
    public int TotalCount { get; set; }
}

/// <summary>
/// 순우리말 이름 후보 DTO
/// </summary>
public class PureKoreanCandidateDto
{
    /// <summary>전체 이름 (성+이름)</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>이름 (순우리말 부분만)</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>뜻풀이</summary>
    public string Meaning { get; set; } = string.Empty;

    /// <summary>어원 설명</summary>
    public string Origin { get; set; } = string.Empty;

    /// <summary>성별 적합도</summary>
    public string GenderFit { get; set; } = string.Empty;

    /// <summary>톤 적합도</summary>
    public string ToneFit { get; set; } = string.Empty;

    /// <summary>성씨와의 발음 조화 점수 (0~100)</summary>
    public int PronunciationScore { get; set; }

    /// <summary>음운 노트 — 성 + 이름 전체(/smart 탭과 같은 꼴·같은 직렬화 이름 phonologyNotes). 점수·순서 무관(2026-12-08 결정 10-1)</summary>
    public List<PhonologyNoteDto> PhonologyNotes { get; set; } = new();
}
