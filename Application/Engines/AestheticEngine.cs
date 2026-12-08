using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Engines;

/// <summary>
/// 톤별 선호 발음 패턴
/// </summary>
public class ToneProfile
{
    public char[] PreferredVowels { get; set; } = Array.Empty<char>();
    public char[] PreferredConsonants { get; set; } = Array.Empty<char>();
    public char[] PenaltyConsonants { get; set; } = Array.Empty<char>();
    public int BonusPoints { get; set; }
}

/// <summary>
/// 미학 점수 계산 엔진 (실제 구현)
/// 발음 리듬, 받침, 세대 중립성, 의미 평가
/// gender/tone 실반영 + breakdown 지원
/// </summary>
public class AestheticEngine : IAestheticEngine
{
    private readonly NegativePatternLoader.NegativePatternData _negativePatterns;

    // === 톤 프로파일 ===
    private static readonly Dictionary<string, ToneProfile> ToneProfiles = new()
    {
        ["soft"] = new ToneProfile
        {
            PreferredVowels = new[] { 'ㅏ', 'ㅗ', 'ㅜ', 'ㅡ' },
            PreferredConsonants = new[] { 'ㄴ', 'ㄹ', 'ㅁ' },
            PenaltyConsonants = new[] { 'ㄲ', 'ㄸ', 'ㅃ', 'ㅆ', 'ㅉ' },
            BonusPoints = 8
        },
        ["strong"] = new ToneProfile
        {
            PreferredConsonants = new[] { 'ㄱ', 'ㄷ', 'ㅂ', 'ㅈ' },
            PenaltyConsonants = Array.Empty<char>(),
            BonusPoints = 8
        },
        ["neutral"] = new ToneProfile { BonusPoints = 0 }
    };

    // 유행 이름 패턴 (감점) — 2020~2025 통계청 기준 확장. 부모 기반 엔진의 실명 짝 글자 원천(RealNamePartners)도 이 목록을
    // 뒤로 보낸다(IsTrendyName — 2026-10-28) — 정적 집합이라 인스턴스마다 같다
    private static readonly HashSet<string> TrendyNames = new()
    {
        // 기존 14개
        "서준", "민준", "하준", "지호", "준서", "도윤", "예준",
        "서연", "하은", "지은", "채원", "지유", "서윤", "예은",
        // 남아 추가 20개
        "건우", "시우", "지한", "주원", "도현", "준우", "은우",
        "수호", "민서", "예성", "유찬", "태양", "지율", "한율",
        "시윤", "우진", "준혁", "현우", "승우", "이준",
        // 여아 추가 20개
        "서은", "하린", "수아", "지아", "다은", "아린", "소율",
        "서영", "예린", "유나", "소은", "나윤", "이윤", "시은",
        "서하", "하율", "지윤", "하윤", "서아", "지우"
    };

    // 과도한 소망 표현 (감점)
    private readonly HashSet<string> _excessiveWishWords = new()
    {
        "복", "부", "귀", "남", "재", "성", "대", "왕"
    };

    // 생활어 충돌 단어(static — CommonWordCollisionOf 가 엔진 인스턴스 없이 같은 목록을 본다)
    private static readonly HashSet<string> CollisionWords = new(StringComparer.Ordinal)
    {
        "사과", "바나나", "자동차", "방석", "방과", "의자", "책상"
    };

    public AestheticEngine()
    {
        _negativePatterns = NegativePatternLoader.Data;
    }

    /// <summary>미학 감점(−5)을 받는 유행 이름인지 — 부모 기반 엔진의 실명 짝 글자 순서가 같은 목록을 쓴다.</summary>
    public static bool IsTrendyName(string name) => TrendyNames.Contains(name);

    /// <summary>
    /// 이름(성 제외)의 부정 연상 감점(0~50) — 미학 점수의 부정 연상 감점을 성 없이 잰 값(한 음절 + 이름 안 낱말). 부모 기반 엔진의 공통 품질 거르기가
    /// 0보다 크면 후보에서 뺀다(2026-10-28 — 옛 엔진은 자체 8단어만 봤다). 2026-11-27 부터 흔한 음절 도·병·곤·약·살·탐·탈은 낱말(도둑·병자 …)로만 걸린다.
    /// </summary>
    public static int NegativeSyllablePenalty(string name)
        => EvaluateNegativePatterns(NegativePatternLoader.Data, null, name).Total;

    /// <summary>
    /// 성+이름의 부정 연상 감점(0~50) — 미학 점수의 부정 연상 감점과 같은 값(한 음절·낱말·형태소·성명 조합을 한 번에, 겹친 것은 한 번만).
    /// 성 글자만으로는 0 이다(2026-11-27 surname-penalized-alone).
    /// </summary>
    public static int NegativePatternPenalty(string? lastName, string name)
        => EvaluateNegativePatterns(NegativePatternLoader.Data, lastName, name).Total;

    /// <summary>
    /// 성+이름을 한 문자열로 받는 옛 꼴 — 성 글자 수는 <see cref="MorphemeAnalyzer.InferSurnameLength"/>(복성이면 2, 아니면 1)로 나눈다.
    /// 값은 <see cref="NegativePatternPenalty"/> 와 같다. 성을 따로 아는 호출부는 두 인자 쪽을 쓸 것.
    /// </summary>
    public static int FullNamePatternPenalty(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return 0;
        int s = MorphemeAnalyzer.InferSurnameLength(fullName);
        return NegativePatternPenalty(fullName[..s], fullName[s..]);
    }

    /// <summary>
    /// 기본 점수 계산 (하위 호환성 — tone만)
    /// </summary>
    public async Task<int> CalculateScoreAsync(string name, string tone)
    {
        return await CalculateScoreAsync(name, null, tone);
    }

    /// <summary>
    /// 전체 이름(성+이름)을 고려한 점수 계산 (하위 호환 — gender 없이)
    /// </summary>
    public async Task<int> CalculateScoreAsync(string firstName, string? lastName, string tone)
    {
        var breakdown = await CalculateScoreWithBreakdownAsync(firstName, lastName, tone, "none");
        return breakdown.TotalScore;
    }

    /// <summary>
    /// gender 포함 점수 계산 — breakdown 경로와 동일한 결과를 보장.
    /// </summary>
    public async Task<int> CalculateScoreAsync(string firstName, string? lastName, string tone, string gender)
    {
        var breakdown = await CalculateScoreWithBreakdownAsync(firstName, lastName, tone, gender);
        return breakdown.TotalScore;
    }

