using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using static NameForm.Application.Engines.Data.HanjaData;

namespace NameForm.Application.Engines;

/// <summary>
/// 이름 리포트 설명 생성 엔진.
///
/// AI 대화형 작명의 "서사적 설명"과 반대로, 측정 가능한 수치와 근거만 제시한다.
/// 모든 출력은 [점수/지표] — [근거] 형식을 따른다.
/// </summary>
public class ExplanationEngine : IExplanationEngine
{
    // ═══════════════════════════════════════════════════════════════
    // 공개 메서드 (인터페이스 호환)
    // ═══════════════════════════════════════════════════════════════

    public async Task<List<string>> GenerateReasonsAsync(
        string name, int aestheticScore, int harmonyScore,
        IReadOnlyList<HanjaInfo?>? selectedHanja = null,
        string? lastName = null)
    {
        var reasons = new List<string>();

        // harmonyScore는 이 종합 줄에만 쓰인다 — 조화 미산정 경로는 AlignOverallReason으로 이 줄을 다시 쓴다.
        reasons.Add(OverallReason(BlendOverall(aestheticScore, harmonyScore), aestheticScore, harmonyScore));

        // 발음 줄의 숫자는 미학의 발음 항목(/30) — 옛 줄은 미학 총점을 '발음 N점'으로 적어 미학 표의 '발음 27/30' 옆에 '발음 66점'이 떴다(2026-11-27).
        var pronEvidence = BuildPronunciationEvidence(name, null);
        if (!string.IsNullOrEmpty(pronEvidence))
            reasons.Add($"발음 {PronunciationPoints(name)}/30 — {pronEvidence}");

        // 음령오행 (상생/상극/동일) — 조화 발음오행 점수와 같은 판정·같은 범위(성씨를 받으면 성씨 끝 글자 + 이름)
        var ohaeng = AnalyzeOhaeng(name, lastName);
        if ((ohaeng.Strength ?? ohaeng.Caution) is { } ohaengLine)
            reasons.Add(ohaengLine);

        // 한자 뜻 — 점수(Harmony)가 실제로 배정한 한자로 표시(일관). 없으면 정제 폴백.
        // 폴백 글자는 음절별 1순위 후보일 뿐 이 이름의 한자가 아니다 — 하나라도 섞이면 '한자 예'로 적어
        // 단정하지 않는다(옛 /analysis·쌍둥이는 배정 한자를 넘기지 않아 '하늘 → 荷+乻'이 '한자 뜻'으로 나갔다 — 2026-10-26 결정 ③부터
        // 쌍둥이와 출생일 있는 /analysis 는 점수가 쓴 배정 한자를 넘긴다. 출생일 없는 /analysis 만 '한자 예').
        var resolved = ResolveMeaningHanja(name, selectedHanja);
        var meaning = FormatMeaningEvidence(resolved.Reps);
        if (!string.IsNullOrEmpty(meaning))
            reasons.Add(resolved.UsedFallback ? $"한자 예 — {meaning}" : $"한자 뜻 — {meaning}");

        return await Task.FromResult(reasons.Take(5).ToList());
    }

    public async Task<ExplanationResult> GenerateDetailedReasonsAsync(
        string name, string? lastName,
        int aestheticScore, int harmonyScore, int rarityScore,
        string gender, string tone)
        => await GenerateDetailedReasonsAsync(name, lastName, aestheticScore, harmonyScore, rarityScore, gender, tone, null);

    public async Task<ExplanationResult> GenerateDetailedReasonsAsync(
        string name, string? lastName,
        int aestheticScore, int harmonyScore, int rarityScore,
        string gender, string tone,
        GenerationFitResult? generationFit,
        IReadOnlyList<HanjaInfo?>? selectedHanja = null,
        bool hanjaFallback = true)
    {
        int overall = BlendOverall(aestheticScore, harmonyScore);
        var toneLabel = NormalizeTone(tone);

        var result = new ExplanationResult
        {
            Summary = BuildSummary(overall, aestheticScore, harmonyScore, toneLabel),
            // 강점의 한자 뜻도 MeaningNote와 같은 배정 한자로 — 한 화면에서 書+蓮 / 瑞+硏처럼 갈리던 것(EV-3).
            Strengths = BuildStrengths(name, lastName, aestheticScore, harmonyScore, rarityScore, generationFit, selectedHanja, overall, hanjaFallback),
            Cautions = BuildCautions(name, lastName, aestheticScore, rarityScore, generationFit),
            PronunciationNote = BuildPronunciationNote(name, lastName),
            // 한자 뜻 — 점수(Harmony)가 실제 배정한 한자로 표시(추천 카드와 일관). 없으면 정제 폴백.
            MeaningNote = BuildMeaningEvidence(name, selectedHanja, hanjaFallback),
            ToneReason = BuildToneReason(name, toneLabel)
        };

        // 표시할 한자가 한 글자도 없을 때 — 사전 독음은 있는데 글자가 모두 불용(괵·몰·훙 등 — 2026-10-26 불용 10차)이면 '순우리말'이 아니다
        if (string.IsNullOrEmpty(result.MeaningNote))
            result.MeaningNote = name.Any(c => HanjaData.FindByReading(c.ToString()).Any())
                ? NoUsableHanjaMeaningNote
                : "한자 매칭 없음 — 순우리말 또는 미등록 발음";

        return await Task.FromResult(result);
    }

