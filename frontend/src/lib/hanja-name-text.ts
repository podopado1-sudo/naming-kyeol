/**
 * 한자로 넣은 이름(2026-12-03 — docs/plan-hanja-input-2026-11.md §28)의 화면 문장 — 입력 폼·결과 화면·홈 Hero.
 *
 * "use client" 가 없는 순수 모듈이다(node --test 가 바로 읽는다 — tests/hanja-name-text.test.mjs). 화면(HanjaNameNotice·EvaluateInput·Hero)은
 * 여기서 문장을 받아 그리기만 한다.
 *
 * 문장 규칙(lib/hanja-pick-text.ts 와 같다)
 * - 변수(글자·이름) 바로 뒤에 조사를 붙이지 않는다 — ‘金’ 글자는 · ‘김서윤’ 소리로 처럼 고정 낱말 뒤에 온다.
 * - 성씨 칸 문장은 인명용 한자 판정을 말하지 않는다(성씨는 인명용 한자 제한을 받지 않는다 — 설계 §20-4).
 * - 사전에 없는 글자를 두고 인명용·출생신고 가부를 단정하지 않는다(이 사전 9,105자는 대법원 인명용 한자 9,389자를 다 싣지 못한다).
 * - 길흉 단정·사람이 살펴봤다는 주장·빈도 주장을 쓰지 않는다(금지어 목록은 tests/evaluate-hanja-pages.test.mjs). 소리 규칙의 근거 숫자
 *   (이 사이트 배정 한자 대리 지표)를 화면에 쓰지 않는다.
 * - 단추 글은 같은 폼의 단추(EvaluateInput SUBMIT_LABELS)와 같은 꼴('…해주세요').
 */
import type { NameEntryResult, NameTarget, ReadChar } from "./hanja-name";

// ============================================================
// 칸 경고·홈 Hero 한 줄 — 이 폼(/evaluate)·홈 Hero 평가 칸은 한자도 받는다.
// 글은 lib/hanja-name-script.ts 에 둔다(홈 Hero 가 이 모듈 전체를 싣지 않게) — 여기서 그대로 다시 내보낸다
// ============================================================

export { HERO_HANJA_NOTE, NAME_SCRIPT_ONLY } from "./hanja-name-script";

// ============================================================
// 자료(역색인) 상태 — 입력 폼의 알림 영역(role="status")·하단 띠
// ============================================================

export const NAME_READING_LOADING = "넣은 한자의 소리를 확인하는 중이에요…";
export const NAME_READING_UNAVAILABLE =
  "한자를 한글 소리로 바꾸는 자료를 불러오지 못했어요. 다시 불러오거나 이름을 한글로 넣어 주세요.";
export const NAME_READING_RETRY = "다시 불러오기";

// ============================================================
// 읽은 결과·고르기
// ============================================================

/** 사전에 없다는 말이 인명용 한자가 아니라는 뜻은 아니다 — lib/specialty-candidates.ts 의 같은 뜻 문장과 같은 꼴 */
export const NOT_IN_DICTIONARY_IS_NOT_VERDICT = "사전에 없다고 인명용 한자가 아니라는 뜻은 아니에요.";

/** 사전에 없는 한자 — 성씨 칸은 인명용 판정을 말하지 않는다 */
export function nameNotInDictionary(target: NameTarget, character: string): string {
  const head = `‘${character}’ 글자는 이 사이트 사전에 없어 한글 소리로 바꾸지 못했어요.`;
  return target === "surname"
    ? `${head} 성씨를 한글로 넣어 주세요.`
    : `${head} ${NOT_IN_DICTIONARY_IS_NOT_VERDICT} 이름을 한글로 넣어 주세요.`;
}

/**
 * 폼 — 읽은 결과. complete = 성·이름이 모두 있다 — 한쪽이 비었으면(성만 金) 아직 살펴볼 이름이 없으니 읽은 소리만 말한다
 * (같은 때 제출 단추는 '이름을 입력해주세요' — 검토 지적 12/03)
 */
export function nameConvertedForm(full: string, complete = true): string {
  const head = `넣은 한자는 한글 ‘${full}’ 소리로 읽었어요.`;
  return complete ? `${head} 이 이름으로 살펴보고, 넣은 한자는 고른 한자로 함께 계산해요.` : head;
}

/** 폼 — 소리를 바꿀 수 있는 글자가 있을 때 */
export const NAME_SWITCH_HINT = "소리를 여러 가지로 적을 수 있는 글자는 아래에서 바꿀 수 있어요.";

