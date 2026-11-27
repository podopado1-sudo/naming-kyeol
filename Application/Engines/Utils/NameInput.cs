using System.Text;

namespace NameForm.Application.Engines.Utils;

/// <summary>
/// 성씨·이름 칸의 서버 검사 — 프런트 <c>frontend/src/lib/name-input.ts</c>(cleanNameInput·nameInputProblem·nameInputMessage)와
/// <b>같은 규칙·같은 문장</b>이다(2026-11-27 BE-3 server-name-hangul-validation). 화면 검사를 거치지 않은 요청(손으로 만든 주소·API 직접 호출)에서
/// '金'·'ㅅ'·'서윤 '(끝 공백)·'서 윤'이 그대로 채점·추천되어 '희귀 성씨' 배너나 3음절로 센 점수가 나왔다(contract/C5·C10, rt-core/CF-01·CF-05).
///
/// 규칙(위에서부터 첫 문제 하나): 다듬기(유니코드 NFC + 앞뒤 공백) → 빈 값 → 낱자모(ㄱ·ㅏ) → 가운데 공백 → 한글 음절(가~힣) 아님 → 글자 수.
/// 실제 성씨인지(사전)는 보지 않는다 — 희귀 성씨 도구가 있어 목록 밖 한 글자 성도 받는다. 두 글자 성씨의 복성 목록 검사는 화면이 그렇게 하는
/// /rare-surname·/parent-based 에서만 <see cref="CompoundSurnameProblem"/> 로 따로 한다.
/// 문장을 바꾸면 프런트 name-input.ts 도 함께 고칠 것(<c>NameInputTests</c> 가 그 파일의 문장 틀을 대조한다).
/// </summary>
public static class NameInput
{
    /// <summary>성씨 칸 글자 수 — 복성(남궁·제갈·황보 등)까지. 프런트 SURNAME_MAX_LENGTH 와 같다</summary>
    public const int SurnameMaxLength = 2;

    /// <summary>이름 칸 글자 수 — /analysis·/evaluate 이름, /parent-based 부모 이름(프런트 GIVEN_NAME_MAX_LENGTH·EVAL_NAME_MAX_LENGTH·PARENT_NAME_MAX_LENGTH)</summary>
    public const int GivenNameMaxLength = 10;

    /// <summary>
    /// 복성 — 프런트 <c>lib/name-split.ts</c> COMPOUND_SURNAMES 와 같은 순서(문장에 그대로 나온다). 백엔드 판정 목록은 SurnameData.TwoCharSurnames 다
    /// (<c>NameInputTests</c> 가 셋이 같은지 본다).
    /// </summary>
    public static readonly IReadOnlyList<string> CompoundSurnames = new[]
    {
        "남궁", "독고", "동방", "사공", "서문", "선우", "제갈", "황보", "강전", "망절",
    };

    public enum Problem
    {
        /// <summary>다듬은 뒤 비었다</summary>
        Empty,
        /// <summary>낱자모(ㄱ·ㅏ)가 섞였다 — 한글 입력 중에 멈춘 값</summary>
        Jamo,
        /// <summary>가운데 공백이 있다('서 윤')</summary>
        Space,
        /// <summary>한글 음절이 아닌 글자(한자·영문·숫자·기호)가 섞였다</summary>
        NotHangul,
        /// <summary>허용 글자 수를 넘었다</summary>
        TooLong,
    }

    /// <summary>
    /// 제출 값 다듬기 — NFC(맥·아이폰 입력기의 풀어 쓴 한글을 모은다) + 앞뒤 공백 제거. 공백은 JavaScript <c>trim</c>·<c>\s</c> 와 같은 집합
    /// (<see cref="IsSpace"/>). 홀로 남은 서로게이트가 있어 정규화할 수 없는 문자열은 그대로 둔다(한글 검사에서 걸린다 — HTTP 로는 프레임워크가 먼저 막는다).
    /// </summary>
    public static string Clean(string? raw)
    {
        var s = raw ?? string.Empty;
        try
        {
            s = s.Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            // 깨진 UTF-16 — 정규화하지 않고 아래 검사에 맡긴다
        }

        int start = 0, end = s.Length;
        while (start < end && IsSpace(s[start])) start++;
        while (end > start && IsSpace(s[end - 1])) end--;
        return s[start..end];
    }

