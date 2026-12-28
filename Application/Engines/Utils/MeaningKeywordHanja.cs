using NameForm.Application.Engines.Data;
using static NameForm.Application.Engines.Data.HanjaData;

namespace NameForm.Application.Engines.Utils;

/// <summary>키워드 뜻이 맞은 한자 한 자 — 이름 음절 <see cref="Syllable"/> 자리에 쓴다. <see cref="Gloss"/> = 그 음절로 읽는 훈(카드·이유 문장).</summary>
public sealed record MeaningKeywordMatch(string Keyword, string Syllable, HanjaInfo Hanja, string Gloss);

/// <summary>
/// /search '담고 싶은 의미' 키워드 → 그 뜻을 가진 한자(2026-11-27 사용자 결정 A — 엔진이 키워드 한자를 실제로 반영한다).
///
/// 옛 동작: 키워드는 NamePoolEngine 의 풀 진입 가점(뜻 문자열 부분 일치 +220)에만 쓰였고, 채점·랭킹·카드 한자(용신 배정)는 키워드를 몰라
/// 성 '이' + '바다'의 상위 10 이 이름·한자·점수까지 키워드 없을 때와 같았다(버그 search-meaning-keyword-ignored). '지혜'는 智 '슬기 지'·慧 '슬기로울 혜'의
/// 뜻 문자열에 '지혜'가 없어 가점조차 붙지 않았다.
///
/// 이제: 키워드 낱말 → 훈 낱말(아래 표 + 명사형 기본형 — 맑음 → 맑다 → '맑을') → 훈의 낱말이 맞는 한자(음절마다 한 자).
/// 이 표를 ① NamePoolEngine 이 풀에 그 음절을 넣고 그 음절이 든 이름 자리를 남기는 데, ② RecommendationService 가 채점(ScoringService 의 HanjaPicks —
/// /evaluate 한자 고르기와 같은 경로)과 '상세 보기' 링크 한자(CandidateDto.EvaluateHanja)에, ③ RankerEngine 이 상위 10 의 키워드 자리에 쓴다.
///
/// 글자 고르기(부모 기반 엔진의 키워드 뜻 한자와 같은 원칙): 이름에 쓸 수 있는 글자(불용 아님·뜻 있음)·약자 아님·인명 빈출 또는 Core 검수 글자·CJK 기본 영역
/// (낯선 글자 — 瀛 '바다 영' — 로 이름을 만들지 않는다), 요청 성별과 반대 성별 글자·요청 톤과 반대 톤 글자 제외(NamePoolEngine 풀과 같은 거르기),
/// 훈이 '… 이름'인 조각(고유 이름 훈)은 맞추지 않는다, 낱말이 같아도 뜻이 다른 훈(年 '해 년'·懸 '달 현'·強 '강할 강')은 뜻 갈래 표로 막는다.
/// </summary>
public static class MeaningKeywordHanja
{
    /// <summary>키워드 낱말 → 훈에 실제로 나오는 낱말(기본형). 표에 없는 키워드는 키워드 자신과 그 명사형의 기본형만 쓴다.</summary>
    private static readonly Dictionary<string, string[]> KeywordWords = new(StringComparer.Ordinal)
    {
        // /search 입력 칸 예시(지혜·용기·맑음)
        ["지혜"] = new[] { "지혜", "슬기" },             // 智 '슬기 지'·慧 '슬기로울 혜'
        ["용기"] = new[] { "용기", "용맹", "날래다", "굳세다" }, // 勇 '날랠 용'·健 '굳셀 건'
        ["맑음"] = new[] { "맑다" },
        // 흔한 입력
        ["바다"] = new[] { "바다" },                     // 海 '바다 해'·洋 '큰 바다 양'
        ["하늘"] = new[] { "하늘" },
        ["빛"] = new[] { "빛", "빛나다" },
        ["밝음"] = new[] { "밝다" },
        ["사랑"] = new[] { "사랑" },
        ["희망"] = new[] { "희망", "바라다" },
        ["꿈"] = new[] { "꿈", "바라다" },
        ["행복"] = new[] { "행복", "복" },
        ["복"] = new[] { "복" },
        ["기쁨"] = new[] { "기쁘다" },
        ["평화"] = new[] { "평화", "편안하다" },
        ["평안"] = new[] { "평안", "편안하다" },
        ["건강"] = new[] { "건강", "굳세다", "튼튼하다" },
        ["따뜻함"] = new[] { "따뜻하다" },
        ["숲"] = new[] { "숲", "수풀" },
        ["믿음"] = new[] { "믿다" },
        ["정의"] = new[] { "정의", "바르다", "의롭다" },
        ["슬기"] = new[] { "슬기" },
    };

