using System.Collections.Concurrent;
using System.Text.Json;
using NameForm.Application.Engines.Data;

namespace NameForm.Tests;

/// <summary>
/// 관용구 로더 동시 첫 읽기 회귀(2026-12-11). 옛 <see cref="IdiomKeywordLoader.GetEntries"/> 는 빈 목록을 공유 필드에 먼저 넣고 파일을 읽어,
/// 시작 직후 함께 들어온 부모 키워드 요청이 관용구 0건을 받았다(스레드 24개 중 1~2개만 24건). DualNameEngineTests 의 영한 이름 지도 테스트와 같은 틀.
/// </summary>
public class IdiomKeywordLoaderRace1211Tests
{
    [Fact]
    public async Task ConcurrentLoadAfterReset_NeverYieldsEmptyList()
    {
        // 기대 개수는 로더가 아니라 파일 원문에서 센다
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "idiom_keywords.json")));
        var expected = file.RootElement.GetArrayLength();
        Assert.True(expected > 0, "idiom_keywords.json 이 비었다 — 이 테스트의 전제");

        for (int round = 0; round < 5; round++)
        {
            IdiomKeywordLoader.ResetCache();
            using var start = new ManualResetEventSlim(false);
            var wrong = new ConcurrentBag<int>();
            var tasks = Enumerable.Range(0, 32).Select(_ => Task.Run(() =>
            {
                start.Wait();
                var count = IdiomKeywordLoader.GetEntries().Count;
                if (count != expected) wrong.Add(count);
            })).ToArray();
            start.Set();
            await Task.WhenAll(tasks);
            Assert.True(wrong.IsEmpty, $"라운드 {round}: 덜 읽은 관용구 목록 관측(기대 {expected}) — {string.Join(", ", wrong.Take(5))}");
        }
    }
}
