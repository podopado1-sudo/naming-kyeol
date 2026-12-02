using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 영어+한자 이중 이름 요청 DTO
/// </summary>
public class DualNameRequestDto
{
    /// <summary>성 (예: "김")</summary>
    [Required(ErrorMessage = "성씨는 필수입니다."), StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = string.Empty;

    /// <summary>선호 영어 이름 (선택, 예: "Philip")</summary>
    [StringLength(30, ErrorMessage = "영어 이름은 30자 이내의 영문으로 입력해 주세요.")]
    public string? PreferredEnglishName { get; set; }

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

    /// <summary>
    /// true 면 응답이 후보 배열이 아니라 <see cref="DualNameResponseDto"/>(candidates + 0개일 때의 까닭 emptyReason) — 2026-12-02, /dual-name 화면이 켠다.
    /// 기본 false 는 옛 꼴(배열) 그대로라 이 칸을 모르는 호출(옛 화면·dump-gen)은 바뀌지 않는다
    /// </summary>
    public bool IncludeEmptyReason { get; set; }
}
