using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;

namespace NameForm.Application.Engines;

/// <summary>
/// 3글자 이름 추천 엔진 구현
/// 순우리말 모프 조합 + 한자 3글자 + 혼합 방식 지원
/// </summary>
public class ThreeSyllableEngine : IThreeSyllableEngine
{
    // ── 순우리말 앞 조각 (prefix, 2음절) ──
    private static readonly List<MorphemeEntry> _prefixes = new()
    {
        new("여울", "여울물, 물이 흐르는 곳", "female", "soft"),
        new("다소", "다소곳하다, 조용하고 얌전한", "female", "soft"),
        new("미나", "미나리, 들판의 식물", "female", "soft"),
        new("하늘", "하늘, 천공", "neutral", "neutral"),
        new("바다", "바다, 넓은 바다", "neutral", "strong"),
        new("가을", "가을, 풍요로운 계절", "female", "soft"),
        new("새벽", "새벽, 여명", "neutral", "strong"),
        new("나래", "날개, 비상", "neutral", "neutral"),
        new("아라", "바다(고어), 아름다운 바다", "female", "soft"),
        new("다온", "좋은 일이 다 온다", "neutral", "soft"),
        new("가온", "가운데, 중심", "neutral", "neutral"),
        new("하루", "하루, 소중한 하루", "neutral", "neutral"),
        new("이슬", "이슬, 맑은 물방울", "female", "soft"),
        new("보라", "보라색, 고귀한 빛깔", "female", "soft"),
        new("누리", "세상, 온 세상", "neutral", "neutral"),
        new("채운", "채우다, 가득 채우다", "neutral", "strong"),
        new("한울", "큰 울타리, 하늘(고어)", "male", "strong"),
        new("노을", "노을, 저녁놀", "female", "soft"),
        new("마루", "꼭대기, 산마루", "male", "strong"),
        new("나린", "내리다, 하늘에서 내리는", "female", "soft"),
        new("다솜", "사랑(고어)", "female", "soft"),
        new("라온", "즐거운(고어)", "neutral", "soft"),
        new("바람", "바람, 자유로운 바람", "male", "strong"),
        new("소담", "생김새가 탐스러운", "female", "soft"),
        new("푸른", "푸르다, 청량한", "neutral", "strong"),
        new("별빛", "별의 빛", "female", "soft"),
        new("미르", "용(고어)", "male", "strong"),
        new("온누", "온 세상(고어)", "neutral", "neutral"),
        new("찬솔", "찬란한 소나무", "male", "strong"),
        new("다울", "다스리다, 다스림", "male", "strong"),
    };

    // ── 순우리말 뒤 조각 (suffix, 1음절) ──
    private static readonly List<MorphemeEntry> _suffixes = new()
    {
        new("결", "결, 순수한 결", "neutral", "soft"),
        new("미", "아름답다", "female", "soft"),
        new("수", "수, 맑은 물", "neutral", "neutral"),
        new("빛", "빛, 밝은 빛", "neutral", "strong"),
        new("솔", "소나무, 곧은 나무", "neutral", "strong"),
        new("별", "별, 반짝이는 별", "female", "soft"),
        new("꽃", "꽃, 아름다운 꽃", "female", "soft"),
        new("님", "님, 존경하는 분", "neutral", "neutral"),
        new("비", "비, 촉촉한 비", "female", "soft"),
        new("달", "달, 밝은 달빛", "female", "soft"),
        new("봄", "봄, 시작의 계절", "female", "soft"),
        new("강", "강, 큰 강물", "male", "strong"),
        new("샘", "샘, 맑은 샘물", "neutral", "neutral"),
        new("울", "울타리, 울림", "neutral", "neutral"),
        new("힘", "힘, 강인한 힘", "male", "strong"),
    };

    // 금칙어
    private static readonly HashSet<string> _forbiddenWords = new()
    {
        "바보", "멍청", "못난", "나쁜", "악마", "흉측", "죽음", "병신", "고생", "불행",
        "개나", "씨발", "지랄", "미친"
    };

    // 생활어 충돌
    private static readonly HashSet<string> _collisionWords = new()
    {
        "사과", "바나나", "자동차", "의자", "책상", "침대", "신발", "가방"
    };

    // ── 큐레이션된 3글자 이름 DB ──
    // data/three-syllable-curated.json에서 로드. 하드코딩 제거 (2026-04, B-2 후속 옵션 B Step 1)
    private static IReadOnlyList<CuratedThreeSyllableEntry> _curatedNames
        => ThreeSyllableCuratedLoader.Entries;