    /// <summary>
    /// gender/tone 반영 + 세부 breakdown 포함 점수 계산
    /// </summary>
    public async Task<AestheticBreakdown> CalculateScoreWithBreakdownAsync(
        string firstName, string? lastName, string tone, string gender)
    {
        return await CalculateScoreWithBreakdownAsync(firstName, lastName, tone, gender, null);
    }

    /// <summary>
    /// gender/tone 반영 + 세부 breakdown + 세대 적합도 포함 점수 계산
    /// birthYear가 제공되면 세대 불일치 감지 로직 활성화
    /// </summary>
    public async Task<AestheticBreakdown> CalculateScoreWithBreakdownAsync(
        string firstName, string? lastName, string tone, string gender, int? birthYear)
    {
        return await CalculateScoreWithBreakdownAsync(firstName, lastName, tone, gender, birthYear, null);
    }

    /// <summary>
    /// gender/tone 반영 + 세부 breakdown + 세대 적합도 + 화면에 보이는 한자로 성별 판정.
    /// displayedHanja = 이름 음절과 같은 인덱스의 한자(그 음절에 보이는 한자가 없으면 null) — 성별 보너스·노트는 이 한자로만 정한다
    /// (2026-10-26 결정 ③). null 이면 <see cref="HanjaSelector.DefaultAssignment"/> — /evaluate 가 출생일 없이 보이는 배정 한자
    /// (2음절은 /name 1순위 조합, 그 밖은 Select 용신 없음 — 2026-10-27 O2).
    /// 의미 카테고리·톤 가점은 아직 음절의 쓸 수 있는 글자 전부(<see cref="HanjaSelector.UsableByReading"/>)를 본다.
    /// </summary>
    public async Task<AestheticBreakdown> CalculateScoreWithBreakdownAsync(
        string firstName, string? lastName, string tone, string gender, int? birthYear,
        IReadOnlyList<HanjaData.HanjaInfo?>? displayedHanja)
    {
        string name = firstName;
        var breakdown = new AestheticBreakdown();

        // 1. 발음 난이도 평가 (30점)
        int pronunciationRaw = KoreanUtils.EvaluatePronunciationDifficulty(name);
        breakdown.PronunciationScore = (int)(pronunciationRaw * 0.3);
        breakdown.Explain.Pronunciation = ScoreExplain.Pronunciation(name);

        // 2. 리듬 평가 (25점) — 화면 막대 만점은 이 이름 길이의 실제 최대(2음절 18 — 결정 B)
        int rhythmRaw = KoreanUtils.EvaluateRhythm(name);
        breakdown.RhythmScore = (int)(rhythmRaw * 0.25);
        breakdown.RhythmMax = (int)(KoreanUtils.RhythmMaxRaw(name.Length) * 0.25);
        breakdown.Explain.Rhythm = ScoreExplain.Rhythm(name, breakdown.RhythmScore, breakdown.RhythmMax);

        // 3. 음절 길이 평가 (15점)
        int lengthRaw = KoreanUtils.EvaluateLength(name);
        breakdown.SyllableScore = (int)(lengthRaw * 0.15);
        breakdown.Explain.Syllable = ScoreExplain.Syllable(name.Length, breakdown.SyllableScore);

        // 4. 세대 중립성 평가 (15점)
        var (neutralityTier, neutralityRaw) = NeutralityTierOf(name);
        breakdown.NeutralityScore = (int)(neutralityRaw * 0.15);
        int neutralityBase = breakdown.NeutralityScore;

        // 4-1. 세대 적합도 보정 (birthYear가 제공된 경우)
        if (birthYear.HasValue)
        {
            var generationFit = GenerationNameData.AnalyzeGenerationFit(name, birthYear.Value, gender);
            breakdown.GenerationFit = generationFit;

            switch (generationFit.FitLevel)
            {
                case "timeless":
                    // 시대무관 이름: 보너스 +3
                    breakdown.NeutralityScore = Math.Min(15, breakdown.NeutralityScore + 3);
                    breakdown.Notes.Add("어느 세대에나 어울리는 이름");
                    break;
                case "perfect":
                    // 세대 일치: 변동 없음
                    break;
                case "mild_mismatch":
                    // 약한 불일치 (10년 이내): -2
                    breakdown.NeutralityScore = Math.Max(0, breakdown.NeutralityScore - 2);
                    breakdown.Notes.Add($"세대 감각 — {generationFit.PeakDecade} 인기 이름");
                    break;
                case "strong_mismatch":
                    // 강한 불일치 (20년 이상): -5
                    breakdown.NeutralityScore = Math.Max(0, breakdown.NeutralityScore - 5);
                    breakdown.Notes.Add($"세대 감각 — {generationFit.PeakDecade} 인기 이름");
                    break;
                // "unknown": 변동 없음
            }
        }

        breakdown.Explain.Neutrality = ScoreExplain.Neutrality(name, neutralityTier, neutralityBase, breakdown.NeutralityScore, breakdown.GenerationFit);

        // 5. 의미 평가 (10점)
        var meaningParts = MeaningPartsOf(name, tone);
        int meaningRaw = meaningParts.Raw;
        breakdown.MeaningScore = (int)(meaningRaw * 0.10);
        breakdown.MeaningMax = (int)(MeaningMaxRaw(tone) * 0.10);
        breakdown.Explain.Meaning = ScoreExplain.Meaning(meaningParts.WishHits, meaningParts.HasCategory, tone, meaningParts.ToneMatch);

        // 6. 톤 보너스 (발음 패턴 기반)
        breakdown.ToneBonus = EvaluateToneBonus(name, tone, breakdown.Notes, out int toneMatches, out int tonePenalties);
        breakdown.Explain.Tone = ScoreExplain.Tone(tone, toneMatches, Math.Max(1, name.Length), tonePenalties, breakdown.ToneBonus);

        // 7. gender 보너스 (화면에 보이는 한자의 GenderPref 일치도)
        breakdown.GenderBonus = EvaluateGenderBonus(name, gender, displayedHanja, breakdown.Notes);

        // 감점 합산 — 항목마다 풀이 문장에도 적는다(penaltyItems — 노트는 무엇이 걸렸는지, 풀이는 몇 점인지)
        int penaltyTotal = 0;
        var penaltyItems = new List<(string Label, int Points)>();

        // 생활어 충돌 (5점)
        if (IsCollisionWithCommonWord(name))
        {
            penaltyTotal += 5;
            penaltyItems.Add(("생활어 충돌", 5));
            breakdown.Notes.Add("생활어와 충돌");
        }

        // 부정 연상 동음이의어 (10점 — 광부/백기/우상 등 일상어와 완전 일치)
        if (Data.ForbiddenWordData.IsNegativeHomophoneName(name))
        {
            penaltyTotal += 10;
            penaltyItems.Add(("부정 연상 낱말과 같은 소리", 10));
            breakdown.Notes.Add("부정 연상 단어와 동음");
        }

        // 유행 이름 감점 (5점 — NeutralityScore에서 이미 세대중립성 감점이 반영되므로 이중 처벌 방지)
        if (TrendyNames.Contains(name))
        {
            penaltyTotal += 5;
            penaltyItems.Add(("유행 이름", 5));
            breakdown.Notes.Add("유행 이름 감점");
        }

        // 성별 어미 불일치 감점 (3점 — 여아에 민규/승규형 어미, 남아에 ○희/○숙형 어미)
        if (NamingPrinciples.EvalGenderSyllableFit(name, gender) < 0.7)
        {
            penaltyTotal += 3;
            penaltyItems.Add((gender == "female" ? "남성형 어미" : "여성형 어미", 3));
            breakdown.Notes.Add(gender == "female" ? "남성형 어미 (여자 기준 참고)" : "여성형 어미 (남자 기준 참고)");
        }

        // 부정 연상(음절·낱말·형태소·성+이름) — 한 번에 모아 겹친 것은 한 번만 세고, 센 것마다 노트를 남긴다(2026-11-27 penalty-without-notes).
        // 옛 코드는 이름 음절 목록(상한 30)과 성+이름 목록(상한 50)을 따로 더하고 노트를 달지 않아, 화면에는 '유행 이름 감점'만 보였다.
        var negative = EvaluateNegativePatterns(_negativePatterns, lastName, name);
        penaltyTotal += negative.Total;
        if (negative.Total > 0) penaltyItems.Add(("부정 연상", negative.Total));
        breakdown.Notes.AddRange(negative.Notes);
        breakdown.Explain.Penalty = ScoreExplain.Penalty(penaltyItems);

        // 복성·흔하지 않은 성씨 리듬 보정 — 표의 한 행(SurnameBonus)과 노트로 보인다(surname-bonus-hidden)
        int surnameBonus = 0;
        if (!string.IsNullOrEmpty(lastName))
            surnameBonus = EvaluateUnusualSurnameRhythm(lastName, name, breakdown.Notes);
        breakdown.SurnameBonus = surnameBonus;

        breakdown.PenaltyTotal = penaltyTotal;

        // 최종 합산
        int total = breakdown.PronunciationScore
                  + breakdown.RhythmScore
                  + breakdown.SyllableScore
                  + breakdown.NeutralityScore
                  + breakdown.MeaningScore
                  + breakdown.ToneBonus
                  + breakdown.GenderBonus
                  + surnameBonus
                  - penaltyTotal;

        breakdown.TotalScore = Math.Max(0, Math.Min(100, total));

        return await Task.FromResult(breakdown);
    }

