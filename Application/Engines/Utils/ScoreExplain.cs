using NameForm.Application.Engines.Data;

namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 결과지(/evaluate) 점수 행마다 '왜 이 점수인지'를 한두 문장으로 쓴다(2026-12-08 — 인계 §3 5번, 11/26 PDF 진단 (2) '정상 결과도 숫자와 짧은 꼬리표뿐').
/// 문장은 엔진이 점수를 매기면서 본 값(받침·음절 경계·흔한 이름 단계·오행 가감·획수 합 …)을 그대로 받아 쓴다 — 여기서 점수를 다시 매기지 않는다.
/// 점수 산식은 바꾸지 않았다. 숫자를 적는 문장은 그 행의 점수와 같아야 한다(Tests/ScoreExplain1208Tests 가 격자로 대조).
/// 문구 규칙: 길흉 단정·사람 검수 주장을 쓰지 않고, 기준이 이 사이트의 것임을 밝힌다(81수리·획수 구간은 '옛 작명에서 꺼리는 수'처럼 분류로만).
/// </summary>
public static class ScoreExplain
{
    private static string Q(char c) => $"‘{c}’";
    private static string Q(string s) => $"‘{s}’";

    /// <summary>‘윤’은 · ‘서’는 — 따옴표 안 글자의 받침으로 조사를 고른다</summary>
    private static string QEunNeun(char c) => Q(c) + KoreanUtils.EunNeun(c.ToString());
    private static string QIGa(char c) => Q(c) + KoreanUtils.IGa(c.ToString());

    private static string Count(int n) => n switch
    {
        1 => "하나",
        2 => "둘",
        3 => "셋",
        4 => "넷",
        _ => $"{n}개",
    };

    // ───────────────────────── 미학 ─────────────────────────

    /// <summary>발음 30 — 받침 수(받침마다 원점수 10)와 글자 수(두 글자 기준 글자마다 5 — 외자는 +5, 세 글자부터 −5씩)</summary>
    public static string Pronunciation(string name)
    {
        var finals = new List<string>();
        foreach (char c in name)
        {
            var (_, _, final) = KoreanUtils.Decompose(c);
            if (!string.IsNullOrEmpty(final)) finals.Add($"{Q(c)}의 {final}");
        }

        string text = finals.Count == 0
            ? "받침이 없어 소리가 막힘 없이 이어져요."
            : $"받침은 {string.Join(" · ", finals)}{(finals.Count == 1 ? "" : ",")} {Count(finals.Count)}{(finals.Count == 1 ? "예요" : finals.Count <= 4 ? "이에요" : "예요")}. 받침이 적을수록 발음하기 쉽다고 보고 받침마다 덜어요.";
        if (name.Length >= 3)
            text += " 두 글자보다 길어 조금 더 덜었어요.";
        else if (name.Length == 1)
            text += " 외자는 글자가 하나라 조금 더했어요.";
        return text;
    }

    /// <summary>리듬 — 음절 경계마다 <see cref="KoreanUtils.RhythmBoundaries"/> 의 판정</summary>
    public static string Rhythm(string name, int score, int max)
    {
        if (name.Length < 2)
            return $"외자는 글자 사이에 이어지는 소리가 없어 정해 둔 점수({score}점)로 봐요.";

        var parts = new List<string>();
        bool missedJoin = false;
        foreach (var b in KoreanUtils.RhythmBoundaries(name))
        {
            char a = name[b.Index], n = name[b.Index + 1];
            if (b.SameInitial)
                parts.Add($"{Q(a)}{KoreanUtils.GwaWa(a.ToString())} {Q(n)}{KoreanUtils.IGa(n.ToString())} 같은 첫소리 {b.NextInitial}{JosaJamoEuro(b.NextInitial)} 시작해 덜었어요.");
            if (b.StrongPlosives)
                parts.Add($"{Q(a)}{KoreanUtils.GwaWa(a.ToString())} {Q(n)}{KoreanUtils.IGa(n.ToString())} 모두 딱딱하게 들리는 첫소리({b.PrevInitial}·{b.NextInitial})라 덜었어요.");
            if (b.SmoothJoin)
                parts.Add($"{QEunNeun(a)} 받침 없이 끝나 {Q(n)}의 첫소리로 매끄럽게 이어져요.");
            else
            {
                missedJoin = true;
                parts.Add(b.PrevFinal != ""
                    ? $"{QIGa(a)} 받침({b.PrevFinal})으로 끝나 이어 읽는 가점은 없어요."
                    : $"{Q(a)} 뒤의 {QIGa(n)} 소리 없는 ㅇ으로 시작해 이어 읽는 가점은 없어요.");
            }
        }

        if (missedJoin)
            parts.Add("받침 없는 글자 뒤에 자음 첫소리가 올 때 가점을 줘요.");
        else if (score >= max)
            parts.Add("글자 사이가 모두 매끄럽게 이어져 만점이에요.");
        return string.Join(" ", parts);
    }

