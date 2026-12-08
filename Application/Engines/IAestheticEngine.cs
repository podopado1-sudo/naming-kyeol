using NameForm.Application.Engines.Data;

namespace NameForm.Application.Engines;

/// <summary>
/// 미학 점수 breakdown 구조
/// </summary>
public class AestheticBreakdown
{
    public int PronunciationScore { get; set; } // /30
    public int RhythmScore { get; set; } // /25
    public int SyllableScore { get; set; } // /15
    public int NeutralityScore { get; set; } // /15
    public int MeaningScore { get; set; } // /10
    public int GenderBonus { get; set; } // ±5
    public int ToneBonus { get; set; } // ±8

    /// <summary>
    /// 복성·흔하지 않은 성씨의 리듬 보정(−10~+15 — 복성 + 외자 +10·두 글자 +5·세 글자 이상 −10, 받침 있는 복성 뒤 'ㅇ' 첫소리 +5,
    /// 상위 50 밖 한 글자 성씨 + 두 글자 이름 +5). 0 이 아니면 노트 한 줄을 함께 단다. 옛 화면은 이 값을 총점에만 더해
    /// 표의 행 합과 총점이 달랐다(남궁서윤 행 합 66 · 총점 71 — 2026-11-27 surname-bonus-hidden).
    /// </summary>
    public int SurnameBonus { get; set; }

    public int PenaltyTotal { get; set; } // 감점 합계
    public int TotalScore { get; set; }
    public List<string> Notes { get; set; } = new();

    /// <summary>
    /// 이 이름이 리듬 행에서 받을 수 있는 가장 높은 점수(이름 음절 수로 정해진다 — 2음절 18·3음절 20·외자 12, 명목 만점 25).
    /// 점수는 그대로 두고 화면 막대의 만점만 이 값으로 그린다(2026-11-27 사용자 결정 B — aesthetic-subscore-max).
    /// </summary>
    public int RhythmMax { get; set; } = 25;

    /// <summary>이 이름이 의미 행에서 받을 수 있는 가장 높은 점수(톤으로 정해진다 — 중립 9·부드러운/강한 10, 명목 만점 10). 결정 B.</summary>
    public int MeaningMax { get; set; } = 10;

    /// <summary>세대 적합도 결과 (birthYear 제공 시에만 설정)</summary>
    public GenerationFitResult? GenerationFit { get; set; }

    /// <summary>점수 행마다 '왜 이 점수인지' 문장(<see cref="NameForm.Application.Engines.Utils.ScoreExplain"/> — 2026-12-08 결과지 풀이). 점수에는 닿지 않는다</summary>
    public AestheticExplain Explain { get; set; } = new();
}

/// <summary>
/// 미학 점수 행의 풀이 문장 — 엔진이 점수를 매기며 본 값으로 쓴다(ScoreExplain). 설명할 것이 없는 행은 null
/// (톤 보너스: 중립 톤이거나 톤 소리가 하나도 없을 때 · 감점: 감점이 없을 때). 성별 보너스·성씨 리듬 보정은 노트가 이미 까닭을 말한다.
/// </summary>
public class AestheticExplain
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
/// 미학 점수 계산 엔진 (0~100)
/// 발음 리듬, 받침, 세대 중립성 등을 평가
/// </summary>
public interface IAestheticEngine
{
    Task<int> CalculateScoreAsync(string name, string tone);

    /// <summary>
    /// 전체 이름(성+이름)을 고려한 점수 계산
    /// </summary>
    Task<int> CalculateScoreAsync(string firstName, string? lastName, string tone);

    /// <summary>
    /// gender 포함 점수 계산 — breakdown 경로와 동일한 결과를 보장.
    /// </summary>
    Task<int> CalculateScoreAsync(string firstName, string? lastName, string tone, string gender);

    /// <summary>
    /// gender/tone 반영 + 세부 breakdown 포함 점수 계산
    /// </summary>
    Task<AestheticBreakdown> CalculateScoreWithBreakdownAsync(string firstName, string? lastName, string tone, string gender);

    /// <summary>
    /// gender/tone 반영 + 세부 breakdown + 세대 적합도 포함 점수 계산
    /// birthYear가 제공되면 세대 불일치 감지 로직 활성화
    /// </summary>
    Task<AestheticBreakdown> CalculateScoreWithBreakdownAsync(string firstName, string? lastName, string tone, string gender, int? birthYear);

    /// <summary>
    /// 위와 같고, 성별 보너스·노트를 화면에 보이는 한자로 판정한다(2026-10-26 결정 ③).
    /// displayedHanja 는 이름 음절과 같은 인덱스(보이는 한자가 없는 음절은 null). null 을 넘기면 HanjaSelector.DefaultAssignment(2음절 이름은 /name 1순위 조합,
    /// 그 밖은 Select 용신 없음 — 2026-10-27 O2) — 출생일 없는 /evaluate 의 배정 한자. 화면이 따로 한자를 고르는 곳(조화의 용신 배정·/name 1순위 조합)은 그 한자를 넘긴다.
    /// </summary>
    Task<AestheticBreakdown> CalculateScoreWithBreakdownAsync(string firstName, string? lastName, string tone, string gender, int? birthYear,
        IReadOnlyList<NameForm.Application.Engines.Data.HanjaData.HanjaInfo?>? displayedHanja);
}
