using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Domain.Models;

namespace NameForm.Application.Engines;

/// <summary>
/// 최종 점수 계산 및 랭킹 엔진
/// finalScore = aesthetic * 0.7 + harmony * 0.3
/// + 용신 이중 보너스:
///   - 자원오행(배정 한자 오행 — Candidate.SyllableHanja) 일치: +8점
///   - 음령오행(초성 오행) 일치: +5점
///   - 둘 다 일치: +13점 (상한 100)
/// 순위는 실명 우선(<see cref="RankOrder"/> — 2026-12-01 K4): 실명(출생 10명 이상)·사용자가 청한 갈래 후보가 앞 줄, 그 안은 점수순. 점수는 바꾸지 않는다.
/// 추천 응답은 그 목록에 같은 끝 음절 2개까지(<see cref="SpreadLastSyllable"/> — 2026-12-11)를 건 뒤 상위 10 을 싣는다(RecommendationService).
/// </summary>
public class RankerEngine : IRankerEngine
{
    private const double AestheticWeight = 0.7;
    private const double HarmonyWeight = 0.3;
    private const int HanjaElementBonus  = 8; // 자원오행 일치 보너스
    private const int EumryeongBonus     = 5; // 음령오행 일치 보너스

    /// <summary>'담고 싶은 의미' 키워드 한자가 든 후보가 상위 <see cref="KeywordTopWindow"/> 안에 최소 이만큼(후보가 그만큼 있으면) 오른다.</summary>
    public const int KeywordMinInTop = 3;

    /// <summary>키워드 자리를 보장하는 상위 창 — 추천 응답이 싣는 상위 10.</summary>
    public const int KeywordTopWindow = 10;

    /// <summary>
    /// 올릴 수 있는 키워드 후보의 점수 하한 — 상위 10 의 10위 점수보다 이만큼 넘게 낮으면 올리지 않는다.
    /// 성과 어울리지 않는 키워드 음절(허 + 해X = '허해' — 미학 29~34)까지 올리면 키워드 때문에 질 낮은 이름이 끼어든다(2026-11-27 덤프: 허 + 바다 해선 48·해진 38, 10위 65 — 이 값을 보고 하한을 정했다.
    /// 그 뒤 같은 묶음의 성 경계 감점 정리(7df9fdf)로 '허해' 감점이 사라져 지금은 허해선 海仙 85 가 1위·허해준이 상위 10 안이다 — 하한에 걸려 0장이 되는 예는 아니다).
    /// </summary>
    public const int KeywordScoreFloorGap = 10;

    /// <param name="keywordHanja">'담고 싶은 의미' 키워드 한자(MeaningKeywordHanja — 2026-11-27 사용자 결정 A). 카드 배정 한자(SyllableHanja)에 이 글자가 든 후보가
    /// 상위 10 에 <see cref="KeywordMinInTop"/> 개 미만이면, 11위 아래의 키워드 후보 가운데 점수가 높은 것(10위 − <see cref="KeywordScoreFloorGap"/> 이상만)을
    /// 상위 10 의 키워드 없는 가장 낮은 후보와 맞바꾼다.
    /// 점수(FinalScore)는 바꾸지 않는다 — 카드 점수 = 같은 한자로 연 /evaluate 점수(가점 +5/건 안은 그 일치를 깨서 쓰지 않았다).
    /// 그래서 상위 10 안은 점수순이지만 11위 점수가 10위보다 높을 수 있다(키워드를 반영한 자리 — 카드 이유 둘째 줄이 '담고 싶은 의미 …'로 근거를 적는다).</param>
    public async Task<List<Candidate>> RankCandidatesAsync(
        List<Candidate> candidates, string? preferredFiveElement = null, IReadOnlyCollection<string>? keywordHanja = null)
    {
        foreach (var candidate in candidates)
        {
            int baseScore = (int)Math.Round(
                candidate.AestheticScore * AestheticWeight +
                candidate.HarmonyScore * HarmonyWeight
            );

            int bonus = 0;
            if (!string.IsNullOrEmpty(preferredFiveElement))
            {
                // ① 자원오행 보너스: 카드에 보이는 배정 한자(candidate.SyllableHanja) 중 용신 오행이 있으면 +8 (2026-10-26 결정 ③).
                // 옛 규칙은 음절의 쓸 수 있는 글자 중 하나라도 그 오행이면 줬다 — 배정 智(火)인 '지'가 水 글자 때문에 水 보너스를 받는 식(308쌍)
                bool hanjaMatch = AssignedHanjaHasElement(candidate.SyllableHanja, preferredFiveElement);
                if (hanjaMatch) bonus += HanjaElementBonus;

                // ② 음령오행 보너스: 초성 오행이 용신과 일치하면 +5
                bool eumryeongMatch = KoreanUtils.HasEumryeongMatch(
                    candidate.Name, preferredFiveElement);
                if (eumryeongMatch) bonus += EumryeongBonus;
            }

            candidate.FinalScore = Math.Min(100, baseScore + bonus);
        }

        var ranked = candidates
            .OrderBy(c => c, RankOrder)
            .ToList();

        if (keywordHanja is { Count: > 0 })
            ranked = ReserveKeywordSlots(ranked, keywordHanja, RankOrder);

        return await Task.FromResult(ranked);
    }

