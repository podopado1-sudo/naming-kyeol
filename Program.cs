using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using NameForm.Api.Logging;
using NameForm.Api.Middleware;
using NameForm.Application.Engines;
using NameForm.Application.Services;
using NameForm.Domain.Models;
using NameForm.Infrastructure.Data;
using NameForm.Infrastructure.Repositories;

// Npgsql 6+ 부터 PostgreSQL timestamp with time zone에는 UTC DateTime만 허용.
// 기존 코드가 DateTime.Parse 등으로 Kind=Unspecified를 만들기 때문에 legacy 호환 모드 활성화.
// (코드 전체에서 DateTime.SpecifyKind(d, Utc)를 채워 넣는 대안보다 안전)
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

// 감사 CLI: 백엔드가 실제로 쓰는 글자별 자원오행을 덤프한다(2026-10-22 S4 — 계획 §2-6 보증 장치).
//   dotnet run -- dump-hanja-elements [outfile]       (기본 hanja-elements.json)
// 출력 {"count": N, "chars": {글자: {"e": 木火土金水|"", "g": R|V|X|U, "radical": 부수 번호, "c": 1(Core 데이터일 때만)}}}
// — 코드포인트 순. scripts/audit_hanja_elements.py 가 data/hanja_resource_element.json·hanja-seo.json 과 전수 대조한다.
if (args.Length >= 1 && args[0] == "dump-hanja-elements")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    var rows = NameForm.Application.Engines.Data.HanjaData.GetAllHanja()
        .OrderBy(h => char.ConvertToUtf32(h.Character, 0))
        .ToList();
    var chars = new Dictionary<string, Dictionary<string, object>>();
    foreach (var h in rows)
    {
        var rec = new Dictionary<string, object> { ["e"] = h.FiveElement, ["g"] = h.ResourceGrade, ["radical"] = h.RadicalNumber };
        if (h.IsCoreData) rec["c"] = 1;
        chars[h.Character] = rec;
    }
    var outPath = args.Length >= 2 ? args[1] : "hanja-elements.json";
    var json = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["count"] = chars.Count, ["chars"] = chars },
        new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    File.WriteAllText(outPath, json);
    var byGrade = rows.GroupBy(h => h.ResourceGrade).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}");
    Console.WriteLine($"[dump-hanja-elements] {chars.Count}자 → {outPath} ({string.Join(" · ", byGrade)} · Core {rows.Count(h => h.IsCoreData)})");
    return;
}

// /hanja 정적 데이터용 CLI: 엔진이 이름 글자로 쓰지 않는 불용 한자·뜻이 약해 양보하는 weak 한자를 덤프한다(2026-10-22 S7, ND-5).
//   dotnet run -- dump-hanja-quality [outfile]        (기본 hanja-quality.json — .gitignore, build_hanja_seo_data.py 입력)
// 출력 {"count": N, "nf": [불용 글자…], "wk": [weak 글자…]} — 코드포인트 순. 대상 = 엔진이 적재한 글자 전부(호환 한자 병합 뒤 통합 키 = /hanja 키).
// 판정은 생성 경로와 같은 함수(HanjaData.IsForbiddenNameHanja·IsWeakGivenNameHanja — 호환 코드포인트 NFKC 폴백 포함).
// wk 는 불용이 아닌 글자만 싣는다(불용이면 weak 여부는 의미가 없다). 글자 단위 판정이라 독음마다 다른 훈은 보지 않는다.
if (args.Length >= 1 && args[0] == "dump-hanja-quality")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    var chars = NameForm.Application.Engines.Data.HanjaData.GetAllHanja()
        .Select(h => h.Character)
        .OrderBy(c => char.ConvertToUtf32(c, 0))
        .ToList();
    var nf = chars.Where(NameForm.Application.Engines.Data.HanjaData.IsForbiddenNameHanja).ToList();
    var wk = chars.Where(c => !NameForm.Application.Engines.Data.HanjaData.IsForbiddenNameHanja(c)
                              && NameForm.Application.Engines.Data.HanjaData.IsWeakGivenNameHanja(c)).ToList();
    var outPath = args.Length >= 2 ? args[1] : "hanja-quality.json";
    var json = System.Text.Json.JsonSerializer.Serialize(
        new Dictionary<string, object> { ["count"] = chars.Count, ["nf"] = nf, ["wk"] = wk },
        new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-hanja-quality] {chars.Count}자 중 불용 {nf.Count} · weak {wk.Count} → {outPath}");
    return;
}

