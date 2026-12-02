using NameForm.Application.Engines.Data;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 대표 훈 오버라이드(hanja-gloss-overrides.json + ReorderGloss) 회귀 테스트.
/// 소비처(CleanGloss/BuildCardMeaning/firstGloss)는 첫 훈만 취하므로
/// Meaning의 첫 토큰이 통용 대표 훈인지가 표시 품질의 계약이다.
/// </summary>
public class HanjaGlossOverrideTests
{
    [Fact]
    public void ReorderGloss_ExistingGloss_MovesToFront()
    {
        var result = HanjaData.ReorderGloss("불탈 연/그럴 연", "그럴 연");
        Assert.Equal("그럴 연, 불탈 연", result);
    }

    [Fact]
    public void ReorderGloss_NewGloss_PrependsAndPreservesAll()
    {
        var result = HanjaData.ReorderGloss("제비쑥 위, 답답할 울", "우거질 울");
        Assert.Equal("우거질 울, 제비쑥 위, 답답할 울", result);
    }

    [Fact]
    public void ReorderGloss_Idempotent()
    {
        var once = HanjaData.ReorderGloss("불탈 연/그럴 연", "그럴 연");
        var twice = HanjaData.ReorderGloss(once, "그럴 연");
        Assert.Equal(once, twice);
    }

    [Fact]
    public void ReorderGloss_CommaAndMiddleDotDelimiters()
    {
        Assert.Equal("주인 주, 임금 주", HanjaData.ReorderGloss("임금 주, 주인 주", "주인 주"));
        Assert.Equal("기쁠 태, 바꿀 태, 날카로울 예",
            HanjaData.ReorderGloss("바꿀 태 · 기쁠 태 · 날카로울 예", "기쁠 태"));
    }

    [Fact]
    public void ReorderGloss_EmptyMeaning_ReturnsPreferred()
    {
        Assert.Equal("그럴 연", HanjaData.ReorderGloss("", "그럴 연"));
    }

    [Fact]
    public void Override_Yeon_FirstGlossIsTongyong_OriginalPreserved()
    {
        // 然: 사전 원문 "불탈 연/그럴 연" → 오버라이드로 "그럴 연"이 첫 훈, 원 훈 보존
        var info = HanjaData.FindByCharacter("然");
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal("그럴 연", first);
        Assert.Contains("불탈", info.Meaning);
    }

    [Theory]
    [InlineData("潤", "윤택할 윤", "불을 윤")] // 원문 첫 훈 '불을'(붇다) — 서윤·하윤 1순위 카드에 '불을 윤'으로 보였다(감사 ND-1)
    [InlineData("荷", "연꽃 하", "멜 하")]     // 원문에 '연꽃' 훈이 없었다 — 하윤 荷潤 카드 '멜 하'에 뜻은 "연잎 같은"
    public void Override_RepresentativeGloss_2026_10_22(string ch, string expectedFirst, string preserved)
    {
        var info = HanjaData.FindByCharacter(ch);
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal(expectedFirst, first);
        Assert.Contains(preserved, info.Meaning); // 원 훈 보존
    }

    [Fact]
    public void Override_Ul_NewGlossInserted()
    {
        // 蔚: 원문에 없던 통용 훈 "우거질 울"을 신규 삽입, 기존 훈 보존
        var info = HanjaData.FindByCharacter("蔚");
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal("우거질 울", first);
        Assert.Contains("제비쑥", info.Meaning);
    }

    [Fact]
    public void Override_Sang_2026_10_27()
    {
        // 尙: 원문 훈은 '오히려 상' 하나 — 성별 표 전면 적용 뒤 1순위 47명(규상·기상·상구 …)에 '오히려 상'으로 보여 통용 훈 '숭상할 상'을 앞에 삽입
        var info = HanjaData.FindByCharacter("\u5C19");
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal("숭상할 상", first);
        Assert.Contains("오히려 상", info.Meaning);
    }