    // ========== 톤 평가 (발음 패턴 기반) ==========

    /// <summary>
    /// 이름의 자모 구성이 톤 프로파일과 얼마나 맞는지 평가
    /// </summary>
    private int EvaluateToneBonus(string name, string tone, List<string> notes, out int matchCount, out int penaltyCount)
    {
        matchCount = 0;
        penaltyCount = 0;
        if (!ToneProfiles.TryGetValue(tone, out var profile) || profile.BonusPoints == 0)
            return 0;

        int bonus = 0;

        foreach (char c in name)
        {
            var (initial, vowel, _) = KoreanUtils.Decompose(c);
            if (string.IsNullOrEmpty(initial)) continue;

            char initChar = initial[0];
            char vowelChar = vowel.Length > 0 ? vowel[0] : '\0';

            // 선호 자음 매칭
            if (profile.PreferredConsonants.Length > 0 && profile.PreferredConsonants.Contains(initChar))
                matchCount++;

            // 선호 모음 매칭
            if (profile.PreferredVowels.Length > 0 && profile.PreferredVowels.Contains(vowelChar))
                matchCount++;

            // 페널티 자음
            if (profile.PenaltyConsonants.Length > 0 && profile.PenaltyConsonants.Contains(initChar))
                penaltyCount++;
        }

        int syllableCount = Math.Max(1, name.Length);

        if (matchCount >= syllableCount)
        {
            bonus = profile.BonusPoints;
            notes.Add($"{(tone == "soft" ? "부드러운" : "강한")} 톤에 잘 어울리는 발음 구성"); // 영문 코드 노출 방지
        }
        else if (matchCount > 0)
        {
            bonus = profile.BonusPoints / 2;
        }

        if (penaltyCount > 0)
        {
            int penaltyAmount = Math.Min(profile.BonusPoints, penaltyCount * 4);
            bonus -= penaltyAmount;
            if (tone == "soft")
                notes.Add("된소리가 포함되어 부드러운 톤과 맞지 않음");
        }

        return Math.Max(-profile.BonusPoints, Math.Min(profile.BonusPoints, bonus));
    }

    // ========== gender 평가 (한자 GenderPref 일치도) ==========