    // 이하 기존 하드코딩 리스트는 데이터 파일로 이전됨. 참조용 주석만 보존.
    /*
        // ── 순우리말 3글자 (여성/부드러움) ──
        new("여울결", "여울물이 흐르는 맑은 결", "pure-korean", "female", "soft", 85),
        new("다소미", "다소곳하고 아름다운 사람", "pure-korean", "female", "soft", 83),
        new("이슬빛", "맑은 이슬의 빛", "pure-korean", "female", "soft", 82),
        new("노을빛", "저녁 노을의 빛", "pure-korean", "female", "soft", 84),
        new("봄나래", "봄날의 날개", "pure-korean", "female", "soft", 83),
        new("봄이슬", "봄날의 맑은 이슬", "pure-korean", "female", "soft", 81),
        new("이슬별", "이슬처럼 맑은 별", "pure-korean", "female", "soft", 82),
        new("별빛꽃", "별빛처럼 피어난 꽃", "pure-korean", "female", "soft", 80),
        new("가을별", "가을밤의 별", "pure-korean", "female", "soft", 83),
        new("노을결", "노을빛 고운 결", "pure-korean", "female", "soft", 82),
        new("나린별", "하늘에서 내려온 별", "pure-korean", "female", "soft", 81),
        new("보람빛", "보람찬 빛", "pure-korean", "female", "soft", 80),
        new("다솜빛", "사랑의 빛", "pure-korean", "female", "soft", 82),
        new("소담빛", "탐스러운 빛", "pure-korean", "female", "soft", 81),
        new("아라별", "바다(고어)의 별", "pure-korean", "female", "soft", 83),
        new("나래빛", "날개의 빛", "pure-korean", "female", "soft", 80),
        new("보라빛", "고귀한 보라색 빛", "pure-korean", "female", "soft", 81),
        new("라온별", "즐거운 별", "pure-korean", "female", "soft", 80),
        new("별빛결", "별빛의 고운 결", "pure-korean", "female", "soft", 82),
        new("물빛결", "맑은 물빛의 결", "pure-korean", "female", "soft", 80),

        // ── 순우리말 3글자 (중성/중립) ──
        new("가온빛", "가운데의 빛, 중심이 되는 빛", "pure-korean", "neutral", "neutral", 85),
        new("하늘빛", "하늘의 푸른 빛", "pure-korean", "neutral", "neutral", 86),
        new("가람빛", "강(가람)의 빛", "pure-korean", "neutral", "neutral", 82),
        new("나루빛", "나루터의 빛", "pure-korean", "neutral", "neutral", 80),
        new("누리빛", "온 세상의 빛", "pure-korean", "neutral", "neutral", 83),
        new("해오름", "해가 떠오르다", "pure-korean", "neutral", "neutral", 85),
        new("비나리", "빌다, 축복하다", "pure-korean", "neutral", "neutral", 82),
        new("다온결", "좋은 일이 다 오는 결", "pure-korean", "neutral", "neutral", 83),
        new("가온결", "가운데의 결, 중심의 결", "pure-korean", "neutral", "neutral", 84),
        new("한결빛", "한결같은 빛", "pure-korean", "neutral", "neutral", 82),
        new("하루빛", "소중한 하루의 빛", "pure-korean", "neutral", "neutral", 81),
        new("라온빛", "즐거운 빛", "pure-korean", "neutral", "neutral", 80),

        // ── 순우리말 3글자 (남성/강인함) ──
        new("한울빛", "큰 하늘의 빛", "pure-korean", "male", "strong", 84),
        new("바다솔", "바다의 소나무", "pure-korean", "male", "strong", 83),
        new("솔바람", "소나무 사이 바람", "pure-korean", "male", "strong", 85),
        new("마루빛", "꼭대기의 빛", "pure-korean", "male", "strong", 82),
        new("세찬빛", "세차고 힘찬 빛", "pure-korean", "male", "strong", 83),
        new("한빛솔", "큰 빛의 소나무", "pure-korean", "male", "strong", 81),
        new("미르빛", "용의 빛", "pure-korean", "male", "strong", 82),
        new("새벽별", "새벽의 별", "pure-korean", "neutral", "strong", 84),
        new("달빛솔", "달빛 아래 소나무", "pure-korean", "neutral", "neutral", 83),
        new("별빛솔", "별빛 아래 소나무", "pure-korean", "neutral", "neutral", 82),
        new("솔빛결", "소나무빛의 결", "pure-korean", "neutral", "neutral", 81),
        new("하늘솔", "하늘의 소나무", "pure-korean", "neutral", "strong", 83),
        new("바다별", "바다의 별", "pure-korean", "neutral", "strong", 82),
        new("풀빛결", "풀빛의 결", "pure-korean", "neutral", "soft", 79),
        new("하늘결", "하늘의 결", "pure-korean", "neutral", "soft", 83),
        new("달빛결", "달빛의 결", "pure-korean", "neutral", "soft", 82),
        new("가을빛", "가을의 빛", "pure-korean", "neutral", "soft", 83),
        new("봄빛솔", "봄빛의 소나무", "pure-korean", "neutral", "neutral", 80),
        new("가을솔", "가을의 소나무", "pure-korean", "neutral", "neutral", 80),
        new("나래솔", "날개의 소나무", "pure-korean", "neutral", "neutral", 81),

        // ── 한자 기반 3글자 (여성/부드러움) ──
        new("서연빈", "고운 연꽃의 빛", "hanja", "female", "soft", 84),
        new("하연주", "하늘 연꽃의 구슬", "hanja", "female", "soft", 83),
        new("지연서", "연못 연꽃의 서리", "hanja", "female", "soft", 82),
        new("예원빈", "예쁜 동산의 빛", "hanja", "female", "soft", 83),
        new("채연서", "빛깔 연꽃의 서광", "hanja", "female", "soft", 82),
        new("다인서", "많은 인연의 서광", "hanja", "female", "soft", 81),
        new("하윤서", "하늘 빛남의 서광", "hanja", "female", "soft", 84),
        new("예서윤", "예쁘고 빛나는 윤기", "hanja", "female", "soft", 83),
        new("수아린", "맑고 빛나는 아이", "hanja", "female", "soft", 82),
        new("소윤빈", "맑은 윤기의 빛", "hanja", "female", "soft", 81),
        new("나윤서", "나아가는 윤기 서광", "hanja", "female", "soft", 80),
        new("채윤서", "화사한 윤기 서광", "hanja", "female", "soft", 82),

        // ── 한자 기반 3글자 (남성/강인함) ──
        new("도현우", "도를 깨달은 현명한 씩씩함", "hanja", "male", "strong", 84),
        new("민서준", "영민한 서광의 준수함", "hanja", "male", "strong", 83),
        new("서현우", "서린 현명한 씩씩함", "hanja", "male", "strong", 82),
        new("민준서", "영민하고 준수한 서광", "hanja", "male", "strong", 83),
        new("도윤서", "도를 닦고 빛나는 서광", "hanja", "male", "strong", 82),
        new("지호연", "지혜와 호연지기의 인연", "hanja", "male", "strong", 81),
        new("현우진", "현명하고 씩씩한 진취력", "hanja", "male", "strong", 83),
        new("도준혁", "도를 닦은 준수한 혁신", "hanja", "male", "strong", 82),
        new("서준호", "서린 준수한 호연지기", "hanja", "male", "strong", 81),
        new("민호준", "영민한 호연지기 준수함", "hanja", "male", "strong", 80),

        // ── 한자 기반 3글자 (중성) ──
        new("민지혜", "영민한 지혜", "hanja", "neutral", "neutral", 83),
        new("하연서", "하늘 연꽃 서광", "hanja", "neutral", "neutral", 82),
        new("도하윤", "도를 닦은 하늘 윤기", "hanja", "neutral", "neutral", 81),
        new("서윤하", "서린 윤기 하늘", "hanja", "neutral", "neutral", 82),
        new("시우연", "시작하는 비의 인연", "hanja", "neutral", "neutral", 80),
        new("윤서하", "빛나는 서광 하늘", "hanja", "neutral", "neutral", 81),

        // ── 혼합형 3글자 ──
        new("하늘빈", "하늘의 빛(빈)", "mixed", "neutral", "soft", 82),
        new("별빛윤", "별빛의 윤기", "mixed", "neutral", "soft", 81),
        new("솔빛준", "소나무빛의 준수함", "mixed", "male", "strong", 80),
        new("가온서", "가운데의 서광", "mixed", "neutral", "neutral", 82),
        new("나래윤", "날개의 빛남", "mixed", "neutral", "soft", 81),
        new("다솜서", "사랑의 서광", "mixed", "female", "soft", 80),
        new("마루준", "꼭대기의 준수함", "mixed", "male", "strong", 81),
        new("이슬윤", "이슬의 윤기", "mixed", "female", "soft", 82),
        new("누리서", "세상의 서광", "mixed", "neutral", "neutral", 80),
        new("바람준", "바람의 준수함", "mixed", "male", "strong", 80),
    };
    */