// /name 정적 데이터용 CLI: 이름별 순우리말(pk)·외래(fx) 플래그를 덤프한다(2026-10-22 S7, ND-3).
//   dotnet run -- dump-name-flags [names-json] [outfile]   (기본 frontend/src/data/name-seo.json → name-flags.json — .gitignore)
// 출력 {"meta": {...}, "names": {이름: {"pk": 1} | {"fx": 1, "kind": 갈래, "en": 영어 원형(있으면)}}} — 플래그가 있는 이름만, 가나다(Ordinal) 순.
//   pk = 한글 이름으로 쓰는 순우리말 이름(조합 유무와 무관 — '한자로 쓴다면(참고)' 표시용) =
//        PureKoreanNameEngine 내장 사전 이름 − data/pure-korean-name-overrides.json exclude(한자어 낱말·한자 이름으로 흔한 이름)
//        + include(사전에 없는 고유어 합성 이름 — 한별·은별). 판정은 PureKoreanNameEngine.IsPureKoreanSeoName(테스트와 같은 함수)
//   fx = 한자 조합이 없고(dump-name-combos 와 같은 SelectCombos 결과 0 또는 2음절·비반복이 아님) pk 가 아니며
//        data/foreign-given-names.json(사람 검토 목록 — 외국 인명을 옮겨 적은 이름·외래 요소로 지은 이름)에 있는 이름.
//        en 은 EnglishKoreanNameMap(영한 이중 이름 엔진 자료)의 교차 확인 — 목록에 없는데 지도에 있는 조합 없는 이름은 경고로 알린다.
// 다음 단계: python scripts/build_name_seo_data.py 가 이 파일의 pk·fx 만 name-seo.json 레코드에 싣는다.
if (args.Length >= 1 && args[0] == "dump-name-flags")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    NameForm.Application.Engines.Data.NameGenderData.LoadExternalData();

    var namesPath = args.Length >= 2 ? args[1] : Path.Combine("frontend", "src", "data", "name-seo.json");
    var foreignPath = Path.Combine("data", "foreign-given-names.json");
    if (!File.Exists(namesPath) || !File.Exists(foreignPath))
    {
        Console.Error.WriteLine($"[dump-name-flags] 입력 파일 없음: {(File.Exists(namesPath) ? foreignPath : namesPath)}");
        Environment.ExitCode = 1;
        return;
    }

    var foreign = new Dictionary<string, string>(StringComparer.Ordinal);
    using (var fdoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(foreignPath)))
        foreach (var p in fdoc.RootElement.GetProperty("names").EnumerateObject())
            foreign[p.Name] = p.Value.GetString() ?? "";

    // 순우리말(pk) 가감 목록 — 없으면 실패(사전 그대로 돌아가 한자 이름 예린·하린에 pk 가 붙지 않게)
    var pkOverridesPath = Path.Combine("data", "pure-korean-name-overrides.json");
    if (!File.Exists(pkOverridesPath))
    {
        Console.Error.WriteLine($"[dump-name-flags] 입력 파일 없음: {pkOverridesPath}");
        Environment.ExitCode = 1;
        return;
    }
    var (pkInclude, pkExclude) = NameForm.Application.Engines.PureKoreanNameEngine.LoadSeoOverrides(File.ReadAllText(pkOverridesPath));

    // 한글 표기 → 영어 원형(첫 매핑). 같은 표기가 두 영어 이름에 걸리면 먼저 실린 쪽.
    var english = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var mapping in NameForm.Application.Engines.Data.EnglishKoreanNameMap.GetMappings())
        foreach (var k in mapping.Korean)
            english.TryAdd(k, mapping.English);

    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(namesPath));
    var flags = new SortedDictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
    var warnings = new List<string>();
    int pkCount = 0, fxCount = 0;
    foreach (var prop in doc.RootElement.GetProperty("names").EnumerateObject())
    {
        var name = prop.Name;
        bool pk = NameForm.Application.Engines.PureKoreanNameEngine.IsPureKoreanSeoName(name, pkInclude, pkExclude);

        // 조합 유무 — dump-name-combos 와 같은 함수(NameSeoHanja.Combos — 2음절·비반복 조건·성별 분기 60/40)
        int m = prop.Value.TryGetProperty("m", out var mv) ? mv.GetInt32() : 0;
        int f = prop.Value.TryGetProperty("f", out var fv) ? fv.GetInt32() : 0;
        bool hasCombos = NameForm.Application.Engines.Utils.NameSeoHanja.Combos(
            name, NameForm.Application.Engines.Utils.NameSeoHanja.Gender(m, f)).Count > 0;

        bool listed = foreign.TryGetValue(name, out var kind);
        english.TryGetValue(name, out var en);
        if (listed && pk) warnings.Add($"{name}: 외래 목록과 순우리말 사전에 함께 있음 → pk 만");
        if (listed && hasCombos) warnings.Add($"{name}: 외래 목록에 있지만 한자 조합이 있음 → fx 아님");
        if (!listed && !pk && !hasCombos && en != null) warnings.Add($"{name}: 조합 없고 영한 이름 지도({en})에 있지만 외래 목록에 없음 → 검토");

        if (pk)
        {
            flags[name] = new Dictionary<string, object> { ["pk"] = 1 };
            pkCount++;
        }
        else if (listed && !hasCombos)
        {
            var rec = new Dictionary<string, object> { ["fx"] = 1, ["kind"] = kind! };
            if (en != null) rec["en"] = en;
            flags[name] = rec;
            fxCount++;
        }
    }
    var notInNames = foreign.Keys.Where(n => !doc.RootElement.GetProperty("names").TryGetProperty(n, out _)).OrderBy(n => n, StringComparer.Ordinal).ToList();
    if (notInNames.Count > 0) warnings.Add($"외래 목록에만 있고 수록 이름에 없음: {string.Join(" ", notInNames)}");
    foreach (var n in pkExclude.Where(n => !NameForm.Application.Engines.PureKoreanNameEngine.IsDictionaryName(n)).OrderBy(n => n, StringComparer.Ordinal))
        warnings.Add($"{n}: pk exclude 인데 순우리말 사전에 없음 → 목록 정리");
    foreach (var n in pkInclude.Where(n => NameForm.Application.Engines.PureKoreanNameEngine.IsDictionaryName(n) || foreign.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal))
        warnings.Add($"{n}: pk include 인데 이미 사전에 있거나 외래 목록에 있음 → 목록 정리");

    var outPath = args.Length >= 3 ? args[2] : "name-flags.json";
    var json = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["meta"] = new Dictionary<string, object> { ["pk"] = pkCount, ["fx"] = fxCount, ["foreignListed"] = foreign.Count, ["pkInclude"] = pkInclude.Count, ["pkExclude"] = pkExclude.Count },
        ["names"] = flags,
    }, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });
    File.WriteAllText(outPath, json);
    foreach (var w in warnings) Console.Error.WriteLine($"[dump-name-flags] 경고: {w}");
    Console.WriteLine($"[dump-name-flags] pk {pkCount} · fx {fxCount} (외래 목록 {foreign.Count}) → {outPath}");
    return;
}

// 1회성 CLI: 창의 실명 풀의 기계적 글로스를 덤프(LLM 폴리시 파이프라인 1단계).
//   dotnet run -- dump-creative-glosses [outfile]
// 엔진의 BuildMechanicalMeaning을 그대로 재사용해 HanjaData·CommonNameHanja·불용한자
// 필터와 100% 일치하는 입력을 만든다. 웹 호스트는 띄우지 않고 종료한다.
if (args.Length >= 1 && args[0] == "dump-creative-glosses")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    NameForm.Application.Engines.Data.NameGenderData.LoadExternalData();

    var dump = new Dictionary<string, string>();
    foreach (var (name, _, _) in NameForm.Application.Engines.Data.NameGenderData.DistinctiveNames())
    {
        if (name.Length != 2 || name[0] == name[1]) continue; // 실명 풀 생성과 동일 조건
        var gloss = NameForm.Application.Engines.CreativeNamingEngine.BuildMechanicalMeaning(name);
        if (!string.IsNullOrEmpty(gloss)) dump[name] = gloss;
    }

    var outPath = args.Length >= 2 ? args[1] : "creative-glosses.json";
    var json = System.Text.Json.JsonSerializer.Serialize(dump, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping // 한글 그대로
    });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-creative-glosses] {dump.Count}개 글로스 → {outPath}");
    return;
}