    /// <summary>실명으로 세는 출생 통계 하한(2008~2019 출생신고 합) — 생성 전용 중립 낱말 표·한 글자 생활어 문턱과 같은 10명.</summary>
    public const long RealNameMinBirths = 10;

    /// <summary>
    /// 앞 줄 후보인가 — 실명(출생 <see cref="RealNameMinBirths"/>명 이상)이거나, 사용자가 직접 청한 갈래의 후보(이중 이름 — 넣은 영어 이름의 음역,
    /// 부모 기반 — 부모 이름·키워드)다. 기본 풀(NamePoolEngine)이 독음을 이어 지은 실명 아닌 이름(한리 125줄·호지 39줄 — 11/30 덤프 standard 상위 10)은 뒤 줄로 간다.
    /// </summary>
    public static bool IsFrontTier(Candidate c)
        => NameGenderData.NameCounts(c.Name, RealNameMinBirths) != null
           || !string.IsNullOrEmpty(c.EnglishEquivalent)
           || !string.IsNullOrEmpty(c.NamingModel);

    /// <summary>
    /// 순위 기준(2026-12-01 이름 품질 묶음 K4) — 앞 줄(<see cref="IsFrontTier"/>) 먼저, 그 안은 종합 점수(FinalScore) 내림차순, 같으면 미학 점수(옛 기준 그대로 —
    /// 그래도 같으면 들어온 순서, 안정 정렬). 거르지 않는다 — 실명 아닌 이름도 목록에 남고, 앞 줄이 10개 미만이면 상위 10 에도 든다.
    /// 카드 점수는 그대로라 뒤 줄 이름의 점수가 앞 줄 이름보다 높을 수 있다.
    /// </summary>
    public static readonly IComparer<Candidate> RankOrder = Comparer<Candidate>.Create((a, b) =>
    {
        int c = IsFrontTier(b).CompareTo(IsFrontTier(a));
        if (c != 0) return c;
        c = b.FinalScore.CompareTo(a.FinalScore);
        return c != 0 ? c : b.AestheticScore.CompareTo(a.AestheticScore);
    });

    /// <summary>점수 기준(키워드 자리 고르기의 옛 순서) — 종합 점수 내림차순, 같으면 미학 점수 내림차순.</summary>
    private static readonly IComparer<Candidate> ScoreOrder = Comparer<Candidate>.Create((a, b) =>
    {
        int c = b.FinalScore.CompareTo(a.FinalScore);
        return c != 0 ? c : b.AestheticScore.CompareTo(a.AestheticScore);
    });

    /// <summary>카드 배정 한자(SyllableHanja)에 키워드 한자가 있는 후보인가.</summary>
    public static bool HasKeywordHanja(Candidate c, IReadOnlyCollection<string> keywordHanja)
        => c.SyllableHanja != null && c.SyllableHanja.Any(ch => ch != null && keywordHanja.Contains(ch));

    /// <summary>점수순 목록에서 상위 10 의 키워드 후보 자리를 <see cref="KeywordMinInTop"/> 개까지 채운다(점수는 그대로, 상위 10 과 나머지는 각각 <paramref name="order"/> 순 —
    /// 주지 않으면 점수순, 랭커는 <see cref="RankOrder"/>). 10위 점수 − <see cref="KeywordScoreFloorGap"/> 보다 낮은 키워드 후보는 올리지 않는다(적으면 적게).</summary>
    public static List<Candidate> ReserveKeywordSlots(List<Candidate> ranked, IReadOnlyCollection<string> keywordHanja, IComparer<Candidate>? order = null)
    {
        order ??= ScoreOrder;
        var top = ranked.Take(KeywordTopWindow).ToList();
        var rest = ranked.Skip(KeywordTopWindow).ToList();
        int need = KeywordMinInTop - top.Count(c => HasKeywordHanja(c, keywordHanja));
        if (need <= 0 || top.Count == 0) return ranked;

        int floor = top[^1].FinalScore - KeywordScoreFloorGap;
        var promote = rest.Where(c => HasKeywordHanja(c, keywordHanja) && c.FinalScore >= floor).Take(need).ToList();
        if (promote.Count == 0) return ranked;
        // 상위 10 의 키워드 없는 후보 중 가장 낮은 것부터 내린다(10개가 안 되면 내리지 않고 더한다)
        int room = Math.Max(0, KeywordTopWindow - top.Count);
        var demote = top.Where(c => !HasKeywordHanja(c, keywordHanja)).Reverse()
            .Take(Math.Max(0, promote.Count - room)).ToList();

        var newTop = top.Except(demote).Concat(promote).OrderBy(c => c, order).ToList();
        var newRest = rest.Except(promote).Concat(demote).OrderBy(c => c, order).ToList();
        return newTop.Concat(newRest).ToList();
    }