    /// <summary>
    /// 뜻 갈래 — 이 낱말은 표의 글자로만 맞춘다(낱말이 같아도 뜻이 다른 훈). 부모 기반 엔진의 SenseHanja 와 같은 판단:
    /// 해(年 '해 년'·歲 '해 세' = 나이), 달(懸 '달 현' = 매달다·甘 '달 감'), 눈(目·眼 = 눈알), 비(彗 '비 혜' = 빗자루), 돌(廻 '돌 회' = 돌다),
    /// 강(強·强 '강할 강' — 명사 활용형 규칙이 '강할'을 맞춘다), 신(履 '신 리' = 신발), 손(賓 '손 빈' = 손님).
    /// </summary>
    private static readonly Dictionary<string, string[]> SenseHanja = new(StringComparer.Ordinal)
    {
        ["해"] = new[] { "旭", "昶" },
        ["달"] = new[] { "月", "皎" },
        ["눈"] = new[] { "雪" },
        ["비"] = new[] { "雨" },
        ["돌"] = new[] { "石", "玟" },
        ["강"] = new[] { "江" },
        ["신"] = new[] { "神" },
        ["손"] = new[] { "手" },
    };

    /// <summary>낱말은 맞지만 다른 뜻·드문 독음으로 쓰인 글자 — 그 낱말로는 맞추지 않는다.</summary>
    private static readonly Dictionary<string, string[]> SenseExcluded = new(StringComparer.Ordinal)
    {
        ["빛"] = new[] { "色", "橫" },          // 色 '빛 색' = 빛깔, 橫 '빛 광'(드문 독음)
        ["밝다"] = new[] { "洞", "聰" },        // 洞 '밝을 통'(드문 독음), 聰 '귀 밝을 총'
        ["물"] = new[] { "咬", "活", "湯" },
        ["산"] = new[] { "嵌" },
    };

    /// <summary>키워드 하나의 최대 길이 — 요청 DTO 의 [MaxLength]·[StringLength] 는 목록의 원소를 보지 않아 컨트롤러가 <see cref="LengthProblem"/> 로 막는다</summary>
    public const int MaxKeywordLength = 30;

    /// <summary>
    /// 너무 긴 키워드가 있으면 돌려줄 문장, 없으면 null. 뜻 찾기는 키워드의 활용형을 사전 글자마다 견주므로,
    /// 길이를 막지 않으면 긴 글 하나(본문 상한까지)로 계산이 길어진다(2026-12-28).
    /// </summary>
    public static string? LengthProblem(IEnumerable<string?>? keywords)
        => keywords != null && keywords.Any(k => (k ?? string.Empty).Trim().Length > MaxKeywordLength)
            ? $"담고 싶은 의미는 낱말마다 {MaxKeywordLength}자 이내로 입력해 주세요."
            : null;

    // '다'로 끝나지만 용언이 아닌 낱말 — 어간 규칙을 쓰면 바다 → '발'이 맞는다
    private static readonly HashSet<string> NounsEndingInDa = new(StringComparer.Ordinal) { "바다" };

    /// <summary>
    /// 키워드들 → 음절별 키워드 한자 표(음절마다 한 자). 키워드 순서가 앞선 것이 그 음절을 먼저 갖는다.
    /// 음절 키는 그 글자를 받는 모든 음절(지정 독음과 두음 꼴 — HanjaInput.AcceptedSyllables, /evaluate 한자 칸과 같은 판정)이고,
    /// 같은 음절을 두 글자가 다투면 대표 독음이 그 음절인 글자 → 인명 빈출 → 관련도 → 코드포인트 순.
    /// </summary>
    public static IReadOnlyDictionary<string, MeaningKeywordMatch> Match(
        IEnumerable<string>? keywords, string? gender, string? tone)
    {
        var table = new Dictionary<string, MeaningKeywordMatch>(StringComparer.Ordinal);
        if (keywords == null) return table;
        var g = (gender ?? "none").Trim().ToLowerInvariant();
        var t = (tone ?? "neutral").Trim().ToLowerInvariant();

        var pool = HanjaData.HanjaDictionary.Values
            .Where(h => IsKeywordCandidate(h, g, t))
            .ToList();

        foreach (var raw in keywords)
        {
            var keyword = (raw ?? string.Empty).Trim();
            if (keyword.Length == 0) continue;
            var found = new List<(MeaningKeywordMatch m, bool direct)>();
            var words = WordsFor(keyword).Select(w => (word: w, forms: WordForms(w))).ToList(); // 활용형은 키워드마다 한 번만 만든다
            foreach (var h in pool)
            {
                foreach (var syllable in HanjaInput.AcceptedSyllables(h))
                {
                    if (syllable.Length != 1 || !IsHangulSyllable(syllable[0])) continue;
                    // 그 음절로 읽는 훈(카드 뜻 줄 RecommendationService.BuildCardMeaning 과 같은 HanjaData.GlossForReading)에 낱말이 있어야 한다 —
                    // 다른 독음의 훈으로 맞추면 카드에는 엉뚱한 훈이 보인다(番 '차례 번'·瑩 '의혹할 형'·旼 '화할 민' 이 '용기'·'맑음'·'하늘'로 잡혔다)
                    var gloss = HanjaData.GlossForReading(h.Meaning, syllable);
                    if (!words.Any(w => MatchesWord(h, gloss, w.word, w.forms))) continue;
                    found.Add((new MeaningKeywordMatch(keyword, syllable, h, gloss), syllable == h.Reading));
                }
            }
            foreach (var group in found.GroupBy(x => x.m.Syllable, StringComparer.Ordinal))
            {
                if (table.ContainsKey(group.Key)) continue; // 앞선 키워드가 이미 가진 음절
                var best = group
                    .OrderByDescending(x => x.direct)
                    .ThenByDescending(x => HanjaData.IsCommonNameHanja(x.m.Hanja.Character))
                    .ThenByDescending(x => HanjaData.CalculateRelevanceScore(x.m.Hanja))
                    .ThenBy(x => x.m.Hanja.Character, StringComparer.Ordinal)
                    .First();
                table[group.Key] = best.m;
            }
        }
        return table;
    }

