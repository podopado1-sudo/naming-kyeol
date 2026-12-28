using System.Text;
using NameForm.Application.Engines;
using NameForm.Application.Engines.Data;
using NameForm.Application.Engines.Utils;
using Xunit;

namespace NameForm.Tests;

/// <summary>
/// 2026-12-28 상호 엔진 묶음 — 업종어 거절(라벨·접미어 빠짐, 거꾸로 걸리던 부분일치), 한 글자 키워드의 축, 상표·사전어 차단,
/// 넣은 말 카드의 결 이름과 뜻 문장, 로마자 이어 적기, 영문 카드의 읽기 되풀이, 라틴어 계열 문구. '담고 싶은 의미' 길이 막기도 여기.
/// </summary>
public class Company1228Tests
{
    private readonly CompanyNamingEngine _engine = new();

    public static IEnumerable<object[]> LabelAndSuffixWords() =>
        from p in CompanyNamingData.Industries.Values
        from w in p.Label.Split('·', StringSplitOptions.TrimEntries).Concat(p.Suffixes).Distinct()
        where w != "주식회사"
        select new object[] { p.Key, w };

    private Task<CompanyNamingResult> Run(string industry, string keyword, string tone = "modern", int count = 30) =>
        _engine.GenerateAsync(industry, new[] { keyword }, tone, "all", 0, count);

    // ---- 업종어 ----

    [Theory]
    [MemberData(nameof(LabelAndSuffixWords))]
    public async Task IndustryLabelAndSuffixWords_AreRefusedWithNotice(string industry, string word)
    {
        // '치과' → '치과샘 치과'가 식별력 만점 1위였다. 라벨·접미어는 모두 이름에 쓰지 않고 까닭을 말한다
        var r = await Run(industry, word);
        Assert.Contains(r.KeywordNotices, n => n.Contains($"'{word}'") && n.Contains("일반어예요"));
        Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("food", "김밥")]
    [InlineData("food", "맛있는김밥")] // CompanyGuide 가 나쁜 예로 드는 이름
    [InlineData("health", "내과")]
    [InlineData("law", "변호사")]
    [InlineData("finance", "보험")]
    [InlineData("edu", "수학")]
    [InlineData("bakery", "빵")]
    [InlineData("bakery", "식빵")]
    [InlineData("food", "맛")]
    [InlineData("cafe", "카")]
    [InlineData("beauty", "미")]
    [InlineData("pet", "펫샵")]
    [InlineData("retail", "북샵")]
    [InlineData("agri", "스마트팜")]
    [InlineData("cafe", "홈카페")]
    [InlineData("interior", "홈데코")]
    [InlineData("retail", "쇼핑몰")]
    [InlineData("it", "it")]
    [InlineData("retail", "키즈몰")]   // 세 글자부터는 끝의 '몰'·'룩'도 본다
    [InlineData("fashion", "데일리룩")]
    [InlineData("fashion", "룩북")]
    [InlineData("fashion", "스타일")] // 다른 업종에서는 '타일'의 예외지만 패션에서는 업종어
    [InlineData("interior", "타일스타일")]
    [InlineData("cafe", "티")]
    [InlineData("cafe", "홍차")]
    [InlineData("food", "순대")]
    [InlineData("pet", "미용")]
    [InlineData("culture", "사진")]
    [InlineData("consulting", "세무")]
    public async Task CommonIndustryWords_AreRefused(string industry, string word)
    {
        var r = await Run(industry, word);
        Assert.NotEmpty(r.KeywordNotices);
        Assert.Contains(r.KeywordNotices, n => n.Contains("이름에는 쓰지 않았어요"));
        Assert.DoesNotContain(r.Candidates, c => c.StyleLabel == "넣은 말 + 우리말");
    }

