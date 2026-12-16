using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Utils;
using NameForm.Domain.Models;

namespace NameForm.Application.Services;

public class SmartRecommendationService : ISmartRecommendationService
{
    // 기본 엔진 (항상 실행)
    private readonly IRecommendationService _recommendationService;
    private readonly IPureKoreanNameEngine _pureKoreanEngine;
    private readonly ICreativeNamingEngine _creativeEngine;
    private readonly IThreeSyllableEngine _threeSyllableEngine;
    private readonly IRareSurnameEngine _rareSurnameEngine;

    // 조건부 엔진
    private readonly IParentBasedNamingEngine _parentBasedEngine;
    private readonly ITwinNameService _twinNameService;
    private readonly IRequiredCharEngine _requiredCharEngine;
    private readonly IDualNameEngine _dualNameEngine;

    // 엔진 실패를 남긴다(2026-11-27 smart-swallows-engine-errors) — 옛 RunSafeAsync 는 catch(Exception){} 라 탭이 통째로 빠져도 서버에 기록이 없었다
    private readonly ILogger<SmartRecommendationService> _logger;

    public SmartRecommendationService(
        IRecommendationService recommendationService,
        IPureKoreanNameEngine pureKoreanEngine,
        ICreativeNamingEngine creativeEngine,
        IThreeSyllableEngine threeSyllableEngine,
        IRareSurnameEngine rareSurnameEngine,
        IParentBasedNamingEngine parentBasedEngine,
        ITwinNameService twinNameService,
        IRequiredCharEngine requiredCharEngine,
        IDualNameEngine dualNameEngine,
        ILogger<SmartRecommendationService>? logger = null)
    {
        _recommendationService = recommendationService;
        _pureKoreanEngine = pureKoreanEngine;
        _creativeEngine = creativeEngine;
        _threeSyllableEngine = threeSyllableEngine;
        _rareSurnameEngine = rareSurnameEngine;
        _parentBasedEngine = parentBasedEngine;
        _twinNameService = twinNameService;
        _requiredCharEngine = requiredCharEngine;
        _dualNameEngine = dualNameEngine;
        _logger = logger ?? NullLogger<SmartRecommendationService>.Instance;
    }

