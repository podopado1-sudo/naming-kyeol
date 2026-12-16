using NameForm.Application.Engines.Data;
using static NameForm.Application.Engines.Data.HanjaData;

namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 이름 뜻 한 줄(2026-12-16) — 이름에 쓴 한자들의 뜻을 '이름'을 꾸미는 말 하나로 잇는다: 瑞潤 → "상서롭고 윤택한"(화면은 '… 이름').
/// 순서: ① 이름 사전 페이지(/name)에 실린 그 이름·조합의 문장 ② 글자마다 써 둔 말 조각(<see cref="NameMeaningData"/>)을 이은 문장.
/// 글자 하나라도 조각이 없거나 뜻이 없는 글자(哉 '어조사 재')면 null — 그때 화면은 뜻 줄을 그리지 않는다(글자 훈은 따로 보인다). 점수·순서에 쓰지 않는다.
/// 순우리말 이름은 한자를 정하지 않은 한 한글 이름의 뜻이 먼저다(<see cref="PureKoreanNameEngine.SeoMeaning"/> — 하늘을 荷乻 으로 풀지 않는다).
/// 그 뜻은 이름 사전 페이지와 같은 문장 그대로다 — 한자 조합에 거는 '부풀린 말' 규칙(scripts/build_name_pair_phrases.py)은 대신할 문장이 없어 걸지 않는다.
/// </summary>
public static class NameMeaningPhrase
{
    /// <summary>이름 사전 페이지의 조합 뜻 · 글자 조각을 이은 뜻 · 순우리말 이름의 뜻</summary>
    public const string SourcePair = "pair", SourceComposed = "composed", SourceKorean = "korean";

    /// <param name="Phrase">'이름' 앞에 오는 말</param>
    /// <param name="Source"><see cref="SourcePair"/> · <see cref="SourceComposed"/> · <see cref="SourceKorean"/></param>
    public sealed record Result(string Phrase, string Source);

    /// <summary>
    /// /evaluate 의 이름 뜻. <paramref name="assigned"/> 는 점수가 쓴 배정 한자(음절 순서, 없는 자리는 null), <paramref name="userHanja"/> 는 이름 칸의 한자를
    /// 사용자가 하나라도 골랐는가 — 골랐으면 순우리말 이름이어도 그 한자의 뜻을 보인다(한글로 둔 칸은 고른 것이 아니다).
    /// </summary>
    public static Result? ForEvaluation(string name, IReadOnlyList<HanjaInfo?> assigned, bool userHanja)
    {
        if (!userHanja && PureKoreanNameEngine.SeoMeaning(name) is { Length: > 0 } korean) return new Result(korean, SourceKorean);
        return FromHanja(name, assigned);
    }

    /// <summary>추천 카드의 이름 뜻 — 카드에 보이는 한자의 뜻. 순우리말 이름이거나 한자가 빈 음절이 있으면 null.</summary>
    public static string? ForCard(string name, IReadOnlyList<HanjaInfo?> assigned)
        => PureKoreanNameEngine.IsPureKoreanSeoName(name) ? null : FromHanja(name, assigned)?.Phrase;

    /// <summary>
    /// 카드가 한자를 글자로만 들고 있을 때(부모 기반·이중 이름·희귀 성씨) — 이름 음절 수와 글자 수가 다르면 null.
    /// <paramref name="glosses"/> 는 카드 설명이 풀이한 훈 — 주면 글자 조각을 그 훈으로만 찾는다(설명은 '하늘 민'인데 뜻 줄은 '온화하고'가 되지 않게).
    /// </summary>
    public static string? ForCard(string name, string? hanja, IReadOnlyList<string>? glosses = null)
    {
        if (string.IsNullOrEmpty(hanja) || PureKoreanNameEngine.IsPureKoreanSeoName(name)) return null;
        return FromHanja(name, hanja.EnumerateRunes().Select(r => HanjaData.FindByCharacter(r.ToString())).ToList(), glosses)?.Phrase;
    }

    /// <summary>글자 풀이 한 줄 — 그 음절로 읽히는 훈의 조각. 없으면 null</summary>
    public static string? NoteFor(HanjaInfo? hanja, string syllable) => PhraseOf(hanja, syllable)?.Note;

    private static NameMeaningData.CharPhrase? PhraseOf(HanjaInfo? hanja, string syllable)
        => hanja == null ? null : NameMeaningData.ForChar(hanja.Character, HanjaData.GlossForReading(hanja.Meaning, syllable));

    private static Result? FromHanja(string name, IReadOnlyList<HanjaInfo?> assigned, IReadOnlyList<string>? glosses = null)
    {
        if (name.Length == 0 || assigned.Count != name.Length || assigned.Any(h => h == null)) return null;
        if (NameMeaningData.ForPair(name, string.Concat(assigned.Select(h => h!.Character))) is { } pair) return new Result(pair, SourcePair);
        var parts = assigned.Select((h, i) => glosses is { } g && g.Count == name.Length
            ? NameMeaningData.ForChar(h!.Character, g[i])
            : PhraseOf(h, name[i].ToString())).ToList();
        if (parts.Any(p => p == null)) return null;
        return Compose(parts!) is { } composed ? new Result(composed, SourceComposed) : null;
    }

    /// <summary>
    /// 말 조각 잇기 — 한 글자 b · 두 글자 a + b · 세 글자 a + a + b, 네 글자부터는 null(길어서 읽히지 않는다).
    /// 두 글자의 뜻이 같으면 되풀이하지 않는다: 같은 사물은 '옥에 옥을 더한', 같은 꾸밈말은 '거듭 밝은'
    /// (끝 낱말이 같고 한쪽이 그 한 낱말뿐일 때도 — 밝은 + 환히 밝은 → '거듭 환히 밝은').
    /// 뜻이 없는 글자(<see cref="NameMeaningData.CharPhrase.Link"/> 가 null)가 끼면 null.
    /// 세 글자에서 같은 꾸밈말이 겹치면 null(‘밝고 밝고 …’을 만들지 않는다).
    /// </summary>
    public static string? Compose(IReadOnlyList<NameMeaningData.CharPhrase> parts)
    {
        if (parts.Any(p => p.Link == null || p.Adnominal == null)) return null;
        switch (parts.Count)
        {
            case 1:
                return parts[0].Adnominal;
            case 2:
                var (x, y) = (parts[0], parts[1]);
                if (x.Noun != null && x.Noun == y.Noun)
                    return $"{x.Noun}에 {x.Noun}{KoreanUtils.EulReul(x.Noun)} 더한";
                var (xb, yb) = (x.Adnominal!, y.Adnominal!);
                var (xw, yw) = (xb.Split(' '), yb.Split(' '));
                if (xb == yb || (xw[^1] == yw[^1] && (xw.Length == 1 || yw.Length == 1)))
                    return "거듭 " + (yb.Length > xb.Length ? yb : xb);
                return $"{x.Link} {yb}";
            case 3:
                return parts.Select(p => p.Adnominal).Distinct(StringComparer.Ordinal).Count() == 3
                    ? $"{parts[0].Link} {parts[1].Link} {parts[2].Adnominal}"
                    : null;
            default:
                return null;
        }
    }
}