    /// <summary>자모 뒤 '(으)로' — 이 사이트 문장에 나오는 첫소리 자모의 이름 끝소리(기역·니은·리을 …)로 고른다</summary>
    private static string JosaJamoEuro(string jamo) => jamo switch
    {
        // 리을은 'ㄹ' 받침이라 '로'
        "ㄹ" => "로",
        // 기역·니은·디귿·미음·비읍·시옷·이응·지읒·치읓·키읔·티읕·피읖·히읗 — 받침이 있어 '으로'
        "ㄱ" or "ㄴ" or "ㄷ" or "ㅁ" or "ㅂ" or "ㅅ" or "ㅇ" or "ㅈ" or "ㅊ" or "ㅋ" or "ㅌ" or "ㅍ" or "ㅎ"
            or "ㄲ" or "ㄸ" or "ㅃ" or "ㅆ" or "ㅉ" => "으로",
        _ => "(으)로",
    };

    /// <summary>음절 15 — 두 글자 100 · 외자 40 · 세 글자 60 · 네 글자 이상 30(×0.15)</summary>
    public static string Syllable(int length, int score) => length switch
    {
        2 => "두 글자 이름이라 만점이에요. 이 기준은 두 글자 이름을 가장 높게 봐요.",
        1 => $"외자는 {score}점이에요. 이 기준은 두 글자 이름(15점)을 가장 높게 봐요.",
        3 => $"세 글자 이름은 {score}점이에요. 이 기준은 두 글자 이름(15점)을 가장 높게 봐요.",
        _ => $"네 글자 이상은 {score}점이에요. 이 기준은 두 글자 이름(15점)을 가장 높게 봐요.",
    };

    /// <summary>세대 중립 단계 — AestheticEngine.EvaluateGenerationalNeutrality 의 판정 순서 그대로</summary>
    public enum NeutralityTier { VeryCommon, Common, OldEnding, ModernEnding, NameLike, PartlyNameLike, RareCombination }

