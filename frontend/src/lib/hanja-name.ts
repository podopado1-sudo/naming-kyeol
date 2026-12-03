/**
 * 한자로 넣은 이름(金瑞潤)을 한글 소리(김서윤)로 읽는다 — 2026-12-03 한자 이름 입력(인계 §3 4번). 구현 기록 docs/plan-hanja-input-2026-11.md §28.
 *
 * 순수 함수 convertNameEntry 하나를 세 길이 함께 쓴다 — /evaluate 주소 도착(EvaluateClient.handleUrl), 입력 폼(EvaluateInput),
 * 결과 화면의 소리 바꾸기. 홈 Hero 는 이 파일을 import 하지 않는다(lib/hanja-name-script.ts 의 글자 나누기만 — 홈 JS 에 표·규칙이 실리지 않게).
 *
 * "use client" 가 없는 순수 모듈 — fetch·콘솔·저장소 없음(자료는 lib/hanja-reading-store.ts 가 받는다). 호환 한자는 글자로 적지 않는다.
 *
 * 판정(입력: 성·이름 칸의 원문 — NFC 를 거치지 않은 값. 폼은 칸의 state, 주소는 inputFromParams 의 trim 값)
 * 1. 두 칸에 한자 코드포인트가 하나도 없으면 늘 `plain` — 지금 검사(lib/name-input·canAutoEvaluate)가 그대로 판정한다.
 * 2. 한자 자리를 자리 표시로 채워 nameInputProblem(성 SURNAME_MAX_LENGTH, 이름 NAME_READING_MAX_LENGTH)으로 본다 — 빈 칸 말고 문제가 있으면
 *    `blocked`(code input — 한글로 친 이름과 같은 판정·같은 문장. '瑞 潤' 은 띄어쓰기, '瑞潤1' 은 한글 아님, '瑞ㅇ' 은 낱자모). 성씨 칸 먼저.
 * 3. 표가 없으면(아직 받지 않음·받지 못함) `needs-table`.
 * 4. 성씨 칸: 모두 한자이고 대표 한자 표(뒤집은 것)에 그 글자열이 있으면 표로 읽는다(金 → 김, 南宮 → 남궁). lastHanja 는 싣지 않는다 —
 *    표의 한자는 서버가 '지정 없음'으로 접는다(HanjaInput). 표 밖이면 글자마다 아래 규칙(성씨 자리 — 늘 두음 꼴)이고 lastHanja 에 싣는다.
 * 5. 이름 칸·표 밖 성씨: 한글은 그대로(한자 칸은 `*`), 한자는 아래 소리 규칙. 사전에 없는 한자가 있으면 `blocked`(not_in_dictionary — 첫 글자 하나만, 성씨 칸 먼저).
 * 6. 소리를 정하지 못한 글자가 있으면 `choice`, 없으면 `converted`.
 *
 * 소리 규칙(글자 하나 — 받는 음절 acc, 가나다순)
 * 1. 사용자가 고른 음절(overrides)이 acc 에 있으면 그것(user)
 * 2. acc 가 하나면 그것(only)
 * 3. 넣은 코드가 KS X 1001 호환 코드이고 그 소리가 acc 에 있으면 그것(typed — 입력기로 친 소리)
 * 4. 본음·두음 짝(acc 둘이 같은 두음 꼴로 모인다 — 642자, 모두 두음 꼴 하나를 갖는다): 성씨 자리·이름 첫 글자는 두음 꼴(劉 → 유, 蓮姬 → 연희),
 *    이름 둘째 글자부터는 본음(瑞蓮 → 서련)이되 본음이 LATER_DUEUM_DEFAULT(련렬례률륜륭)면 두음 꼴(瑞蓮 → 서연)(rule)
 * 5. 그 밖(서로 다른 독음 244자 — 金 금/김, 樂 낙/락/악/요, 두음 짝을 품은 率 률/솔/율 포함): 정하지 않는다(open) — 화면이 고르게 한다
 *
 * 기본 소리(4번)의 근거는 이 사이트가 /name 에 배정한 한자(대리 지표 — 실제 등록 통계가 아니다)이고 화면에 그 숫자를 쓰지 않는다.
 */
import { applyInitialDueum, encodeHanjaParam, AUTO } from "./hanja-pick";
import {
  EVALUATE_NAME_MAX_LENGTH,
  HANJA_PLACEHOLDER,
  nameTokens,
  placeholderText,
  type NameToken,
} from "./hanja-name-script";
import { nameInputProblem, SURNAME_MAX_LENGTH, type NameInputProblem } from "./name-input";