    // ═══════════════════════════════════════════════════════════════
    // Summary — 점수 한 줄 진단
    // ═══════════════════════════════════════════════════════════════

    /// <summary>의미 메모 — 이름의 어느 음절에도 쓸 만한 한자가 없고, 그중 사전 독음이 있는 음절이 있을 때(글자가 모두 불용)</summary>
    public const string NoUsableHanjaMeaningNote = "이름에 쓸 만한 인명용 한자 없음 — 한글로 두기를 권해요";

    /// <summary>의미 메모 — 사용자가 한자를 정한 요청(2026-11 한자 입력)에서 적을 뜻이 없고, 고른 한자 없이 '한자 없이 한글로' 비운 칸이 있을 때.</summary>
    public const string UserNoHanjaMeaningNote = "한자 없이 한글 이름으로 두었어요";

    /// <summary>의미 메모 — 사용자가 한자를 골랐지만 계산에 쓴 글자 어느 것에도 사전 뜻 풀이가 없을 때.</summary>
    public const string UserNoGlossMeaningNote = "고른 한자에 사전 뜻 풀이가 없어 뜻을 적지 못했어요";

    /// <summary>'기본기 갖춤' 강점 줄의 꼬리 — <see cref="AlignOverall"/>가 이 줄의 종합 점수를 다시 쓴다.</summary>
    private const string BasicsTail = "점 — 기본기 갖춤";

    /// <summary>
    /// 미학·조화 가중 종합 — ScoringService.EvaluateAsync(출생일 있음)와 같은 식(Math.Round, 0~100).
    /// 버림((int) 캐스트)을 섞으면 FinalScore 75인데 강점은 '종합 74점'이 됐다.
    /// </summary>
    private static int BlendOverall(int aesthetic, int harmony)
        => Math.Clamp((int)Math.Round(aesthetic * 0.7 + harmony * 0.3), 0, 100);

    private static string BuildSummary(int overall, int aesthetic, int harmony, string tone, bool harmonyProvided = true)
    {
        var toneNote = tone switch
        {
            "soft"   => " · 부드러운 톤",
            "strong" => " · 강한 톤",
            _        => ""
        };
        // 출생일이 없으면 조화는 0점이 아니라 '산정하지 않음' — "조화 0"은 낮은 점수로 읽힌다.
        return harmonyProvided
            ? $"종합 {overall}점 — 미학 {aesthetic} · 조화 {harmony}{toneNote}"
            : $"종합 {overall}점 — 미학 {aesthetic} (조화 미산정){toneNote}";
    }

    /// <summary>추천 이유 첫 줄 — 조화를 산정하지 않았으면(null) 수치 대신 '(조화 미산정)'.</summary>
    public static string OverallReason(int finalScore, int aestheticScore, int? harmonyScore)
        => harmonyScore is int harmony
            ? $"종합 {finalScore}점 — 미학 {aestheticScore} · 조화 {harmony}"
            : $"종합 {finalScore}점 — 미학 {aestheticScore} (조화 미산정)";

    /// <summary>
    /// <see cref="GenerateReasonsAsync"/> 결과의 종합 줄을 FinalScore로 맞춘다 — /name-analysis용(AlignOverall과 같은 후처리).
    /// 분석 경로는 출생일이 없으면 조화를 산정하지 않는데, 전엔 호출부가 50으로 메워 히어로 '종합 75'(=미학) 옆에
    /// '종합 68점 — 미학 75 · 조화 50'이 떴다(2026-10 BT-4). 점수는 바꾸지 않는다(표시만).
    /// </summary>
    public static void AlignOverallReason(List<string> reasons, int finalScore, int aestheticScore, int? harmonyScore)
    {
        if (reasons.Count > 0 && reasons[0].StartsWith("종합 "))
            reasons[0] = OverallReason(finalScore, aestheticScore, harmonyScore);
    }

    /// <summary>
    /// 종합 점수 줄(Summary·'기본기 갖춤' 강점)을 ScoringService의 FinalScore로 맞춘다 — /evaluate 전용.
    /// 위 생성 경로는 출생일 유무를 몰라 미학·조화를 늘 0.7/0.3으로 섞는데, 출생일이 없으면 FinalScore는
    /// 미학 100%다. 그대로 두면 "종합 48점 — 미학 68 · 조화 0" 알약과 "종합 68" 타일이 한 화면에 함께 떴다.
    /// 출생일이 없으면 조화를 '미산정'으로 적는다. 점수 자체는 바꾸지 않는다(표시만).
    /// </summary>
    public static void AlignOverall(
        ExplanationResult result, int finalScore, int aestheticScore, int harmonyScore,
        bool harmonyProvided, string tone)
    {
        result.Summary = BuildSummary(finalScore, aestheticScore, harmonyScore, NormalizeTone(tone), harmonyProvided);
        for (int i = 0; i < result.Strengths.Count; i++)
        {
            if (result.Strengths[i].StartsWith("종합 ") && result.Strengths[i].EndsWith(BasicsTail))
                result.Strengths[i] = $"종합 {finalScore}{BasicsTail}";
        }
    }