    /// <summary>세대 중립 15 — 단계 문장 + 출생 연도 세대 보정(있으면)</summary>
    public static string Neutrality(string name, NeutralityTier tier, int baseScore, int finalScore, GenerationFitResult? fit)
    {
        char last = name.Length > 0 ? name[^1] : ' ';
        string text = tier switch
        {
            NeutralityTier.VeryCommon => $"이 사이트의 아주 흔한 이름 목록에 있어 {baseScore}점이에요. 이 기준은 한 세대에 몰려 쓰인 흔한 이름일수록 낮게 봐요.",
            NeutralityTier.Common => $"이 사이트의 흔한 이름 목록에 있어 {baseScore}점이에요. 이 기준은 한 세대에 몰려 쓰인 흔한 이름일수록 낮게 봐요.",
            NeutralityTier.OldEnding => $"흔한 이름 목록에는 없지만 끝 글자 {QIGa(last)} 윗세대 이름에 많던 끝 글자라 {baseScore}점이에요.",
            NeutralityTier.ModernEnding => $"흔한 이름 목록에는 없지만 끝 글자 {QIGa(last)} 요즘 이름에 많은 끝 글자라 {baseScore}점이에요.",
            NeutralityTier.NameLike => $"흔한 이름 목록에 없고, 음절이 모두 실제 이름에 흔히 쓰이는 음절이라 {baseScore}점이에요.",
            // 아래 세 문장의 음절 판정은 손으로 고른 목록(NamingPrinciples.EvalNameLikeness)과 견준 것이지 실명 통계가 아니다 — 옛 문장 '실제 이름에 덜 쓰이는 음절'·
            // '실제 이름에서 보기 드문 음절 조합'은 출생 3,152명 아연·6,470명 예림에도 붙었다. 두 글자가 아닌 이름은 음절을 보지 않고 가운데 값을 받는다(2026-12-15)
            NeutralityTier.PartlyNameLike when name.Length != 2 => $"흔한 이름 목록에는 없고, 두 글자 이름이 아니라 음절 목록과는 견주지 않아 {baseScore}점이에요.",
            NeutralityTier.PartlyNameLike => $"흔한 이름 목록에 없지만 이 기준이 이름에 흔한 음절로 꼽지 않는 음절이 있어 {baseScore}점이에요.",
            _ => $"흔한 이름 목록에 없고, 이 기준의 이름 음절 목록에 없는 음절이 있어 {baseScore}점이에요.",
        };

        int delta = finalScore - baseScore;
        if (fit != null && delta != 0)
        {
            if (fit.FitLevel == "timeless")
                text += $" 출생 연도로 보면 어느 세대에나 쓰인 이름이라 {delta}점을 더했어요.";
            else if (fit.FitLevel is "mild_mismatch" or "strong_mismatch")
                text += string.IsNullOrEmpty(fit.PeakDecade)
                    ? $" 출생 연도와 이 이름이 많이 쓰인 때가 떨어져 있어 {-delta}점을 덜었어요."
                    : $" 출생 연도로 보면 {fit.PeakDecade}에 많이 쓰인 이름이라 {-delta}점을 덜었어요.";
        }
        return text;
    }

    /// <summary>
    /// 의미 — 기본 70, 바람을 드러내는 글자마다 −20, 뜻 갈래(자연·덕목·개념) 글자 +20, 고른 톤에 맞는 글자 +10(×0.1).
    /// 고른 한자 한 글자가 아니라 그 음절로 쓸 수 있는 글자 전체를 본다 — 화면 MEANING_SCORE_NOTICE 와 같은 사실.
    /// </summary>
    public static string Meaning(IReadOnlyList<string> wishHits, bool hasCategory, string tone, bool toneMatch)
    {
        var parts = new List<string>
        {
            hasCategory
                ? "이 이름의 소리로 쓸 수 있는 한자 가운데 뜻 갈래(자연·덕목·개념)가 붙은 글자가 있어 가점을 받았어요."
                : "이 이름의 소리로 쓸 수 있는 한자 가운데 뜻 갈래(자연·덕목·개념)가 붙은 글자가 없어 가점은 없어요.",
        };
        if (tone is "soft" or "strong")
        {
            string toneLabel = tone == "soft" ? "부드러운" : "강한";
            parts.Add(toneMatch
                ? $"고른 {toneLabel} 톤에 맞는 글자도 있어 더했어요."
                : $"고른 {toneLabel} 톤에 맞는 글자는 없었어요.");
        }
        if (wishHits.Count > 0)
            parts.Add($"소망을 드러내는 이름에 많은 음절({string.Join("·", wishHits.Select(Q))})이 들어 있어 덜었어요(이 사이트는 소망형 이름을 낮게 봐요).");
        parts.Add("고른 한자 한 글자가 아니라 그 음절로 쓸 수 있는 글자 전체를 봐요.");
        return string.Join(" ", parts);
    }

    /// <summary>톤 보너스 — 톤 소리가 음절 수만큼이면 만점, 하나라도 있으면 절반, 된소리마다 −4</summary>
    public static string? Tone(string tone, int matchCount, int syllableCount, int penaltyCount, int bonus)
    {
        if (tone is not ("soft" or "strong") || bonus == 0 && matchCount == 0 && penaltyCount == 0) return null;
        string sounds = tone == "soft"
            ? "부드러운 소리(첫소리 ㄴ·ㄹ·ㅁ, 모음 ㅏ·ㅗ·ㅜ·ㅡ)"
            : "힘 있는 소리(첫소리 ㄱ·ㄷ·ㅂ·ㅈ)";
        string text = matchCount == 0
            ? $"{sounds}가 없어 가점은 없어요."
            : matchCount >= syllableCount
                ? $"{sounds}가 {matchCount}번 나와 글자 수({syllableCount}) 이상이라 가점을 다 받았어요."
                : $"{sounds}가 {matchCount}번 나와 글자 수({syllableCount})보다 적어 가점을 절반 받았어요.";
        if (penaltyCount > 0)
            text += $" 된소리(ㄲ·ㄸ·ㅃ·ㅆ·ㅉ) 첫소리가 {penaltyCount}번 있어 덜었어요.";
        return text;
    }

