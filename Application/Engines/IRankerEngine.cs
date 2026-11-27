using NameForm.Domain.Models;

namespace NameForm.Application.Engines;

/// <summary>
/// 최종 점수 계산 및 랭킹 엔진
/// finalScore = aesthetic * 0.7 + harmony * 0.3
/// </summary>
public interface IRankerEngine
{
    /// <param name="keywordHanja">'담고 싶은 의미' 키워드 한자 — 카드 한자에 이 글자가 든 후보를 상위 10 에 최소 몇 개 올린다(RankerEngine.KeywordMinInTop, 점수는 그대로)</param>
    Task<List<Candidate>> RankCandidatesAsync(List<Candidate> candidates, string? preferredFiveElement = null,
        IReadOnlyCollection<string>? keywordHanja = null);
}