    // ═══════════════════════════════════════════════════════════════
    // Strengths — 측정 가능한 근거만
    // ═══════════════════════════════════════════════════════════════

    private static List<string> BuildStrengths(
        string name, string? lastName,
        int aestheticScore, int harmonyScore, int rarityScore,
        GenerationFitResult? generationFit,
        IReadOnlyList<HanjaInfo?>? selectedHanja, int overall, bool hanjaFallback = true)
    {
        var strengths = new List<string>();

        // 발음 — 미학의 발음 항목(/30)이 높을 때(27 이상 = 2음절 받침 1개 이하). 옛 줄은 미학 총점 80 이상을 '발음 N점'으로 적었고,
        // 근거에 '성씨 연결 딱딱' 같은 약점 조각까지 섞였다(2026-11-27 — 강점 줄에는 긍정 조각만).
        int pronPoints = PronunciationPoints(name);
        if (pronPoints >= StrongPronunciationPoints)
        {
            var pronEvidence = BuildPronunciationEvidence(name, lastName, positiveOnly: true);
            strengths.Add(!string.IsNullOrEmpty(pronEvidence)
                ? $"발음 {pronPoints}/30 — {pronEvidence}"
                : $"발음 {pronPoints}/30");
        }

        // 음령오행 — 조화 발음오행 점수와 같은 판정(정방향 상생만 강점, 같은 초성 반복이 아닌 '동일'만 안정)
        var ohaeng = AnalyzeOhaeng(name, lastName);
        if (ohaeng.Strength != null)
            strengths.Add(ohaeng.Strength);

        // 성씨 연결 — 받침이 이름 첫 글자로 넘어갈 때만 '연음'이라고 부른다(옛 줄은 이민준·정예은에도 '성씨 연음')
        if (!string.IsNullOrEmpty(lastName) && name.Length > 0)
        {
            var (link, liaison) = JudgeSurnameLink(lastName, name);
            if (link == SurnameLink.Natural)
            {
                // 점수 없이 근거만 — 옛 'N/25'(EvalSurnameFlow × 25)는 화면 어느 표에도 없는 척도라 같은 화면 조화 표의 '발음오행 /25'와
                // 어긋나 보였다(2026-11-27 런타임 검증 — 김은우 '성씨 연음 25/25' 옆에 발음오행 10/25). 발음 줄을 'p/30'으로 맞춘 것과 같은 원칙
                var (init, _, _) = KoreanUtils.Decompose(name[0]);
                var (_, _, lastFinal) = KoreanUtils.Decompose(lastName[^1]);
                var detail = string.IsNullOrEmpty(lastFinal)
                    ? "성씨 받침 없음 → 자연 연결"
                    : $"성씨 받침 + 이름 초성 '{init}' → 부드러운 연결";
                strengths.Add($"{(liaison ? "성씨 연음" : "성씨 연결")} — {detail}");
            }
        }

        // 한자 의미 (자연/덕목 등) — MeaningNote와 같은 배정 한자 (없으면 같은 정제 폴백).
        // '강점'으로 올리는 건 모든 음절 한자가 인명 빈출(CommonNameHanja)이고 약한 글자(weak)가 아닐 때만 —
        // 배정이 菻(쑥 림)·雌(암컷 자)처럼 이름 뜻으로 약한 글자를 고르면 그 줄은 MeaningNote에만 남긴다(BT-6).
        // 긍정 조건이라 weak 세트에 아직 없는 글자(雌)도 막는다. 점수·MeaningNote는 그대로(표시만).
        // 쓸 수 없는 글자(불용)도 강점에 올리지 않는다 — 자동 배정은 늘 쓸 수 있는 글자라 결과가 같고, 사용자가 고른 불용 글자가
        // 빈출 셋에 들어 있더라도 막는 방어선이다(2026-11 한자 입력. 지금 데이터는 빈출 셋 ∩ 불용 셋 = 0).
        var resolved = ResolveMeaningHanja(name, selectedHanja, hanjaFallback);
        var meaning = FormatMeaningEvidence(resolved.Reps);
        bool strongMeaning = resolved.Reps.Count == name.Length
            && resolved.Reps.All(r => HanjaData.IsCommonNameHanja(r.Hanja.Character) && !HanjaData.IsWeakGivenNameHanja(r.Hanja.Character)
                && HanjaSelector.IsUsableNameHanja(r.Hanja));
        if (strongMeaning && meaning.Contains("+"))
            strengths.Add(meaning);

        // 세대 중립
        if (generationFit?.FitLevel == "timeless")
            strengths.Add("세대 중립 — 모든 연대에서 자연스러움");

        // 희귀도 — 화면 타일과 같은 낱말 '유니크'(옛 '독창성')
        if (rarityScore >= 70)
            strengths.Add($"유니크 {rarityScore}점 — 흔치 않은 조합");
        else if (rarityScore >= 50)
            strengths.Add($"유니크 {rarityScore}점 — 적정 희소성");

        // 리듬 — 미학의 리듬 항목이 그 음절 수의 최고점일 때만. 옛 줄 '리듬 — 받침 패턴 무+유 (최적)'은 받침 유무 쌍(NamingPrinciples.EvalRhythm 기준)만 보고
        // 붙어, 채점(KoreanUtils.EvaluateRhythm — 같은 초성 반복·파열음 연속 감점, 받침 없는 음절 뒤 ㅇ 아닌 초성 가점)이 13/25 인 이름에도 '(최적)'이 떴다(2026-11-27).
        if (name.Length >= 2 && KoreanUtils.EvaluateRhythm(name) >= MaxRhythmRaw(name.Length))
            strengths.Add($"리듬 {RhythmPoints(name)}점 — {name.Length}음절 최고점(받침 없이 다음 자음으로 이어지고 같은 자음 반복·파열음 연속 없음)");

        // 최소 2개 보장 (점수만 표시)
        if (strengths.Count < 2)
        {
            if (harmonyScore >= 70 && !strengths.Any(s => s.Contains("조화")))
                strengths.Add($"조화 {harmonyScore}점 — 사주·오행 균형");
            if (strengths.Count < 2)
                strengths.Add($"종합 {overall}{BasicsTail}");
        }

        return strengths.Take(4).ToList();
    }

