using Microsoft.Extensions.Logging;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Utils;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Repositories;
using static NameForm.Application.Engines.Data.HanjaData;

namespace NameForm.Application.Services;

public class RecommendationService : IRecommendationService
{
    private readonly IRecommendationRepository _repository;
    private readonly INamePoolEngine _namePoolEngine;
    private readonly IScoringService _scoringService;
    private readonly IRankerEngine _rankerEngine;
    private readonly IExplanationEngine _explanationEngine;
    private readonly IParentBasedNamingEngine _parentBasedNamingEngine;
    private readonly IDualNameEngine _dualNameEngine;
    private readonly ILogger<RecommendationService> _logger;

    public RecommendationService(
        IRecommendationRepository repository,
        INamePoolEngine namePoolEngine,
        IScoringService scoringService,
        IRankerEngine rankerEngine,
        IExplanationEngine explanationEngine,
        IParentBasedNamingEngine parentBasedNamingEngine,
        IDualNameEngine dualNameEngine,
        ILogger<RecommendationService> logger)
    {
        _repository = repository;
        _namePoolEngine = namePoolEngine;
        _scoringService = scoringService;
        _rankerEngine = rankerEngine;
        _explanationEngine = explanationEngine;
        _parentBasedNamingEngine = parentBasedNamingEngine;
        _dualNameEngine = dualNameEngine;
        _logger = logger;
    }

    public async Task<RecommendationResponseDto> CreateRecommendationAsync(CreateRecommendationRequestDto request)
    {
        // 1. 입력 검증 — 엄격 yyyy-MM-dd(BirthInput). 입력 검증 예외라 컨트롤러가 400 으로 돌려준다(옛 DateTime.TryParse 는 '2025/3/2'·'…Z' 를 받았다)
        if (!BirthInput.TryParseDate(request.BirthDate, out var birthDate))
        {
            throw new InputValidationException("생년월일은 YYYY-MM-DD 형식이어야 합니다.");
        }

        // 출생 시각 — HH:mm·HH:mm:ss 만(형식이 틀린 값은 컨트롤러가 먼저 400). 옛 TimeSpan.TryParse 는 '1.02:00'을 하루 뒤로 읽었다
        var birthTime = BirthInput.ParseOptionalTime(request.BirthTime);

        // 성별·톤 정규화(2026-11-27 legacy-recommend-case) — 컨트롤러는 ToLower 로 비교만 하고 원문을 넘겨, POST /api/v1/recommendations 에
        // 'Female'·'Soft'를 보내면 NamePoolEngine 의 == "male"·== "soft" 거르기와 개인화 점수가 빠졌다. /smart 는 이미 소문자로 보낸다(그 경로는 그대로)
        var gender = ScoringService.NormalizeGender(request.Gender);
        var tone = ScoringService.NormalizeTone(request.Tone);

        // 2. 이름 후보 생성
        _logger.LogDebug("이름 후보 생성 시작: 성={LastName}, 성별={Gender}, 톤={Tone}", request.LastName, gender, tone);
        var nameCandidates = await _namePoolEngine.GenerateCandidatesAsync(
            request.LastName,
            birthDate,
            gender,
            tone,
            nameLength: 2,
            preferredMeanings: request.PreferredMeanings);

        // 2-1. 부모 기반 이름 후보 생성 (부모 정보가 있는 경우)
        var parentBasedCandidates = new List<string>();
        var parentBasedCandidateInfo = new Dictionary<string, (string model, string type)>();
        
        if (!string.IsNullOrEmpty(request.FatherSurname) || 
            !string.IsNullOrEmpty(request.MotherSurname) || 
            !string.IsNullOrEmpty(request.StoryKeyword))
        {
            // standard 랭킹에 합치기 전 부모 엔진과 같은 공통 품질 거르기(ParentBasedNamingEngine.QualityRejectReason) — 엔진 구현이 바뀌거나
            // 다른 구현이 주입돼도 '이이화'(첫 글자 = 아이 성)·'아아'(반복)·금칙 글자·부모 이름 그대로가 1위 카드에 오르지 않게(2026-10-28)
            var parentGivens = new[] { request.FatherName, request.MotherName }
                .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).ToList();
            var parentFulls = new[] { (request.FatherSurname, request.FatherName), (request.MotherSurname, request.MotherName) }
                .Where(p => !string.IsNullOrWhiteSpace(p.Item1) && !string.IsNullOrWhiteSpace(p.Item2))
                .Select(p => p.Item1!.Trim() + p.Item2!.Trim()).ToList();
            var parentCandidates = await _parentBasedNamingEngine.GenerateCandidatesAsync(
                request.LastName,
                request.FatherSurname,
                request.FatherName,
                request.MotherSurname,
                request.MotherName,
                request.StoryKeyword,
                birthDate,
                gender,
                tone,
                birthTime);

            foreach (var pc in parentCandidates)
            {
                if (ParentBasedNamingEngine.QualityRejectReason(pc.Name, request.LastName, parentGivens, parentFulls) != null) continue;
                parentBasedCandidates.Add(pc.Name);
                parentBasedCandidateInfo[pc.Name] = (pc.NamingModel, pc.NameType);
            }
        }