    public async Task<List<ThreeSyllableCandidate>> GenerateCandidatesAsync(
        string lastName,
        string gender,
        string tone,
        string nameType,
        int count)
    {
        // count 범위 보정
        count = Math.Clamp(count, 1, 50);

        var candidates = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();
        // 큐레이션 이름 — 결과 순서에서 조합 폴백보다 늘 앞선다(아래 정렬). 후보 DTO(IThreeSyllableEngine.cs)는 그대로 두고 엔진 안에서만 가른다
        var curatedNames = new HashSet<string>(StringComparer.Ordinal);

        // 1단계: 큐레이션 DB에서 조건 맞는 이름 우선 선택
        var curatedCandidates = GetCuratedCandidates(lastName, gender, tone, nameType);
        foreach (var c in curatedCandidates)
        {
            if (!seen.Contains(c.Name))
            {
                seen.Add(c.Name);
                candidates.Add(c);
                curatedNames.Add(c.Name);
            }
        }

        // 2단계: 부족하면 기존 모프 조합으로 보충 — '부족'은 아래 거르기를 지난 큐레이션 수로 판단한다. 옛 판단은 거르기 전 수라
        // 큐레이션이 count 개 이상 있다가 거르기(금칙어·생활어·성 경계·음운·부정 연상)에서 빠지면 보충 없이 모자란 채로 냈다
        // (박·혼합·남아·부드러움 10개 요청 → 7개, 같은 조건 20개 요청은 20개 — 2026-11-27 검토 뒤 실측)
        if (candidates.Count(PassesNameFilters) < count)
        {
            List<ThreeSyllableCandidate> morphCandidates;
            switch (nameType.ToLower())
            {
                case "pure-korean":
                    morphCandidates = GeneratePureKoreanCandidates(lastName, gender, tone);
                    break;
                case "hanja":
                    morphCandidates = GenerateHanjaCandidates(lastName, gender, tone);
                    break;
                case "mixed":
                    morphCandidates = GenerateMixedCandidates(lastName, gender, tone);
                    break;
                default:
                    morphCandidates = GeneratePureKoreanCandidates(lastName, gender, tone);
                    break;
            }

            foreach (var c in morphCandidates)
            {
                if (!seen.Contains(c.Name))
                {
                    seen.Add(c.Name);
                    candidates.Add(c);
                }
            }
        }

        candidates = candidates.Where(PassesNameFilters).ToList();

        // 금칙어/부정적 발음 거르기 — 큐레이션 보충 판단(2단계)과 최종 목록이 같은 술어를 쓴다
        bool PassesNameFilters(ThreeSyllableCandidate c) =>
            !ContainsForbiddenWord(c.Name)
            && !ContainsCollisionWord(c.Name)
            // 생성 경로 공용 거르기(NamingPrinciples.SurnameRejectReason, 2026-11-27 BE-4): 성과 같은 첫 글자(이 + 이슬윤), 공용 금칙어(이름 안·성과 이름 경계)
            && NamingPrinciples.SurnameRejectReason(lastName, c.Name) == null
            // 음운 하드필터 (2026-04-21 옵션 C Phase 2):
            // 존재 불가 이름(박가/밥보/맛다류 동일자음 중복)만 배제.
            // 경음화/비음화/격음화 등 자연 변동은 통과.
            // 성 안의 경계는 보지 않는다 — 성 마지막 음절부터(성과 이름 경계 + 이름 안). 옛 검사는 성 + 이름 전체라 '독고'(ㄱ+ㄱ) 안에서 걸려 독고 씨 결과가 0개였다(2026-11-27)
            && !KoreanUtils.IsPhonologicallyBlocked(SurnameBoundaryAndName(lastName, c))
            // 형태소 부정연상 하드필터 (2026-04-21 옵션 C Phase 3):
            // "허하X", "박하X", "안돼X" 등 성+이름이 명백한 부정 의미 단어를 형성하면 배제.
            // 기존 AestheticEngine이 감점 처리하던 걸 ThreeSyllableEngine도 사전 필터로 공유.
            // DetectNegativePatterns가 "성명조합_부정연상:" 접두사로 반환하는 결과만 차단 대상.
            && !HasSurnameNameNegativeAssociation(c.FullName);

        // gender/tone 보너스를 발음 점수에 가산하여 정렬
        var normalizedGender = (gender ?? "none").ToLower();
        var normalizedTone = (tone ?? "neutral").ToLower();
        foreach (var c in candidates)
        {
            c.PronunciationScore += CalculateGenderToneBonus(
                c.GenderTag, c.ToneTag, normalizedGender, normalizedTone);
            c.PronunciationScore = Math.Min(c.PronunciationScore, 100);
        }

        // 큐레이션 먼저(발음 점수 내림차순), 조합 폴백은 그 뒤에서만(발음 점수 내림차순) 상위 count개.
        // 옛 정렬은 발음 점수 하나라 한자 조합(감점 없음 + 성별·톤 일치 +12)이 큐레이션을 이겨, '한자' 유형을 10개 → 20개로 늘리면
        // 앞에 보이던 큐레이션 이름(윤서하·민지혜)이 빠지고 '김요태빈·김요태국·김요하빈 …'(20개 중 15개가 '요')이 자리를 채웠다
        // (2026-11-27 three-syllable-hanja-combos-outrank). 감점만으로는 그 가산이 상쇄해 순서를 지킬 수 없어 갈래로 나눈다 —
        // 그래서 개수를 늘려도 앞의 이름은 그대로다(10개 요청 = 20개 요청의 앞 10개). 폴백은 같은 첫 음절을 MaxFallbackPerFirstSyllable 개까지 먼저 싣고
        // (순우리말 '여울X'·혼합·한자 '요X' 같은 조각 조립 군집), 그래도 모자라면 캡에 걸려 미룬 폴백을 발음 점수 순으로 뒤에 채운다 — 캡은 순서의 선호이지
        // 거르기가 아니다(1차 수정은 거르기라 혼합 30개 요청이 흔한 성 대부분에서 25~26개·박 남아 부드러움 20개 요청이 17개로 줄었다 — 같은 날 검토).
        // 어느 칸이 캡 안인지는 그보다 높은 폴백만으로 정해지므로 앞의 이름이 개수에 따라 바뀌지 않는다.
        // 화면 점수는 발음 점수 그대로라 큐레이션 끝 이름보다 높은 폴백 점수가 뒤에 올 수 있다
        var firstSyllableCounts = new Dictionary<char, int>();
        var preferred = new List<ThreeSyllableCandidate>();
        var deferred = new List<ThreeSyllableCandidate>();
        foreach (var c in candidates
            .OrderByDescending(c => curatedNames.Contains(c.Name))
            .ThenByDescending(c => c.PronunciationScore))
        {
            if (!curatedNames.Contains(c.Name))
            {
                var first = c.Name[0];
                if (firstSyllableCounts.GetValueOrDefault(first) >= MaxFallbackPerFirstSyllable)
                {
                    deferred.Add(c);
                    continue;
                }
                firstSyllableCounts[first] = firstSyllableCounts.GetValueOrDefault(first) + 1;
            }
            preferred.Add(c);
        }
        var top = preferred.Concat(deferred).Take(count).ToList();

        // 음운 특성 노트 부착 (감점 없음, Explanation 용도):
        // 상위 후보에만 생성해서 불필요한 연산 절감.
        foreach (var c in top)
        {
            c.PhonologyNotes = KoreanUtils.DescribePhonology(c.FullName);
        }

        return await Task.FromResult(top);
    }

