using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using NameForm.Application.Services;

namespace NameForm.Application.Engines;

/// <summary>
/// 필수 글자 포함 이름 추천 엔진.
///
/// 개인화 한자 점수(사주/성별/톤) + 보편 작명 원리(NamingPrinciples) 기반 정렬.
/// 필수 글자는 위치(first/last/any)에 따라 고정되고, 나머지 한 글자를 품질순으로 조합.
/// 짝 글자 한자는 불용한자를 배제하고, 약한 한자는 동음 대안이 있으면 양보한다(HanjaSelector 관행).
/// </summary>
public class RequiredCharEngine : IRequiredCharEngine
{
    private readonly ISajuCalculationService _sajuService;

    // 생활어·친족어 완전 일치 목록(옛 EverydayWordNames·KinshipOrNegativeWordNames)은 2026-11-27 BE-4 에 공용
    // ForbiddenWordData.GeneratedEverydayNouns·GeneratedNegativeOrKinshipWords 로 옮겼다 — 기본 추천·쌍둥이도 같은 목록을 쓴다.
    // 넣는 기준(부정·놀림·친족은 실명 수와 무관, 중립 낱말은 실명 10명 미만)은 그대로다. AestheticEngine·/name 점수는 그 목록을 읽지 않는다.

    /// <summary>짝 글자 후보 풀 크기 — 발음별 대표 한자를 개인화 점수순으로 이만큼만 조합한다.</summary>
    private const int PartnerPoolSize = 80;

    /// <summary>
    /// '어디든' 위치에서 한 자리(첫·끝)가 결과 50개 가운데 차지할 수 있는 상한(2026-11-27 required-char-any-cap).
    /// 옛 다양성 캡(GroupBy(Name[1]).Take(5))은 any 모드에서 끝 자리 후보가 모두 같은 키(필수 글자)라 끝 자리를 5개로 잘라, 50개 중 45개가 '서X'였다.
    /// </summary>
    private const int AnyModePerPositionCap = 35;

    /// <summary>
    /// 결과 순서에서 '실명'으로 보는 출생신고 수 — 이 수 이상 실제로 쓰인 이름(data/name-gender-stats.json, 2008~2019 합산 — 통계 파일의 하한과 같다)은
    /// 실명이 아닌 조합보다 앞에 둔다(2026-12-01 이름 품질 묶음 required.Q2). 거르지 않고 순서만 — 드문 음절은 결과 대부분이 실명이 아니다.
    /// 옛 순서(점수만)는 김·령·끝·남 1위가 유령(실명 0)·6위가 태령(224명), 김·산·끝·여 1~12위가 모두 실명 0이었고, 상위 10 의 46%가 실명이 아니었다(덤프 8b8449c).
    /// </summary>
    public const long RealNameMinBirths = 10;

    public RequiredCharEngine(ISajuCalculationService sajuService)
    {
        _sajuService = sajuService;
    }

