namespace NameForm.Application.DTOs;

/// <summary>
/// 이름 평가 통합 결과 DTO — 미학/조화/희귀도 breakdown + 한자 후보 + 설명
/// </summary>
public class NameEvaluationResultDto
{
    public string Name { get; set; } = "";
    public string LastName { get; set; } = "";
    public string FullName => $"{LastName}{Name}";

    public string Gender { get; set; } = "";
    public string Tone { get; set; } = "";

    // 점수
    public int AestheticScore { get; set; }
    public int HarmonyScore { get; set; }
    public int RarityScore { get; set; }
    public int FinalScore { get; set; }

    /// <summary>출생일 입력 여부. false면 사주 조화 미산정 — 종합=미학 점수, 조화 섹션은 안내로 대체.</summary>
    public bool BirthDateProvided { get; set; }

    // Breakdown
    public AestheticBreakdownDto Aesthetic { get; set; } = new();
    public HarmonyBreakdownDto Harmony { get; set; } = new();

    // 한자 후보
    public List<HanjaCandidateGroupDto> HanjaCandidates { get; set; } = new();

    /// <summary>
    /// 이 이름의 한자 — 성씨·음절마다 계산에 쓴 한자와 출처(고름·자동·없음), 용신·부족 오행 역할(2026-11 한자 입력).
    /// 한자를 지정하지 않은 요청에도 실린다(userHanja false). 이름이나 성씨가 한글 음절만이 아니면 null.
    /// </summary>
    public HanjaSummaryDto? HanjaSummary { get; set; }

    /// <summary>이름 뜻 한 줄(2026-12-16) — 계산에 쓴 한자들의 뜻을 이은 말. 한자가 빈 음절이 있거나 말 조각이 없는 글자가 있으면 null</summary>
    public NameMeaningDto? NameMeaning { get; set; }

    // 설명
    public string Summary { get; set; } = "";
    public List<string> Strengths { get; set; } = new();
    public List<string> Cautions { get; set; } = new();
    public string PronunciationNote { get; set; } = "";
    public string MeaningNote { get; set; } = "";
    public string ToneReason { get; set; } = "";

    // 세대 감각 (출생연도 대비 이름 유행기). unknown/미제공 시 null.
    public GenerationFitDto? GenerationFit { get; set; }

    // 메타
    public bool UsedFallbackHanja { get; set; }
}

/// <summary>이름 뜻 한 줄 — 화면은 뒤에 '이름'을 붙여 읽는다("상서롭고 윤택한 이름"). 점수와 무관하다.</summary>
public class NameMeaningDto
{
    public string Phrase { get; set; } = "";
    /// <summary>pair = 이름 사전 페이지와 같은 조합 뜻 · composed = 글자마다 써 둔 말을 이은 뜻 · korean = 순우리말 이름의 뜻(한자와 무관)</summary>
    public string Source { get; set; } = "";
}

/// <summary>
/// 세대 감각 — 출생연도와 이름 유행기의 관계. 프론트 칩/뱃지 렌더용.
/// </summary>
public class GenerationFitDto
{
    /// <summary>"timeless" | "perfect" | "mild_mismatch" | "strong_mismatch"</summary>
    public string FitLevel { get; set; } = "";

    /// <summary>"younger"(또래보다 젊은) | "older"(예스러운) | ""(방향 없음)</summary>
    public string Direction { get; set; } = "";

    /// <summary>칩용 짧은 라벨 (예: "또래보다 젊은 느낌")</summary>
    public string Headline { get; set; } = "";

    /// <summary>전체 설명 문장 (툴팁/부가 안내용)</summary>
    public string Description { get; set; } = "";

    /// <summary>유행 연대 (예: "2010년대"), 없으면 null</summary>
    public string? PeakDecade { get; set; }
}

/// <summary>
/// 미학 점수 세부 항목 DTO
/// </summary>
public class AestheticBreakdownDto
{
    public int Pronunciation { get; set; }  // /30
    public int Rhythm { get; set; }         // /25
    public int Syllable { get; set; }       // /15
    public int Neutrality { get; set; }     // /15
    public int Meaning { get; set; }        // /10
    public int GenderBonus { get; set; }
    public int ToneBonus { get; set; }

    /// <summary>
    /// 복성·흔하지 않은 성씨 리듬 보정(0 이면 보정 없음) — 화면 표의 '성씨 리듬 보정' 행. 표의 행을 모두 더하면 총점(0~100 자르기 전)이 된다
    /// (2026-11-27 surname-bonus-hidden — 옛 응답은 총점에만 더해 남궁서윤 행 합 66 · 총점 71).
    /// </summary>
    public int SurnameBonus { get; set; }

