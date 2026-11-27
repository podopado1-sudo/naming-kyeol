using System.ComponentModel.DataAnnotations;

namespace NameForm.Application.DTOs;

/// <summary>
/// 사용자 피드백 DTO.
/// 길이·필수(2026-11-27 BE-3 dto-length-limits) = AppDbContext 의 UserFeedback 제약(Name 20·LastName 10·FeedbackType 20·Reason 500, 필수 넷) —
/// 옛 DTO 는 제약이 없어 운영 PostgreSQL 에서 길이·NOT NULL 위반 500 이 났다(로컬 SQLite 는 길이를 보지 않아 드러나지 않았다).
/// ⚠️ 피드백 쓰기·읽기 엔드포인트는 화면이 쓰지 않아 2026-11-27 에 내렸다(api-surface-hardening) — 다시 열 때 이 DTO 를 그대로 쓴다.
/// </summary>
public class CreateUserFeedbackDto
{
    [Required(ErrorMessage = "추천 ID는 필수입니다."), StringLength(64, ErrorMessage = "추천 ID는 64자 이내여야 합니다.")]
    public string RecommendationId { get; set; } = string.Empty;

    [Required(ErrorMessage = "이름은 필수입니다."), StringLength(20, ErrorMessage = "이름은 20자 이내여야 합니다.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "성씨는 필수입니다."), StringLength(10, ErrorMessage = "성씨는 10자 이내여야 합니다.")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "피드백 유형은 필수입니다."), StringLength(20, ErrorMessage = "피드백 유형은 20자 이내여야 합니다.")]
    public string FeedbackType { get; set; } = string.Empty; // "like", "dislike", "selected", "rejected"

    [StringLength(500, ErrorMessage = "이유는 500자 이내여야 합니다.")]
    public string? Reason { get; set; }
    public int? SubjectiveAestheticScore { get; set; }
    public int? SubjectiveHarmonyScore { get; set; }
}

public class UserFeedbackResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string RecommendationId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string FeedbackType { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 피드백 목록 조회 응답 DTO
/// </summary>
public class FeedbackListResponseDto
{
    public string RecommendationId { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public List<UserFeedbackResponseDto> Feedbacks { get; set; } = new();
}

/// <summary>
/// 피드백 집계/요약 응답 DTO
/// </summary>
public class FeedbackSummaryResponseDto
{
    public string RecommendationId { get; set; } = string.Empty;
    public int TotalFeedbackCount { get; set; }
    public Dictionary<string, int> FeedbackTypeCounts { get; set; } = new();
    public double? AverageSubjectiveAestheticScore { get; set; }
    public double? AverageSubjectiveHarmonyScore { get; set; }

    /// <summary>
    /// 이름별 피드백 요약 (어떤 이름이 가장 인기 있는지)
    /// </summary>
    public List<NameFeedbackSummaryDto> NameSummaries { get; set; } = new();
}

/// <summary>
/// 개별 이름에 대한 피드백 요약
/// </summary>
public class NameFeedbackSummaryDto
{
    public string Name { get; set; } = string.Empty;
    public int LikeCount { get; set; }
    public int DislikeCount { get; set; }
    public int SelectedCount { get; set; }
    public int RejectedCount { get; set; }
    public double? AverageAestheticScore { get; set; }
    public double? AverageHarmonyScore { get; set; }
}
