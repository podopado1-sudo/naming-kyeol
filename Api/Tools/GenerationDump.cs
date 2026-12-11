using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using NameForm.Api.Controllers;
using NameForm.Application.DTOs;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Services;

namespace NameForm.Api.Tools;

/// <summary>
/// dump-gen — 이름 품질 심사용 생성 결과 덤프(2026-12-01). 사이트가 내는 아기 이름을 넓은 입력 격자로 뽑아, 사람(또는 다른 에이전트)이
/// 덤프만 보고 '의뢰인에게 그대로 내놓을 수 있는가'를 심사하게 한다.
///
/// 부르는 길: 운영과 같은 DI 등록(<c>NamingServiceRegistration.AddNamingServices</c>)으로 조립한 컨트롤러 메서드
/// (<see cref="RecommendationsController"/>·<see cref="TwinNameController"/>)를 직접 부른다 — 입력 검사·다듬기·성별/톤 소문자 정규화가 HTTP 요청과 같다.
/// HTTP·리미터·모델 바인딩([FromBody] 특성 검사)은 거치지 않는다(입력이 모두 유효한 지어낸 값이라 결과는 같다). 사용량은 기록하지 않는 대역(<see cref="NoUsageTracker"/>),
/// 추천 기록 저장소는 요청(스코프)마다 새 메모리 저장소라 DB 를 쓰지 않는다. 경고 이상 로그(엔진 한 갈래 실패 '스마트 추천 카테고리 실패' 등)는 모아 summary 에 적는다.
///
/// 격자(지어낸 입력만 — 실제 사람 정보 없음). 성: 흔한 성 65(작업 지시의 '흔한 성 60개' 목록 그대로 — 세면 65개) + 희귀·복성 24 = 89.
/// 생년월일 2025-03-02(smart 는 2026-01-20 도), 시각 없음(rare-surname 은 09:30 도), 톤 neutral(smart·twin 은 흔한 성 10 에 soft·strong 도).
///   smart          모든 성 × 성별 3 × 생년월일 2 (톤 neutral) + 흔한 성 10 × 성별 3 × 생년월일 2 × 톤 soft·strong
///   twin           모든 성 × 성별 3 × 자녀 2 + 흔한 성 10 × 성별 3 × 자녀 3 (톤 neutral) + 흔한 성 10 × 성별 3 × 자녀 2 × 톤 soft·strong
///   required-char  성 김·이·박·최·허·남궁 × (이름에 흔한 음절 — 출생 통계 첫 자리 상위 120 ∪ 끝 자리 상위 120(한글 음절만, 159개) + 항렬자 한자 27) × 위치 3 × 성별 3
///                  (약 1만 호출이지만 호출당 수십 ms 라 줄이지 않는다 — 2026-12-01 첫 실행 기준)
///   rare-surname   희귀·복성 24 + 흔한 성 5 × 성별 3 × 시각 없음·09:30, 개수 20(화면 최대)
///   parent-based   성 김·이·박·허 × 부모 이름 지어낸 짝 6 × 키워드 9(없음 포함) × 성별 3 + 부모 없이 키워드만 8
///   dual-name      성 김·이·박·최·허 × 영어 이름 15(없음 포함) × 성별 3
///   three-syllable·pure-korean·creative  모든 성 × 성별 3 (three 는 유형 3), 개수 30(화면 최대)
/// --quick 은 엔진마다 격자의 10번째마다 하나(1/10, 시험용).
///
/// 출력 꼴: raw/&lt;엔진&gt;.jsonl 한 줄 = 후보 하나 {engine, call, input, tab, rank, name, fullName, hanja, meaning, score, reasons, cautions, ctx, dto}
/// (dto = 응답의 후보 DTO 그대로, ctx = 응답 수준 값 — 탭 이름·Top Pick·세트 주제·희귀도 등). 빈 결과·오류 입력은 raw/_empty.jsonl·_errors.jsonl.
/// names.json·fullnames.json 은 한 줄에 한 항목(등장 수 내림차순)인 JSON 객체. 시각이 들어가는 것은 summary.txt 뿐이라 나머지는 두 번 돌려도 같은 바이트다.
/// </summary>
public static class GenerationDump
{
    // ── 격자 재료 ──────────────────────────────────────────────────────────────────

    /// <summary>흔한 성 65(작업 지시의 '흔한 성 60개' 목록 그대로) — 앞 10개가 '흔한 성 10', 앞 5개가 '흔한 성 5'</summary>
    public static readonly string[] CommonSurnames =
        ("김 이 박 최 정 강 조 윤 장 임 한 오 서 신 권 황 안 송 류 전 홍 고 문 양 손 배 백 허 유 남 " +
         "심 노 하 곽 성 차 주 우 구 민 나 진 지 엄 채 원 천 방 공 현 함 변 염 여 추 도 소 석 선 설 마 길 연 위 표").Split(' ');

    /// <summary>희귀 성 17 + 복성 7</summary>
    public static readonly string[] RareSurnames =
        "탁 봉 피 옥 제 모 국 어 은 편 용 예 경 사 빈 두 감 남궁 황보 제갈 선우 독고 사공 서문".Split(' ');

    public static IEnumerable<string> AllSurnames => CommonSurnames.Concat(RareSurnames);

    public static readonly string[] Engines =
        { "smart", "twin", "required-char", "rare-surname", "parent-based", "dual-name", "three-syllable", "pure-korean", "creative" };

    private static readonly string[] Genders = { "male", "female", "none" };
    private const string BirthDate = "2025-03-02";
    private const string SecondBirthDate = "2026-01-20";

    /// <summary>항렬자 한자 27 — 통합 한자 코드포인트로 적는다(호환 한자 리터럴이 NFC 로 바뀌는 함정 — CLAUDE.md)</summary>
    private static readonly string[] GenerationHanja =
    {
        "烈", "年", "龍", "來", "樂", "林", "李", "禮", "寧", "良", "柳", "女", "金", "植",
        "鎬", "鍾", "錫", "秀", "俊", "泰", "炳", "相", "在", "永", "東", "承", "鉉",
    };

    private const int SyllableTopN = 120;

    /// <summary>부모 이름 지어낸 짝 — (아버지 이름, 어머니 이름). 아버지 성 = 아이 성, 어머니 성은 <see cref="MotherSurnames"/> 에서 아이 성과 다른 것</summary>
    private static readonly (string Father, string Mother)[] ParentPairs =
        { ("민수", "지영"), ("성호", "은정"), ("재훈", "수진"), ("영수", "미경"), ("동현", "혜진"), ("준호", "선영") };

    private static readonly string[] MotherSurnames = { "이", "박", "최", "정", "강", "윤" };

