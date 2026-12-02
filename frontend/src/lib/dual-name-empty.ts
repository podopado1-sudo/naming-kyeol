/**
 * /dual-name 영어 이름 0건 안내의 까닭 문장 (2026-12-02 사용자 결정 — Daniel·Ethan 처럼 한글 표기의 음절에 쓸 한자가 없어 0개면 그 음절을 밝힌다).
 *
 * 까닭은 서버가 판정한다 — 요청에 includeEmptyReason: true 를 실으면 POST /recommendations/dual-name 이 배열 대신
 * {candidates, emptyReason} 을 준다(서버 DualNameEngine.ExplainEmptyResult — 후보를 거르는 관문과 같은 함수라 지어낸 까닭이 없다).
 * 이 칸을 모르는 옛 서버(배포 순서가 바뀐 경우)는 칸을 무시하고 배열을 주므로, 그때는 emptyReason 이 null 이고 화면은 예전 문장을 그린다.
 * 서버가 모르는 까닭 코드를 보내도 예전 문장이다 — 아는 까닭만 문장으로 옮긴다.
 *
 * 상대 경로 import — 테스트(node 타입 지우기 + tests/resolve-ts.mjs)는 '@/' 별칭을 풀지 못한다
 */
import { josa } from "./josa";
import type {
  DualNameCandidate,
  DualNameEmptyReason,
  DualNameResult,
  DualNameTransliterationReason,
} from "./types";

/** 꼴을 읽지 못한 응답 — api.ts 의 BAD_RESPONSE_MESSAGE 와 같은 말(화면 오류 상자에 뜬다) */
export const DUAL_BAD_RESPONSE_MESSAGE = "응답을 읽지 못했어요. 잠시 후 다시 시도해 주세요.";

const stringList = (v: unknown): string[] | null =>
  Array.isArray(v) && v.every((x) => typeof x === "string") ? (v as string[]) : null;

function parseTransliteration(v: unknown): DualNameTransliterationReason | null {
  if (!v || typeof v !== "object") return null;
  const o = v as Record<string, unknown>;
  if (typeof o.korean !== "string" || typeof o.reason !== "string") return null;
  const syllables = o.syllables === undefined ? [] : stringList(o.syllables);
  const words = o.words === undefined ? [] : stringList(o.words);
  if (!syllables || !words) return null;
  return { korean: o.korean, reason: o.reason, syllables, words };
}

/** 응답의 emptyReason — 꼴이 어긋나면 null(까닭 없이 예전 문장) */
export function parseDualEmptyReason(v: unknown): DualNameEmptyReason | null {
  if (!v || typeof v !== "object") return null;
  const o = v as Record<string, unknown>;
  if (typeof o.code !== "string") return null;
  const raw = o.transliterations === undefined ? [] : o.transliterations;
  if (!Array.isArray(raw)) return null;
  const transliterations = raw.map(parseTransliteration);
  if (transliterations.some((t) => t === null)) return null;
  return { code: o.code, transliterations: transliterations as DualNameTransliterationReason[] };
}

/**
 * 서버 응답 두 꼴을 하나로 — 배열(옛 서버·칸을 보내지 않은 요청)이면 까닭 없음, 객체면 candidates·emptyReason.
 * 둘 다 아니면 오류(화면 오류 상자) — 빈 결과로 바꾸면 '찾지 못했어요'라는 사실 아닌 안내가 된다
 */
export function normalizeDualNameResponse(raw: unknown): DualNameResult {
  if (Array.isArray(raw)) return { candidates: raw as DualNameCandidate[], emptyReason: null };
  if (raw && typeof raw === "object" && Array.isArray((raw as { candidates?: unknown }).candidates)) {
    const o = raw as { candidates: DualNameCandidate[]; emptyReason?: unknown };
    return { candidates: o.candidates, emptyReason: parseDualEmptyReason(o.emptyReason) };
  }
  throw new Error(DUAL_BAD_RESPONSE_MESSAGE);
}

const quote = (s: string) => `‘${s}’`;
const quoteAll = (xs: readonly string[]) => xs.map(quote).join("·");
const unique = (xs: readonly string[]) => [...new Set(xs)];