    /// <summary>
    /// 화면에 보이는 한자의 GenderPref와 요청 gender의 일치도 평가 — 음절마다 그 음절에 보이는 한자 한 글자만 본다(2026-10-26 결정 ③).
    /// 편견 방지: 발음 자체는 평가하지 않고 한자 메타데이터만 사용
    /// </summary>
    private int EvaluateGenderBonus(string name, string gender, IReadOnlyList<HanjaData.HanjaInfo?>? displayedHanja, List<string> notes)
    {
        if (string.IsNullOrEmpty(gender) || gender == "none" || gender == "neutral")
            return 0;

        var targetPref = gender switch
        {
            "male" => HanjaData.GenderPreference.Male,
            "female" => HanjaData.GenderPreference.Female,
            _ => HanjaData.GenderPreference.Neutral
        };

        if (targetPref == HanjaData.GenderPreference.Neutral)
            return 0;

        var oppositePref = targetPref == HanjaData.GenderPreference.Male
            ? HanjaData.GenderPreference.Female
            : HanjaData.GenderPreference.Male;

        int matchCount = 0;
        int mismatchCount = 0;

        // 음절마다 화면에 보이는 한자 한 글자의 GenderPref — 같은 독음의 다른 글자는 세지 않는다(2026-10-26 결정 ③).
        // 옛 규칙은 음절의 쓸 수 있는 글자 중 그 성별 글자가 하나라도 있으면 일치·반대 성별 글자만 있으면 불일치라, 지(여)는 화면의 智·志·至
        // (Neutral)와 무관한 馶 '굳셀'·吱 '가는 소리'(Male) 때문에 '맞지 않음'을 받았다(/name 지 여자 이름 73명 — 지우·지민·지원 …).
        // 호출부가 한자를 넘기지 않으면 /evaluate 가 출생일 없이 보이는 배정(HanjaSelector.DefaultAssignment — 2음절 이름은 /name 1순위 조합,
        // 그 밖은 Select 용신 없음, 2026-10-27 O2)으로 본다 — 출생일이 있는 화면은 ScoringService 가 조화의 용신 배정 한자를,
        // /name 정적 데이터는 NameSeoHanja.DisplayedHanja(1순위 조합 — 2음절 이름이면 DefaultAssignment 와 같은 한자)를 넘긴다.
        var shown = displayedHanja ?? HanjaSelector.DefaultAssignment(name, gender);
        for (int i = 0; i < name.Length; i++)
        {
            var h = i < shown.Count ? shown[i] : null;
            // 보이는 한자가 없는 음절(순우리말 음절·후보 0 음절 괵·몰·퍅, 조합 없는 /name 이름)은 기여 0. 쓸 수 있는 글자(불용 아님 + 뜻 있음 —
            // HanjaSelector.IsUsableNameHanja)만 센다: 뜻 없는 배정 글자는 의미 메모·후보 표에 나오지 않고, 불용 글자는 어디서도 세지 않는다.
            if (h == null || !HanjaSelector.IsUsableNameHanja(h)) continue;

            if (h.GenderPref == targetPref) matchCount++;
            else if (h.GenderPref == oppositePref) mismatchCount++;
        }

        // 노트는 /evaluate에 그대로 노출된다 — 영문 코드("female와")가 아니라 한국어 라벨로.
        // 라벨은 dump-name-scores의 공개용 치환(PublicNote)과 같은 말이라 /name 점수 데이터는 재생성해도 그대로다.
        var genderLabel = targetPref == HanjaData.GenderPreference.Male ? "남자 이름" : "여자 이름";

        int bonus = 0;
        if (matchCount > 0)
        {
            bonus = Math.Min(5, matchCount * 3);
            notes.Add($"한자 성별 선호도가 {genderLabel}과 잘 맞음");
        }
        if (mismatchCount > 0)
        {
            bonus -= Math.Min(5, mismatchCount * 2);
            notes.Add($"일부 한자의 성별 선호도가 {genderLabel}과 맞지 않음");
        }

        return Math.Max(-5, Math.Min(5, bonus));
    }

    // ========== 세대 중립성 (5단계 세분화) ==========

    // 매우 흔한 이름 (통계청 TOP — RarityScoringEngine.VeryCommonNames와 동일)
    private static readonly HashSet<string> _veryCommonNames = new()
    {
        "서준", "도윤", "시우", "하준", "민준", "주원", "지호",
        "예준", "도현", "시윤", "은우", "수호", "유준", "준우",
        "지한", "승우", "우진", "준서", "승현", "태양", "예성",
        "이안", "준호", "민수", "준영", "지훈",
        "서윤", "서아", "하은", "하린", "수아", "지아",
        "아린", "지유", "서은", "채원", "예린", "유나", "소은",
        "나윤", "이윤", "시은", "서하", "하율", "민서", "지윤", "하윤",
        "지안", "서연", "지은", "예은", "윤서"
    };

    // 흔한 이름 (통계청 인기 300+ — RarityScoringEngine.CommonNames와 동일)
    private static readonly HashSet<string> _commonNames = new()
    {
        "건", "건우", "건호", "건희", "경민", "경준", "광현", "규민", "규빈",
        "규원", "규진", "규현", "기범", "기현", "나율", "도겸", "도건", "도현",
        "도윤", "도훈", "동건", "동현", "동훈", "래원", "래현", "로운", "리안",
        "리우", "리준", "민건", "민결", "민규", "민기", "민서", "민성", "민수",
        "민식", "민재", "민준", "민찬", "민철", "민혁", "민호", "민환", "범준",
        "범진", "보겸", "상민", "상우", "상현", "상호", "서연", "서우", "서원",
        "서준", "서진", "서현", "석현", "선우", "선호", "성민", "성빈", "성수",
        "성우", "성윤", "성준", "성현", "성호", "세준", "세현", "세훈", "소율",
        "수민", "수빈", "수호", "수현", "승민", "승빈", "승우", "승원", "승재",
        "승현", "승호", "승훈", "시우", "시윤", "시현", "시호", "아준", "연우",
        "영민", "영우", "영재", "영준", "영진", "영호", "영훈", "예건", "예성",
        "예준", "예찬", "오준", "용준", "우빈", "우석", "우성", "우영", "우진",
        "우찬", "우현", "원준", "원혁", "유민", "유빈", "유준", "유찬", "유한",
        "윤성", "윤수", "윤우", "윤재", "윤준", "윤찬", "윤호", "은우", "은찬",
        "은호", "의준", "이안", "이준", "이찬", "인서", "인성", "인우", "일우",
        "재민", "재빈", "재서", "재원", "재윤", "재현", "재호", "재훈", "정민",
        "정빈", "정서", "정우", "정원", "정현", "정호", "정훈", "종현", "종호",
        "주안", "주영", "주원", "주호", "주환", "준", "준서", "준성", "준수",
        "준영", "준우", "준원", "준혁", "준호", "지민", "지범", "지빈", "지성",
        "지수", "지아", "지안", "지우", "지원", "지율", "지한", "지헌", "지호",
        "지훈", "지환", "진서", "진수", "진영", "진우", "진혁", "진호", "진환",
        "찬영", "찬우", "찬혁", "태민", "태양", "태원", "태윤", "태현", "태호",
        "태훈", "하겸", "하늘", "하람", "하랑", "하민", "하빈", "하율", "하은",
        "하준", "한결", "한빈", "한서", "한솔", "한울", "현서", "현수", "현승",
        "현우", "현준", "현진", "현호", "호준", "호진",
        "가은", "가윤", "가인", "나경", "나연", "나영", "나윤", "나은", "나현",
        "다빈", "다연", "다영", "다은", "다인", "다현", "다혜", "도연", "도윤",
        "리아", "리안", "리은", "미나", "미서", "미소", "미연", "미주", "미진",
        "민경", "민서", "민아", "민영", "민유", "민정", "민주", "민지", "민채",
        "민하", "보경", "보람", "보미", "보연", "보은", "보현", "빈아", "사랑",
        "서아", "서연", "서영", "서우", "서윤", "서은", "서현", "서희", "선아",
        "선영", "선우", "소민", "소연", "소영", "소은", "소율", "소정", "소현",
        "소희", "수민", "수빈", "수아", "수연", "수영", "수정", "수지", "수진",
        "수현", "수희", "시아", "시연", "시온", "시우", "시은", "시현", "시후",
        "아라", "아름", "아린", "아영", "아윤", "아인", "아현", "연서", "연수",
        "연우", "연주", "연지", "연희", "예나", "예린", "예빈", "예서", "예슬",
        "예원", "예은", "예인", "예지", "예진", "예하", "유나", "유빈", "유선",
        "유정", "유지", "유진", "유하", "유현", "윤경", "윤나", "윤서", "윤수",
        "윤슬", "윤아", "윤지", "윤하", "은별", "은비", "은서", "은수", "은솔",
        "은아", "은우", "은율", "은지", "은채", "은하", "이서", "이슬", "이윤",
        "이현", "자윤", "정서", "정아", "정연", "정윤", "정은", "정인", "정하",
        "주아", "주연", "주은", "주하", "주현", "지민", "지아", "지안", "지연",
        "지영", "지우", "지원", "지유", "지은", "지현", "지혜", "지후", "진아",
        "진우", "채빈", "채아", "채연", "채영", "채원", "채은", "채희", "초원",
        "하나", "하늘", "하린", "하연", "하영", "하율", "하은", "하윤", "하정",
        "한나", "한별", "한서", "한솔", "해나", "해린", "해원", "현서", "현수",
        "현아", "현정", "현지", "현진", "혜린", "혜민", "혜원", "혜인", "혜진"
    };