    private static readonly string?[] ParentKeywords = { null, "사랑", "희망", "빛", "바다", "별", "숲", "지혜", "사랑, 희망, 빛" };

    private static readonly string?[] EnglishNames =
        { null, "Leo", "Emma", "Noah", "Mia", "Olivia", "Liam", "Lucas", "Ella", "Ian", "Aiden", "Chloe", "Sophia", "Daniel", "Grace" };

    // ── 옵션 ───────────────────────────────────────────────────────────────────────

    public sealed record Options(string OutputDirectory, bool Quick, IReadOnlySet<string>? Only, int Parallel);

    public static Options ParseOptions(string[] args)
    {
        var outDir = args[0];
        var quick = false;
        HashSet<string>? only = null;
        var parallel = Math.Max(1, Environment.ProcessorCount - 2);
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--quick": quick = true; break;
                case "--only" when i + 1 < args.Length:
                    only = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
                    break;
                case "--parallel" when i + 1 < args.Length:
                    parallel = Math.Max(1, int.Parse(args[++i], CultureInfo.InvariantCulture));
                    break;
                default:
                    throw new ArgumentException($"[dump-gen] 모르는 인자: {args[i]}");
            }
        }
        if (only != null && only.FirstOrDefault(e => !Engines.Contains(e)) is { } unknown)
            throw new ArgumentException($"[dump-gen] 모르는 엔진: {unknown} (엔진: {string.Join(", ", Engines)})");
        return new Options(outDir, quick, only, parallel);
    }

    // ── 한 줄(후보 하나) ────────────────────────────────────────────────────────────

    public sealed class Row
    {
        public string Engine { get; set; } = "";
        public int Call { get; set; }
        public Dictionary<string, object?> Input { get; set; } = new();
        public string Tab { get; set; } = "";
        public int Rank { get; set; }
        public string Name { get; set; } = "";
        public string FullName { get; set; } = "";
        public string? Hanja { get; set; }
        public string? Meaning { get; set; }
        public double? Score { get; set; }
        public List<string> Reasons { get; set; } = new();
        public List<string> Cautions { get; set; } = new();
        public Dictionary<string, object?>? Ctx { get; set; }
        public object? Dto { get; set; }
    }

    private sealed class Job
    {
        public required int Index { get; init; }
        public required Dictionary<string, object?> Input { get; init; }
        public required Func<IServiceProvider, Task<(object? Value, string? Error)>> Run { get; init; }
    }

    private sealed class EngineSpec
    {
        public required string Name { get; init; }
        public required string Endpoint { get; init; }
        public required string Grid { get; init; }
        public required List<Job> Jobs { get; set; }
        public required Func<Dictionary<string, object?>, object, List<Row>> Flatten { get; init; }
        public List<string> Notes { get; } = new();
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // ── 실행 ───────────────────────────────────────────────────────────────────────

    public static async Task RunAsync(IServiceProvider root, CollectingLoggerProvider logs, Options options)
    {
        Console.OutputEncoding = new UTF8Encoding(false); // 진행 줄의 한글이 cp949 콘솔 대신 UTF-8 로(파일은 늘 UTF-8)
        HanjaData.LoadExternalData();
        NameGenderData.LoadExternalData();

        var outDir = options.OutputDirectory;
        var rawDir = Path.Combine(outDir, "raw");
        Directory.CreateDirectory(rawDir);

        var specs = BuildSpecs(options.Quick).Where(s => options.Only == null || options.Only.Contains(s.Name)).ToList();
        var names = new SortedDictionary<string, NameAgg>(StringComparer.Ordinal);
        var fulls = new SortedDictionary<string, FullAgg>(StringComparer.Ordinal);
        var summary = new StringBuilder();
        var totalWatch = Stopwatch.StartNew();
        var started = DateTime.UtcNow.AddHours(9);

        using var emptyWriter = NewWriter(Path.Combine(rawDir, "_empty.jsonl"));
        using var errorWriter = NewWriter(Path.Combine(rawDir, "_errors.jsonl"));

        var engineSummaries = new List<string>();
        foreach (var spec in specs)
        {
            Console.WriteLine($"[dump-gen] {spec.Name}: 호출 {spec.Jobs.Count}개 시작 (동시 {options.Parallel})");
            logs.Clear();
            var results = new (object? Value, string? Error, double Ms)[spec.Jobs.Count];
            var watch = Stopwatch.StartNew();
            if (spec.Jobs.Count > 0)
            {
                // 첫 호출은 혼자 — 엔진이 처음 읽는 자료(정적 로더)를 다 읽은 뒤에 동시 호출을 연다
                results[0] = await ExecuteAsync(root, spec, spec.Jobs[0]);
                var done = 1;
                await Parallel.ForEachAsync(Enumerable.Range(1, spec.Jobs.Count - 1),
                    new ParallelOptions { MaxDegreeOfParallelism = options.Parallel },
                    async (i, _) =>
                    {
                        results[i] = await ExecuteAsync(root, spec, spec.Jobs[i]);
                        var n = Interlocked.Increment(ref done);
                        if (n % Math.Max(1, spec.Jobs.Count / 10) == 0)
                            Console.WriteLine($"[dump-gen]   {spec.Name} {n}/{spec.Jobs.Count} ({watch.Elapsed.TotalSeconds:F0}초)");
                    });
            }
            watch.Stop();

            // 쓰기·색인은 입력 순서대로(동시 실행 순서와 무관 — 같은 입력이면 같은 파일)
            var rowCount = 0;
            var empty = new List<Dictionary<string, object?>>();
            var errors = new List<(Dictionary<string, object?> Input, string Error)>();
            var tabCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var missingTabs = new SortedDictionary<string, List<Dictionary<string, object?>>>(StringComparer.Ordinal);
            var perCall = new List<int>();
            var engineNames = new HashSet<string>(StringComparer.Ordinal);
            var engineFulls = new HashSet<string>(StringComparer.Ordinal);
            using (var writer = NewWriter(Path.Combine(rawDir, spec.Name + ".jsonl")))
            {
                for (var i = 0; i < spec.Jobs.Count; i++)
                {
                    var job = spec.Jobs[i];
                    var (value, error, _) = results[i];
                    if (error != null || value == null)
                    {
                        var message = error ?? "응답 없음";
                        errors.Add((job.Input, message));
                        errorWriter.WriteLine(JsonSerializer.Serialize(new { engine = spec.Name, call = job.Index, input = job.Input, error = message }, Json));
                        continue;
                    }

                    var rows = spec.Flatten(job.Input, value);
                    perCall.Add(rows.Count);
                    if (rows.Count == 0)
                    {
                        empty.Add(job.Input);
                        emptyWriter.WriteLine(JsonSerializer.Serialize(new { engine = spec.Name, call = job.Index, input = job.Input }, Json));
                    }

                    if (spec.Name == "smart" && value is SmartRecommendationResponseDto smart)
                    {
                        var expected = new List<string> { "standard", "pure-korean", "three-syllable", "creative" };
                        if (smart.IsRareSurname) expected.Add("rare-surname");
                        foreach (var tab in expected.Where(t => smart.Categories.All(c => c.Type != t)))
                        {
                            if (!missingTabs.TryGetValue(tab, out var list)) missingTabs[tab] = list = new();
                            list.Add(job.Input);
                        }
                    }

                    foreach (var row in rows)
                    {
                        row.Engine = spec.Name;
                        row.Call = job.Index;
                        row.Input = job.Input;
                        if (string.IsNullOrEmpty(row.FullName)) row.FullName = SurnameOf(job.Input) + row.Name;
                        writer.WriteLine(JsonSerializer.Serialize(row, Json));
                        rowCount++;
                        var tabKey = $"{spec.Name}:{row.Tab}";
                        tabCounts[tabKey] = tabCounts.GetValueOrDefault(tabKey) + 1;
                        engineNames.Add(row.Name);
                        engineFulls.Add(row.FullName);
                        Index(names, fulls, row, tabKey);
                    }
                }
            }

            var times = results.Select(r => r.Ms).ToList();
            var s = new StringBuilder();
            s.AppendLine($"== {spec.Name} ({spec.Endpoint})");
            s.AppendLine($"격자: {spec.Grid}");
            foreach (var note in spec.Notes) s.AppendLine($"줄인 것·주의: {note}");
            s.AppendLine($"호출 {spec.Jobs.Count:N0} · 성공 {spec.Jobs.Count - errors.Count:N0} · 오류 {errors.Count:N0} · 빈 결과 {empty.Count:N0} · " +
                         $"결과 줄 {rowCount:N0} · 서로 다른 이름 {engineNames.Count:N0} · 서로 다른 전체 이름 {engineFulls.Count:N0}");
            if (perCall.Count > 0)
                s.AppendLine($"호출당 결과 수: 최소 {perCall.Min()} · 평균 {perCall.Average():F1} · 최대 {perCall.Max()}");
            if (times.Count > 0)
                s.AppendLine($"시간: {watch.Elapsed.TotalSeconds:F1}초(벽시계, 동시 {options.Parallel}) · 호출 평균 {times.Average():F0}ms · 최대 {times.Max():F0}ms");
            s.AppendLine("탭별 줄: " + (tabCounts.Count == 0 ? "없음" : string.Join(" · ", tabCounts.Select(kv => $"{kv.Key} {kv.Value:N0}"))));
            if (spec.Name == "smart")
            {
                s.AppendLine("빠진 탭(성공한 응답 기준 — standard·pure-korean·three-syllable·creative, 희귀 성씨면 rare-surname): " +
                             (missingTabs.Count == 0 ? "없음" : string.Join(" · ", missingTabs.Select(kv => $"{kv.Key} {kv.Value.Count}"))));
                foreach (var (tab, inputs) in missingTabs)
                    AppendInputs(s, $"  {tab} 탭이 빠진 입력", inputs);
            }
            AppendInputs(s, "빈 결과 입력", empty);
            if (empty.Count > 0)
            {
                // 성·성별 등 격자 축을 뺀 나머지(글자·위치·영어 이름·키워드 …)로 묶는다 — 어느 조건이 늘 비는지 한눈에
                var groups = empty.GroupBy(GroupKey).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
                s.AppendLine($"빈 결과 묶음(성·성별·생년월일·톤·개수·시각을 뺀 조건별 — 괄호는 그 조건의 전체 호출 수) {groups.Count}개:");
                foreach (var g in groups.Take(80))
                    s.AppendLine($"  {g.Key}: {g.Count()} ({spec.Jobs.Count(j => GroupKey(j.Input) == g.Key)})");
            }
            if (errors.Count > 0)
            {
                s.AppendLine($"오류 입력 {errors.Count}개:");
                foreach (var group in errors.GroupBy(e => e.Error).OrderByDescending(g => g.Count()))
                {
                    s.AppendLine($"  [{group.Count()}] {group.Key}");
                    foreach (var e in group.Take(5)) s.AppendLine($"      {InputText(e.Input)}");
                }
            }
            var entries = logs.Drain();
            if (entries.Count > 0)
            {
                s.AppendLine($"경고·오류 로그 {entries.Count}건:");
                foreach (var group in entries.GroupBy(e => $"{e.Level} {e.Category}: {e.Message}{(e.Exception != null ? " — " + e.Exception : "")}")
                             .OrderByDescending(g => g.Count()))
                {
                    s.AppendLine($"  [{group.Count()}] {group.Key}");
                    foreach (var e in group.Take(3)) s.AppendLine($"      호출 #{e.Context}");
                }
            }
            else s.AppendLine("경고·오류 로그: 없음");
            engineSummaries.Add(s.ToString());
            Console.Write(s.ToString());
        }

        WriteIndex(Path.Combine(outDir, "names.json"), names.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (kv.Key, (object)kv.Value.ToJson(kv.Key))));
        WriteIndex(Path.Combine(outDir, "fullnames.json"), fulls.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (kv.Key, (object)kv.Value.ToJson())));

        totalWatch.Stop();
        summary.AppendLine("dump-gen — 이름 품질 심사용 생성 결과 덤프");
        summary.AppendLine($"만든 때(KST): {started:yyyy-MM-dd HH:mm} · 걸린 시간 {totalWatch.Elapsed.TotalMinutes:F1}분 · 모드 {(options.Quick ? "--quick(격자 1/10)" : "전체 격자")} · 동시 {options.Parallel}" +
                           (options.Only != null ? $" · --only {string.Join(",", options.Only)}(일부 엔진만 — names.json·fullnames.json 도 그 엔진만)" : ""));
        summary.AppendLine("부른 길: 운영 DI 등록(AddNamingServices)으로 조립한 컨트롤러 메서드 — 입력 검사·정규화가 HTTP 와 같다. HTTP·리미터 없음, 사용량 기록 없음, 추천 기록은 메모리(DB 없음).");
        summary.AppendLine("입력은 모두 지어낸 값(성·부모 이름·키워드). 성 89 = 흔한 성 65(지시의 '흔한 성 60개' 목록 그대로 — 세면 65개) + 희귀·복성 24. " +
                           "생년월일 2025-03-02(smart 는 2026-01-20 도), 출생 시각 없음(rare-surname 은 09:30 도).");
        summary.AppendLine("파일: raw/<엔진>.jsonl(후보 한 줄 — dto = 응답 DTO 그대로) · raw/_empty.jsonl(빈 결과 입력) · raw/_errors.jsonl(오류 입력) · names.json · fullnames.json");
        summary.AppendLine("names.json 항목: count(등장 수)·byTab(엔진:탭별 수)·bestRank(가장 높은 순위, 1 = 1위 — twin 은 세트 순위)·bestRankAt·surnames(성 예시 10)·byGender(요청 성별별 수)·" +
                           "real(출생 통계 2008~2019 실명 수 m·f·여성 비 — 통계에 없으면(10명 미만·3음절) null)·hanja(이름 전체 한자·뜻 예시 5 — 한자를 주는 탭만)·meanings(뜻 문장 예시 3)");
        summary.AppendLine($"서로 다른 이름 {names.Count:N0} · 서로 다른 전체 이름 {fulls.Count:N0}");
        summary.AppendLine();
        foreach (var s in engineSummaries) summary.AppendLine(s);
        File.WriteAllText(Path.Combine(outDir, "summary.txt"), summary.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
        Console.WriteLine($"[dump-gen] 끝 — {outDir} (이름 {names.Count:N0} · 전체 이름 {fulls.Count:N0} · {totalWatch.Elapsed.TotalMinutes:F1}분)");
    }

    private static async Task<(object? Value, string? Error, double Ms)> ExecuteAsync(IServiceProvider root, EngineSpec spec, Job job)
    {
        var watch = Stopwatch.StartNew();
        CollectingLoggerProvider.Context.Value = $"{spec.Name}#{job.Index} {InputText(job.Input)}";
        await using var scope = root.CreateAsyncScope();
        try
        {
            var (value, error) = await job.Run(scope.ServiceProvider);
            return (value, error, watch.Elapsed.TotalMilliseconds);
        }
        catch (Exception ex)
        {
            return (null, $"예외 {ex.GetType().Name}: {ex.Message}", watch.Elapsed.TotalMilliseconds);
        }
    }

    private static StreamWriter NewWriter(string path) => new(path, false, new UTF8Encoding(false)) { NewLine = "\n" };

    private static void AppendInputs(StringBuilder s, string title, List<Dictionary<string, object?>> inputs)
    {
        if (inputs.Count == 0) { s.AppendLine($"{title}: 없음"); return; }
        s.AppendLine($"{title} {inputs.Count}개{(inputs.Count > 60 ? " (앞 60개 — 전부는 raw/_empty.jsonl)" : "")}:");
        foreach (var input in inputs.Take(60)) s.AppendLine($"  {InputText(input)}");
    }

    private static readonly HashSet<string> GridAxes = new(StringComparer.Ordinal) { "lastName", "gender", "birthDate", "tone", "count", "birthTime" };

    private static string GroupKey(Dictionary<string, object?> input)
    {
        var key = string.Join(" ", input.Where(kv => kv.Value != null && !GridAxes.Contains(kv.Key)).Select(kv => $"{kv.Key}={kv.Value}"));
        return key.Length == 0 ? "(조건 없음)" : key;
    }

    private static string InputText(Dictionary<string, object?> input) =>
        string.Join(" ", input.Where(kv => kv.Value != null).Select(kv => $"{kv.Key}={kv.Value}"));

    private static string SurnameOf(Dictionary<string, object?> input) => input.TryGetValue("lastName", out var v) ? v as string ?? "" : "";

    private static string GenderOf(Dictionary<string, object?> input) =>
        input.TryGetValue("gender", out var v) && v is string g ? g.ToLowerInvariant() : "none";

    // ── 색인 ───────────────────────────────────────────────────────────────────────

    private sealed class NameAgg
    {
        public int Count;
        public readonly Dictionary<string, int> ByTab = new(StringComparer.Ordinal);
        public int BestRank = int.MaxValue;
        public string BestRankAt = "";
        public readonly List<string> Surnames = new();
        public readonly Dictionary<string, int> ByGender = new(StringComparer.Ordinal);
        public readonly Dictionary<string, (int Count, string? Meaning, int Order)> Hanja = new(StringComparer.Ordinal);
        public readonly Dictionary<string, (int Count, int Order)> Meanings = new(StringComparer.Ordinal);

        public Dictionary<string, object?> ToJson(string name)
        {
            var counts = NameGenderData.NameCounts(name, minTotal: 1);
            return new Dictionary<string, object?>
            {
                ["len"] = new StringInfo(name).LengthInTextElements,
                ["count"] = Count,
                ["byTab"] = Ordered(ByTab),
                ["bestRank"] = BestRank,
                ["bestRankAt"] = BestRankAt,
                ["surnames"] = Surnames,
                ["byGender"] = Ordered(ByGender),
                ["real"] = counts is { } c
                    ? new Dictionary<string, object?>
                    {
                        ["m"] = c.m, ["f"] = c.f, ["total"] = c.m + c.f,
                        ["femaleRatio"] = Math.Round((double)c.f / Math.Max(1, c.m + c.f), 3),
                    }
                    : null,
                ["hanja"] = Hanja.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Value.Order).Take(5)
                    .Select(kv => new Dictionary<string, object?> { ["h"] = kv.Key, ["n"] = kv.Value.Count, ["meaning"] = kv.Value.Meaning }).ToList(),
                ["meanings"] = Meanings.OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Value.Order).Take(3)
                    .Select(kv => kv.Key).ToList(),
            };
        }
    }

    private sealed class FullAgg
    {
        public string Surname = "";
        public string Name = "";
        public int Count;
        public readonly Dictionary<string, int> ByTab = new(StringComparer.Ordinal);
        public int BestRank = int.MaxValue;
        public string BestRankAt = "";

        public Dictionary<string, object?> ToJson() => new()
        {
            ["surname"] = Surname,
            ["name"] = Name,
            ["count"] = Count,
            ["byTab"] = Ordered(ByTab),
            ["bestRank"] = BestRank,
            ["bestRankAt"] = BestRankAt,
        };
    }

    private static Dictionary<string, int> Ordered(Dictionary<string, int> d) =>
        d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToDictionary(kv => kv.Key, kv => kv.Value);

    private static void Index(SortedDictionary<string, NameAgg> names, SortedDictionary<string, FullAgg> fulls, Row row, string tabKey)
    {
        if (string.IsNullOrEmpty(row.Name)) return;
        var surname = SurnameOf(row.Input);

        if (!names.TryGetValue(row.Name, out var n)) names[row.Name] = n = new NameAgg();
        n.Count++;
        n.ByTab[tabKey] = n.ByTab.GetValueOrDefault(tabKey) + 1;
        if (row.Rank > 0 && row.Rank < n.BestRank) { n.BestRank = row.Rank; n.BestRankAt = tabKey; }
        if (n.Surnames.Count < 10 && !n.Surnames.Contains(surname)) n.Surnames.Add(surname);
        var gender = GenderOf(row.Input);
        n.ByGender[gender] = n.ByGender.GetValueOrDefault(gender) + 1;
        if (!string.IsNullOrEmpty(row.Hanja))
        {
            (int Count, string? Meaning, int Order) h = n.Hanja.TryGetValue(row.Hanja, out var hv) ? hv : (0, row.Meaning, n.Hanja.Count);
            n.Hanja[row.Hanja] = (h.Count + 1, h.Meaning ?? row.Meaning, h.Order);
        }
        if (!string.IsNullOrWhiteSpace(row.Meaning))
        {
            (int Count, int Order) m = n.Meanings.TryGetValue(row.Meaning, out var mv) ? mv : (0, n.Meanings.Count);
            n.Meanings[row.Meaning] = (m.Count + 1, m.Order);
        }

        if (!fulls.TryGetValue(row.FullName, out var f)) fulls[row.FullName] = f = new FullAgg { Surname = surname, Name = row.Name };
        f.Count++;
        f.ByTab[tabKey] = f.ByTab.GetValueOrDefault(tabKey) + 1;
        if (row.Rank > 0 && row.Rank < f.BestRank) { f.BestRank = row.Rank; f.BestRankAt = tabKey; }
    }

    /// <summary>한 줄에 한 항목인 JSON 객체 — grep·줄 단위로 읽기 쉽고 전체로도 유효한 JSON</summary>
    private static void WriteIndex(string path, IEnumerable<(string Key, object Value)> items)
    {
        using var w = NewWriter(path);
        w.WriteLine("{");
        var first = true;
        foreach (var (key, value) in items)
        {
            if (!first) w.WriteLine(",");
            first = false;
            w.Write("  ");
            w.Write(JsonSerializer.Serialize(key, Json));
            w.Write(": ");
            w.Write(JsonSerializer.Serialize(value, Json));
        }
        if (!first) w.WriteLine();
        w.WriteLine("}");
    }

    // ── 컨트롤러 부르기 ────────────────────────────────────────────────────────────

    private static async Task<(object? Value, string? Error)> Recommend<T>(IServiceProvider sp, Func<RecommendationsController, Task<ActionResult<T>>> call) =>
        Unwrap(await call(ActivatorUtilities.CreateInstance<RecommendationsController>(sp)));

    private static (object? Value, string? Error) Unwrap<T>(ActionResult<T> result)
    {
        if (result.Result is OkObjectResult ok) return (ok.Value, null);
        if (result.Result is ObjectResult obj)
        {
            var message = obj.Value?.GetType().GetProperty("error")?.GetValue(obj.Value) as string ?? obj.Value?.ToString();
            return (null, $"HTTP {obj.StatusCode}: {message}");
        }
        if (result.Result != null) return (null, result.Result.GetType().Name);
        return (result.Value, null);
    }

    private static Dictionary<string, object?> In(params (string Key, object? Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);

    // ── 격자 ───────────────────────────────────────────────────────────────────────

    private static List<EngineSpec> BuildSpecs(bool quick)
    {
        var common10 = CommonSurnames.Take(10).ToArray();
        var common5 = CommonSurnames.Take(5).ToArray();
        var specs = new List<EngineSpec>();

        // smart — /search 기본 꼴(Include* 셋 켬, 쌍둥이 끔, 부모·영어 이름·필수 글자 없음)
        {
            var jobs = new List<Job>();
            void Add(string s, string g, string d, string t) => jobs.Add(new Job
            {
                Index = jobs.Count,
                Input = In(("lastName", s), ("birthDate", d), ("gender", g), ("tone", t)),
                Run = sp => Recommend(sp, c => c.GenerateSmartRecommendations(new SmartRecommendationRequestDto
                {
                    LastName = s, BirthDate = d, Gender = g, Tone = t,
                })),
            });
            foreach (var s in AllSurnames) foreach (var g in Genders) foreach (var d in new[] { BirthDate, SecondBirthDate }) Add(s, g, d, "neutral");
            foreach (var s in common10) foreach (var g in Genders) foreach (var d in new[] { BirthDate, SecondBirthDate }) foreach (var t in new[] { "soft", "strong" }) Add(s, g, d, t);
            specs.Add(new EngineSpec
            {
                Name = "smart", Endpoint = "POST /api/v1/recommendations/smart",
                Grid = "모든 성 89 × 성별 3 × 생년월일 2(2025-03-02·2026-01-20) × 톤 neutral + 흔한 성 10 × 성별 3 × 생년월일 2 × 톤 soft·strong",
                Jobs = jobs, Flatten = FlattenSmart,
            });
        }

        // twin
        {
            var jobs = new List<Job>();
            void Add(string s, string g, int children, string tone = "neutral") => jobs.Add(new Job
            {
                Index = jobs.Count,
                Input = In(("lastName", s), ("birthDate", BirthDate), ("gender", g), ("tone", tone), ("childCount", children)),
                Run = async sp =>
                {
                    var controller = ActivatorUtilities.CreateInstance<TwinNameController>(sp);
                    return Unwrap(await controller.GenerateTwinNames(new TwinNameRequestDto
                    {
                        LastName = s, BirthDate = BirthDate, Gender = g, Tone = tone, ChildCount = children,
                    }));
                },
            });
            foreach (var s in AllSurnames) foreach (var g in Genders) Add(s, g, 2);
            foreach (var s in common10) foreach (var g in Genders) Add(s, g, 3);
            // 톤 요청 경로(2026-12-01 반박 검토 — 이 격자가 neutral 뿐이라 soft·strong 의 후보 손실을 잰 적이 없었다)
            foreach (var tone in new[] { "soft", "strong" }) foreach (var s in common10) foreach (var g in Genders) Add(s, g, 2, tone);
            specs.Add(new EngineSpec
            {
                Name = "twin", Endpoint = "POST /api/v1/twin-names",
                Grid = "모든 성 89 × 성별 3 × 자녀 2 + 흔한 성 10 × 성별 3 × 자녀 3(톤 neutral) + 흔한 성 10 × 성별 3 × 자녀 2 × 톤 soft·strong, 생년월일 2025-03-02",
                Jobs = jobs, Flatten = FlattenTwin,
            });
        }

        // required-char
        {
            var syllables = CommonNameSyllables();
            var jobs = new List<Job>();
            void Add(string s, string? ch, string? hanja, string pos, string g) => jobs.Add(new Job
            {
                Index = jobs.Count,
                Input = In(("lastName", s), ("requiredChar", ch), ("requiredHanja", hanja), ("position", pos), ("birthDate", BirthDate), ("gender", g), ("tone", "neutral")),
                Run = sp => Recommend(sp, c => c.GenerateRequiredCharNames(new RequiredCharRequest
                {
                    LastName = s, RequiredChar = ch ?? "", RequiredHanja = hanja, Position = pos, BirthDate = BirthDate, Gender = g, Tone = "neutral",
                })),
            });
            var positions = new[] { "first", "last", "any" };
            foreach (var s in new[] { "김", "이", "박", "최", "허", "남궁" })
            {
                foreach (var ch in syllables) foreach (var pos in positions) foreach (var g in Genders) Add(s, ch, null, pos, g);
                foreach (var h in GenerationHanja) foreach (var pos in positions) foreach (var g in Genders) Add(s, null, h, pos, g);
            }
            var spec = new EngineSpec
            {
                Name = "required-char", Endpoint = "POST /api/v1/recommendations/required-char",
                Grid = $"성 김·이·박·최·허·남궁 × (흔한 음절 {syllables.Count}개 — 출생 통계 첫 자리 상위 {SyllableTopN} ∪ 끝 자리 상위 {SyllableTopN}, 한글 음절만, 첫+끝 합계 순 " +
                       $"+ 항렬자 한자 {GenerationHanja.Length}자(글자 칸 없이)) × 위치 first·last·any × 성별 3, 생년월일 2025-03-02·톤 neutral",
                Jobs = jobs, Flatten = FlattenRequiredChar,
            };
            spec.Notes.Add($"줄이지 않음 — 여섯 성 모두 음절 {syllables.Count}개 전부 + 항렬자 {GenerationHanja.Length}자(지시의 '김 전부·나머지 상위 40'은 너무 많을 때의 대안이라 쓰지 않았다). " +
                           $"탭 = 요청 위치(first·last·any), 후보가 실제로 놓인 자리는 dto.position. 음절 순서: {string.Join("", syllables)}");
            specs.Add(spec);
        }

        // rare-surname
        {
            var jobs = new List<Job>();
            foreach (var s in RareSurnames.Concat(common5))
                foreach (var g in Genders)
                    foreach (var time in new[] { null, "09:30" })
                        jobs.Add(new Job
                        {
                            Index = jobs.Count,
                            Input = In(("lastName", s), ("birthDate", BirthDate), ("birthTime", time), ("gender", g), ("tone", "neutral"), ("count", 20)),
                            Run = sp => Recommend(sp, c => c.GenerateRareSurnameNames(new RareSurnameRequestDto
                            {
                                LastName = s, BirthDate = BirthDate, BirthTime = time, Gender = g, Tone = "neutral", Count = 20,
                            })),
                        });
            specs.Add(new EngineSpec
            {
                Name = "rare-surname", Endpoint = "POST /api/v1/recommendations/rare-surname",
                Grid = "희귀·복성 24 + 흔한 성 5(김·이·박·최·정) × 성별 3 × 출생 시각 없음·09:30, 생년월일 2025-03-02·톤 neutral·개수 20(화면 최대)",
                Jobs = jobs, Flatten = FlattenRareSurname,
            });
        }

        // parent-based
        {
            var jobs = new List<Job>();
            void Add(string s, string? fs, string? fn, string? ms, string? mn, string? kw, string g) => jobs.Add(new Job
            {
                Index = jobs.Count,
                Input = In(("lastName", s), ("fatherSurname", fs), ("fatherName", fn), ("motherSurname", ms), ("motherName", mn), ("storyKeyword", kw),
                    ("birthDate", BirthDate), ("gender", g), ("tone", "neutral")),
                Run = sp => Recommend(sp, c => c.GenerateParentBasedNames(new ParentBasedRequestDto
                {
                    LastName = s, FatherSurname = fs, FatherName = fn, MotherSurname = ms, MotherName = mn, StoryKeyword = kw,
                    BirthDate = BirthDate, Gender = g, Tone = "neutral",
                })),
            });
            var surnames = new[] { "김", "이", "박", "허" };
            foreach (var s in surnames)
            {
                for (var p = 0; p < ParentPairs.Length; p++)
                {
                    var mother = MotherSurnames[p] == s ? MotherSurnames[(p + 1) % MotherSurnames.Length] : MotherSurnames[p];
                    foreach (var kw in ParentKeywords) foreach (var g in Genders) Add(s, s, ParentPairs[p].Father, mother, ParentPairs[p].Mother, kw, g);
                }
                foreach (var kw in ParentKeywords.Where(k => k != null)) foreach (var g in Genders) Add(s, null, null, null, null, kw, g);
            }
            specs.Add(new EngineSpec
            {
                Name = "parent-based", Endpoint = "POST /api/v1/recommendations/parent-based",
                Grid = "성 김·이·박·허 × 부모 이름 지어낸 짝 6(민수/지영·성호/은정·재훈/수진·영수/미경·동현/혜진·준호/선영 — 아버지 성 = 아이 성, 어머니 성 이·박·최·정·강·윤 중 아이 성과 다른 것) × " +
                       "키워드 9(없음·사랑·희망·빛·바다·별·숲·지혜·'사랑, 희망, 빛') × 성별 3 + 부모 없이 키워드만 8 × 성별 3, 생년월일 2025-03-02·톤 neutral",
                Jobs = jobs, Flatten = FlattenParent,
            });
        }

        // dual-name
        {
            var jobs = new List<Job>();
            foreach (var s in new[] { "김", "이", "박", "최", "허" })
                foreach (var en in EnglishNames)
                    foreach (var g in Genders)
                        jobs.Add(new Job
                        {
                            Index = jobs.Count,
                            Input = In(("lastName", s), ("preferredEnglishName", en), ("birthDate", BirthDate), ("gender", g), ("tone", "neutral")),
                            Run = sp => Recommend(sp, c => c.GenerateDualNames(new DualNameRequestDto
                            {
                                LastName = s, PreferredEnglishName = en, BirthDate = BirthDate, Gender = g, Tone = "neutral",
                            })),
                        });
            specs.Add(new EngineSpec
            {
                Name = "dual-name", Endpoint = "POST /api/v1/recommendations/dual-name",
                Grid = "성 김·이·박·최·허 × 영어 이름 15(없음·Leo·Emma·Noah·Mia·Olivia·Liam·Lucas·Ella·Ian·Aiden·Chloe·Sophia·Daniel·Grace) × 성별 3, 생년월일 2025-03-02·톤 neutral",
                Jobs = jobs, Flatten = FlattenDual,
            });
        }

        // three-syllable
        {
            var jobs = new List<Job>();
            foreach (var s in AllSurnames)
                foreach (var g in Genders)
                    foreach (var type in new[] { "pure-korean", "hanja", "mixed" })
                        jobs.Add(new Job
                        {
                            Index = jobs.Count,
                            Input = In(("lastName", s), ("gender", g), ("tone", "neutral"), ("nameType", type), ("count", 30)),
                            Run = sp => Recommend(sp, c => c.GenerateThreeSyllableNames(new ThreeSyllableRequestDto
                            {
                                LastName = s, Gender = g, Tone = "neutral", NameType = type, Count = 30,
                            })),
                        });
            specs.Add(new EngineSpec
            {
                Name = "three-syllable", Endpoint = "POST /api/v1/recommendations/three-syllable",
                Grid = "모든 성 89 × 성별 3 × 유형 pure-korean·hanja·mixed, 톤 neutral·개수 30(화면 최대)",
                Jobs = jobs, Flatten = FlattenThree,
            });
        }

        // pure-korean
        {
            var jobs = new List<Job>();
            foreach (var s in AllSurnames)
                foreach (var g in Genders)
                    jobs.Add(new Job
                    {
                        Index = jobs.Count,
                        Input = In(("lastName", s), ("gender", g), ("tone", "neutral"), ("count", 30)),
                        Run = sp => Recommend(sp, c => c.GeneratePureKoreanNames(new PureKoreanRequestDto
                        {
                            LastName = s, Gender = g, Tone = "neutral", Count = 30,
                        })),
                    });
            specs.Add(new EngineSpec
            {
                Name = "pure-korean", Endpoint = "POST /api/v1/recommendations/pure-korean",
                Grid = "모든 성 89 × 성별 3, 톤 neutral·개수 30(화면 최대)",
                Jobs = jobs, Flatten = FlattenPure,
            });
        }

        // creative
        {
            var jobs = new List<Job>();
            foreach (var s in AllSurnames)
                foreach (var g in Genders)
                    jobs.Add(new Job
                    {
                        Index = jobs.Count,
                        Input = In(("lastName", s), ("gender", g), ("tone", "neutral"), ("count", 30)),
                        Run = sp => Recommend(sp, c => c.GenerateCreativeNames(new CreativeNamingRequestDto
                        {
                            LastName = s, Gender = g, Tone = "neutral", Count = 30,
                        })),
                    });
            specs.Add(new EngineSpec
            {
                Name = "creative", Endpoint = "POST /api/v1/recommendations/creative",
                Grid = "모든 성 89 × 성별 3, 톤 neutral·개수 30(화면 최대)",
                Jobs = jobs, Flatten = FlattenCreative,
            });
        }

        if (quick)
        {
            foreach (var spec in specs)
            {
                var before = spec.Jobs.Count;
                spec.Jobs = spec.Jobs.Where((_, i) => i % 10 == 0)
                    .Select((j, i) => new Job { Index = i, Input = j.Input, Run = j.Run }).ToList();
                spec.Notes.Add($"--quick: 격자 {before:N0}개 중 10번째마다 하나 → {spec.Jobs.Count:N0}개");
            }
        }
        return specs;
    }

    /// <summary>이름에 흔한 음절 — 출생 통계(data/name-gender-stats.json) 첫 자리 상위 N ∪ 끝 자리 상위 N(한글 음절만), 첫+끝 합계 내림차순(같으면 코드포인트 순)</summary>
    private static List<string> CommonNameSyllables()
    {
        var path = new[] { Path.Combine("data", "name-gender-stats.json"), Path.Combine(AppContext.BaseDirectory, "data", "name-gender-stats.json") }
            .FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("data/name-gender-stats.json 을 찾지 못했습니다(저장소 루트에서 돌릴 것)");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Dictionary<string, long> Section(string key) => doc.RootElement.GetProperty(key).EnumerateObject()
            .Where(p => p.Name.Length == 1 && p.Name[0] >= '가' && p.Name[0] <= '힣')
            .ToDictionary(p => p.Name, p => p.Value.GetProperty("m").GetInt64() + p.Value.GetProperty("f").GetInt64(), StringComparer.Ordinal);
        var first = Section("firstSyllable");
        var last = Section("lastSyllable");
        IEnumerable<string> Top(Dictionary<string, long> d) =>
            d.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(SyllableTopN).Select(kv => kv.Key);
        return Top(first).Union(Top(last))
            .OrderByDescending(s => first.GetValueOrDefault(s) + last.GetValueOrDefault(s)).ThenBy(s => s, StringComparer.Ordinal)
            .ToList();
    }

    // ── 응답 → 줄 ──────────────────────────────────────────────────────────────────

    private static List<Row> FlattenSmart(Dictionary<string, object?> input, object value)
    {
        var r = (SmartRecommendationResponseDto)value;
        var rows = new List<Row>();
        foreach (var cat in r.Categories)
        {
            for (var i = 0; i < cat.Names.Count; i++)
            {
                var n = cat.Names[i];
                var cautions = new List<string>();
                if (!string.IsNullOrEmpty(n.GenderNote)) cautions.Add($"성별: {n.GenderNote}");
                cautions.AddRange(n.PhonologyNotes.Select(p => $"음운: {p.Message}"));
                rows.Add(new Row
                {
                    Tab = cat.Type, Rank = i + 1, Name = n.Name, FullName = n.FullName, Hanja = n.Hanja,
                    Meaning = n.Meaning, Score = n.Score, Reasons = n.Reasons, Cautions = cautions,
                    Ctx = new Dictionary<string, object?>
                    {
                        ["label"] = cat.Label,
                        ["isTopPick"] = r.TopPick != null && ReferenceEquals(r.TopPick.Candidate, n),
                        ["isRareSurname"] = r.IsRareSurname,
                        ["rarityLevel"] = r.RarityLevel,
                    },
                    Dto = n,
                });
            }
        }
        return rows;
    }

    private static List<Row> FlattenTwin(Dictionary<string, object?> input, object value)
    {
        var r = (TwinNameResponseDto)value;
        var surname = SurnameOf(input);
        var rows = new List<Row>();
        for (var si = 0; si < r.NameSets.Count; si++)
        {
            var set = r.NameSets[si];
            for (var ni = 0; ni < set.Names.Count; ni++)
            {
                var n = set.Names[ni];
                rows.Add(new Row
                {
                    Tab = set.Theme, Rank = si + 1, Name = n.Name, FullName = surname + n.Name, Score = n.FinalScore, Reasons = n.Reasons,
                    Ctx = new Dictionary<string, object?>
                    {
                        ["set"] = si + 1,
                        ["position"] = ni + 1,
                        ["siblings"] = set.Names.Where((_, j) => j != ni).Select(x => x.Name).ToList(),
                        ["themeDescription"] = set.ThemeDescription,
                        ["coherenceScore"] = set.CoherenceScore,
                    },
                    Dto = n,
                });
            }
        }
        return rows;
    }

    private static List<Row> FlattenRequiredChar(Dictionary<string, object?> input, object value)
    {
        var list = (List<RequiredCharCandidate>)value;
        var surname = SurnameOf(input);
        var requested = input.TryGetValue("position", out var p) ? p as string ?? "" : "";
        // 탭 = 요청 위치(any 요청도 any 로 모은다). 응답에 이름 전체의 한자가 없어(음절별 후보 hanjaOptions·항렬자 fixedHanja 뿐) hanja 칸은 비운다
        return list.Select((c, i) => new Row
        {
            Tab = requested, Rank = i + 1, Name = c.Name, FullName = surname + c.Name,
            Meaning = c.Meaning,
            Cautions = c.PhonologyNotes.Select(p => $"음운: {p.Message}").ToList(), // 2026-12-08 결정 10-1
            // ctx 없음 — 후보가 놓인 자리(position)·항렬자(fixedHanja)·음절별 한자 후보(hanjaOptions)는 dto 에 그대로 있다(41만 줄이라 겹쳐 싣지 않는다)
            Dto = c,
        }).ToList();
    }

    private static List<Row> FlattenRareSurname(Dictionary<string, object?> input, object value)
    {
        var r = (RareSurnameResponseDto)value;
        return r.Candidates.Select((c, i) => new Row
        {
            Tab = "rare-surname", Rank = i + 1, Name = c.Name, FullName = c.FullName, Hanja = c.Hanja,
            Meaning = string.Join(" · ", c.HanjaOptionsBySyllable.Select(s => s.Options.FirstOrDefault()?.Gloss).Where(g => !string.IsNullOrEmpty(g))),
            Score = c.FinalScore,
            Reasons = new[] { $"성씨와의 발음 조화 {c.HarmonyScore}점" }
                .Concat(c.HarmonyReason.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToList(),
            Cautions = c.PhonologyNotes.Select(p => $"음운: {p.Message}").ToList(), // 2026-12-08 결정 10-1 — 이름 안만
            Ctx = new Dictionary<string, object?>
            {
                ["isRareSurname"] = r.IsRareSurname,
                ["rarityLevel"] = r.RarityLevel,
                ["phoneticAnalysis"] = i == 0 ? r.PhoneticAnalysis : null, // 응답 하나에 한 번 — 1위 줄에만
            },
            Dto = c,
        }).ToList();
    }

    private static List<Row> FlattenParent(Dictionary<string, object?> input, object value)
    {
        var list = (List<ParentBasedNameCandidate>)value;
        var surname = SurnameOf(input);
        return list.Select((c, i) => new Row
        {
            Tab = c.NamingModel, Rank = i + 1, Name = c.Name, FullName = surname + c.Name, Hanja = c.Hanja, Meaning = c.Description,
            Ctx = new Dictionary<string, object?> { ["label"] = c.NamingLabel, ["nameType"] = c.NameType },
            Dto = c,
        }).ToList();
    }

    private static List<Row> FlattenDual(Dictionary<string, object?> input, object value)
    {
        var list = (List<DualNameCandidate>)value;
        var surname = SurnameOf(input);
        return list.Select((c, i) => new Row
        {
            Tab = "dual-name", Rank = i + 1, Name = c.KoreanName, FullName = surname + c.KoreanName, Hanja = string.Concat(c.HanjaCharacters),
            Meaning = c.HanjaMeaning,
            Ctx = new Dictionary<string, object?> { ["english"] = c.EnglishEquivalent },
            Dto = c,
        }).ToList();
    }

    private static List<Row> FlattenThree(Dictionary<string, object?> input, object value)
    {
        var list = (List<ThreeSyllableCandidate>)value;
        var type = input.TryGetValue("nameType", out var t) ? t as string ?? "" : "";
        return list.Select((c, i) => new Row
        {
            Tab = type, Rank = i + 1, Name = c.Name, FullName = c.FullName, Meaning = c.Meaning, Score = c.PronunciationScore,
            Cautions = c.PhonologyNotes.Select(p => $"음운: {p.Message}").ToList(),
            Ctx = new Dictionary<string, object?> { ["nameType"] = c.NameType, ["components"] = c.Components },
            Dto = c,
        }).ToList();
    }

    private static List<Row> FlattenPure(Dictionary<string, object?> input, object value)
    {
        var r = (PureKoreanResponseDto)value;
        return r.Candidates.Select((c, i) => new Row
        {
            Tab = "pure-korean", Rank = i + 1, Name = c.Name, FullName = c.FullName, Meaning = c.Meaning, Score = c.PronunciationScore,
            Cautions = c.PhonologyNotes.Select(p => $"음운: {p.Message}").ToList(), // 2026-12-08 결정 10-1
            Ctx = new Dictionary<string, object?> { ["origin"] = c.Origin, ["genderFit"] = c.GenderFit, ["toneFit"] = c.ToneFit },
            Dto = c,
        }).ToList();
    }

    private static List<Row> FlattenCreative(Dictionary<string, object?> input, object value)
    {
        var list = (List<CreativeNameCandidate>)value;
        return list.Select((c, i) => new Row
        {
            Tab = "creative", Rank = i + 1, Name = c.Name, FullName = c.FullName, Meaning = c.Meaning, Score = Math.Round(c.CreativityScore, 1),
            Cautions = c.PhonologyNotes.Select(p => $"음운: {p.Message}").ToList(), // 2026-12-08 결정 10-1
            Ctx = new Dictionary<string, object?> { ["concept"] = c.Concept, ["surnameConnection"] = c.SurnameConnection, ["story"] = c.Story },
            Dto = c,
        }).ToList();
    }
}

/// <summary>dump-gen 의 사용량 대역 — 아무것도 기록하지 않는다(DB 없음)</summary>
public sealed class NoUsageTracker : IUsageTracker
{
    public Task TrackAsync(string eventType, string key) => Task.CompletedTask;
}

/// <summary>dump-gen 이 경고 이상 로그를 모은다 — 엔진 한 갈래 실패('스마트 추천 카테고리 실패')처럼 응답만 보면 안 보이는 것을 summary 에 적는다</summary>
public sealed class CollectingLoggerProvider : ILoggerProvider
{
    public sealed record Entry(LogLevel Level, string Category, string Message, string? Exception, string? Context);

    /// <summary>지금 호출의 이름표(엔진#번호 입력) — 비동기 흐름을 따라간다</summary>
    public static readonly AsyncLocal<string?> Context = new();

    private ConcurrentQueue<Entry> _entries = new();

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void Clear() => _entries = new ConcurrentQueue<Entry>();

    public List<Entry> Drain()
    {
        var list = _entries.ToList();
        Clear();
        return list;
    }

    public void Dispose() { }

    private sealed class Logger(CollectingLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var ex = exception == null ? null : $"{exception.GetType().Name}: {exception.Message}";
            owner._entries.Enqueue(new Entry(logLevel, category, formatter(state, exception), ex, Context.Value));
        }
    }
}