// 1회성 CLI: /name SEO 페이지용 인기 이름의 기계적 글로스를 덤프(뜻 윤문 파이프라인 1단계).
//   dotnet run -- dump-name-glosses [names-json] [outfile]
// names-json(기본 frontend/src/data/name-seo.json)의 이름 전체를 dump-creative-glosses와
// 동일한 BuildMechanicalMeaning으로 처리한다. 이미 뜻이 있는 이름은 배치 단계의 --resume이
// 거르므로 여기선 전부 덤프해도 무방하다.
if (args.Length >= 1 && args[0] == "dump-name-glosses")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    NameForm.Application.Engines.Data.NameGenderData.LoadExternalData();

    var namesPath = args.Length >= 2 ? args[1] : Path.Combine("frontend", "src", "data", "name-seo.json");
    if (!File.Exists(namesPath))
    {
        Console.Error.WriteLine($"[dump-name-glosses] 입력 파일 없음: {namesPath}");
        return;
    }

    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(namesPath));
    var names = doc.RootElement.GetProperty("names").EnumerateObject().Select(p => p.Name);

    var dump = new Dictionary<string, string>();
    int skipped = 0;
    foreach (var name in names)
    {
        if (name.Length != 2 || name[0] == name[1]) { skipped++; continue; } // 2음절·중첩 아님만
        var gloss = NameForm.Application.Engines.CreativeNamingEngine.BuildMechanicalMeaning(name);
        if (!string.IsNullOrEmpty(gloss)) dump[name] = gloss; else skipped++;
    }

    var outPath = args.Length >= 3 ? args[2] : "name-glosses.json";
    var json = System.Text.Json.JsonSerializer.Serialize(dump, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-name-glosses] {dump.Count}개 글로스 → {outPath} (제외 {skipped})");
    return;
}

// 1회성 CLI: 사람 서사형 코이닝(story) 배치 입력을 덤프(서사 파이프라인 1단계).
//   dotnet run -- dump-story-inputs [outfile]
// 풀 = 창의 뜻 보유 이름(data/creative-name-meanings.json) ∪ /name 수록 2음절·비반복 이름.
// 각 이름에 {gloss: 기계적 글로스, mean: 기존 윤문 뜻}을 묶어 LLM 입력 컨텍스트로 제공한다.
// 다음 단계: python scripts/build_name_stories.py --input story-inputs.json
if (args.Length >= 1 && args[0] == "dump-story-inputs")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();

    var meaningsPath = Path.Combine("data", "creative-name-meanings.json");
    var seoPath = Path.Combine("frontend", "src", "data", "name-seo.json");

    var means = new Dictionary<string, string>();
    if (File.Exists(meaningsPath))
    {
        using var mdoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(meaningsPath));
        foreach (var p in mdoc.RootElement.EnumerateObject())
            if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                means[p.Name] = p.Value.GetString() ?? "";
    }
    else Console.Error.WriteLine($"[dump-story-inputs] 경고: {meaningsPath} 없음 — mean 없이 진행");

    var pool = new SortedSet<string>(means.Keys, StringComparer.Ordinal);
    if (File.Exists(seoPath))
    {
        using var sdoc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(seoPath));
        foreach (var p in sdoc.RootElement.GetProperty("names").EnumerateObject())
            pool.Add(p.Name);
    }
    else Console.Error.WriteLine($"[dump-story-inputs] 경고: {seoPath} 없음 — 창의 풀만 덤프");

    var dump = new Dictionary<string, Dictionary<string, string>>();
    int skipped = 0;
    foreach (var name in pool)
    {
        if (name.Length != 2 || name[0] == name[1]) { skipped++; continue; }
        var gloss = NameForm.Application.Engines.CreativeNamingEngine.BuildMechanicalMeaning(name);
        if (string.IsNullOrEmpty(gloss)) { skipped++; continue; } // 순우리말/외래명 — 한자 재료 없음
        dump[name] = new Dictionary<string, string>
        {
            ["gloss"] = gloss,
            ["mean"] = means.GetValueOrDefault(name, "")
        };
    }

    var outPath = args.Length >= 2 ? args[1] : "story-inputs.json";
    var json = System.Text.Json.JsonSerializer.Serialize(dump, new System.Text.Json.JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping // 한글 그대로
    });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-story-inputs] {dump.Count}개 입력 → {outPath} (제외 {skipped})");
    return;
}

// 1회성 CLI: /name 페이지용 이름별 한자 '조합' 상위 K개를 덤프(작명사이트급 조합 카드 1단계).
//   dotnet run -- dump-name-combos [names-json] [outfile]
// HanjaSelector.SelectCombos(엔진의 빈출·오행조화·성별 로직)로 표시용 조합을 고른다.
// 출력 {이름:[["智","宇"],["志","宇"],...]} — 한자별 훈음/획수/오행/등급은 프론트가
// hanja-seo.json에서 조인하므로 여기선 글자만 덤프한다(데이터 중복 회피).
if (args.Length >= 1 && args[0] == "dump-name-combos")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    NameForm.Application.Engines.Data.NameGenderData.LoadExternalData();

    var namesPath = args.Length >= 2 ? args[1] : Path.Combine("frontend", "src", "data", "name-seo.json");
    if (!File.Exists(namesPath))
    {
        Console.Error.WriteLine($"[dump-name-combos] 입력 파일 없음: {namesPath}");
        return;
    }

    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(namesPath));
    var dump = new Dictionary<string, List<string[]>>();
    int skipped = 0;
    foreach (var prop in doc.RootElement.GetProperty("names").EnumerateObject())
    {
        var name = prop.Name;

        // 성별: 60/40 분기(NameSeoHanja.Gender — 프론트 genderSplit 과는 반올림이 달라 경계 이름 10명이 갈린다, 그 주석 참조). 애매하면 none으로 과제약 회피.
        // 조합은 NameSeoHanja.Combos 하나 — dump-name-scores 의 성별 판정(1순위 조합)·dump-name-flags 와 같은 함수(2026-10-26 결정 ③).
        // 2음절·비반복이 아닌 이름은 빈 목록이라 그대로 제외된다.
        int m = prop.Value.TryGetProperty("m", out var mv) ? mv.GetInt32() : 0;
        int f = prop.Value.TryGetProperty("f", out var fv) ? fv.GetInt32() : 0;
        string gender = NameForm.Application.Engines.Utils.NameSeoHanja.Gender(m, f);

        var combos = NameForm.Application.Engines.Utils.NameSeoHanja.Combos(name, gender);
        if (combos.Count == 0) { skipped++; continue; }
        dump[name] = combos.Select(c => new[] { c.First, c.Second }).ToList();
    }

    var outPath = args.Length >= 3 ? args[2] : "name-combos.json";
    var json = System.Text.Json.JsonSerializer.Serialize(dump, new System.Text.Json.JsonSerializerOptions
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-name-combos] {dump.Count}개 이름 조합 → {outPath} (제외 {skipped})");
    return;
}

