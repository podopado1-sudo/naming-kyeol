"use client";

import { useSyncExternalStore } from "react";

const STORAGE_KEY = "nameform:favorites:v1";

/** 저장해 두는 최대 개수 — 넘으면 가장 오래된 것부터 지운다(addFavorite) */
export const FAVORITES_LIMIT = 100;

/**
 * 저장소에 쓰지 못했을 때의 안내 — 사이트 데이터 저장을 막은 브라우저(localStorage 접근 자체가 SecurityError)·저장 공간이 가득 찬 경우.
 * 저장 단추를 둔 화면이 같은 문장으로 알린다(add·remove·toggle 이 false 를 돌려줄 때)
 */
export const FAVORITE_SAVE_FAILED =
  "이 브라우저에서는 저장할 수 없어요. 사이트 데이터 저장이 막혀 있거나 저장 공간이 가득 찼을 수 있어요.";

/** 저장했을 때의 안내 — 상한을 넘겨 가장 오래된 저장분을 지웠으면 그 사실도 적는다 */
export function favoriteSavedNotice(evictedOldest: boolean): string {
  return evictedOldest
    ? `저장됨 — ${FAVORITES_LIMIT}개까지 보관해서 가장 오래된 1개를 지웠어요`
    : "저장됨";
}

export interface FavoriteName {
  fullName: string;       // "허희주"
  lastName: string;       // "허"
  name: string;           // "희주"
  birthDate?: string;     // "1985-06-05"
  birthTime?: string;     // "13:30"
  gender?: string;        // "female"|"male"|"none"
  tone?: string;          // "soft"|"strong"|"neutral"
  finalScore?: number;
  aestheticScore?: number;
  harmonyScore?: number;
  /**
   * 고른 이름 한자(2026-11 한자 입력) — 주소 꼴(통합 한자, 끝의 `*` 생략 — evaluate-params 의 EvalInput.hanja 와 같다).
   * 한자를 고르지 않은 저장분·옛 저장분에는 없다
   */
  hanja?: string;
  /** 고른 성씨 한자 — 주소 꼴. 없으면 기본으로 두는 한자 */
  lastHanja?: string;
  /** ISO 시각 */
  savedAt: string;
}

/** 글이어야 하는 칸(없어도 된다) — 목록 화면이 글로 그리거나 주소·문자열 함수에 넘긴다 */
const TEXT_FIELDS = ["lastName", "name", "birthDate", "birthTime", "gender", "tone", "hanja", "lastHanja"] as const;

/**
 * 저장 항목의 꼴 검사 — 목록 화면(/favorites)이 그대로 그려도 깨지지 않는 항목만 참.
 * fullName 은 비지 않은 글, savedAt 은 글, 나머지 글 칸은 없거나(undefined·null) 글이어야 한다. 점수 칸은 화면이 typeof 로 거르므로 보지 않는다.
 * 옛 꼴({fullName, savedAt} 만 있는 저장분·성·이름 칸이 없는 저장분)은 그대로 통과한다 — 항목을 고쳐 쓰지 않고 거르기만 한다.
 * (fullName 이 없는 항목 하나가 섞이면 /favorites 의 splitFullName 이 undefined.trim 으로 화면 전체를 오류로 만들었다 — 2026-11-27)
 */
export function isFavoriteRecord(value: unknown): value is FavoriteName {
  if (typeof value !== "object" || value === null || Array.isArray(value)) return false;
  const r = value as Record<string, unknown>;
  if (typeof r.fullName !== "string" || r.fullName.trim() === "") return false;
  if (typeof r.savedAt !== "string") return false;
  return TEXT_FIELDS.every((k) => r[k] === undefined || r[k] === null || typeof r[k] === "string");
}

function readAll(): FavoriteName[] {
  if (typeof window === "undefined") return [];
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    // 꼴이 깨진 항목은 읽을 때 뺀다 — 멀쩡한 저장분은 그대로 보인다(다음에 쓸 때 저장소에서도 빠진다)
    return parsed.filter(isFavoriteRecord);
  } catch {
    return [];
  }
}

/** 저장소에 쓴다 — 쓰지 못하면(저장 차단·용량 초과) false. 그때는 알림 이벤트도 보내지 않는다(화면은 그대로) */
function writeAll(items: FavoriteName[]): boolean {
  if (typeof window === "undefined") return false;
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(items));
  } catch {
    return false;
  }
  cachedItems = null;
  // 같은 탭 내 다른 컴포넌트에 알림
  window.dispatchEvent(new CustomEvent("nameform:favorites:changed"));
  return true;
}