    /// <summary>감점 — 항목마다 점수(노트는 어떤 낱말·음절인지를, 이 문장은 얼마인지를 말한다)</summary>
    public static string? Penalty(IReadOnlyList<(string Label, int Points)> items)
    {
        if (items.Count == 0) return null;
        string list = string.Join(" · ", items.Select(i => $"{i.Label} {i.Points}점"));
        return items.Count > 1 ? $"{list}, 모두 {items.Sum(i => i.Points)}점을 덜었어요." : $"{list}을 덜었어요.";
    }

    // ───────────────────────── 조화 ─────────────────────────

    /// <summary>오행 글자 뒤 서술격 — 木 목·金 금(받침) '이에요', 火 화·土 토·水 수 '예요'</summary>
    private static string ElementCopula(string? el) => el is "木" or "金" ? "이에요" : "예요";

    /// <summary>한자와 자원오행 — 書 火 · 倫 火 (오행을 모르는 글자는 뺀다), 마지막 오행</summary>
    public static (string Text, string? LastElement) HanjaElements(IEnumerable<HanjaData.HanjaInfo?> selected)
    {
        var known = selected.Where(h => h != null && !string.IsNullOrEmpty(h.FiveElement)).Select(h => h!).ToList();
        return (string.Join(" · ", known.Select(h => $"{h.Character} {h.FiveElement}")), known.Count > 0 ? known[^1].FiveElement : null);
    }

    /// <summary>
    /// 자원오행 보완 30 — 기준 50 에 가감(용신 +30 · 희신 +12 · 기신 −25 · 부족한 오행 +10 · 많은 오행 −10 · 서로 다른 오행 둘 이상 +10)을 더해 0~100 으로 맞춘 뒤 ×0.3
    /// </summary>
    public static string FiveElement((string Text, string? LastElement) hanja, IReadOnlyList<(string Label, int Delta)> parts, int raw, int score)
    {
        string head = hanja.Text.Length > 0 ? $"이름 한자의 자원오행은 {hanja.Text}{ElementCopula(hanja.LastElement)}. " : "";
        if (parts.Count == 0)
            return head + $"용신·희신이나 사주에 부족한 오행을 채우는 글자가 없어 기준 50 그대로예요 — 30점 만점으로 {score}점이에요.";
        int sum = 50 + parts.Sum(p => p.Delta);
        string chain = string.Join(" ", parts.Select(p => $"{(p.Delta >= 0 ? "+" : "−")} {p.Label} {Math.Abs(p.Delta)}"));
        string clamp = sum != raw ? $"(0~100으로 맞춰 {raw})" : "";
        return head + $"기준 50 {chain} = {sum}{clamp} → 30점 만점으로 {score}점이에요.";
    }

    /// <summary>자원오행 보완을 매기지 못한 때(이름 한자의 오행을 모름 · 사주를 못 구함)</summary>
    public static string FiveElementDefault(bool chartMissing, int score) => chartMissing
        ? $"사주를 계산하지 못해 기본값 {score}점이에요."
        : $"이름 한자의 자원오행을 알 수 없어 기본값 {score}점이에요.";

    /// <summary>FortuneUtils.EvaluateStrokeCount 의 꺼리는 합 — 같은 값(테스트가 대조)</summary>
    public static readonly IReadOnlySet<int> BadStrokeTotals = new HashSet<int> { 4, 9, 14, 19, 22, 28, 34, 40, 44, 54 };