    [Theory]
    [InlineData("food", "집")]      // 맛집
    [InlineData("agri", "산")]      // 농산·수산
    [InlineData("finance", "산")]   // 자산
    [InlineData("pet", "물")]       // 동물
    [InlineData("it", "아이")]      // 아이티
    [InlineData("it", "터")]        // 데이터
    [InlineData("culture", "문")]   // 문화
    [InlineData("interior", "공")]  // 공간
    [InlineData("cafe", "빈티지")]  // 빈
    [InlineData("cafe", "다빈")]
    [InlineData("cafe", "빈집")]
    [InlineData("wellness", "다짐")] // 짐
    [InlineData("pet", "독서")]     // 독
    [InlineData("retail", "몰입")]  // 몰
    [InlineData("retail", "일몰")]
    [InlineData("culture", "자수정")]   // 업종어를 글자로만 품은 다른 낱말
    [InlineData("finance", "은행잎")]
    [InlineData("finance", "은행나무")]
    [InlineData("interior", "스타일")]
    [InlineData("interior", "홈런")]
    [InlineData("fashion", "한복판")]
    [InlineData("health", "한방울")]
    [InlineData("food", "한식구")]
    [InlineData("cafe", "원두막")]
    [InlineData("retail", "옷소매")]
    [InlineData("pet", "카펫")]
    [InlineData("it", "스크랩")]
    public async Task OrdinaryWords_AreNotCalledGeneric(string industry, string word)
    {
        foreach (var tone in CompanyNamingData.Tones.Keys)
        {
            var r = await Run(industry, word, tone);
            Assert.DoesNotContain(r.KeywordNotices, n => n.Contains("일반어예요"));
            // 안내에서만 풀면 같은 틀린 이유가 카드로 옮겨 간다('빈티지담' — "'빈'은(는) 카페 · 디저트 일반어예요", 식별력 -12)
            Assert.DoesNotContain(r.Candidates, c => c.Cautions.Any(x => x.Contains("일반어예요")));
        }
    }

    [Fact]
    public async Task AcceptedKeyword_IsNotPenalizedAsGeneric()
    {
        var r = await Run("cafe", "빈티지", count: 12);
        var card = Assert.Single(r.Candidates, c => c.Name.StartsWith("빈티지", StringComparison.Ordinal));
        Assert.Equal(25, card.Scores.Distinctiveness);
    }

    [Fact]
    public void NotIndustryWords_EachHidesARealIndustryWord()
    {
        // 업종어를 품지도 않는 낱말이 쌓이지 않게 — 예외마다 실제로 걸리는 업종이 있다
        var single = CompanyNamingData.OneSyllableAtStart.Concat(CompanyNamingData.OneSyllableAtEnd).Concat(CompanyNamingData.OneSyllableAtEndOfLong).ToHashSet();
        var words = CompanyNamingData.Industries.Values.SelectMany(p => p.RefusedKeywordWords).Where(w => w.Length >= 2 || single.Contains(w)).ToHashSet();
        Assert.All(CompanyNamingData.NotIndustryWords, w => Assert.Contains(words, g => w.Contains(g, StringComparison.Ordinal)));
        Assert.Equal(CompanyNamingData.NotIndustryWords.Length, CompanyNamingData.NotIndustryWords.Distinct().Count());
    }

    [Fact]
    public async Task ClicheNotice_NamesTheLongestWord()
    {
        foreach (var industry in new[] { "it", "retail" }) // 소매는 '마트'가 업종어이기도 하다
        {
            var r = await Run(industry, "스마트");
            var notice = Assert.Single(r.KeywordNotices);
            Assert.StartsWith("'스마트'는 상호에 매우 흔히", notice);
        }
    }

    [Fact]
    public void KeywordOnlyWords_DoNotChangeScoring()
    {
        // 키워드 판정용 목록이 후보 점수(식별력)로 새지 않는다 — 한 글자 말('미'·'차')이 새면 멀쩡한 조어가 깎인다
        foreach (var p in CompanyNamingData.Industries.Values)
        {
            Assert.Empty(p.GenericWords.Intersect(p.KeywordGenericWords));
            Assert.Subset(p.RefusedKeywordWords.ToHashSet(), p.GenericWords.ToHashSet());
        }
    }

