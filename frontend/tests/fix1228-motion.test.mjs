/**
 * 2026-12-28 누른 자리의 움직임 — 눌림·탭 알약·그 자리에서 펼치기·삭제 되돌리기.
 * 지킬 것: 움직임 줄이기에서 모두 꺼진다 · 도중에 되돌릴 수 있게 transition · /evaluate·/compare 결과와 /report-sample 은 그대로.
 */
import "./resolve-ts.mjs";
import { test, beforeEach } from "node:test";
import assert from "node:assert/strict";
import { existsSync, readFileSync, readdirSync } from "node:fs";
import { posix } from "node:path";

const read = (p) => readFileSync(new URL(`../${p}`, import.meta.url), "utf8").replace(/\r\n/g, "\n");
const CSS = read("src/app/globals.css");
const SMART = read("src/components/design/SmartResult.tsx");
const FAVORITES = read("src/app/favorites/page.tsx");

const store = new Map();
let blocked = false;
globalThis.window = {
  localStorage: {
    getItem: (k) => store.get(k) ?? null,
    setItem: (k, v) => {
      if (blocked) throw new Error("SecurityError");
      store.set(k, String(v));
    },
  },
  dispatchEvent: () => true,
  addEventListener: () => {},
  removeEventListener: () => {},
};
const { FAVORITES_LIMIT, addFavorite, insertInSavedOrder, removeFavorite, restoreFavorite } = await import("../src/lib/favorites.ts");
const KEY = "nameform:favorites:v1";
const fav = (name, day, extra = {}) => ({ fullName: `김${name}`, lastName: "김", name, savedAt: `2026-12-${String(day).padStart(2, "0")}T00:00:00.000Z`, ...extra });
const saved = () => JSON.parse(store.get(KEY)).map((f) => f.name);
beforeEach(() => {
  store.clear();
  blocked = false;
});

test("되돌리기 — 지운 순서와 상관없이 처음 자리로, 저장 시각·점수 그대로", () => {
  const list = [fav("서윤", 9, { finalScore: 88 }), fav("하린", 7), fav("도윤", 5), fav("지안", 3)];
  store.set(KEY, JSON.stringify(list));
  for (const i of [1, 0, 3, 2]) assert.ok(removeFavorite(list[i]));
  assert.deepEqual(saved(), []);
  for (const i of [2, 1, 3, 0]) assert.ok(restoreFavorite(list[i]));
  assert.deepEqual(JSON.parse(store.get(KEY)), list);
});

test("되돌리기 — 그새 다시 저장했으면 두 번 넣지 않고, 저장소가 막히면 false", () => {
  const f = fav("서윤", 9);
  store.set(KEY, JSON.stringify([fav("서윤", 20), fav("하린", 7)]));
  assert.ok(restoreFavorite(f));
  assert.deepEqual(saved(), ["서윤", "하린"]);
  blocked = true;
  assert.equal(restoreFavorite(fav("도윤", 5)), false);
});

test("되돌리기 — 상한에 차 있어도 다른 저장분을 지우지 않는다", () => {
  const full = Array.from({ length: FAVORITES_LIMIT }, (_, i) => ({ ...fav("가", 1), birthDate: `2020-01-01`, birthTime: `x${i}`, savedAt: `2026-11-01T00:00:00.${String(999 - i).padStart(3, "0")}Z` }));
  store.set(KEY, JSON.stringify(full));
  assert.ok(restoreFavorite(fav("서윤", 9)));
  assert.equal(saved().length, FAVORITES_LIMIT + 1);
});

test("되돌리기로 상한을 넘겨도 다음 저장은 하나만 지운다 — 알림이 '1개를 지웠어요'라고 말한다", () => {
  const full = Array.from({ length: FAVORITES_LIMIT }, (_, i) => ({ ...fav(`가${i}`, 1), savedAt: `2026-11-01T00:00:00.${String(999 - i).padStart(3, "0")}Z` }));
  store.set(KEY, JSON.stringify(full));
  assert.ok(restoreFavorite(fav("서윤", 9)));
  assert.ok(addFavorite({ fullName: "김하린", lastName: "김", name: "하린" }));
  assert.equal(saved().length, FAVORITES_LIMIT + 1);
  assert.deepEqual([saved()[0], saved().at(-1)], ["하린", `가${FAVORITES_LIMIT - 2}`]);
});