    [Theory]
    // 2026-12-01 이름 품질 묶음 — 사전에 있는 훈을 앞으로(尙·潤 선례). 옛 첫 훈은 그대로 남는다.
    [InlineData("允", "진실로 윤", "맏 윤")]   // 允: 지윤·아윤·가윤 1순위, 쌍둥이 두 아이 모두 允(맏이 둘)
    [InlineData("兌", "기쁠 태", "바꿀 태")]   // 兌: 태윤·태희·태양 1순위, 김 Top Pick 태유 兌由
    [InlineData("原", "근원 원", "언덕 원")]   // 原: 여원·려원 1순위, Top Pick 原珠·原周
    public void Override_RepresentativeGloss_2026_12_01(string ch, string expectedFirst, string preserved)
    {
        var info = HanjaData.FindByCharacter(ch);
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal(expectedFirst, first);
        Assert.Contains(preserved, info.Meaning);
        // 이름 음절의 훈(GlossForReading)도 새 대표 훈 — 카드·의미 메모·뜻 줄이 쓰는 값
        Assert.Equal(expectedFirst, HanjaData.GlossForReading(info.Meaning, expectedFirst[^1].ToString()));
    }

    [Theory]
    // 2026-12-02 사용자 결정('추천대로' — 12/01 결정 대기 8번): 사전에 없는 훈을 앞에 넣는다(蘇 '되살아날 소'·尙 '숭상할 상' 선례).
    // 사전 원문 첫 훈은 그대로 남는다. 옛 첫 훈으로 쓴 조합 뜻·대표 뜻·서사는 같은 날 손으로 고쳤다(至 '이르·닿·다다르' → '지극', 始 '비로소·비롯' → '처음').
    [InlineData("至", "지극할 지", "이를 지")]  // 至: 사전 '이를 지, 덜렁대는 모양 질' — 지민 至民(부모 뜻 잇기 '이를 지 · 백성 민')·지성·현지·지율 1순위
    [InlineData("始", "처음 시", "비로소 시")]  // 始: 사전 '비로소 시'(부사 훈) 하나 — 시우·시윤·시현·시은 1순위, 희귀 성씨 현시민 始民
    public void Override_RepresentativeGloss_2026_12_02_NewGloss(string ch, string expectedFirst, string preserved)
    {
        var info = HanjaData.FindByCharacter(ch);
        Assert.NotNull(info);
        var first = info!.Meaning.Split(',', '/', ';', '·')[0].Trim();
        Assert.Equal(expectedFirst, first);
        Assert.Contains(preserved, info.Meaning);
        Assert.Equal(expectedFirst, HanjaData.GlossForReading(info.Meaning, expectedFirst[^1].ToString()));
    }

    // 2026-12-02 至·始 대표 훈 뒤 손질의 회귀 — 옛 첫 훈 결.
    // 至 '이를'은 다다르다·나아가다·오다·(어디까지) 이르다 — 이르·닿·다다르·미치·향해·나아가·나가는·찾아오·멀리까지·끝까지, 그리고 至 몫을 '뜻을 이루다'로 읽은 문장
    // (이루 — 成 '이룰'이 든 쌍은 그 글자의 훈이라 뺀다). 검토 지적(12/02): 처음 목록은 앞의 여섯뿐이라 曉至 '…나아가는'·慶至 '…찾아오는'·至山 '…향해 나아가는'이 남았다.
    private static readonly System.Text.RegularExpressions.Regex OldZhiWording =
        new("이르|이른|닿|다다르|다다른|미치|향해|나아가|나가는|찾아오|멀리까지|끝까지");
    // 서사는 '나아가는 사람'이 흔한 맺음(5,253편 중 340)이라 넓은 목록을 쓰지 않는다 — 至 를 '이르다'로 읽은 꼴만. '이를'은 '깊이를'과 겹쳐 뺀다
    private static readonly System.Text.RegularExpressions.Regex OldZhiStoryWording =
        new("이르러|이르는|닿|다다|미치|향해|찾아오");
    private static readonly System.Text.RegularExpressions.Regex OldShiWording = new("비로소|비롯");
    // 至 몫을 智 '슬기'의 훈으로 빌린 문장(지민 '슬기롭고 민첩한' 등 — 12/02 손질). 1순위 조합에 슬기·앎 글자가 있으면 그 글자의 훈이다
    private static readonly System.Text.RegularExpressions.Regex BorrowedWisdomWording = new("슬기|지혜");
    private const string WisdomHanja = "智知慧睿叡哲";

    private static bool HasOldZhiWording(string key, string text) =>
        OldZhiWording.IsMatch(text) || (text.Contains("이루", StringComparison.Ordinal) && !key.Contains('成'));