    /// <summary>
    /// 큐레이션 DB에서 조건에 맞는 이름을 선택하여 ThreeSyllableCandidate로 변환
    /// </summary>
    private List<ThreeSyllableCandidate> GetCuratedCandidates(
        string lastName, string gender, string tone, string nameType)
    {
        var normalizedType = nameType.ToLower();
        var results = new List<ThreeSyllableCandidate>();

        var filtered = _curatedNames.Where(c =>
        {
            // 이름 타입 필터 (default -> pure-korean)
            var targetType = normalizedType;
            if (targetType != "pure-korean" && targetType != "hanja" && targetType != "mixed")
                targetType = "pure-korean";

            if (c.NameType != targetType) return false;

            // 성별 필터
            if (gender == "male" && c.Gender == "female") return false;
            if (gender == "female" && c.Gender == "male") return false;

            // 톤 필터
            if (tone == "soft" && c.Tone == "strong") return false;
            if (tone == "strong" && c.Tone == "soft") return false;

            // 3글자인지 확인
            if (c.Name.Length != 3) return false;

            return true;
        });

        foreach (var curated in filtered)
        {
            var fullName = lastName + curated.Name;
            var pronScore = EvaluateFourSyllablePronunciation(lastName, curated.Name);

            if (pronScore < 30) continue; // 발음이 어색하면 제외

            // 큐레이션 이름은 가산 적용 — 발음 평가가 주, 큐레이션 보너스가 보조
            // (Math.Max로 강제 끌어올리면 변별력 잃어 점수가 한 곳에 몰림)
            var curatedBonus = Math.Max(0, (curated.BaseScore - 70) * 0.4);
            var adjustedScore = pronScore + curatedBonus;

            // 큐레이션 이름의 Components: prefix(2글자) + suffix(1글자) 또는 한자 3글자 형태
            var components = BuildCuratedComponents(curated);

            results.Add(new ThreeSyllableCandidate
            {
                Name = curated.Name,
                FullName = fullName,
                Meaning = curated.Meaning,
                NameType = curated.NameType,
                Components = components,
                PronunciationScore = adjustedScore,
                GenderTag = curated.Gender,
                ToneTag = curated.Tone
            });
        }

        return results;
    }

    /// <summary>
    /// 큐레이션 이름의 Components 생성
    /// hanja 타입: 1글자씩 3개 / pure-korean, mixed: prefix(2) + suffix(1)
    /// </summary>
    private static List<string> BuildCuratedComponents(CuratedThreeSyllableEntry curated)
    {
        if (curated.NameType == "hanja")
        {
            // 한자 3글자: 각 글자를 독립 요소로
            return new List<string>
            {
                curated.Name[0].ToString(),
                curated.Name[1].ToString(),
                curated.Name[2].ToString()
            };
        }

        // pure-korean / mixed: prefix(2) + suffix(1)
        return new List<string>
        {
            curated.Name[..2],
            curated.Name[2..],
        };
    }

    /// <summary>
    /// 순우리말 모프 폴백 감점 (Step 3, 2026-04-21).
    /// 기계적 prefix+suffix 조합("허다소결")이 큐레이션(BaseScore~80)을 이기지 못하도록
    /// 발음 점수에서 차감. 단, 발음 자체가 매우 좋은 조합은 감점 후에도 충분히 경쟁력 유지.
    /// </summary>
    private const double PureKoreanFallbackPenalty = 15.0;

    /// <summary>
    /// 혼합형 폴백 감점 — 순수 조합이라 신뢰도가 낮아 pure-korean과 유사하게 감점.
    /// </summary>
    private const double MixedFallbackPenalty = 12.0;

