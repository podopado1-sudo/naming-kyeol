/**
 * /compare(후보 이름 비교, 2026-12-16) 입력의 단일 꼴 — 주소 쿼리·입력 폼·공유 링크·요청 본문이 모두 CompareInput 으로 맞춘다.
 *
 * 주소: `/compare?lastName=김&names=서윤.瑞潤_하늘_도윤.道&lastHanja=金&birthDate=2024-03-15&birthTime=09:30&gender=female&tone=soft`
 * - names = 이름마다 `이름` 또는 `이름.한자`(한자는 /evaluate 주소 꼴 — 칸마다 한 글자 / `*` 자동 / `-` 한자 없이, 끝의 `*` 생략), 이름 사이는 `_`.
 *   한글 이름에는 `.`·`_` 이 들어갈 수 없고(lib/name-input 이 막는다) 한자 꼴에도 없다. 둘 다 주소에서 글자 그대로 남는다(URLSearchParams 가 바꾸지 않는다).
 * - 생년월일·시각·성별·톤은 /evaluate 와 같은 이름·같은 값. 공유 링크는 생년월일·시각을 뺀다(아이 생년월일이 메신저로 퍼지지 않게 — /evaluate 와 같다).
 * - 기본값(none·neutral)과 빈 한자는 쓰지 않는다. 다섯 개를 넘는 이름은 앞의 다섯만 읽는다.
 *
 * node --test 가 이 파일을 바로 읽는다 — 값 import 는 별칭(@/) 대신 상대 경로로 쓴다(tests/resolve-ts.mjs 가 확장자를 붙여 찾는다).
 */
import { apiHanjaFields, canonicalHanja, isHangulSyllables } from "../../lib/hanja-pick";
import { withJosa } from "../../lib/josa";
import { cleanNameInput, nameInputMessage, nameInputProblem, SURNAME_MAX_LENGTH } from "../../lib/name-input";
import type { NameCompareRequest } from "../../lib/types";
import { EVAL_NAME_MAX_LENGTH, normalizeGender, normalizeTone, type EvalInput } from "../evaluate/evaluate-params";

/** 서버 NameCompareRequestDto 와 같은 개수 — 2~5 */
export const COMPARE_MIN = 2;
export const COMPARE_MAX = 5;
/** 폼이 처음 보여 주는 이름 칸 수 */
export const COMPARE_START_ROWS = 3;

const NAME_SEPARATOR = "_";
const HANJA_SEPARATOR = ".";

export interface CompareEntry {
  /** 한글 이름(앞뒤 공백을 뗀 값) */
  name: string;
  /** 고른 이름 한자 — 주소 꼴. "" = 지정 없음(전부 자동) */
  hanja: string;
}

export interface CompareInput {
  lastName: string;
  /** 고른 성씨 한자 — 주소 꼴(`-` 없음). "" = 지정 없음 */
  lastHanja: string;
  entries: CompareEntry[];
  /** YYYY-MM-DD, "" = 미입력 (조화 점수 미산정) */
  birthDate: string;
  /** HH:mm, "" = 미입력. 생년월일이 있을 때만 남는다 */
  birthTime: string;
  gender: EvalInput["gender"];
  tone: EvalInput["tone"];
}

/** 한자 정리 — /evaluate 의 hanjaPair 와 같은 규칙(이름·성씨가 한글 음절일 때만, 칸 수를 넘거나 한자·표시 글자 밖이 섞이면 버린다) */
function entryHanja(lastName: string, name: string, raw: string | null | undefined): string {
  return isHangulSyllables(name) && (isHangulSyllables(lastName) || lastName === "") ? canonicalHanja(raw, name.length) : "";
}

function surnameHanja(lastName: string, raw: string | null | undefined): string {
  return isHangulSyllables(lastName) ? canonicalHanja(raw, lastName.length, { allowNone: false }) : "";
}

