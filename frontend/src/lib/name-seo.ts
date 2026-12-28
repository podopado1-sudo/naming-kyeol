import rawData from "@/data/name-seo.json";
import { initialConsonantOf } from "@/lib/hanja-seo";
import type { AestheticBreakdown } from "@/lib/types";

/**
 * 이름 뜻 SEO 페이지 (/name) 전용 데이터 모듈.
 *
 * frontend/src/data/name-seo.json 은 scripts/build_name_seo_data.py 가
 * 대법원 출생신고 빈도(m.csv/f.csv) + 자연어 뜻을 병합해 생성한다
 * (수정 시 스크립트 재실행). 서버 컴포넌트에서만 import.
 */

export interface NameSeoRecord {
  /** 남아 출생신고 빈도 */
  m: number;
  /** 여아 출생신고 빈도 */
  f: number;
  /** 합산 빈도 */
  t: number;
  /** 전체 인기 순위 (합산 기준) */
  rank: number;
  /** 남아 내 순위 */
  rm?: number;
  /** 여아 내 순위 */
  rf?: number;
  /** 자연어 뜻 풀이 (대표 한자 기준의 일반적 느낌) */
  mean?: string;
  /** 사람 서사형 코이닝 한 문장 (build_name_stories.py 산출). 없으면 숨김. */
  story?: string;
  /** 추천 한자 조합 상위 K개 [["智","宇"], ...] — HanjaSelector.SelectCombos 순서(출생신고 한자 통계 아님) */
  combos?: string[][];
  /** 미학 점수 breakdown (dump-name-scores 산출 — 성씨 제외·tone=neutral 기준) */
  sc?: NameScoreBreakdown;
  /** 주간 드립 개방일(ISO, KST 기준) — 없으면 상시 공개. 빌드 시각에 도래 전이면 미공개 (build_name_seo_data.py --baseline) */
  pa?: string;
  /** 1 = 한글 이름으로 쓰는 순우리말 이름(2026-10-22 S7 ND-3 — dump-name-flags: PureKoreanNameEngine 사전 + data/pure-korean-name-overrides.json
   *  가감). 조합은 '한자로 쓴다면(참고)'로만 보인다. 아니면 키 생략 */
  pk?: 1;
  /** 1 = 한자 조합이 없는 외래 이름(data/foreign-given-names.json). 뜻은 어원 문장이거나 없다. pk 와 겹치지 않는다. 아니면 키 생략 */
  fx?: 1;
}

/**
 * dump-name-scores CLI가 덤프한 미학 점수 (짧은 키).
 * p 발음/30 · r 리듬/25 · s 음절/15 · n 세대중립/15 · m 의미/10 · t 총점,
 * g 성별 보너스·pn 감점(0이면 생략)·no 노트(비면 생략).
 */
export interface NameScoreBreakdown {
  p: number;
  r: number;
  s: number;
  n: number;
  m: number;
  t: number;
  g?: number;
  pn?: number;
  no?: string[];
  /** 리듬·의미 막대 만점(2026-11-27 결정 B — dump-name-scores 가 엔진 값을 싣는다). 옛 데이터면 없음 → 25·10 */
  rm?: number;
  mm?: number;
}

/** ScoreBreakdownCard가 기대하는 camelCase 형태로 복원 (tone=neutral이라 toneBonus는 항상 0). */
export function toAestheticBreakdown(sc: NameScoreBreakdown): AestheticBreakdown {
  return {
    pronunciation: sc.p,
    rhythm: sc.r,
    syllable: sc.s,
    neutrality: sc.n,
    meaning: sc.m,
    genderBonus: sc.g ?? 0,
    toneBonus: 0,
    penalty: sc.pn ?? 0,
    total: sc.t,
    notes: sc.no ?? [],
    rhythmMax: sc.rm,
    meaningMax: sc.mm,
  };
}

// 두 오행의 관계(ohaengRelation·OhaengKind)는 JSON 없는 순수 모듈 lib/ohaeng-relation.ts 로 옮겼다(2026-11 — 클라이언트 화면도 쓴다).
// 기존 import 가 그대로 살도록 여기서 다시 내보낸다.
export { ohaengRelation, type OhaengKind } from "./ohaeng-relation";

/** 한자 뜻의 다중 훈음("슬기로울 지/지혜 지") 중 첫 훈음만. */
export function firstGloss(meaning?: string): string {
  if (!meaning) return "";
  return meaning.split(/[,/;·]/)[0].trim();
}