// 한자 조합의 자연어 뜻 윤문(phase 3)용 — combos의 고유 한자쌍마다 기계 글로스를 덤프한다.
// scripts/build_combo_meanings.py 가 이 파일을 Claude로 윤문해 data/combo-meanings.json 생성.
// 단위는 '한자쌍'(智宇) — 이름 무관·거의 유일이라 한 번 만들면 영구 재사용(런타임 LLM 0).
//   dotnet run -- dump-combo-glosses [names-json] [outfile]
if (args.Length >= 1 && args[0] == "dump-combo-glosses")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();

    var namesPath = args.Length >= 2 ? args[1] : Path.Combine("frontend", "src", "data", "name-seo.json");
    if (!File.Exists(namesPath))
    {
        Console.Error.WriteLine($"[dump-combo-glosses] 입력 파일 없음: {namesPath}");
        return;
    }

    // 이름 음절의 독음으로 읽히는 훈음 하나 — 공용 헬퍼 HanjaData.GlossForReading(프론트 glossForReading 과 같은 규칙,
    // /evaluate 의미 메모와 공용 — 2026-10-26 B7 에 이 자리의 지역 함수를 옮겼다).
    // 다중 독음 글자는 첫 훈이 다른 소리일 수 있어(乻 "땅 이름 얼, …, 음차 늘"의 '늘' 자리) 첫 훈만
    // 쓰면 윤문이 엉뚱한 뜻("대지 위에…")을 짓는다. "연꽃 련(연)"의 괄호 두음도 인정, 없으면 첫 훈음.
    static string GlossFor(string m, string reading) => NameForm.Application.Engines.Data.HanjaData.GlossForReading(m, reading);

    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(namesPath));
    var glosses = new Dictionary<string, string>();
    int skipped = 0;
    foreach (var prop in doc.RootElement.GetProperty("names").EnumerateObject())
    {
        if (!prop.Value.TryGetProperty("combos", out var combosEl) || prop.Name.Length != 2) continue;
        foreach (var combo in combosEl.EnumerateArray())
        {
            if (combo.GetArrayLength() != 2) continue;
            var c1 = combo[0].GetString() ?? "";
            var c2 = combo[1].GetString() ?? "";
            var key = c1 + c2;
            if (key.Length != 2 || glosses.ContainsKey(key)) continue;

            var g1 = GlossFor(NameForm.Application.Engines.Data.HanjaData.FindByCharacter(c1)?.Meaning ?? "", prop.Name[..1]);
            var g2 = GlossFor(NameForm.Application.Engines.Data.HanjaData.FindByCharacter(c2)?.Meaning ?? "", prop.Name[1..2]);
            if (g1.Length == 0 || g2.Length == 0) { skipped++; continue; }
            glosses[key] = $"{c1}({g1}) + {c2}({g2})";
        }
    }

    var outPath = args.Length >= 3 ? args[2] : "combo-glosses.json";
    var json = System.Text.Json.JsonSerializer.Serialize(glosses, new System.Text.Json.JsonSerializerOptions
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-combo-glosses] 고유 한자쌍 {glosses.Count}개 → {outPath} (제외 {skipped})");
    return;
}

// 1회성 CLI: /name SEO 페이지용 이름별 미학 점수 breakdown 덤프.
//   dotnet run -- dump-name-scores [names-json] [outfile]
// AestheticEngine을 lastName=null·tone="neutral"(톤 보너스 0)·60/40 성별 분기로 호출한
// "성씨 제외·세대 중립 관점" 점수. 유행 이름 감점은 브랜드 철학(유행 배제) 그대로 노출한다.
// combos와 달리 3음절·중첩 이름도 전부 채점한다(엔진이 모두 처리 가능). 성별 판정 한자 = 페이지 1순위 조합(NameSeoHanja.DisplayedHanja).
if (args.Length >= 1 && args[0] == "dump-name-scores")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    NameForm.Application.Engines.Data.NameGenderData.LoadExternalData();

    var namesPath = args.Length >= 2 ? args[1] : Path.Combine("frontend", "src", "data", "name-seo.json");
    if (!File.Exists(namesPath))
    {
        Console.Error.WriteLine($"[dump-name-scores] 입력 파일 없음: {namesPath}");
        return;
    }

    // 엔진 노트는 내부용이라 "male와"처럼 영문이 섞임 — 공개 페이지용으로만 치환(/evaluate 경로 무변경).
    // female가 male을 포함하므로 female 먼저 치환.
    static string PublicNote(string note) => note
        .Replace("female와", "여자 이름과")
        .Replace("male와", "남자 이름과");

    var engine = new AestheticEngine();
    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(namesPath));
    var dump = new Dictionary<string, Dictionary<string, object>>();
    foreach (var prop in doc.RootElement.GetProperty("names").EnumerateObject())
    {
        var name = prop.Name;

        // 성별: 60/40 분기(dump-name-combos와 같은 NameSeoHanja.Gender — 프론트 genderSplit 과는 경계 이름 10명이 갈린다).
        int m = prop.Value.TryGetProperty("m", out var mv) ? mv.GetInt32() : 0;
        int f = prop.Value.TryGetProperty("f", out var fv) ? fv.GetInt32() : 0;
        string gender = NameForm.Application.Engines.Utils.NameSeoHanja.Gender(m, f);

        // 성별 보너스·노트는 페이지에 보이는 한자(1순위 조합 — dump-name-combos 와 같은 NameSeoHanja 함수)로 판정한다(2026-10-26 결정 ③).
        // 조합이 없는 이름(3음절·첩음·외래)은 보이는 한자가 없어 성별 보너스 0. combos 를 다시 읽지 않고 같은 함수를 부르므로
        // 체인 순서(dump-name-combos → dump-name-scores)와 무관하게 두 덤프가 갈라지지 않는다.
        var shown = NameForm.Application.Engines.Utils.NameSeoHanja.DisplayedHanja(name, gender);
        var b = await engine.CalculateScoreWithBreakdownAsync(name, null, "neutral", gender, null, shown);
        var rec = new Dictionary<string, object>
        {
            ["p"] = b.PronunciationScore,
            ["r"] = b.RhythmScore,
            ["s"] = b.SyllableScore,
            ["n"] = b.NeutralityScore,
            ["m"] = b.MeaningScore,
            ["t"] = b.TotalScore,
        };
        if (b.GenderBonus != 0) rec["g"] = b.GenderBonus;
        if (b.PenaltyTotal != 0) rec["pn"] = b.PenaltyTotal;
        // 막대 만점(2026-11-27 결정 B — 점수는 그대로, 화면 눈금만): 리듬은 이름 길이별(2음절 18·3음절 20·외자 12), 의미는 중립 톤 9
        rec["rm"] = b.RhythmMax;
        rec["mm"] = b.MeaningMax;
        if (b.Notes.Count > 0) rec["no"] = b.Notes.Select(PublicNote).ToList();
        dump[name] = rec;
    }

    var outPath = args.Length >= 3 ? args[2] : "name-scores.json";
    var json = System.Text.Json.JsonSerializer.Serialize(dump, new System.Text.Json.JsonSerializerOptions
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    });
    File.WriteAllText(outPath, json);
    Console.WriteLine($"[dump-name-scores] {dump.Count}개 이름 점수 → {outPath}");
    return;
}