/** 독음 역색인 — 고정 주소 하나(요청에 이름이 없다). 백틱인 까닭: 큰따옴표 '.json"' 는 번들 검사(큰 JSON import)에 걸린다 */
export const HANJA_READING_FILE = `/data/hanja-reading/v1/readings.json`;

/** 이름 둘째 글자부터 두음 꼴을 기본으로 두는 본음 — 그 밖의 본음은 본음 그대로(혜린·유리·세라). 운영자가 고칠 수 있는 상수 */
export const LATER_DUEUM_DEFAULT = "련렬례률륜륭";

/** 이름 칸 글자 수 — /evaluate 와 같다(서버 NameEvaluateRequestDto.Name 1~10자 · app/evaluate/evaluate-params.ts EVAL_NAME_MAX_LENGTH) */
export const NAME_READING_MAX_LENGTH = EVALUATE_NAME_MAX_LENGTH;

export type NameTarget = "surname" | "name";

export interface ReadingTable {
  /** 통합 한자 → 받는 음절(가나다순) */
  readings: ReadonlyMap<string, readonly string[]>;
  /** 성씨 한자(1~2자) → 한글 성씨 후보(가나다순 — 李 → 리·이) */
  surnames: ReadonlyMap<string, readonly string[]>;
  /** 호환 코드포인트 → 그 코드가 뜻하는 소리 */
  compat: ReadonlyMap<number, string>;
}

const HANGUL_SYLLABLES = /^[가-힣]+$/;

/** readings.json → 표. 꼴이 다르면 null */
export function parseReadingTable(raw: unknown): ReadingTable | null {
  if (!raw || typeof raw !== "object") return null;
  const data = raw as { version?: unknown; syllables?: unknown; surnames?: unknown; compat?: unknown };
  if (data.version !== 1) return null;
  if (!data.syllables || typeof data.syllables !== "object") return null;
  if (!data.surnames || typeof data.surnames !== "object") return null;
  if (!data.compat || typeof data.compat !== "object") return null;

  const readings = new Map<string, string[]>();
  for (const [syllable, chars] of Object.entries(data.syllables as Record<string, unknown>)) {
    if (syllable.length !== 1 || !HANGUL_SYLLABLES.test(syllable) || typeof chars !== "string") return null;
    for (const ch of chars) {
      const list = readings.get(ch);
      if (list) list.push(syllable);
      else readings.set(ch, [syllable]);
    }
  }
  for (const list of readings.values()) list.sort();

  const surnames = new Map<string, string[]>();
  for (const [hanja, hangul] of Object.entries(data.surnames as Record<string, unknown>)) {
    if (!Array.isArray(hangul) || hangul.length === 0) return null;
    if (!hangul.every((h) => typeof h === "string" && HANGUL_SYLLABLES.test(h) && h.length === [...hanja].length)) return null;
    surnames.set(hanja, [...hangul].sort());
  }

  const compat = new Map<number, string>();
  for (const [hex, reading] of Object.entries(data.compat as Record<string, unknown>)) {
    const cp = parseInt(hex, 16);
    if (!/^[0-9a-f]+$/.test(hex) || !Number.isFinite(cp) || typeof reading !== "string" || reading.length !== 1) return null;
    compat.set(cp, reading);
  }
  return { readings, surnames, compat };
}

/** 사용자가 고른 소리 — 키 `${target}:${자리}:${통합 한자}`(성씨 표로 읽은 성씨는 자리 0 · 글자열 전체) → 음절 */
export type ReadingOverrides = Readonly<Record<string, string>>;

export function readingKey(target: NameTarget, index: number, character: string): string {
  return `${target}:${index}:${character}`;
}

export type ReadingSource =
  /** 사용자가 골랐다 */
  | "user"
  /** 받는 음절이 하나 */
  | "only"
  /** 성씨 표의 후보가 하나 */
  | "surname"
  /** 입력기로 친 소리(호환 코드) */
  | "typed"
  /** 자리 규칙(본음·두음 짝, 성씨 표의 두 표기) */
  | "rule"
  /** 정하지 못했다 */
  | "open";