    /// <summary>
    /// 이름 음절마다 키워드 한자가 있으면 그 글자를 고른 한자 지정(HanjaPicks — /evaluate 한자 입력과 같은 꼴), 나머지 칸은 자동.
    /// 키워드 한자가 든 칸이 없으면 null(지정 없음 — 옛 채점 경로 그대로).
    /// </summary>
    public static HanjaPicks? PicksFor(string name, IReadOnlyDictionary<string, MeaningKeywordMatch> table)
    {
        if (string.IsNullOrEmpty(name) || table.Count == 0) return null;
        var picks = new List<HanjaPick>(name.Length);
        bool any = false;
        foreach (var c in name)
        {
            if (table.TryGetValue(c.ToString(), out var m) && HanjaInput.ReadsAs(m.Hanja, c))
            {
                picks.Add(HanjaPick.Of(m.Hanja));
                any = true;
            }
            else picks.Add(HanjaPick.Auto);
        }
        return any ? new HanjaPicks(picks, null) : null;
    }

    /// <summary>이름에 키워드 한자가 든 칸의 일치 목록(이름 순서).</summary>
    public static List<MeaningKeywordMatch> MatchesIn(string name, IReadOnlyDictionary<string, MeaningKeywordMatch> table)
    {
        var list = new List<MeaningKeywordMatch>();
        if (string.IsNullOrEmpty(name)) return list;
        foreach (var c in name)
            if (table.TryGetValue(c.ToString(), out var m) && HanjaInput.ReadsAs(m.Hanja, c)) list.Add(m);
        return list;
    }

    /// <summary>
    /// 카드 이유 줄 — "담고 싶은 의미 ‘바다’ — 海(바다 해)를 넣은 이름". 키워드 한자가 든 칸이 없으면 null.
    /// </summary>
    public static string? ReasonLine(string name, IReadOnlyDictionary<string, MeaningKeywordMatch> table)
    {
        var matches = MatchesIn(name, table);
        if (matches.Count == 0) return null;
        var keywords = string.Join("·", matches.Select(m => $"‘{m.Keyword}’").Distinct());
        var glyphs = string.Join("·", matches.Select(m => string.IsNullOrEmpty(m.Gloss) ? m.Hanja.Character : $"{m.Hanja.Character}({m.Gloss})"));
        // 조사는 괄호 안 훈의 끝 독음에 맞춘다 — 海(바다 해)를 · 智(슬기 지)를 · 淸(맑을 청)을
        var last = matches[^1];
        var josa = KoreanUtils.EulReul(last.Gloss.Length > 0 ? last.Gloss : last.Syllable);
        return $"담고 싶은 의미 {keywords} — {glyphs}{josa} 넣은 이름";
    }

    private static bool IsKeywordCandidate(HanjaInfo h, string gender, string tone)
    {
        if (string.IsNullOrEmpty(h.Reading) || h.Reading.Length != 1 || !IsHangulSyllable(h.Reading[0])) return false;
        if (h.Character.Length != 1 || h.Character[0] < 0x4E00 || h.Character[0] > 0x9FFF) return false; // CJK 기본 영역(사이트 한자 서체 범위)
        if (!HanjaSelector.IsUsableNameHanja(h) || HanjaData.IsWeakGivenNameHanja(h.Character)) return false;
        if (!h.IsCoreData && !HanjaData.IsCommonNameHanja(h.Character)) return false;
        if (gender == "male" && h.GenderPref == GenderPreference.Female) return false;
        if (gender == "female" && h.GenderPref == GenderPreference.Male) return false;
        if (tone == "soft" && h.TonePref == TonePreference.Strong) return false;
        if (tone == "strong" && h.TonePref == TonePreference.Soft) return false;
        return true;
    }