    public async Task<List<RequiredCharCandidate>> GenerateCandidatesAsync(
        string lastName,
        string requiredChar,
        string position,
        DateTime birthDate,
        string gender,
        string tone,
        string? requiredHanja = null)
    {
        requiredChar = requiredChar?.Trim() ?? string.Empty;

        // 항렬자(한자) 우선 — 한자가 있으면 자리마다 쓸 독음을 한자와 글자 칸에서 정한다(ReadingFormsOf — 첫 자리 두음 꼴, 끝 자리 본음.
        // 글자 칸이 대표 본음·두음 짝 밖의 독음이면 두 자리 모두 그 글자 — 行 + 행 = 행X·X행).
        // 옛 코드는 사전 대표 독음 하나(烈 렬·來 내)를 두 자리에 똑같이 써 '렬호'(→ 열호)·'윤내'(→ 윤래)가 나왔고,
        // 글자 칸이 있으면 독음이 맞는지 보지 않아 /search 의 '준' + 民 이 '김유준 · 있을 유 + 백성 민'이 됐다(2026-11-27 required-char-hanja-reading).
        HanjaData.HanjaInfo? fixedHanja = null;
        RequiredHanjaForms? forms = null;
        if (!string.IsNullOrWhiteSpace(requiredHanja))
        {
            var hanjaChar = requiredHanja.Trim();
            // FindByCharacter — IME 가 낸 호환 한자(金 U+F90A 등)도 통합 한자 항목으로 찾는다(사전은 통합 쪽에 병합)
            if (hanjaChar.Length == 1 && HanjaData.FindByCharacter(hanjaChar) is { } hi)
            {
                // 글자 칸이 한자의 독음(두음 꼴 포함 — HanjaInput.ReadsAs, /evaluate 와 같은 판정)이 아니면 계산하지 않는다(컨트롤러가 먼저 400)
                var problem = RequiredReadingProblem(requiredChar, hi);
                if (problem != null) throw new ArgumentException(problem);
                fixedHanja = hi;
                // 글자 칸이 있으면 그 독음이 기준이다(2026-11-27 검토 — 옛 1차 수정은 대표 본음으로 덮어써 '행' + 行 이 50개 모두 '항X'였다)
                forms = ReadingFormsOf(hi, requiredChar);
            }
            else
            {
                // 사전에 없는 한자 → 일반 글자 모드로 폴백 (requiredChar 비어있으면 빈 결과)
            }
        }

        if (forms == null && string.IsNullOrWhiteSpace(requiredChar))
            return new List<RequiredCharCandidate>();
        // 첫 자리에 쓰는 필수 음절 — 항렬자는 두음 꼴(烈 → 열, 李 + 리 → 이), 글자 모드는 사용자가 넣은 그대로(리·류도 사용자가 고른 표기)
        var leadSyllable = forms?.Lead ?? requiredChar;
        // 짝 글자 풀에서 뺄 독음 — 필수 음절과 같은 소리(렬렬·열열)
        var requiredSounds = forms?.AllSyllables ?? new HashSet<string>(StringComparer.Ordinal) { requiredChar };
        if (forms != null) requiredChar = forms.Base;

        position = (position ?? "any").ToLower();
        if (position != "first" && position != "last") position = "any";

        // 아래 비교가 모두 소문자 리터럴이라, "Male"/"Soft"처럼 대문자로 들어오면 성별·톤이 통째로 무시됐다
        // (실측: 같은 조건 Male/Neutral vs male/neutral 50개 중 43개만 겹침). 스마트 서비스와 같은 정규화.
        gender = (gender ?? "none").Trim().ToLowerInvariant();
        tone = (tone ?? "neutral").Trim().ToLowerInvariant();

        // 1. 사주 → 부족/강한 오행
        var sajuChart = _sajuService.CalculateChart(birthDate);
        var lackingElements = sajuChart.MissingElements;
        var strongElements  = sajuChart.FiveElementCount
            .Where(kv => kv.Value >= 2).Select(kv => kv.Key).ToList();

        // 2. 필수 글자에 매칭되는 한자 설명
        //    항렬자가 지정되면 그 한자만, 아니면 발음에 매칭되는 모든 한자
        List<HanjaData.HanjaInfo> requiredHanjaList;
        if (fixedHanja != null)
        {
            requiredHanjaList = new List<HanjaData.HanjaInfo> { fixedHanja };
        }
        else
        {
            // 표시 정렬 단일 경로 — 불용한자·뜻 없는 글자 제외, 빈출(약자 제외) 우선.
            requiredHanjaList = HanjaSelector.OrderForDisplay(HanjaData.FindByReading(requiredChar)).ToList();
        }
        var requiredHanjaDescriptions = requiredHanjaList
            .Where(h => !string.IsNullOrEmpty(h.Meaning))
            .Select(h => $"{h.Character}({h.Meaning})")
            .Take(3)
            .ToList();

        // 3. 필수 글자가 아닌 한자 → 성별/톤 필터 → 개인화 점수
        //    불용한자(汚 더러울·弱 약할·罔 없을 등)는 짝 글자 후보에서 배제 — 생성 경로 공통 규칙.
        var allHanja = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1
                && !string.IsNullOrEmpty(h.Meaning) && !requiredSounds.Contains(h.Reading)
                && !HanjaData.IsForbiddenNameHanja(h.Character))
            .ToList();

        allHanja = FilterGenderTone(allHanja, gender, tone);

        // 발음별 대표 한자 (개인화 점수 최고) + 정렬
        //    약한 한자(嬪 아내·眼 눈 등)는 같은 발음에 대안이 있으면 양보 — 배제가 아니라 뒤로(발음 소실 없음).
        var rankedByReading = allHanja
            .GroupBy(h => h.Reading)
            .Select(g => g
                .OrderBy(h => HanjaData.IsWeakGivenNameHanja(h.Character) ? 1 : 0)
                .ThenByDescending(h => CalcPersonalizedScore(h, lackingElements, strongElements, gender, tone))
                .ThenBy(h => h.Character, StringComparer.Ordinal)
                .First())
            .Select(h => (hanja: h, score: CalcPersonalizedScore(h, lackingElements, strongElements, gender, tone)))
            .OrderByDescending(x => x.score)
            .ToList();

        // 짝 글자가 둘째 음절(필수 글자가 앞) — 상위 80개로 후보 풀 제한
        var trailingPool = rankedByReading.Take(PartnerPoolSize).ToList();
        // 짝 글자가 첫 음절(필수 글자가 뒤) — 두음 독음을 빼고, 위 풀의 최저 점수 이상만 (BuildLeadingPool)
        var leadingPool = BuildLeadingPool(rankedByReading);

        // 4. 조합 생성 + 작명 스킬 점수
        var scored = new List<(RequiredCharCandidate cand, double score)>();

        // 완성 이름 품질 검사(NamingPrinciples.CompletedNameRejectReason — 쌍둥이와 같은 관문)에 넘길 정규화 성별
        // 성과 같은 첫 글자는 사용자가 '첫 글자'로 직접 고른 경우만 남긴다(이 + 이 + first). '어디든'이면 끝 자리(X이)만 쓴다
        bool allowSurnameStart = position == "first";

        if (position == "first" || position == "any")
        {
            foreach (var (h, hScore) in trailingPool)
                TryAddCandidate(scored, lastName, leadSyllable + h.Reading, "first", leadSyllable,
                    requiredHanjaList, requiredHanjaDescriptions, h, hScore, fixedHanja, gender, allowSurnameStart);
        }