/**
 * 이름 음절(reading)로 읽히는 훈음 — 다중 독음 글자는 첫 훈이 다른 소리일 수 있다
 * (乻 "땅 이름 얼, …, 음차 늘"을 하늘의 '늘' 자리에, 葉 "잎 엽, 땅 이름 섭"을 경섭의 '섭' 자리에).
 * "연꽃 련(연)"처럼 괄호 속 두음 독음도 인정. 맞는 조각이 없으면 첫 훈음.
 */
export function glossForReading(meaning: string | undefined, reading: string): string {
  if (!meaning) return "";
  const hit = meaning
    .split(/[,/;·]/)
    .map((s) => s.trim())
    .find((s) => {
      const m = s.match(/\s([^\s(]+)(?:\(([^)]+)\))?$/);
      return !!m && (m[1] === reading || m[2] === reading);
    });
  return hit ?? firstGloss(meaning);
}

const RAW = rawData as unknown as {
  meta: { source: string; minTotal: number; count: number };
  names: Record<string, NameSeoRecord>;
  /** 한자쌍("智宇") → 조합 단위 자연어 뜻("슬기롭고 큰"). build_combo_meanings.py 산출물. */
  comboMeans?: Record<string, string>;
};

const DATA = RAW.names;
const COMBO_MEANS = RAW.comboMeans ?? {};

/** 수록 기준 — 출생신고 minTotal 건 이상 이름 count 개(순위의 모집단, 개방 대기 이름 포함) */
export const NAME_SEO_META = { minTotal: RAW.meta.minTotal, count: RAW.meta.count } as const;

/** 출생신고 통계의 기간 — 순위·건수를 적는 자리마다 함께 적는다(2026-12-28 — 기간 없는 '인기 N위'는 올해 순위로 읽혔다) */
export const NAME_STATS_PERIOD = "2008~2019년";

export type NameGender = "male" | "female" | "neutral";

/** 남/녀 빈도 비율 (성별 기운 판정용) */
export function genderSplit(rec: NameSeoRecord): {
  malePct: number;
  femalePct: number;
  /** 화면에 적는 비율 — 1건이라도 있는 쪽을 '0%'로, 다른 쪽이 있는데 '100%'로 적지 않는다(건수가 함께 보인다) */
  maleText: string;
  femaleText: string;
  gender: NameGender;
} {
  const malePct = Math.round((rec.m * 100) / Math.max(rec.t, 1));
  const femalePct = 100 - malePct;
  let gender: NameGender = "neutral";
  if (malePct >= 60) gender = "male";
  else if (femalePct >= 60) gender = "female";
  const text = (pct: number, n: number) =>
    pct === 0 && n > 0 ? "1% 미만" : pct === 100 && n < rec.t ? "99% 이상" : `${pct}%`;
  return { malePct, femalePct, maleText: text(malePct, rec.m), femaleText: text(femalePct, rec.f), gender };
}

// ---------------------------------------------------------------
// 인덱스 (모듈 로드 시 1회 — 빌드 타임)
// ---------------------------------------------------------------

/** 인기 순위 오름차순 정렬된 전체 이름 */
// 주간 드립 게이트: 빌드 시각(KST) 기준 pa 미도래 이름은 전 경로에서 제외
// (generateStaticParams·sitemap·인덱스·내부링크가 모두 RANKED를 소비하므로 여기 한 곳이 단일 게이트)
// 기준일은 next.config.ts가 빌드 시작 시 1회 계산해 env로 주입 — 워커 프로세스별 재평가로
// KST 자정을 걸친 빌드에서 라우트 간 게이트가 갈라지는 것을 막는다. env 부재(테스트 등)시 폴백.
const BUILD_TODAY_KST =
  process.env.NEXT_BUILD_DATE_KST ||
  new Date(Date.now() + 9 * 3600 * 1000).toISOString().slice(0, 10);
const isPublished = (name: string): boolean => {
  const pa = DATA[name]?.pa;
  return !pa || pa <= BUILD_TODAY_KST;
};
const RANKED: string[] = Object.keys(DATA).filter(isPublished).sort(
  (a, b) => DATA[a].rank - DATA[b].rank,
);

