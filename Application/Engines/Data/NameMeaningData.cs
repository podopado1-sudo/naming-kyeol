using System.Text.Json;

namespace NameForm.Application.Engines.Data;

/// <summary>
/// 이름 뜻 한 줄의 재료(2026-12-16 — 평가·추천 결과의 '이름 뜻').
/// <list type="bullet">
/// <item>data/hanja-name-phrases.json — 글자마다 말 조각 { "瑞": { "상서 서": { "a": "상서롭고", "b": "상서로운", "d": "복되고 좋은 일이 있을 조짐" } } }.
/// 열쇠의 둘째 칸은 그 이름에서 읽히는 훈 한 조각(<see cref="HanjaData.GlossForReading"/>)이다 — 대표 훈을 바꾸면(data/hanja-gloss-overrides.json) 열쇠가 맞지 않아
/// 옛 훈으로 쓴 문장이 저절로 빠진다(낡은 뜻을 보이지 않는다). 새 훈의 조각을 써 넣어야 다시 나온다.
/// a = 앞 글자일 때(…고), b = 뒤 글자일 때('이름'을 꾸미는 꼴), n = 사물 이름(선택 — 두 글자가 같은 사물일 때 '옥에 옥을 더한'), d = 글자 풀이 한 줄.
/// 훈에 뜻이 없는 글자(사람 이름·여자의 자·어조사·성씨 — 哉 '어조사 재')는 d 만 있다 — 뜻을 지어내지 않고 글자 풀이만 보인다.</item>
/// <item>data/name-pair-phrases.json — 이름마다 조합 뜻 { "서윤": { "瑞潤": "상서롭고 윤택한" } }. scripts/build_name_pair_phrases.py 가 /name 데이터(name-seo.json 의
/// combos·comboMeans)에서 뽑은 것이라 이름 사전 페이지와 같은 문장이다(꾸미는 꼴이 아니거나 부풀린 문장은 빼고 글자 조각으로 잇는다).</item>
/// </list>
/// 파일이 없거나 깨지면 빈 상태 — 화면은 뜻 줄을 숨긴다(지어낸 폴백 없음). 최초 조회 때 한 번 읽는다(Lazy — 스레드 안전).
/// </summary>
public static class NameMeaningData
{
    /// <summary>글자 하나의 말 조각</summary>
    /// <param name="Link">앞 글자일 때 — '상서롭고'. 뜻이 없는 글자면 null(<paramref name="Adnominal"/> 과 함께)</param>
    /// <param name="Adnominal">뒤 글자일 때 — '상서로운'(뒤에 '이름'이 온다)</param>
    /// <param name="Noun">사물·자연물 이름(강물·옥) — 없으면 null</param>
    /// <param name="Note">글자 풀이 한 줄</param>
    public sealed record CharPhrase(string? Link, string? Adnominal, string? Noun, string Note);

    private static readonly Lazy<IReadOnlyDictionary<(string Character, string Gloss), CharPhrase>> Chars = new(LoadChars);
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Pairs = new(LoadPairs);

    /// <summary>그 글자가 이 훈으로 읽힐 때의 말 조각 — 없으면 null</summary>
    public static CharPhrase? ForChar(string character, string gloss)
        => Chars.Value.GetValueOrDefault((character, gloss));

    /// <summary>이름 사전 페이지에 실린 그 이름·한자 조합의 뜻 — 없으면 null</summary>
    public static string? ForPair(string name, string hanja)
        => Pairs.Value.TryGetValue(name, out var byHanja) ? byHanja.GetValueOrDefault(hanja) : null;

    /// <summary>읽은 글자 조각 수·이름 수(테스트·진단용)</summary>
    public static (int Chars, int Names) Counts => (Chars.Value.Count, Pairs.Value.Count);

    /// <summary>읽은 글자 조각 전부(테스트용)</summary>
    public static IEnumerable<KeyValuePair<(string Character, string Gloss), CharPhrase>> AllChars => Chars.Value;

    private static IReadOnlyDictionary<(string, string), CharPhrase> LoadChars()
    {
        var result = new Dictionary<(string, string), CharPhrase>();
        using var doc = Open("hanja-name-phrases.json");
        if (doc == null) return result;
        foreach (var character in doc.RootElement.EnumerateObject())
            foreach (var gloss in character.Value.EnumerateObject())
            {
                var v = gloss.Value;
                var (a, b, d) = (Text(v, "a"), Text(v, "b"), Text(v, "d"));
                if (d == null || (a == null) != (b == null)) continue;
                result[(character.Name, gloss.Name)] = new CharPhrase(a, b, Text(v, "n"), d);
            }
        return result;
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> LoadPairs()
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        using var doc = Open("name-pair-phrases.json");
        if (doc == null) return result;
        foreach (var name in doc.RootElement.EnumerateObject())
            result[name.Name] = name.Value.EnumerateObject()
                .Where(p => !string.IsNullOrWhiteSpace(p.Value.GetString()))
                .ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.Ordinal);
        return result;
    }

    private static string? Text(JsonElement v, string key)
        => v.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.GetString()) ? p.GetString() : null;

    private static JsonDocument? Open(string fileName)
    {
        // 실행 폴더 → 현재 폴더 → 위로 올라가며 data/ (테스트 bin 포함 — CreativeMeaningData 와 같은 순서)
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "data", fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "data", fileName),
        };
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir != null; i++, dir = dir.Parent) candidates.Add(Path.Combine(dir.FullName, "data", fileName));
        var path = candidates.FirstOrDefault(File.Exists);
        if (path == null) return null;
        try
        {
            var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind == JsonValueKind.Object) return doc;
            doc.Dispose();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
