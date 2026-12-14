using System.Text;
using NameForm.Application.Engines.Data;

namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 한글 처리 유틸리티
/// </summary>
public static class KoreanUtils
{
    private const int BaseCode = 0xAC00; // '가'
    private const int InitialBase = 0x1100; // 'ㄱ'
    private const int VowelBase = 0x1161; // 'ㅏ'
    private const int FinalBase = 0x11A7; // 'ㄱ' (받침)

    // 초성 리스트
    private static readonly string[] Initials = { "ㄱ", "ㄲ", "ㄴ", "ㄷ", "ㄸ", "ㄹ", "ㅁ", "ㅂ", "ㅃ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅉ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };

    // 중성 리스트
    private static readonly string[] Vowels = { "ㅏ", "ㅐ", "ㅑ", "ㅒ", "ㅓ", "ㅔ", "ㅕ", "ㅖ", "ㅗ", "ㅘ", "ㅙ", "ㅚ", "ㅛ", "ㅜ", "ㅝ", "ㅞ", "ㅟ", "ㅠ", "ㅡ", "ㅢ", "ㅣ" };

    // 종성 리스트 (받침)
    private static readonly string[] Finals = { "", "ㄱ", "ㄲ", "ㄳ", "ㄴ", "ㄵ", "ㄶ", "ㄷ", "ㄹ", "ㄺ", "ㄻ", "ㄼ", "ㄽ", "ㄾ", "ㄿ", "ㅀ", "ㅁ", "ㅂ", "ㅄ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };

    /// <summary>
    /// 한글 음절을 초성, 중성, 종성으로 분해
    /// </summary>
    public static (string initial, string vowel, string final) Decompose(char syllable)
    {
        if (syllable < BaseCode || syllable > BaseCode + 11171)
        {
            return ("", "", "");
        }

        int code = syllable - BaseCode;
        int initialIndex = code / (21 * 28);
        int vowelIndex = (code % (21 * 28)) / 28;
        int finalIndex = code % 28;

        return (
            Initials[initialIndex],
            Vowels[vowelIndex],
            finalIndex > 0 ? Finals[finalIndex] : ""
        );
    }

    /// <summary>
    /// 받침이 있는지 확인
    /// </summary>
    public static bool HasFinalConsonant(char syllable)
    {
        if (syllable < BaseCode || syllable > BaseCode + 11171)
        {
            return false;
        }

        int code = syllable - BaseCode;
        int finalIndex = code % 28;
        return finalIndex > 0;
    }

    /// <summary>
    /// 받침 개수 계산
    /// </summary>
    public static int CountFinalConsonants(string text)
    {
        return text.Count(HasFinalConsonant);
    }

    /// <summary>
    /// 받침 연음(표준 발음법 제13·14항, ㅎ 받침은 제12항 4) — 받침(ㅇ 제외) 뒤에 첫소리 ㅇ 음절이 오면 받침을 그 첫소리로 옮긴 소리 글자를 돌려준다
    /// (박애새 → 바개새, 김우식 → 기무식, 함아름 → 하마름, 변솔이 → 변소리). ㅎ 받침은 떨어지고(좋아 → 조아), 겹받침은 뒤 자음만 옮긴다(닭이 → 달기 —
    /// ㄶ·ㅀ 은 뒤 ㅎ 이 떨어져 앞 자음이 옮는다: 않아 → 아나). 왼쪽부터 한 번 훑으므로 받침을 받은 음절의 제 받침도 다음 음절로 옮는다(김일연 → 기미련).
    /// 받침 대표음·경음화·비음화·구개음화(ㄷ·ㅌ + 이)·ㄴ 첨가·ㅎ 첫소리 약화는 하지 않는다 — 성 경계 금칙어의 소리 대조(<see cref="ForbiddenWordData.ForbiddenAcrossSurname"/>)와
    /// 성 경계 표의 소리 항목(<see cref="SurnameBoundaryData.BoundaryWord.BySound"/>)이 쓰는 좁은 규칙이다(2026-12-08 사용자 결정 9-3).
    /// 한글 음절이 아닌 글자는 그대로 두고 그 앞뒤로 잇지 않는다. 글자 수는 늘 같다(같은 자리 = 같은 음절).
    /// </summary>
    public static string Liaison(string text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        var cs = text.ToCharArray();
        for (int i = 0; i + 1 < cs.Length; i++)
        {
            int a = cs[i] - BaseCode, b = cs[i + 1] - BaseCode;
            if (a < 0 || a > 11171 || b < 0 || b > 11171) continue;
            int tail = a % 28;
            if (b / 588 != OnsetIeung) continue;            // 다음 음절 첫소리가 ㅇ 이 아니면 그대로
            var (keep, move) = LiaisonOfFinal[tail];
            if (keep == tail) continue;                     // 받침 없음·ㅇ 받침
            cs[i] = (char)(BaseCode + a - tail + keep);
            if (move >= 0) cs[i + 1] = (char)(BaseCode + move * 588 + b % 588);
        }
        return new string(cs);
    }

    /// <summary>첫소리 ㅇ 의 초성 번호(<see cref="Initials"/>).</summary>
    private const int OnsetIeung = 11;

    /// <summary>
    /// 받침 번호(<see cref="Finals"/>) → 연음 뒤 (남는 받침 번호, 다음 음절로 옮는 첫소리 번호 — -1 이면 떨어짐).
    /// 받침 없음·ㅇ 은 그대로(남는 받침 = 자기). 홑받침·ㄲ·ㅆ 은 통째로 옮고, 겹받침은 뒤 자음만(ㄶ·ㅀ 은 ㅎ 이 떨어져 앞 자음이), ㅎ 은 떨어진다.
    /// </summary>
    private static readonly (int keep, int move)[] LiaisonOfFinal =
    {
        (0, -1),   // 없음
        (0, 0),    // ㄱ → ㄱ
        (0, 1),    // ㄲ → ㄲ
        (1, 9),    // ㄳ → ㄱ 남고 ㅅ
        (0, 2),    // ㄴ → ㄴ
        (4, 12),   // ㄵ → ㄴ 남고 ㅈ
        (0, 2),    // ㄶ → ㅎ 떨어지고 ㄴ
        (0, 3),    // ㄷ → ㄷ
        (0, 5),    // ㄹ → ㄹ
        (8, 0),    // ㄺ → ㄹ 남고 ㄱ
        (8, 6),    // ㄻ → ㄹ 남고 ㅁ
        (8, 7),    // ㄼ → ㄹ 남고 ㅂ
        (8, 9),    // ㄽ → ㄹ 남고 ㅅ
        (8, 16),   // ㄾ → ㄹ 남고 ㅌ
        (8, 17),   // ㄿ → ㄹ 남고 ㅍ
        (0, 5),    // ㅀ → ㅎ 떨어지고 ㄹ
        (0, 6),    // ㅁ → ㅁ
        (0, 7),    // ㅂ → ㅂ
        (17, 9),   // ㅄ → ㅂ 남고 ㅅ
        (0, 9),    // ㅅ → ㅅ
        (0, 10),   // ㅆ → ㅆ
        (21, -1),  // ㅇ — 옮지 않는다
        (0, 12),   // ㅈ → ㅈ
        (0, 14),   // ㅊ → ㅊ
        (0, 15),   // ㅋ → ㅋ
        (0, 16),   // ㅌ → ㅌ
        (0, 17),   // ㅍ → ㅍ
        (0, -1),   // ㅎ — 떨어진다
    };

    // ─── 한국어 조사 선택 (받침 유/무에 따른 자동 매핑) ──────────────────
    // 사용: $"{name}{Particle.Eun(name)} 좋은 이름" → "허는 좋은 이름" / "박은 좋은 이름"

    /// <summary>주어 조사: 받침있음→"은", 받침없음→"는".</summary>
    public static string EunNeun(string word)
        => HasBatchimLastChar(word) ? "은" : "는";

    /// <summary>주격 조사: 받침있음→"이", 받침없음→"가".</summary>
    public static string IGa(string word)
        => HasBatchimLastChar(word) ? "이" : "가";

    /// <summary>목적격 조사: 받침있음→"을", 받침없음→"를".</summary>
    public static string EulReul(string word)
        => HasBatchimLastChar(word) ? "을" : "를";

    /// <summary>접속 조사: 받침있음→"과", 받침없음→"와".</summary>
    public static string GwaWa(string word)
        => HasBatchimLastChar(word) ? "과" : "와";

    /// <summary>도구격 조사: 받침있음(ㄹ 제외)→"으로", 받침없음/ㄹ받침→"로".</summary>
    public static string EuroRo(string word)
    {
        if (string.IsNullOrEmpty(word)) return "로";
        char last = word[^1];
        if (last < BaseCode || last > BaseCode + 11171) return "로";
        int finalIndex = (last - BaseCode) % 28;
        if (finalIndex == 0) return "로";       // 받침 없음
        if (finalIndex == 8) return "로";       // ㄹ 받침
        return "으로";
    }

    /// <summary>
    /// 숫자 뒤 도구격 조사 — 읽는 소리의 끝으로 고른다(2026-12-14): 끝자리 1·2·4·5·7·8·9(일·이·사·오·칠·팔·구)는 "로",
    /// 3·6(삼·육)과 0으로 끝나는 수(영·십·백·천·만)는 "으로". <see cref="EuroRo"/> 는 한글 음절만 보고 숫자에는 늘 "로"를 준다.
    /// </summary>
    public static string EuroRoAfterNumber(long n)
    {
        long d = Math.Abs(n) % 10;
        return d is 0 or 3 or 6 ? "으로" : "로";
    }

    private static bool HasBatchimLastChar(string word)
    {
        if (string.IsNullOrEmpty(word)) return false;
        return HasFinalConsonant(word[^1]);
    }

    /// <summary>
    /// 조사를 고를 기준 말 — 괄호 앞 본어. "목(木)" → "목", "신강(身强)" → "신강".
    /// 위 조사 함수는 마지막 글자로 판정하므로 "목(木)"을 그대로 넘기면 ')'를 받침 없음으로 보고
    /// "목(木)가"가 된다(용신 사유 실측). 괄호로 시작하거나 괄호가 없으면 원문 그대로.
    /// 사용: $"{label}{KoreanUtils.IGa(KoreanUtils.JosaBase(label))}"
    /// </summary>
    public static string JosaBase(string word)
    {
        if (string.IsNullOrEmpty(word)) return word ?? string.Empty;
        int open = word.IndexOf('(');
        return open > 0 ? word[..open].TrimEnd() : word;
    }

    /// <summary>
    /// 발음 난이도 평가 (받침이 적을수록 쉬움)
    /// </summary>
    public static int EvaluatePronunciationDifficulty(string name)
    {
        int finalCount = CountFinalConsonants(name);
        int syllableCount = name.Length;

        // 받침이 없으면 가점, 많으면 감점
        int score = 100;
        score -= finalCount * 10; // 받침 하나당 10점 감점
        score -= (syllableCount - 2) * 5; // 2음절 기준, 벗어나면 감점

        return Math.Max(0, Math.Min(100, score));
    }

    /// <summary>
    /// 자음-모음 전환 리듬 평가 (강화된 버전) — 70 에서 음절 경계마다 <see cref="RhythmBoundaries"/> 의 가감을 더한다(0~100).
    /// 외자는 늘 50. 결과지 풀이 문장(ScoreExplain.Rhythm)이 같은 경계 목록을 읽는다(2026-12-08 — 점수는 그대로).
    /// </summary>
    public static int EvaluateRhythm(string name)
    {
        if (name.Length < 2) return 50;

        int score = 70;
        foreach (var b in RhythmBoundaries(name))
            score += b.Delta;

        return Math.Max(0, Math.Min(100, score));
    }

    /// <summary>리듬 점수가 음절 경계 하나에서 본 것 — <see cref="RhythmBoundaries"/></summary>
    /// <param name="Index">앞 음절의 자리(0부터)</param>
    /// <param name="SameInitial">두 음절이 같은 첫소리(ㅇ 제외)로 시작 — 감점</param>
    /// <param name="StrongPlosives">두 첫소리가 모두 딱딱한 첫소리(negative_phonetic_patterns.json strong_plosives) — 감점</param>
    /// <param name="SmoothJoin">앞 음절에 받침이 없고 뒤 첫소리가 ㅇ 이 아님 — 가점 5</param>
    /// <param name="PrevInitial">앞 음절의 첫소리 자모</param>
    /// <param name="PrevFinal">앞 음절의 받침 자모(없으면 빈 문자열)</param>
    /// <param name="NextInitial">뒤 음절의 첫소리 자모</param>
    /// <param name="Delta">이 경계의 원점수 가감 합</param>
    public readonly record struct RhythmBoundary(
        int Index, bool SameInitial, bool StrongPlosives, bool SmoothJoin,
        string PrevInitial, string PrevFinal, string NextInitial, int Delta);

    /// <summary>
    /// 리듬 점수의 음절 경계별 판정 — <see cref="EvaluateRhythm"/> 이 이 목록의 Delta 를 더한다(둘이 갈라지지 않게 한 곳).
    /// 같은 첫소리 반복(ㅇ 제외)·딱딱한 첫소리 연속은 감점(값은 negative_phonetic_patterns.json), 받침 없는 음절 뒤에 ㅇ 아닌 첫소리가 오면 +5.
    /// </summary>
    public static List<RhythmBoundary> RhythmBoundaries(string name)
    {
        var list = new List<RhythmBoundary>();
        if (name.Length < 2) return list;
        var patterns = NegativePatternLoader.Data;

        for (int i = 0; i < name.Length - 1; i++)
        {
            var (init1, _, final1) = Decompose(name[i]);
            var (init2, _, _) = Decompose(name[i + 1]);

            int delta = 0;
            // 같은 자음 반복은 감점 (기존)
            bool same = init1 == init2 && init1 != "ㅇ";
            if (same) delta -= patterns.SameConsonantRepetitionPenalty;

            // 강한 파열음 연속 체크
            bool plosive = patterns.StrongPlosives.Contains(init1) && patterns.StrongPlosives.Contains(init2);
            if (plosive) delta -= patterns.ConsecutiveStrongPlosivesPenalty;

            // 자연스러운 전환은 가점
            bool smooth = final1 == "" && init2 != "ㅇ";
            if (smooth) delta += 5;

            list.Add(new RhythmBoundary(i, same, plosive, smooth, init1, final1, init2, delta));
        }
        return list;
    }

    /// <summary>
    /// <see cref="EvaluateRhythm"/> 이 그 음절 수의 이름에 줄 수 있는 가장 높은 원점수 — 70 에서 음절 경계마다 +5(외자는 늘 50).
    /// 2음절 75·3음절 80·4음절 85(미학 리듬 행 ×0.25 → 18·20·21, 외자 12). 미학 표의 막대 만점을 이 값으로 그린다
    /// (2026-11-27 결정 B — 점수는 그대로, 옛 화면은 /25 로 그려 가장 좋은 2음절 이름도 72% 에서 멈췄다).
    /// </summary>
    public static int RhythmMaxRaw(int syllableCount)
    {
        if (syllableCount < 2) return 50;
        return Math.Min(100, 70 + 5 * (syllableCount - 1));
    }

    /// <summary>
    /// 강한 파열음 연속 체크
    /// </summary>
    public static bool HasConsecutiveStrongPlosives(string name)
    {
        if (name.Length < 2) return false;
        
        var patterns = NegativePatternLoader.Data;
        var syllables = name.ToCharArray();

        for (int i = 0; i < syllables.Length - 1; i++)
        {
            var (init1, _, _) = Decompose(syllables[i]);
            var (init2, _, _) = Decompose(syllables[i + 1]);

            if (patterns.StrongPlosives.Contains(init1) && patterns.StrongPlosives.Contains(init2))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 동일 자음 반복 체크
    /// </summary>
    public static bool HasSameConsonantRepetition(string name)
    {
        if (name.Length < 2) return false;
        
        var syllables = name.ToCharArray();

        for (int i = 0; i < syllables.Length - 1; i++)
        {
            var (init1, _, _) = Decompose(syllables[i]);
            var (init2, _, _) = Decompose(syllables[i + 1]);

            if (init1 == init2 && init1 != "ㅇ")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 한글을 한자로 변환 (간단한 매핑, 실제로는 더 정교한 로직 필요)
    /// </summary>
    public static string? ConvertToHanja(string koreanName)
    {
        // 실제로는 한자 사전을 통해 변환해야 함
        // 여기서는 간단한 예시만 제공
        var sb = new StringBuilder();
        foreach (char c in koreanName)
        {
            // 실제 구현 시 HanjaData에서 매핑 찾기
            sb.Append(c);
        }
        return sb.ToString();
    }

    // ── 음령오행 (音靈五行) ────────────────────────────────────────
    // 초성 기준 오행 분류 (성명학 전통 기준)
    // ㄱ,ㄲ,ㅋ       → 木
    // ㄴ,ㄷ,ㄸ,ㄹ,ㅌ → 火
    // ㅇ,ㅎ           → 土
    // ㅅ,ㅆ,ㅈ,ㅉ,ㅊ → 金
    // ㅁ,ㅂ,ㅃ,ㅍ    → 水
    private static readonly Dictionary<string, string> InitialToEumryeong = new()
    {
        ["ㄱ"] = "木", ["ㄲ"] = "木", ["ㅋ"] = "木",
        ["ㄴ"] = "火", ["ㄷ"] = "火", ["ㄸ"] = "火", ["ㄹ"] = "火", ["ㅌ"] = "火",
        ["ㅇ"] = "土", ["ㅎ"] = "土",
        ["ㅅ"] = "金", ["ㅆ"] = "金", ["ㅈ"] = "金", ["ㅉ"] = "金", ["ㅊ"] = "金",
        ["ㅁ"] = "水", ["ㅂ"] = "水", ["ㅃ"] = "水", ["ㅍ"] = "水",
    };

    /// <summary>
    /// 한 음절의 초성 기반 음령오행 반환. 한글이 아니면 null.
    /// </summary>
    public static string? GetEumryeongFiveElement(char syllable)
    {
        var (initial, _, _) = Decompose(syllable);
        if (string.IsNullOrEmpty(initial)) return null;
        return InitialToEumryeong.TryGetValue(initial, out var elem) ? elem : null;
    }

    /// <summary>
    /// 이름 전체의 음령오행 목록 반환 (음절 순서대로).
    /// </summary>
    public static List<string?> GetNameEumryeongFiveElements(string name)
        => name.Select(c => GetEumryeongFiveElement(c)).ToList();

    /// <summary>
    /// 이름에서 특정 오행과 일치하는 음령오행 음절이 있는지 확인.
    /// </summary>
    public static bool HasEumryeongMatch(string name, string fiveElement)
        => name.Any(c => GetEumryeongFiveElement(c) == fiveElement);

    /// <summary>
    /// 음령오행 사슬을 이룰 글자 — 성씨의 마지막 글자 + 이름(성씨가 없으면 이름만). 조화 발음오행 점수(HarmonyEngine)와 설명 줄
    /// (ExplanationEngine 강점·참고·추천 이유)이 함께 쓰는 사슬의 시작이다(2026-12-08 사용자 결정 10-2).
    /// 복성(제갈·황보·사공·서문)의 성씨 안 쌍은 어떤 이름을 지어도 같은 값이라 세지 않는다 — 옛 사슬(성 전체 + 이름)은 제갈·황보·사공 이름마다
    /// '상극 — 金(ㅈ) ✕ 木(ㄱ)' 꼴을, 서문은 거의 모든 이름에 '상생 — 金(ㅅ) → 水(ㅁ)'을 달고 점수에도 넣었다. 외자 성은 옛 사슬과 같다.
    /// 쌍둥이(TwinNameEngine.NameScore)·희귀 성씨(RareSurnameEngine.BoundaryTerms)의 성 ↔ 이름 첫 글자 음령오행도 성씨 끝 글자에서 시작한다(같은 규칙).
    /// </summary>
    public static string EumryeongChain(string? lastName, string name)
        => string.IsNullOrEmpty(lastName) ? name : lastName[^1] + name;

    /// <summary>음령오행 두 소리(앞 → 뒤)의 관계. <see cref="GetEumryeongRelation"/> 참고.</summary>
    public enum EumryeongRelation
    {
        /// <summary>한쪽 오행을 모름(한글 음절이 아님) — 조화 점수 60</summary>
        Unknown,
        /// <summary>같은 오행(비화) — 조화 점수 65</summary>
        Same,
        /// <summary>앞이 뒤를 낳는 정방향 상생(木→火) — 조화 점수 100</summary>
        Generating,
        /// <summary>앞이 뒤를 이기는 정방향 상극(木→土) — 조화 점수 20</summary>
        Overcoming,
        /// <summary>그 밖(뒤가 앞을 낳거나 이기는 역방향 포함) — 조화 점수 55</summary>
        Unrelated,
    }

    private static readonly Dictionary<string, string> EumryeongGenerates = new()
    {
        ["木"] = "火", ["火"] = "土", ["土"] = "金", ["金"] = "水", ["水"] = "木"
    };
    private static readonly Dictionary<string, string> EumryeongOvercomes = new()
    {
        ["木"] = "土", ["土"] = "水", ["水"] = "火", ["火"] = "金", ["金"] = "木"
    };

    /// <summary>
    /// 음령오행 앞 → 뒤 관계 — 조화 발음오행 점수(HarmonyEngine)와 설명 문장(ExplanationEngine 강점·참고)이 함께 쓰는 판정(2026-11-27).
    /// 정방향만 상생·상극으로 본다. 뒤가 앞을 낳는 역방향(서윤 金 → 土 — 土가 金을 낳는다)은 점수에서 '그 밖'(55 — 같은 오행 65 보다 낮다)이라
    /// 문장도 상생으로 쓰지 않는다. 옛 설명 문장은 역방향도 '상생 … 역방향'(강점)·'상극'(참고)으로 써서 낮은 발음오행 점수와 함께 떴다.
    /// 역상생을 길하게 볼지(점수까지 바꿀지)는 정하지 않았다 — 바꾸면 이 함수와 HarmonyEngine 배점을 함께 고친다.
    /// </summary>
    public static EumryeongRelation GetEumryeongRelation(string? from, string? to)
    {
        if (from == null || to == null) return EumryeongRelation.Unknown;
        if (from == to) return EumryeongRelation.Same;
        if (EumryeongGenerates.TryGetValue(from, out var next) && next == to) return EumryeongRelation.Generating;
        if (EumryeongOvercomes.TryGetValue(from, out var target) && target == to) return EumryeongRelation.Overcoming;
        return EumryeongRelation.Unrelated;
    }

    /// <summary>
    /// 음절 길이 평가 (2음절이 이상적)
    /// </summary>
    public static int EvaluateLength(string name)
    {
        int length = name.Length;

        if (length == 2) return 100; // 2음절이 최적
        if (length == 1) return 40;  // 1음절은 너무 짧음
        if (length == 3) return 60;  // 3음절은 약간 길음
        return 30; // 4음절 이상은 감점
    }

    // ── 2026-04-21 옵션 C Phase 1-d: 음운 하드필터 + 특성 노출 ──────────
    // 설계 철학:
    //   (1) 하드필터: 현대 한국 이름에 존재하지 않는 조합을 생성 단계에서 배제
    //   (2) 특성 노출: 드물거나 눈에 띄는 조합은 점수 영향 없이 Explanation 정보로만 제공
    //   (3) 감점 없음 — 음운 위반으로 이름 점수를 낮추면 '특이한 좋은 이름'도 배제됨
    // 평가 범위: 성씨 포함 전체. 엔진 목적이 '성씨와 어울리는 이름 추천'이므로.

    /// <summary>
    /// 이름 전체에서 음운적으로 차단된(하드 필터에 걸리는) 조합이 있는지 판정.
    /// 현재 하드필터는 phonology-joint.json의 동일자음중복(박박/밥보/맛다)만 포함.
    /// </summary>
    /// <param name="fullName">성씨 포함 또는 이름만, 한글 문자열.</param>
    /// <returns>차단된 조합이 하나라도 있으면 true.</returns>
    public static bool IsPhonologicallyBlocked(string fullName)
    {
        if (string.IsNullOrEmpty(fullName) || fullName.Length < 2) return false;

        for (int i = 0; i < fullName.Length - 1; i++)
        {
            var (_, _, final1) = Decompose(fullName[i]);
            var (initial2, _, _) = Decompose(fullName[i + 1]);

            if (string.IsNullOrEmpty(final1) || string.IsNullOrEmpty(initial2)) continue;

            if (PhonologyJointLoader.IsJointBlocked(final1, initial2))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 이름 전체의 음운 특성(설명)을 리스트로 반환. 점수 영향 없이 Explanation 용도.
    /// Joint 특성(받침+초성 조합) + Vowel 특성(모음 시퀀스) 모두 포함.
    /// </summary>
    /// <param name="fullName">성씨 포함 또는 이름만, 한글 문자열.</param>
    /// <returns>특성 노트 목록. 특성이 없으면 빈 리스트. 같은 특성은 처음 경계 하나만(2026-12-08 — 문장이 같아 카드에 두 번 싣지 않는다).</returns>
    /// <remarks>
    /// 2026-12-08 결정 10-1 부터 3글자 엔진만이 아니라 standard(/smart 한자 이름 탭)·순우리말·창의·필수 글자 후보도 성 + 이름 전체로 이 함수를 부른다.
    /// 희귀 성씨는 <see cref="DescribeNamePhonology"/>(이름 안만). 노트는 점수·순서에 쓰지 않는다.
    /// </remarks>
    public static List<PhonologyNote> DescribePhonology(string fullName)
    {
        var notes = new List<PhonologyNote>();
        if (string.IsNullOrEmpty(fullName)) return notes;

        // 1. Joint 특성 — 각 경계 검사
        if (fullName.Length >= 2)
        {
            for (int i = 0; i < fullName.Length - 1; i++)
            {
                var (_, _, final1) = Decompose(fullName[i]);
                var (initial2, _, _) = Decompose(fullName[i + 1]);

                if (string.IsNullOrEmpty(final1) || string.IsNullOrEmpty(initial2)) continue;

                var characteristic = PhonologyJointLoader.GetJointCharacteristic(final1, initial2);
                if (characteristic != null && !notes.Any(n => n.Id == characteristic.Id))
                {
                    notes.Add(new PhonologyNote
                    {
                        Id = characteristic.Id,
                        Name = characteristic.Name,
                        Message = characteristic.ExplanationHint,
                        Position = i
                    });
                }
            }
        }

        // 2. Vowel 특성 — 모음 시퀀스 추출 후 각 특성 trigger 검사
        var vowels = ExtractVowelSequence(fullName);
        if (vowels.Count >= 2)
        {
            foreach (var vc in PhonologyVowelLoader.Characteristics)
            {
                var hit = FindVowelTriggerHit(vowels, vc);
                if (hit != null)
                {
                    var message = vc.ExplanationHint.Replace("{vowel}", hit.Value.vowel);
                    notes.Add(new PhonologyNote
                    {
                        Id = vc.Id,
                        Name = vc.Name,
                        Message = message,
                        Position = hit.Value.position
                    });
                }
            }
        }

        return notes;
    }

    /// <summary>
    /// 이름 안(성씨 ↔ 이름 경계와 성씨가 낀 모음 연속을 뺀)의 음운 노트 — 위치는 성 + 이름 기준(성 길이만큼 민다).
    /// 희귀 성씨 후보 전용(2026-12-08 결정 10-1): 그 엔진은 '발음 분석'·근거 줄이 성씨 경계를 이미 말한다.
    /// </summary>
    public static List<PhonologyNote> DescribeNamePhonology(string? lastName, string name)
    {
        var notes = DescribePhonology(name);
        int shift = lastName?.Length ?? 0;
        foreach (var n in notes) n.Position += shift;
        return notes;
    }

    /// <summary>
    /// 이름의 각 음절 중성(모음)을 순서대로 추출.
    /// 한글이 아닌 문자는 건너뜀.
    /// </summary>
    private static List<string> ExtractVowelSequence(string name)
    {
        var vowels = new List<string>();
        foreach (var ch in name)
        {
            var (_, vowel, _) = Decompose(ch);
            if (!string.IsNullOrEmpty(vowel)) vowels.Add(vowel);
        }
        return vowels;
    }

    /// <summary>
    /// 모음 시퀀스에서 특정 특성의 트리거가 발동하는지 검사.
    /// 발동하면 (매칭된 모음, 시작 위치) 반환. 없으면 null.
    /// </summary>
    private static (string vowel, int position)? FindVowelTriggerHit(
        List<string> vowels, VowelCharacteristic vc)
    {
        int minLen = Math.Max(2, vc.TriggerMinLength);
        if (vowels.Count < minLen) return null;

        switch (vc.TriggerType)
        {
            case "same_vowel_streak":
                // 같은 모음이 minLen번 연속
                for (int i = 0; i <= vowels.Count - minLen; i++)
                {
                    var pivot = vowels[i];
                    bool allSame = true;
                    for (int j = 1; j < minLen; j++)
                    {
                        if (vowels[i + j] != pivot) { allSame = false; break; }
                    }
                    if (allSame) return (pivot, i);
                }
                return null;

            case "neutral_streak":
                // 중성 클래스(ㅣ) 모음이 minLen번 연속
                for (int i = 0; i <= vowels.Count - minLen; i++)
                {
                    bool allNeutral = true;
                    for (int j = 0; j < minLen; j++)
                    {
                        if (PhonologyVowelLoader.ClassifyVowel(vowels[i + j]) != VowelClass.Neutral)
                        {
                            allNeutral = false;
                            break;
                        }
                    }
                    if (allNeutral) return (vowels[i], i);
                }
                return null;

            default:
                return null;
        }
    }
}

/// <summary>
/// 음운 특성 노트 — 점수 영향 없음, UI 표시/Explanation 용도.
/// </summary>
public class PhonologyNote
{
    /// <summary>특성 ID (JSON의 id 필드).</summary>
    public string Id { get; set; } = "";

    /// <summary>특성 이름 (한국어 표시명).</summary>
    public string Name { get; set; } = "";

    /// <summary>사용자 노출 메시지 (explanationHint의 플레이스홀더 치환된 결과).</summary>
    public string Message { get; set; } = "";

    /// <summary>특성이 탐지된 시작 음절 위치 (0-based).</summary>
    public int Position { get; set; }
}