    // ---- 한 글자 키워드의 축 ----

    [Fact]
    public async Task OneSyllableKeyword_DoesNotPullUnrelatedAxis()
    {
        // '달'이 '깨달음'에 걸려 카페·모던 1~3위가 모두 '슬기 · 앎'(노텐·멘타·루치다)이었다
        var moon = await Run("cafe", "달", count: 12);
        Assert.DoesNotContain(moon.Candidates.Take(5), c => c.Reasons.Any(x => x.Contains("슬기 · 앎")));
        Assert.Contains(moon.Candidates.Take(3), c => c.Reasons.Any(x => x.Contains("빛 · 밝음")));

        // '힘'(익힘)·'배'(배움)는 어느 축도 끌지 않는다 — 넣은 말 카드를 빼면 키워드 없을 때와 같은 차례다
        var plain = (await _engine.GenerateAsync("cafe", Array.Empty<string>(), "modern", "all", 0, 12)).Candidates.Select(c => c.Name).ToList();
        foreach (var kw in new[] { "힘", "배" })
        {
            var r = await Run("cafe", kw, count: 12);
            var rest = r.Candidates.Where(c => c.StyleLabel != "넣은 말 + 우리말").Select(c => c.Name).ToList();
            Assert.Equal(plain.Take(6), rest.Take(6));
        }
    }

    [Theory]
    [InlineData("물", "물 · 흐름")]
    [InlineData("숲", "초목 · 자람")]
    [InlineData("빛", "빛 · 밝음")]
    [InlineData("꽃", "초목 · 자람")]
    [InlineData("산", "터 · 뿌리")]
    [InlineData("별", "빛 · 밝음")]
    [InlineData("손", "손길 · 다듬음")]
    [InlineData("길", "연결 · 사이")]
    [InlineData("숨", "고요 · 여백")]
    public async Task OneSyllableKeyword_StillMovesItsOwnAxis(string keyword, string axisLabel)
    {
        int Count(CompanyNamingResult r) => r.Candidates.Count(c => c.Reasons.Any(x => x.Contains($"'{axisLabel}'")));
        var plain = await _engine.GenerateAsync("consulting", Array.Empty<string>(), "warm", "all", 0, 12);
        var keyed = await _engine.GenerateAsync("consulting", new[] { keyword }, "warm", "all", 0, 12);
        Assert.True(Count(keyed) > Count(plain), $"'{keyword}' → {axisLabel}: {Count(plain)} → {Count(keyed)}");
    }

    [Fact]
    public void OneSyllableKeywordAxes_PointToRealAxes()
    {
        foreach (var (word, axes) in CompanyNamingData.OneSyllableKeywordAxes)
        {
            Assert.Equal(1, word.Length);
            Assert.All(axes, a => Assert.True(CompanyNamingData.Axes.ContainsKey(a), $"{word}: {a}"));
        }
    }

    // ---- 차단·사전어 ----

    [Theory]
    [InlineData("담터")]
    [InlineData("그라티스")]
    [InlineData("노비스")]
    public void BlockedNames_1228_NeverGenerated(string name)
    {
        Assert.Contains(name, CompanyNamingData.BlockedNames);
        Assert.DoesNotContain(CompanyNamingEngine.EnumerateAllCandidates(), c => c.Name == name);
    }

    [Theory]
    [InlineData("interior", "자", "자결")]
    [InlineData("law", "사", "사채")]
    [InlineData("cafe", "흉", "흉터")]
    [InlineData("cafe", "험", "험담")]
    public async Task UnpleasantWordsFromKeyword_AreBlocked(string industry, string keyword, string word)
    {
        Assert.Contains(word, CompanyNamingData.BlockedNames);
        foreach (var tone in CompanyNamingData.Tones.Keys)
            Assert.DoesNotContain((await Run(industry, keyword, tone)).Candidates, c => c.Name == word);
    }

