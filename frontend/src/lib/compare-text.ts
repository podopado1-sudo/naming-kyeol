/**
 * 후보 이름 비교(/compare, 2026-12-16)의 화면 문장 — DOM 없는 순수 함수(tests/compare-1216.test.mjs 가 바로 읽는다).
 *
 * 규칙:
 * - 이긴 이름을 고르지 않는다 — '추천'·'더 좋은'·순위 표시 없이, 응답에 있는 사실(점수·아기 수·참고할 점)만 견준다.
 * - 아기 수는 대법원 출생신고 이름 통계(2008~2019 합산) 그대로. 이 사이트 자료는 아기 10명 이상인 이름만 있어 그보다 적거나 없는 이름은 '10명 미만'.
 * - 부르는 꼴의 [소리]는 끝 받침이 다음 모음으로 넘어갈 때(연음)만 적고, 그 안에서 자음 뒤 ㅢ 는 [ㅣ]로 적는다(희진아 [히지나]). 받침이 넘어가지 않는 이름(서희야)은
 *   [소리]를 적지 않는다 — ㅢ 는 받아 적기 안내가 따로 말한다. 다른 소리 바뀜은 이름마다 장담할 수 없어(박나래 [방나래]) 성까지 붙인 소리는 적지 않는다.
 * - 받아 적기 안내는 모음 소리가 거의 같아지는 경우만(ㅐ·ㅔ, ㅖ → [ㅔ], ㅚ·ㅙ·ㅞ, 자음 뒤 ㅢ → [ㅣ]) — 표준 발음법 제5항 다만 2(‘예, 례’ 밖의 ㅖ는 [ㅔ]로도)·
 *   다만 3(자음을 첫소리로 가진 음절의 ㅢ 는 [ㅣ] — 희 [히])·제4항 붙임(ㅚ 는 [ㅞ]로도).
 * - 조사는 lib/josa 로 고른다.
 */
import { AUTO, NONE, decodeHanjaParam, isHangulSyllables } from "./hanja-pick";
import { josa, withJosa } from "./josa";
import type { NameBirthCount, NameEvaluationResponse } from "./types";

const HANGUL_FIRST = 0xac00;
const HANGUL_LAST = 0xd7a3;

/** 천 단위 쉼표 — 실행 환경의 지역 설정과 무관하게 같은 글 */
export function formatCount(n: number): string {
  return String(Math.round(n)).replace(/\B(?=(\d{3})+(?!\d))/g, ",");
}

export const BIRTHS_UNDER_MIN = "10명 미만";

/** 통계 출처 한 줄 — 아기 수 칸 아래에 한 번 */
export const BIRTHS_SOURCE =
  "자료: 대법원 전자가족관계등록시스템 출생신고 이름 통계(2008~2019년 합산). 2020년 이후에 태어난 아기는 들어 있지 않아요. 이 사이트 자료에는 아기가 10명 이상인 이름만 있어, 그보다 적거나 통계에 없는 이름은 ‘10명 미만’으로 적었어요.";

/** 아기 수 — 통계에 없으면 '10명 미만' */
export function birthsTotalText(births: NameBirthCount | null | undefined): string {
  return births ? `${formatCount(births.total)}명` : BIRTHS_UNDER_MIN;
}

/** 남녀 나눔 — '남 2,411명 · 여 32,728명'. 통계에 없으면 null */
export function birthsSplitText(births: NameBirthCount | null | undefined): string | null {
  if (!births) return null;
  return `남 ${formatCount(births.male)}명 · 여 ${formatCount(births.female)}명`;
}

/** 여자 아기 몫(0~1) — 막대 너비. 통계에 없거나 0명이면 null */
export function femaleShare(births: NameBirthCount | null | undefined): number | null {
  if (!births || births.total <= 0) return null;
  return births.female / births.total;
}

/**
 * 고른 성별과 반대 성별 아기가 더 많이 쓴 이름이면 그 문장. 성별을 고르지 않았거나 통계에 없거나 같은 쪽이 많으면 null.
 * 같은 수는 해당하지 않는다(서버 TopPick 의 OppositeGenderLeads 와 같은 판정).
 */