/** 입력을 정리한다 — 성·이름은 cleanNameInput(NFC + 앞뒤 공백), 한자 꼴·시각(생년월일이 있을 때만)·다섯 개 상한. 빈 이름은 뺀다 */
export function normalizeCompareInput(raw: {
  lastName: string;
  lastHanja?: string | null;
  entries: ReadonlyArray<{ name: string; hanja?: string | null }>;
  birthDate?: string | null;
  birthTime?: string | null;
  gender?: string | null;
  tone?: string | null;
}): CompareInput {
  const lastName = cleanNameInput(raw.lastName);
  const birthDate = (raw.birthDate ?? "").trim();
  const entries = raw.entries
    .map((e) => ({ name: cleanNameInput(e.name), hanja: e.hanja ?? "" }))
    .filter((e) => e.name !== "")
    .slice(0, COMPARE_MAX)
    .map((e) => ({ name: e.name, hanja: entryHanja(lastName, e.name, e.hanja) }));
  return {
    lastName,
    lastHanja: surnameHanja(lastName, raw.lastHanja),
    entries,
    birthDate,
    birthTime: birthDate ? (raw.birthTime ?? "").trim() : "",
    gender: normalizeGender(raw.gender),
    tone: normalizeTone(raw.tone),
  };
}

/** names 값 하나를 이름 목록으로 — `서윤.瑞潤_하늘` → [{서윤, 瑞潤}, {하늘, ""}] */
export function parseNamesParam(value: string | null | undefined): Array<{ name: string; hanja: string }> {
  if (!value) return [];
  return value.split(NAME_SEPARATOR).map((part) => {
    const at = part.indexOf(HANJA_SEPARATOR);
    return at < 0 ? { name: part, hanja: "" } : { name: part.slice(0, at), hanja: part.slice(at + 1) };
  });
}

export function inputFromParams(p: URLSearchParams): CompareInput {
  return normalizeCompareInput({
    lastName: p.get("lastName") ?? "",
    lastHanja: p.get("lastHanja"),
    entries: parseNamesParam(p.get("names")),
    birthDate: p.get("birthDate"),
    birthTime: p.get("birthTime"),
    gender: p.get("gender"),
    tone: p.get("tone"),
  });
}

/** 같은 비교인지 가르는 키 — 링크 표기(파라미터 순서·기본값 생략)와 무관하다. 이름 순서는 화면 순서라 서명에 든다 */
export function compareSignature(i: CompareInput): string {
  return [
    i.lastName,
    i.lastHanja,
    i.entries.map((e) => `${e.name}.${e.hanja}`).join(NAME_SEPARATOR),
    i.birthDate,
    i.birthTime,
    i.gender,
    i.tone,
  ].join("|");
}

/** 같은 이름·같은 한자를 두 번 넣었는가 — 한자가 다르면 다른 후보다(서윤 瑞潤 · 서윤 序潤) */
export function entryKey(e: CompareEntry): string {
  return `${e.name}.${e.hanja}`;
}

/**
 * 공유 링크에 실을 칸 — 보인 글자를 박은 칸(pinned, lib/hanja-recalc shareHanja — 순우리말 뜻으로 푼 이름은 넣은 그대로)을 싣되, 박아서 다른 칸과 같아진 칸만 넣은 그대로(original)를.
 * 서윤 '瑞'(자동 칸이 潤)과 서윤 '瑞潤'은 넣은 꼴로는 다르지만 박으면 같아져, 받은 쪽이 '두 번 넣었어요'로 막혔다(2026-12-16 검토).
 * 겹치지 않은 칸은 박은 그대로라 받은 쪽도 보낸 사람이 본 글자로 본다. 그래도 겹치면(드묾) 모두 넣은 그대로 — 넣은 칸은 서로 다르다(compareProblem 이 막는다)
 */
export function shareEntries(pinned: CompareEntry[], original: CompareEntry[]): CompareEntry[] {
  const count = new Map<string, number>();
  for (const p of pinned) count.set(entryKey(p), (count.get(entryKey(p)) ?? 0) + 1);
  const mixed = pinned.map((p, i) => ((count.get(entryKey(p)) ?? 0) > 1 ? original[i] : p));
  return new Set(mixed.map(entryKey)).size === mixed.length ? mixed : original;
}

export type CompareProblem =
  | { kind: "surname"; message: string }
  | { kind: "name"; index: number; message: string }
  | { kind: "count"; message: string }
  | { kind: "duplicate"; index: number; message: string };