// /evaluate 한자 고르기의 음절별 정적 후보 파일(2026-11 한자 입력 — docs/plan-hanja-input-2026-11.md §4-6).
//   dotnet run -- dump-hanja-pick [outdir]            (기본 frontend/public/data/hanja-pick/v1 — 커밋하는 파일)
// 음절마다 {음절 코드포인트 16진 소문자}.json(서 = c11c.json) + index.json. 내용은 HanjaPickDump.Build() — 목록·순서는 /evaluate 의 입력 검증과 같은
// HanjaInput.CandidatesFor, 글자 사실은 응답 hanjaSummary 와 같은 HanjaFactMapper. 줄바꿈 없는 한 줄 JSON 이고 시각을 넣지 않아 두 번 돌려도 같은 바이트다.
// 한자 데이터(불용·약자·자원오행·획수·뜻·성씨 대표 한자 표)를 바꾸면 다시 돌려 커밋한다 — 안 돌리면 Tests/HanjaPickStaticFilesTests 가 실패한다.
if (args.Length >= 1 && args[0] == "dump-hanja-pick")
{
    NameForm.Application.Engines.Data.HanjaData.LoadExternalData();
    var pickOutDir = args.Length >= 2 ? args[1] : NameForm.Application.Engines.Utils.HanjaPickDump.DefaultOutputDirectory;
    var (pickFiles, pickWritten, pickRemoved) = NameForm.Application.Engines.Utils.HanjaPickDump.WriteTo(pickOutDir);
    var pickSizes = pickFiles.Select(f => (f.FileName, Bytes: System.Text.Encoding.UTF8.GetByteCount(f.Json))).ToList();
    var pickLargest = pickSizes.OrderByDescending(s => s.Bytes).First();
    Console.WriteLine($"[dump-hanja-pick] 파일 {pickFiles.Count}개(음절 {pickFiles.Count - 1} + index.json) → {pickOutDir} " +
                      $"(새로 쓰거나 바꿈 {pickWritten} · 지운 낡은 파일 {pickRemoved} · 합계 {pickSizes.Sum(s => (long)s.Bytes)}바이트 · " +
                      $"가장 큰 파일 {pickLargest.FileName} {pickLargest.Bytes}바이트)");
    return;
}

// 이름 품질 심사용 생성 결과 덤프(2026-12-01) — 지어낸 입력 격자로 운영 API 와 같은 컨트롤러 메서드(입력 검사·정규화 포함)를 부른다.
//   dotnet run -- dump-gen <outdir> [--quick] [--only 엔진,…] [--parallel N]     (--quick = 격자 1/10, 시험용)
// 엔진 9종: smart(/recommendations/smart — standard·pure-korean·three-syllable·creative·rare-surname 탭)·twin(/twin-names)·required-char·rare-surname·
// parent-based·dual-name·three-syllable·pure-korean·creative. HTTP·리미터를 거치지 않고, 사용량은 기록하지 않는 대역, 추천 기록 저장소는 요청마다 메모리(DB 없음).
// DI 는 운영과 같은 등록 함수(NamingServiceRegistration.AddNamingServices). 실제 사람 정보는 넣지 않는다(성·부모 이름·키워드 모두 지어낸 값).
// 출력: <outdir>/raw/<엔진>.jsonl(후보 한 줄 — 입력·탭·순위·이름·한자·뜻·점수·근거·주의 + 응답 DTO 그대로), names.json(이름별 색인 — 등장 수·탭별 수·
// 최고 순위·성 예시·요청 성별·실명 수·여성 비·한자·뜻 예시), fullnames.json(성 + 이름 — 성 경계 심사용), summary.txt(엔진별 호출·결과·시간·빈 결과·오류·경고 로그).
// 격자·출력 꼴은 Api/Tools/GenerationDump.cs 머리말. 낱말 표(ForbiddenWordData)·공용 관문(NamingPrinciples)을 고친 뒤 다시 돌려 사람이 본다
if (args.Length >= 1 && args[0] == "dump-gen")
{
    if (args.Length < 2 || args[1].StartsWith("--", StringComparison.Ordinal))
    {
        Console.Error.WriteLine("[dump-gen] 사용법: dotnet run -- dump-gen <출력폴더> [--quick] [--only 엔진,…] [--parallel N]");
        return;
    }
    var genOptions = NameForm.Api.Tools.GenerationDump.ParseOptions(args.Skip(1).ToArray());
    var genLogs = new NameForm.Api.Tools.CollectingLoggerProvider();
    var genServices = new ServiceCollection();
    genServices.AddLogging(b => b.ClearProviders().AddProvider(genLogs).SetMinimumLevel(LogLevel.Warning));
    genServices.AddNamingServices();
    genServices.AddScoped<IRecommendationRepository, InMemoryRecommendationRepository>(); // 요청(스코프)마다 새 메모리 — DB 를 쓰지 않는다
    genServices.AddScoped<IUsageTracker, NameForm.Api.Tools.NoUsageTracker>();          // 사용량 기록 없음
#pragma warning disable ASP0000 // 웹 호스트를 띄우지 않는 CLI 전용 컨테이너 — 앱 컨테이너의 싱글턴을 복제하는 경우가 아니다
    using var genProvider = genServices.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
#pragma warning restore ASP0000
    await NameForm.Api.Tools.GenerationDump.RunAsync(genProvider, genLogs, genOptions);
    return;
}

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(new ConfigurationBuilder()
        .AddJsonFile("appsettings.json", optional: true)
        .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json", optional: true)
        .Build())
    .Enrich.FromLogContext()
    .Destructure.With<PiiMaskingPolicy>() // 개인정보(이름·출생일·이메일) 자동 마스킹
    .WriteTo.Console()
    .WriteTo.File(
        "logs/nameform-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        fileSizeLimitBytes: 50 * 1024 * 1024, // 일별 50MB 제한 (트래픽 폭주 시 디스크 보호)
        rollOnFileSizeLimit: true)
    .CreateLogger();

