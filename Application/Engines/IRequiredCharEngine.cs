using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Engines;

/// <summary>
/// 필수 글자 포함 이름 추천 엔진 인터페이스
/// 사용자가 지정한 글자(돌림자 등)를 반드시 포함하는 이름 생성
/// </summary>
public interface IRequiredCharEngine
{
    /// <summary>
    /// 필수 글자를 포함하는 이름 후보 생성
    /// </summary>
    /// <param name="lastName">성 (예: "김")</param>
    /// <param name="requiredChar">필수 포함 글자 (예: "준")</param>
    /// <param name="position">위치: "first"(첫 글자), "last"(끝 글자), "any"(어디든)</param>
    /// <param name="birthDate">출생일</param>
    /// <param name="gender">성별: "male", "female", "none"</param>
    /// <param name="tone">톤: "neutral", "soft", "strong"</param>
    /// <param name="requiredHanja">항렬자 한자(선택) — 있으면 그 글자가 필수 음절 칩이다</param>
    /// <param name="birthTime">
    /// 출생 시각(선택 — 2026-12-09 결정 3 안 S). 카드 한자 배정의 용신에만 쓴다(/evaluate 와 같은 원국). 짝 음절 풀의 순서는 시각과 무관하다.
    /// </param>
    Task<List<RequiredCharCandidate>> GenerateCandidatesAsync(
        string lastName,
        string requiredChar,
        string position,
        DateTime birthDate,
        string gender,
        string tone,
        string? requiredHanja = null,
        TimeSpan? birthTime = null);
}

/// <summary>
/// 필수 글자 포함 이름 후보
/// </summary>
public class RequiredCharCandidate
{
    /// <summary>이름 (성 제외, 예: "준서")</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>필수 포함된 글자</summary>
    public string RequiredChar { get; set; } = string.Empty;

    /// <summary>필수 글자 위치: "first", "last"</summary>
    public string Position { get; set; } = string.Empty;

    /// <summary>
    /// 이름 순서의 한자 칩 '字(훈)' — first: 필수 글자 칩(최대 2)…, 짝 글자 칩 / last: 짝 글자 칩, 필수 글자 칩…
    /// 괄호 안은 그 글자가 맡은 음절의 훈 한 조각(<c>HanjaData.GlossForReading</c> — 2026-12-08, 옛 칩은 사전 훈 통째라 다른 독음의 훈까지 보였다).
    /// 짝 글자 칩과 필수 글자 첫 칩은 같은 이름·출생일·시각·성별의 /evaluate 배정 한자다(<c>HanjaSelector.Select</c> — 2026-12-09 결정 3 안 S).
    /// 필수 글자 둘째 칩은 그 음절의 표시 순서(OrderForDisplay)에서 비약자가 있으면 약자를, 그다음 기본 영역 글자가 있으면 확장 영역 글자를 뺀 목록에서
    /// 첫 칩과 다른 자형 이체자 묶음의 첫 글자다(항렬자를 지정하면 그 한자 하나). 필수 음절에 한자가 없으면(봄·빛) 짝 글자 칩 하나뿐이다.
    /// 한글로 두는 음절(늘·별 — 2026-12-09 결정 8-1)은 필수 음절이든 짝 음절이든 칩이 없다 — 짝이 별이면 필수 칩만(서별), 둘 다면(늘별) 빈 목록이다.
    /// </summary>
    public List<string> HanjaOptions { get; set; } = new();

    /// <summary>고정된 항렬자 한자 (요청자가 RequiredHanja를 지정한 경우)</summary>
    public string? FixedHanja { get; set; }

    /// <summary>
    /// 이름 뜻 — 이름 순서로 음절마다 그 독음의 훈 한 조각을 ' + '로 잇는다(한자가 없는 음절(봄·빛)·한글로 두는 음절(늘·별)은 '{음절}(한글)').
    /// 프런트 requiredCharMeaning 이 칩에서 짓는 뜻 줄과 같은 문자열이다(2026-12-08 — 옛 값은 '필수 훈 통째, 짝 훈 통째'라 끝 자리에서 이름 순서와 반대였다).
    /// </summary>
    public string Meaning { get; set; } = string.Empty;

    /// <summary>이름 뜻 한 줄 — 칩의 짝 글자와 필수 글자 첫 칩(같은 조건의 /evaluate 배정)의 뜻을 이은 말. 한자가 없는 음절이 있으면 null(2026-12-16)</summary>
    public string? MeaningPhrase { get; set; }

    /// <summary>
    /// 음운 노트 — 성 + 이름 전체(<c>KoreanUtils.DescribePhonology</c>, 3글자 엔진과 같은 꼴). 점수·순서와 무관한 참고 안내(2026-12-08 결정 10-1)
    /// </summary>
    public List<PhonologyNote> PhonologyNotes { get; set; } = new();
}