        if (position == "last" || position == "any")
        {
            foreach (var (h, hScore) in leadingPool)
            {
                // 끝 자리 필수 음절 — 항렬자는 본음(烈 렬·來 래), 렬·률은 모음·ㄴ 받침 뒤 열·율(한글 맞춤법 제11항 붙임 1 — 준열·서율)
                var tail = forms?.TailAfter(h.Reading[^1]) ?? requiredChar;
                TryAddCandidate(scored, lastName, h.Reading + tail, "last", tail,
                    requiredHanjaList, requiredHanjaDescriptions, h, hScore, fixedHanja, gender, allowSurnameStart);
            }
        }

        // 5. 정렬 + 상위 50개. 옛 다양성 캡(GroupBy(Name[last ? 0 : 1]).Take(5))은 first·last 모드에서는 짝 글자가 자리마다 하나라 아무 일도 하지 않고,
        //    any 모드에서는 끝 자리 후보가 모두 같은 키(필수 글자)라 끝 자리를 5개로 잘랐다 — 점수가 더 높은 'X서'가 빠지고 '서박·서팽'이 그 자리를 채웠다.
        //    캡을 지우고, any 모드는 한 자리가 50개를 독차지하지 않게 자리마다 35개까지만 받은 뒤 다시 점수순으로(2026-11-27 required-char-any-cap).
        //    걸러 낸 뒤 50개가 안 되면 적게 낸다 — 하위 이름으로 채우지 않는다.
        //    순서의 첫 열쇠는 실명 여부(RealNameMinBirths — 2026-12-01 required.Q2), 그 안은 옛 점수순 그대로(안정 정렬). 자리마다 35개를 받을 때도 같은 열쇠라
        //    any 모드는 각 자리의 실명을 먼저 받고, 받는 개수(자리마다 min(35, n) → 50)는 옛 규칙과 같다 — 거르지 않으니 빈 결과·50개 미만 호출 수가 바뀌지 않는다.
        var result = scored
            .Select(x => (x.cand, x.score, real: IsRealName(x.cand.Name)))
            .GroupBy(x => x.cand.Position)
            .SelectMany(g => g.OrderByDescending(x => x.real).ThenByDescending(x => x.score)
                .Take(position == "any" ? AnyModePerPositionCap : 50))
            .OrderByDescending(x => x.real).ThenByDescending(x => x.score)
            .Take(50)
            .Select(x => x.cand)
            .ToList();