    public async Task<SmartRecommendationResponseDto> GenerateSmartRecommendationsAsync(
        SmartRecommendationRequestDto request)
    {
        // 1. BirthDate 파싱 — 엄격 yyyy-MM-dd(BirthInput). 입력 검증 예외라 컨트롤러가 400 으로 돌려준다(범위는 컨트롤러가 먼저 본다)
        if (!BirthInput.TryParseDate(request.BirthDate, out var birthDate))
        {
            throw new InputValidationException("생년월일은 YYYY-MM-DD 형식이어야 합니다.");
        }

        var lastName = request.LastName;
        // 프론트엔드 일부 경로가 "Female"/"Neutral" 같은 대문자로 보내는데
        // 엔진은 소문자만 매칭하므로 (gender/tone 보너스 누락 → evaluate와 점수 불일치) 정규화
        var gender = (request.Gender ?? "none").ToLowerInvariant();
        var tone = (request.Tone ?? "neutral").ToLowerInvariant();

        // 2. 성씨 희귀도 감지 — 특이 성씨 탭 후보는 그 탭을 열 때만 만든다. 엔진이 후보를 /evaluate 와 같은 종합 점수(출생일·시각 반영)로
        // 다시 매기므로(2026-11-27 rare-surname-birthdate-unused) 흔한 성씨 요청마다 버릴 채점을 하지 않는다. 출생 시각은 다른 탭과 같은 규칙으로 읽는다
        var rarityLevel = _rareSurnameEngine.DetermineRarityLevel(lastName);
        var isRareSurname = rarityLevel >= 3;
        // (엄격 HH:mm — BirthInput. 옛 TimeSpan.TryParse 는 '5'를 5일·'-01:00'을 전날 23시로 받았다. HTTP 로는 컨트롤러가 형식을 먼저 400 으로 막는다)
        var rareBirthTime = BirthInput.ParseOptionalTime(request.BirthTime);
        // 이 엔진도 다른 탭처럼 실패하면 그 탭만 빠진다(RunSafeAsync 와 같은 로그) — 옛 코드는 감싸지 않아 예외 하나가 /smart 전체를 500 으로
        // 만들었다(2026-12-14 점검, CLAUDE.md '엔진 한 갈래 실패는 부분 결과' 계약)
        RareSurnameAnalysis? rareSurnameAnalysis = null;
        if (isRareSurname)
        {
            await RunSafeAsync("rare-surname", async () =>
            {
                rareSurnameAnalysis = await _rareSurnameEngine.AnalyzeAndRecommendAsync(lastName, birthDate, gender, tone, 5, rareBirthTime);
            });
        }

        // 3. 병렬 실행할 Task 목록 구성
        var categoryResults = new List<NameCategoryDto>();
        var lockObj = new object();

        var tasks = new List<Task>();

        // [항상 실행] Task A: Standard 추천
        tasks.Add(RunSafeAsync("standard", async () =>
        {
            // 부모 성·이름·키워드는 standard 요청에 넘기지 않는다(2026-10-28 — 정책 결정 전까지 옛 standard·TopPick 유지).
            // RecommendationService 는 부모 성·키워드가 있으면 부모 후보를 standard 랭킹에 합친다. 옛 /search 는 부모 칸 값을 이름으로만 보내
            // 합류가 한 번도 켜지지 않았는데, 성을 나눠 보내자 standard 상위 10의 33%·1위와 TopPick 의 46%(72요청)가 부모 후보로 바뀌었다
            // (김/김민수/이서연 → 예리 叡李·하리 夏李 …). 부모 후보는 부모 탭에만 — 합칠지는 사용자 결정 뒤에 켠다(CLAUDE.md 알려진 이슈)
            var standardRequest = new CreateRecommendationRequestDto
            {
                LastName = lastName,
                BirthDate = request.BirthDate,
                BirthTime = request.BirthTime,
                Gender = gender,
                Tone = tone,
                PreferredEnglishName = request.PreferredEnglishName,
                PreferredMeanings = request.PreferredMeanings
            };
            var result = await _recommendationService.CreateRecommendationAsync(standardRequest);
            var names = result.TopCandidates.Select(c => new SmartNameCandidateDto
            {
                Name = c.Name,
                FullName = lastName + c.Name,
                Meaning = c.MeaningText ?? "", // 배정 한자에서 만든 뜻 한 줄 (상세 불릿과 일관)
                MeaningPhrase = c.MeaningPhrase,
                Hanja = c.Hanja,
                EvaluateHanja = c.EvaluateHanja, // '담고 싶은 의미' 키워드 한자로 채점한 후보의 평가 링크 한자(2026-11-27)
                Reasons = c.Reasons,
                Score = c.FinalScore,
                AestheticScore = c.AestheticScore,
                HarmonyScore = c.HarmonyScore,
                GenderNote = NamingPrinciples.GenderLeanLabel(c.Name, gender),
                // 직접 청한 이름(키워드 한자로 채점한 후보·넣은 영어 이름의 음역) — 1위에서 빼는 규칙의 예외(응답 JSON 에는 없다)
                IsRequested = !string.IsNullOrEmpty(c.EvaluateHanja) || !string.IsNullOrEmpty(c.EnglishEquivalent),
                Tags = BuildStandardTags(c),
                PhonologyNotes = PhonologyNoteDto.FromNotes(KoreanUtils.DescribePhonology(lastName + c.Name)) // 2026-12-08 결정 10-1 — 성 + 이름 전체, 점수·순서 무관
            }).ToList();

            // 반대 성별로 기우는 이름(GenderNote)은 목록 하단으로 — 1위/상위 차단,
            // 단 배제하지 않고 라벨과 함께 노출. OrderBy는 안정 정렬이라 그룹 내 점수순 유지.
            names = names
                .OrderByDescending(n => string.IsNullOrEmpty(n.GenderNote))
                .ToList();
            // 그 위에 1위 = Top Pick 이 될 이름(반대 성별이 더 많은 이름은 1위에서 뺀다 — 2026-12-11), 2~3위는 요청 성별 출생 100명 이상 이름 먼저(2026-12-08 결정 2-1).
            // 순서만, 거르지 않는다
            names = PromoteRequestedGenderTopTier(names, gender);

            AddCategory(categoryResults, lockObj, "standard", "한자 이름", "RecommendationService", names);
        }));

        // [항상 실행] Task B: PureKorean
        if (request.IncludePureKorean)
        {
            tasks.Add(RunSafeAsync("pure-korean", async () =>
            {
                var candidates = await _pureKoreanEngine.GenerateCandidatesAsync(lastName, gender, tone, 10);
                var names = candidates.Select(c => new SmartNameCandidateDto
                {
                    Name = c.Name,
                    FullName = lastName + c.Name,
                    Meaning = c.Meaning,
                    Score = c.PronunciationScore,
                    Tags = new List<string> { c.GenderFit, c.ToneFit, "순우리말" },
                    PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes)
                }).ToList();

                AddCategory(categoryResults, lockObj, "pure-korean", "순우리말 이름", "PureKoreanNameEngine", names);
            }));
        }