    /// <summary>
    /// 획수 조화 20 — 앞 두 글자 획수 합의 구간(5~15 100 · 16~25 80 · 26~35 60 · 그 밖 40, 꺼리는 합 30 — ×0.2), 획수를 모르는 글자(5획으로 셈)가 있으면 ×0.75
    /// </summary>
    /// <param name="slots">이름 음절마다 (5획으로 채웠나, 그 까닭이 사용자가 '한자 없이'로 비운 칸인가) — 이름 전체 길이. null 이면 비운 칸이 없다고 보고
    /// 합에 든 두 글자로만 가른다(옛 호출 꼴)</param>
    public static string Strokes(IReadOnlyList<(char Syllable, string? Hanja, int Strokes, bool Assumed)> firstTwo, int nameLength, int bandScore, int score,
        IReadOnlyList<(bool Assumed, bool Blank)>? slots = null)
    {
        if (firstTwo.Count < 2)
            return $"외자는 두 글자 획수 합을 셀 수 없어 기본값 {score}점이에요.";
        int total = firstTwo[0].Strokes + firstTwo[1].Strokes;
        bool BlankAt(int i) => slots != null && i < slots.Count && slots[i].Blank;
        string terms = string.Join(" + ", firstTwo.Select((t, i) => !t.Assumed ? $"{t.Hanja} {t.Strokes}획"
            : BlankAt(i) ? $"{Q(t.Syllable)} 5획(한자를 두지 않아 5획으로 셈)" : $"{Q(t.Syllable)} 5획(획수를 몰라 5획으로 셈)"));
        string text = $"{terms} = {total}획이라 {bandScore}점";
        // 0.75 는 이름의 어느 음절이든 획수를 모르면 곱한다(HarmonyEngine — 셋째 글자 뒤도). 합에 든 두 글자가 모두 획수를 알면
        // 모르는 글자는 셋째 글자 이후에 있다 — 옛 문장은 '획수를 모르는 글자가 있어'와 '셋째 글자부터는 세지 않아요'가 함께 나와 어긋났다(2026-12-14).
        // 사용자가 비운 칸(한자 입력 '-')은 노트처럼 '한자를 두지 않은 음절'로 말한다(같은 날 반박 검토 — 옛 문장은 '획수를 모르는'으로 불러 노트와 갈렸다)
        bool inFirstTwo = firstTwo.Any(t => t.Assumed);
        string what = "획수를 모르는 글자가 있어";
        if (slots != null)
        {
            bool anyBlank = slots.Any(s => s.Assumed && s.Blank), anyUnknown = slots.Any(s => s.Assumed && !s.Blank);
            what = anyBlank && anyUnknown ? "한자를 두지 않은 음절과 획수를 모르는 글자가 있어"
                : anyBlank ? "한자를 두지 않은 음절이 있어" : "획수를 모르는 글자가 있어";
        }
        string unknownWhere = inFirstTwo ? what : "셋째 글자 이후에 " + what;
        text += score != bandScore ? $"이고, {unknownWhere} 0.75를 곱해 {score}점이에요." : "이에요.";
        text += " 두 글자 획수 합이 5~15획이면 20점 · 16~25획 16점 · 26~35획 12점 · 그 밖 8점이고, 옛 작명에서 꺼리는 합(4·9·14·19·22·28·34·40·44·54)은 6점으로 봐요.";
        if (nameLength >= 3) text += " 셋째 글자부터는 획수 합에 넣지 않아요.";
        return text;
    }

    /// <summary>음양 10 — 획수 홀짝(홀수 陽), 陰 비율 0.4~0.6 이면 100 · 0.3~0.7 이면 80 · 그 밖 50(×0.1)</summary>
    public static string YinYang(IReadOnlyList<(string Hanja, int Strokes, string YinYang)> items, int yin, int yang, int score)
    {
        if (yin + yang == 0)
            return $"음양을 정할 획수가 없어 기본값 {score}점이에요.";
        string list = string.Join(" · ", items.Select(i => $"{i.Hanja} {i.Strokes}획 {i.YinYang}"));
        string verdict = yin > 0 && yang > 0
            ? (score >= 10 ? "陰과 陽이 고르게 섞여 만점이에요." : $"陰 {yin} · 陽 {yang}{KoreanUtils.EuroRoAfterNumber(yang)} 한쪽이 많아 {score}점이에요.")
            : $"한쪽으로만 치우쳐 {score}점이에요.";
        return $"획수가 홀수면 陽, 짝수면 陰으로 봐요. {list} — {verdict} 陰과 陽이 반반에 가까울수록 높게 봐요.";
    }