    /// <summary>음절의 훈 조각(<paramref name="gloss"/>)에 낱말이 있는가 — 뜻 갈래 표의 낱말은 표의 글자만, 제외 표의 글자는 빼고, 훈이 '… 이름'인 조각은 보지 않는다.</summary>
    private static bool MatchesWord(HanjaInfo h, string gloss, string word, HashSet<string> forms)
    {
        if (SenseHanja.TryGetValue(word, out var only) && !only.Contains(h.Character)) return false;
        if (SenseExcluded.TryGetValue(word, out var ex) && ex.Contains(h.Character)) return false;
        foreach (var hun in HunParts(gloss))
        {
            if (hun.EndsWith("이름", StringComparison.Ordinal)) continue;
            if (hun.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(forms.Contains)) return true;
        }
        return false;
    }

    /// <summary>뜻 문자열의 훈 부분들 — "슬기 지, 지혜 지" → "슬기", "지혜". 끝의 독음(과 괄호 두음 꼴)을 뗀다.</summary>
    private static IEnumerable<string> HunParts(string? meaning)
    {
        if (string.IsNullOrWhiteSpace(meaning)) yield break;
        foreach (var raw in meaning.Split(',', '/', ';', '·'))
        {
            var seg = raw.Trim();
            int paren = seg.IndexOf('(');
            if (paren > 0) seg = seg[..paren].TrimEnd();
            int lastSpace = seg.LastIndexOf(' ');
            if (lastSpace <= 0) continue; // 독음만 있거나 훈이 없는 조각
            yield return seg[..lastSpace].Trim();
        }
    }

    /// <summary>키워드 → 훈에서 찾을 낱말 — 표의 낱말, 없으면 키워드 자신 + 명사형의 기본형(맑음 → 맑다, 따뜻함 → 따뜻하다, 기쁨 → 기쁘다는 표에).</summary>
    private static IEnumerable<string> WordsFor(string keyword)
    {
        if (KeywordWords.TryGetValue(keyword, out var words)) return words;
        var list = new List<string> { keyword };
        if (keyword.Length >= 2 && keyword.EndsWith("함", StringComparison.Ordinal)) list.Add(keyword[..^1] + "하다");
        else if (keyword.Length >= 2 && IsHangulSyllable(keyword[^1]) && keyword[^1] == '음') list.Add(keyword[..^1] + "다");
        return list;
    }

    /// <summary>낱말의 훈 꼴 — 같은 낱말 + 활용형(맑다 → 맑을·맑은, 빛나다 → 빛날·빛난, 바라다 → 바랄, 의롭다 → 의로울, 편안하다 → 편안할),
    /// 명사는 '사랑할'·'슬기로울'·'신비스러울' 꼴. 부모 기반 엔진의 WordForms 와 같은 규칙.</summary>
    private static HashSet<string> WordForms(string word)
    {
        var forms = new HashSet<string>(StringComparer.Ordinal) { word };
        if (NounsEndingInDa.Contains(word)) return forms;
        if (word.EndsWith("하다", StringComparison.Ordinal) && word.Length > 2)
        {
            var stem = word[..^2];
            foreach (var e in new[] { "할", "한", "하는", "히", "하다" }) forms.Add(stem + e);
            return forms;
        }
        if (word.EndsWith("다", StringComparison.Ordinal) && word.Length > 1)
        {
            var stem = word[..^1];
            var last = stem[^1];
            var final = IsHangulSyllable(last) ? (last - 0xAC00) % 28 : -1;
            if (final == 0)
            {
                forms.Add(stem[..^1] + (char)(last + 8)); // ㄹ 받침: 빛나 → 빛날
                forms.Add(stem[..^1] + (char)(last + 4)); // ㄴ 받침: 빛나 → 빛난
            }
            else if (final == 17)
            {
                var open = stem[..^1] + (char)(last - 17); // ㅂ 불규칙: 의롭 → 의로울
                forms.Add(open + "울");
                forms.Add(open + "운");
            }
            else
            {
                forms.Add(stem + "을");
                forms.Add(stem + "은");
            }
            return forms;
        }
        foreach (var e in new[] { "할", "한", "하는", "로울", "로운", "스러울", "스러운" }) forms.Add(word + e);
        return forms;
    }

    private static bool IsHangulSyllable(char c) => c >= 0xAC00 && c <= 0xD7A3;
}
