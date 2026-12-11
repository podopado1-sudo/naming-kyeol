using System.Text.Json;

namespace NameForm.Application.Engines.Data;

/// <summary>
/// 영어-한국어 이름 매핑 데이터
/// english_korean_names.json에서 로딩
/// </summary>
public static class EnglishKoreanNameMap
{
    // volatile — 락 밖 첫 읽기에서 다 읽은 목록만 보이게 한다(ThreeSyllableCuratedLoader·PhonologyVowelLoader 와 같은 방식).
    // 옛 코드는 빈 목록을 이 필드에 먼저 넣고 파일을 읽어, 시작 직후 함께 들어온 이중 이름 요청이 빈 지도(0개)를 받았다(2026-12-11).
    private static volatile List<DualNameMapping>? _mappings;
    private static readonly object _lock = new();

    public class DualNameMapping
    {
        public string English { get; set; } = string.Empty;
        public List<string> Korean { get; set; } = new();
        public string Gender { get; set; } = "none";
    }

    private class JsonEntry
    {
        public string english { get; set; } = string.Empty;
        public List<string> korean { get; set; } = new();
        public string gender { get; set; } = "none";
    }

    /// <summary>
    /// 전체 매핑 목록 로드
    /// </summary>
    public static List<DualNameMapping> GetMappings()
    {
        var local = _mappings;
        if (local != null) return local;

        lock (_lock)
        {
            // 다 읽은 목록만 단 한 번 넣는다 — 읽는 중인 상태가 밖으로 나가지 않는다
            return _mappings ??= LoadMappings();
        }
    }

    private static List<DualNameMapping> LoadMappings()
    {
        var paths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "data", "english_korean_names.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "english_korean_names.json"),
            @"D:\MyDev\NameForm\data\english_korean_names.json"
        };

        foreach (var path in paths)
        {
            if (!File.Exists(path)) continue;
            try
            {
                var json = File.ReadAllText(path);
                var entries = JsonSerializer.Deserialize<List<JsonEntry>>(json);
                if (entries != null)
                {
                    return entries.Select(e => new DualNameMapping
                    {
                        English = e.english,
                        Korean = e.korean,
                        Gender = e.gender
                    }).ToList();
                }
            }
            catch
            {
                // 파일 로드 실패 시 빈 목록
            }
            break;
        }

        return new List<DualNameMapping>();
    }

    /// <summary>
    /// 테스트용 캐시 무효화 — 다음 접근 때 다시 읽는다(동시 첫 읽기 회귀 테스트가 쓴다).
    /// </summary>
    public static void ResetCache()
    {
        lock (_lock)
        {
            _mappings = null;
        }
    }

    /// <summary>
    /// 영어 이름으로 검색 (대소문자 무시)
    /// </summary>
    public static List<DualNameMapping> FindByEnglishName(string englishName)
    {
        return GetMappings()
            .Where(m => m.English.Equals(englishName, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// 한국어 음역으로 검색
    /// </summary>
    public static List<DualNameMapping> FindByKoreanPhonetic(string koreanPhonetic)
    {
        return GetMappings()
            .Where(m => m.Korean.Any(k => k.Contains(koreanPhonetic)))
            .ToList();
    }

    /// <summary>
    /// 성별 필터링된 매핑 반환
    /// </summary>
    public static List<DualNameMapping> GetByGender(string gender)
    {
        if (gender == "none")
            return GetMappings();

        return GetMappings()
            .Where(m => m.Gender == gender || m.Gender == "none")
            .ToList();
    }
}