/**
 * 비교할 수 있는 입력인가 — 첫 문제 하나(성씨 → 이름 칸 차례 → 개수 → 같은 이름). 없으면 null.
 * 검사는 입력 폼·주소와 같다(lib/name-input — 서버 NameInput 과 같은 규칙·같은 문장). index 는 entries 의 자리다.
 * 문장의 'N번째 이름'은 `rowNumber(index)` — 폼은 빈 칸을 뺀 entries 를 넘기므로 화면 칸 번호로 바꿔 준다(가운데 칸을 비우면 entries 자리와 칸 번호가 다르다). 주소는 entries 자리 + 1
 */
export function compareProblem(i: CompareInput, rowNumber: (index: number) => number = (index) => index + 1): CompareProblem | null {
  const last = nameInputProblem(i.lastName, SURNAME_MAX_LENGTH);
  if (last === "empty") return { kind: "surname", message: "성씨를 입력해주세요." };
  if (last) return { kind: "surname", message: nameInputMessage(last, "성씨", SURNAME_MAX_LENGTH) };
  for (let index = 0; index < i.entries.length; index++) {
    const problem = nameInputProblem(i.entries[index].name, EVAL_NAME_MAX_LENGTH);
    if (problem && problem !== "empty") {
      return { kind: "name", index, message: nameInputMessage(problem, `${rowNumber(index)}번째 이름`, EVAL_NAME_MAX_LENGTH) };
    }
  }
  if (i.entries.length < COMPARE_MIN) {
    return { kind: "count", message: `견줄 이름을 ${COMPARE_MIN}개 이상 넣어 주세요.` };
  }
  const seen = new Set<string>();
  for (let index = 0; index < i.entries.length; index++) {
    const key = entryKey(i.entries[index]);
    if (seen.has(key)) {
      return {
        kind: "duplicate",
        index,
        message: `${withJosa(i.entries[index].name, "을/를")} 두 번 넣었어요. 하나를 지우거나 다른 이름을 넣어 주세요.`,
      };
    }
    seen.add(key);
  }
  return null;
}

/** 주소로 온 입력을 바로 비교할 수 있는가 — 폼과 같은 검사를 지나야 한다(못 지나면 값을 채운 폼이 까닭을 알린다) */
export function canAutoCompare(i: CompareInput): boolean {
  return compareProblem(i) === null;
}

/**
 * /compare 링크. withBirth=false 면 생년월일·출생 시각을 뺀다(공유 링크). 기본값(none·neutral)·빈 한자는 쓰지 않는다.
 */
export function compareHref(i: CompareInput, { withBirth }: { withBirth: boolean }): string {
  const params = new URLSearchParams();
  params.set("lastName", i.lastName);
  if (i.lastHanja) params.set("lastHanja", i.lastHanja);
  params.set(
    "names",
    i.entries.map((e) => (e.hanja ? `${e.name}${HANJA_SEPARATOR}${e.hanja}` : e.name)).join(NAME_SEPARATOR)
  );
  if (withBirth && i.birthDate) params.set("birthDate", i.birthDate);
  if (withBirth && i.birthDate && i.birthTime) params.set("birthTime", i.birthTime);
  if (i.gender !== "none") params.set("gender", i.gender);
  if (i.tone !== "neutral") params.set("tone", i.tone);
  return `/compare?${params.toString()}`;
}

/** 이 후보 하나를 /evaluate 로 열 때의 입력(같은 성씨·조건) */
export function entryEvalInput(i: CompareInput, e: CompareEntry): EvalInput {
  return {
    lastName: i.lastName,
    name: e.name,
    birthDate: i.birthDate,
    birthTime: i.birthTime,
    gender: i.gender,
    tone: i.tone,
    hanja: e.hanja,
    lastHanja: i.lastHanja,
  };
}

/** /evaluate 결과의 '다른 후보와 나란히 비교하기' — 그 이름(고른 한자 그대로)을 첫 칸에 넣고 성씨·조건을 잇는다. 이름이 하나라 폼이 열린다 */
export function compareSeedFromEval(i: EvalInput): CompareInput {
  return normalizeCompareInput({
    lastName: i.lastName,
    lastHanja: i.lastHanja,
    entries: [{ name: i.name, hanja: i.hanja }],
    birthDate: i.birthDate,
    birthTime: i.birthTime,
    gender: i.gender,
    tone: i.tone,
  });
}