/** 폼 — 소리를 정하지 못한 글자(金 금/김 · 樂 낙/락/악/요) */
export function nameChoiceNeeded(characters: readonly string[]): string {
  const list = characters.map((c) => `‘${c}’`).join("·");
  return `${list} 글자는 소리가 여러 가지라 하나로 정하지 못했어요. 아래에서 소리를 골라 주세요.`;
}

/** 결과 — 읽은 결과(넣은 이름 그대로 · 읽은 한글 이름) */
export function nameConvertedResult(typed: string, full: string): string {
  return `넣은 ‘${typed}’ 이름을 한글 ‘${full}’ 소리로 읽어 살펴봤어요.`;
}

/** 결과 — 소리 단추 위 한 줄(인쇄하지 않는다) */
export const NAME_REREAD_HINT = "소리를 다르게 적는다면 아래에서 골라 주세요. 고르면 그 소리로 다시 살펴봐요.";

/** 결과 — 소리를 바꿔 다시 살펴보지 못했다(까닭은 서버·연결 문장 그대로 뒤에 붙인다) */
export function nameRereadFailed(message: string): string {
  return `고른 소리로 다시 살펴보지 못했어요. ${message}`;
}

/**
 * 결과 — 소리를 바꿔 다시 살펴보는 동안의 하단 띠·대기 배지. 한자는 그대로이고 소리만 바꿨다 — 제자리 재계산의 '고른 한자로 …'·'이전 한자 기준 …'
 * (lib/hanja-summary-text RECALC_PROGRESS·WAITING_BADGE)과 나눈다(검토 지적 12/03)
 */
export const NAME_REREAD_PROGRESS = "고른 소리로 다시 살펴보는 중이에요…";
export const NAME_REREAD_WAITING_BADGE = "이전 소리 기준 · 다시 살펴보는 중";

/** 묶음 이름의 자리 — 이름은 10자까지(성씨 2자) */
const ORDINALS = ["첫", "두", "세", "네", "다섯", "여섯", "일곱", "여덟", "아홉", "열"] as const;

/** 소리 단추 묶음의 이름(화면에 보이는 글) — 같은 칸에 같은 글자가 둘 이상이면 자리를 붙인다('첫 번째 ‘林’ 글자의 소리') */
export function readingGroupLabel(target: NameTarget, character: string, position?: number): string {
  const at = position === undefined ? "" : `${ORDINALS[position] ?? String(position + 1)} 번째 `;
  return target === "surname" ? `성씨 ${at}‘${character}’ 글자의 소리` : `${at}‘${character}’ 글자의 소리`;
}

/** 소리 단추의 이름(aria-label — 화면 글자는 음절 한 글자) */
export function readingOptionLabel(syllable: string): string {
  return `‘${syllable}’ 소리로 읽기`;
}

// ============================================================
// 입력 폼 단추
// ============================================================

/** 입력 폼 제출 단추 — 칸 문제가 없을 때 한자 쪽 까닭(같은 폼 SUBMIT_LABELS 꼴) */
export const SUBMIT_READING_LOADING_LABEL = "한자 소리를 확인하고 있어요";
export const SUBMIT_CHOICE_LABEL = "한자 소리를 골라주세요";
export const SUBMIT_NOT_IN_DICTIONARY_LABEL = "사전에 없는 한자가 있어요";
export const SUBMIT_READING_FAILED_LABEL = "한자 소리 자료를 다시 불러와주세요";

/** 칸 문제가 없을 때의 단추 글 — 한자 쪽 까닭이 없으면 null(기존 '이 이름 살펴보기') */
export function submitReadingLabel(entry: NameEntryResult, state: { failed: boolean }): string | null {
  switch (entry.kind) {
    case "needs-table":
      return state.failed ? SUBMIT_READING_FAILED_LABEL : SUBMIT_READING_LOADING_LABEL;
    case "choice":
      return SUBMIT_CHOICE_LABEL;
    case "blocked":
      return entry.issue.code === "not_in_dictionary" ? SUBMIT_NOT_IN_DICTIONARY_LABEL : null;
    default:
      return null;
  }
}

// ============================================================
// 안내 묶음(HanjaNameNotice)이 그릴 것
// ============================================================

export interface NameNoticeOption {
  syllable: string;
  /** aria-label */
  label: string;
  selected: boolean;
}

