/**
 * 반쯤 친 날짜·시각 칸 알아보기(2026-12-14 버그 묶음 A).
 *
 * Chrome 의 `<input type="date">`·`<input type="time">` 은 칸 조각(연·월·일 / 시·분·오전·오후)을 다 채우기 전까지 value 가 "" 이고
 * `validity.badInput` 만 true 다 — 그 사이에는 input·change 사건도 오지 않는다. 그래서 화면 상태(useState)는 빈 값이라
 * 옛 /evaluate·홈 Hero·/ohaeng 은 반쯤 친 생년월일·출생 시각을 '넣지 않음'으로 알고 조용히 빼고 계산했다
 * (/ohaeng 은 시각을 몰라 시주를 뺐다고까지 적었다). `<form>` 에 noValidate 가 없으면 브라우저가 badInput 칸에서 제출을 막지만
 * (/twin·/analysis 등), 이 세 화면은 폼이 없거나(EvaluateInput·Hero) noValidate 다(/ohaeng).
 *
 * 화면은 제출할 때(그리고 칸을 떠날 때) 칸 요소의 상태를 읽어 이 함수로 판정하고, 반쯤 친 칸이면 막고 아래 문장으로 알린다.
 * 판정은 칸 요소 꼴만 보는 순수 함수다(DOM 없이 시험할 수 있게 — tests/fix1214-partial-input.test.mjs).
 */

/** 판정에 쓰는 칸의 상태 — 칸 요소(HTMLInputElement)의 value 와 validity.badInput */
export interface DateTimeFieldState {
  value: string;
  badInput: boolean;
}

/** 칸 요소 꼴(HTMLInputElement 의 일부) — 시험에서는 같은 꼴의 객체를 넘긴다 */
export interface DateTimeFieldLike {
  value: string;
  validity?: { badInput?: boolean } | null;
}

/** 반쯤 친 생년월일 — 문장 머리 '생년월일'은 lib/ohaeng problemField 가 날짜 칸으로 읽는다.
 * 조각을 다 쳤어도 달력에 없는 날(2023-02-29·2월 31일)이면 Chrome 이 같은 badInput 을 들고 있어 그 경우도 말한다(2026-12-14 반박 검토) */
export const PARTIAL_BIRTH_DATE = "생년월일을 끝까지, 달력에 있는 날짜로 넣어 주세요.";
/** 반쯤 친 출생 시각 — 문장 머리 '출생 시각'은 lib/ohaeng problemField 가 시각 칸으로 읽는다 */
export const PARTIAL_BIRTH_TIME = "출생 시각을 끝까지 넣어 주세요(시·분·오전/오후). 모르면 비워 두세요.";

/** 칸 요소에서 판정할 상태를 읽는다(요소가 없으면 null) */
export function fieldStateOf(el: DateTimeFieldLike | null | undefined): DateTimeFieldState | null {
  if (!el) return null;
  return { value: el.value, badInput: el.validity?.badInput === true };
}

/**
 * 반쯤 친 칸인가 — 값은 비었는데 브라우저가 '읽지 못한 입력'을 들고 있다.
 * 다 친 값(value 있음)·아예 빈 칸(badInput 없음)·상태를 모름(null)은 아니다.
 */
export function isPartialInput(state: DateTimeFieldState | null | undefined): boolean {
  return state != null && state.value === "" && state.badInput;
}

/** 생년월일·출생 시각 가운데 반쯤 친 칸 — 화면 순서대로 생년월일 먼저. 없으면 null */
export function partialBirthField(
  date: DateTimeFieldLike | null | undefined,
  time: DateTimeFieldLike | null | undefined
): "date" | "time" | null {
  if (isPartialInput(fieldStateOf(date))) return "date";
  if (isPartialInput(fieldStateOf(time))) return "time";
  return null;
}

/** 그 칸의 문장 */
export function partialBirthMessage(field: "date" | "time"): string {
  return field === "date" ? PARTIAL_BIRTH_DATE : PARTIAL_BIRTH_TIME;
}