    // ═══════════════════════════════════════════════════════════════
    // Cautions — 데이터 기반 경고
    // ═══════════════════════════════════════════════════════════════

    private static List<string> BuildCautions(
        string name, string? lastName, int aestheticScore, int rarityScore,
        GenerationFitResult? generationFit)
    {
        var cautions = new List<string>();

        // 성씨+이름 부정 연상
        if (!string.IsNullOrEmpty(lastName))
        {
            var fullName = lastName + name;
            var negPatterns = MorphemeAnalyzer.DetectNegativePatterns(fullName);
            foreach (var pattern in negPatterns)
            {
                if (pattern.StartsWith("성명조합_부정연상:", StringComparison.Ordinal))
                {
                    var word = pattern.Replace("성명조합_부정연상:", "");
                    cautions.Add($"부정 연상 — 성씨+이름 → '{word}'");
                }
            }
        }

        // 부정 연상 — 미학 표 '부정 연상 감점' 노트와 같은 판정(AestheticEngine.EvaluateNegativePatterns)이 센 항목 모두.
        // 옛 참고할 점은 위의 성+이름 낱말만 봐서 김망호('망' 음절)·김고독('고독') 같은 이름 안 연상이 미학 표에만 있었다(2026-12-01).
        // 성과 이름 경계에 걸친 항목은 위 줄(성+이름 낱말 표 — 박하다·이상한)이 같은 자리를 말한 것만 뺀다. 그 표 밖의 경계 낱말
        // (부정 용언·구 — 허 + 해진 '허해진'·추 + 해진 '추해진')은 위 줄이 말하지 않아 옛 '경계는 위 줄이 말한다'에서 빠졌다(2026-12-01 반박 검토).
        int surnameLength = lastName?.Length ?? 0;
        var surnameWordSpans = string.IsNullOrEmpty(lastName)
            ? new List<(int Start, int End)>()
            : MorphemeAnalyzer.FindNegativeMorphemes(lastName, name)
                .Where(h => h.Kind == MorphemeAnalyzer.HitKind.SurnameName)
                .Select(h => (h.Start, End: h.Start + h.Length))
                .ToList();
        foreach (var hit in AestheticEngine.EvaluateNegativePatterns(lastName, name).Counted)
        {
            if (hit.Start < surnameLength
                && surnameWordSpans.Any(span => hit.Start < span.End && span.Start < hit.Start + hit.Length))
                continue;
            cautions.Add(hit.Note.Replace("부정 연상 감점 — ", "부정 연상 — ", StringComparison.Ordinal));
        }

        // 막지 않는 성 경계 — 큰 성 × 흔한 첫 음절이라 생성은 거르지 않는 쌍(SurnameBoundaryData.SurnameBoundaryCautions — 허 + 영X '허영'·강 + 도X '강도'·유 + 서X '유서')은
        // 카드·평가에 한 줄로만 알린다(2026-12-01 결정표 meaning.cautions — 합친 뒤 런타임 검증에서 빠진 것을 찾음). 위 줄들이 같은 낱말을 이미 말했으면 넣지 않는다
        if (SurnameBoundaryData.BoundaryCautionFor(lastName, name) is { } boundary
            && !cautions.Any(c => c.Contains($"'{boundary.Reading}'", StringComparison.Ordinal)))
            cautions.Add($"성 경계 — 성씨와 이어 읽으면 '{boundary.Reading}'{KoreanUtils.EuroRo(boundary.Reading)} 들릴 수 있음");

        // 생활어 충돌 — 미학 표 '생활어와 충돌' 감점과 같은 판정·같은 낱말(김사과)
        if (AestheticEngine.CommonWordCollisionOf(name) is { } commonWord)
            cautions.Add(commonWord == name
                ? $"생활어 충돌 — 이름이 낱말 '{commonWord}'{KoreanUtils.GwaWa(commonWord)} 같음"
                : $"생활어 충돌 — 이름 속 낱말 '{commonWord}'");

        // 세대 감각 (출생 세대와 또래 감각 차이)
        if (generationFit?.FitLevel == "strong_mismatch")
            cautions.Add($"세대 감각 — {generationFit.Description}");
        else if (generationFit?.FitLevel == "mild_mismatch")
            cautions.Add($"세대 감각 — {generationFit.Description}");

        // 흔한 이름 — 연대를 적지 않는다. 유니크 10점(RarityScoringEngine.VeryCommonNames)에는 민수·지훈·준호처럼 1980~2000년대 이름이 섞여 있어
        // 옛 '2020년대 인기 이름'이 같은 상자의 세대 문장('1980년대에 많이 쓰인 이름…')과 모순됐다(2026-11-27). 낱말은 화면 타일과 같은 '유니크'.
        if (rarityScore < 20)
            cautions.Add($"유니크 {rarityScore}점 — 아주 흔한 이름");
        else if (rarityScore < 30)
            cautions.Add($"유니크 {rarityScore}점 — 사용 빈도 높음");

        // 미학 낮음 — 숫자는 미학 총점이라 '미학'으로 적는다. 옛 줄 '발음 N점 — 조합 어색 가능'은 감점(부정 연상·유행 등)으로 내려간 총점을
        // 발음 탓으로 적어 발음 30/30 인 이름에도 떴다(2026-11-27).
        if (aestheticScore < 60)
            cautions.Add($"미학 {aestheticScore}점 — 낮은 구간, 항목별 점수와 감점은 미학 표 참고");

        // 발음 약함 — 미학의 발음 항목(/30)이 낮을 때(받침이 많은 3음절 이상 이름)
        int pronPoints = PronunciationPoints(name);
        if (pronPoints < WeakPronunciationPoints)
            cautions.Add($"발음 {pronPoints}/30 — 받침 {KoreanUtils.CountFinalConsonants(name)}개, 소리 내어 불러 보기 권장");

        // 음령오행 상극 — 조화 발음오행 점수가 상극(20)으로 치는 정방향 쌍만
        var ohaeng = AnalyzeOhaeng(name, lastName);
        if (ohaeng.Caution != null)
            cautions.Add(ohaeng.Caution);

        // 된소리
        var doubledInitials = new HashSet<string> { "ㄲ", "ㄸ", "ㅃ", "ㅆ", "ㅉ" };
        int doubledCount = name.Count(c =>
        {
            var (init, _, _) = KoreanUtils.Decompose(c);
            return doubledInitials.Contains(init);
        });
        if (doubledCount > 0)
            cautions.Add($"된소리 {doubledCount}개 — 부드러운 인상과 거리");

        // 강한 파열음 연속
        if (KoreanUtils.HasConsecutiveStrongPlosives(name))
            cautions.Add("파열음 연속 — 발음 거침");

        // 동일 자음 반복
        if (KoreanUtils.HasSameConsonantRepetition(name))
            cautions.Add("동일 자음 반복 — 발음 단조");

        // 4음절 이상
        if (name.Length >= 4)
            cautions.Add($"음절 {name.Length}개 — 줄여 부를 가능성");

        return cautions.Take(2).ToList();
    }