try
{

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// CORS 설정
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? new[] { "http://localhost:3000", "https://localhost:3000" };

        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ── Rate Limiting (봇/스크래퍼/스팸 호출 방어) ─────────────────────────
//
// 기본 정책(전역): IP당 분당 60회(고정 창 1분) — 사람이 쓰기엔 충분, 봇은 차단
// 비싼 정책("expensive"): 추천/평가/분석 API 등 CPU 큰 작업 — IP당 분당 20회(미끄럼 창 1분, 10초 조각 6개)
//   + IP당 동시 4개(넘으면 4개까지 줄 서서 기다리고, 그보다 많으면 429) — 2026-11-27 api-surface-hardening
// ⚠️ 시간 단위 창은 없다 — 옛 주석('시간당 600회·200회 이중 제한')은 구현과 달랐다(한 IP 가 시간당 1,200회까지 비싼 요청 가능).
//    시간 창(PartitionedRateLimiter.CreateChained / RateLimiter.CreateChained)을 더할지는 운영자 결정 — 로컬 런타임 검증도 같은 리미터를 받는다.
//    동시 상한은 Render Free(512MB)에서 한 IP 의 동시 요청이 메모리를 겹쳐 쓰는 것을 막는다
//
// 사용법:
//   - 컨트롤러/액션에 [EnableRateLimiting("expensive")] 부여
//   - 전체 endpoint는 기본(Global) 정책 자동 적용
//
// 초과 시 429 Too Many Requests 응답 + Retry-After 헤더
//
// ⚠️ 버킷 키의 IP 는 app.UseClientIpForwarding() 이 되찾은 방문자 주소다 (Cloudflare → Render 프록시 뒤라
//    그대로 두면 RemoteIpAddress 가 프록시 주소 하나 — 전 방문자 공용 버킷). 신뢰 규칙은 ClientIpForwarding.cs
builder.Services.AddClientIpForwarding(builder.Configuration);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers["Retry-After"] = "60";
        await context.HttpContext.Response.WriteAsync(
            "{\"error\":\"요청이 너무 많습니다. 잠시 후 다시 시도해주세요.\"}",
            cancellationToken);
    };

    // 전역 정책 — IP당 분당 60회
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var ip = RateLimitPartitionKey.For(httpContext);
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0,
        });
    });

    // "expensive" 정책 — 비싼 API용. IP당 동시 4개(줄 4개) + IP당 분당 20회(미끄럼 창). 두 제한을 한 파티션의 사슬로 묶는다.
    // 순서가 뜻이 있다: 동시 상한을 먼저 — 리미터 미들웨어는 먼저 즉시 시도(AttemptAcquire)하고 안 되면 기다리기(AcquireAsync)로 다시 얻는데,
    // 창을 앞에 두면 줄을 서는 요청이 창 허가를 두 번 쓴다(창 허가는 돌려받지 않는다). 동시 허가는 놓으면 돌아온다
    options.AddPolicy("expensive", httpContext =>
    {
        var ip = RateLimitPartitionKey.For(httpContext);
        return RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new ConcurrencyLimiter(new ConcurrencyLimiterOptions
            {
                PermitLimit = ExpensiveRateLimits.Concurrent,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = ExpensiveRateLimits.ConcurrentQueue,
            }),
            new SlidingWindowRateLimiter(new SlidingWindowRateLimiterOptions
            {
                PermitLimit = ExpensiveRateLimits.PerMinute,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
            })));
    });
});

// Database 설정
// 환경변수 우선순위: DATABASE_URL > ConnectionStrings__DefaultConnection > 기본 SQLite
// Render/Heroku 등 PaaS는 보통 DATABASE_URL을 postgresql://user:pass@host:port/db 형태로 주입
var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Data Source=nameform.db";

// PostgreSQL URI 형식(postgresql:// 또는 postgres://)을 Npgsql 형식으로 자동 변환
// 예: postgresql://user:pass@host:6543/db → Host=host;Port=6543;Database=db;Username=user;Password=pass;...
if (connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
    || connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase))
{
    var uri = new Uri(connectionString);
    var userInfo = uri.UserInfo.Split(':', 2);
    var username = Uri.UnescapeDataString(userInfo[0]);
    var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
    var database = uri.AbsolutePath.TrimStart('/');
    var port = uri.Port > 0 ? uri.Port : 5432;

    connectionString =
        $"Host={uri.Host};Port={port};Database={database};Username={username};Password={password};" +
        // Supabase/PaaS는 대부분 SSL 필수. Trust Server Certificate=true는 자체서명 인증서 허용
        "SSL Mode=Require;Trust Server Certificate=true";
}

if (connectionString.StartsWith("Host=") || connectionString.StartsWith("Server="))
{
    // PostgreSQL (프로덕션 — Supabase/Neon/Render PG 등)
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseNpgsql(connectionString));
}
else
{
    // SQLite (개발)
    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlite(connectionString));
}