    /// <summary>
    /// 한자 3글자 조합 폴백 감점 (2026-11-27) — 혼합형과 같은 강도. 옛 한자 조합만 감점이 없어 발음 점수 그대로(83~88) 큐레이션과 겨뤘다.
    /// 순서는 감점이 아니라 '큐레이션 먼저' 정렬이 지킨다(GenerateCandidatesAsync) — 감점은 화면 점수를 다른 유형의 조합과 같은 기준으로 맞춘다.
    /// </summary>
    private const double HanjaFallbackPenalty = 12.0;

    /// <summary>
    /// 조합 폴백에서 같은 첫 음절을 먼저 싣는 개수 — 창의 엔진의 첫음절 캡(2)과 같다. 큐레이션 이름은 세지 않고 빼지도 않는다.
    /// 거르기가 아니라 순서의 선호다 — 셋째부터는 캡 안의 폴백이 모두 실린 뒤 요청 개수가 모자랄 때만 뒤에 채운다
    /// </summary>
    private const int MaxFallbackPerFirstSyllable = 2;

    /// <summary>
    /// 순우리말 3글자 생성: prefix(2음절) + suffix(1음절)
    /// 큐레이션 DB에 없는 조합은 기계적 폴백이므로 <see cref="PureKoreanFallbackPenalty"/> 감점.
    /// </summary>
    private List<ThreeSyllableCandidate> GeneratePureKoreanCandidates(
        string lastName, string gender, string tone)
    {
        var results = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();

        var filteredPrefixes = FilterMorphemes(_prefixes, gender, tone);
        var filteredSuffixes = FilterMorphemes(_suffixes, gender, tone);

        foreach (var prefix in filteredPrefixes)
        {
            foreach (var suffix in filteredSuffixes)
            {
                var name = prefix.Text + suffix.Text;
                if (name.Length != 3) continue;
                if (seen.Contains(name)) continue;
                seen.Add(name);

                var fullName = lastName + name;
                var pronScore = EvaluateFourSyllablePronunciation(lastName, name);

                if (pronScore < 30) continue; // 발음이 너무 어색하면 제외

                // 폴백 감점 적용 — 큐레이션보다 아래로 내림
                var adjustedScore = Math.Max(pronScore - PureKoreanFallbackPenalty, 25.0);

                results.Add(new ThreeSyllableCandidate
                {
                    Name = name,
                    FullName = fullName,
                    Meaning = $"{prefix.Meaning} + {suffix.Meaning}",
                    NameType = "pure-korean",
                    Components = new List<string> { prefix.Text, suffix.Text },
                    PronunciationScore = adjustedScore,
                    GenderTag = ResolveCombinedGender(prefix.Gender, suffix.Gender),
                    ToneTag = ResolveCombinedTone(prefix.Tone, suffix.Tone)
                });
            }
        }

        return results;
    }

    /// <summary>
    /// 한자 3글자 생성: Core Dataset(Core_v1) 티어 기반 결정론적 조합.
    /// 2026-04 B-2 후속 옵션 B Step 2 — 랜덤 샘플링 제거, NamePoolEngine과 같은 패턴.
    /// Tier1: Core_v1 × Core_v1 × Core_v1 (검수 완료)
    /// Tier2: Core × Tier2(대법원+CJK Basic) 폴백
    /// </summary>
    private List<ThreeSyllableCandidate> GenerateHanjaCandidates(
        string lastName, string gender, string tone)
    {
        var results = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();

        // 1음절 Reading 한자만 (3한자=3음절 이름). 불용(ForbiddenNameHanjaSet)·뜻 없는 글자는 생성 풀에서 뺀다 — /name·/evaluate 와 같은 술어(HanjaSelector.IsUsableNameHanja, 2026-10-27).
        // 코어셋(Core_v1)은 오행 검수 커버리지라 불용 글자도 들어 있어 Tier 1 도 거른다
        var allHanja = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1 && HanjaSelector.IsUsableNameHanja(h))
            .ToList();

        // 성별/톤 필터
        allHanja = FilterHanjaByGenderTone(allHanja, gender, tone);

        // ── Tier 1: Core Dataset v1 (검수 완료) ─────────────────────────
        var coreHanja = allHanja.Where(h => h.Source == "Core_v1").ToList();
        var natureCore  = SortByQuality(coreHanja.Where(h => h.Category == "자연").ToList());
        var virtueCore  = SortByQuality(coreHanja.Where(h => h.Category == "덕목").ToList());
        var conceptCore = SortByQuality(coreHanja.Where(h => h.Category == "개념").ToList());
        var otherCore   = SortByQuality(coreHanja.Where(h =>
            h.Category == "기타" || string.IsNullOrEmpty(h.Category)).ToList());

        // ── Tier 2: 대법원 등재 + CJK Basic + 뜻 있음 (Core 외 보충) ─────
        var tier2 = allHanja.Where(h =>
            h.Source != "Core_v1" &&
            h.IsGovernmentListed &&
            HanjaData.IsInCjkBasicRange(h.Character) &&
            !string.IsNullOrEmpty(h.Meaning)).ToList();

        var natureTier2  = SortByQuality(tier2.Where(h => h.Category == "자연").ToList());
        var virtueTier2  = SortByQuality(tier2.Where(h => h.Category == "덕목").ToList());
        var conceptTier2 = SortByQuality(tier2.Where(h => h.Category == "개념").ToList());

        // ── 1순위: Core × Core × Core 조합 ───────────────────────────────
        GenerateThreeHanjaCombos(natureCore,  virtueCore,  conceptCore, lastName, results, seen, maxPerList: 10);
        GenerateThreeHanjaCombos(virtueCore,  conceptCore, natureCore,  lastName, results, seen, maxPerList: 10);
        GenerateThreeHanjaCombos(conceptCore, natureCore,  virtueCore,  lastName, results, seen, maxPerList: 10);
        GenerateThreeHanjaCombos(natureCore,  natureCore,  virtueCore,  lastName, results, seen, maxPerList: 8);
        GenerateThreeHanjaCombos(virtueCore,  virtueCore,  conceptCore, lastName, results, seen, maxPerList: 8);

