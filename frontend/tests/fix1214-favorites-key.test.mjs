// 저장(즐겨찾기) 키에 성별·출생 시각·톤을 넣은 것 고정(2026-12-14 버그 묶음 B) — `npm test`
//
// 옛 키는 `이름|생년월일`(+한자)라 같은 김서윤·2024-03-15 를 여아로 저장해 두면 남아 화면에서도 '저장됨'으로 보이고,
// 거기서 하트를 누르면(toggle) 여아 저장분이 지워졌다. 이제 키 = `이름|생년월일|시각|성별|톤|이름 한자|성씨 한자`.
// 키는 저장된 칸에서 그때그때 만들므로 옛 저장분은 옮길 것 없이 읽히고 /favorites 에서 지워진다.
// '다시 보기'(/evaluate)가 같은 평가로 여는 값은 키에서도 같게 본다(성별 none = 없음, 톤 neutral = 없음, 날짜 없는 시각 = 없음).
// lib/favorites.ts 는 브라우저 저장소를 쓰므로 가짜 window 를 세워 실제 저장·읽기 경로로 본다. 화면 파일은 주석을 뺀 원문으로 본다.
import { test, beforeEach } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const STORAGE_KEY = "nameform:favorites:v1";

/** 가짜 브라우저 저장소 — 모듈을 읽기 전에 세운다 */
const store = new Map();
globalThis.window = {
  localStorage: {
    getItem: (key) => (store.has(key) ? store.get(key) : null),
    setItem: (key, value) => void store.set(key, String(value)),
    removeItem: (key) => void store.delete(key),
  },
  dispatchEvent: () => true,
  addEventListener() {},
  removeEventListener() {},
};

const F = await import("../src/lib/favorites.ts");
const { inputFromParams } = await import("../src/app/evaluate/evaluate-params.ts");

// core.autocrlf 저장소라 작업 트리 파일은 CRLF 일 수 있다 — 줄 끝을 LF 로 맞춰 읽는다
const read = (rel) =>
  readFileSync(fileURLToPath(new URL(`../src/${rel}`, import.meta.url)), "utf8").replace(/\r\n/g, "\n");
/** 주석을 지운 소스 — 까닭을 적은 주석의 글자에 걸리지 않게 */
const code = (src) => src.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:])\/\/.*$/gm, "$1");

const saved = () => JSON.parse(store.get(STORAGE_KEY) ?? "[]");
// 지어낸 표본 — 김 · 서윤 · 2024-03-15
const girl = { fullName: "김서윤", lastName: "김", name: "서윤", birthDate: "2024-03-15", gender: "female", tone: "neutral" };
const boy = { ...girl, gender: "male" };

beforeEach(() => store.clear());

test("성별이 다르면 다른 키 — 남아 화면에서 여아 저장분이 '저장됨'으로 보이지 않고, 하트가 그것을 지우지 않는다", () => {
  assert.notEqual(F.favoriteKey(girl), F.favoriteKey(boy));
  assert.equal(F.addFavorite(girl), true);
  assert.equal(F.isFavorite(girl), true);
  assert.equal(F.isFavorite(boy), false);

  // 남아 화면에서 누르면 남아 저장분이 새로 생긴다(여아 저장분은 그대로)
  assert.equal(F.toggleFavorite(boy), true);
  assert.deepEqual(saved().map((f) => f.gender).sort(), ["female", "male"]);
  // 다시 누르면 남아 저장분만 지운다
  assert.equal(F.toggleFavorite(boy), true);
  assert.deepEqual(saved().map((f) => f.gender), ["female"]);
  assert.equal(F.isFavorite(girl), true);
});

test("출생 시각이 다르면 다른 키, 같으면 같은 키", () => {
  const am = { ...girl, birthTime: "09:30" };
  const pm = { ...girl, birthTime: "21:30" };
  assert.notEqual(F.favoriteKey(am), F.favoriteKey(pm));
  assert.notEqual(F.favoriteKey(am), F.favoriteKey(girl));
  assert.equal(F.favoriteKey(am), F.favoriteKey({ ...girl, birthTime: "09:30" }));

  F.addFavorite(am);
  assert.equal(F.isFavorite(am), true);
  assert.equal(F.isFavorite(pm), false);
  assert.equal(F.isFavorite(girl), false);
  F.addFavorite(pm);
  assert.equal(saved().length, 2);
  // 같은 조합을 또 저장하면 늘지 않는다
  F.addFavorite({ ...am });
  assert.equal(saved().length, 2);
});

test("톤이 다르면 다른 키 — neutral 과 톤 없음은 같은 키", () => {
  assert.notEqual(F.favoriteKey({ ...girl, tone: "soft" }), F.favoriteKey({ ...girl, tone: "strong" }));
  assert.notEqual(F.favoriteKey({ ...girl, tone: "soft" }), F.favoriteKey(girl));
  assert.equal(F.favoriteKey({ ...girl, tone: "neutral" }), F.favoriteKey({ ...girl, tone: undefined }));
});