    /// <summary>
    /// 사용자가 직접 청한 후보인가 — 카드 배정 한자에 '담고 싶은 의미' 키워드 한자가 있거나(<see cref="HasKeywordHanja"/>), 넣은 영어 이름의 음역(EnglishEquivalent)이거나,
    /// 부모 기반(NamingModel)이다. 뒤 둘은 <see cref="IsFrontTier"/> 가 실명과 같은 앞 줄에 두는 갈래와 같다.
    /// </summary>
    public static bool IsRequested(Candidate c, IReadOnlyCollection<string>? keywordHanja)
        => (keywordHanja is { Count: > 0 } && HasKeywordHanja(c, keywordHanja))
           || !string.IsNullOrEmpty(c.EnglishEquivalent)
           || !string.IsNullOrEmpty(c.NamingModel);

    /// <summary>
    /// 상위 10 에 같은 끝 음절을 2개까지(2026-12-11 사용자 결정 — 결정-1208.md 2-2). 랭킹 끝(<see cref="RankCandidatesAsync"/> — 키워드 자리 보장 뒤) 목록을 앞에서부터 보며
    /// 같은 끝 음절 셋째부터 뒤로 미룬다(<see cref="SyllableSpread"/>). 순서만 바꾼다 — 개수·점수 그대로.
    /// 2019~2025 고른 100날짜 11,700호출에서 상위 10 에 같은 끝 음절이 셋 이상인 호출이 43%였다('-주' 14%).
    /// <para>· <b>화면의 1위를 밀어내지 않는다</b> — 화면의 1위는 목록 첫째가 아닐 수 있다(/smart 탭은 성별 노트·출생 수로 다시 세운다). 그래서 목록 첫째와 탭 1위가 될 이름(<paramref name="tabLead"/>)을
    /// 먼저 세어 둔다. 앞에서부터만 세면 어차피 탭 아래로 갈 이름이 두 자리를 먼저 써서 1위가 상위 10 밖으로 나간다(탁·여아 2019-04-14 soft: 나하·영하가 '-하'를 채워 1위 소하가 빠졌다 —
    /// 11,700호출에서 16회). 새로 든 이름이 1위를 가져가지도 않는다 — <see cref="SpreadKeepingLead"/> 가 본다.</para>
    /// <para>· 청한 후보(<see cref="IsRequested"/>)는 미루지 않고 세기만 한다 — 그대로 걸면 키워드 카드가 준 요청이 17%, 하나뿐인 음역 카드가 사라진 요청이 8건이었다.
    /// 그래서 청한 이름까지 합치면 셋이 넘을 수 있다.</para>
    /// <para>· 실명 먼저(K4)를 지킨다 — 앞 줄에서 미룬 이름은 뒤 줄(실명 아닌 지은 이름)보다 앞이다. 실명이 모자라면 같은 끝 음절이 셋이 되어도 지은 이름으로 채우지 않는다.</para>
    /// <para>· 키워드 자리 보장으로 상위 10 에 올라온 실명 아닌 키워드 후보는 그 자리를 지키고, 상위 10 안은 다시 앞 줄 → 점수순으로 세운다(<see cref="ReserveKeywordSlots"/> 와 같은 꼴 —
    /// 안 하면 점수 하한으로 올린 카드가 새로 든 더 높은 점수의 실명보다 앞에 선다).</para>
    /// </summary>
    /// <param name="tabLead"><paramref name="ranked"/> 앞 10개로 세운 /smart 탭의 1위(SmartRecommendationService.PickLead). 주지 않으면 목록 첫째만 지킨다.</param>
    public static List<Candidate> SpreadLastSyllable(List<Candidate> ranked, IReadOnlyCollection<string>? keywordHanja = null, Candidate? tabLead = null)
    {
        if (ranked.Count == 0) return new List<Candidate>();
        bool Requested(Candidate c) => IsRequested(c, keywordHanja);
        var keys = new Func<Candidate, string>[] { c => SyllableSpread.Last(c.Name) };
        var counter = new SyllableSpread.Counter();
        var firsts = new[] { tabLead ?? ranked[0], ranked[0] }.Distinct().ToList();

        // 지킬 1위를 먼저 세고 나머지를 차례로 센다 — 실은 것의 차례는 목록 그대로
        (List<Candidate> Kept, List<Candidate> Deferred) Split(List<Candidate> group)
        {
            var (kept, deferred) = SyllableSpread.Split(firsts.Where(group.Contains).Concat(group.Except(firsts)), keys, counter, c => Requested(c) || firsts.Contains(c));
            return (group.Where(kept.Contains).ToList(), deferred);
        }

        // 앞 줄 + 이미 상위 10 자리를 받은 청한 후보 / 나머지(실명 아닌 지은 이름) — 끝 음절은 이어서 센다
        var front = ranked.Where((c, i) => IsFrontTier(c) || (i < KeywordTopWindow && Requested(c))).ToList();
        var (kept, deferred) = Split(front);
        var (backKept, backDeferred) = Split(ranked.Except(front).ToList());
        var spread = kept.Concat(deferred).Concat(backKept).Concat(backDeferred).ToList();
        if (keywordHanja is not { Count: > 0 }) return spread; // 키워드가 없으면 이미 앞 줄 → 점수순이다

        var top = spread.Take(KeywordTopWindow).ToHashSet();
        var late = deferred.Concat(backDeferred).ToHashSet();
        return ranked.Where(top.Contains)
            .OrderByDescending(IsFrontTier).ThenBy(late.Contains).ThenBy(c => c, RankOrder)
            .Concat(spread.Skip(KeywordTopWindow)).ToList();
    }