    // 구세대 돌림자 끝글자
    private static readonly HashSet<string> _oldStyleEndings = new()
    {
        "길", "복", "남", "숙", "순", "자", "영", "옥", "희", "미",
        "철", "호", "석", "수", "경"
    };

    // 현세대 흔한 끝글자
    private static readonly HashSet<string> _modernCommonEndings = new()
    {
        "준", "우", "현", "서", "윤", "은", "민", "진", "원", "호",
        "빈", "아", "린", "율", "유"
    };

    /// <summary>
    /// 세대 중립성 평가 — 5단계 세분화
    /// RarityScoringEngine의 희귀도 분류 기준을 활용하여 세대중립성을 평가
    ///
    /// 매우 흔함 (VeryCommon TOP 이름): 20  → NeutralityScore 3
    /// 흔함 (Common DB 300+ 이름):      40  → NeutralityScore 6
    /// 구세대 돌림자 패턴:               50  → NeutralityScore 7
    /// 현세대 흔한 어미 사용:            70  → NeutralityScore 10
    /// 독특함/매우 독특함:              100  → NeutralityScore 15
    /// </summary>
    private int EvaluateGenerationalNeutrality(string name) => NeutralityTierOf(name).Raw;

    /// <summary>세대 중립 단계와 원점수 — 결과지 풀이(ScoreExplain.Neutrality)가 단계를 읽는다(2026-12-08, 판정·값은 그대로)</summary>
    private (ScoreExplain.NeutralityTier Tier, int Raw) NeutralityTierOf(string name)
    {
        // 1단계: 매우 흔함 — 통계청 TOP 이름 (특정 세대 대표 이름)
        if (_veryCommonNames.Contains(name))
        {
            return (ScoreExplain.NeutralityTier.VeryCommon, 20);
        }

        // 2단계: 흔함 — 통계청 인기 300+ DB에 있는 이름
        if (_commonNames.Contains(name))
        {
            return (ScoreExplain.NeutralityTier.Common, 40);
        }

        // 3단계: 구세대 돌림자 패턴 (특정 구세대에 치우침)
        if (name.Length >= 2)
        {
            var lastChar = name[^1].ToString();
            if (_oldStyleEndings.Contains(lastChar))
            {
                return (ScoreExplain.NeutralityTier.OldEnding, 50);
            }
        }

        // 4단계: 현세대 흔한 끝글자 (DB에 없지만 흔한 어미 패턴 사용)
        if (name.Length >= 2)
        {
            var lastChar = name[^1].ToString();
            if (_modernCommonEndings.Contains(lastChar))
            {
                return (ScoreExplain.NeutralityTier.ModernEnding, 70);
            }
        }

        // 5단계: 독특한 이름 (DB에도 없고 흔한 어미도 없음)
        // 단, "독특함"과 "이름답지 않음"은 구분한다 — 빈기/경타처럼 실명 음절
        // 통계에서 벗어난 조합은 세대중립이 아니라 비(非)이름이므로 만점 제외.
        // 두 음절 모두 실명에서 흔한 조합만 만점, 한쪽이 어중간하면 차등.
        double likeness = NamingPrinciples.EvalNameLikeness(name);
        if (likeness >= 0.85) return (ScoreExplain.NeutralityTier.NameLike, 100);
        if (likeness >= 0.55) return (ScoreExplain.NeutralityTier.PartlyNameLike, 85);
        return (ScoreExplain.NeutralityTier.RareCombination, 70);
    }

    // ========== 의미 평가 ==========

    /// <summary>
    /// 의미 평가 (한자 카테고리 + 톤 매칭)
    /// </summary>
    private int EvaluateMeaning(string name, string tone) => MeaningPartsOf(name, tone).Raw;

    /// <summary>의미 원점수와 그 가감 — 결과지 풀이(ScoreExplain.Meaning)가 읽는다(2026-12-08, 판정·값은 그대로)</summary>
    private (int Raw, List<string> WishHits, bool HasCategory, bool ToneMatch) MeaningPartsOf(string name, string tone)
    {
        int score = 70; // 기본 점수
        var wishHits = new List<string>();
        bool hasCategory = false, toneMatch = false;

        // 과도한 소망 표현 감점
        foreach (var word in _excessiveWishWords)
        {
            if (name.Contains(word))
            {
                score -= 20;
                wishHits.Add(word);
            }
        }

        // 한자 의미 평가
        var hanjaInfo = GetHanjaInfo(name);
        if (hanjaInfo != null)
        {
            // 자연, 덕목, 개념 계열은 가점
            if (hanjaInfo.Any(h => h.Category == "자연" || h.Category == "덕목" || h.Category == "개념"))
            {
                score += 20;
                hasCategory = true;
            }

            // 톤과 맞는 의미는 가점
            if (tone == "soft")
            {
                if (hanjaInfo.Any(h => h.TonePref == HanjaData.TonePreference.Soft))
                {
                    score += 10;
                    toneMatch = true;
                }
            }
            else if (tone == "strong")
            {
                if (hanjaInfo.Any(h => h.TonePref == HanjaData.TonePreference.Strong))
                {
                    score += 10;
                    toneMatch = true;
                }
            }
        }

        return (Math.Max(0, Math.Min(100, score)), wishHits, hasCategory, toneMatch);
    }