/** 까닭이 없거나 모르는 까닭일 때의 예전 문장(두 경우를 다 말한다) */
export function genericDualEmptyCause(english: string): string {
  return `입력한 영어 이름(${english})으로는 한자 이중 이름을 찾지 못했어요. 한글로 옮긴 소리 가운데 이름에 쓸 만한 인명용 한자가 없는 음절이 있거나, 아직 준비되지 않은 영어 이름이에요.`;
}

/** 이어 쓰는 마디 하나 — 끝이 아니면 '…고,', 끝이면 까닭 어미('…없어'·'…않아') */
interface Clause {
  stem: string;
  because: string;
}

/**
 * 아는 까닭이면 그 문장, 아니면 null.
 * - not-in-map: 영한 음역 지도에 없는 영어 이름(Ella) — 서버는 지도에 없는 이름을 직접 음역하지 않는다
 * - no-usable-transliteration: 한글 표기마다 까닭이 있다 — no-hanja(그 음절에 쓸 한자가 없음 — 독음이 아닌 음절 엘·든과 글자가 모두
 *   불용인 음절 에를 함께 '이름에 쓸 만한 인명용 한자가 없다'로 — /evaluate 의 no-hanja.ts 와 같은 말), too-short(한 음절 — 서버는 두 음절 이상만
 *   후보로 쓴다), forbidden-word(엔진 금칙어). 모르는 까닭(not-hangul 포함)이 하나라도 섞이면 null
 */
export function specificDualEmptyCause(english: string, reason: DualNameEmptyReason | null): string | null {
  if (!reason) return null;
  if (reason.code === "not-in-map") {
    return `입력한 영어 이름(${english})은 아직 한글 표기를 준비하지 않은 이름이라 한자 이중 이름을 찾지 못했어요.`;
  }
  if (reason.code !== "no-usable-transliteration") return null;
  const ts = reason.transliterations;
  if (ts.length === 0) return null;

  const noHanja = ts.filter((t) => t.reason === "no-hanja" && t.syllables.length > 0);
  const tooShort = ts.filter((t) => t.reason === "too-short");
  const forbidden = ts.filter((t) => t.reason === "forbidden-word" && t.words.length > 0);
  if (noHanja.length + tooShort.length + forbidden.length !== ts.length) return null;

  const clauses: Clause[] = [];
  if (noHanja.length > 0) {
    clauses.push({
      stem: `${quoteAll(unique(noHanja.flatMap((t) => t.syllables)))} 음절에는 이름에 쓸 만한 인명용 한자가 없`,
      because: "어",
    });
  }
  if (tooShort.length > 0) {
    // 표기가 그것 하나면 바로 앞에 적었으니 다시 쓰지 않는다('한글 표기는 ‘샘’인데, 한 음절이라 …')
    const subject = ts.length === 1 ? "" : `${quoteAll(tooShort.map((t) => t.korean))}${josa(quote(tooShort[tooShort.length - 1].korean), "은/는")} `;
    clauses.push({ stem: `${subject}한 음절이라 후보로 쓰지 않`, because: "아" });
  }
  for (const t of forbidden) {
    clauses.push({ stem: `${quote(t.korean)}에는 이름에 피하는 말(${quoteAll(t.words)})이 들어 있`, because: "어" });
  }

  const body = clauses.map((c, i) => (i === clauses.length - 1 ? `${c.stem}${c.because}` : `${c.stem}고,`)).join(" ");
  return `입력한 영어 이름(${english})의 한글 표기는 ${quoteAll(ts.map((t) => t.korean))}인데, ${body} 한자 이중 이름을 만들지 못했어요.`;
}

/** 0건 안내의 첫 문장 — 아는 까닭이면 그 문장, 아니면 예전 문장. 뒤의 '다른 영어 이름을 넣거나 …'는 화면이 붙인다 */
export function dualEmptyEnglishCause(english: string, reason: DualNameEmptyReason | null): string {
  return specificDualEmptyCause(english, reason) ?? genericDualEmptyCause(english);
}