export interface ReadChar {
  key: string;
  target: NameTarget;
  /** 그 칸 안의 자리(0부터) */
  index: number;
  /** 통합 한자 — 성씨 표로 읽었으면 성씨 전체(南宮) */
  character: string;
  /** 정한 소리 — null 이면 정하지 못했다 */
  chosen: string | null;
  /** 고를 수 있는 소리 전부(서버가 모두 받는다) */
  options: readonly string[];
  source: ReadingSource;
}

export type NameIssue =
  /** 한글로 친 이름과 같은 검사(빈 칸 말고)에 걸렸다 — 문장은 그 칸의 경고(lib/name-input 문구) */
  | { code: "input"; target: NameTarget; problem: Exclude<NameInputProblem, "empty"> }
  /** 이 사이트 사전에 없는 한자(첫 글자 하나만) */
  | { code: "not_in_dictionary"; target: NameTarget; index: number; character: string };

/** 어느 칸에 한자가 있었나 */
export interface HanjaIn {
  surname: boolean;
  name: boolean;
}

export type NameEntryResult =
  /** 두 칸 모두 한자가 없다 — 오늘과 같은 길 */
  | { kind: "plain" }
  /** 한자가 있는데 표가 없다 */
  | { kind: "needs-table"; hanjaIn: HanjaIn }
  /** 한글 소리로 바꿨다. hanja·lastHanja 는 주소 꼴(한자로 넣은 칸만 — 한글로 넣은 칸은 "") */
  | {
      kind: "converted";
      lastName: string;
      name: string;
      hanja: string;
      lastHanja: string;
      /** 넣은 이름(통합 한자 꼴, 성 + 이름) — 결과 안내 줄에 쓴다 */
      typed: string;
      chars: ReadChar[];
      hanjaIn: HanjaIn;
    }
  /** 소리를 정하지 못한 글자가 있다 */
  | { kind: "choice"; chars: ReadChar[]; hanjaIn: HanjaIn }
  | { kind: "blocked"; issue: NameIssue; hanjaIn: HanjaIn };

export type ConvertedName = Extract<NameEntryResult, { kind: "converted" }>;

interface ReadLine {
  text: string;
  marks: string[];
  /** 성씨 표로 읽었다(lastHanja 를 싣지 않는다) */
  fromTable: boolean;
}

/** 소리 규칙 1~5 */
function chooseReading(
  acc: readonly string[],
  target: NameTarget,
  index: number,
  codePoint: number,
  table: ReadingTable,
  picked: string | undefined
): { chosen: string | null; source: ReadingSource } {
  if (picked && acc.includes(picked)) return { chosen: picked, source: "user" };
  if (acc.length === 1) return { chosen: acc[0], source: "only" };
  const hint = table.compat.get(codePoint);
  if (hint && acc.includes(hint)) return { chosen: hint, source: "typed" };
  if (acc.length === 2 && applyInitialDueum(acc[0]) === applyInitialDueum(acc[1])) {
    const dueum = acc.find((s) => applyInitialDueum(s) === s);
    const original = acc.find((s) => s !== dueum);
    if (dueum && original) {
      // 성씨 칸의 한자는 자리와 무관하게 두음 꼴(표 밖 두 글자 성씨의 둘째 글자도)
      const dueumHere = target === "surname" || index === 0 || LATER_DUEUM_DEFAULT.includes(original);
      return { chosen: dueumHere ? dueum : original, source: "rule" };
    }
  }
  return { chosen: null, source: "open" };
}

