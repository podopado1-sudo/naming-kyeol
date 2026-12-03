/**
 * 이름 칸 글자 나누기 — 한자 코드포인트와 그 밖의 글(한글·영문·공백…)을 가른다. 표·두음 규칙은 없다(그것은 lib/hanja-name.ts).
 *
 * 왜 따로 있나(2026-12-03 한자 이름 입력 — docs/plan-hanja-input-2026-11.md §28): 홈 Hero(광고를 싣는 화면 — 가장 많이 열린다)는
 * '한자가 있는가'와 '한자를 빼면 막을 문제가 있는가'만 알면 된다. 역색인 자료·소리 규칙(convertNameEntry)까지 끌어오면 홈 JS 에
 * 쓰지 않는 코드가 실린다. 그래서 Hero 는 이 파일만 import 하고, /evaluate 의 변환(lib/hanja-name.ts)도 같은 나누기를 쓴다.
 *
 * "use client" 가 없는 순수 모듈 — fetch·콘솔·저장소 없음. 호환 한자·보이지 않는 글자는 글자로 적지 않는다(숫자로만 — lib/hanja-pick.ts 머리말).
 *
 * 규칙
 * - 앞뒤 공백만 다듬는다(String.prototype.trim — lib/name-input cleanNameInput 과 같은 공백). **NFC 는 걸지 않는다** —
 *   CJK 호환 한자(U+F900~FA0B — 입력기로 '금' + 한자 키를 친 金 U+F90A)는 NFC 가 통합 한자로 바꿔 '친 소리' 힌트가 사라진다.
 *   한글 쪽(풀어 쓴 한글)의 NFC 는 한자를 뺀 글 조각에만 건다(lib/hanja-name.ts).
 * - 한자 = 코드포인트 하나를 lib/hanja-pick cleanHanjaText 로 정리한 값(호환 한자·강희 부수 → 통합 한자)이 isHanAfterClean 인 것.
 *   원래 코드포인트를 함께 둔다(호환 코드 힌트).
 * - 한자 바로 뒤에 붙은 폭 없는 문자·이체 선택자(U+200B~200D·U+FEFF·U+FE00~FE0F·U+E0100~E01EF)만 지운다. 공백·숫자·영문·낱자모는 남긴다 —
 *   그 문제는 한글로 친 이름과 같은 검사(lib/name-input nameInputProblem)가 같은 문장으로 알린다.
 */
import { INVISIBLE_RANGES, cleanHanjaText, isHanAfterClean } from "./hanja-pick";
import { nameInputProblem, type NameInputProblem } from "./name-input";

/** /evaluate 이름 칸 글자 수 — 서버 NameEvaluateRequestDto.Name 1~10자(app/evaluate/evaluate-params.ts EVAL_NAME_MAX_LENGTH 와 같다 — 테스트가 대조) */
export const EVALUATE_NAME_MAX_LENGTH = 10;

// 홈 Hero 가 쓰는 짧은 문장 둘 — 문장 모듈(lib/hanja-name-text.ts — 안내 묶음의 갈래 코드까지 든다)을 홈 JS 에 싣지 않으려고 여기 둔다.
// 문장 모듈이 그대로 다시 내보낸다(문장은 그 모듈에서 받는다는 규칙 — 화면은 둘 중 어디서 받아도 같은 글이다)

/**
 * 한글·한자 밖의 글자(영문·숫자·기호)가 든 칸의 경고 — lib/name-input 의 공용 문장('한글로만')은 한자를 받지 않는 다른 도구가 쓰므로
 * 한자를 받는 두 화면(/evaluate 입력 폼·홈 Hero 평가 탭)만 이 문장을 쓴다. 칸 이름은 고정 낱말이라 조사를 적어 둔다.
 */
export const NAME_SCRIPT_ONLY: Readonly<Record<"surname" | "name", string>> = {
  surname: "성씨는 한글이나 한자로만 입력해주세요.",
  name: "이름은 한글이나 한자로만 입력해주세요.",
};

/** 홈 Hero — 한자를 넣었을 때 나뉜 성·이름 아래 한 줄 */
export const HERO_HANJA_NOTE = "한자로 넣은 글자는 다음 화면에서 한글 소리로 읽어 살펴봐요.";

export type NameToken =
  /** 한자 한 글자 — character 는 통합 한자, codePoint 는 넣은 그대로의 코드포인트(호환 한자면 그 코드) */
  | { kind: "hanja"; character: string; codePoint: number }
  /** 한자가 아닌 글 조각(넣은 그대로 — NFC 전) */
  | { kind: "text"; text: string };

/**
 * 한자 자리를 채워 검사할 때 쓰는 한글 음절 — '각'(받침 있는 음절)은 앞뒤의 풀어 쓴 자모와 NFC 로 합쳐지지 않는다
 * (받침 없는 '가'는 뒤의 받침 자모와 합쳐져 낱자모를 가린다).
 */
export const HANJA_PLACEHOLDER = "각";

function isInvisible(cp: number): boolean {
  for (const [lo, hi] of INVISIBLE_RANGES) if (cp >= lo && cp <= hi) return true;
  return false;
}

/** 칸의 글을 한자·글 조각으로 나눈다(앞뒤 공백 제거, NFC 없음) */
export function nameTokens(raw: string | null | undefined): NameToken[] {
  const tokens: NameToken[] = [];
  let run = "";
  let afterHanja = false;
  for (const ch of (raw ?? "").trim()) {
    const cp = ch.codePointAt(0);
    if (cp === undefined) continue;
    if (afterHanja && isInvisible(cp)) continue;
    const cleaned = cleanHanjaText(ch);
    const ccp = cleaned.codePointAt(0);
    if (ccp !== undefined && String.fromCodePoint(ccp) === cleaned && isHanAfterClean(ccp)) {
      if (run) tokens.push({ kind: "text", text: run });
      run = "";
      tokens.push({ kind: "hanja", character: cleaned, codePoint: cp });
      afterHanja = true;
      continue;
    }
    run += ch;
    afterHanja = false;
  }
  if (run) tokens.push({ kind: "text", text: run });
  return tokens;
}

/** 칸에 한자가 하나라도 있는가 */
export function hasHanja(raw: string | null | undefined): boolean {
  return nameTokens(raw).some((t) => t.kind === "hanja");
}

/** 한자 자리를 HANJA_PLACEHOLDER 로 채운 글 — 길이·공백·낱자모·한글 아닌 글자를 한글로 친 이름과 같은 검사로 본다 */
export function placeholderText(tokens: readonly NameToken[]): string {
  return tokens.map((t) => (t.kind === "hanja" ? HANJA_PLACEHOLDER : t.text)).join("");
}

/**
 * 한자를 자리 표시로 바꾼 뒤의 문제(lib/name-input nameInputProblem 그대로 — 빈 칸·낱자모·가운데 공백·한글 아님·길이).
 * 한자가 없으면 nameInputProblem(raw) 와 같다.
 */
export function hanjaNameProblem(raw: string | null | undefined, maxLength: number): NameInputProblem | null {
  return nameInputProblem(placeholderText(nameTokens(raw)), maxLength);
}