        // 2-2. 영어+한자 이중 이름 후보 생성 (영어 이름이 지정된 경우)
        var dualNameCandidates = new List<string>();
        var dualNameInfo = new Dictionary<string, DualNameCandidate>();

        // 공백뿐인 칸은 영어 이름이 없는 요청이다 — 엔진은 그 값을 '비움'으로 읽어 기본 목록을 주므로(DualNameEngine.CleanEnglishName, 2026-12-14) 여기서 부르지 않는다
        var englishName = DualNameEngine.CleanEnglishName(request.PreferredEnglishName);
        if (englishName != null)
        {
            // 출생 시각까지 넘겨 엔진 글자 = 아래 ScoringService 배정(같은 이름·출생일·시각·성별) — 후보의 HanjaMeaning 이 카드 Hanja 의 뜻이 된다
            var dualCandidates = await _dualNameEngine.GenerateDualNamesAsync(
                request.LastName,
                englishName,
                birthDate,
                gender,
                tone,
                birthTime);

            foreach (var dc in dualCandidates)
            {
                dualNameCandidates.Add(dc.KoreanName);
                dualNameInfo[dc.KoreanName] = dc;
            }
        }

        // 기존 후보와 부모 기반 + 이중 이름 후보 합치기
        var allCandidates = nameCandidates
            .Union(parentBasedCandidates)
            .Union(dualNameCandidates)
            .Distinct().ToList();
        _logger.LogDebug("후보 생성 완료: 기본={BaseCount}, 부모기반={ParentCount}, 합계={TotalCount}",
            nameCandidates.Count, parentBasedCandidates.Count, allCandidates.Count);

        // '담고 싶은 의미' 키워드 한자(2026-11-27 사용자 결정 A): 키워드 뜻이 맞은 음절 → 그 한자. 기본 풀 후보에서 그 음절은 이 한자로 채점한다
        // (ScoringService 의 HanjaPicks — /evaluate 에서 그 한자를 고른 것과 같은 경로라 카드 점수 = '상세 보기'의 점수). 부모 기반·이중 이름 후보는
        // 엔진이 고른 한자 그대로(이중 이름의 HanjaMeaning 이 카드 한자의 뜻이어야 한다).
        var keywordTable = MeaningKeywordHanja.Match(request.PreferredMeanings,
            ScoringService.NormalizeGender(request.Gender), ScoringService.NormalizeTone(request.Tone));
        var poolNames = new HashSet<string>(nameCandidates, StringComparer.Ordinal);
        var evaluateHanjaByName = new Dictionary<string, string>(StringComparer.Ordinal);
        // 카드의 이름 뜻 한 줄 — DB 에 저장하는 Candidate 에 싣지 않고 응답에서만 붙인다(표 구조를 바꾸지 않는다)
        var meaningPhraseByName = new Dictionary<string, string?>(StringComparer.Ordinal);

        // 3. 각 후보에 대해 점수 계산
        var scoredCandidates = new List<Candidate>();

