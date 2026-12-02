using NameForm.Application.Engines;

namespace NameForm.Application.DTOs;

/// <summary>
/// 이중 이름 응답 — 요청의 <see cref="DualNameRequestDto.IncludeEmptyReason"/> 가 true 일 때만 이 꼴이다(2026-12-02).
/// 그 칸을 보내지 않는 요청(옛 화면·dump-gen·직접 호출)은 예전처럼 후보 배열(<see cref="DualNameCandidate"/>[]) 그대로 받는다.
/// 새 화면은 배열을 받으면(이 칸을 모르는 옛 서버 — 모르는 JSON 칸은 무시된다) 까닭 없이 예전 0건 문장을 그린다.
/// </summary>
public class DualNameResponseDto
{
    public List<DualNameCandidate> Candidates { get; set; } = new();

    /// <summary>영어 이름을 넣었는데 후보가 0일 때만 — 그 밖에는 null(영어 이름을 비운 기본 목록이 0개여도 null)</summary>
    public DualNameEmptyReasonDto? EmptyReason { get; set; }
}

/// <summary>후보 0의 까닭 — <see cref="DualNameEngine.ExplainEmptyResult"/></summary>
public class DualNameEmptyReasonDto
{
    /// <summary>"not-in-map"(영한 음역 지도에 없는 영어 이름) · "no-usable-transliteration"(한글 표기마다 아래 까닭)</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>한글 표기마다 후보가 되지 못한 까닭(지도 순서) — not-in-map 이면 빈 목록</summary>
    public List<DualNameTransliterationReasonDto> Transliterations { get; set; } = new();

    public static DualNameEmptyReasonDto? From(DualNameEmptyReason? reason) => reason == null ? null : new DualNameEmptyReasonDto
    {
        Code = reason.Code,
        Transliterations = reason.Transliterations.Select(t => new DualNameTransliterationReasonDto
        {
            Korean = t.Korean,
            Reason = t.Code,
            Syllables = t.Syllables.ToList(),
            Words = t.Words.ToList(),
        }).ToList(),
    };
}

/// <summary>한글 표기 하나의 까닭 — <see cref="DualNameEngine.TransliterationRejectReason"/></summary>
public class DualNameTransliterationReasonDto
{
    /// <summary>한글 표기(다니엘)</summary>
    public string Korean { get; set; } = string.Empty;

    /// <summary>"no-hanja" · "too-short" · "forbidden-word" · "not-hangul"</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>no-hanja: 이름에 쓸 수 있는 한자가 없는 음절(나온 순서 — 다니엘 → ["엘"]), 그 밖에는 빈 목록</summary>
    public List<string> Syllables { get; set; } = new();

    /// <summary>forbidden-word: 표기에 든 엔진 금칙어, 그 밖에는 빈 목록</summary>
    public List<string> Words { get; set; } = new();
}
