using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Application.Engines;

/// <summary>
/// 한자 기반 이름 후보 생성 엔진.
///
/// 보편 작명 원리(NamingPrinciples)는 공통 모듈을 호출하고,
/// 한자 특화 로직(개인화 점수, 의미 카테고리 시너지)만 이 클래스에 남긴다.
/// </summary>
public class NamePoolEngine : INamePoolEngine
{
    private readonly ISajuCalculationService _sajuService;

    public NamePoolEngine(ISajuCalculationService sajuService)
    {
        _sajuService = sajuService;
    }

    public async Task<List<string>> GenerateCandidatesAsync(
        string lastName,
        DateTime birthDate,
        string gender,
        string tone,
        int nameLength = 2,
        IReadOnlyList<string>? preferredMeanings = null)
    {
        if (nameLength < 1 || nameLength > 3)
            throw new ArgumentException("nameLength는 1, 2, 3 중 하나여야 합니다.", nameof(nameLength));

        // 의미 키워드 정규화 — 빈/공백 제거, 소문자 통일
        var meaningKeywords = preferredMeanings?
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .ToList() ?? new List<string>();

        // ── 1. 사주로 부족/강한 오행 파악 ───────────────────────────────
        var sajuChart = _sajuService.CalculateChart(birthDate);
        var lackingElements = sajuChart.MissingElements;
        var strongElements  = sajuChart.FiveElementCount
            .Where(kv => kv.Value >= 2).Select(kv => kv.Key).ToList();

        // ── 2. 전체 한자 → 성별/톤 필터 → 개인화 점수 산출 ─────────────
        var allHanja = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1)
            .Where(h => !HanjaData.IsForbiddenNameHanja(h.Character))   // 불용한자(부정적 의미) 배제
            .ToList();

        if (gender == "male")
            allHanja = allHanja.Where(h => h.GenderPref != HanjaData.GenderPreference.Female).ToList();
        else if (gender == "female")
            allHanja = allHanja.Where(h => h.GenderPref != HanjaData.GenderPreference.Male).ToList();

        if (tone == "soft")
            allHanja = allHanja.Where(h => h.TonePref != HanjaData.TonePreference.Strong).ToList();
        else if (tone == "strong")
            allHanja = allHanja.Where(h => h.TonePref != HanjaData.TonePreference.Soft).ToList();

        // ── 3. 발음별 대표 한자 추출 (개인화 점수 최고인 것 1개/발음) ────
        // 의미 키워드 매칭은 대표 한자 선택과 점수 산출 모두에 반영.
        // 음절 점수는 RankByReading — 대표(보이는 글자)는 약자를 양보하고, 약자 양보로 음절이 잃은 글자 품질은 돌려주되
        // 오행·성별·톤·키워드 가산은 대표 글자 것만 쓴다(2026-12-02 — 아래 RankByReading·SyllableScore 주석).
        double Bonus(HanjaData.HanjaInfo h) => CalcPersonalBonus(h, lackingElements, strongElements, gender, tone, meaningKeywords);
        var uniqueByReading = RankByReading(allHanja, Bonus);

        // '담고 싶은 의미' 키워드 한자(2026-11-27 사용자 결정 A — MeaningKeywordHanja): 키워드 뜻이 맞은 음절은 그 한자를 대표로 두고,
        // 풀 상위 45 밖이어도 풀에 넣고, 그 음절이 든 이름은 상위 100 에 자리를 남긴다. 옛 동작은 뜻 문자열 부분 일치 가점(+220)뿐이라
        // 성 '이' + '바다'의 상위 10 이 키워드 없을 때와 같았다. 채점에서 그 음절을 키워드 한자로 두는 것은 RecommendationService(HanjaPicks).
        var keywordTable = MeaningKeywordHanja.Match(meaningKeywords, gender, tone);
        if (keywordTable.Count > 0)
        {
            // 키워드 한자가 대표가 된 음절도 같은 음절 점수 규칙(SyllableScore — 그 음절의 약자 품질 + 키워드 한자의 가산)
            var groups = allHanja.GroupBy(h => h.Reading).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            uniqueByReading = uniqueByReading
                .Select(x => keywordTable.TryGetValue(x.hanja.Reading, out var m) && m.Hanja.Reading == x.hanja.Reading
                    ? (hanja: m.Hanja, score: SyllableScore(groups[x.hanja.Reading], m.Hanja, Bonus))
                    : x)
                .OrderByDescending(x => x.score)
                .ToList();
        }