function readTokens(
  target: NameTarget,
  tokens: readonly NameToken[],
  table: ReadingTable,
  overrides: ReadingOverrides,
  chars: ReadChar[],
  missing: { issue: NameIssue | null }
): ReadLine {
  // 성씨 칸 — 모두 한자이고 대표 한자 표에 있으면 표로 읽는다
  if (target === "surname" && tokens.length > 0 && tokens.every((t) => t.kind === "hanja")) {
    const hanjaTokens = tokens as Extract<NameToken, { kind: "hanja" }>[];
    const joined = hanjaTokens.map((t) => t.character).join("");
    const options = table.surnames.get(joined);
    if (options) {
      const key = readingKey("surname", 0, joined);
      let chosen: string | null = null;
      let source: ReadingSource = "open";
      const picked = overrides[key];
      if (options.length === 1) {
        chosen = options[0];
        source = "surname";
      } else if (picked && options.includes(picked)) {
        chosen = picked;
        source = "user";
      } else {
        const hint = hanjaTokens.length === 1 ? table.compat.get(hanjaTokens[0].codePoint) : undefined;
        if (hint && options.includes(hint)) {
          chosen = hint;
          source = "typed";
        } else {
          // 두 표기(李 리·이 · 柳 류·유 · 林 림·임 …)는 두음 꼴
          const dueum = options.find((o) => [...o].every((s) => applyInitialDueum(s) === s));
          if (dueum) {
            chosen = dueum;
            source = "rule";
          }
        }
      }
      chars.push({ key, target, index: 0, character: joined, chosen, options, source });
      const size = hanjaTokens.length;
      return {
        text: chosen ?? HANJA_PLACEHOLDER.repeat(size),
        marks: hanjaTokens.map((t) => t.character),
        fromTable: true,
      };
    }
  }

  let text = "";
  const marks: string[] = [];
  for (const token of tokens) {
    if (token.kind === "text") {
      // 한자를 뺀 글 조각만 NFC — 풀어 쓴 한글(맥·아이폰 입력기)을 모은다. 한자 코드포인트에는 걸지 않는다(호환 코드 힌트가 사라진다)
      const part = token.text.normalize("NFC");
      text += part;
      for (let i = 0; i < part.length; i++) marks.push(AUTO);
      continue;
    }
    const index = text.length;
    marks.push(token.character);
    const acc = table.readings.get(token.character);
    if (!acc) {
      if (!missing.issue) missing.issue = { code: "not_in_dictionary", target, index, character: token.character };
      text += HANJA_PLACEHOLDER;
      continue;
    }
    const key = readingKey(target, index, token.character);
    const { chosen, source } = chooseReading(acc, target, index, token.codePoint, table, overrides[key]);
    chars.push({ key, target, index, character: token.character, chosen, options: acc, source });
    text += chosen ?? HANJA_PLACEHOLDER;
  }
  return { text, marks, fromTable: false };
}

function typedText(tokens: readonly NameToken[]): string {
  return tokens.map((t) => (t.kind === "hanja" ? t.character : t.text.normalize("NFC"))).join("");
}

/**
 * 성·이름 칸의 원문을 판정한다(위 머리말의 순서). `overrides` 는 사용자가 고른 소리(readingKey → 음절).
 * converted 의 lastName·name 은 늘 한글 음절이거나 빈 값이고, hanja·lastHanja 는 주소 꼴이다(canonicalHanja 를 거쳐도 그대로).
 */
export function convertNameEntry(
  input: { lastName: string; name: string },
  table: ReadingTable | null,
  overrides: ReadingOverrides = {}
): NameEntryResult {
  const surnameTokens = nameTokens(input.lastName);
  const nameTokensList = nameTokens(input.name);
  const hanjaIn: HanjaIn = {
    surname: surnameTokens.some((t) => t.kind === "hanja"),
    name: nameTokensList.some((t) => t.kind === "hanja"),
  };
  if (!hanjaIn.surname && !hanjaIn.name) return { kind: "plain" };

  const lines: [NameTarget, NameToken[], number][] = [
    ["surname", surnameTokens, SURNAME_MAX_LENGTH],
    ["name", nameTokensList, NAME_READING_MAX_LENGTH],
  ];
  for (const [target, tokens, max] of lines) {
    const problem = nameInputProblem(placeholderText(tokens), max);
    if (problem !== null && problem !== "empty") return { kind: "blocked", issue: { code: "input", target, problem }, hanjaIn };
  }
  if (!table) return { kind: "needs-table", hanjaIn };

  const chars: ReadChar[] = [];
  const missing: { issue: NameIssue | null } = { issue: null };
  const surname = readTokens("surname", surnameTokens, table, overrides, chars, missing);
  const name = readTokens("name", nameTokensList, table, overrides, chars, missing);
  if (missing.issue) return { kind: "blocked", issue: missing.issue, hanjaIn };
  if (chars.some((c) => c.chosen === null)) return { kind: "choice", chars, hanjaIn };

  return {
    kind: "converted",
    lastName: surname.text,
    name: name.text,
    hanja: hanjaIn.name ? encodeHanjaParam(name.marks) : "",
    lastHanja: hanjaIn.surname && !surname.fromTable ? encodeHanjaParam(surname.marks) : "",
    typed: typedText(surnameTokens) + typedText(nameTokensList),
    chars,
    hanjaIn,
  };
}