export interface NameNoticeGroup {
  key: string;
  target: NameTarget;
  /** 화면에 보이는 묶음 이름 — 단추 묶음이 aria-labelledby 로 잇는다 */
  label: string;
  options: NameNoticeOption[];
  /** 소리를 아직 정하지 못한 글자 — 고르기 전에는 낼 수 없다 */
  required: boolean;
}

export interface NameNoticeView {
  /** 늘 두는 알림 영역(role="status")의 글 — 자료를 불러오는 중·불러오지 못함만(입력 폼). 없으면 "" */
  status: string;
  /** 막힘 문장(role="alert" — 그때 끼운다): 사전에 없는 글자 */
  alert: string | null;
  /** 읽은 결과·고르기 안내 — 라이브가 아닌 글. 입력 폼은 한자 칸의 aria-describedby 로 잇는다 */
  text: string | null;
  /** 단추 묶음 위 한 줄(결과 화면에서는 인쇄하지 않는다) */
  hint: string | null;
  groups: NameNoticeGroup[];
  /** [다시 불러오기] */
  retry: boolean;
  /** 막힘·정하지 못한 글자가 있는 칸 — 그 칸에 aria-invalid */
  invalid: Readonly<Record<NameTarget, boolean>>;
}

/** 소리를 둘 이상 받는 글자의 단추 묶음 — chosen 이 눌린 단추 */
export function noticeGroups(chars: readonly ReadChar[]): NameNoticeGroup[] {
  const many = chars.filter((c) => c.options.length > 1);
  const count = (c: ReadChar) => many.filter((o) => o.target === c.target && o.character === c.character).length;
  return many.map((c) => ({
    key: c.key,
    target: c.target,
    label: readingGroupLabel(c.target, c.character, count(c) > 1 ? c.index : undefined),
    options: c.options.map((syllable) => ({ syllable, label: readingOptionLabel(syllable), selected: syllable === c.chosen })),
    required: c.chosen === null,
  }));
}

const NO_INVALID: Readonly<Record<NameTarget, boolean>> = { surname: false, name: false };

/**
 * 안내 묶음이 그릴 것 — 없으면 null.
 * - 입력 폼(form): 자료를 기다리는 동안 status, 사전에 없는 글자는 alert, 읽은 결과·고르기는 text + 단추. 칸 검사에 걸린 입력(blocked input)은
 *   칸 아래 경고가 알리므로 null(같은 말을 두 번 하지 않는다). 한자가 없으면(plain) null.
 * - 결과 화면(result): 바꾼 이름(converted)만 — 읽은 결과 한 줄 + 소리 단추.
 */
export function nameNoticeView(
  entry: NameEntryResult,
  where: "form" | "result",
  state: { loading: boolean; failed: boolean } = { loading: false, failed: false }
): NameNoticeView | null {
  const base: NameNoticeView = { status: "", alert: null, text: null, hint: null, groups: [], retry: false, invalid: NO_INVALID };
  if (where === "result") {
    if (entry.kind !== "converted") return null;
    const groups = noticeGroups(entry.chars);
    return {
      ...base,
      text: nameConvertedResult(entry.typed, entry.lastName + entry.name),
      hint: groups.length > 0 ? NAME_REREAD_HINT : null,
      groups,
    };
  }
  switch (entry.kind) {
    case "plain":
      return null;
    case "needs-table":
      return state.failed
        ? { ...base, status: NAME_READING_UNAVAILABLE, retry: true }
        : { ...base, status: NAME_READING_LOADING };
    case "blocked": {
      const issue = entry.issue;
      if (issue.code !== "not_in_dictionary") return null;
      return { ...base, alert: nameNotInDictionary(issue.target, issue.character), invalid: { ...NO_INVALID, [issue.target]: true } };
    }
    case "choice": {
      const open = entry.chars.filter((c) => c.chosen === null);
      return {
        ...base,
        text: nameChoiceNeeded([...new Set(open.map((c) => c.character))]),
        groups: noticeGroups(entry.chars),
        invalid: { surname: open.some((c) => c.target === "surname"), name: open.some((c) => c.target === "name") },
      };
    }
    case "converted": {
      const groups = noticeGroups(entry.chars);
      return {
        ...base,
        text: nameConvertedForm(entry.lastName + entry.name, entry.lastName !== "" && entry.name !== ""),
        hint: groups.length > 0 ? NAME_SWITCH_HINT : null,
        groups,
      };
    }
  }
}