export function oppositeGenderNote(
  births: NameBirthCount | null | undefined,
  gender: "male" | "female" | "none"
): string | null {
  if (!births || gender === "none") return null;
  const same = gender === "male" ? births.male : births.female;
  const other = gender === "male" ? births.female : births.male;
  if (other <= same) return null;
  return `${gender === "male" ? "여자" : "남자"} 아기가 더 많이 쓴 이름이에요`;
}

// ============================================================
// 부르고 적기
// ============================================================

function decompose(ch: string): { cho: number; jung: number; jong: number } | null {
  const code = ch.charCodeAt(0);
  if (ch.length !== 1 || code < HANGUL_FIRST || code > HANGUL_LAST) return null;
  const offset = code - HANGUL_FIRST;
  return { cho: Math.floor(offset / 588), jung: Math.floor((offset % 588) / 28), jong: offset % 28 };
}

function compose(cho: number, jung: number, jong = 0): string {
  return String.fromCharCode(HANGUL_FIRST + cho * 588 + jung * 28 + jong);
}

/** 받침(종성 번호) → 넘어가서 되는 첫소리(초성 번호). 소리가 그대로 넘어가는 홑받침만 — ㅇ·ㄷ·ㅌ·ㅎ·겹받침·쌍받침은 없다 */
const LIAISON_ONSET: Record<number, number> = {
  1: 0, // ㄱ
  4: 2, // ㄴ
  8: 5, // ㄹ
  16: 6, // ㅁ
  17: 7, // ㅂ
  19: 9, // ㅅ
  22: 12, // ㅈ
  23: 14, // ㅊ
  24: 15, // ㅋ
  26: 17, // ㅍ
};
const JUNG_A = 0; // ㅏ
const JUNG_UI = 19; // ㅢ
const JUNG_I = 20; // ㅣ
const CHO_SILENT = 11; // ㅇ

/** 자음 뒤 ㅢ 는 [ㅣ]로 소리 난다(표준 발음법 제5항 다만 3 — 희망 [히망]). 첫소리가 ㅇ 인 '의'는 적은 대로 */
function spokenSyllable(ch: string): string {
  const d = decompose(ch)!;
  return d.jung === JUNG_UI && d.cho !== CHO_SILENT ? compose(d.cho, JUNG_I, d.jong) : ch;
}

export interface CallForms {
  /** 부르는 꼴 — 받침이 있으면 ['서윤아', '서윤이'], 없으면 ['서아야'] */
  forms: string[];
  /**
   * 그 꼴의 소리 — 끝 받침이 다음 모음으로 넘어갈 때만 ['서유나', '서유니'](forms 와 같은 차례, 자음 뒤 ㅢ 는 ㅣ 로 — 희진 ['히지나', '히지니']).
   * 끝 받침이 넘어가지 않거나(받침 없음·ㅇ) 장담할 수 없으면(ㄷ·ㅌ·ㅎ·겹받침·쌍받침, 앞 음절에도 받침이 있는 이름) null — 서희야 [서히야]처럼 ㅢ 만 바뀌는 꼴도 null(받아 적기 안내가 말한다)
   */
  spoken: string[] | null;
}

/** 이름(한글 음절)을 부르는 꼴 — 이름이 아니면 null */
export function callForms(name: string): CallForms | null {
  if (!name) return null;
  const last = decompose(name[name.length - 1]);
  if (!last || [...name].some((c) => !decompose(c))) return null;
  if (last.jong === 0) return { forms: [`${name}야`], spoken: null };
  const forms = [`${name}아`, `${name}이`];
  const onset = LIAISON_ONSET[last.jong];
  if (onset === undefined) return { forms, spoken: null };
  // 앞 음절에 받침이 있으면 이름 안에서 소리가 바뀔 수 있다(석민 [성민]·은율 [으뉼]) — 끝 음절의 연음만 적으면 틀린 소리가 된다
  if ([...name.slice(0, -1)].some((c) => decompose(c)!.jong !== 0)) return { forms, spoken: null };
  const head = [...name.slice(0, -1)].map(spokenSyllable).join("") + spokenSyllable(compose(last.cho, last.jung));
  return { forms, spoken: [head + compose(onset, JUNG_A), head + compose(onset, JUNG_I)] };
}

