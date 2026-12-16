using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 이름 비교 요청(/recommendations/compare, 2026-12-16) — 성씨·출생 정보·성별·톤은 모든 이름에 같게 쓴다.
/// 이름마다 /evaluate 와 같은 검사를 거친다(칸 길이 제한도 <see cref="NameEvaluateRequestDto"/> 와 같다).
/// </summary>
public class NameCompareRequestDto
{
    /// <summary>
    /// 견줄 이름 2~5개 — 넣은 차례 그대로 결과에 싣는다. 개수(null·빈 칸 포함)는 컨트롤러가 막는다(`{error}` 400 — API 표의 꼴).
    /// 여기에 [Required]·[MinLength]·[MaxLength] 를 달면 모델 검증이 먼저 막아 ASP.NET 기본 꼴(errors.Names)로 나간다(2026-12-16 검토).
    /// 널 허용 꼴인 것도 같은 까닭 — 널 불가 참조 형식이면 MVC 가 암묵적 [Required] 로 `"names": null` 을 먼저 막는다
    /// </summary>
    public List<NameCompareEntryDto>? Names { get; set; } = new();

    /// <summary>성씨 (예: "김")</summary>
    [Required(ErrorMessage = "성씨는 필수입니다.")]
    [StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = "";

    /// <summary>성씨 한자(선택) — /evaluate 의 <see cref="NameEvaluateRequestDto.LastNameHanja"/> 와 같은 꼴</summary>
    [StringLength(16, ErrorMessage = "성씨 한자는 성씨 글자 수만큼 넣어 주세요.")]
    public string? LastNameHanja { get; set; }

    /// <summary>출생일 (YYYY-MM-DD, 선택) — 없으면 미학 점수만 평가한다</summary>
    [StringLength(10, ErrorMessage = "생년월일은 YYYY-MM-DD 형식이어야 합니다.")]
    public string BirthDate { get; set; } = "";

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

/// <summary>비교할 이름 하나 — 한글 이름과 고른 한자(선택, /evaluate 의 NameHanja 와 같은 꼴)</summary>
public class NameCompareEntryDto
{
    [Required(ErrorMessage = "이름은 필수입니다.")]
    [StringLength(10, MinimumLength = 1, ErrorMessage = "이름은 1~10자여야 합니다.")]
    public string Name { get; set; } = "";

    [StringLength(64, ErrorMessage = "이름 한자는 이름 글자 수만큼 넣어 주세요.")]
    public string? NameHanja { get; set; }
}

/// <summary>이름 비교 결과 — 요청의 이름 차례 그대로</summary>
public class NameCompareResultDto
{
    public List<NameCompareItemDto> Items { get; set; } = new();
}

/// <summary>비교 결과 한 줄 — 평가는 /evaluate 와 같은 값(한자 후보 표 <see cref="NameEvaluationResultDto.HanjaCandidates"/> 만 비운다)</summary>
public class NameCompareItemDto
{
    public NameEvaluationResultDto Evaluation { get; set; } = new();

    /// <summary>같은 이름으로 출생신고된 아기 수(대법원 통계 2008~2019 합산). null = 10명 미만(통계 파일이 10명 미만을 싣지 않는다)</summary>
    public NameBirthCountDto? Births { get; set; }
}

/// <summary>출생신고 수 — 남·여·합</summary>
public class NameBirthCountDto
{
    public long Male { get; set; }
    public long Female { get; set; }
    public long Total => Male + Female;
}