        // 복성(남궁/선우 등)이면 1음절 이름도 포함
        if (SurnameData.IsTwoCharSurname(lastName))
        {
            var oneCharResult = uniqueByReading
                .Take(60)
                .Select(x => x.hanja.Reading)
                .Where(r => NamingPrinciples.SurnameRejectReason(lastName, r) == null) // 금칙어 + 성과 같은 글자(남궁 + 궁)
                .Take(30)
                .ToList();
            if (nameLength == 1)
                return await Task.FromResult(oneCharResult);
        }

        if (nameLength == 1)
        {
            return await Task.FromResult(
                uniqueByReading
                    .Select(x => x.hanja.Reading)
                    .Where(r => NamingPrinciples.SurnameRejectReason(lastName, r) == null)
                    .Take(50).ToList());
        }

        // ── 4. 조합 생성 + 조합 품질 점수 ──────────────────────────────
        var firstPool  = uniqueByReading.Take(45).ToList();
        var secondPool = uniqueByReading.Take(45).ToList();
        if (keywordTable.Count > 0)
        {
            // 키워드 음절(대표 독음이 그 음절인 키워드 한자)이 풀 밖이면 두 풀 끝에 더한다
            foreach (var x in uniqueByReading.Skip(45)
                         .Where(x => keywordTable.TryGetValue(x.hanja.Reading, out var m) && m.Hanja.Character == x.hanja.Character))
            {
                firstPool.Add(x);
                secondPool.Add(x);
            }
        }

        var combinations = new List<(string name, double score)>(2000);

        foreach (var (h1, s1) in firstPool)
        {
            double surnameFlow = NamingPrinciples.EvalSurnameFlow(lastName, h1.Reading);

            foreach (var (h2, s2) in secondPool)
            {
                if (h1.Reading == h2.Reading) continue;

                var name = h1.Reading + h2.Reading;

                if (NamingPrinciples.IsTrendyName(name)) continue;
                // 생성 경로 공용 거르기(2026-11-27 BE-4): 성과 같은 첫 글자(이 + 이X), 두음 위반 첫 음절(자모 규칙 — 옛 DueumMap 은 린·란·랑·뢰·녀 등이 빠졌다),
                // 이름 안·성과 이름 경계의 금칙어, 생활어 충돌, 부정 동음, 생성 전용 낱말 이름(우천·남아·용서), 끝 음절 '자'
                if (NamingPrinciples.CommonRejectReason(lastName, name) != null) continue;

                // 이름다움이 낮은 조합은 풀에서 제외 (음운만 매끄러운 비이름 차단)
                double nameLikeness = NamingPrinciples.EvalNameLikeness(h1.Reading, h2.Reading);
                if (nameLikeness < 0.5) continue;

                double pairScore =
                    (s1 + s2) * 0.5                                                            // 개인화 점수 평균
                    + nameLikeness * 350                                                       // 이름다움 (비이름 음절 조합 배제)
                    + NamingPrinciples.EvalGenderSyllableFit(h1.Reading, h2.Reading, gender) * 220 // 성별 어미 적합 (여아에 남성형 어미 회피)
                    + surnameFlow * 250                                                        // 성씨 연음 (보편)
                    + NamingPrinciples.EvalOhaengSynergy(h1.Reading, h2.Reading) * 180         // 음령오행 상생 (보편)
                    + EvalSemanticSynergy(h1, h2) * 120                                        // 의미 카테고리 시너지 (한자 특화)
                    + NamingPrinciples.EvalRhythm(h1.Reading, h2.Reading) * 100                // 받침 리듬 (보편)
                    + NamingPrinciples.EvalInitialDiversity(h1.Reading, h2.Reading) * 80       // 초성 다양성 (보편)
                    + NamingPrinciples.EvalAwkwardCombination(h1.Reading, h2.Reading) * 120    // 어색 자음 결합 회피
                    + NamingPrinciples.EvalConsonantEcho(h1.Reading, h2.Reading) * 60          // 받침 에코 감점
                    + NamingPrinciples.EvalForeignPhonotactics(name) * 80                      // 외래어 발음 회피
                    + NamingPrinciples.EvalSyllableLengthBalance(lastName, name) * 90          // 음절 길이 균형
                    + NamingPrinciples.EvalConsonantAssimilation(h1.Reading, h2.Reading) * 70  // 종성-초성 동화/경음화
                    + NamingPrinciples.EvalVowelMonotony(h1.Reading, h2.Reading) * 50;         // 모음 단조성 회피

                combinations.Add((name, pairScore));
            }
        }