    /// <summary>
    /// <see cref="EvaluateMeaning"/> 이 그 톤에서 줄 수 있는 가장 높은 원점수 — 기본 70 + 카테고리 20, 톤 가점 10 은 부드러운·강한 톤에서만(중립 90 → 의미 행 9).
    /// 화면 막대 만점을 이 값으로 그린다(2026-11-27 결정 B — 점수는 그대로).
    /// </summary>
    internal static int MeaningMaxRaw(string tone)
        => tone == "soft" || tone == "strong" ? 100 : 90;

    // ========== 유틸리티 메서드 (기존 유지) ==========

    /// <summary>
    /// 한자 정보 가져오기 — 의미 카테고리·톤 가점(EvaluateMeaning) 전용. 성별 보너스는 화면에 보이는 한자만 본다(EvaluateGenderBonus, 결정 ③).
    /// </summary>
    private List<HanjaData.HanjaInfo>? GetHanjaInfo(string name)
    {
        var result = new List<HanjaData.HanjaInfo>();

        foreach (char c in name)
        {
            // 이름에 쓸 수 있는 글자만(HanjaSelector.UsableByReading) — 불용 글자(몰=沒 개념·녈=涅 자연 등)가
            // 의미 카테고리 가점(+20)·톤 가점을 주지 않는다. 후보 0 음절은 목록이 비어 아무것도 더하지 않는다(2026-10-26 보완 → 점수 정책).
            // 이 '음절의 쓸 수 있는 글자 전부' 규칙은 성별과 달리 아직 보이는 한자로 바꾸지 않았다(2026-10-26 — 바꿀지는 따로 정한다).
            result.AddRange(HanjaSelector.UsableByReading(c.ToString()));
        }

        return result.Any() ? result : null;
    }

    /// <summary>
    /// 생활어 충돌 체크 — 이름이 생활어와 같거나 두 글자 이상 생활어를 품을 때만(사과·방석). 2026-11-27 common-word-collision-substring:
    /// 옛 규칙은 '생활어가 이름을 품는 것'(word.Contains(name))도 충돌로 봐 외자 석·상·자·동·차·나와 '나나'(바나나)·'자동'(자동차)이 −5 를 받았다.
    /// </summary>
    private bool IsCollisionWithCommonWord(string name) => CommonWordCollisionOf(name) != null;