// 모음 번호: ㅐ 1 · ㅔ 5 · ㅖ 7 · ㅙ 10 · ㅚ 11 · ㅞ 15
const JUNG_AE = 1;
const JUNG_E = 5;
const JUNG_YE = 7;
const JUNG_WAE = 10;
const JUNG_OE = 11;
const JUNG_WE = 15;
const CHO_RIEUL = 5;

export interface SpellingNote {
  syllable: string;
  text: string;
}

/**
 * 말로 불러 줄 때 받아 적기 헷갈릴 수 있는 글자 — 음절마다 한 줄(같은 음절은 한 번).
 * 소리가 거의 같아지는 모음만 본다: ㅐ·ㅔ, ‘예·례’ 밖의 ㅖ([ㅔ]로도 소리 낸다), ㅚ·ㅙ·ㅞ, 자음 뒤 ㅢ([ㅣ]로 소리 낸다).
 */
export function spellingNotes(name: string): SpellingNote[] {
  const notes: SpellingNote[] = [];
  const seen = new Set<string>();
  for (const syllable of name) {
    const d = decompose(syllable);
    if (!d || seen.has(syllable)) continue;
    let text: string | null = null;
    if (d.jung === JUNG_AE || d.jung === JUNG_E) {
      const alt = compose(d.cho, d.jung === JUNG_AE ? JUNG_E : JUNG_AE, d.jong);
      text = `‘${syllable}’의 ${d.jung === JUNG_AE ? "ㅐ" : "ㅔ"}는 요즘 말에서 ${d.jung === JUNG_AE ? "ㅔ" : "ㅐ"}와 거의 같게 소리 내는 사람이 많아, 말로 불러 줄 때 ${withJosa(`‘${alt}’`, "으로/로")} 받아 적을 수 있어요.`;
    } else if (d.jung === JUNG_YE && d.cho !== CHO_SILENT && d.cho !== CHO_RIEUL) {
      const alt = compose(d.cho, JUNG_E, d.jong);
      text = `${withJosa(`‘${syllable}’`, "은/는")} 표준 발음에서도 [${alt}]${josa(alt, "으로/로")} 소리 낼 수 있어, 말로 불러 줄 때 ${withJosa(`‘${alt}’`, "으로/로")} 받아 적을 수 있어요.`;
    } else if (d.jung === JUNG_OE || d.jung === JUNG_WAE || d.jung === JUNG_WE) {
      const alts = [JUNG_OE, JUNG_WAE, JUNG_WE].filter((j) => j !== d.jung).map((j) => `‘${compose(d.cho, j, d.jong)}’`);
      text = `‘${syllable}’의 모음은 요즘 말에서 ${withJosa(alts.join("·"), "과/와")} 거의 같게 소리 내는 사람이 많아, 받아 적을 때 헷갈릴 수 있어요.`;
    } else if (d.jung === JUNG_UI && d.cho !== CHO_SILENT) {
      const alt = compose(d.cho, JUNG_I, d.jong);
      text = `${withJosa(`‘${syllable}’`, "은/는")} 표준 발음에서 [${alt}]${josa(alt, "으로/로")} 소리 나서, 말로 불러 줄 때 ${withJosa(`‘${alt}’`, "으로/로")} 받아 적을 수 있어요.`;
    }
    if (text) {
      notes.push({ syllable, text });
      seen.add(syllable);
    }
  }
  return notes;
}

// ============================================================
// 고른 한자(입력 폼)
// ============================================================

/**
 * 이름 칸에 실린 한자(주소 꼴)를 화면 글로 — 모두 한자면 붙여 쓰고(瑞潤), 자동·한글 칸이 섞이면 칸마다 띄운다(瑞 윤(자동)).
 * 지정이 없으면 null. 저장한 이름 목록의 표시(lib/hanja-summary-text.ts favoriteHanjaLabel)와 같은 꼴이다.
 */