/** 이름에서 뽑은 음절 → 이름 목록 (인기순) */
function syllableIndex(syllableOf: (name: string) => string): Map<string, string[]> {
  const map = new Map<string, string[]>();
  for (const name of RANKED) {
    const syl = syllableOf(name);
    if (!map.has(syl)) map.set(syl, []);
    map.get(syl)!.push(name);
  }
  return map;
}
const FIRST_SYLLABLE_INDEX = syllableIndex((name) => name[0]);
const LAST_SYLLABLE_INDEX = syllableIndex((name) => name[name.length - 1]);

// ---------------------------------------------------------------
// 공개 API
// ---------------------------------------------------------------

export function getName(name: string): NameSeoRecord | undefined {
  if (!isPublished(name)) return undefined;
  return DATA[name];
}

/** 한자 조합의 자연어 뜻 (예: ["智","宇"] → "슬기롭고 큰"). 없으면 undefined(훈음 폴백). */
export function getComboMeaning(combo: string[]): string | undefined {
  return COMBO_MEANS[combo.join("")];
}

export function getAllNames(): string[] {
  return RANKED;
}

/** 인기 상위 N개 — 1차 sitemap 등재 대상 (thin-content 회피) */
export function getCuratedNames(limit: number): string[] {
  return RANKED.slice(0, limit);
}

/**
 * 공개된 드립 이름 (pa 보유·도래분) — 개방일 오름차순, 같은 날은 인기순.
 * sitemap 등재·/name '최근 공개' 표면용. 드립 이름은 전부 rank 3,306 이하라
 * 상위 1,000 큐레이션과 겹치지 않는다. 2026-12-28 전의 '다른 이름' 목록에서는 코호트의 78%가
 * 사이트 내 유입 링크 0이라 사이트맵과 이 표면이 유일한 길이었다(지금은 목록이 순위가 가까운 이름을 골라 거의 모두 이어진다).
 */
export function getPublishedDripNames(): { name: string; publishedAt: string }[] {
  return RANKED.filter((n) => DATA[n].pa)
    .map((n) => ({ name: n, publishedAt: DATA[n].pa! }))
    .sort((a, b) => a.publishedAt.localeCompare(b.publishedAt));
}

/**
 * 초성(ㄱ~ㅎ) → 이름 목록 (인기순). 인덱스 페이지(/name)용.
 * sitemap 등재 범위와 맞춰 인기 상위 `limit`개만 그룹핑한다(내부링크 일치·페이지 경량화).
 */
export function getNameConsonantGroups(limit: number): Map<string, string[]> {
  const map = new Map<string, string[]>();
  for (const name of RANKED.slice(0, limit)) {
    const cho = initialConsonantOf(name);
    if (!cho) continue;
    if (!map.has(cho)) map.set(cho, []);
    map.get(cho)!.push(name);
  }
  return map;
}

export interface SiblingName {
  name: string;
  /** 남자·여자 이름의 목록에 채워 넣은 남녀 공용 이름 — 화면이 '남녀 공용'이라 적는다 */
  unisex: boolean;
}

/**
 * 첫 음절이 같은 이름과 끝 음절이 같은 이름 — 자신 제외, 묶음마다 count 개까지, 두 묶음에 겹쳐 넣지 않는다.
 * 고르는 차례: 같은 성별(genderSplit) → 모자랄 때만 남녀 공용. 그 안은 인기 순위가 가까운 이름부터(보이는 차례는 순위순).
 * 남녀 공용 이름의 목록은 공용 이름 먼저, 모자랄 때 남자·여자 이름(공용 이름끼리 잇지 않으면 현서·지율처럼 인기 있는 공용 이름으로 오는 길이 하나뿐이었다).
 * 2026-12-28 전에는 첫 음절이 같은 인기 이름 12개를 성별 없이 실어 서준(남) 쪽에 여자 이름이 10개였고, 어느 쪽에서도 이어지지 않는 이름이
 * 2,521명이었다(지금 8명 — 순위가 가까운 이름을 고르는 까닭). 그 대신 인기 100위 안의 이름으로 오는 길은 평균 63개에서 12개로 줄었다.
 */