    /// <summary>
    /// 다듬은 값의 문제 — 없으면 null. <paramref name="value"/> 가 다듬지 않은 값이어도 여기서 다듬어 본다.
    /// <paramref name="maxLength"/> 는 UTF-16 글자 수(한글 음절 하나 = 한 칸) — 프런트 <c>value.length</c> 와 같다.
    /// </summary>
    public static Problem? ProblemOf(string? value, int maxLength)
    {
        var v = Clean(value);
        if (v.Length == 0) return Problem.Empty;
        if (v.Any(IsJamo)) return Problem.Jamo;
        if (v.Any(IsSpace)) return Problem.Space;
        if (!HanjaInput.IsHangulSyllables(v)) return Problem.NotHangul;
        if (v.Length > maxLength) return Problem.TooLong;
        return null;
    }

    /// <summary>
    /// 빈 칸이 아닌 문제의 안내 문장 — 프런트 nameInputMessage 와 글자 하나까지 같다. <paramref name="label"/> 은 칸 이름('성씨'·'이름'·'아버지 이름').
    /// 빈 칸 문장은 엔드포인트마다 원래 쓰던 것('성씨는 필수입니다.')을 그대로 쓴다.
    /// </summary>
    public static string MessageFor(Problem problem, string label, int maxLength)
    {
        var topic = label + KoreanUtils.EunNeun(label);
        return problem switch
        {
            Problem.Jamo => $"{topic} ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.",
            Problem.Space => $"{topic} 띄어 쓰지 말고 붙여서 입력해주세요.",
            Problem.NotHangul => $"{topic} 한글로만 입력해주세요.",
            Problem.TooLong => $"{topic} {maxLength}글자까지 입력할 수 있어요.",
            _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "빈 칸 문장은 호출부가 정한다"),
        };
    }

    /// <summary>
    /// 반드시 채워야 하는 칸 — 문제가 있으면 400 에 실을 문장(빈 칸이면 <paramref name="emptyMessage"/>), 없으면 null.
    /// <paramref name="cleaned"/> 는 다듬은 값(호출부가 request 에 다시 넣는다).
    /// </summary>
    public static string? CheckRequired(string? raw, string label, int maxLength, string emptyMessage, out string cleaned)
    {
        cleaned = Clean(raw);
        var problem = ProblemOf(cleaned, maxLength);
        if (problem == null) return null;
        return problem == Problem.Empty ? emptyMessage : MessageFor(problem.Value, label, maxLength);
    }

    /// <summary>
    /// 비워 둘 수 있는 칸 — 다듬은 뒤 비면 문제 없음이고 <paramref name="cleaned"/> 는 null(엔진에 '없음'으로 간다).
    /// </summary>
    public static string? CheckOptional(string? raw, string label, int maxLength, out string? cleaned)
    {
        var v = Clean(raw);
        cleaned = v.Length == 0 ? null : v;
        if (cleaned == null) return null;
        var problem = ProblemOf(v, maxLength);
        return problem == null ? null : MessageFor(problem.Value, label, maxLength);
    }

    /// <summary>
    /// 두 글자인데 복성 목록에 없는 성씨('김민'·'김씨' — 성 + 이름 첫 글자) — /rare-surname·/parent-based 화면의 compoundSurnameMessage 와 같은 문장.
    /// 한 글자 성은 보지 않는다(목록 밖 성도 받는다). <paramref name="cleaned"/> 는 <see cref="ProblemOf"/> 를 지난 값이어야 한다.
    /// 문장에 넣은 값이 들어가지만 검사를 지난 한글 두 음절이고, 예외가 아니라 바로 400 으로 돌려주므로 로그에 남지 않는다.
    /// </summary>
    public static string? CompoundSurnameProblem(string? cleaned, string label)
    {
        if (cleaned == null || cleaned.Length != 2 || CompoundSurnames.Contains(cleaned)) return null;
        return $"{label} '{cleaned}'{KoreanUtils.EunNeun(cleaned)} 복성 목록({string.Join("·", CompoundSurnames)})에 없어요. 성씨만 적어 주세요.";
    }

    /// <summary>
    /// 낱자모 — 프런트 JAMO 정규식과 같은 네 구간: 첫가끝 자모 U+1100~11FF, 호환 자모 U+3130~318F, 확장 A U+A960~A97F, 확장 B U+D7B0~D7FF
    /// </summary>
    public static bool IsJamo(char c) =>
        c is (>= 'ᄀ' and <= 'ᇿ') or (>= '㄰' and <= '㆏')
            or (>= 'ꥠ' and <= '꥿') or (>= 'ힰ' and <= '퟿');

    /// <summary>
    /// JavaScript 공백(<c>\s</c>·<c>trim</c>) 집합 — .NET <see cref="char.IsWhiteSpace(char)"/> 에서 U+0085 를 빼고 U+FEFF 를 더한 것
    /// </summary>
    public static bool IsSpace(char c) => c == '﻿' || (c != '\u0085' && char.IsWhiteSpace(c));
}