        // ── 5. 다양성 캡 + 상위 100개 선발 ────────────────────────────
        // 점수순 정렬 → 첫글자당 최대 3개 → 둘째글자당 최대 3개 → 전체 상위 100개
        var capped = combinations
            .OrderByDescending(x => x.score)
            .GroupBy(x => x.name[0])
            .SelectMany(g => g.Take(3))
            .GroupBy(x => x.name[1])
            .SelectMany(g => g.Take(3))
            .OrderByDescending(x => x.score)
            .ToList();
        var result = capped.Take(100).Select(x => x.name).ToList();

        // 키워드 이름 자리 — 키워드 음절이 든 이름 상위 KeywordNameReserve 개(그 안에서 같은 음절은 3번까지)가 목록에 없으면 넣는다.
        // 위 다양성 캡(첫·둘째 글자마다 3개)은 키워드 이름에 걸지 않는다 — 걸면 '해수'가 '윤수·한수·하수' 뒤라 잘려 키워드 이름이 0~1개만 남았다.
        // 100 개를 넘으면 키워드 없는 끝 이름부터 뺀다. 최종 순위는 RankerEngine(미학·조화)이 정하고, 상위 10 에 키워드 이름이 최소 몇 개 오르는지도 거기서 보장한다.
        if (keywordTable.Count > 0)
        {
            bool HasKeyword(string n) => MeaningKeywordHanja.MatchesIn(n, keywordTable).Count > 0;
            var reserved = new List<string>();
            var syllableUse = new Dictionary<char, int>();
            foreach (var (name, _) in combinations.OrderByDescending(x => x.score))
            {
                if (reserved.Count >= KeywordNameReserve) break;
                if (!HasKeyword(name) || reserved.Contains(name)) continue;
                if (syllableUse.GetValueOrDefault(name[0]) >= 3 || syllableUse.GetValueOrDefault(name[1]) >= 3) continue;
                reserved.Add(name);
                syllableUse[name[0]] = syllableUse.GetValueOrDefault(name[0]) + 1;
                syllableUse[name[1]] = syllableUse.GetValueOrDefault(name[1]) + 1;
            }
            var missing = reserved.Where(n => !result.Contains(n)).ToList();
            if (missing.Count > 0)
            {
                var keep = new HashSet<string>(reserved, StringComparer.Ordinal);
                var drop = result.AsEnumerable().Reverse().Where(n => !keep.Contains(n) && !HasKeyword(n))
                    .Take(Math.Max(0, result.Count + missing.Count - 100)).ToHashSet(StringComparer.Ordinal);
                var scoreOf = combinations.GroupBy(x => x.name, StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.Max(x => x.score), StringComparer.Ordinal);
                result = result.Where(n => !drop.Contains(n)).Concat(missing)
                    .OrderByDescending(n => scoreOf[n])
                    .ToList();
            }
        }

        if (nameLength == 3)
        {
            return await Task.FromResult(
                GenerateThreeCharCandidates(lastName, firstPool, secondPool, uniqueByReading));
        }