    [Fact]
    public void DamTeo_IsReachable_SoBlockingMatters()
    {
        Assert.Contains(CompanyNamingData.Axes["WARMTH"].Korean, k => k.Text == "담");
        Assert.Contains(CompanyNamingData.KoreanTailRoots, t => t.Root.Text == "터");
    }

    [Theory]
    [InlineData("food", "집", "집채")]
    [InlineData("agri", "산", "산채")]
    [InlineData("pet", "물", "물빛")]
    [InlineData("culture", "공", "공터")]
    [InlineData("cafe", "해", "해결")]
    [InlineData("interior", "수", "수채")]
    [InlineData("cafe", "고", "고결")]
    [InlineData("law", "부", "부채")]
    [InlineData("food", "농", "농담")]
    [InlineData("it", "센", "센터")]
    [InlineData("edu", "비", "비결")]
    public async Task DictionaryWordsFromKeyword_DoNotLeadTheList(string industry, string keyword, string word)
    {
        Assert.Contains(word, CompanyNamingData.BareCommonNouns);
        foreach (var tone in CompanyNamingData.Tones.Keys)
        {
            var r = await Run(industry, keyword, tone, 12);
            Assert.DoesNotContain(r.Candidates.Take(5), c => c.Name == word);
        }
    }

    // ---- 카드 문구 ----

    [Theory]
    [InlineData("cafe", "단비", "'단비'라는 말을 담아 ")]
    [InlineData("cafe", "로봇", "'로봇'이라는 말을 담아 ")]
    [InlineData("cafe", "바다", "'바다'라는 말을 담아 ")]
    [InlineData("cafe", "정성스러운", "'정성'이라는 말을 담아 ")]
    public async Task KeywordCard_LabelAndMeaning(string industry, string keyword, string start)
    {
        var r = await Run(industry, keyword, "warm");
        var cards = r.Candidates.Where(c => c.StyleLabel == "넣은 말 + 우리말").ToList();
        Assert.NotEmpty(cards);
        Assert.All(cards, c =>
        {
            Assert.StartsWith(start, c.Meaning);
            Assert.Equal("pure-korean", c.Style); // 결 배분·칩 색 코드는 그대로
        });
        Assert.DoesNotContain(r.Candidates, c => c.StyleLabel == "순우리말" && c.Name.StartsWith(cards[0].Parts[0].Symbol, StringComparison.Ordinal));
    }

    [Fact]
    public async Task EnglishCards_DoNotRepeatWholeNameAsRootReading()
    {
        var r = await _engine.GenerateAsync("cafe", Array.Empty<string>(), "modern", "english", 0, 30);
        Assert.NotEmpty(r.Candidates);
        Assert.All(r.Candidates, c =>
        {
            Assert.Equal("", c.Parts[0].Reading);
            Assert.StartsWith("라틴어 계열 어근 ", c.Reasons[0]); // dolce·lago(이탈리아어)·tecna 도 있어 '라틴 어근'이라 못 박지 않는다
        });
    }

    // ---- 로마자 ----

