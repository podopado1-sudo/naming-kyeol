using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 3글자 이름 추천 요청 DTO
/// </summary>
public class ThreeSyllableRequestDto
{
    /// <summary>성씨 (필수)</summary>
    [Required(ErrorMessage = "성씨는 필수입니다."), StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = string.Empty;

    /// <summary>성별: male, female, none</summary>
    [StringLength(10, ErrorMessage = "성별은 'male', 'female', 'none' 중 하나여야 합니다.")]
    public string Gender { get; set; } = "none";

    /// <summary>톤: neutral, soft, strong</summary>
    [StringLength(10, ErrorMessage = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다.")]
    public string Tone { get; set; } = "neutral";

    /// <summary>이름 유형: pure-korean, hanja, mixed</summary>
    [StringLength(20, ErrorMessage = "이름 유형은 'pure-korean', 'hanja', 'mixed' 중 하나여야 합니다.")]
    public string NameType { get; set; } = "pure-korean";

    /// <summary>생성할 후보 수 (1~50)</summary>
    public int Count { get; set; } = 20;
}