    /// <summary>
    /// 발음오행 25 — 성씨 끝 글자 + 이름 첫소리의 음령오행 사슬, 이음마다 상생 100 · 같은 오행 65 · 그 밖 55 · 상극 20 · 모름 60, 모두 상생이면 +10, 평균 ×0.25.
    /// <paramref name="chainText"/> 는 <see cref="KoreanUtils.EumryeongChain"/>(외자 성이면 성 + 이름 그대로). 복성은 사슬이 성씨 끝 글자에서 시작한다고
    /// 머리말이 말한다(<paramref name="compoundSurname"/> — 2026-12-08 결정 10-2)
    /// </summary>
    public static string PronunciationElement(
        string chainText, IReadOnlyList<string?> elements, IReadOnlyList<int> relationScores, bool allSheng, int score, bool compoundSurname = false)
    {
        if (elements.Count < 2)
            return $"이음이 없어 기본값 {score}점이에요.";
        string chain = string.Join(" → ", chainText.Select((c, i) => $"{c} {elements[i] ?? "?"}"));
        var links = new List<string>();
        for (int i = 0; i < relationScores.Count; i++)
        {
            string label = KoreanUtils.GetEumryeongRelation(elements[i], elements[i + 1]) switch
            {
                KoreanUtils.EumryeongRelation.Generating => "상생",
                KoreanUtils.EumryeongRelation.Same => "같은 오행",
                KoreanUtils.EumryeongRelation.Overcoming => "상극",
                KoreanUtils.EumryeongRelation.Unknown => "모름",
                _ => "그 밖",
            };
            links.Add($"{elements[i] ?? "?"}→{elements[i + 1] ?? "?"} {relationScores[i]}({label})");
        }
        double avg = relationScores.Average();
        string avgText = avg % 1 == 0 ? $"{avg:0}" : $"{avg:0.#}";
        string bonus = allSheng ? ", 모두 상생이라 10을 더해" : "";
        string head = compoundSurname ? "성씨 끝 글자와 이름의 첫소리 오행을 이으면" : "성과 이름의 첫소리 오행을 이으면";
        return $"{head} {chain}{ElementCopula(elements[^1])}. " +
               $"이음 점수는 {string.Join(" · ", links)}이고 평균 {avgText}{bonus} → 25점 만점으로 {score}점이에요. " +
               "앞이 뒤를 낳는 상생 100 · 같은 오행 65 · 그 밖(거꾸로 낳거나 누르는 관계 포함) 55 · 앞이 뒤를 누르는 상극 20으로 봐요.";
    }

    /// <summary>전통 81수리 15 — 네 격의 분류 점수(길한 수 4 · 비교적 길한 수 3 · 보통 2 · 다소 꺼리는 수 1 · 피하는 수 0)의 합 / 16 × 15</summary>
    public static string Suri(int points, int score)
        => $"네 격(원격·형격·이격·정격)의 분류를 길한 수 4 · 비교적 길한 수 3 · 보통 2 · 다소 꺼리는 수 1 · 피하는 수 0으로 더하면 {points}/16이고, 15점 만점으로 {score}점이에요.";

    /// <summary>수리를 매기지 못한 때(획수를 모르는 글자가 많음)</summary>
    public static string SuriSkipped(int score) => $"획수를 모르는 글자가 많아 수리를 세지 않고 기본값 {score}점이에요.";

    /// <summary>배정할 한자가 하나도 없는 이름(순우리말 이름 등) — 한자로 매기는 네 항목은 정해 둔 기본값</summary>
    public static string NoHanjaDefault(bool userLeftBlank, int score) => userLeftBlank
        ? $"한자를 두지 않아 정해 둔 기본값 {score}점이에요."
        : $"이 이름에는 배정할 한자가 없어 정해 둔 기본값 {score}점이에요.";
}