        foreach (var name in allCandidates)
        {
            var keywordPicks = poolNames.Contains(name) && !parentBasedCandidateInfo.ContainsKey(name) && !dualNameInfo.ContainsKey(name)
                ? MeaningKeywordHanja.PicksFor(name, keywordTable)
                : null;

            // 단일 진실의 원천: ScoringService — 어떤 페이지든 동일한 결과 보장
            var score = await _scoringService.EvaluateAsync(
                name, request.LastName, birthDate, gender, tone, birthTime, keywordPicks);

            // 점수가 쓴 배정 한자(조화의 용신 배정 = 미학 성별 판정에 넘긴 목록)를 이유·카드 표시와 랭킹 자원오행 보너스에 그대로 사용 — 점수=표시 일관.
            var selectedHanja = score.AssignedHanja;
            var reasons = await _explanationEngine.GenerateReasonsAsync(
                name, score.AestheticScore, score.HarmonyScore, selectedHanja, request.LastName);
            if (keywordPicks != null)
            {
                // 근거 줄을 종합 줄 바로 다음에 — 랭커가 키워드 후보를 상위 10 에 올린 이유(점수순 밖 자리일 수 있다)
                if (MeaningKeywordHanja.ReasonLine(name, keywordTable) is { } keywordReason)
                    reasons.Insert(Math.Min(1, reasons.Count), keywordReason);
                // '상세 보기'·저장이 /evaluate 에 실을 한자(칸마다 키워드 한자 / '*' 자동) — 카드와 같은 한자로 채점되게
                evaluateHanjaByName[name] = keywordPicks.NameText;
            }

            // 카드 표시용 한자 + 뜻 한 줄 (배정된 그 한자에서 생성 → 상세와 일관)
            var hanjaChars = string.Concat(selectedHanja.Where(h => h != null).Select(h => h!.Character));
            var meaningText = BuildCardMeaning(name, selectedHanja);
            meaningPhraseByName[name] = NameMeaningPhrase.ForCard(name, selectedHanja);

            // 부모 기반 후보인지 확인
            var (namingModel, nameType) = parentBasedCandidateInfo.TryGetValue(name, out var info)
                ? (info.model, info.type)
                : (null, DetermineNameType(name));

            // 이중 이름 정보
            var englishEquivalent = dualNameInfo.TryGetValue(name, out var dualInfo) ? dualInfo.EnglishEquivalent : null;
            var hanjaMeaning = dualInfo?.HanjaMeaning;

            scoredCandidates.Add(new Candidate
            {
                Name = name,
                AestheticScore = score.AestheticScore,
                HarmonyScore = score.HarmonyScore,
                FinalScore = 0, // RankerEngine에서 계산
                Reasons = reasons,
                NamingModel = namingModel,
                NameType = nameType,
                RarityScore = score.RarityScore,
                EnglishEquivalent = englishEquivalent,
                HanjaMeaning = hanjaMeaning,
                Hanja = hanjaChars,
                MeaningText = meaningText,
                // 음절 인덱스를 지킨 배정 글자 — RankerEngine 자원오행 +8 이 카드에 보이는 그 한자로 판정한다(2026-10-26 결정 ③)
                SyllableHanja = selectedHanja.Select(h => h?.Character).ToList()
            });
        }

        // 4. 랭킹 및 최종 점수 계산
        _logger.LogDebug("점수 계산 완료, 랭킹 시작: 후보수={CandidateCount}", scoredCandidates.Count);
        var keywordHanja = keywordTable.Count > 0 ? keywordTable.Values.Select(m => m.Hanja.Character).ToHashSet(StringComparer.Ordinal) : null;
        var rankedCandidates = await _rankerEngine.RankCandidatesAsync(scoredCandidates, request.PreferredFiveElement, keywordHanja);
        // 상위 10 을 자르기 전에 같은 끝 음절 2개까지(2026-12-11 사용자 결정 2-2 — 순서만, 1위 그대로·청한 이름은 밀어내지 않는다). POST /recommendations 와 /smart 한자 이름 탭이 함께 받는다.
        // /smart 탭은 이 10개를 다시 세우므로(성별 노트·출생 수) 그 탭의 1위가 될 이름을 먼저 골라 지킨다 — 청한 이름의 뜻은 탭과 같다(SmartNameCandidateDto.IsRequested)
        var topCandidates = RankerEngine.SpreadKeepingLead(rankedCandidates, keywordHanja, top => SmartRecommendationService.PickLead(top, gender,
            c => evaluateHanjaByName.ContainsKey(c.Name) || !string.IsNullOrEmpty(c.EnglishEquivalent))).Take(10).ToList();

        // 5. Recommendation 생성 및 저장
        var recommendation = new Recommendation
        {
            Id = Guid.NewGuid().ToString("N")[..12], // 12자리 ID
            LastName = request.LastName,
            BirthDate = birthDate,
            Gender = gender,
            Tone = tone,
            TopCandidates = topCandidates
        };