        return await Task.FromResult(result);
    }

    /// <summary>
    /// 항렬자 한자가 자리마다 쓰는 독음 — <see cref="Lead"/> 첫 자리(두음 꼴), <see cref="Base"/> 본음.
    /// 끝 자리는 <see cref="TailAfter"/>(본음, 다만 렬·률은 모음·ㄴ 받침 뒤에서 열·율 — 한글 맞춤법 제11항 붙임 1, 출생신고 통계도 서율 13,784 · 서률 29, 준열 291 · 준렬 28).
    /// </summary>
    /// <param name="TailUsesLead">
    /// 끝 자리에도 두음 꼴(<see cref="Lead"/>)을 쓴다 — 글자 칸에 두음 꼴을 넣었고 본음이 한 글자 금칙어일 때(年 + '연' → X연, 본음 '년').
    /// <see cref="HanjaInput.ReadsAs"/> 는 두음 꼴을 자리와 무관하게 받으므로(규칙 별표 1 '주' 1) 넣은 '연'은 끝 자리에서도 맞는 독음이다.
    /// 옛 규칙(끝 자리 본음)은 X년 을 모두 금칙어 '년'으로 걸러 年·撚·碾·秊 + '연' 끝 자리가 0개였다(기점 5d7dfff 는 글자 칸 그대로 50개 — 2026-11-27 재검토)
    /// </param>
    public sealed record RequiredHanjaForms(string Lead, string Base, HashSet<string> AllSyllables, bool TailUsesLead = false)
    {
        /// <summary>본음·두음 꼴 짝(烈 렬/열·來 래/내·樂 락/낙·李 리/이)에 드는 음절인가 — 짝이 없는 독음(民 민)은 그 하나.</summary>
        public bool IsPairForm(string syllable) => syllable == Lead || syllable == Base;

        /// <summary>앞 음절 끝 글자 <paramref name="previous"/> 뒤에 올 필수 음절.</summary>
        public string TailAfter(char previous)
        {
            if (TailUsesLead) return Lead;
            if (Base is not ("렬" or "률")) return Base;
            bool softEnding = previous >= 0xAC00 && previous <= 0xD7A3
                && ((previous - 0xAC00) % 28 is 0 or 4); // 받침 없음 또는 ㄴ(종성 4)
            return softEnding ? (Base == "렬" ? "열" : "율") : Base;
        }
    }

    /// <summary>
    /// 항렬자의 본음·두음 꼴 — 사전 독음 [대표, ...다른 독음] 가운데 두음에 걸리는 독음(초성 ㄹ·ㄴ+ㅣ계)이 있고 그 두음 꼴도 독음 목록에 있으면 그것이 본음이다
    /// (烈 렬/열 → 본음 렬, 來 내/래 → 본음 래, 樂 낙/락/악/요 → 본음 락 — 대표 독음 '낙'이 락의 두음 꼴이라 첫 자리는 그대로 낙).
    /// 그런 짝이 없으면 대표 독음이 본음이다(民 민·俊 준). 첫 자리는 본음의 두음 꼴(HanjaInput.ReadsAs 가 받는 꼴).
    /// </summary>
    public static RequiredHanjaForms ReadingFormsOf(HanjaData.HanjaInfo hanja)
    {
        var readings = new[] { hanja.Reading }.Concat(hanja.AlternateReadings ?? new List<string>())
            .Where(r => !string.IsNullOrEmpty(r) && r.Length == 1)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var baseReading = readings.FirstOrDefault(r =>
                ViolatesInitialDueum(r[0]) && readings.Contains(ApplyInitialDueum(r[0]).ToString()))
            ?? hanja.Reading;
        var lead = baseReading.Length == 1 ? ApplyInitialDueum(baseReading[0]).ToString() : baseReading;
        var all = new HashSet<string>(StringComparer.Ordinal) { lead, baseReading };
        foreach (var r in readings) all.Add(r);
        if (baseReading == "렬") all.Add("열");
        if (baseReading == "률") all.Add("율");
        return new RequiredHanjaForms(lead, baseReading, all);
    }

    /// <summary>
    /// 글자 칸에 넣은 독음 <paramref name="chosen"/>(<see cref="HanjaInput.ReadsAs"/> 를 지난 글자)을 기준으로 한 자리별 꼴.
    /// 넣은 글자가 대표 본음·두음 꼴 짝에 들면(烈 렬/열·來 래/내·樂 락/낙·李 리/이) 짝 없이 한자만 넣은 것과 같다 — 첫 자리 두음 꼴, 끝 자리 본음(렬·률은 <see cref="RequiredHanjaForms.TailAfter"/>).
    /// 다만 두음 꼴을 넣었고 본음이 한 글자 금칙어면(年 + '연' — 본음 '년') 끝 자리도 넣은 꼴이다(<see cref="RequiredHanjaForms.TailUsesLead"/>).
    /// 짝 밖의 다른 독음(行 행·更 경·樂 악·金 김·說 열)이면 그 독음이 본음이다 — 두음에 걸리지 않으니 두 자리 모두 그 글자다
    /// (2026-11-27 검토 — 1차 수정은 대표 본음으로 덮어써 '행' + 行 50개가 모두 '항', '경' + 更 이 '갱', '악' + 樂 이 '낙·락'이었다).
    /// 그 독음이 두음에 걸리는 본음의 두음 꼴로 들어왔으면(사전에 본음이 있을 때만) 그 본음이 짝이다. 비었으면 <see cref="ReadingFormsOf(HanjaData.HanjaInfo)"/>.
    /// 짝 글자 풀에서 뺄 소리(<see cref="RequiredHanjaForms.AllSyllables"/>)는 그 한자의 모든 독음에 넣은 글자를 더한 것 — 行行(행항)처럼 같은 한자가 짝으로 붙지 않게.
    /// </summary>
    public static RequiredHanjaForms ReadingFormsOf(HanjaData.HanjaInfo hanja, string? chosen)
    {
        var forms = ReadingFormsOf(hanja);
        var ch = chosen?.Trim() ?? string.Empty;
        if (ch.Length != 1) return forms;
        if (forms.IsPairForm(ch))
        {
            // 두음 꼴을 넣었는데 본음이 한 글자 금칙어면(年 — '년') 끝 자리도 넣은 꼴 — 본음으로 쓰면 그 자리 이름이 모두 금칙어로 걸러진다.
            // 품질 거르기는 그대로다: 넣은 꼴(X연)도 같은 관문(CompletedNameRejectReason)을 지나야 남는다
            return ch == forms.Lead && ch != forms.Base && ForbiddenWordData.ContainsForbiddenWord(forms.Base)
                ? forms with { TailUsesLead = true }
                : forms;
        }
        var readings = new[] { hanja.Reading }.Concat(hanja.AlternateReadings ?? new List<string>())
            .Where(r => !string.IsNullOrEmpty(r) && r.Length == 1)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var baseReading = readings.FirstOrDefault(r =>
                ViolatesInitialDueum(r[0]) && ApplyInitialDueum(r[0]).ToString() == ch)
            ?? ch;
        var lead = ApplyInitialDueum(baseReading[0]).ToString();
        var all = new HashSet<string>(forms.AllSyllables, StringComparer.Ordinal) { ch, lead, baseReading };
        if (baseReading == "렬") all.Add("열");
        if (baseReading == "률") all.Add("율");
        return new RequiredHanjaForms(lead, baseReading, all);
    }

    /// <summary>
    /// 글자 칸과 항렬자를 함께 받았을 때 글자가 그 한자의 독음인지 — 아니면 한국어 안내 문장(컨트롤러가 400 으로 낸다), 맞거나 글자 칸이 비면 null.
    /// 판정은 /evaluate 한자 칸과 같은 <see cref="HanjaInput.ReadsAs"/>(지정 독음 + 두음 꼴). 사전에 없는 한자·비어 있는 한자는 판정하지 않는다(엔진이 글자 모드로 폴백).
    /// </summary>
    public static string? RequiredReadingProblem(string? requiredChar, string? requiredHanja)
    {
        if (string.IsNullOrWhiteSpace(requiredChar) || string.IsNullOrWhiteSpace(requiredHanja)) return null;
        var hanjaChar = requiredHanja.Trim();
        if (hanjaChar.Length != 1 || HanjaData.FindByCharacter(hanjaChar) is not { } hanja) return null;
        return RequiredReadingProblem(requiredChar, hanja);
    }

    private static string? RequiredReadingProblem(string? requiredChar, HanjaData.HanjaInfo hanja)
    {
        var ch = requiredChar?.Trim() ?? string.Empty;
        if (ch.Length == 0) return null;
        if (ch.Length == 1 && HanjaInput.ReadsAs(hanja, ch[0])) return null;
        var accepted = HanjaInput.AcceptedSyllables(hanja);
        var sounds = string.Join("·", accepted);
        // 독음이 하나면(民 민) '가운데 하나'가 아니다 — 그 글자를 조사와 함께 적는다(2026-12-01 required.Q4)
        var fix = accepted.Count == 1
            ? $"'{accepted[0]}'{KoreanUtils.EulReul(accepted[0])} 넣어 주세요."
            : $"{sounds} 가운데 하나를 넣어 주세요.";
        return $"'{ch}'{KoreanUtils.EunNeun(ch)} 항렬자 {hanja.Character}({sounds})의 독음이 아니에요. 글자 칸을 비우거나 {fix}";
    }

    /// <summary>
    /// 짝 글자가 첫 음절(필수 글자가 뒤)일 때의 후보 풀 — 두음법칙에 걸리는 독음(룡·린·련·뇨·례 등)을 빼고,
    /// 둘째 음절 풀(점수 상위 80개)의 최저 점수 이상인 독음만 최대 80개.
    /// 한글 맞춤법은 단어 첫머리에 두음 표기(용·인·연·요·예)를 원칙으로 하는데, 이 풀이 원음을 그대로 써서
    /// '룡도'가 1위에 오르고 '련민'처럼 생활어 목록(연민)을 표기만 바꿔 빠져나갔다(2026-10 BT-1).
    /// NamePoolEngine·RareSurnameEngine과 같은 관행. 필수 글자 자체가 첫 음절이면 사용자가 고른 것이라 그대로 둔다.
    /// 점수 하한이 없으면 두음 독음이 빠진 자리를 81위 아래 독음이 채웠다(2026-10-21 BE-F1 — 실측 김·여·중립·2021-05-05:
    /// 하한 4230 아래 4225점 미·매·사·춘·추·항·신·섭). 80위와 동점인 독음은 같은 품질이라 받는다(80개 상한 안에서).
    /// 남궁·민·끝·여·부드러움의 섬민·뇌민·역민·견민(纖·蕾·繹·絹)은 4340점으로 상위 80 안(62~68위)이라 이 하한과 무관하다.
    /// </summary>
    public static List<(HanjaData.HanjaInfo hanja, double score)> BuildLeadingPool(
        IReadOnlyList<(HanjaData.HanjaInfo hanja, double score)> rankedByReading,
        int poolSize = PartnerPoolSize)
    {
        if (rankedByReading.Count == 0 || poolSize <= 0)
            return new List<(HanjaData.HanjaInfo hanja, double score)>();

        double floor = rankedByReading.Take(poolSize).Min(x => x.score);
        return rankedByReading
            .Where(x => x.score >= floor && !ViolatesInitialDueum(x.hanja.Reading[0]))
            .Take(poolSize)
            .ToList();
    }

    private static void TryAddCandidate(
        List<(RequiredCharCandidate, double)> scored,
        string lastName, string name, string pos, string requiredChar,
        List<HanjaData.HanjaInfo> requiredHanjaList,
        List<string> requiredHanjaDescriptions,
        HanjaData.HanjaInfo otherHanja, double hScore,
        HanjaData.HanjaInfo? fixedHanja,
        string gender, bool allowSurnameStart)
    {
        if (!IsValidName(name)) return;
        if (NamingPrinciples.IsTrendyName(name)) return;
        int fixedIndex = pos == "first" ? 0 : 1;
        if (IsExcludedName(lastName, name, fixedIndex)) return;
        // 완성 이름 품질 검사(2026-11-27 — 인계 §3 2번): 필수 글자에 짝 음절을 모두 붙이던 결과의 서팽·서박·준패·준묘(어색한 짝 음절),
        // 남아·유아·탁아·탕아·야하(낱말), 이 + 이X(성과 같은 첫 글자), 여아 요청의 남자 이름(이름 단위 성별)을 거른다.
        // 사용자가 고른 음절(fixedIndex)의 두음·'자'·어색함은 보지 않는다 — 그 글자를 넣으라는 것이 요청이다. 한 글자 금칙어도 같다(화·병 — RequiredRejectReason).
        if (RequiredRejectReason(lastName, name, gender, fixedIndex,
                allowSurnameStart: allowSurnameStart && pos == "first") != null) return;

        double score =
            hScore * 0.5
            + NamingPrinciples.EvalSurnameFlow(lastName, name) * 250
            + NamingPrinciples.EvalOhaengSynergy(name[0].ToString(), name[1].ToString()) * 180
            + NamingPrinciples.EvalRhythm(name[0].ToString(), name[1].ToString()) * 100
            + NamingPrinciples.EvalInitialDiversity(name[0].ToString(), name[1].ToString()) * 80;

        // 항렬자(고정 한자) 모드: 해당 한자의 오행이 사주에 부합하면 보너스
        if (fixedHanja != null && !string.IsNullOrEmpty(fixedHanja.FiveElement))
        {
            // FixedHanja 정보 활용 — 사용자가 형제 한자에 의도가 있으므로 한자 시너지 가산
            score += 50; // 항렬자 모드는 의도적 선택이므로 약한 가산
        }

        scored.Add((BuildCandidate(name, pos, requiredChar, requiredHanjaList, requiredHanjaDescriptions, otherHanja, fixedHanja), score));
    }

    /// <summary>
    /// 금칙어·생활어로 거를 이름인가 — 원형과 두음 적용형 둘 다 본다.
    /// 필수 글자를 첫 음절에 고른 경우(리·류·련 등)는 그 표기를 살리되, '련민'은 '연민', '룡도'는 '용도'로 읽혀
    /// 원형 검사만으로는 생활어 목록을 빠져나가므로 두음 적용형에도 같은 검사를 건다.
    /// <paramref name="fixedIndex"/> = 사용자가 고른 음절의 자리(없으면 -1) — 그 음절이 면제되는 한 글자 금칙어(<see cref="IsExemptForbiddenSyllable"/> — 화·병)면
    /// 그 자리의 한 글자 매칭만 건너뛴다. 두음 적용형은 첫 음절만 바꾸므로 같은 자리를 그대로 쓴다.
    /// </summary>
    public static bool IsExcludedName(string lastName, string name, int fixedIndex = -1)
    {
        if (string.IsNullOrEmpty(name)) return false;
        // 면제 판정은 원형 이름으로 한 번 — 두음 적용형(리화 → 이화)은 실명 여부가 다를 수 있다
        int exemptIndex = ExemptForbiddenIndex(name, fixedIndex);
        if (IsBlockedSpelling(lastName, name, exemptIndex)) return true;
        var dueumName = $"{ApplyInitialDueum(name[0])}{name[1..]}";
        return dueumName != name && IsBlockedSpelling(lastName, dueumName, exemptIndex);
    }

    /// <summary>금칙어·생활어 검사 — 원형과 두음 적용형 양쪽에 같은 규칙을 걸기 위해 묶었다.
    /// 성과 이름은 경계만 본다(ForbiddenAcrossSurname — 옛 ContainsForbiddenWord(성 + 이름)은 성 '피'·'독고'의 모든 이름을 막았다, 2026-11-27).</summary>
    private static bool IsBlockedSpelling(string lastName, string name, int exemptIndex)
        => ContainsForbiddenWordExcept(name, exemptIndex)
           || ForbiddenWordData.ForbiddenAcrossSurname(lastName, name)
           || ForbiddenWordData.IsCollisionWithCommonWord(name)
           || ForbiddenWordData.IsNegativeHomophoneName(name) // 공용 목록은 읽기만 (수정 시 /name 점수 영향)
           || ForbiddenWordData.IsGeneratedWordName(name);   // 생성 전용 생활어·친족어(옛 이 엔진의 두 목록)

    // ═══════════════════════════════════════════════════════════════
    // 고른 음절의 한 글자 금칙어 면제 (2026-12-01 이름 품질 묶음 required.Q1)
    // ═══════════════════════════════════════════════════════════════
    //
    // 공용 금칙어 표(ForbiddenWordData.ForbiddenWords)는 한 글자 '화'·'병'을 이름 어디에 있든 막는다(부분 일치). 그래서 필수 글자 화·병과
    // 항렬자 炳(독음 병)은 모든 위치·성별에서 0개였다(덤프 8b8449c — 54 + 54 + 54 호출, 각 18/18). 그런데 두 음절은 실제 이름에 흔하다
    // (출생신고 2008~2019: 화 든 이름 113개 9,953명 — 동화 613·연화 422·화영 359, 병 61개 6,928명 — 병준 1,073·병찬 578).
    // 사용자가 그 글자를 넣으라고 고른 것이 요청이라(두음·'자'·어색함을 그 자리에서 보지 않는 것과 같은 원칙) 그 자리의 한 글자 매칭을 건너뛴다.
    // 두 글자 이상 금칙어(화병·병신·병든)·다른 자리의 한 글자 금칙어·성 경계 금칙어는 그대로 본다. 공용 표는 고치지 않는다(상호 키워드 거절·미학이 함께 쓴다).
    //
    // 면제 범위 둘 다 출생 통계로 정한다:
    //   ① 음절 — 한 글자 금칙어 가운데 첫·끝 어느 자리든 출생신고 300건 이상 쓰인 음절(NamingPrinciples.NameLikeSyllableMinBirths — 어색한 짝 음절 판정과 같은 문턱).
    //      지금 통계로는 화(첫 3,017·끝 7,563)·병(첫 7,159·끝 125) 둘뿐이다. 년(첫 12·끝 79)·개(17·56)·피(26·21)·침(0·11)·독(13·2)은 면제하지 않는다 —
    //      年·撚·碾·秊 끝 자리(본음 '년')는 지금처럼 0개다(화면이 까닭을 알린다 — frontend/src/app/required-char/empty-reason.ts).
    //   ② 이름 — 이름 전체가 실명(출생신고 RealNameMinBirths = 10명 이상 — 한 글자 생활어 문턱 NamingPrinciples.OneSyllableCommonWordRealNameMin 과 같다)일 때만.
    //      음절만으로 풀면(2026-12-01 덤프로 잰 1차) 화 실명 아닌 68개·병 88개가 나왔고 대부분 낱말이었다 — 화재·화남·화기·화학·노화·희화·사화·담화·한화,
    //      지병·유병·치병·병원·병사·병영·해병·사병·기병·수병(끝 자리 병 + 짝은 실명이 준병 하나뿐이라 결과가 거의 다 낱말). 그 낱말은 화·병이 0개이던 덤프에
    //      한 번도 나오지 않아 생성 낱말 표에 없다. 실명만 받으면 화 첫 41·끝 72개, 병 첫 60·끝 1개(준병) 이름 가운데 관문을 지난 것이 나온다.
    //
    // ⚠️ 공용 관문(NamingPrinciples.SurnameRejectReason)이 고른 자리(fixedIndex)를 받지 않아, 면제한 이름은 그 뒤 단계를 이 엔진이 같은 순서로 다시 부른다
    // (RejectReasonAfterForbidden). 공용 관문에 단계가 늘면 여기도 늘려야 한다 — RequiredCharQuality1201Tests.RejectReasonAfterForbidden_MatchesSharedGate 가 두 경로를 대조한다.
    // 공용 관문이 fixedIndex 를 받게 되면 면제(ExemptForbiddenIndex)를 그 안으로 옮기고 RejectReasonAfterForbidden 을 지울 것.

    /// <summary>
    /// 고른 자리에 두면 한 글자 금칙어 검사를 건너뛸 수 있는 음절인가 — 공용 금칙어 표의 한 글자 낱말이면서 첫·끝 어느 자리든 출생신고 300건 이상 쓰인 음절(화·병).
    /// 출생 통계 파일이 없으면 면제하지 않는다(옛 규칙).
    /// </summary>
    public static bool IsExemptForbiddenSyllable(string? syllable)
    {
        if (syllable is not { Length: 1 } || !ForbiddenWordData.ForbiddenWords.Contains(syllable)) return false;
        return NameGenderData.FemaleRatioForFirstSyllable(syllable, NamingPrinciples.NameLikeSyllableMinBirths) != null
               || NameGenderData.FemaleRatioForLastSyllable(syllable, NamingPrinciples.NameLikeSyllableMinBirths) != null;
    }

    /// <summary>
    /// 한 글자 금칙어 검사를 건너뛸 자리 — 고른 자리(<paramref name="fixedIndex"/>)의 음절이 면제 음절(<see cref="IsExemptForbiddenSyllable"/>)이고
    /// 이름 전체가 실명(<see cref="IsRealName"/>)이면 그 자리, 아니면 -1.
    /// </summary>
    public static int ExemptForbiddenIndex(string name, int fixedIndex)
        => !string.IsNullOrEmpty(name) && fixedIndex >= 0 && fixedIndex < name.Length
           && IsExemptForbiddenSyllable(name[fixedIndex].ToString()) && IsRealName(name)
            ? fixedIndex
            : -1;

    /// <summary>
    /// 이름 안 금칙어 검사(<see cref="ForbiddenWordData.ContainsForbiddenWord"/> 와 같은 부분 일치) — 다만 <paramref name="exemptIndex"/> 자리에 놓인
    /// 한 글자 금칙어 매칭은 세지 않는다(<see cref="ExemptForbiddenIndex"/> 가 정한 자리, 없으면 -1 = 공용 검사 그대로).
    /// </summary>
    public static bool ContainsForbiddenWordExcept(string name, int exemptIndex)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (exemptIndex < 0) return ForbiddenWordData.ContainsForbiddenWord(name);
        foreach (var word in ForbiddenWordData.ForbiddenWords)
        {
            for (int i = name.IndexOf(word, StringComparison.Ordinal); i >= 0; i = name.IndexOf(word, i + 1, StringComparison.Ordinal))
            {
                if (word.Length == 1 && i == exemptIndex) continue;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 필수 글자 후보의 공용 품질 관문 — <see cref="NamingPrinciples.CompletedNameRejectReason"/> 그대로이되, 고른 자리의 한 글자 금칙어를 면제받는 이름
    /// (<see cref="ExemptForbiddenIndex"/> — 화·병이 든 실명)이 '금칙어'로만 걸렸으면 그 한 글자를 빼고 다시 본 뒤(두 글자 금칙어·다른 자리·성 경계)
    /// 관문의 나머지 단계를 같은 순서로 지난다. 통과면 null, 아니면 공용 관문과 같은 이유 코드.
    /// </summary>
    public static string? RequiredRejectReason(string? lastName, string name, string? gender, int fixedIndex, bool allowSurnameStart = false)
    {
        var reason = NamingPrinciples.CompletedNameRejectReason(lastName, name, gender, fixedIndex, allowSurnameStart);
        if (reason != "forbidden") return reason;
        int exemptIndex = ExemptForbiddenIndex(name, fixedIndex);
        if (exemptIndex < 0) return reason;
        // 성과 같은 첫 글자는 공용 관문이 금칙어보다 먼저 보았다('forbidden' 이면 이미 지났다)
        if (ContainsForbiddenWordExcept(name, exemptIndex) || ForbiddenWordData.ForbiddenAcrossSurname(lastName, name)) return "forbidden";
        return RejectReasonAfterForbidden(lastName, name, gender, fixedIndex);
    }

    /// <summary>
    /// 공용 관문(<see cref="NamingPrinciples.CompletedNameRejectReason"/>)에서 금칙어 검사 뒤에 오는 단계 — 같은 함수·같은 순서
    /// (CommonRejectReason 의 두음·생활어·부정 동음·생성 낱말(원형·두음 꼴)·끝 '자' → 어색한 짝 음절 → 이름 단위 성별).
    /// 면제 음절이 든 이름에만 쓴다. RequiredCharQuality1201Tests.RejectReasonAfterForbidden_MatchesSharedGate 가 금칙어 없는 이름에서 공용 관문과 같은 답인지 대조한다.
    /// </summary>
    public static string? RejectReasonAfterForbidden(string? lastName, string name, string? gender, int fixedIndex)
    {
        if (fixedIndex != 0 && NamingPrinciples.ViolatesInitialDueum(name[0])) return "dueum";
        if (ForbiddenWordData.IsCollisionWithCommonWord(name) || NamingPrinciples.HasLooseOneSyllableCommonWord(name, fixedIndex)) return "common-word";
        if (ForbiddenWordData.IsNegativeHomophoneName(name)) return "negative-homophone";
        if (ForbiddenWordData.IsGeneratedWordName(name)) return "word-name";
        var dueumName = NamingPrinciples.ApplyInitialDueum(name[0]) + name[1..];
        if (dueumName != name && (ForbiddenWordData.IsGeneratedWordName(dueumName) || ForbiddenWordData.IsNegativeHomophoneName(dueumName)))
            return "word-name";
        if (name.Length == 2 && name[1] == '자' && fixedIndex != 1) return "old-generation";
        if (NamingPrinciples.HasAwkwardSyllable(name, fixedIndex)) return "awkward-syllable";
        if (gender is "male" or "female" && NamingPrinciples.LeansOppositeGender(name, gender, fixedIndex)) return "opposite-gender";
        return null;
    }

    /// <summary>결과 순서의 '실명' — 이름 전체가 출생신고 <see cref="RealNameMinBirths"/>명 이상(required.Q2).</summary>
    public static bool IsRealName(string name) => NameGenderData.NameCounts(name, RealNameMinBirths) != null;

    // 두음법칙 판정은 NamingPrinciples 로 옮겼다(2026-11-27 — 생성 경로 공용 거르기). 이 둘은 HanjaInput·테스트가 부르는 옛 이름이다.

    /// <summary>이름 첫 음절로 쓰면 두음법칙에 걸리는 음절인가 (룡·린·라·뢰 / 녀·뇨·뉴·니·녜) — <see cref="NamingPrinciples.ViolatesInitialDueum"/>.</summary>
    public static bool ViolatesInitialDueum(char syllable) => NamingPrinciples.ViolatesInitialDueum(syllable);

    /// <summary>두음 적용형 첫 음절 — <see cref="NamingPrinciples.ApplyInitialDueum"/>.</summary>
    public static char ApplyInitialDueum(char syllable) => NamingPrinciples.ApplyInitialDueum(syllable);

    private static RequiredCharCandidate BuildCandidate(
        string name, string pos, string requiredChar,
        List<HanjaData.HanjaInfo> requiredHanjaList,
        List<string> requiredHanjaDescriptions,
        HanjaData.HanjaInfo otherHanja,
        HanjaData.HanjaInfo? fixedHanja)
    {
        var otherDescription = !string.IsNullOrEmpty(otherHanja.Meaning)
            ? $"{otherHanja.Character}({otherHanja.Meaning})"
            : otherHanja.Character.ToString();

        var hanjaOptions = new List<string>();
        if (pos == "first")
        {
            hanjaOptions.AddRange(requiredHanjaDescriptions.Take(2));
            hanjaOptions.Add(otherDescription);
        }
        else
        {
            hanjaOptions.Add(otherDescription);
            hanjaOptions.AddRange(requiredHanjaDescriptions.Take(2));
        }

        var requiredMeaning = requiredHanjaList
            .FirstOrDefault(h => !string.IsNullOrEmpty(h.Meaning))?.Meaning ?? "";
        var meaning = !string.IsNullOrEmpty(requiredMeaning) && !string.IsNullOrEmpty(otherHanja.Meaning)
            ? $"{requiredMeaning}, {otherHanja.Meaning}"
            : (requiredMeaning + otherHanja.Meaning);

        return new RequiredCharCandidate
        {
            Name = name,
            RequiredChar = requiredChar,
            Position = pos,
            HanjaOptions = hanjaOptions,
            Meaning = meaning,
            FixedHanja = fixedHanja?.Character
        };
    }

    private static double CalcPersonalizedScore(
        HanjaData.HanjaInfo h,
        List<string> lackingElements,
        List<string> strongElements,
        string gender, string tone)
    {
        double score = HanjaData.CalculateRelevanceScore(h);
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
        return score;
    }

    private static List<HanjaData.HanjaInfo> FilterGenderTone(
        List<HanjaData.HanjaInfo> list, string gender, string tone)
    {
        if (gender == "male")
            list = list.Where(h => h.GenderPref != HanjaData.GenderPreference.Female).ToList();
        else if (gender == "female")
            list = list.Where(h => h.GenderPref != HanjaData.GenderPreference.Male).ToList();
        if (tone == "soft")
            list = list.Where(h => h.TonePref != HanjaData.TonePreference.Strong).ToList();
        else if (tone == "strong")
            list = list.Where(h => h.TonePref != HanjaData.TonePreference.Soft).ToList();
        return list;
    }

    private static bool IsValidName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 2) return false;
        return name.All(c => c >= 0xAC00 && c <= 0xD7A3);
    }
}