        return await Task.FromResult(result);
    }

    /// <summary>키워드 음절이 든 이름을 후보 100 개 안에 남기는 개수(랭커가 상위 10 에 고를 여유).</summary>
    public const int KeywordNameReserve = 12;

    // ═══════════════════════════════════════════════════════════════
    // 개인화 한자 점수 (한자 특화 — HanjaInfo 메타데이터 필요)
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// 이름 뜻으로 약한 한자(평범한 사물·허사 훈)를 발음별 대표 선택에서 뒤로 미는 감점.
    /// −3000: Core_v1 가점(+2000)까지 지배해야 함 — 대표는 이후 HanjaSelector가 실제 배정할(비약자) 한자와 근사해야
    /// 오행/성별 가산이 엉뚱한 글자 기준으로 계산되지 않는다(革=가죽이 대표면 점수는 革의 오행, 배정·표시는 爀 — 불일치, 2026-07-15).
    /// 대안 없으면 여전히 선택되고, 그 음절은 이 감점을 진 채 줄을 선다(약자뿐인 음절 — 토·녀·북 — 은 지금처럼 풀 뒤쪽).
    /// </summary>
    public const double WeakRepresentativePenalty = 3000;

    /// <summary>
    /// 발음별 대표 한자와 음절 점수 — 음절마다 한 줄, 음절 점수 내림차순.
    /// <list type="bullet">
    /// <item>대표(<c>hanja</c> — 카드에 보일 글자의 근사)는 관련도 − 약자 감점 + 개인화 가산이 가장 높은 글자. 약자는 같은 독음에 대안이 있으면 양보한다(옛 규칙 그대로).</item>
    /// <item>음절 점수(<c>score</c>)는 <see cref="SyllableScore"/> — 약자 양보로 음절이 잃은 글자 품질만 돌려주고, 오행·성별·톤·키워드 가산과
    /// 성별·톤·오행 값 보유 가점은 대표 글자 것만 쓴다.</item>
    /// </list>
    /// 2026-12-02(사용자 결정 2 '추천대로'): 옛 코드는 양보한 대표 글자의 점수(관련도 + 가산)로 음절을 줄 세워, 硏 을 weak 로 넣자(2026-12-01)
    /// 부족 오행이 金·水 인 날(dump-gen 2026-01-20)에 '연'의 대표가 硏(金 +350, 빈출) → 沿(水 +350, 빈출 아님 — 관련도 295 낮음)으로 바뀌며 음절이
    /// 풀 상위 45 밖(중립 톤 66~68위)으로 밀려 standard 탭 태연 泰硏(출생 5,702명)이 0줄이 됐다.
    /// 필수 글자 짝 음절 풀(<see cref="RequiredCharEngine.RankByReading"/>)은 약자 포함 최고점(가산까지 그 약자 것)으로 줄 세우지만, 기본 풀에는
    /// 革/爀 결정(풀 점수의 오행·성별 가산은 배정 글자를 따른다 — 2026-07-15)이 있어 같은 규칙을 쓰지 않는다. 그 규칙과 대표 가산에 약자 품질을
    /// 얹는 안(빌려 오기만 하고 문턱 없음)은 dump-gen smart 654호출에서 standard 1위가 405·510호출(값 보유 가점까지 빌리면 514) 바뀌었다 — 뒤의 것은 한 글자의
    /// 품질에 다른 글자의 가산을 붙인, 어느 글자도 갖지 못한 점수를 만들어(빈 = 嬪 품질 + 霦 水·여·부드러움 가산, 여·부드러움 361위 → 1위) 革/爀 이 막으려던 어긋남을 반대로 냈다.
    /// 지금 규칙(아래 문턱)은 같은 격자에서 1위 99호출·상위 10 530호출이 바뀌고 태연 0 → 145줄(최고 1위)이다.
    /// </summary>
    public static List<(HanjaData.HanjaInfo hanja, double score)> RankByReading(
        IEnumerable<HanjaData.HanjaInfo> usable, Func<HanjaData.HanjaInfo, double> personalBonus)
        => usable
            .GroupBy(h => h.Reading)
            .Select(g =>
            {
                var group = g.ToList();
                var shown = group
                    .OrderByDescending(h => RepresentativeScore(h, personalBonus))
                    .ThenBy(h => h.Character, StringComparer.Ordinal)
                    .First();
                return (hanja: shown, score: SyllableScore(group, shown, personalBonus));
            })
            .OrderByDescending(x => x.score)
            .ToList();

    /// <summary>
    /// 음절 점수 = 대표의 옛 점수(관련도 + 가산) + max(0, 돌려줄 약자의 글자 품질 − 대표의 글자 품질).
    /// <list type="bullet">
    /// <item>돌려줄 약자 = 같은 음절의 약자 가운데 이 요청의 개인화 가산이 대표 이상인 글자 — 약자로 정하기 전이라면 그 음절이 적어도
    /// '그 약자의 품질 + 대표의 가산'을 받았을 글자다(약자 양보로 잃은 몫만 돌려준다). 가산이 대표보다 낮은 약자(革 과다 오행 −120 · 爀 부족 오행 +350)는 빌려 오지 않는다.</item>
    /// <item>글자 품질 = 관련도 − 값 보유 가점(<see cref="ValuePresenceScore"/> — 오행·성별·톤 값이 있으면 +20·+5·+5). 남는 것은 Core·기본 영역·인명용 목록·빈출·뜻·갈래·획수로
    /// 요청과 무관하다. 값 보유 가점까지 빌리면 主(남·강함 값) 4020 이 周 4010 을 이겨 '주'가 풀 59위 → 9위로 오르는 식의 동점대 뒤섞임이 났다.</item>
    /// </list>
    /// 그래서 음절 점수에 들어가는 가산·값 보유 가점은 늘 대표 글자 것이고, 약자의 오행·성별·톤 값은 '빌려 올지' 문턱에만 쓰인다.
    /// 대표가 약자면(대안 없음 — 토·녀·북) 옛 점수 그대로(약자 감점 포함). 돌려줄 약자가 없으면 옛 점수와 같은 값이다.
    /// <paramref name="syllableHanja"/> 는 그 음절의 후보 글자(성별·톤·불용 거르기 뒤) — 거른 반대 성별·반대 톤 약자는 빌려 오지 않는다.
    /// </summary>
    public static double SyllableScore(
        IReadOnlyList<HanjaData.HanjaInfo> syllableHanja, HanjaData.HanjaInfo shown, Func<HanjaData.HanjaInfo, double> personalBonus)
    {
        double score = RepresentativeScore(shown, personalBonus);
        if (HanjaData.IsWeakGivenNameHanja(shown.Character)) return score;

        double shownBonus = personalBonus(shown);
        double shownQuality = GlyphQuality(shown);
        double lent = shownQuality;
        foreach (var h in syllableHanja)
        {
            if (h.Reading != shown.Reading || !HanjaData.IsWeakGivenNameHanja(h.Character)) continue;
            if (personalBonus(h) < shownBonus) continue;
            lent = Math.Max(lent, GlyphQuality(h));
        }
        return score + (lent - shownQuality);
    }

    /// <summary>
    /// 관련도(<see cref="HanjaData.CalculateRelevanceScore"/>) 가운데 오행·성별·톤 값이 '있다'는 가점 — 오행 +20, 성별 값 +5(<see cref="HanjaData.GenderLabelRelevanceBonus"/>),
    /// 톤 값 +5. 글자의 오행·성별·톤 값에 따라 달라지는 몫이라 음절 점수에는 대표 글자 것만 쓴다. 관련도 산식을 바꾸면 함께 고칠 것
    /// (<c>NamePoolWeakYield1202Tests.GlyphQuality_IgnoresElementGenderToneValues</c> 가 값만 바꾼 글자로 대조한다).
    /// </summary>
    public static double ValuePresenceScore(HanjaData.HanjaInfo h)
        => (string.IsNullOrEmpty(h.FiveElement) ? 0 : 20)
           + (h.GenderPref != HanjaData.GenderPreference.Neutral ? HanjaData.GenderLabelRelevanceBonus : 0)
           + (h.TonePref != HanjaData.TonePreference.Neutral ? 5 : 0);

    /// <summary>글자 품질 = 관련도 − 값 보유 가점 — 요청·글자의 오행·성별·톤 값과 무관한 몫</summary>
    public static double GlyphQuality(HanjaData.HanjaInfo h) => HanjaData.CalculateRelevanceScore(h) - ValuePresenceScore(h);

    /// <summary>대표 고르기 점수 = 관련도 − 약자 감점 + 개인화 가산(옛 CalcPersonalizedScore 와 같은 값)</summary>
    private static double RepresentativeScore(HanjaData.HanjaInfo h, Func<HanjaData.HanjaInfo, double> personalBonus)
        => HanjaData.CalculateRelevanceScore(h)
           - (HanjaData.IsWeakGivenNameHanja(h.Character) ? WeakRepresentativePenalty : 0)
           + personalBonus(h);

    /// <summary>
    /// 개인화 가산 — 요청(부족·과다 오행, 성별, 톤, 의미 키워드)에 따라 글자마다 달라지는 몫. 음절 점수에는 대표 글자의 이 값만 들어간다.
    /// </summary>
    private static double CalcPersonalBonus(
        HanjaData.HanjaInfo h,
        List<string> lackingElements,
        List<string> strongElements,
        string gender,
        string tone,
        IReadOnlyList<string>? meaningKeywords = null)
    {
        double score = 0;

        if (!string.IsNullOrEmpty(h.FiveElement))
        {
            if (lackingElements.Contains(h.FiveElement)) score += 350;
            else if (strongElements.Contains(h.FiveElement)) score -= 120;
        }

        if (gender == "male"   && h.GenderPref == HanjaData.GenderPreference.Male)   score += 160;
        if (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Female) score += 160;

        if (tone == "soft"   && h.TonePref == HanjaData.TonePreference.Soft)   score += 110;
        if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Strong) score += 110;

        if (tone == "soft"   && h.TonePref == HanjaData.TonePreference.Strong) score -= 80;
        if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft)   score -= 80;

        // 의미 선호 키워드 매칭 가산 — Meaning / Category / CategoryTags 모두 검사
        // 매칭 1건당 +220, 다중 매칭은 누적 (최대 +500 캡)
        if (meaningKeywords is { Count: > 0 })
        {
            int matchCount = 0;
            foreach (var kw in meaningKeywords)
            {
                if (string.IsNullOrEmpty(kw)) continue;
                if (!string.IsNullOrEmpty(h.Meaning) && h.Meaning.Contains(kw)) { matchCount++; continue; }
                if (!string.IsNullOrEmpty(h.Category) && h.Category.Contains(kw)) { matchCount++; continue; }
                if (h.CategoryTags != null && h.CategoryTags.Any(t => t.Contains(kw))) { matchCount++; continue; }
            }
            if (matchCount > 0)
            {
                score += Math.Min(500, matchCount * 220);
            }
        }

        return score;
    }

    // ═══════════════════════════════════════════════════════════════
    // 의미 카테고리 시너지 (한자 특화 — HanjaInfo.Category 필요)
    // ═══════════════════════════════════════════════════════════════
    //
    // 서로 다른 카테고리 조합이 의미가 더 풍부.
    // 자연(海)+덕목(恩) > 덕목+덕목(善+德) > 기타+기타

    private static double EvalSemanticSynergy(HanjaData.HanjaInfo h1, HanjaData.HanjaInfo h2)
    {
        var c1 = h1.Category ?? "";
        var c2 = h2.Category ?? "";

        if (c1 == "기타" || c2 == "기타" || string.IsNullOrEmpty(c1) || string.IsNullOrEmpty(c2))
            return 0.30;

        if (c1 != c2) return 1.0;
        return c1 == "자연" ? 0.65 : 0.50;
    }

    // ═══════════════════════════════════════════════════════════════
    // 3글자 이름 생성
    // ═══════════════════════════════════════════════════════════════

    private static List<string> GenerateThreeCharCandidates(
        string lastName,
        List<(HanjaData.HanjaInfo hanja, double score)> first,
        List<(HanjaData.HanjaInfo hanja, double score)> second,
        List<(HanjaData.HanjaInfo hanja, double score)> all)
    {
        var thirdPool = all.Take(25).ToList();
        var combinations = new List<(string name, double score)>();

        foreach (var (h1, s1) in first.Take(20))
        foreach (var (h2, s2) in second.Take(20))
        {
            if (h1.Reading == h2.Reading) continue;
            // 2음절 경로와 같은 첫 음절 검사 — 두음 위반(자모 규칙)·성과 같은 첫 글자(2026-11-27 BE-4)
            if (NamingPrinciples.ViolatesInitialDueum(h1.Reading[0]) || NamingPrinciples.StartsWithChildSurname(lastName, h1.Reading)) continue;

            foreach (var (h3, s3) in thirdPool)
            {
                if (h3.Reading == h1.Reading || h3.Reading == h2.Reading) continue;

                var name = h1.Reading + h2.Reading + h3.Reading;
                if (NamingPrinciples.SurnameRejectReason(lastName, name) != null) continue; // 이름 안 + 성과 이름 경계의 금칙어

                double score = (s1 + s2 + s3) / 3.0
                    + NamingPrinciples.EvalOhaengSynergy(h1.Reading, h2.Reading) * 150
                    + EvalSemanticSynergy(h1, h3) * 100
                    + NamingPrinciples.EvalInitialDiversity(h1.Reading, h2.Reading) * 60;

                combinations.Add((name, score));
            }
        }

        return combinations
            .OrderByDescending(x => x.score)
            .GroupBy(x => x.name[0])
            .SelectMany(g => g.Take(3))
            .OrderByDescending(x => x.score)
            .Take(100)
            .Select(x => x.name)
            .ToList();
    }
}