    [Theory]
    [InlineData("온담", "Ondam")]
    [InlineData("한결", "Hangyeol")]
    [InlineData("맺음담", "Maejeumdam")]
    [InlineData("이삭온", "Isagon")]
    [InlineData("매듭온", "Maedeubon")]
    [InlineData("새벽온", "Saebyeogon")]
    [InlineData("뜰우리", "Tteururi")]
    [InlineData("욱원", "Ugwon")]
    [InlineData("돋음담", "Dodeumdam")]
    [InlineData("옷온", "Oson")]
    [InlineData("밖온", "Bakkon")]
    [InlineData("숲온", "Supon")]
    [InlineData("꽃온", "Kkochon")]
    [InlineData("강온", "Gangon")]     // ㅇ 받침은 넘어가지 않는다
    [InlineData("좋은", "Joeun")]      // ㅎ 은 소리 나지 않는다
    [InlineData("값온", "Gapson")]     // 겹받침은 뒤 자음만
    [InlineData("해돋이", "Haedoji")]  // 구개음화
    [InlineData("별라", "Byeolla")]    // ㄹㄹ
    [InlineData("온림", "Onrim")]      // 자음동화는 하지 않는다
    [InlineData("A온", "Aon")]
    public void ToRoman_LinksFinalConsonantBeforeVowel(string hangul, string roman) =>
        Assert.Equal(roman, RomanizationUtils.ToRoman(hangul));

    // ---- 담고 싶은 의미 길이 ----

    // ---- 활용한 꼴 (2026-12-28 사용자 결정 — '맛있는담') ----

    [Theory]
    [InlineData("맛있는")]
    [InlineData("빛나는")]
    [InlineData("좋은")]
    [InlineData("맑은")]
    [InlineData("작은")]
    [InlineData("고운")]
    [InlineData("귀여운")]
    [InlineData("즐거운")]
    [InlineData("예쁜")]
    [InlineData("푸른")]
    [InlineData("하얀")]
    [InlineData("착한")]
    [InlineData("멋진")]
    [InlineData("힘찬")]
    [InlineData("눈부신")]
    [InlineData("재미있는")] // 네 글자 — 길다고 하지 않는다(줄여도 활용한 꼴이다)
    [InlineData("맛있다")]
    [InlineData("빛나다")]
    [InlineData("맛있게")]
    [InlineData("좋아요")]
    // 아래는 검토에서 빠져 있던 꼴 — 두 글자짜리는 '맑게담'·'느린담'·'좋아담'이 1위였다
    [InlineData("맑게")]
    [InlineData("좋게")]
    [InlineData("느린")]
    [InlineData("어린")]
    [InlineData("오랜")]
    [InlineData("찰진")]
    [InlineData("세련된")]
    [InlineData("재미난")]
    [InlineData("참고운")]
    [InlineData("꿈담은")]
    [InlineData("갓지은")]
    [InlineData("좋아")]
    [InlineData("예뻐요")]
    [InlineData("그리다")]
    [InlineData("맛있고")]
    [InlineData("포근히")]
    [InlineData("더착한")] // '더착온'이 1위였다 — '착한'은 거르면서 한 글자를 얹으면 '더착'을 어간으로 뗐다
    [InlineData("더편한")]
    [InlineData("참귀한")]
    public async Task InflectedKeyword_MakesNoName_AndSaysWhy(string word)
    {
        foreach (var (industry, style) in new[] { ("cafe", "all"), ("food", "korean"), ("beauty", "all"), ("culture", "hanja") })
        {
            var r = await _engine.GenerateAsync(industry, new[] { word }, "warm", style, 0, 30);
            Assert.NotEmpty(r.Candidates);
            Assert.DoesNotContain(r.Candidates, c => c.Name.Contains(word, StringComparison.Ordinal) || c.StyleLabel == "넣은 말 + 우리말");
            var notice = Assert.Single(r.KeywordNotices);
            Assert.StartsWith($"'{word}'", notice);
            Assert.Contains("그대로 붙이면 이름이 어색해져 넣지 않았어요.", notice);
        }
    }