        // [항상 실행] Task C: Creative
        if (request.IncludeCreative)
        {
            tasks.Add(RunSafeAsync("creative", async () =>
            {
                var candidates = await _creativeEngine.GenerateCandidatesAsync(lastName, gender, tone, 10);
                var names = candidates.Select(c => new SmartNameCandidateDto
                {
                    Name = c.Name,
                    FullName = c.FullName,
                    Meaning = c.Meaning,
                    Story = string.IsNullOrWhiteSpace(c.Story) ? null : c.Story,
                    Score = Math.Round(c.CreativityScore, 1),
                    Tags = new List<string> { c.Concept, c.SurnameConnection },
                    PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes)
                }).ToList();

                AddCategory(categoryResults, lockObj, "creative", "창의적 작명", "CreativeNamingEngine", names);
            }));
        }

        // [조건부] ThreeSyllable — 3종 (pure-korean, hanja, mixed 각 ThreeSyllablePerType 개). 세 결과는 유형 자리(threeSyllableParts)에 따로 두고, 다 끝난 뒤
        // 유형 순서로 이어 ThreeSyllableTabSize 장을 골라 Score 내림차순(안정)으로 한 번 정렬해 넣는다(MergeThreeSyllable — three-syllable-tab-order).
        // 옛 코드는 완료 순서대로 5개씩 이어 붙여 탭의 #6·#11 이 #1 보다 점수가 높았다(rt-core/CF-13 — 김 2025-03-02: #1 76 … #6 80)
        var threeTypes = new[] { "pure-korean", "hanja", "mixed" };
        var threeSyllableParts = new List<SmartNameCandidateDto>?[threeTypes.Length];
        if (request.IncludeThreeSyllable)
        {
            for (int typeIndex = 0; typeIndex < threeTypes.Length; typeIndex++)
            {
                var capturedType = threeTypes[typeIndex];
                var capturedIndex = typeIndex;
                tasks.Add(RunSafeAsync($"three-syllable:{capturedType}", async () =>
                {
                    var candidates = await _threeSyllableEngine.GenerateCandidatesAsync(
                        lastName, gender, tone, capturedType, ThreeSyllablePerType);
                    var names = candidates.Select(c => new SmartNameCandidateDto
                    {
                        Name = c.Name,
                        FullName = c.FullName,
                        Meaning = c.Meaning,
                        Score = Math.Round(c.PronunciationScore, 1),
                        Tags = new List<string> { c.NameType, "3글자" }
                            .Concat(c.Components).ToList(),
                        PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes)
                    }).ToList();

                    threeSyllableParts[capturedIndex] = names; // 자리마다 작업 하나만 쓴다
                }));
            }
        }

        // [조건부] 부모 정보 있음 → ParentBased
        if (HasParentInfo(request))
        {
            tasks.Add(RunSafeAsync("parent-based", async () =>
            {
                // 성 칸 없이 성 포함 전체 이름('김민수')을 보낸 옛 /search 꼴(배포 전 캐시 포함)은 프런트 splitParentName 과 같은 규칙으로 나눈다 —
                // 지금 화면은 나눠 보내므로 성 칸이 있어 그대로 지난다
                var (fatherSurname, fatherName) = ParentNameSplit.SplitIfFullName(request.FatherSurname, request.FatherName);
                var (motherSurname, motherName) = ParentNameSplit.SplitIfFullName(request.MotherSurname, request.MotherName);
                // 출생 시각까지 넘겨 부모 이름 뜻 잇기 카드 한자 = 같은 조건의 /evaluate 배정
                // 엄격 파서(HH:mm·HH:mm:ss) — 형식이 틀린 값은 컨트롤러가 먼저 400 으로 막는다
                var parentBirthTime = BirthInput.ParseOptionalTime(request.BirthTime);
                var candidates = await _parentBasedEngine.GenerateCandidatesAsync(
                    lastName,
                    fatherSurname,
                    fatherName,
                    motherSurname,
                    motherName,
                    request.StoryKeyword,
                    birthDate,
                    gender,
                    tone,
                    parentBirthTime);
                // 태그는 사용자 라벨 하나(옛 태그는 방식 코드 자리에 사람 이름 꼴 값 + '의미중심'이 붙었다). 한자는 설명이 풀이한 글자가 있을 때만
                // (뜻 잇기 방식) — 없으면 null 이라 카드가 한글 이름을 그린다
                var names = candidates.Select(c => new SmartNameCandidateDto
                {
                    Name = c.Name,
                    FullName = lastName + c.Name,
                    Meaning = c.Description,
                    MeaningPhrase = c.MeaningPhrase,
                    Hanja = c.Hanja,
                    Score = null,
                    Tags = string.IsNullOrEmpty(c.NamingLabel) ? new List<string>() : new List<string> { c.NamingLabel }
                }).ToList();

                AddCategory(categoryResults, lockObj, "parent-based", "부모 기반 이름", "ParentBasedNamingEngine", names);
            }));
        }

        // [조건부] IsTwin → TwinName
        if (request.IsTwin)
        {
            tasks.Add(RunSafeAsync("twin", async () =>
            {
                var twinRequest = new TwinNameRequestDto
                {
                    LastName = lastName,
                    BirthDate = request.BirthDate,
                    BirthTime = request.BirthTime,
                    Gender = gender,
                    Tone = tone,
                    ChildCount = 2
                };
                var result = await _twinNameService.GenerateTwinNamesAsync(twinRequest);
                // 세트를 낱개 카드로 펴되 세트 의미는 남긴다 — 같은 이름이 두 세트에 나올 수 있어 이름 기준
                // 중복 제거는 하지 않고(짝이 사라짐), 카드마다 '짝: 형제 이름' 태그로 어느 둘이 한 쌍인지 보인다.
                // 미학·조화도 /twin-names가 준 실제 값으로 — 비우면 프론트가 Score로 추정해 같은 카드의
                // '종합 90점 — 미학 94 · 조화 82' 이유 줄과 '미학 86 · 조화 83' 타일이 갈렸다(FT-2).
                var names = result.NameSets.SelectMany(set =>
                    set.Names.Select((c, idx) => new SmartNameCandidateDto
                    {
                        Name = c.Name,
                        FullName = lastName + c.Name,
                        Meaning = "", // 이유는 Reasons 불릿으로 표시
                        MeaningPhrase = c.MeaningPhrase,
                        Hanja = c.Hanja, // 뜻 줄이 어느 한자의 뜻인지 카드에서 보이게(2026-12-16 — 옛 카드는 한자 자리에 한글 이름을 한 번 더 그렸다)
                        Reasons = c.Reasons,
                        Score = c.FinalScore,
                        AestheticScore = c.AestheticScore,
                        HarmonyScore = c.HarmonyScore,
                        Tags = TwinTags(set.Theme, set.Names.Where((_, j) => j != idx).Select(s => s.Name).ToList())
                    })).ToList();

                static List<string> TwinTags(string theme, List<string> partners)
                {
                    var tags = new List<string> { theme, "쌍둥이" };
                    if (partners.Count > 0) tags.Add($"짝: {string.Join("·", partners)}");
                    return tags;
                }

                AddCategory(categoryResults, lockObj, "twin", "쌍둥이 이름", "TwinNameService", names);
            }));
        }

        // [조건부] RequiredChar 또는 RequiredHanja 있음 → RequiredChar/항렬자
        if (!string.IsNullOrWhiteSpace(request.RequiredChar) || !string.IsNullOrWhiteSpace(request.RequiredHanja))
        {
            tasks.Add(RunSafeAsync("required-char", async () =>
            {
                var position = request.RequiredCharPosition ?? "any";
                // 출생 시각도 넘긴다 — 카드 한자가 같은 조건의 /evaluate 배정과 같다(2026-12-09 결정 3 안 S, 이중 이름 탭과 같은 꼴)
                var candidates = await _requiredCharEngine.GenerateCandidatesAsync(
                    lastName, request.RequiredChar ?? "", position, birthDate, gender, tone,
                    requiredHanja: request.RequiredHanja,
                    birthTime: BirthInput.ParseOptionalTime(request.BirthTime));
                var label = !string.IsNullOrWhiteSpace(request.RequiredHanja) ? "항렬자 이름" : "필수 글자 이름";
                var names = candidates.Select(c => new SmartNameCandidateDto
                {
                    Name = c.Name,
                    FullName = lastName + c.Name,
                    Meaning = c.Meaning,
                    MeaningPhrase = c.MeaningPhrase,
                    Score = null,
                    Tags = new List<string>
                        {
                            c.FixedHanja != null ? $"항렬:{c.FixedHanja}" : $"필수:{c.RequiredChar}",
                            c.Position
                        }
                        .Concat(c.HanjaOptions).ToList(),
                    PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes)
                }).ToList();

                AddCategory(categoryResults, lockObj, "required-char", label, "RequiredCharEngine", names);
            }));
        }

        // [조건부] PreferredEnglishName 있음 → DualName
        if (!string.IsNullOrWhiteSpace(request.PreferredEnglishName))
        {
            tasks.Add(RunSafeAsync("dual-name", async () =>
            {
                // 출생 시각도 넘긴다 — standard 탭(위 Task A)과 같은 용신 배정이라 같은 이름은 두 탭에서 같은 한자다(2026-10-28)
                var birthTime = BirthInput.ParseOptionalTime(request.BirthTime);
                var candidates = await _dualNameEngine.GenerateDualNamesAsync(
                    lastName, request.PreferredEnglishName, birthDate, gender, tone, birthTime);
                // 카드 한자는 Hanja 필드로(SmartResult 가 세리프로 그린다 — 비어 있으면 한글 이름으로 대신 그렸다). 옛 카드는 한자 글자를
                // 태그 칩으로만 실어 같은 글자가 두 번 보이게 되므로 태그는 EN 하나만 남긴다
                var names = candidates.Select(c => new SmartNameCandidateDto
                {
                    Name = c.KoreanName,
                    FullName = lastName + c.KoreanName,
                    Meaning = c.HanjaMeaning,
                    MeaningPhrase = c.MeaningPhrase,
                    Hanja = string.Concat(c.HanjaCharacters),
                    Score = null,
                    Tags = new List<string> { $"EN:{c.EnglishEquivalent}" }
                }).ToList();

                AddCategory(categoryResults, lockObj, "dual-name", "영어+한자 이름", "DualNameEngine", names);
            }));
        }

        // [조건부] IsRareSurname → RareSurname (이미 분석 결과가 있으므로 변환만)
        // Score = 종합(/evaluate 와 같은 FinalScore — 출생일 반영, 2026-11-27), 미학·조화는 그 채점의 값, Hanja = 그 채점이 쓴 배정 한자
        // (standard 탭처럼 카드의 한자 자리·'상세 보기'의 자동 배정과 같은 글자). 발음 조화는 칩·근거 줄로. 옛 탭은 발음 조화를 Score 로,
        // 두 음절의 한자 옵션을 구분 없이 칩으로 실었다(rare-hanja-per-syllable)
        if (isRareSurname && rareSurnameAnalysis != null)
        {
            var rareSurnameNames = rareSurnameAnalysis.Candidates.Select(c => new SmartNameCandidateDto
            {
                Name = c.Name,
                FullName = lastName + c.Name,
                Meaning = c.Hanja != null
                    ? string.Join(" · ", c.HanjaOptionsBySyllable.Select(s => s.Options.FirstOrDefault()?.Gloss).Where(g => !string.IsNullOrEmpty(g)))
                    : c.HarmonyReason,
                MeaningPhrase = c.MeaningPhrase,
                Hanja = c.Hanja,
                Score = c.FinalScore,
                AestheticScore = c.AestheticScore,
                HarmonyScore = c.BirthHarmonyScore,
                Reasons = new[] { $"성씨와의 발음 조화 {c.HarmonyScore}점" }
                    .Concat(c.HarmonyReason.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    .ToList(),
                Tags = new List<string> { "희귀성씨", $"발음 조화:{c.HarmonyScore}" },
                PhonologyNotes = PhonologyNoteDto.FromNotes(c.PhonologyNotes) // 이름 안만 — 성씨 경계는 근거 줄(HarmonyReason)이 말한다
            }).ToList();

            AddCategory(categoryResults, lockObj, "rare-surname", "특이 성씨 최적화", "RareSurnameEngine", rareSurnameNames);
        }

        // 4. 병렬 실행
        await Task.WhenAll(tasks);

        // 4-1. 3글자 탭 — 유형 순서로 잇고(같은 FullName 은 앞의 것) 같은 첫·끝 음절 2개까지로 15장을 골라 점수 내림차순 안정 정렬
        var threeSyllableNames = MergeThreeSyllable(threeSyllableParts);
        AddCategory(categoryResults, lockObj, "three-syllable", "3글자 이름", "ThreeSyllableEngine", threeSyllableNames);

        // 5. 빈 카테고리 제거, TotalCount 계산
        var filteredCategories = categoryResults
            .Where(c => c.Names.Count > 0)
            .ToList();

        // 6. 카테고리 순서 고정 (2026-04-21 후속 2 탭 UX):
        // 한자 표준(standard)이 항상 첫 번째 탭.
        // 나머지는 CategoryOrder 정의 순서대로. 정의에 없는 카테고리는 끝에 Ordinal 정렬.
        var orderedCategories = filteredCategories
            .OrderBy(c => CategoryOrder.TryGetValue(c.Type, out var rank) ? rank : int.MaxValue)
            .ThenBy(c => c.Type, StringComparer.Ordinal)
            .ToList();

        var totalCount = orderedCategories.Sum(c => c.Names.Count);

        // 7. 추천 1위 — 차례는 BuildTopPick
        var topPick = BuildTopPick(orderedCategories, gender);

        return new SmartRecommendationResponseDto
        {
            LastName = lastName,
            IsRareSurname = isRareSurname,
            RarityLevel = rarityLevel,
            Categories = orderedCategories,
            TotalCount = totalCount,
            TopPick = topPick
        };
    }

    /// <summary>
    /// 카테고리 타입 → 정렬 우선순위 (2026-04-21 후속 2 탭 UX).
    /// 기본 전략: 사용자가 가장 자주 선택할 것부터 탭 앞쪽에 배치.
    /// standard(한자 표준) → pure-korean(순우리말) → three-syllable(3글자) →
    /// creative(창의) → parent-based(부모) → required-char(필수글자) →
    /// dual-name(영문+한자) → twin(쌍둥이) → rare-surname(특이성씨) 순.
    /// 이 맵에 없는 타입은 int.MaxValue로 밀려 Ordinal 정렬.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, int> CategoryOrder = new Dictionary<string, int>
    {
        { "standard",       0 },
        { "pure-korean",    1 },
        { "three-syllable", 2 },
        { "creative",       3 },
        { "parent-based",   4 },
        { "required-char",  5 },
        { "dual-name",      6 },
        { "twin",           7 },
        { "rare-surname",   8 },
    };

    /// <summary>
    /// standard 탭 상위 3·Top Pick 의 '요청 성별 출생' 문턱(2026-12-08 결정 2-1, 사용자 '추천대로' — 결정-1208.md 2-1, 근거 GENDER[0] 안 (나)).
    /// 요청 성별(male → 남 출생, female → 여 출생, 그 밖(none) → 남녀 합)의 출생 통계(<see cref="NameForm.Application.Engines.Data.NameGenderData"/>)가 이 수 이상인
    /// 이름을 1~3위에 먼저 둔다. 12/08 덤프(64a0cf4) 남아에서 문턱 밑이라 내려가는 이름은 사실상 원선(남 40·여 25 — 상위 3 59줄·Top Pick 17회)이다.
    /// 300 은 남아 상위 3 272·여아 195줄이 움직여 고르지 않았다.
    /// 문턱은 요청 성별 쪽 '수'만 본다 — 반대 성별이 더 많은 이름은 <b>1위 자리에서만</b> 따로 뺀다(<see cref="LeadStep"/>). 2~3위는 이 문턱 그대로다.
    /// </summary>
    public const long TopTierMinBirthsForRequestedGender = 100;

    /// <summary>문턱을 넘는 이름으로 먼저 채우는 자리 수 — standard 탭 1~3위(결정 2-1).</summary>
    public const int TopTierSlots = 3;

    /// <summary>
    /// 요청 성별 쪽 출생 수 — male 은 남, female 은 여, 그 밖(none)은 남녀 합. 통계에 없는 이름(10명 미만·3음절)은 0.
    /// </summary>
    public static long RequestedGenderBirths(string name, string? gender)
    {
        var counts = NameForm.Application.Engines.Data.NameGenderData.NameCounts(name, 1);
        if (counts is not { } c) return 0;
        return gender switch
        {
            "male" => c.m,
            "female" => c.f,
            _ => c.m + c.f,
        };
    }

    /// <summary>
    /// 반대 성별이 더 많은 이름인가(2026-12-11 사용자 결정 2-1 보완) — 남아 요청이면 여 &gt; 남, 여아 요청이면 남 &gt; 여(출생 통계). 같은 수·통계에 없는 이름·성별 무관 요청은 아니다.
    /// 반대 성별 노트(GenderNote — 70% 이상)보다 좁은 치우침까지 본다.
    /// </summary>
    public static bool OppositeGenderLeads(string name, string? gender)
        => NameForm.Application.Engines.Data.NameGenderData.NameCounts(name, 1) is { } c
           && (gender == "male" ? c.f > c.m : gender == "female" && c.m > c.f);

    /// <summary>
    /// 결정 2-1 의 판정 — 반대 성별 노트가 없고 요청 성별 출생이 <see cref="TopTierMinBirthsForRequestedGender"/>명 이상. 탭 2~3위가 쓴다(1위 차례 <see cref="LeadStep"/> 는 같은 문턱을 직접 견준다).
    /// 노트 있는 이름은 요청 성별 출생이 많아도 올리지 않는다(하은 남 179 — 노트 규칙이 먼저).
    /// </summary>
    public static bool QualifiesForTopTier(SmartNameCandidateDto candidate, string? gender)
        => string.IsNullOrEmpty(candidate.GenderNote)
           && RequestedGenderBirths(candidate.Name, gender) >= TopTierMinBirthsForRequestedGender;

    /// <summary>
    /// standard 탭 1위이자 Top Pick 을 고르는 하나의 판정(<see cref="PromoteRequestedGenderTopTier"/>·<see cref="BuildTopPick"/>, 그리고 같은 끝 음절 규칙이 1위를 지키려고
    /// RecommendationService 가 함께 쓴다 — 셋이 갈라지지 않게). 작을수록 먼저. 차례:
    /// <para>① 반대 성별 노트 없음 → ② 1위 자격(반대 성별이 더 많지 않거나(<see cref="OppositeGenderLeads"/>) 사용자가 직접 청한 이름(IsRequested))이면서 요청 성별 출생 100명 이상 →
    /// ③ 1위 자격이면서 요청 성별 출생 10명 이상 → ④ 옛 규칙(100명 이상 → 실명 → 점수). 같은 차례 안은 점수순, 점수가 같으면 목록 차례.</para>
    /// <para>②③ 의 1위 자격은 2026-12-11 사용자 결정('1위에서 빼고')이다 — 100명 문턱만 두었을 때 덤프 남아 Top Pick 218회 가운데 여자가 더 많은 이름(하주 남 111·여 161, 영주 남 443·여 687)이
    /// 75 → 90회로 늘었다 → 0회. 덤프는 날짜가 둘뿐이라 여아 몫이 보이지 않는다 — 2019~2025 고른 100날짜 11,700호출에서는 그런 1위가 남아 525(13.5%)·여아 265(6.8%)회였다 → 0회.</para>
    /// <para>③ 이 ④ 의 '100명 이상'보다 앞이라 남아에서 원선(남 40·여 25)이 하주보다 먼저 1위가 된다.
    /// 11,700호출에서 ③ 으로 간 것은 4회, 모두 이선(남 99·여 79)이다. 1위 자격이 있는 이름이 하나도 없으면 ④ 로 옛 1위 그대로다. 성별 무관 요청은 ②③ 이 ④ 와 같아 결과가 바뀌지 않는다.</para>
    /// <para>노트가 실명보다 먼저다(의도): 노트 없는 실명이 하나도 없고 노트 없는 실명 아닌 이름이 있으면 그 이름이 1위다(반대 성별로 기우는 실명을 핵심 추천으로 내지 않는다).
    /// 청한 이름도 노트가 있으면 지금처럼 아래다. 이중 이름 음역도 ②~④ 의 출생 수·실명 조건은 그대로 받는다.</para>
    /// </summary>
    private static int LeadStep(string name, string? gender, bool noted, bool requested)
    {
        if (noted) return IsRealName(name) ? 5 : 6; // 모두 노트가 있을 때만 닿는다(실명 → 점수)
        bool eligible = requested || !OppositeGenderLeads(name, gender);
        long births = RequestedGenderBirths(name, gender);
        if (eligible && births >= TopTierMinBirthsForRequestedGender) return 0;
        if (eligible && births >= RankerEngine.RealNameMinBirths) return 1;
        if (births >= TopTierMinBirthsForRequestedGender) return 2;
        return IsRealName(name) ? 3 : 4;
    }

    /// <summary>탭 후보 가운데 1위(= Top Pick) — 차례는 <see cref="LeadStep"/>, 같은 차례 안은 점수순, 점수가 같으면 목록 차례.</summary>
    public static SmartNameCandidateDto? PickLead(IEnumerable<SmartNameCandidateDto> ordered, string? gender)
        => ordered.Where(n => n.Score.HasValue)
            .OrderBy(n => LeadStep(n.Name, gender, !string.IsNullOrEmpty(n.GenderNote), n.IsRequested))
            .ThenByDescending(n => n.Score!.Value)
            .FirstOrDefault();

    /// <summary>
    /// 랭커 목록의 앞 10개로 탭을 세우면 1위가 될 후보 — 위와 같은 판정(노트 = 탭이 붙이는 GenderLeanLabel, 청한 이름 = <paramref name="requested"/>).
    /// 같은 끝 음절 규칙(RankerEngine.SpreadLastSyllable)이 이 이름을 밀어내지 않게 자르기 전에 고른다(2026-12-11 — 사용자 결정 '1위는 그대로').
    /// </summary>
    public static Candidate? PickLead(IEnumerable<Candidate> ranked, string gender, Func<Candidate, bool> requested)
        => ranked
            .OrderBy(c => LeadStep(c.Name, gender, NamingPrinciples.GenderLeanLabel(c.Name, gender) != null, requested(c)))
            .ThenByDescending(c => c.FinalScore)
            .FirstOrDefault();

    /// <summary>
    /// standard 탭 순서 끝 손질(결정 2-1) — 이미 정한 순서(RankerEngine.RankOrder → 같은 끝 음절 2개까지 → GenderNote 안정 정렬)에서 1위는 <see cref="PickLead(IEnumerable{SmartNameCandidateDto}, string?)"/>(= Top Pick),
    /// 2~3위는 나머지 가운데 <see cref="QualifiesForTopTier"/> 인 앞쪽 이름, 그 뒤는 원래 순서 그대로(올린 이름만 뺀다). 거르지 않는다 — 개수·점수 그대로.
    /// 1위에서 빠진 이름도 2위부터는 제 차례에 선다(다른 이름과 똑같이 같은 끝 음절 규칙은 받는다 — 셋째면 상위 10 밖으로 간다, 11,700호출에서 7회).
    /// 문턱을 넘는 이름이 모자라면 있는 만큼만 올린다. 4위 이하의 점수가 1~3위보다 높을 수 있다(12/01 K4 실명 먼저와 같은 성질).
    /// POST /api/v1/recommendations(RecommendationService 직접)는 이 손질을 하지 않는다 — '상위 3·Top Pick'을 보이는 /smart standard 탭만.
    /// </summary>
    public static List<SmartNameCandidateDto> PromoteRequestedGenderTopTier(List<SmartNameCandidateDto> ordered, string? gender)
    {
        if (PickLead(ordered, gender) is not { } lead) return ordered;
        var promoted = ordered
            .Where(n => n != lead && QualifiesForTopTier(n, gender))
            .Take(TopTierSlots - 1)
            .Prepend(lead)
            .ToList();
        return promoted.Concat(ordered.Where(n => !promoted.Contains(n))).ToList();
    }

    /// <summary>
    /// 핵심 추천 선정.
    /// 카테고리마다 Score 의미·스케일이 다르므로(standard=FinalScore vs 3글자=PronunciationScore 등)
    /// 단순 점수 비교가 부적절. standard(한자 이름) 카테고리 1위를 우선 채택하고,
    /// standard가 비어있을 때만 다른 카테고리 1위로 폴백한다.
    /// <paramref name="gender"/> = 요청 성별(정규화한 값 — male·female·none). 요청 성별 출생 수와 반대 성별 비교에 쓴다(생략하면 none — 남녀 합, 반대 성별 비교 없음).
    /// </summary>
    public static TopPickDto? BuildTopPick(List<NameCategoryDto> categories, string? gender = "none")
    {
        // 1순위: standard 탭의 1위 — 탭 순서 손질(PromoteRequestedGenderTopTier)과 같은 PickLead 하나로 골라 Top Pick = 탭 1위다(차례와 까닭은 PickLead).
        // 이력: 2026-12-01 K5 실명(출생 10명 이상)만 — 11/30 덤프 Top Pick 654회 중 26회가 실명 0명(호지 浩知 19·호리 豪理 5·가리 婽理 2)이었다 ·
        // 2026-12-08 결정 2-1 요청 성별 출생 100명 이상 먼저 · 2026-12-11 반대 성별이 더 많은 이름은 1위에서 뺀다(직접 청한 이름 예외).
        var standard = categories.FirstOrDefault(c => c.Type == "standard");
        if (standard != null)
        {
            var topStandard = PickLead(standard.Names, gender);
            if (topStandard != null)
            {
                return new TopPickDto
                {
                    CategoryType = standard.Type,
                    CategoryLabel = standard.Label,
                    Candidate = topStandard
                };
            }
        }

        // 폴백: standard 비었으면 다른 카테고리에서 최고점 (카테고리 정렬 우선순위 반영됨)
        foreach (var category in categories)
        {
            if (category.Type == "standard") continue;
            var top = category.Names
                .Where(n => n.Score.HasValue)
                .OrderByDescending(n => n.Score!.Value)
                .FirstOrDefault();
            if (top != null)
            {
                return new TopPickDto
                {
                    CategoryType = category.Type,
                    CategoryLabel = category.Label,
                    Candidate = top
                };
            }
        }

        return null;
    }

    /// <summary>Top Pick 의 실명 판정 — 출생 통계 <see cref="RankerEngine.RealNameMinBirths"/>명 이상(standard 탭 순위의 실명 우선과 같은 문턱).</summary>
    private static bool IsRealName(string name)
        => NameForm.Application.Engines.Data.NameGenderData.NameCounts(name, RankerEngine.RealNameMinBirths) != null;

    /// <summary>
    /// 개별 엔진 실패 시 다른 엔진은 계속 실행되도록 안전하게 래핑 — 사용자 응답은 그대로 부분 결과(그 탭만 빠진다)이고,
    /// 실패는 카테고리 이름과 예외로 오류 로그에 남긴다(옛 catch(Exception){} 는 아무것도 남기지 않아 한자 이름 탭이 말없이 사라져도 몰랐다 —
    /// 2026-11-27 smart-swallows-engine-errors). 로그 템플릿에 입력값(성·생년월일)을 넣지 않는다.
    /// </summary>
    private async Task RunSafeAsync(string category, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "스마트 추천 카테고리 실패 — 이 탭은 응답에서 빠진다: {Category}", category);
        }
    }

    /// <summary>
    /// 3글자 탭에 유형마다 청하는 수(2026-12-11 — 89성 × 성별 3 × 톤 3 = 801호출). 5개씩이면 고를 여유가 없어 15장에 같은 첫·끝 음절 셋이 남는 호출이 595, 6개씩이면 17, 7개씩이면 0.
    /// 더 받으면 점수가 높은 한자 유형이 자리를 더 차지한다.
    /// </summary>
    public const int ThreeSyllablePerType = 7;

    /// <summary>3글자 탭 장수 — 화면이 모두 보인다.</summary>
    public const int ThreeSyllableTabSize = 15;

    private static readonly Func<SmartNameCandidateDto, string>[] ThreeSyllableSpreadKeys =
        { n => SyllableSpread.First(n.Name), n => SyllableSpread.Last(n.Name) };

    /// <summary>
    /// 3글자 탭 — 유형 순서(순우리말 → 한자 → 혼합, 비거나 실패한 유형은 건너뜀)로 잇고 같은 FullName 은 앞의 것만 두고,
    /// Score 내림차순으로 안정 정렬한다(점수가 같으면 유형 순서·엔진 순서 그대로). 탭의 #N 이 점수 순위와 같아진다.
    /// <para>
    /// 2026-12-11 사용자 결정: 같은 첫 음절·같은 끝 음절은 각각 2개까지(<see cref="SyllableSpread"/>)로 <see cref="ThreeSyllableTabSize"/>장을 고른다 — 순서만 바꿔서는 이미 든 15장의
    /// 쏠림이 풀리지 않아 유형마다 <see cref="ThreeSyllablePerType"/>개를 받는다. 고를 때 유형마다 엔진 1~3위를 먼저 싣고 나머지를 점수순으로 채운다: 점수로만 고르면 무관 요청에서
    /// 순우리말 남자 태그(엔진이 1~3위로 올린 이름 — <see cref="NoneGenderTopMix"/>, 결정 6-3)가 든 탭이 178 → 95 로 준다(89성 × 톤 3, 기본 톤만 89 → 6). 1~3위를 먼저 실으면 178 그대로다.
    /// 2개 안의 이름이 모자라면(유형 하나가 실패해 14장뿐일 때) 미룬 이름으로 채운다 — 그때도 보이는 차례는 점수순이다(미룬 이름을 뒤에 이으면 순우리말·한자가 빠진 탭의
    /// 70~71%에서 #N 이 점수 순위와 어긋난다 — 801호출 가운데 562·570).
    /// </para>
    /// </summary>
    public static List<SmartNameCandidateDto> MergeThreeSyllable(IEnumerable<List<SmartNameCandidateDto>?> parts)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var merged = new List<SmartNameCandidateDto>();
        var typeTops = new HashSet<SmartNameCandidateDto>(); // 유형마다 엔진 1~3위
        foreach (var part in parts)
        {
            if (part == null) continue;
            typeTops.UnionWith(part.Take(NoneGenderTopMix.Slots));
            foreach (var n in part)
                if (seen.Add(n.FullName)) merged.Add(n);
        }
        merged = merged.OrderByDescending(n => n.Score ?? double.MinValue).ToList();

        var (kept, _) = SyllableSpread.Split(merged.OrderByDescending(typeTops.Contains), ThreeSyllableSpreadKeys);
        var spread = kept.Take(ThreeSyllableTabSize).ToHashSet();
        var chosen = merged.OrderByDescending(spread.Contains).Take(ThreeSyllableTabSize).ToHashSet();
        return merged.Where(chosen.Contains).ToList();
    }

    /// <summary>
    /// 스레드-세이프하게 카테고리 결과 추가
    /// 같은 type이 이미 있으면 names를 합치고 중복 FullName은 제거 (ThreeSyllable 3종 호출 등)
    /// </summary>
    private static void AddCategory(
        List<NameCategoryDto> results,
        object lockObj,
        string type,
        string label,
        string engineUsed,
        List<SmartNameCandidateDto> names)
    {
        if (names.Count == 0) return;

        lock (lockObj)
        {
            var existing = results.FirstOrDefault(c => c.Type == type);
            if (existing != null)
            {
                var seenFullNames = new HashSet<string>(
                    existing.Names.Select(n => n.FullName));
                foreach (var n in names)
                {
                    if (seenFullNames.Add(n.FullName))
                    {
                        existing.Names.Add(n);
                    }
                }
                return;
            }

            results.Add(new NameCategoryDto
            {
                Type = type,
                Label = label,
                EngineUsed = engineUsed,
                Names = names
            });
        }
    }

    private static bool HasParentInfo(SmartRecommendationRequestDto request)
    {
        return !string.IsNullOrWhiteSpace(request.FatherName)
            || !string.IsNullOrWhiteSpace(request.MotherName)
            || !string.IsNullOrWhiteSpace(request.StoryKeyword);
    }

    private static List<string> BuildStandardTags(CandidateDto candidate)
    {
        var tags = new List<string>();
        // 부모 기반 후보는 사용자 라벨만(방식 코드·계승 꼴은 태그로 내지 않는다 — 2026-10-28), 그 밖의 후보는 옛 그대로 이름 분류
        if (!string.IsNullOrEmpty(candidate.NamingLabel))
            tags.Add(candidate.NamingLabel);
        else if (!string.IsNullOrEmpty(candidate.NameType) && string.IsNullOrEmpty(candidate.NamingModel))
            tags.Add(candidate.NameType);
        if (candidate.RarityScore > 0)
            tags.Add($"희귀도:{candidate.RarityScore}");
        if (!string.IsNullOrEmpty(candidate.EnglishEquivalent))
            tags.Add($"EN:{candidate.EnglishEquivalent}");
        return tags;
    }
}