// Register services — 서비스·엔진 등록은 NamingServiceRegistration.AddNamingServices 하나(맨 아래)다. dump-gen 도 같은 함수로 조립해
// 운영과 같은 결과를 낸다(2026-12-01). 여기에는 DB 를 쓰는 둘(추천 기록 저장소·사용량)만 따로 둔다
builder.Services.AddScoped<IRecommendationRepository, EfRecommendationRepository>();
builder.Services.AddNamingServices();
builder.Services.AddScoped<IUsageTracker, EfUsageTracker>();

var app = builder.Build();

// ── DB 스키마 초기화 (운영 환경 견고화) ────────────────────────────────
// 첫 부팅 시 EnsureCreated가 silent fail하는 케이스 방지:
// 1. EnsureCreated 호출 → 결과 로깅
// 2. 핵심 테이블(Recommendations) 존재 여부 직접 확인
// 3. 없으면 GenerateCreateScript()로 SQL 추출 후 강제 실행
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var initLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        initLogger.LogInformation("DB 초기화 시작: connection 검증 중...");
        var canConnect = dbContext.Database.CanConnect();
        initLogger.LogInformation("DB 연결 가능 여부: {CanConnect}", canConnect);

        if (!canConnect)
        {
            initLogger.LogWarning("DB 연결 실패 — connection string 확인 필요");
        }
        else
        {
            initLogger.LogInformation("DB EnsureCreated 호출...");
            var created = dbContext.Database.EnsureCreated();
            initLogger.LogInformation("EnsureCreated 결과: {Created} (true=새로 생성, false=이미 존재 또는 일부만 존재)", created);

            // 검증: 핵심 테이블이 실제로 존재하는지 직접 쿼리
            bool recommendationsExists = false;
            try
            {
                // SELECT 1 FROM "Recommendations" LIMIT 0 — 테이블이 있으면 성공, 없으면 예외
                dbContext.Database.ExecuteSqlRaw("SELECT 1 FROM \"Recommendations\" LIMIT 0");
                recommendationsExists = true;
                initLogger.LogInformation("Recommendations 테이블 존재 확인 OK");
            }
            catch (Exception ex)
            {
                initLogger.LogWarning("Recommendations 테이블 미존재 — 강제 생성 시도. ({Error})", ex.Message);
            }

            if (!recommendationsExists)
            {
                // GenerateCreateScript로 SQL 추출 후 직접 실행
                var script = dbContext.Database.GenerateCreateScript();
                initLogger.LogInformation("강제 스키마 생성 SQL 실행 (길이: {Len} chars)", script.Length);
                try
                {
                    dbContext.Database.ExecuteSqlRaw(script);
                    initLogger.LogInformation("강제 스키마 생성 성공");
                }
                catch (Exception ex)
                {
                    // 일부 객체가 이미 존재해서 부분 실패해도 무시 (CREATE TABLE IF NOT EXISTS 아닌 경우)
                    initLogger.LogWarning("강제 스키마 생성 중 일부 충돌 (이미 존재하는 객체일 수 있음): {Error}", ex.Message);
                }
            }
        }
    }
    catch (Exception ex)
    {
        initLogger.LogError(ex, "DB 초기화 실패");
        // 운영에서 DB 없이도 일단 부팅은 시키되 로그로 명확히 표시
    }
}

// UsageEvents 테이블 — 기존 DB에 추가되는 테이블이므로 EnsureCreated가 못 만듦.
// CREATE TABLE IF NOT EXISTS로 멱등 생성 (SQLite/PostgreSQL 모두 지원 문법)
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var initLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var isNpgsql = dbContext.Database.ProviderName?.Contains("Npgsql") == true;
        var createUsageTable = isNpgsql
            ? """
              CREATE TABLE IF NOT EXISTS "UsageEvents" (
                  "Id" BIGINT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                  "EventType" VARCHAR(30) NOT NULL,
                  "Key" VARCHAR(40) NOT NULL,
                  "CreatedAt" TIMESTAMP NOT NULL
              );
              CREATE INDEX IF NOT EXISTS "IX_UsageEvents_CreatedAt" ON "UsageEvents" ("CreatedAt");
              """
            : """
              CREATE TABLE IF NOT EXISTS "UsageEvents" (
                  "Id" INTEGER PRIMARY KEY AUTOINCREMENT,
                  "EventType" TEXT NOT NULL,
                  "Key" TEXT NOT NULL,
                  "CreatedAt" TEXT NOT NULL
              );
              CREATE INDEX IF NOT EXISTS "IX_UsageEvents_CreatedAt" ON "UsageEvents" ("CreatedAt");
              """;
        dbContext.Database.ExecuteSqlRaw(createUsageTable);
        initLogger.LogInformation("UsageEvents 테이블 확인/생성 완료");
    }
    catch (Exception ex)
    {
        initLogger.LogWarning("UsageEvents 테이블 생성 실패 — 사용량 집계 비활성: {Error}", ex.Message);
    }
}

// orphan 컬럼 정리 — Recommendations.BonusNicknames (2026-06-23 NicknameEngine 제거).
// EnsureCreated는 기존 스키마를 못 바꾸므로, NOT NULL 컬럼이 남으면 INSERT가 깨진다
// (EF가 매핑 해제된 컬럼에 값을 안 줌 → NOT NULL 위반 → 추천 저장 실패 → standard 탭 누락).
// 멱등 DROP COLUMN으로 정리. 배포 1회 정착 후 제거해도 무방.
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var initLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var isNpgsql = dbContext.Database.ProviderName?.Contains("Npgsql") == true;
    try
    {
        // PostgreSQL은 IF EXISTS로 멱등. SQLite는 DROP COLUMN IF EXISTS 미지원이라
        // 컬럼이 이미 없으면 throw → catch로 무시(정상 경로).
        dbContext.Database.ExecuteSqlRaw(isNpgsql
            ? "ALTER TABLE \"Recommendations\" DROP COLUMN IF EXISTS \"BonusNicknames\";"
            : "ALTER TABLE \"Recommendations\" DROP COLUMN \"BonusNicknames\";");
        initLogger.LogInformation("orphan BonusNicknames 컬럼 정리 완료");
    }
    catch (Exception ex)
    {
        // 이미 제거됨(SQLite 재부팅 등) — 정상
        initLogger.LogDebug("BonusNicknames 컬럼 정리 스킵(이미 없음): {Error}", ex.Message);
    }
}

