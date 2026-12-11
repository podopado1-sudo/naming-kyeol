using System.Text.Json;

namespace NameForm.Application.Engines.Data;

/// <summary>
/// 관용구/사자성어 키워드 데이터 로더
/// </summary>
public static class IdiomKeywordLoader
{
    // volatile — 락 밖 첫 읽기에서 다 읽은 목록만 보이게 한다(EnglishKoreanNameMap·ThreeSyllableCuratedLoader 와 같은 방식).
    // 옛 코드는 빈 목록을 이 필드에 먼저 넣고 파일을 읽어, 시작 직후 함께 들어온 부모 키워드 요청이 관용구 0건을 받았다(2026-12-11).
    private static volatile List<IdiomEntry>? _entries;
    private static readonly object _lock = new();

    public class IdiomEntry
    {
        public string Idiom { get; set; } = string.Empty;
        public List<string> Keywords { get; set; } = new();
        public List<string> Meanings { get; set; } = new();
    }

    private class JsonEntry
    {
        public string idiom { get; set; } = string.Empty;
        public List<string> keywords { get; set; } = new();
        public List<string> meanings { get; set; } = new();
    }

    public static List<IdiomEntry> GetEntries()
    {
        var local = _entries;
        if (local != null) return local;

        lock (_lock)
        {
            // 다 읽은 목록만 단 한 번 넣는다 — 읽는 중인 상태가 밖으로 나가지 않는다
            return _entries ??= LoadEntries();
        }
    }

    private static List<IdiomEntry> LoadEntries()
    {
        var paths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "data", "idiom_keywords.json"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "idiom_keywords.json"),
            @"D:\MyDev\NameForm\data\idiom_keywords.json"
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
                    return entries.Select(e => new IdiomEntry
                    {
                        Idiom = e.idiom,
                        Keywords = e.keywords,
                        Meanings = e.meanings
                    }).ToList();
                }
            }
            catch
            {
                // 파일 로드 실패 시 빈 목록
            }
            break;
        }

        return new List<IdiomEntry>();
    }

    /// <summary>
    /// 테스트용 — 캐시를 비워 첫 읽기를 다시 일으킨다
    /// </summary>
    public static void ResetCache()
    {
        lock (_lock) { _entries = null; }
    }

    /// <summary>
    /// 키워드로 관련 관용구 검색
    /// </summary>
    public static List<IdiomEntry> FindByKeyword(string keyword)
    {
        return GetEntries()
            .Where(e => e.Idiom.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                       e.Keywords.Any(k => keyword.Contains(k, StringComparison.OrdinalIgnoreCase)) ||
                       e.Meanings.Any(m => keyword.Contains(m, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }
}