/** 저장 키를 이루는 칸 — 저장할 때와 '저장됨'을 볼 때 같은 화면이 같은 값을 넘긴다(그 화면이 저장하는 값 그대로) */
export type FavoriteKeyFields = Pick<
  FavoriteName,
  "fullName" | "birthDate" | "birthTime" | "gender" | "tone" | "hanja" | "lastHanja"
>;

/**
 * 저장 키 — `이름|생년월일|출생 시각|성별|톤|이름 한자|성씨 한자`. 같은 이름·같은 생년월일이라도 성별·출생 시각·톤·한자 조합이 다르면
 * 따로 저장된다. 옛 키(`이름|생년월일`(+한자))는 성별·시각·톤을 보지 않아, 여아로 저장한 김서윤·2024-03-15 를 남아 화면이 '저장됨'으로 보이고
 * 거기서 하트를 누르면 여아 저장분이 지워졌다(2026-12-14). 키는 저장된 칸에서 그때그때 만들므로 옛 저장분은 옮길 것 없이 제 칸으로 읽히고
 * /favorites 에서 지워진다(옛 키가 다르던 두 저장분이 새 키에서 하나로 합쳐지는 일은 없다 — 새 키가 옛 칸을 모두 담는다).
 *
 * 칸마다 '다시 보기'(/evaluate)가 같은 평가로 여는 값끼리는 같게 둔다 — 그래야 다시 연 화면도 '저장됨'이다:
 * - 성별: male·female 만 칸에 남기고 none·없음은 빈 칸(evaluate-params normalizeGender — 없으면 none)
 * - 톤: soft·strong 만 남기고 neutral·없음은 빈 칸(normalizeTone — 없으면 neutral)
 * - 출생 시각: 생년월일이 없으면 빈 칸(evaluate-params timeWithDate — 날짜 없는 시각은 평가에 쓰지 않는다)
 * - 한자: 끝의 자동 칸(`*`)을 뗀 꼴(trimAutoTail) — 다 자동이면 한자 없는 키와 같다
 */
function makeKey(f: FavoriteKeyFields): string {
  const birthDate = f.birthDate ?? "";
  return [
    f.fullName,
    birthDate,
    birthDate ? (f.birthTime ?? "") : "",
    f.gender === "male" || f.gender === "female" ? f.gender : "",
    f.tone === "soft" || f.tone === "strong" ? f.tone : "",
    trimAutoTail(f.hanja),
    trimAutoTail(f.lastHanja),
  ].join("|");
}

/**
 * 끝의 자동 칸(`*`)을 뗀 꼴 — /evaluate 주소 꼴(lib/hanja-pick canonicalHanja 의 '끝의 * 생략')과 같게.
 * 서버 추천 카드의 evaluateHanja 는 '海*'(전체 길이)라 그대로 키로 쓰면 /evaluate 가 저장한 '海' 와 다른 키가 되어
 * 같은 이름이 두 번 저장됐다(2026-11-27 런타임 검증 — /search 허 + '바다' Top Pick). 옛 저장분('海*')도 이 꼴로 읽혀 같은 키가 된다
 */
function trimAutoTail(hanja?: string): string {
  return (hanja ?? "").replace(/\*+$/u, "");
}

/** 저장 항목의 키(위 규칙) — 목록 화면이 React key 로 쓴다 */
export function favoriteKey(f: FavoriteKeyFields): string {
  return makeKey(f);
}

/** 그 조합이 저장돼 있는가 — 부르는 화면은 저장할 때 넘기는 칸(이름·생년월일·시각·성별·톤·한자)을 그대로 넘긴다 */
export function isFavorite(f: FavoriteKeyFields): boolean {
  const k = makeKey(f);
  return readAll().some(item => favoriteKey(item) === k);
}

/** 지금 저장된 개수 — 저장 단추가 '가장 오래된 것을 지웠어요'를 알릴지 미리 본다 */
export function favoriteCount(): number {
  return readAll().length;
}

/**
 * 저장한다. 저장소에 쓰지 못하면 false(이미 저장된 조합이면 할 일이 없어 true).
 * 최대 FAVORITES_LIMIT 개 — 넘으면 가장 오래된 것 하나를 지운다(알림은 부르는 화면이 favoriteCount 로 미리 보고 '1개를 지웠어요'라고 한다).
 * '되돌리기'로 이미 넘어 있으면(restoreFavorite) 그 수를 지킨다 — 한 번에 둘을 지우고 하나라고 말하지 않게
 */