    // ═══════════════════════════════════════════════════════════════
    // PronunciationNote — 발음 측정 지표
    // ═══════════════════════════════════════════════════════════════

    /// <summary>발음 메모 — 숫자는 미학 표의 발음 행과 같은 값(/30). 옛 메모는 미학 총점을 '발음 N점'으로 적었다(2026-11-27).</summary>
    private static string BuildPronunciationNote(string name, string? lastName)
    {
        var evidence = BuildPronunciationEvidence(name, lastName);
        int points = PronunciationPoints(name);
        return string.IsNullOrEmpty(evidence)
            ? $"발음 {points}/30"
            : $"발음 {points}/30 — {evidence}";
    }

    /// <summary>강점 줄에 올리는 발음 항목 하한 — 2음절 받침 1개 이하(27), 외자는 늘, 3음절은 받침 없음(28)일 때.</summary>
    private const int StrongPronunciationPoints = 27;

    /// <summary>참고할 점에 올리는 발음 항목 상한(미만) — 받침이 많은 3음절 이상 이름(2음절은 받침 둘이어도 24라 닿지 않는다).</summary>
    private const int WeakPronunciationPoints = 24;

    /// <summary>
    /// 미학의 발음 항목(30점 만점) — AestheticEngine 의 PronunciationScore 와 같은 식(받침 하나당 −10, 2음절에서 한 음절 멀어질 때마다 −5, × 0.3 버림).
    /// 설명 엔진은 미학 breakdown 을 받지 않으므로 같은 공용 함수로 다시 센다 — ExplanationEngineTests 가 두 값이 같은지 격자로 대조한다.
    /// </summary>
    public static int PronunciationPoints(string name) => (int)(KoreanUtils.EvaluatePronunciationDifficulty(name) * 0.3);