    /// <summary>
    /// <see cref="SpreadLastSyllable"/> 를 걸되 화면의 1위(<paramref name="pickLead"/> — 상위 10 에서 고르는 탭의 1위)를 그대로 둔다. 미룬 자리로 새로 든 이름이 1위를 가져가면
    /// 그 이름을 상위 10 바로 뒤에 두고 다음 후보로 채운다. '담고 싶은 의미' 요청에서 키워드 자리 보장(<see cref="ReserveKeywordSlots"/>)이 11위 아래로 내린 이름이 돌아와
    /// 청한 이름 앞에 서던 경우다(표·남아 2022-08-04 08:30 strong '희망': 희성 87 → 진하 88 — 키워드·영어 이름을 섞은 무작위 24,000호출에서 6회, 키워드 없는 11,700호출에서는 0회).
    /// </summary>
    public static List<Candidate> SpreadKeepingLead(List<Candidate> ranked, IReadOnlyCollection<string>? keywordHanja, Func<IEnumerable<Candidate>, Candidate?> pickLead)
    {
        var before = ranked.Take(KeywordTopWindow).ToHashSet();
        var lead = pickLead(ranked.Take(KeywordTopWindow));
        var held = new List<Candidate>();
        while (true)
        {
            var spread = SpreadLastSyllable(ranked.Except(held).ToList(), keywordHanja, lead);
            // 원래 상위 10 에 있던 이름은 돌려놓지 않는다 — 끝이 있고(새로 든 이름만 준다), 남는 후보가 10개 밑으로 내려가지 않는다
            if (pickLead(spread.Take(KeywordTopWindow)) is not { } now || now == lead || before.Contains(now))
                return spread.Take(KeywordTopWindow).Concat(held).Concat(spread.Skip(KeywordTopWindow)).ToList();
            held.Add(now);
        }
    }

    /// <summary>
    /// 배정 한자(음절별 글자, null = 배정 없음) 중 그 자원오행 글자가 있는지. 이름에 쓸 수 있는 글자(HanjaSelector.IsUsableNameHanja —
    /// 불용 아님 + 뜻 있음)만 센다 — 미학 성별 판정과 같은 정의. 배정 한자가 없으면(null·전부 null) 보너스도 없다:
    /// 같은 독음의 다른 글자로 대신 판정하지 않는다. /name-analysis '용신에 부합' 배지(NameAnalysisService, 큰 카드 = 배정 한자)도 이 정의를 쓴다.
    /// </summary>
    public static bool AssignedHanjaHasElement(IReadOnlyList<string?>? syllableHanja, string element)
        => !string.IsNullOrEmpty(element) && syllableHanja != null && syllableHanja.Any(ch =>
            ch != null
            && HanjaData.FindByCharacter(ch) is { } h
            && HanjaSelector.IsUsableNameHanja(h)
            && h.FiveElement == element);
}