export function getSiblingNames(name: string, count: number): { first: SiblingName[]; last: SiblingName[] } {
  const rec = DATA[name];
  const gender = genderSplit(rec).gender;
  const pick = (pool: string[] | undefined, taken: ReadonlySet<string>): SiblingName[] => {
    const near = (pool ?? [])
      .filter((n) => n !== name && !taken.has(n))
      .map((n) => ({ name: n, rank: DATA[n].rank, gender: genderSplit(DATA[n]).gender }))
      .sort((a, b) => Math.abs(a.rank - rec.rank) - Math.abs(b.rank - rec.rank) || a.rank - b.rank);
    const same = near.filter((n) => n.gender === gender);
    const rest = near.filter((n) => n.gender !== gender && (gender === "neutral" || n.gender === "neutral"));
    return [...same, ...rest]
      .slice(0, count)
      .sort((a, b) => a.rank - b.rank)
      .map((n) => ({ name: n.name, unisex: gender !== "neutral" && n.gender === "neutral" }));
  };
  const first = pick(FIRST_SYLLABLE_INDEX.get(name[0]), new Set());
  const last = pick(LAST_SYLLABLE_INDEX.get(name[name.length - 1]), new Set(first.map((n) => n.name)));
  return { first, last };
}

/**
 * 독음 쪽(/hanja/우) 맨 위에 '이름에 권하는 한자'를 싣는 독음 — 네이버에서 많이 찾는 네 쪽부터(2026-12-28 사용자 결정), 결과를 보고 넓힌다.
 * 넓힐 때는 그 독음의 글자와 이름을 먼저 읽어 볼 것. 사이트맵의 그 쪽 lastModified 도 이 목록을 따라간다.
 */
export const NAME_PICK_READINGS: ReadonlySet<string> = new Set(["우", "유", "예", "아"]);

export interface ReadingPick {
  char: string;
  /** 그 글자가 든 이름과 그 조합(瑞潤) */
  names: { name: string; combo: string }[];
}

/**
 * 독음 쪽 맨 위에 싣는 글자의 기준 — 그 음절이 든 이름 가운데 이 비율 이상의 한자 조합에 든 글자만.
 * 화면이 '자주 고른 글자'라고 말하므로 드물게 고른 글자(예 叡 9%·우 祐 8%·유 維 21% — 셋째·넷째 조합에만 든다)는 싣지 않는다.
 * 낮추면 이름 예도 인기 3,000위 밖까지 내려가 추천 엔진이 거르는 낱말 이름(유래)이 실린다. 개수로 두면 주간 드립으로 이름이 늘며 글자가 저절로 더해진다.
 */
const READING_PICK_MIN_SHARE = 0.25;

/**
 * 이 음절 자리에 이름 뜻 사전의 한자 조합이 고른 글자 — 그 글자가 든 이름이 많은 순. 글자마다 이름 예 count 개
 * (1순위 조합에 그 글자가 든 이름 먼저, 그 안은 인기순. 앞 글자에 실은 이름은 되풀이하지 않는다).
 * 공개된 이름만 세고, 한자 조합이 참고일 뿐인 순우리말 이름(pk)은 세지 않는다.
 * ⚠️ 이 사이트의 추천이지 출생신고 한자 통계가 아니다 — 화면이 그렇게 적는다.
 */
export function getReadingPicks(reading: string, count: number): ReadingPick[] {
  const byChar = new Map<string, { name: string; combo: string; order: number }[]>();
  let total = 0;
  for (const name of RANKED) {
    const { pk, combos } = DATA[name];
    if (pk || !combos || !name.includes(reading)) continue;
    total++;
    const seen = new Set<string>();
    combos.forEach((combo, order) => {
      combo.forEach((char, i) => {
        if (name[i] !== reading || seen.has(char)) return;
        seen.add(char);
        if (!byChar.has(char)) byChar.set(char, []);
        byChar.get(char)!.push({ name, combo: combo.join(""), order });
      });
    });
  }
  const shown = new Set<string>();
  return [...byChar]
    .filter(([, uses]) => uses.length >= total * READING_PICK_MIN_SHARE)
    .sort(([, a], [, b]) => b.length - a.length)
    .map(([char, uses]) => {
      // sort 는 안정 정렬 — 같은 차례의 조합 안에서는 RANKED 의 인기순이 남는다
      const names = uses
        .filter((u) => !shown.has(u.name))
        .sort((a, b) => a.order - b.order)
        .slice(0, count);
      names.forEach((u) => shown.add(u.name));
      return { char, names: names.map(({ name, combo }) => ({ name, combo })) };
    });
}

/** 음절 배열 (각 글자) */
export function syllablesOf(name: string): string[] {
  return [...name];
}