export function addFavorite(fav: Omit<FavoriteName, "savedAt">): boolean {
  const items = readAll();
  const keep = Math.max(FAVORITES_LIMIT, items.length);
  const k = favoriteKey(fav);
  if (items.some(f => favoriteKey(f) === k)) return true;
  // 한자는 주소 꼴로 저장한다(끝의 '*' 생략, 다 자동이면 필드 없음) — '다시 보기' 링크·목록 표시가 /evaluate 와 같은 꼴
  const hanja = trimAutoTail(fav.hanja) || undefined;
  const lastHanja = trimAutoTail(fav.lastHanja) || undefined;
  items.unshift({ ...fav, hanja, lastHanja, savedAt: new Date().toISOString() });
  return writeAll(items.slice(0, keep));
}

/** 그 조합을 지운다(같은 키의 저장분만 — /favorites 는 항목 그대로 넘긴다). 저장소에 쓰지 못하면 false */
export function removeFavorite(f: FavoriteKeyFields): boolean {
  const k = makeKey(f);
  return writeAll(readAll().filter(item => favoriteKey(item) !== k));
}

/**
 * 저장 목록의 제자리에 항목을 끼운다 — 목록은 늘 새것부터(addFavorite 가 맨 앞에 넣는다)라 저장 시각으로 자리를 찾는다.
 * 여러 개를 지운 뒤 어떤 순서로 되돌려도 처음 순서가 된다. 같은 키가 이미 있으면 그대로 돌려준다
 */
export function insertInSavedOrder(items: FavoriteName[], item: FavoriteName): FavoriteName[] {
  const k = favoriteKey(item);
  if (items.some(f => favoriteKey(f) === k)) return items;
  const at = items.findIndex(f => f.savedAt < item.savedAt);
  return at < 0 ? [...items, item] : [...items.slice(0, at), item, ...items.slice(at)];
}

/**
 * 방금 지운 항목을 되돌린다(/favorites '되돌리기') — 저장 시각을 그대로 두고 제자리에 넣는다. 저장소에 쓰지 못하면 false.
 * 상한(FAVORITES_LIMIT)으로 자르지 않는다 — 되돌리다가 다른 저장분을 지우지 않게(addFavorite 도 넘긴 수를 그대로 지킨다)
 */
export function restoreFavorite(item: FavoriteName): boolean {
  const items = readAll();
  const next = insertInSavedOrder(items, item);
  return next === items || writeAll(next);
}

/** 저장돼 있으면 지우고 아니면 저장한다. 저장소에 쓰지 못하면 false — 부르는 화면이 FAVORITE_SAVE_FAILED 로 알린다 */
export function toggleFavorite(fav: Omit<FavoriteName, "savedAt">): boolean {
  if (isFavorite(fav)) return removeFavorite(fav);
  return addFavorite(fav);
}

// useSyncExternalStore용 스냅샷 캐시 — 렌더 간 참조 동일성 유지
let cachedItems: FavoriteName[] | null = null;
const EMPTY_ITEMS: FavoriteName[] = [];

function getSnapshot(): FavoriteName[] {
  if (cachedItems === null) cachedItems = readAll();
  return cachedItems;
}

function getServerSnapshot(): FavoriteName[] {
  return EMPTY_ITEMS;
}

function subscribe(onStoreChange: () => void): () => void {
  function refresh() {
    cachedItems = null;
    onStoreChange();
  }
  window.addEventListener("nameform:favorites:changed", refresh);
  window.addEventListener("storage", refresh); // 다른 탭 변경 감지
  return () => {
    window.removeEventListener("nameform:favorites:changed", refresh);
    window.removeEventListener("storage", refresh);
  };
}

/** 컴포넌트에서 사용 — 자동으로 갱신됨. */
export function useFavorites(): FavoriteName[] {
  return useSyncExternalStore(subscribe, getSnapshot, getServerSnapshot);
}

/**
 * 한 조합의 저장 상태를 추적하는 훅 — 자동으로 갱신됨. 그 화면이 toggleFavorite 에 넘기는 키 칸(이름·생년월일·시각·성별·톤·한자)을
 * 그대로 넘긴다(한자는 고른 조합이면 주소 꼴). 칸이 하나라도 다르면 다른 저장분이다(makeKey).
 */
export function useIsFavorite(f: FavoriteKeyFields): boolean {
  const items = useSyncExternalStore(subscribe, getSnapshot, getServerSnapshot);
  const k = makeKey(f);
  return items.some(item => favoriteKey(item) === k);
}