export function entryHanjaText(name: string, hanja: string): string | null {
  if (!hanja || !isHangulSyllables(name)) return null;
  const marks = decodeHanjaParam(hanja, name.length);
  if (!marks.some((m) => m !== AUTO)) return null;
  const allHanja = marks.every((m) => m !== AUTO && m !== NONE);
  return marks
    .map((m, i) => (m === AUTO ? `${name[i]}(자동)` : m === NONE ? `${name[i]}(한글)` : m))
    .join(allHanja ? "" : " ");
}

// ============================================================
// 참고할 점
// ============================================================

/**
 * 참고할 점 — 평가 응답의 cautions 에서 희소성 줄('유니크 N점 — …')을 뺀 것(이 화면은 아기 수를 그대로 보여 준다).
 * 세대 감각이 어긋나는 이름(mild·strong)의 '세대 감각 — …' 줄은 서버(ExplanationEngine.BuildCautions)가 이미 싣는다 — 여기서 더하지 않는다.
 */
export function compareCautions(e: Pick<NameEvaluationResponse, "cautions">): string[] {
  return e.cautions.filter((c) => !c.startsWith("유니크"));
}

// ============================================================
// 한눈에 보는 차이
// ============================================================

export interface CompareFactItem {
  /** 이름(성 없이) */
  name: string;
  /** 카드에 보인 이름 한자(없으면 빈 글) — 같은 이름을 한자만 달리 두 번 넣었을 때 '참고할 점' 줄에서 가른다(entryLabels) */
  hanja?: string;
  evaluation: Pick<NameEvaluationResponse, "finalScore" | "cautions" | "fullName">;
  births: NameBirthCount | null;
}

const quoted = (name: string) => `‘${name}’`;

export interface EntryLabel {
  /** 이름 뒤에 붙일 꼬리 — 한 번뿐인 이름은 빈 글 */
  suffix: string;
  /** 꼬리가 넣은 차례('(2번째)')인가 — 보인 한자로 가를 수 없을 때 */
  byPosition: boolean;
}

/**
 * 같은 이름을 두 번 넘게 넣었을 때(한자만 다르게 — compareProblem 이 받는다) 칸을 가르는 꼬리. 그 이름의 칸마다 보인 한자가 있고 모두 다르면 '(瑞潤)',
 * 아니면(보인 한자가 같거나 없음 — 서윤 '瑞'(자동 칸 潤)·서윤 '瑞潤', 순우리말 하늘·하늘 '-') 넣은 차례 '(2번째)' — 빈 칸을 뺀 차례(결과 카드·주소·'이름·조건 고치기'로 연 폼의 칸 번호와 같다)
 */
export function entryLabels(items: { name: string; hanja?: string }[]): EntryLabel[] {
  return items.map((item, idx) => {
    const group = items.filter((j) => j.name === item.name).map((j) => j.hanja ?? "");
    if (group.length < 2) return { suffix: "", byPosition: false };
    const byHanja = group.every((h) => h !== "") && new Set(group).size === group.length;
    return byHanja ? { suffix: `(${item.hanja})`, byPosition: false } : { suffix: `(${idx + 1}번째)`, byPosition: true };
  });
}

function joinNames(names: string[]): string {
  return names.map(quoted).join("·");
}

/**
 * 결과 맨 위의 사실 몇 줄 — 점수 폭, 아기 수의 많고 적음, 고른 성별과 반대 성별이 더 많이 쓴 이름, 참고할 점이 적힌 이름, 받아 적기 헷갈리는 글자.
 * 어느 이름이 낫다고 말하지 않는다. 문장의 차례는 화면과 같다.
 */