test("'다시 보기'가 같은 평가로 여는 값끼리는 같은 키 — 성별 none·없음, 날짜 없는 시각", () => {
  const none = { ...girl, gender: "none" };
  assert.equal(F.favoriteKey(none), F.favoriteKey({ ...girl, gender: undefined }));
  assert.notEqual(F.favoriteKey(none), F.favoriteKey(girl));
  // 생년월일이 없으면 시각은 평가에 쓰지 않는다(evaluate-params timeWithDate) — 키에서도 뺀다
  const noDate = { fullName: "김서윤", gender: "female" };
  assert.equal(F.favoriteKey({ ...noDate, birthTime: "09:30" }), F.favoriteKey(noDate));
  // 실제로 /evaluate 주소가 그렇게 연다 — 성별 없는 주소는 none, 톤 없는 주소는 neutral, 날짜 없는 시각은 버린다
  const reopened = inputFromParams(new URLSearchParams("lastName=김&name=서윤&birthTime=09:30"));
  assert.equal(reopened.gender, "none");
  assert.equal(reopened.tone, "neutral");
  assert.equal(reopened.birthTime, "");
});

test("옛 저장분(성별·톤·시각 칸 없음)이 읽히고, 같은 칸으로 '저장됨'이며 /favorites 의 항목 그대로 지워진다", () => {
  const legacy = [
    { fullName: "김서윤", lastName: "김", name: "서윤", birthDate: "2024-03-15", savedAt: "2026-10-01T00:00:00.000Z" },
    { fullName: "남궁민", lastName: "남궁", name: "민", savedAt: "2026-10-02T00:00:00.000Z" },
    // 옛 /evaluate 저장분 — 성별·톤이 있었지만 옛 키는 보지 않았다
    { fullName: "이하린", lastName: "이", name: "하린", birthDate: "2023-05-05", gender: "female", tone: "soft", savedAt: "2026-10-03T00:00:00.000Z" },
  ];
  store.set(STORAGE_KEY, JSON.stringify(legacy));
  assert.equal(F.favoriteCount(), 3);
  assert.equal(F.isFavorite({ fullName: "김서윤", birthDate: "2024-03-15" }), true);
  assert.equal(F.isFavorite({ fullName: "김서윤", birthDate: "2024-03-15", gender: "none", tone: "neutral" }), true);
  assert.equal(F.isFavorite(girl), false, "성별을 적어 저장하지 않은 옛 저장분은 여아 화면과 다른 조합");
  assert.equal(F.isFavorite({ fullName: "이하린", birthDate: "2023-05-05", gender: "female", tone: "soft" }), true);
  assert.equal(F.isFavorite({ fullName: "이하린", birthDate: "2023-05-05", gender: "female" }), false);

  // /favorites 의 '제거'는 항목 그대로 넘긴다(removeFavorite(f))
  for (const f of legacy) assert.equal(F.removeFavorite(f), true);
  assert.deepEqual(saved(), []);
});

test("한자 끝의 자동 칸(*)은 여전히 떼고 본다 — '海*' 와 '海' 는 같은 키", () => {
  const SEA = String.fromCodePoint(0x6d77);
  const a = { ...girl, fullName: "허해선", hanja: `${SEA}*` };
  const b = { ...girl, fullName: "허해선", hanja: SEA };
  assert.equal(F.favoriteKey(a), F.favoriteKey(b));
  F.addFavorite(a);
  assert.equal(saved()[0].hanja, SEA);
  assert.equal(F.isFavorite(b), true);
});

test("함수는 키 칸을 객체 하나로 받는다 — 위치 인자 꼴이 남지 않는다", () => {
  const lib = code(read("lib/favorites.ts"));
  assert.match(lib, /export function isFavorite\(f: FavoriteKeyFields\): boolean \{/);
  assert.match(lib, /export function removeFavorite\(f: FavoriteKeyFields\): boolean \{/);
  assert.match(lib, /export function useIsFavorite\(f: FavoriteKeyFields\): boolean \{/);
  assert.match(lib, /"fullName" \| "birthDate" \| "birthTime" \| "gender" \| "tone" \| "hanja" \| "lastHanja"/);
});

test("같은 화면의 저장과 '저장됨' 표시가 같은 키 칸을 넘긴다(/evaluate 결과·추천 Top Pick·/favorites)", () => {
  const evaluate = code(read("app/evaluate/EvaluateResult.tsx"));
  const favKey = evaluate.match(/const favKey = \{([\s\S]*?)\};/);
  assert.ok(favKey, "EvaluateResult 의 favKey 를 찾지 못했다");
  for (const field of ["fullName", "birthDate", "birthTime", "gender", "tone", "hanja", "lastHanja"]) {
    assert.match(favKey[1], new RegExp(`\\b${field}:`), `/evaluate 키 칸에 ${field} 가 없다`);
  }
  assert.match(evaluate, /useIsFavorite\(favKey\)/);
  assert.match(evaluate, /toggleFavorite\(\{\s*\.\.\.favKey,/);

  const smart = code(read("components/design/SmartResult.tsx"));
  const topKey = smart.match(/const topKey = \{([\s\S]*?)\};/);
  assert.ok(topKey, "SmartResult 의 topKey 를 찾지 못했다");
  for (const field of ["fullName", "birthDate", "birthTime", "gender", "tone", "hanja"]) {
    assert.match(topKey[1], new RegExp(`\\b${field}:`), `Top Pick 키 칸에 ${field} 가 없다`);
  }
  assert.match(smart, /useIsFavorite\(topKey\)/);
  assert.match(smart, /toggleFavorite\(\{\s*\.\.\.topKey,/);

  const page = code(read("app/favorites/page.tsx"));
  assert.match(page, /removeFavorite\(f\)/);
  // 같은 이름·생년월일이 성별·시각·톤으로 두 줄이 될 수 있어 줄마다 조건을 적는다
  assert.match(page, /function savedConditions\(f: FavoriteName\): string\[\]/);
});
