using System.Globalization;

namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 생년월일·출생 시각의 엄격 파서 + 범위 — 모든 엔드포인트가 같이 쓴다(2026-11-27 BE-3 birthdate-range-unchecked · CLAUDE.md 알려진 이슈
/// '옛 엔드포인트의 출생 시각·날짜 파싱이 느슨하다'). /saju/elements(SajuController)의 yyyy-MM-dd·HH:mm 파서를 빼낸 것이다.
///
/// 옛 호출부는 <c>DateTime.TryParse</c>·<c>TimeSpan.TryParse</c> 라 '2025/3/2'·'…Z'·'+09:00'(서버 지역 시간으로 바뀐 날짜)·'5'(5일)·'1.02:00'(1일 2시간)·
/// '-01:00'(전날 23시)을 받거나, '24:00'·'25:00'을 조용히 버려 시각 없음으로 계산했다. 범위도 보지 않아 연도를 '25'로 친 0025-03-02 가
/// 서기 25년 사주와 '25년생에게는…' 세대 문장으로 나왔고, 0001-01-01 은 프레임워크 영문 예외 문구 400 이었다(be-scoring/SE-14).
///
/// 서버 시간대를 읽지 않는다 — 오늘은 늘 한국 시간(UTC + 9시간)의 날짜(<c>SajuCalculationP0Tests.P0_B3_NoServerTimeZoneInYearPillar</c> 가 이 파일도 본다).
/// </summary>
public static class BirthInput
{
    /// <summary>받는 가장 이른 생년월일 — 절기 계산 범위(1900~2100)와 /saju/elements 의 하한</summary>
    public static readonly DateTime MinBirthDate = new(1900, 1, 1);

    /// <summary>
    /// 오늘(한국 시간)에서 몇 해 뒤까지 받는가 — 출산 예정일로 미리 이름을 짓는 경우(/guide '임신 후반(34주~)')가 있어 미래 날짜를 막지 않는다.
    /// /saju/elements 만 택일을 부추기지 않으려고 오늘까지로 따로 막는다(설계 D6).
    /// </summary>
    public const int MaxYearsAhead = 1;

    /// <summary>범위 아래 — SajuController 와 같은 문장</summary>
    public const string BeforeMinMessage = "생년월일은 1900년 1월 1일 이후로 넣어 주세요.";

    /// <summary>범위 위</summary>
    public const string AfterMaxMessage = "생년월일은 오늘부터 1년 뒤까지의 날짜로 넣어 주세요.";

    /// <summary>출생 시각 형식 — SajuController 와 같은 문장</summary>
    public const string TimeFormatMessage = "출생 시각은 HH:mm 형식이어야 합니다. (예: 14:30)";

    private static readonly string[] TimeFormats = { @"hh\:mm", @"hh\:mm\:ss" };

    /// <summary>yyyy-MM-dd 엄격 파싱(InvariantCulture, 앞뒤 공백만 허용) — '2021-13-45'·'2021-5-5'·'2021-05-05T00'·'2021/05/05' 는 거짓</summary>
    public static bool TryParseDate(string? value, out DateTime date)
    {
        date = default;
        return !string.IsNullOrWhiteSpace(value)
            && DateTime.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>HH:mm 또는 HH:mm:ss 엄격 파싱 — 00:00~23:59(:59). '25:00'·'24:00'·'1.02:00'·'-01:00'·'14:3'·'abc' 는 거짓</summary>
    public static bool TryParseTime(string? value, out TimeSpan time)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && TimeSpan.TryParseExact(value.Trim(), TimeFormats, CultureInfo.InvariantCulture, out time)
            && time >= TimeSpan.Zero && time < TimeSpan.FromDays(1))
            return true;
        time = default;
        return false;
    }

    /// <summary>
    /// 선택 칸 출생 시각 — 비었으면 null(시각 없음), 형식이 맞으면 그 시각. 형식이 틀리면 null 을 돌려준다(서비스가 직접 불릴 때의 방어 —
    /// HTTP 로는 컨트롤러가 <see cref="CheckOptionalTime"/> 으로 먼저 400 을 낸다).
    /// </summary>
    public static TimeSpan? ParseOptionalTime(string? value) => TryParseTime(value, out var t) ? t : null;

    /// <summary>오늘(한국 시간) — 서버 시간대와 무관하게 UTC + 9시간의 날짜</summary>
    public static DateTime TodayKst() => DateTime.UtcNow.AddHours(9).Date;

    /// <summary>받는 가장 늦은 생년월일 — 오늘(한국 시간)에서 <see cref="MaxYearsAhead"/>년 뒤</summary>
    public static DateTime MaxBirthDate() => TodayKst().AddYears(MaxYearsAhead);

    /// <summary>
    /// 생년월일 칸 검사 — 문제가 있으면 400 에 실을 문장, 없으면 null. 순서: 형식(<paramref name="formatMessage"/> — 엔드포인트가 쓰던 문장 그대로) →
    /// 1900-01-01 이전 → 오늘(한국 시간) + 1년 뒤. 빈 값은 형식 문제로 본다(빈 칸 문장이 따로 있는 엔드포인트는 그 검사를 먼저 한다).
    /// </summary>
    public static string? CheckDate(string? value, string formatMessage, out DateTime date)
    {
        if (!TryParseDate(value, out date)) return formatMessage;
        if (date < MinBirthDate) return BeforeMinMessage;
        if (date > MaxBirthDate()) return AfterMaxMessage;
        return null;
    }

    /// <summary>출생 시각 칸 검사(선택) — 비었으면 문제 없음·null, 형식이 틀리면 <see cref="TimeFormatMessage"/></summary>
    public static string? CheckOptionalTime(string? value, out TimeSpan? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!TryParseTime(value, out var t)) return TimeFormatMessage;
        time = t;
        return null;
    }
}