        // 저장 실패는 추천 결과와 떼어 둔다(2026-11-27 smart-swallows-engine-errors) — 응답은 저장 기록을 쓰지 않는데, 옛 코드는 SaveAsync 가 try 밖이라
        // 운영 DB 가 잠깐 끊기거나 읽기 전용이면 예외가 /smart 의 standard 작업까지 올라가 '한자 이름' 탭이 말없이 사라졌다(Top Pick 은 다른 척도의 탭에서).
        // 경고만 남기고 결과는 그대로 돌려준다 — 레거시 POST /recommendations 의 ID 는 이때 GET 으로 다시 읽을 수 없다(화면은 이 ID 를 쓰지 않는다)
        try
        {
            await _repository.SaveAsync(recommendation);
            _logger.LogInformation("추천 저장 완료: ID={RecommendationId}, 1위={TopName}({TopScore}점)",
                recommendation.Id,
                topCandidates.FirstOrDefault()?.Name ?? "-",
                topCandidates.FirstOrDefault()?.FinalScore ?? 0);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "추천 기록 저장 실패 — 결과는 그대로 돌려준다: ID={RecommendationId}", recommendation.Id);
        }

        // 7. DTO 변환
        return new RecommendationResponseDto
        {
            Id = recommendation.Id,
            TopCandidates = topCandidates.Select(c => new CandidateDto
            {
                Name = c.Name,
                AestheticScore = c.AestheticScore,
                HarmonyScore = c.HarmonyScore,
                FinalScore = c.FinalScore,
                Reasons = c.Reasons,
                NamingModel = c.NamingModel,
                NamingLabel = ParentNamingModels.LabelFor(c.NamingModel),
                NameType = c.NameType,
                RarityScore = c.RarityScore,
                EnglishEquivalent = c.EnglishEquivalent,
                HanjaMeaning = c.HanjaMeaning,
                Hanja = c.Hanja,
                MeaningText = c.MeaningText,
                MeaningPhrase = meaningPhraseByName.GetValueOrDefault(c.Name),
                EvaluateHanja = evaluateHanjaByName.GetValueOrDefault(c.Name)
            }).ToList()
        };
    }

    public async Task<RecommendationResponseDto?> GetRecommendationAsync(string id)
    {
        var recommendation = await _repository.GetByIdAsync(id);
        
        if (recommendation == null)
        {
            return null;
        }

        return new RecommendationResponseDto
        {
            Id = recommendation.Id,
            TopCandidates = recommendation.TopCandidates.Select(c => new CandidateDto
            {
                Name = c.Name,
                AestheticScore = c.AestheticScore,
                HarmonyScore = c.HarmonyScore,
                FinalScore = c.FinalScore,
                Reasons = c.Reasons,
                // 2026-10-28 전에 저장된 행은 옛 방식 값(사람 이름 꼴)이라 읽을 때 새 코드·라벨로 바꾼다
                NamingModel = ParentNamingModels.Normalize(c.NamingModel),
                NamingLabel = ParentNamingModels.LabelFor(c.NamingModel),
                NameType = c.NameType,
                RarityScore = c.RarityScore,
                EnglishEquivalent = c.EnglishEquivalent,
                HanjaMeaning = c.HanjaMeaning,
                Hanja = c.Hanja,
                MeaningText = c.MeaningText
            }).ToList()
        };
    }

    /// <summary>
    /// 이름 타입 결정 (의미중심 vs 음운중심)
    /// </summary>
    /// <summary>
    /// 배정된 한자에서 카드용 뜻 한 줄을 만든다("벗 우 · 맑을 정"). 다중 훈음은 그 이름 음절로 읽히는 훈 하나 —
    /// /evaluate 의미 메모(ExplanationEngine, 2026-10-26 B7)·/name 카드와 같은 HanjaData.GlossForReading. 옛 첫 훈은 지훈=煇 를
    /// '빛날 휘'(휘 자리 훈), 하늘=乻 를 '땅 이름 얼'로 적었다(2026-10-26 L6). 배정 목록은 Select 결과라 이름 음절과 인덱스가 같다(한자 없는 음절은 null).
    /// </summary>
    public static string? BuildCardMeaning(string name, IReadOnlyList<HanjaInfo?>? hanja)
    {
        if (hanja == null) return null;
        var parts = new List<string>();
        for (int i = 0; i < hanja.Count; i++)
        {
            var h = hanja[i];
            if (h == null || string.IsNullOrWhiteSpace(h.Meaning)) continue;
            var syllable = i < name.Length ? name[i].ToString() : h.Reading;
            var gloss = Application.Engines.Data.HanjaData.GlossForReading(h.Meaning, syllable);
            if (gloss.Length > 0) parts.Add(gloss);
        }
        return parts.Count > 0 ? string.Join(" · ", parts) : null;
    }

    private string DetermineNameType(string name)
    {
        // 한자 의미가 강한 경우 "의미중심" — 이름에 쓸 수 있는 글자만(HanjaSelector.UsableByReading — 불용 글자의 카테고리는 세지 않는다)
        var hanjaInfo = Application.Engines.Utils.HanjaSelector.UsableByReading(name);
        if (hanjaInfo.Any(h => !string.IsNullOrEmpty(h.Meaning) && 
                              (h.Category == "자연" || h.Category == "덕목" || h.Category == "개념")))
        {
            return "의미중심";
        }

        // 음운 변주가 있는 경우 "음운중심"
        var variants = new[] { "리", "라", "로", "류", "림" };
        if (variants.Any(v => name.Contains(v)))
        {
            return "음운중심";
        }

        // 기본값: 의미중심
        return "의미중심";
    }
}