    /// <summary>미학의 리듬 항목(25점 만점) — AestheticEngine 의 RhythmScore 와 같은 식(KoreanUtils.EvaluateRhythm × 0.25 버림).</summary>
    public static int RhythmPoints(string name) => (int)(KoreanUtils.EvaluateRhythm(name) * 0.25);

    /// <summary>
    /// <see cref="KoreanUtils.EvaluateRhythm"/> 이 그 음절 수에서 낼 수 있는 최고값 — 기본 70 에 음절 사이마다 +5(앞 음절 받침 없음 + 뒤 초성 ㅇ 아님), 100 에서 자른다.
    /// 2음절 75(18점)·3음절 80(20점).
    /// </summary>
    private static int MaxRhythmRaw(int syllables) => Math.Min(100, 70 + 5 * (syllables - 1));

    /// <summary>받침 수·자음 성격·성씨 연결을 측정값으로 반환. positiveOnly 면 약점 조각('성씨 연결 딱딱')을 뺀다 — 강점 줄용.</summary>
    private static string BuildPronunciationEvidence(string name, string? lastName, bool positiveOnly = false)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;

        var parts = new List<string>();

        // 받침 수
        int finalCount = KoreanUtils.CountFinalConsonants(name);
        parts.Add($"받침 {finalCount}개");

        // 자음 성격 비율
        var doubledInitials = new HashSet<string> { "ㄲ", "ㄸ", "ㅃ", "ㅆ", "ㅉ" };
        var aspiratedInitials = new HashSet<string> { "ㅊ", "ㅋ", "ㅌ", "ㅍ" };
        int hard = 0;
        foreach (char c in name)
        {
            var (init, _, _) = KoreanUtils.Decompose(c);
            if (doubledInitials.Contains(init) || aspiratedInitials.Contains(init)) hard++;
        }
        if (hard == 0) parts.Add("부드러운 자음 100%");
        else parts.Add($"강한 자음 {hard}/{name.Length}");

        // 성씨 연결
        if (!string.IsNullOrEmpty(lastName))
        {
            var (link, _) = JudgeSurnameLink(lastName, name);
            if (link == SurnameLink.Natural) parts.Add("성씨 연결 자연");
            else if (link == SurnameLink.Rough && !positiveOnly) parts.Add("성씨 연결 딱딱");
        }