    /// <summary>
    /// 미학 '생활어와 충돌' 감점에 걸린 낱말(없으면 null) — 감점과 같은 판정. ExplanationEngine 의 '참고할 점'이 미학 표와 같은 낱말을 말하게 쓴다(2026-12-01).
    /// 여럿이 걸리면 긴 낱말, 같으면 서수 순 첫 낱말(HashSet 열거 순서와 무관하게).
    /// </summary>
    public static string? CommonWordCollisionOf(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        return CollisionWords
            .Where(word => string.Equals(name, word, StringComparison.Ordinal)
                || (word.Length >= 2 && name.Contains(word, StringComparison.Ordinal)))
            .OrderByDescending(word => word.Length)
            .ThenBy(word => word, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    // ========== 부정 연상 감점 (2026-11-27 — 한 번에 모아 겹친 것은 한 번만, 센 것마다 노트) ==========
    // 버그 negative-pattern-culture-compare · surname-penalized-alone · penalty-without-notes · negative-list-common-names(사용자 결정 11/27 '추천대로').
    // 옛 코드: EvaluateNegativeSyllablePatterns(이름 — high 15·medium 8·조합 패턴, 상한 30) 와 EvaluateFullNamePatterns(성+이름 — 용언 25·구 20·동음·
    // 형태소·성명 조합 30·형태소 패턴, 상한 50)를 따로 더하고 노트를 남기지 않았다. 같은 음절이 네 목록에서 따로 깎였고(김병호 −57: 병 15 + '병*' 12 +
    // 동음 15 + '*병*' 15), 동음 표를 성 글자에도 걸어 허·추씨는 이름과 무관하게 −20(허지호 −50), 문화권 비교 StartsWith 로 최정우가 '최저'로 읽혔다.

    /// <summary>
    /// 성+이름이 부정적 낱말을 이룰 때(이상한·박하다·최하위 …)의 감점 — 옛 30 에서 20 으로 줄였다(사용자 결정 11/27 '감점 폭을 줄인다').
    /// 근거: 이제 이름이 그 낱말을 실제로 이룰 때만 걸리므로(박하늘·이상현·권태윤 은 빠짐) 거짓 양성을 감점 크기로 눌러 둘 까닭이 없어졌고,
    /// 20 은 부정 구(고독·사망 …)·특정 연상 패턴과 같은 크기다 — 한 낱말 연상이 이 표에서만 더 무겁지 않게. 걸리면 여전히 같은 조건의 이름보다
    /// 종합 색 구간 하나 이상 낮다(미학 70 → 50).
    /// </summary>
    public const int SurnameNameAssociationPenalty = 20;
    private const int VerbOrAdjectiveFormPenalty = 30;
    private const int NegativeMorphemeCombinationPenalty = 25;
    private const int SpecificPatternPenalty = 20;
    private const int NegativeVerbPenalty = 25;
    private const int NegativePhrasePenalty = 20;
    private const int HighPenaltySyllablePoints = 15;
    private const int MediumPenaltySyllablePoints = 8;

    /// <summary>부정 연상 감점 합계 상한 — 옛 이름 음절 상한 30 과 성+이름 상한 50 을 따로 더해 80 까지 가던 것을 하나로.</summary>
    public const int NegativePatternCap = 50;

    /// <summary>부정 연상 감점 한 건 — Start·Length 는 성+이름 문자열 안의 자리(성 글자 수만큼 앞에서 센다), Note 는 화면에 그대로 나가는 문장.</summary>
    public sealed record NegativePenaltyHit(int Start, int Length, int Points, string Note);

    /// <summary>부정 연상 감점 결과 — 센 항목(겹친 자리마다 가장 큰 것 하나, 앞에서부터)과 합계(상한 <see cref="NegativePatternCap"/>).</summary>
    public sealed record NegativePenaltyResult(int Total, IReadOnlyList<NegativePenaltyHit> Counted)
    {
        public IEnumerable<string> Notes => Counted.Select(h => h.Note);
    }

    /// <summary>
    /// 성(없으면 null)과 이름의 부정 연상 감점 — 미학 점수가 쓰는 값과 같다.
    /// <list type="number">
    /// <item>한 음절(high·medium·조합 패턴·동음·형태소 한 음절 패턴)은 이름(성 제외)에만 건다. 같은 음절은 목록 가운데 가장 큰 값 하나만.</item>
    /// <item>여러 음절 낱말(부정 용언·구)은 성+이름에서 찾되 <see cref="MorphemeAnalyzer.CountsAt"/> 규칙으로 —
    ///   성 안에만 있으면 세지 않고, 성과 이름 경계에 걸치면 세 음절 이상이거나 성+이름 전체가 그 낱말일 때만.
    ///   형태소 가운데 규칙이 지어 내는 꼴(어근+어미·어근+해/지/되/한/할·특정 패턴)은 이름 안에서만, 성+이름 낱말 표(박하다·허한·최악)만 경계에서
    ///   (<see cref="MorphemeAnalyzer.FindNegativeMorphemes"/> — 외자 허은·허인·허다가 지어 낸 꼴 '허은'·'허다'로 깎이던 것).</item>
    /// <item>자리가 겹친 항목(죽 + 죽음, 허해 + 허해진)은 가장 큰 값 하나만 센다 — 같은 연상을 두 번 깎지 않는다.</item>
    /// </list>
    /// </summary>
    public static NegativePenaltyResult EvaluateNegativePatterns(string? lastName, string name)
        => EvaluateNegativePatterns(NegativePatternLoader.Data, lastName, name);

    private static NegativePenaltyResult EvaluateNegativePatterns(NegativePatternLoader.NegativePatternData p, string? lastName, string name)
    {
        var surname = lastName ?? string.Empty;
        name ??= string.Empty;
        var hits = new List<NegativePenaltyHit>();
        if (name.Length == 0) return new NegativePenaltyResult(0, hits);
        var full = surname + name;
        int s = surname.Length;

        // A. 한 음절 — 이름에만, 음절마다 목록 가운데 가장 큰 값 하나(자리는 처음 나온 곳)
        var syllables = new Dictionary<string, (int Points, int Position, string? Meaning)>(StringComparer.Ordinal);
        void Syllable(string syl, int position, int points, string? meaning)
        {
            if (syllables.TryGetValue(syl, out var cur))
                syllables[syl] = (Math.Max(cur.Points, points), cur.Position, cur.Meaning ?? meaning);
            else
                syllables[syl] = (points, position, meaning);
        }
        for (int i = 0; i < name.Length; i++)
        {
            var syl = name[i].ToString();
            if (p.HighPenaltySyllables.Contains(syl)) Syllable(syl, i, HighPenaltySyllablePoints, null);
            if (p.MediumPenaltySyllables.Contains(syl)) Syllable(syl, i, MediumPenaltySyllablePoints, null);
            foreach (var h in p.HomophoneNegative)
                if (string.Equals(h.Sound, syl, StringComparison.Ordinal))
                    Syllable(syl, i, h.Penalty, h.NegativeMeanings.FirstOrDefault());
            foreach (var c in p.NegativeCombinations)
                if (SingleSyllablePatternAt(c.Pattern, name, i, bareMeansContains: true))
                    Syllable(syl, i, c.Penalty, null);
            foreach (var m in p.MorphemePatterns)
                if (SingleSyllablePatternAt(m.Pattern, name, i, bareMeansContains: false))
                    Syllable(syl, i, m.Penalty, null);
        }
        foreach (var (syl, v) in syllables)
            hits.Add(new NegativePenaltyHit(s + v.Position, 1, v.Points,
                v.Meaning != null ? $"부정 연상 감점 — 이름의 '{syl}' 음절({v.Meaning} 연상)" : $"부정 연상 감점 — 이름의 '{syl}' 음절"));

        // A-2. 여러 음절에 걸친 와일드카드 패턴(허*해*·*추*광·허*추*) — 이름에만, 자리는 이름 전체
        foreach (var c in p.NegativeCombinations)
            if (WildcardCore(c.Pattern).Length >= 2 && MatchesPattern(name, c.Pattern))
                hits.Add(new NegativePenaltyHit(s, name.Length, c.Penalty, $"부정 연상 감점 — {c.Description}"));
        foreach (var m in p.MorphemePatterns)
            if (WildcardCore(m.Pattern).Length >= 2 && MorphemeAnalyzer.MatchesMorphemePattern(name, m.Pattern))
                hits.Add(new NegativePenaltyHit(s, name.Length, m.Penalty, $"부정 연상 감점 — {m.Description}"));

        // B. 여러 음절 낱말 — 부정 용언(25)·부정 구(20)
        void Word(string word, int points)
        {
            if (word.Length < 2) return;
            foreach (var at in MorphemeAnalyzer.OrdinalIndexes(full, word))
                if (MorphemeAnalyzer.CountsAt(full.Length, s, at, word.Length))
                    hits.Add(new NegativePenaltyHit(at, word.Length, points, WordNote(s, at, word)));
        }
        foreach (var w in p.NegativeVerbsAndAdjectives) Word(w, NegativeVerbPenalty);
        foreach (var w in p.NegativePhrases) Word(w, NegativePhrasePenalty);

        // C. 형태소 — 어근 바로 뒤 어미(30)·어근+해/지/되/한/할(25)·특정 패턴(20)·성+이름이 이루는 낱말(20)
        foreach (var h in MorphemeAnalyzer.FindNegativeMorphemes(surname, name))
        {
            int points = h.Kind switch
            {
                MorphemeAnalyzer.HitKind.VerbOrAdjectiveForm => VerbOrAdjectiveFormPenalty,
                MorphemeAnalyzer.HitKind.NegativeMorphemeCombination => NegativeMorphemeCombinationPenalty,
                MorphemeAnalyzer.HitKind.SpecificPattern => SpecificPatternPenalty,
                _ => SurnameNameAssociationPenalty,
            };
            // 성+이름 낱말은 이름이 그 꼴에서 끝나면 그 꼴(이상한·박한), 이어지면 연상 낱말(이상하 + 윤 → 이상하다)
            var shown = h.Kind == MorphemeAnalyzer.HitKind.SurnameName && h.Length != full.Length ? h.Evoked : h.Word;
            hits.Add(new NegativePenaltyHit(h.Start, h.Length, points, WordNote(s, h.Start, shown)));
        }

        // D. 겹친 자리는 한 무리로 — 무리마다 가장 큰 값 하나(같으면 긴 쪽, 그다음 문장 순)
        var ordered = hits.OrderBy(h => h.Start).ThenByDescending(h => h.Length).ToList();
        var counted = new List<NegativePenaltyHit>();
        int k = 0;
        while (k < ordered.Count)
        {
            var best = ordered[k];
            int end = best.Start + best.Length;
            int j = k + 1;
            while (j < ordered.Count && ordered[j].Start < end)
            {
                var cand = ordered[j];
                end = Math.Max(end, cand.Start + cand.Length);
                if (cand.Points > best.Points
                    || (cand.Points == best.Points && cand.Length > best.Length)
                    || (cand.Points == best.Points && cand.Length == best.Length && string.CompareOrdinal(cand.Note, best.Note) < 0))
                    best = cand;
                j++;
            }
            counted.Add(best);
            k = j;
        }

        return new NegativePenaltyResult(Math.Min(NegativePatternCap, counted.Sum(h => h.Points)), counted);
    }

    /// <summary>낱말 감점 노트 — 이름 안이면 '이름 속', 성과 이름 경계에 걸치면 '성씨+이름이 … 읽힘'.</summary>
    private static string WordNote(int surnameLength, int start, string shown)
        => start >= surnameLength
            ? $"부정 연상 감점 — 이름 속 '{shown}'"
            : $"부정 연상 감점 — 성씨+이름이 '{shown}'{KoreanUtils.EuroRo(shown)} 읽힘";

    /// <summary>와일드카드 패턴에서 '*' 를 뺀 글자.</summary>
    private static string WildcardCore(string pattern) => (pattern ?? string.Empty).Replace("*", string.Empty, StringComparison.Ordinal);

    /// <summary>
    /// 한 음절 와일드카드 패턴('추*' 이름 첫 음절 · '*추' 끝 음절 · '*망*' 어디든)이 이름의 i 번째 음절에 걸리는지.
    /// 별표 없는 패턴은 조합 목록이면 어디든(옛 Contains), 형태소 목록이면 외자 이름 전체(옛 정규식 ^X$).
    /// </summary>
    private static bool SingleSyllablePatternAt(string pattern, string name, int i, bool bareMeansContains)
    {
        if (string.IsNullOrEmpty(pattern)) return false;
        var core = WildcardCore(pattern);
        if (core.Length != 1 || name[i] != core[0]) return false;
        bool starAtStart = pattern[0] == '*', starAtEnd = pattern[^1] == '*';
        if (!starAtStart && !starAtEnd) return bareMeansContains || name.Length == 1;
        if (!starAtStart && i != 0) return false;
        if (!starAtEnd && i != name.Length - 1) return false;
        return true;
    }

    /// <summary>
    /// 특이 성씨(복성, 희귀성)와 이름의 리듬 조화 평가 — 0 이 아니면 '성씨 리듬 보정' 노트 한 줄(표의 같은 이름 행과 짝).
    /// </summary>
    private static int EvaluateUnusualSurnameRhythm(string lastName, string firstName, List<string> notes)
    {
        var surnameInfo = SurnameData.GetInfo(lastName);
        int bonus = 0;
        var reasons = new List<string>();
        var fullLength = lastName.Length + firstName.Length;

        if (surnameInfo.Type == SurnameData.SurnameType.TwoChar)
        {
            if (fullLength == 3) { bonus += 10; reasons.Add("복성 + 외자 이름(세 글자)"); }
            else if (fullLength == 4) { bonus += 5; reasons.Add("복성 + 두 글자 이름(네 글자)"); }
            // 수는 다른 줄('두 글자 이름(네 글자)')처럼 한글 수사로 — 옛 줄만 '3글자 이름(5글자 …)'이라 같은 표에서 표기가 섞였다(2026-12-01)
            else if (fullLength >= 5) { bonus -= 10; reasons.Add($"복성 + {CountWord(firstName.Length)} 글자 이름({CountWord(fullLength)} 글자 — 길어서 감점)"); }

            if (surnameInfo.HasFinalConsonant && firstName.Length > 0)
            {
                var firstNameChar = firstName[0];
                if (firstNameChar >= 0xAC00 && firstNameChar <= 0xD7A3)
                {
                    var code = firstNameChar - 0xAC00;
                    var leadIndex = code / (21 * 28);
                    if (leadIndex == 11) { bonus += 5; reasons.Add("받침 있는 복성 뒤 'ㅇ' 첫소리(소리가 이어짐)"); }
                }
            }
        }
        else if (surnameInfo.Type == SurnameData.SurnameType.Rare)
        {
            if (fullLength == 3) { bonus += 5; reasons.Add("흔하지 않은 성씨 + 두 글자 이름(세 글자)"); }
        }

        if (bonus != 0)
            notes.Add($"성씨 리듬 보정 {(bonus > 0 ? "+" : "")}{bonus} — {string.Join(" · ", reasons)}");
        return bonus;
    }

    /// <summary>글자 수를 세는 말(한 글자·두 글자 … 열 글자). 그보다 크면 숫자 — 이름 입력은 그렇게 길지 않다.</summary>
    internal static string CountWord(int n) => n switch
    {
        1 => "한", 2 => "두", 3 => "세", 4 => "네", 5 => "다섯",
        6 => "여섯", 7 => "일곱", 8 => "여덟", 9 => "아홉", 10 => "열",
        _ => n.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// 패턴 매칭 (간단한 와일드카드 지원) — 글자 그대로(서수) 견준다. 옛 StartsWith·EndsWith 는 문화권 비교라 '추*' 가 충현·충민('충'이 'ㅊㅜ'로 시작)에,
    /// '허*' 가 헌우·헌재에 걸렸다(/name 14명 pn 15 — 2026-11-27 negative-pattern-culture-compare).
    /// </summary>
    private static bool MatchesPattern(string text, string pattern)
    {
        if (pattern.EndsWith('*'))
        {
            return text.StartsWith(pattern.TrimEnd('*'), StringComparison.Ordinal);
        }
        else if (pattern.StartsWith('*'))
        {
            return text.EndsWith(pattern.TrimStart('*'), StringComparison.Ordinal);
        }
        else
        {
            return text.Contains(pattern, StringComparison.Ordinal);
        }
    }
}