/** 요청 본문 — 한자는 이름·성씨가 한글 음절일 때만 싣고(apiHanjaFields), 생년월일·시각은 넣었을 때만 */
export function compareRequest(i: CompareInput): NameCompareRequest {
  const surnameFields = apiHanjaFields({ name: i.entries[0]?.name ?? "", lastName: i.lastName, lastHanja: i.lastHanja });
  return {
    lastName: i.lastName,
    ...(surnameFields.lastNameHanja ? { lastNameHanja: surnameFields.lastNameHanja } : {}),
    names: i.entries.map((e) => {
      const { nameHanja } = apiHanjaFields({ name: e.name, lastName: i.lastName, hanja: e.hanja });
      return nameHanja ? { name: e.name, nameHanja } : { name: e.name };
    }),
    ...(i.birthDate ? { birthDate: i.birthDate } : {}),
    ...(i.birthDate && i.birthTime ? { birthTime: i.birthTime } : {}),
    gender: i.gender,
    tone: i.tone,
  };
}

/** 저장한 이름 하나 — 성·이름은 lib/favorite-parts favoriteNameParts 로 나눈 값 */
export interface SavedNameLike {
  lastName: string;
  name: string;
  hanja?: string;
  lastHanja?: string;
  birthDate?: string;
  birthTime?: string;
  gender?: string;
  tone?: string;
}

export interface SavedCompareGroup {
  lastName: string;
  /** 그 성씨로 저장한 서로 다른 이름(이름 + 한자) 수 — 다섯을 넘을 수 있다 */
  total: number;
  /** 비교 화면에 실을 입력 — 앞의 다섯(목록 순서)만. 조건은 실은 이름이 모두 같을 때만 남긴다 */
  input: CompareInput;
}

/**
 * 저장한 이름 목록 → 같은 성씨끼리 묶은 비교 입력(서로 다른 이름이 둘 이상인 성씨만, 목록에서 먼저 나온 성씨 차례).
 * 성·이름이 한글 음절이 아닌 항목(옛 저장분)은 뺀다. 같은 이름·같은 한자는 한 번만.
 * 생년월일·시각·성별·톤·성씨 한자는 실은 이름이 모두 같은 값일 때만 싣는다 — 다른 아이(생년월일)·다른 조건으로 저장한 이름이 섞이면 비운다.
 */
export function savedCompareGroups(items: readonly SavedNameLike[]): SavedCompareGroup[] {
  const order: string[] = [];
  const byLast = new Map<string, SavedNameLike[]>();
  for (const item of items) {
    const lastName = cleanNameInput(item.lastName);
    const name = cleanNameInput(item.name);
    if (nameInputProblem(lastName, SURNAME_MAX_LENGTH) || nameInputProblem(name, EVAL_NAME_MAX_LENGTH)) continue;
    const list = byLast.get(lastName) ?? [];
    if (list.length === 0) order.push(lastName);
    const hanja = entryHanja(lastName, name, item.hanja);
    if (list.some((e) => e.name === name && entryHanja(lastName, e.name, e.hanja) === hanja)) continue;
    list.push({ ...item, lastName, name });
    byLast.set(lastName, list);
  }
  const groups: SavedCompareGroup[] = [];
  for (const lastName of order) {
    const list = byLast.get(lastName)!;
    if (list.length < COMPARE_MIN) continue;
    const picked = list.slice(0, COMPARE_MAX);
    const common = (key: "lastHanja" | "birthDate" | "birthTime" | "gender" | "tone"): string => {
      const first = picked[0][key] ?? "";
      return picked.every((e) => (e[key] ?? "") === first) ? first : "";
    };
    const birthDate = common("birthDate");
    groups.push({
      lastName,
      total: list.length,
      input: normalizeCompareInput({
        lastName,
        lastHanja: common("lastHanja"),
        entries: picked.map((e) => ({ name: e.name, hanja: e.hanja })),
        birthDate,
        birthTime: birthDate ? common("birthTime") : "",
        gender: common("gender"),
        tone: common("tone"),
      }),
    });
  }
  return groups;
}