// ── RLS(Row Level Security) 자동 활성화 (PostgreSQL/Supabase 전용) ──
// Supabase는 PostgREST Data API가 기본 활성이라 RLS 없는 public 테이블은
// anon key만 알면 외부에서 읽기/쓰기 가능 (Security Advisor: rls_disabled_in_public).
// 백엔드는 테이블 소유자 role로 직접 접속하므로 RLS를 켜도 서비스 무영향.
// 위의 테이블 생성 단계들 이후에 실행 — 새 테이블도 다음 부팅 때 자동 적용되는 멱등 로직.
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var initLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var isNpgsql = dbContext.Database.ProviderName?.Contains("Npgsql") == true;
    if (isNpgsql)
    {
        try
        {
            dbContext.Database.ExecuteSqlRaw("""
                DO $$
                DECLARE r RECORD;
                BEGIN
                    FOR r IN SELECT tablename FROM pg_tables
                             WHERE schemaname = 'public' AND NOT rowsecurity
                    LOOP
                        BEGIN
                            EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', r.tablename);
                        EXCEPTION WHEN insufficient_privilege THEN
                            NULL; -- 확장(extension) 등 다른 role 소유 테이블은 건너뜀
                        END;
                    END LOOP;
                END $$;
                """);
            initLogger.LogInformation("RLS 활성화 확인 완료 (public 스키마 전 테이블)");
        }
        catch (Exception ex)
        {
            initLogger.LogWarning("RLS 활성화 실패 — Supabase Security Advisor 경고 재발 가능: {Error}", ex.Message);
        }
    }
}

// 한자 데이터 초기화 (통합 JSON 파일 로드)
NameForm.Application.Engines.Data.HanjaData.LoadExternalData();

// 실명 성별 빈도 통계 초기화 (성별 적합 판정용)
NameForm.Application.Engines.Data.NameGenderData.LoadExternalData();

// Configure the HTTP request pipeline.
app.UseClientIpForwarding(); // 맨 앞 — 뒤의 리미터·인증 로그가 프록시 주소가 아니라 방문자 주소를 본다

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

// Swagger UI·swagger.json 은 개발 환경에서만 — 운영에서는 모든 엔드포인트 구조가 인증 없이 공개됐다(2026-11-27 api-surface-hardening, 운영 /swagger 는 404)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseHttpsRedirection();
app.UseSecurityHeaders(); // 모든 응답에 보안 헤더 부착 (CSP/HSTS/X-Frame-Options 등)
app.UseCors("AllowFrontend");
app.UseRateLimiter(); // CORS 다음, 인증 전 — 인증 실패 시도도 카운트됨
app.UseApiKeyAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

}
catch (Exception ex)
{
    Log.Fatal(ex, "애플리케이션 시작 실패");
}
finally
{
    Log.CloseAndFlush();
}

// 통합 테스트(WebApplicationFactory<Program>)가 실제 파이프라인을 띄울 수 있게 공개한다.
public partial class Program { }

/// <summary>"expensive" 리미터 값 — 통합 테스트가 같은 값을 읽는다(RateLimitClientIpIntegrationTests)</summary>
public static class ExpensiveRateLimits
{
    /// <summary>IP당 분당 요청 수(미끄럼 창 1분)</summary>
    public const int PerMinute = 20;

    /// <summary>IP당 동시에 계산하는 요청 수</summary>
    public const int Concurrent = 4;

    /// <summary>동시 상한을 넘은 요청이 줄 서서 기다릴 수 있는 수 — 넘으면 429</summary>
    public const int ConcurrentQueue = 4;
}

/// <summary>
/// 서비스·엔진 DI 등록(모두 Scoped) — 운영 파이프라인과 dump-gen(이름 품질 심사용 생성 결과 덤프)이 함께 쓴다(2026-12-01 — 둘이 갈라지지 않게).
/// DB 를 쓰는 추천 기록 저장소(IRecommendationRepository)·사용량(IUsageTracker)은 부르는 쪽이 등록한다(운영 = EF, dump-gen = 메모리·기록 없음).
/// </summary>
public static class NamingServiceRegistration
{
    public static IServiceCollection AddNamingServices(this IServiceCollection services)
    {
        services.AddScoped<IRecommendationService, RecommendationService>();
        services.AddScoped<INamePoolEngine, NamePoolEngine>();
        services.AddScoped<IAestheticEngine, AestheticEngine>();
        services.AddScoped<IHarmonyEngine, HarmonyEngine>();
        services.AddScoped<IRankerEngine, RankerEngine>();
        services.AddScoped<IExplanationEngine, ExplanationEngine>();
        services.AddScoped<IParentBasedNamingEngine, ParentBasedNamingEngine>();
        services.AddScoped<IRarityScoringEngine, RarityScoringEngine>();
        services.AddScoped<INameReversalEngine, NameReversalEngine>();
        services.AddScoped<INameAnalysisService, NameAnalysisService>();
        services.AddScoped<ISajuCalculationService, SajuCalculationService>();
        services.AddScoped<IYongshinCalculationService, YongshinCalculationService>();
        services.AddScoped<ISajuElementsService, SajuElementsService>(); // 부족한 오행 찾기 /api/v1/saju/elements (2026-11)
        services.AddScoped<ITwinNameEngine, TwinNameEngine>();
        services.AddScoped<ITwinNameService, TwinNameService>();
        services.AddScoped<IDualNameEngine, DualNameEngine>();
        services.AddScoped<IRequiredCharEngine, RequiredCharEngine>();
        services.AddScoped<IPureKoreanNameEngine, PureKoreanNameEngine>();
        services.AddScoped<IRareSurnameEngine, RareSurnameEngine>();
        services.AddScoped<IThreeSyllableEngine, ThreeSyllableEngine>();
        services.AddScoped<ICreativeNamingEngine, CreativeNamingEngine>();
        services.AddScoped<ICompanyNamingEngine, CompanyNamingEngine>();
        services.AddScoped<ISmartRecommendationService, SmartRecommendationService>();
        services.AddScoped<INameEvaluationService, NameEvaluationService>();
        services.AddScoped<IScoringService, ScoringService>();
        return services;
    }
}