        // Core "기타"도 검수 완료자이므로 허용 (NamePoolEngine과 동일 정책)
        if (results.Count < 80)
        {
            GenerateThreeHanjaCombos(natureCore, virtueCore,  otherCore, lastName, results, seen, maxPerList: 8);
            GenerateThreeHanjaCombos(natureCore, otherCore,   virtueCore, lastName, results, seen, maxPerList: 6);
        }

        // ── 2순위: Core × Tier2 (Core 풀이 모자랄 때 보충) ───────────────
        if (results.Count < 50)
        {
            GenerateThreeHanjaCombos(natureCore, virtueCore, conceptTier2, lastName, results, seen, maxPerList: 6);
            GenerateThreeHanjaCombos(virtueCore, natureCore, virtueTier2,  lastName, results, seen, maxPerList: 6);
            GenerateThreeHanjaCombos(natureCore, virtueTier2, conceptCore, lastName, results, seen, maxPerList: 6);
        }

        // ── 3순위: Tier2 × Tier2 × Tier2 폴백 (매우 드물게 발동) ────────
        if (results.Count < 20)
        {
            GenerateThreeHanjaCombos(natureTier2, virtueTier2, conceptTier2, lastName, results, seen, maxPerList: 6);
        }

        return results;
    }

    /// <summary>
    /// 3한자 조합 생성 헬퍼. 품질 순 리스트에서 상위 maxPerList개씩 전수 조합.
    /// 같은 한자 중복 배제, 발음 점수 30 미만 제외, seen HashSet으로 중복 방지.
    /// </summary>
    private void GenerateThreeHanjaCombos(
        List<HanjaData.HanjaInfo> list1,
        List<HanjaData.HanjaInfo> list2,
        List<HanjaData.HanjaInfo> list3,
        string lastName,
        List<ThreeSyllableCandidate> results,
        HashSet<string> seen,
        int maxPerList)
    {
        if (list1.Count == 0 || list2.Count == 0 || list3.Count == 0) return;

        foreach (var h1 in list1.Take(maxPerList))
        {
            // 이름 첫 음절 두음(룡·림·녀 — 자모 규칙, NamingPrinciples.ViolatesInitialDueum). 옛 조합은 '김룡요호'를 냈다
            if (h1.Reading.Length != 1 || NamingPrinciples.ViolatesInitialDueum(h1.Reading[0])) continue;

            foreach (var h2 in list2.Take(maxPerList))
            {
                // 같은 독음 — 옛 검사는 글자 객체 비교라 元·園 처럼 다른 글자의 같은 소리('원원X')를 거르지 못했다
                if (h1.Reading == h2.Reading) continue;

                foreach (var h3 in list3.Take(maxPerList))
                {
                    if (h3.Reading == h1.Reading || h3.Reading == h2.Reading) continue;

                    var name = h1.Reading + h2.Reading + h3.Reading;
                    if (name.Length != 3) continue;
                    if (seen.Contains(name)) continue;
                    seen.Add(name);

                    // 생성 경로 공용 관문(NamingPrinciples.CommonRejectReason — 성과 같은 첫 글자·금칙어(이름 안·성 경계)·생활어·부정 동음·생성 전용 낱말).
                    // 옛 조합은 엔진 안 금칙어 14단어만 봤다
                    if (NamingPrinciples.CommonRejectReason(lastName, name) != null) continue;

                    var pronScore = EvaluateFourSyllablePronunciation(lastName, name);
                    if (pronScore < 30) continue;

                    results.Add(new ThreeSyllableCandidate
                    {
                        Name = name,
                        FullName = lastName + name,
                        Meaning = BuildHanjaMeaning(h1, h2, h3),
                        NameType = "hanja",
                        Components = new List<string>
                        {
                            $"{h1.Character}({h1.Reading})",
                            $"{h2.Character}({h2.Reading})",
                            $"{h3.Character}({h3.Reading})"
                        },
                        // 폴백 감점(혼합형과 같은 강도) — 하한 28 도 혼합형과 같다
                        PronunciationScore = Math.Max(pronScore - HanjaFallbackPenalty, 28.0),
                        GenderTag = ResolveHanjaGender(h1, h2, h3),
                        ToneTag = ResolveHanjaTone(h1, h2, h3)
                    });
                }
            }
        }
    }

    /// <summary>
    /// 한자 목록을 관련성 점수 내림차순 + Character Ordinal(동점시) 정렬.
    /// NamePoolEngine의 SortByQuality와 동일 로직. Core_v1/S등급 가점 자동 반영.
    /// </summary>
    private static List<HanjaData.HanjaInfo> SortByQuality(List<HanjaData.HanjaInfo> list)
    {
        return list
            .Where(h => !string.IsNullOrEmpty(h.Reading))
            .OrderByDescending(HanjaData.CalculateRelevanceScore)
            .ThenBy(h => h.Character, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// 혼합형: 순우리말 prefix + 한자 suffix 또는 한자 prefix + 순우리말 suffix.
    /// Step 3 (2026-04-21): 결정론화 — OrderBy(Guid.NewGuid()) + Random 제거,
    /// SortByQuality 기반 상위 N개 한자로 전수 조합. 폴백 감점 <see cref="MixedFallbackPenalty"/> 적용.
    /// </summary>
    private List<ThreeSyllableCandidate> GenerateMixedCandidates(
        string lastName, string gender, string tone)
    {
        var results = new List<ThreeSyllableCandidate>();
        var seen = new HashSet<string>();

        var filteredPrefixes = FilterMorphemes(_prefixes, gender, tone);
        var filteredSuffixes = FilterMorphemes(_suffixes, gender, tone);

        // 불용(ForbiddenNameHanjaSet)·뜻 없는 글자는 생성 풀에서 뺀다 — /name·/evaluate 와 같은 술어(HanjaSelector.IsUsableNameHanja, 2026-10-27) — 결과에 {Character}({Meaning}) 로 그대로 보인다
        var hanjaList = HanjaData.HanjaDictionary.Values
            .Where(h => !string.IsNullOrEmpty(h.Reading) && h.Reading.Length == 1 && HanjaSelector.IsUsableNameHanja(h))
            .ToList();
        hanjaList = FilterHanjaByGenderTone(hanjaList, gender, tone);

        // 결정론적 정렬: Core_v1/S등급/대법원 가점 순, 동점은 Character Ordinal
        var meaningfulHanja = SortByQuality(
            hanjaList.Where(h => !string.IsNullOrEmpty(h.Meaning)).ToList())
            .Take(60)
            .ToList();

        // 패턴 1: 순우리말 prefix(2) + 한자 suffix(1)
        foreach (var prefix in filteredPrefixes)
        {
            foreach (var hanja in meaningfulHanja)
            {
                var name = prefix.Text + hanja.Reading;
                if (name.Length != 3) continue;
                if (seen.Contains(name)) continue;
                seen.Add(name);

                var fullName = lastName + name;
                var pronScore = EvaluateFourSyllablePronunciation(lastName, name);
                if (pronScore < 30) continue;

                var adjustedScore = Math.Max(pronScore - MixedFallbackPenalty, 28.0);

                results.Add(new ThreeSyllableCandidate
                {
                    Name = name,
                    FullName = fullName,
                    Meaning = $"{prefix.Meaning} + {hanja.Meaning ?? hanja.Reading}",
                    NameType = "mixed",
                    Components = new List<string> { prefix.Text, $"{hanja.Character}({hanja.Reading})" },
                    PronunciationScore = adjustedScore,
                    GenderTag = prefix.Gender,
                    ToneTag = prefix.Tone
                });
            }
        }

        // 패턴 2: 한자 2글자 prefix + 순우리말 suffix(1) — 결정론적 상위 조합
        // 상위 품질 한자만 쓰도록 Take(20) × Take(20)으로 제한 (최대 400 조합 × suffix)
        var topHanjaForPrefix = meaningfulHanja.Take(20).ToList();
        foreach (var h1 in topHanjaForPrefix)
        {
            foreach (var h2 in topHanjaForPrefix)
            {
                if (h1 == h2) continue;

                var hanjaPrefix = h1.Reading + h2.Reading;
                if (hanjaPrefix.Length != 2) continue;

                foreach (var suffix in filteredSuffixes)
                {
                    var name = hanjaPrefix + suffix.Text;
                    if (name.Length != 3) continue;
                    if (seen.Contains(name)) continue;
                    seen.Add(name);

                    var fullName = lastName + name;
                    var pronScore = EvaluateFourSyllablePronunciation(lastName, name);
                    if (pronScore < 30) continue;

                    var adjustedScore = Math.Max(pronScore - MixedFallbackPenalty, 28.0);

                    results.Add(new ThreeSyllableCandidate
                    {
                        Name = name,
                        FullName = fullName,
                        Meaning = $"{h1.Meaning ?? h1.Reading} + {h2.Meaning ?? h2.Reading} + {suffix.Meaning}",
                        NameType = "mixed",
                        Components = new List<string>
                        {
                            $"{h1.Character}({h1.Reading})",
                            $"{h2.Character}({h2.Reading})",
                            suffix.Text
                        },
                        PronunciationScore = adjustedScore,
                        GenderTag = suffix.Gender,
                        ToneTag = suffix.Tone
                    });

                    if (results.Count >= 300) return results;
                }
            }
        }

        return results;
    }

    /// <summary>
    /// 4음절(성+이름3) 발음 조화 평가
    /// 보편 작명 원리(NamingPrinciples) + 3글자 특화(받침 개수, 파열음 연속) 결합.
    /// </summary>
    private double EvaluateFourSyllablePronunciation(string lastName, string name)
    {
        if (string.IsNullOrEmpty(lastName) || name.Length < 3) return 60.0;

        var fullName = lastName + name;
        double score = 0;

        // 보편 원리 — 성씨 연음 (0~25)
        score += NamingPrinciples.EvalSurnameFlow(lastName, name) * 25;

        // 보편 원리 — 이름 첫-둘째 글자 페어 (0~12)
        var r1 = name[0].ToString();
        var r2 = name[1].ToString();
        var r3 = name[2].ToString();
        score += NamingPrinciples.EvalRhythm(r1, r2) * 12;

        // 보편 원리 — 초성 다양성: 3 페어 평균 (0~12)
        double initDiv = (
            NamingPrinciples.EvalInitialDiversity(r1, r2)
            + NamingPrinciples.EvalInitialDiversity(r2, r3)
            + NamingPrinciples.EvalInitialDiversity(r1, r3)
        ) / 3.0;
        score += initDiv * 12;

        // 보편 원리 — 음령오행 상생: 첫-둘째 글자 (0~8)
        score += NamingPrinciples.EvalOhaengSynergy(r1, r2) * 8;

        // 3글자 특화 — 받침 개수 (4음절 중 받침 2개 이하가 이상적, 최대 +8)
        var finalCount = KoreanUtils.CountFinalConsonants(fullName);
        if (finalCount <= 1) score += 8;
        else if (finalCount == 2) score += 4;
        else if (finalCount >= 3) score -= (finalCount - 2) * 5;

        // 3글자 특화 — 강한 파열음 연속 패널티
        if (KoreanUtils.HasConsecutiveStrongPlosives(fullName)) score -= 10;

        // 동일 자음 반복 패널티
        if (KoreanUtils.HasSameConsonantRepetition(fullName)) score -= 8;

        score += 15; // 기본 보정 (이전 25 → 15로 축소)

        return Math.Max(0, Math.Min(100, score));
    }

    /// <summary>
    /// 성별/톤 기준으로 모프 조각 필터링
    /// </summary>
    private List<MorphemeEntry> FilterMorphemes(
        List<MorphemeEntry> morphemes, string gender, string tone)
    {
        return morphemes.Where(m =>
        {
            // 성별 필터
            if (gender == "male" && m.Gender == "female") return false;
            if (gender == "female" && m.Gender == "male") return false;

            // 톤 필터
            if (tone == "soft" && m.Tone == "strong") return false;
            if (tone == "strong" && m.Tone == "soft") return false;

            return true;
        }).ToList();
    }

    /// <summary>
    /// 한자 성별/톤 필터링
    /// </summary>
    private List<HanjaData.HanjaInfo> FilterHanjaByGenderTone(
        List<HanjaData.HanjaInfo> hanjaList, string gender, string tone)
    {
        return hanjaList.Where(h =>
        {
            if (gender == "male" && h.GenderPref == HanjaData.GenderPreference.Female) return false;
            if (gender == "female" && h.GenderPref == HanjaData.GenderPreference.Male) return false;
            if (tone == "soft" && h.TonePref == HanjaData.TonePreference.Strong) return false;
            if (tone == "strong" && h.TonePref == HanjaData.TonePreference.Soft) return false;
            return true;
        }).ToList();
    }

    /// <summary>
    /// 한자 3글자 의미 조합
    /// </summary>
    private string BuildHanjaMeaning(
        HanjaData.HanjaInfo h1,
        HanjaData.HanjaInfo h2,
        HanjaData.HanjaInfo h3)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(h1.Meaning)) parts.Add($"{h1.Character}({h1.Meaning})");
        else parts.Add($"{h1.Character}({h1.Reading})");

        if (!string.IsNullOrEmpty(h2.Meaning)) parts.Add($"{h2.Character}({h2.Meaning})");
        else parts.Add($"{h2.Character}({h2.Reading})");

        if (!string.IsNullOrEmpty(h3.Meaning)) parts.Add($"{h3.Character}({h3.Meaning})");
        else parts.Add($"{h3.Character}({h3.Reading})");

        return string.Join(" + ", parts);
    }

    /// <summary>
    /// prefix와 suffix의 성별 태그를 합산하여 최종 성별 결정
    /// 둘 다 neutral이면 neutral, 하나라도 specific이면 그 값 사용
    /// </summary>
    private static string ResolveCombinedGender(string g1, string g2)
    {
        if (g1 != "neutral") return g1;
        return g2;
    }

    /// <summary>
    /// prefix와 suffix의 톤 태그를 합산하여 최종 톤 결정
    /// </summary>
    private static string ResolveCombinedTone(string t1, string t2)
    {
        if (t1 != "neutral") return t1;
        return t2;
    }

    /// <summary>
    /// 한자 3글자의 GenderPref를 종합하여 gender 태그 결정
    /// </summary>
    private static string ResolveHanjaGender(
        HanjaData.HanjaInfo h1, HanjaData.HanjaInfo h2, HanjaData.HanjaInfo h3)
    {
        int maleCount = 0, femaleCount = 0;
        foreach (var h in new[] { h1, h2, h3 })
        {
            if (h.GenderPref == HanjaData.GenderPreference.Male) maleCount++;
            else if (h.GenderPref == HanjaData.GenderPreference.Female) femaleCount++;
        }
        if (maleCount > femaleCount) return "male";
        if (femaleCount > maleCount) return "female";
        return "neutral";
    }

    /// <summary>
    /// 한자 3글자의 TonePref를 종합하여 tone 태그 결정
    /// </summary>
    private static string ResolveHanjaTone(
        HanjaData.HanjaInfo h1, HanjaData.HanjaInfo h2, HanjaData.HanjaInfo h3)
    {
        int softCount = 0, strongCount = 0;
        foreach (var h in new[] { h1, h2, h3 })
        {
            if (h.TonePref == HanjaData.TonePreference.Soft) softCount++;
            else if (h.TonePref == HanjaData.TonePreference.Strong) strongCount++;
        }
        if (softCount > strongCount) return "soft";
        if (strongCount > softCount) return "strong";
        return "neutral";
    }

    /// <summary>
    /// gender/tone 정확 매칭 시 보너스 점수 부여 (neutral 제외)
    /// </summary>
    private static double CalculateGenderToneBonus(
        string entryGender, string entryTone,
        string requestedGender, string requestedTone)
    {
        double bonus = 0;

        // gender 정확 매칭 보너스
        if (requestedGender != "none" && entryGender == requestedGender)
            bonus += 7;

        // tone 정확 매칭 보너스
        if (requestedTone != "neutral" && entryTone == requestedTone)
            bonus += 5;

        return bonus;
    }

    /// <summary>음운 하드필터에 넘길 문자열 — 성 마지막 음절 + 이름(성 글자 사이의 경계는 성 탓이라 보지 않는다). 성이 없으면 이름.</summary>
    private static string SurnameBoundaryAndName(string? lastName, ThreeSyllableCandidate c)
        => string.IsNullOrEmpty(lastName) ? c.Name : lastName[^1] + c.Name;

    /// <summary>
    /// 금칙어 포함 체크
    /// </summary>
    private bool ContainsForbiddenWord(string name)
    {
        foreach (var word in _forbiddenWords)
        {
            if (name.Contains(word)) return true;
        }
        return false;
    }

    /// <summary>
    /// 생활어 충돌 체크
    /// </summary>
    private bool ContainsCollisionWord(string name)
    {
        foreach (var word in _collisionWords)
        {
            if (name.Contains(word) || word.Contains(name)) return true;
        }
        return false;
    }

    /// <summary>
    /// 성+이름이 명백한 부정 의미 단어를 형성하는지 체크.
    /// MorphemeAnalyzer.DetectNegativePatterns의 "성명조합_부정연상:" 결과만 필터링 대상.
    /// 나머지(동사/형용사_형태, 부정적_형태소_조합)는 AestheticEngine 감점으로 위임.
    /// 2026-04-21 옵션 C Phase 3.
    /// </summary>
    private static bool HasSurnameNameNegativeAssociation(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return false;

        var patterns = MorphemeAnalyzer.DetectNegativePatterns(fullName);
        foreach (var p in patterns)
        {
            if (p.StartsWith("성명조합_부정연상:", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 순우리말 모프 조각 데이터 클래스
    /// </summary>
    private class MorphemeEntry
    {
        public string Text { get; }
        public string Meaning { get; }
        public string Gender { get; } // male, female, neutral
        public string Tone { get; }   // soft, strong, neutral

        public MorphemeEntry(string text, string meaning, string gender, string tone)
        {
            Text = text;
            Meaning = meaning;
            Gender = gender;
            Tone = tone;
        }
    }

    // CuratedThreeSyllableName 내부 클래스는 삭제됨.
    // 이제 Data.CuratedThreeSyllableEntry (three-syllable-curated.json 로더)를 사용.
}