    /// <summary>
    /// 조합 뜻(data/combo-meanings.json 전체, /name 에 안 보이는 쌍 포함)이 옛 첫 훈으로 쓴 결을 다시 갖지 않는다.
    /// 새 쌍을 지을 때도 카드에 보이는 대표 훈(지극할·처음)으로 쓴다.
    /// </summary>
    [Fact]
    public void ComboMeanings_ZhiShi_NoOldGlossWording()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "combo-meanings.json");
        var meanings = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
        var bad = meanings
            .Where(kv => (kv.Key.Contains('至') && HasOldZhiWording(kv.Key, kv.Value)) || (kv.Key.Contains('始') && OldShiWording.IsMatch(kv.Value)))
            .Select(kv => $"{kv.Key}: {kv.Value}")
            .ToList();
        Assert.True(meanings.Count(kv => kv.Key.Contains('至')) >= 100, "至 쌍 수가 비정상적으로 적다");
        Assert.True(bad.Count == 0, "옛 첫 훈 결이 남은 조합 뜻:\n" + string.Join("\n", bad));
    }

    /// <summary>
    /// 1순위 조합이 至·始 인 /name 이름의 대표 뜻·서사가 옛 첫 훈 결(위 목록)이나 智 의 훈을 빌린 '슬기·지혜'를 다시 갖지 않는다.
    /// name-seo.json(화면)과 원천 json 둘 다 본다 — data/creative-name-meanings.json(대표 뜻 41명 중 28명을 손으로 고침)·data/name-stories.json(서사 18명)은
    /// build_creative_meanings.py·build_name_stories.py 를 다시 돌리면 아무 경보 없이 옛 문장으로 돌아간다(검토 지적 12/02). 조합 뜻 폴백 13명은 위 조합 뜻 테스트가 지킨다.
    /// </summary>
    [Fact]
    public void NameSeo_ZhiShiTop1_MeanAndStory_NoOldGlossWording()
    {
        var creative = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "creative-name-meanings.json")))!;
        var stories = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "name-stories.json")))!;
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "frontend", "src", "data", "name-seo.json")));
        var bad = new List<string>();
        int zhiNames = 0, shiNames = 0;
        foreach (var rec in doc.RootElement.GetProperty("names").EnumerateObject())
        {
            if (!rec.Value.TryGetProperty("combos", out var combos) || combos.GetArrayLength() == 0) continue;
            var top = string.Concat(combos[0].EnumerateArray().Select(e => e.GetString()));
            bool zhi = top.Contains('至'), shi = top.Contains('始');
            if (!zhi && !shi) continue;
            if (zhi) zhiNames++;
            if (shi) shiNames++;
            string Field(string f) => rec.Value.TryGetProperty(f, out var v) ? v.GetString() ?? "" : "";
            var texts = new (string Source, string Text, bool IsStory)[]
            {
                ("name-seo mean", Field("mean"), false),
                ("name-seo story", Field("story"), true),
                ("creative-name-meanings", creative.GetValueOrDefault(rec.Name) ?? "", false),
                ("name-stories", stories.GetValueOrDefault(rec.Name) ?? "", true),
            };
            foreach (var (source, text, isStory) in texts)
            {
                if (text.Length == 0) continue;
                if (zhi && (isStory ? OldZhiStoryWording.IsMatch(text) : HasOldZhiWording(top, text)))
                    bad.Add($"{source} {rec.Name}({top}) 옛 '이를' 결: {text}");
                if (zhi && BorrowedWisdomWording.IsMatch(text) && top.IndexOfAny(WisdomHanja.ToCharArray()) < 0)
                    bad.Add($"{source} {rec.Name}({top}) 智 훈을 빌림: {text}");
                if (shi && OldShiWording.IsMatch(text))
                    bad.Add($"{source} {rec.Name}({top}) 옛 '비로소' 결: {text}");
            }
        }
        // 12/02 데이터: 1순위 至 47명·始 35명 — 조합이 크게 바뀌어 이 수가 무너지면 테스트가 헛돈다
        Assert.True(zhiNames >= 30 && shiNames >= 20, $"1순위 至 {zhiNames}명·始 {shiNames}명 — 비정상적으로 적다");
        Assert.True(bad.Count == 0, $"옛 첫 훈 결이 남은 대표 뜻·서사 {bad.Count}건:\n" + string.Join("\n", bad));
    }

    private static string RepoRoot([System.Runtime.CompilerServices.CallerFilePath] string thisFile = "")
    {
        foreach (var start in new[] { Path.GetDirectoryName(thisFile), AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "NameForm.csproj"))) return dir.FullName;
        }
        throw new InvalidOperationException("저장소 루트(NameForm.csproj)를 찾지 못함");
    }
}