    public int Penalty { get; set; }
    public int Total { get; set; }
    public List<string> Notes { get; set; } = new();

    /// <summary>리듬 행 막대의 만점 — 이 이름 길이에서 받을 수 있는 가장 높은 리듬 점수(2음절 18·3음절 20·외자 12, 명목 25). 점수는 그대로(결정 B).</summary>
    public int RhythmMax { get; set; } = 25;

    /// <summary>의미 행 막대의 만점 — 이 톤에서 받을 수 있는 가장 높은 의미 점수(중립 9·부드러운/강한 10). 점수는 그대로(결정 B).</summary>
    public int MeaningMax { get; set; } = 10;

    /// <summary>행마다 '왜 이 점수인지' 한두 문장(2026-12-08 — `ScoreExplain`). 값이 없는 행은 null(화면은 문장 없이 막대만)</summary>
    public AestheticExplainDto Explain { get; set; } = new();
}

/// <summary>미학 표 행별 풀이 문장 — 엔진이 점수를 매기며 본 값으로 쓴다(점수와 같은 숫자 — Tests/ScoreExplain1208Tests)</summary>
public class AestheticExplainDto
{
    public string? Pronunciation { get; set; }
    public string? Rhythm { get; set; }
    public string? Syllable { get; set; }
    public string? Neutrality { get; set; }
    public string? Meaning { get; set; }
    public string? Tone { get; set; }
    public string? Penalty { get; set; }
}

/// <summary>
/// 조화 점수 세부 항목 DTO
/// </summary>
public class HarmonyBreakdownDto
{
    public int FiveElement { get; set; }          // /30 자원오행 보완 (부수 기준 자원오행 ↔ 사주 — 필드명 유지)
    public int ResourceElement { get; set; }      // /20 획수 조화 (두 글자 획수 합 구간 — 필드명은 프론트 호환으로 유지, 2026-10-22 S4·D7)
    public int YinYang { get; set; }              // /10 (음양)
    public int PronunciationElement { get; set; } // /25 (발음오행)
    public int SuriSagyeok { get; set; }          // /15 (수리사격)
    public int SurnameHarmony { get; set; }       // deprecated, 항상 0
    public int GenderBonus { get; set; }
    public int Total { get; set; }
    public bool UsedFallback { get; set; }
    public List<string> Notes { get; set; } = new();

    /// <summary>행마다 '왜 이 점수인지' 한두 문장(2026-12-08 — `ScoreExplain`)</summary>
    public HarmonyExplainDto Explain { get; set; } = new();
}

/// <summary>조화 표 행별 풀이 문장 — 필드 이름은 점수 필드와 같다(fiveElement = 자원오행 보완, resourceElement = 획수 조화)</summary>
public class HarmonyExplainDto
{
    public string? FiveElement { get; set; }
    public string? ResourceElement { get; set; }
    public string? YinYang { get; set; }
    public string? PronunciationElement { get; set; }
    public string? SuriSagyeok { get; set; }
}

/// <summary>
/// 이름 음절별 한자 후보 그룹
/// </summary>
public class HanjaCandidateGroupDto
{
    public string Syllable { get; set; } = "";
    public List<HanjaCandidateDto> Candidates { get; set; } = new();
    /// <summary>
    /// 후보가 0개인 음절의 안내 — 후보가 있으면 null. 사전 독음은 있지만 글자가 모두 불용이면 "이 음절은 이름에 쓸 만한 인명용 한자가 없어 한글로 두기를 권해요",
    /// 독음 자체가 없으면(순우리말 음절) "이 음절은 인명용 한자 독음이 아니어서 한글로만 써요" (HanjaSelector.NoHanjaNoteFor, 2026-10-26 불용 10차)
    /// </summary>
    public string? NoHanjaNote { get; set; }
}

