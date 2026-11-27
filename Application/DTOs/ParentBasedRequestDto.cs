using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 부모 기반 작명 요청 DTO.
/// 길이 제한(2026-11-27 BE-3 parent-based-unbounded-input): 옛 DTO 에는 [StringLength] 가 없어 부모 이름 칸 하나(200자 요청 하나가 약 3초)로
/// NameReversalEngine 재조합이 n² 변형 × 이름 전체 복사를 만들었다. 칸 길이는 Smart DTO 와 같은 꼴이고, 부모 이름은 프런트 칸과 같은 10자다.
/// </summary>
public class ParentBasedRequestDto
{
    /// <summary>성 (예: "김")</summary>
    [Required(ErrorMessage = "성씨는 필수입니다."), StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = string.Empty;

    /// <summary>아버지 성 (선택)</summary>
    [StringLength(2, ErrorMessage = "아버지 성씨는 2자 이내여야 합니다.")]
    public string? FatherSurname { get; set; }

    /// <summary>아버지 이름 (선택)</summary>
    [StringLength(10, ErrorMessage = "아버지 이름은 10자 이내여야 합니다.")]
    public string? FatherName { get; set; }

    /// <summary>어머니 성 (선택)</summary>
    [StringLength(2, ErrorMessage = "어머니 성씨는 2자 이내여야 합니다.")]
    public string? MotherSurname { get; set; }

    /// <summary>어머니 이름 (선택)</summary>
    [StringLength(10, ErrorMessage = "어머니 이름은 10자 이내여야 합니다.")]
    public string? MotherName { get; set; }

    /// <summary>스토리 키워드 (선택, 예: "사랑", "희망")</summary>
    [StringLength(50, ErrorMessage = "스토리 키워드는 50자 이내여야 합니다.")]
    public string? StoryKeyword { get; set; }

    /// <summary>출생일 (YYYY-MM-DD)</summary>
    [StringLength(10, ErrorMessage = "생년월일은 YYYY-MM-DD 형식이어야 합니다.")]
    public string BirthDate { get; set; } = string.Empty;

    /// <summary>출생 시각 (HH:mm, 선택)</summary>
    [StringLength(8, ErrorMessage = "출생 시각은 HH:mm 또는 HH:mm:ss 형식이어야 합니다.")]
    public string? BirthTime { get; set; }

    /// <summary>성별 ("male", "female", "none")</summary>
    [StringLength(10, ErrorMessage = "성별은 'male', 'female', 'none' 중 하나여야 합니다.")]
    public string Gender { get; set; } = "none";

    /// <summary>톤 ("neutral", "soft", "strong")</summary>
    [StringLength(10, ErrorMessage = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다.")]
    public string Tone { get; set; } = "neutral";
}