test("접히는 줄은 목록의 제자리에 남는다", () => {
  const [a, b, c] = [fav("서윤", 9), fav("하린", 7), fav("도윤", 5)];
  assert.deepEqual([b, c].reduce(insertInSavedOrder, [a]), [a, b, c]);
  assert.deepEqual([c, b].reduce(insertInSavedOrder, [a]), [a, b, c]);
  const same = [a, b];
  assert.equal(insertInSavedOrder(same, a), same);
});

test("/favorites — 저장소에서 먼저 지우고, 움직임 줄이기면 접는 줄을 두지 않으며, 되돌리기 단추가 있다", () => {
  const start = FAVORITES.indexOf("function remove(");
  const remove = FAVORITES.slice(start, FAVORITES.indexOf("\n  return (", start));
  assert.ok(remove.indexOf("removeFavorite(f)") < remove.indexOf("setLeaving("));
  assert.match(remove, /if \(!window\.matchMedia\("\(prefers-reduced-motion: reduce\)"\)\.matches\) \{\s*setLeaving/);
  assert.match(remove, /action: \{ label: "되돌리기", onClick: \(\) => restore\(f\) \}/);
  assert.match(FAVORITES, /inert=\{out\}/);
  // 접힘이 끝나면 줄을 치운다 — 안 치우면 높이 0인 줄이 남아 다 지워도 빈 화면 안내가 나오지 않는다
  assert.match(FAVORITES, /onAnimationEnd=\{[\s\S]{0,200}?if \(out\) setLeaving\(\(prev\) => prev\.filter\(/);
  // 알림 자리는 아래 — 위(전역 기본 자리)에 두면 휴대폰에서 7초 동안 머리말을 덮어 메뉴 대신 '되돌리기'가 눌렸다
  assert.match(remove, /position: "bottom-center",/);
});

test("새 움직임은 모두 '움직임 줄이기'에서 꺼진다", () => {
  const at = CSS.indexOf("누른 자리의 움직임 (2026-12-28)");
  const block = CSS.slice(at, CSS.indexOf("/* 수묵화 톤 — 朱印 名", at));
  const reduced = block.slice(block.indexOf("@media (prefers-reduced-motion: reduce)"));
  assert.match(reduced, /\.nk-press:active:not\(:disabled\) \{ transform: none; \}/);
  assert.match(reduced, /\.nk-tab-pill,\s*\.nk-fold,\s*\.nk-fold\[data-open="true"\] \{ transition: none; \}/);
  assert.match(reduced, /\.nk-row--out,\s*\.nk-row--in \{ animation: none; \}/);
  assert.match(read("src/components/ui/accordion.tsx"), /motion-reduce:transition-none/);
});

test("펼치기·고급 옵션은 transition — 여닫는 도중에 다시 눌러도 그 자리에서 되돌아간다", () => {
  assert.match(CSS, /\.nk-fold \{[^}]*grid-template-rows: 0fr;[^}]*visibility: hidden;[^}]*transition:/);
  assert.doesNotMatch(read("src/components/ui/accordion.tsx"), /className="[^"]*animate-accordion/);
  const print = CSS.slice(CSS.indexOf("@media print {"), CSS.indexOf("/* ─── 모바일 헤더"));
  assert.match(print, /\.nk-fold:not\(\[data-open="true"\]\) \{ display: none !important; \}\s*\.nk-fold\[data-open="true"\] \{ display: block !important; \}/);
  const fold = read("src/components/design/Foldout.tsx");
  assert.match(fold, /if \(open && !drawn\) setDrawn\(true\);/); // 없으면 눌러도 빈 칸만 열린다
  assert.match(fold, /\{drawn && children\}/); // 처음 펼치기 전에는 그리지 않는다(한자 서체 조각)
  for (const f of ["SmartResult", "DualResult", "SmartResultParent", "SmartResultRare"]) {
    const src = read(`src/components/design/${f}.tsx`);
    assert.match(src, /<Foldout open=\{open\}>/, f);
    assert.equal(src.split("<Foldout ").length, src.split("</Foldout>").length, f);
    assert.ok(src.split("aria-expanded={open}").length >= src.split("<Foldout ").length, `${f} — 여는 단추에 aria-expanded`);
  }
});

test("결과 탭 — 알약 하나가 옮겨 다니고(탭마다 바탕을 갈지 않는다), 처음 자리는 바로, 읽어 주지 않는다", () => {
  const tabs = SMART.slice(SMART.indexOf("function placeTabPill("), SMART.indexOf("function CategoryBanner("));
  assert.match(tabs, /ref=\{pillRef\}\s*aria-hidden="true"\s*className="nk-tab-pill"/);
  assert.match(tabs, /if \(first\) pill\.style\.transition = "none";/);
  assert.match(tabs, /useLayoutEffect\(\(\) => \{[\s\S]*?placeTabPill[\s\S]*?\}, \[active, tabKey\]\);/);
  assert.doesNotMatch(tabs, /background: isActive/);
});

test("모바일 메뉴 — 닫히는 동안 눌리지 않고, 닫힌 뒤에는 display: none, 아이콘은 aria-expanded 를 따라간다", () => {
  const mobile = CSS.slice(CSS.indexOf("/* ─── 모바일 헤더"), CSS.indexOf("한자 고르기 패널"));
  assert.match(mobile, /\.site-header-mobile \{[^}]*opacity: 0;[^}]*pointer-events: none;[^}]*display 160ms allow-discrete;/);
  assert.match(mobile, /@starting-style \{\s*\.site-header-mobile\.open \{/);
  assert.match(mobile, /\.site-header-burger\[aria-expanded="true"\] path:nth-child\(1\)/);
  assert.match(mobile, /@media \(prefers-reduced-motion: reduce\) \{\s*\.site-header-mobile,\s*\.site-header-burger-icon path \{ transition: none; \}/);
});

test("/evaluate·/compare·견본 화면에는 새 움직임이 없다", () => {
  const dirs = ["src/app/evaluate", "src/app/compare", "src/app/report-sample"];
  const queue = dirs.flatMap((d) => readdirSync(new URL(`../${d}`, import.meta.url)).filter((f) => /\.tsx?$/.test(f)).map((f) => `${d}/${f}`));
  // 그 화면이 불러오는 파일까지 따라간다(EvalBody·HanjaPickerPanel 같은 공용 컴포넌트)
  const seen = new Set();
  while (queue.length) {
    const f = queue.pop();
    if (seen.has(f)) continue;
    seen.add(f);
    for (const [, spec] of read(f).matchAll(/(?:from|import)\s*\(?\s*"((?:@\/|\.{1,2}\/)[^"]+)"/g)) {
      const base = spec.startsWith("@/") ? `src/${spec.slice(2)}` : posix.join(posix.dirname(f), spec);
      const hit = [base, `${base}.tsx`, `${base}.ts`, `${base}/index.tsx`, `${base}/index.ts`].find((p) => /\.tsx?$/.test(p) && existsSync(new URL(`../${p}`, import.meta.url)));
      if (hit) queue.push(hit);
    }
  }
  for (const must of ["EvalBody", "HanjaPickerPanel", "Header", "Primitives"]) assert.ok(seen.has(`src/components/design/${must}.tsx`), must);
  assert.ok(seen.has("src/components/ReportSampleEntry.tsx"));
  for (const f of seen) {
    if (f === "src/components/design/Primitives.tsx") continue; // 단추에 press 를 두는 곳 — 아래에서 기본값을 본다
    const src = read(f);
    assert.doesNotMatch(src, /nk-(press|fold|tab-pill|row)\b|<Foldout\b/, f);
    assert.doesNotMatch(src, /<Button\b(?:[^>]|=>)*?\spress(?=[\s=>/])/, f);
    assert.doesNotMatch(f, /components\/ui\/(button|accordion)\.tsx$/);
  }
  // 공용 단추는 켠 곳에서만 눌린다
  assert.match(read("src/components/design/Primitives.tsx"), /press = false,/);
});

test("담고 싶은 의미 — 화면과 서버의 상한이 같다(낱말 10개·30자)", () => {
  const page = read("src/app/search/page.tsx");
  const count = Number(page.match(/const MEANING_MAX_COUNT = (\d+);/)?.[1]);
  const length = Number(page.match(/const MEANING_MAX_LENGTH = (\d+);/)?.[1]);
  assert.equal(length, Number(read("../Application/Engines/Utils/MeaningKeywordHanja.cs").match(/MaxKeywordLength = (\d+);/)?.[1]));
  const dto = read("../Application/DTOs/SmartRecommendationRequestDto.cs");
  assert.match(dto, new RegExp(`\\[MaxLength\\(${count}\\b[^\\]]*\\]\\s*public List<string>\\? PreferredMeanings`));
});