        return string.Join(" / ", parts);
    }

    private enum SurnameLink { Plain, Natural, Rough }

    /// <summary>
    /// 성씨 끝소리 ↔ 이름 첫소리를 문장으로 말할 때의 판정(점수 아님). 공용 함수 <see cref="NamingPrinciples.EvalSurnameFlow"/> 는 받침 유무만 봐서
    /// '박강 → [박깡]'을 받침 있는 성 모두에 적용한다 — 소리가 그대로인 김도윤·김건우에 '딱딱', 첫소리가 바뀌는 김라온([김나온])에 '자연'이 붙었다(2026-12-15).
    /// 그래서 소리 변화 표(<see cref="RareSurnameEngine.JointRule"/>)가 함께 받쳐 줄 때만 말한다: 자연 = 이름 첫소리가 그대로,
    /// 딱딱 = 이름 첫소리가 된소리로 바뀜(박도윤 → [박또윤]). 공용 함수의 값은 추천 순서가 쓰므로 그대로 둔다.
    /// </summary>
    private static (SurnameLink Link, bool Liaison) JudgeSurnameLink(string lastName, string name)
    {
        double flow = NamingPrinciples.EvalSurnameFlow(lastName, name);
        if (!RareSurnameEngine.IsHangulSyllable(lastName[^1]) || !RareSurnameEngine.IsHangulSyllable(name[0]))
            return (SurnameLink.Plain, false);

        var (ratio, change) = RareSurnameEngine.JointRule(lastName[^1], name[0]);
        if (flow >= 0.85 && ratio >= 0.85)
            return (SurnameLink.Natural, change == RareSurnameEngine.JointChange.Liaison);
        if (flow < 0.55 && change == RareSurnameEngine.JointChange.NameTense)
            return (SurnameLink.Rough, false);
        return (SurnameLink.Plain, false);
    }

    // ═══════════════════════════════════════════════════════════════
    // MeaningEvidence — 음절마다 한자(독음, 그 독음의 훈)
    // ═══════════════════════════════════════════════════════════════

    private static string BuildMeaningEvidence(string name, IReadOnlyList<HanjaInfo?>? preselected = null, bool allowFallback = true)
        => FormatMeaningEvidence(ResolveMeaningHanja(name, preselected, allowFallback).Reps);

    /// <summary>
    /// 음절별 표시 한자 — 점수(HarmonyEngine)가 배정한 한자가 있으면 그것, 없으면 폴백(음절별 표시 후보 1순위).
    /// 각 항목은 그 한자가 놓인 이름 음절과 함께 돌려준다 — 훈·괄호 독음을 그 음절로 고르기 위해서다
    /// (한자 없는 음절이 빠져 인덱스로는 맞출 수 없다).
    /// UsedFallback: 표시 한자 중 하나라도 폴백이면 true — 그 줄은 이 이름의 한자가 아니라 '예'다.
    /// 한자가 없는 음절은 Reps에서 빠진다(Reps.Count &lt; name.Length).
    /// allowFallback 이 false 면 폴백을 하지 않는다 — 사용자가 한자를 정한 요청에서 비운 칸·뜻 없는 글자 칸에 고르지 않은 글자가 끼지 않게(2026-11 한자 입력).
    /// </summary>
    private static (List<(HanjaInfo Hanja, string Syllable)> Reps, bool UsedFallback) ResolveMeaningHanja(
        string name, IReadOnlyList<HanjaInfo?>? preselected, bool allowFallback = true)
    {
        var reps = new List<(HanjaInfo Hanja, string Syllable)>();
        bool usedFallback = false;
        if (string.IsNullOrEmpty(name)) return (reps, usedFallback);

        for (int i = 0; i < name.Length; i++)
        {
            var syllable = name[i].ToString();

            // 점수(HarmonyEngine)가 실제로 배정한 한자가 있으면 그걸로 표시 — 점수=표시 일관.
            if (preselected != null && i < preselected.Count
                && preselected[i] is { } pre && !string.IsNullOrEmpty(pre.Meaning))
            {
                reps.Add((pre, syllable));
                continue;
            }

            if (!allowFallback) continue;

            // 폴백: 표시 후보 정렬(HanjaSelector.OrderForDisplay — 불용·뜻 없는 글자 제외, 빈출·비약자 우선)의 1순위.
            // /name-analysis 후보 카드(AnalyzeHanja — 출생일 없는 경로)와 같은 정렬이라 '한자 예' 줄이 큰 카드와 같은 글자를 든다(2026-10-26 B8 — API-3).
            var rep = HanjaSelector.OrderForDisplay(HanjaData.FindByReading(syllable)).FirstOrDefault();
            if (rep != null)
            {
                reps.Add((rep, syllable));
                usedFallback = true;
            }
        }

        return (reps, usedFallback);
    }

    private static string FormatMeaningEvidence(List<(HanjaInfo Hanja, string Syllable)> reps)
    {
        if (reps.Count == 0) return string.Empty;

        var hanjaParts = new List<string>();
        foreach (var (rep, syllable) in reps)
        {
            // 괄호 안 독음·훈은 이름 음절 기준 — 대표 독음(rep.Reading)·첫 훈으로 쓰면 지훈의 煇가 '煇(훈, 빛날 휘)'로 나갔다
            // (2026-10-26 B7 — API-2). 훈 선택은 /name 카드·dump-combo-glosses 와 같은 HanjaData.GlossForReading.
            hanjaParts.Add($"{rep.Character}({syllable}, {HanjaData.GlossForReading(rep.Meaning, syllable)})");
        }

        // 옛 꼬리 '— 자연 + 덕목 카테고리 조합'은 뺐다(2026-12-01 이름 품질 묶음 결정표 meaning.reasonLine): 자동 분류(hanja_category_mapping)가
        // 津 '나루'를 덕목·曦 '햇빛'을 개념·有 를 자연으로 적는 등 사실과 달랐고, 생성 결과 덤프의 추천 근거 줄 17,202개에 그대로 나갔다
        // ('… — 기타 + 덕목 카테고리 조합'). 점수의 의미 카테고리 가점(AestheticEngine·NamePoolEngine)은 그대로다.
        return string.Join(" + ", hanjaParts);
    }

    // ═══════════════════════════════════════════════════════════════
    // OhaengEvidence — 음령오행 상생/상극
    // ═══════════════════════════════════════════════════════════════

    /// <summary>음령오행 판정 결과 — 강점 줄(정방향 상생·같은 초성 반복 아닌 동일) 또는 참고 줄(정방향 상극). 둘 다 없을 수 있다.</summary>
    private readonly record struct OhaengFinding(string? Strength, string? Caution);

    /// <summary>
    /// 음령오행 줄 — 조화 발음오행 점수(HarmonyEngine.CalculatePronunciationElementScore)와 같은 판정(<see cref="KoreanUtils.GetEumryeongRelation"/>)·
    /// 같은 범위(<see cref="KoreanUtils.EumryeongChain"/> — 성씨를 받으면 성씨 끝 글자 + 이름, 없으면 이름만)로 만든다(2026-11-27).
    /// 복성의 성씨 안 쌍은 보지 않는다(2026-12-08 결정 10-2 — 제갈동하에 늘 붙던 '상극 — 金(ㅈ) ✕ 木(ㄱ)'은 이름과 무관했다).
    /// 옛 줄은 이름 두 글자만 보고 역방향도 '상생 … 역방향'(강점)·'상극'(참고)으로 써서, 강점 '상생'과 발음오행 13/25(김서윤 — 木→金→土 모두 무관)가 함께 떴다.
    /// <list type="bullet">
    /// <item>정방향 상극 쌍이 하나라도 있으면 참고 '음령오행 상극 — 앞 ✕ 뒤'(점수 20), 강점 없음</item>
    /// <item>모든 쌍이 정방향 상생이면 강점 '음령오행 상생 — 사슬 전체'(점수의 '전체 상생' 가산과 같은 조건)</item>
    /// <item>상생 쌍이 하나라도 있으면 강점 '음령오행 상생 — 그 쌍'</item>
    /// <item>모든 쌍이 같은 오행이고 같은 초성(ㅇ 제외 — '동일 자음 반복' 경고와 같은 규칙) 반복이 없으면 강점 '음령오행 동일 — … 안정'</item>
    /// </list>
    /// </summary>
    private static OhaengFinding AnalyzeOhaeng(string name, string? lastName)
    {
        if (string.IsNullOrEmpty(name)) return default;
        var chain = KoreanUtils.EumryeongChain(lastName, name);
        if (chain.Length < 2) return default;

        var elements = chain.Select(KoreanUtils.GetEumryeongFiveElement).ToList();
        var initials = chain.Select(c => KoreanUtils.Decompose(c).initial).ToList();
        var relations = Enumerable.Range(0, chain.Length - 1)
            .Select(i => KoreanUtils.GetEumryeongRelation(elements[i], elements[i + 1]))
            .ToList();
        string Node(int i) => $"{elements[i]}({initials[i]})";

        int ke = relations.IndexOf(KoreanUtils.EumryeongRelation.Overcoming);
        if (ke >= 0)
            return new OhaengFinding(null, $"음령오행 상극 — {Node(ke)} ✕ {Node(ke + 1)}");

        if (relations.All(r => r == KoreanUtils.EumryeongRelation.Generating))
            return new OhaengFinding($"음령오행 상생 — {string.Join(" → ", Enumerable.Range(0, chain.Length).Select(Node))}", null);

        int sheng = relations.IndexOf(KoreanUtils.EumryeongRelation.Generating);
        if (sheng >= 0)
            return new OhaengFinding($"음령오행 상생 — {Node(sheng)} → {Node(sheng + 1)}", null);

        bool sameInitialRepeat = Enumerable.Range(0, chain.Length - 1).Any(i => initials[i] == initials[i + 1] && initials[i] != "ㅇ");
        if (relations.All(r => r == KoreanUtils.EumryeongRelation.Same) && !sameInitialRepeat)
            return new OhaengFinding($"음령오행 동일 — {elements[0]}({string.Join("/", initials)}) 안정", null);

        return default;
    }

    // ═══════════════════════════════════════════════════════════════
    // ToneReason — 톤 적합도 측정
    // ═══════════════════════════════════════════════════════════════

    private static string BuildToneReason(string name, string tone)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;

        int finalCount = KoreanUtils.CountFinalConsonants(name);
        var doubled = new HashSet<string> { "ㄲ", "ㄸ", "ㅃ", "ㅆ", "ㅉ" };
        int doubledCount = name.Count(c =>
        {
            var (init, _, _) = KoreanUtils.Decompose(c);
            return doubled.Contains(init);
        });

        return tone switch
        {
            "soft" => doubledCount == 0
                ? $"Soft 톤 적합 — 받침 {finalCount}개, 된소리 없음"
                : $"Soft 톤 부적합 — 된소리 {doubledCount}개",
            "strong" => doubledCount > 0 || finalCount >= name.Length
                ? $"Strong 톤 적합 — 받침 {finalCount}/{name.Length}, 된소리 {doubledCount}개"
                : $"Strong 톤 보통 — 받침 {finalCount}/{name.Length}",
            _ => $"Neutral 톤 — 받침 {finalCount}/{name.Length}, 된소리 {doubledCount}개"
        };
    }

    private static string NormalizeTone(string? tone)
    {
        var t = (tone ?? "").ToLower();
        return t == "soft" || t == "strong" ? t : "neutral";
    }
}