export function compareFacts(items: CompareFactItem[], gender: "male" | "female" | "none"): string[] {
  const facts: string[] = [];
  if (items.length < 2) return facts;

  const scores = items.map((i) => i.evaluation.finalScore);
  const hi = Math.max(...scores);
  const lo = Math.min(...scores);
  facts.push(
    hi === lo ? `종합 점수는 모두 ${hi}점으로 같아요.` : `종합 점수는 ${lo}~${hi}점이고, 가장 큰 차이는 ${hi - lo}점이에요.`
  );

  // 아기 수·반대 성별·받아 적기는 이름(한글)에만 달려 있다 — 같은 이름을 한자만 달리 두 번 넣었으면 한 번만 센다(‘서윤’·‘서윤’이 되지 않게)
  const distinct = items.filter((i, idx) => items.findIndex((j) => j.name === i.name) === idx);
  const counted = distinct.filter((i) => i.births);
  const missing = distinct.filter((i) => !i.births).map((i) => i.name);
  if (counted.length >= 2) {
    const totals = counted.map((i) => i.births!.total);
    const max = Math.max(...totals);
    const min = Math.min(...totals);
    if (max === min) {
      facts.push(`같은 이름의 아기는 ${joinNames(counted.map((i) => i.name))} 모두 ${formatCount(max)}명이에요.`);
    } else {
      // 가장 많은·적은 수가 같은 이름이 여럿이면 모두 적는다(넣은 차례대로)
      const most = counted.filter((i) => i.births!.total === max).map((i) => i.name);
      const least = counted.filter((i) => i.births!.total === min).map((i) => i.name);
      facts.push(
        `같은 이름의 아기는 ${withJosa(joinNames(most), "이/가")} ${formatCount(max)}명으로 가장 많고, ${withJosa(joinNames(least), "이/가")} ${formatCount(min)}명으로 가장 적어요.`
      );
    }
  } else if (counted.length === 1 && missing.length === 0) {
    // 넣은 이름이 모두 같은 한글 이름(한자만 다름)
    facts.push(`같은 이름의 아기는 ${quoted(counted[0].name)} ${formatCount(counted[0].births!.total)}명이에요.`);
  } else if (counted.length === 1) {
    facts.push(`출생신고 통계에 10명 이상 있는 이름은 ${quoted(counted[0].name)} 하나예요(${formatCount(counted[0].births!.total)}명).`);
  }
  if (missing.length > 0) {
    facts.push(`${withJosa(joinNames(missing), "은/는")} 출생신고 통계에 ${BIRTHS_UNDER_MIN}이거나 없어요.`);
  }

  if (gender !== "none") {
    const opposite = distinct.filter((i) => oppositeGenderNote(i.births, gender)).map((i) => i.name);
    if (opposite.length > 0) {
      facts.push(
        `${gender === "male" ? "남자" : "여자"} 아기로 넣었는데, ${withJosa(joinNames(opposite), "은/는")} 출생신고에서 ${gender === "male" ? "여자" : "남자"} 아기가 더 많았어요.`
      );
    }
  }

  // 참고할 점은 한자에 따라 다를 수 있어 넣은 칸마다 — 같은 이름이 두 번이면 화면 칸 머리와 같은 꼬리로 가른다(‘서윤(瑞潤)’·‘서윤(2번째)’ — entryLabels)
  const labels = entryLabels(items);
  const withCautions = items
    .map((i, idx) => ({ name: i.name + labels[idx].suffix, count: compareCautions(i.evaluation).length }))
    .filter((i) => i.count > 0);
  if (withCautions.length > 0) {
    facts.push(`참고할 점이 적힌 이름: ${withCautions.map((i) => `${quoted(i.name)} ${i.count}개`).join(" · ")}.`);
  }

  const spelling = distinct.filter((i) => spellingNotes(i.name).length > 0).map((i) => i.name);
  if (spelling.length > 0) {
    facts.push(`받아 적을 때 헷갈릴 수 있는 글자가 든 이름: ${joinNames(spelling)}.`);
  }
  return facts;
}

/** 공유·PDF 제목 — '김서윤·김하늘 이름 비교' (다섯까지 모두) */
export function compareTitle(fullNames: string[]): string {
  return `${fullNames.join("·")} 이름 비교`;
}