    [Theory]
    [InlineData("행운")] // -운 ↔ 고운
    [InlineData("여운")]
    [InlineData("보은")] // -은 ↔ 작은
    [InlineData("은은")]
    [InlineData("무한")] // -한 ↔ 착한
    [InlineData("사진")] // -진 ↔ 멋진
    [InlineData("시간")] // -간 ↔ 빨간
    [InlineData("라온")]
    [InlineData("그린")]
    [InlineData("하린")]
    [InlineData("바다")] // -다 ↔ 맛있다
    [InlineData("수다")]
    [InlineData("붓다")]
    [InlineData("베르다")] // 외래어 ↔ 푸르다
    [InlineData("번개")]
    [InlineData("꽃게")] // -게 ↔ 맛있게·맑게
    [InlineData("집게")]
    [InlineData("냉장고")] // -고 ↔ 맛있고
    [InlineData("최고")]
    [InlineData("고려요")] // 가마 이름 ↔ 그려요
    [InlineData("지은")] // 이름으로 흔한 꼴
    [InlineData("채운")]
    [InlineData("세찬")]
    [InlineData("어진")]
    [InlineData("푸른솔")]
    [InlineData("어린이")]
    [InlineData("발간")] // 책을 펴냄 ↔ 빨간
    [InlineData("무게")]
    [InlineData("고요")] // -요 ↔ 좋아요
    [InlineData("큰")]   // 한 글자는 뒷말과 한 낱말로 굳는다(큰누리)
    [InlineData("참")]
    [InlineData("green")]
    public void NounsWithTheSameEnding_AreNotInflected(string word) =>
        Assert.Equal(InflectedKeyword.Form.None, InflectedKeyword.FormOf(word));

    [Theory]
    [InlineData("우리는", "조사가 붙은 말이라")]
    [InlineData("꽃은", "조사가 붙은 말이라")]
    [InlineData("맛있는", "뒤에 오는 말을 꾸미는 꼴이라")]
    [InlineData("맑은", "뒤에 오는 말을 꾸미는 꼴이라")]
    [InlineData("맛있다", "문장에 쓰는 꼴이라")]
    public async Task InflectedKeyword_SaysTheRightReason(string word, string reason)
    {
        var r = await _engine.GenerateAsync("travel", new[] { word }, "warm", "all", 0, 12);
        Assert.Contains($" {reason} 그대로 붙이면 이름이 어색해져 넣지 않았어요.", Assert.Single(r.KeywordNotices));
    }

    [Theory]
    [InlineData("따뜻한", "따뜻")]
    [InlineData("다정한", "다정")]
    [InlineData("참신한", "참신")]
    public async Task ClippedAdjectives_StillGiveTheirStem(string word, string stem)
    {
        var r = await _engine.GenerateAsync("cafe", new[] { word }, "warm", "all", 0, 12);
        Assert.Contains(r.Candidates, c => c.Name.StartsWith(stem, StringComparison.Ordinal));
    }

    [Fact]
    public void InflectedKeyword_NeverCatchesTheEnginesOwnWords()
    {
        // 순우리말 어근·어미와 업종 문구에 실린 말은 모두 이름이 되는 말이다
        var roots = CompanyNamingData.Axes.Values.SelectMany(a => a.Korean).Select(k => k.Text).Distinct().ToList();
        Assert.NotEmpty(roots);
        Assert.All(roots, w => Assert.Equal(InflectedKeyword.Form.None, InflectedKeyword.FormOf(w)));
    }

    [Theory]
    [InlineData("맑은", "물 · 흐름", "WATER")]
    [InlineData("밝은", "빛 · 밝음", "LIGHT")]
    [InlineData("빛나는", "빛 · 밝음", "LIGHT")]
    [InlineData("깊은", "물 · 흐름", "WATER")]
    [InlineData("푸른", "초목 · 자람", "WOOD")]
    [InlineData("너른", "터 · 뿌리", "EARTH")]
    [InlineData("배우는", "슬기 · 앎", "WISDOM")]
    public async Task InflectedKeyword_StillPicksTheMeaningAxis(string word, string label, string axis)
    {
        // 글자로는 쓰지 않아도 뜻이 닿는 결은 움직이고, 안내가 그 결을 말한다
        var r = await Run("cafe", word, count: 12);
        Assert.Contains($"'{label}'", Assert.Single(r.KeywordNotices));
        Assert.Contains(r.Candidates, c => c.Reasons.Any(x => x.Contains($"'{label}'", StringComparison.Ordinal)));
        Assert.Contains(CompanyNamingData.Axes, a => a.Key == axis && a.Value.Label == label);
        var plain = await _engine.GenerateAsync("cafe", Array.Empty<string>(), "modern", "all", 0, 12);
        Assert.NotEqual(plain.Candidates.Select(c => c.Name), r.Candidates.Select(c => c.Name));
    }