/// <summary>
/// 한자 후보 개별 항목
/// </summary>
public class HanjaCandidateDto
{
    public string Character { get; set; } = "";
    public string Reading { get; set; } = "";
    public string Meaning { get; set; } = "";
    public string FiveElement { get; set; } = "";
    public string YinYang { get; set; } = "";
    public int StrokeCount { get; set; }
    public int? KangxiStrokes { get; set; }
    /// <summary>
    /// 옛 뜻 기반 오행 판정 등급(S=Core_v1, C=뜻 키워드, D=판정 없음) — 2026-10-22 S4 부터 FiveElement(부수 기준)와 무관하다.
    /// 지금 화면(배지)이 읽는 필드라 이름·값을 유지한다. 화면 전환(S7)은 <see cref="ResourceGrade"/> 를 쓰고 이 필드는 그 뒤 뺀다.
    /// </summary>
    public string ConfidenceGrade { get; set; } = "D";
    /// <summary>자원오행 등급 R=확정 · V=이견 있음 · X=예외 적용 · U=미상 (2026-10-22 S4 추가)</summary>
    public string ResourceGrade { get; set; } = "U";
    /// <summary>V 등급의 이유(data/hanja_resource_element.json v_reasons — V 가 아니면 빈 목록, 2026-10-22 S7).
    /// 화면이 radical_single 하나뿐인 V 를 '자료 적음', radical_unknown 하나뿐인 V 를 '추정'으로 나눈다(/hanja 와 같은 기준)</summary>
    public List<string> VReasons { get; set; } = new();
    /// <summary>자원오행 판정 근거 한 줄 (부수 근거 — 예: "手·扌(손 수) 부수 → 木". S4 전에는 뜻 기반 문장이었다)</summary>
    public string? Rationale { get; set; }
    /// <summary>
    /// 이 글자를 그 음절 칸의 한자로 골랐을 때의 글자 사실(2026-11 한자 입력) — <see cref="HanjaSummaryDto"/>·음절 후보 파일과 같은 꼴·같은 값이다
    /// (훈은 그 음절로 읽는 한 조각). 화면이 후보 표에서 고른 글자를 응답을 기다리는 동안 그대로 그리는 데 쓴다. 덧붙인 필드라 예전 소비자는 영향이 없다
    /// </summary>
    public HanjaFactDto? Fact { get; set; }
}

/// <summary>
/// 이름 평가 요청 DTO
/// </summary>
public class NameEvaluateRequestDto
{
    /// <summary>이름 (예: "서윤")</summary>
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "이름은 필수입니다.")]
    [System.ComponentModel.DataAnnotations.StringLength(10, MinimumLength = 1, ErrorMessage = "이름은 1~10자여야 합니다.")]
    public string Name { get; set; } = "";

    /// <summary>성씨 (예: "김")</summary>
    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "성씨는 필수입니다.")]
    [System.ComponentModel.DataAnnotations.StringLength(2, MinimumLength = 1, ErrorMessage = "성씨는 1~2자여야 합니다.")]
    public string LastName { get; set; } = "";

    /// <summary>출생일 (YYYY-MM-DD)</summary>
    [System.ComponentModel.DataAnnotations.StringLength(10, ErrorMessage = "생년월일은 YYYY-MM-DD 형식이어야 합니다.")]
    public string BirthDate { get; set; } = "";

    /// <summary>출생 시각 (HH:mm, 선택). 사주 시주(時柱) 계산에 사용.</summary>
    [System.ComponentModel.DataAnnotations.StringLength(8, ErrorMessage = "출생 시각은 HH:mm 또는 HH:mm:ss 형식이어야 합니다.")]
    public string? BirthTime { get; set; }

    /// <summary>성별 ("male", "female", "none")</summary>
    [System.ComponentModel.DataAnnotations.StringLength(10, ErrorMessage = "성별은 'male', 'female', 'none' 중 하나여야 합니다.")]
    public string Gender { get; set; } = "none";

    /// <summary>톤 ("neutral", "soft", "strong")</summary>
    [System.ComponentModel.DataAnnotations.StringLength(10, ErrorMessage = "톤은 'neutral', 'soft', 'strong' 중 하나여야 합니다.")]
    public string Tone { get; set; } = "neutral";

    /// <summary>
    /// 이름 한자(선택, 2026-11) — 정리 뒤 글자 수 = 이름 글자 수. 자리마다 한자 한 글자 / <c>*</c> 자동 / <c>-</c> 한자 없이 한글로.
    /// 생략·빈 문자열·전부 <c>*</c> 는 지정 없음(예전과 같은 계산). 길이 제한은 정리 전 문자열(이체 선택자·서로게이트 쌍 포함)을 재므로 넉넉히 둔다.
    /// </summary>
    [System.ComponentModel.DataAnnotations.StringLength(64, ErrorMessage = "이름 한자는 이름 글자 수만큼 넣어 주세요.")]
    public string? NameHanja { get; set; }

    /// <summary>
    /// 성씨 한자(선택, 2026-11) — 정리 뒤 글자 수 = 성씨 글자 수. 자리마다 한자 / <c>*</c>(기본으로 두는 한자). <c>-</c> 는 받지 않는다.
    /// 생략·빈 문자열·전부 <c>*</c>·대표 한자와 같은 글자는 지정 없음.
    /// </summary>
    [System.ComponentModel.DataAnnotations.StringLength(16, ErrorMessage = "성씨 한자는 성씨 글자 수만큼 넣어 주세요.")]
    public string? LastNameHanja { get; set; }
}