    [Theory]
    [InlineData("빠른")]   // 여울 '물살이 빠른 얕은 곳'
    [InlineData("높은")]   // 마루 '가장 높은 곳'
    [InlineData("나는")]   // 움 '돋아나는 싹'
    [InlineData("꾸미다")] // 素 '꾸밈없음'
    [InlineData("울리는")] // 和 '어울림'
    [InlineData("들이는")] // 거둠 '거둬들임'
    public async Task InflectedKeyword_InsideAnotherGloss_ClaimsNoMeaning(string word)
    {
        // 뜻풀이 글 속에 같은 글자가 있을 뿐인 말은 결을 움직이지도, '뜻이 닿는'다고 말하지도 않는다
        foreach (var industry in new[] { "it", "cafe", "travel" })
        {
            var r = await _engine.GenerateAsync(industry, new[] { word }, "warm", "all", 0, 12);
            var plain = await _engine.GenerateAsync(industry, Array.Empty<string>(), "warm", "all", 0, 12);
            Assert.DoesNotContain("뜻이 닿는", Assert.Single(r.KeywordNotices));
            Assert.Contains("다른 말을 넣어 보세요", r.KeywordNotices[0]);
            Assert.Equal(plain.Candidates.Select(c => c.Name), r.Candidates.Select(c => c.Name));
        }
    }

    [Fact]
    public async Task InflectedKeyword_DoesNotBorrowSameSoundHanja()
    {
        // '예쁜'의 '예'로 藝·叡 가 든 글자쌍을 앞으로 올리지 않는다 — 넣지 않았다고 말한 글자다
        var plain = await _engine.GenerateAsync("cafe", Array.Empty<string>(), "classic", "hanja", 0, 30);
        var r = await _engine.GenerateAsync("cafe", new[] { "예쁜" }, "classic", "hanja", 0, 30);
        Assert.Equal(plain.Candidates.Select(c => c.Name), r.Candidates.Select(c => c.Name));
    }

    [Fact]
    public void MeaningKeyword_LengthProblem_CountsEachWord()
    {
        Assert.Null(MeaningKeywordHanja.LengthProblem(null));
        Assert.Null(MeaningKeywordHanja.LengthProblem(new[] { "지혜", null, "", new string('가', 30), "  " + new string('나', 30) + "  " }));
        Assert.Equal("담고 싶은 의미는 낱말마다 30자 이내로 입력해 주세요.",
            MeaningKeywordHanja.LengthProblem(new[] { "지혜", new string('가', 31) }));
    }

    [Fact]
    public async Task MeaningKeyword_TooLong_Http400_BothEndpoints()
    {
        using var factory = new ApiHostFactory("Development");
        using var client = factory.CreateClient();
        var ip = 0;
        foreach (var path in new[] { "/api/v1/recommendations", "/api/v1/recommendations/smart" })
        {
            var body = "{\"lastName\":\"김\",\"birthDate\":\"2025-03-02\",\"gender\":\"none\",\"tone\":\"neutral\",\"preferredMeanings\":[\"지혜\",\""
                       + new string('가', 5000) + "\"]}";
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.Add("X-Forwarded-For", $"203.0.113.{200 + ip++}");
            using var response = await client.SendAsync(request);
            Assert.Equal(400, (int)response.StatusCode);
            using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal("담고 싶은 의미는 낱말마다 30자 이내로 입력해 주세요.", json.RootElement.GetProperty("error").GetString());
        }
    }
}
