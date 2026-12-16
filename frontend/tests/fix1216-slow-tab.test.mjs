// 2026-12-16 — 점검 목록(review1215) screen-3·screen-4 — `npm test`
//
//  1. 서버가 쉬다가 깨어나는 동안 도구 화면이 까닭 없이 멈춘 듯 보이던 것 — 화면을 열 때 깨우고, 5초 넘으면 하단 띠로 알린다
//  2. /search 결과에서 다른 탭을 보다가 새로 고치면 첫 탭으로 돌아가던 것 — 보던 탭을 기록 칸(history.state)에 적는다
//
// 실제 움직임(띠가 뜨고 사라짐·새로 고침 뒤 탭과 스크롤)은 브라우저로 확인했다. 여기서는 화면 코드가 그 장치를 잃지 않는지를 본다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { existsSync, readFileSync, readdirSync, statSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { join, relative, sep } from "node:path";

const SRC = fileURLToPath(new URL("../src/", import.meta.url));
const stripComments = (s) =>
  s
    .replace(/\{\/\*[\s\S]*?\*\/\}/g, "")
    .replace(/\/\*[\s\S]*?\*\//g, "")
    .replace(/(^|[^:"'`])\/\/.*$/gm, "$1");
const read = (rel) => stripComments(readFileSync(join(SRC, rel), "utf8").replace(/\r\n/g, "\n"));

function walk(dir) {
  return readdirSync(dir).flatMap((name) => {
    const p = join(dir, name);
    return statSync(p).isDirectory() ? walk(p) : /\.tsx?$/.test(name) ? [p] : [];
  });
}

/** 하단 띠를 다는 화면 → 그 파일과 켜는 조건 */
const STRIP = {
  search: ["app/search/page.tsx", "loading && !startedFromHome"],
  analysis: ["app/analysis/page.tsx", "loading"],
  twin: ["app/twin/page.tsx", "loading"],
  "dual-name": ["app/dual-name/page.tsx", "loading"],
  "parent-based": ["app/parent-based/page.tsx", "loading"],
  "rare-surname": ["app/rare-surname/page.tsx", "loading"],
  "pure-korean": ["app/pure-korean/page.tsx", "loading"],
  creative: ["app/creative/page.tsx", "loading"],
  "three-syllable": ["app/three-syllable/page.tsx", "loading"],
  "required-char": ["app/required-char/page.tsx", "loading"],
  company: ["app/company/CompanyForm.tsx", "loading"],
  ohaeng: ["app/ohaeng/OhaengClient.tsx", "loading"],
  // 후보 이름 비교(2026-12-16) — 폼과 결과를 한 클라이언트가 바꿔 그려 띠는 두 가지 밖에 하나
  compare: ["app/compare/CompareClient.tsx", "loading"],
};
/** 스스로 알리는 화면 — /evaluate 는 하단 띠 하나에 오류·다시 계산·완료까지 싣는다 */
const OWN = { evaluate: "app/evaluate/EvaluateClient.tsx" };

test("요청을 보내는 화면마다 늦어지면 알린다 — 새 도구를 더하면 이 표도 고친다", () => {
  for (const [tool, [file, when]] of Object.entries(STRIP)) {
    assert.equal(read(file).split(`<SlowServerNotice loading={${when}} />`).length - 1, 1, tool);
  }
  for (const [tool, file] of Object.entries(OWN)) assert.match(read(file), /slow\s*\? SERVER_WAKING_NOTICE/, tool);
  // loading 상태를 두는 화면 파일은 위 두 표가 전부다
  const known = new Set([...Object.values(STRIP).map(([f]) => f), ...Object.values(OWN)]);
  const found = walk(join(SRC, "app"))
    .map((f) => relative(SRC, f).split(sep).join("/"))
    .filter((rel) => /const \[loading, setLoading\] = useState/.test(read(rel)));
  assert.deepEqual(found.sort(), [...known].sort());
});

test("안내 문장과 5초는 한 곳에만 있다", () => {
  const owners = walk(SRC).filter((f) => /서버를 깨우는 중이에요/.test(stripComments(readFileSync(f, "utf8"))));
  assert.deepEqual(owners.map((f) => relative(SRC, f).split(sep).join("/")), ["lib/use-slow-notice.ts"]);
  const hook = read("lib/use-slow-notice.ts");
  assert.match(hook, /SLOW_NOTICE_MS = 5_000;/);
  // 요청이 끝나면 시계를 끄고 되돌린다 — 다음 요청이 처음부터 안내로 시작하지 않는다
  assert.match(hook, /if \(!loading\) return;\s*const timer = setTimeout\(\(\) => setSlow\(true\), SLOW_NOTICE_MS\);\s*return \(\) => \{\s*clearTimeout\(timer\);\s*setSlow\(false\);\s*\};\s*\}, \[loading\]\);\s*return loading && slow;/);
});

test("하단 띠 — 알림 영역은 늘 문서에 있고 글만 바뀐다, 클릭을 가로채지 않고 인쇄에 안 나온다", () => {
  const strip = read("components/design/SlowServerNotice.tsx");
  assert.match(strip, /return \(\s*<div\s+role="status"\s+aria-live="polite"\s+data-hide-print/);
  assert.match(strip, /const slow = useSlowNotice\(loading\);/);
  assert.match(strip, /\{slow && \([\s\S]*?>\s*\{SERVER_WAKING_NOTICE\}\s*<\/div>\s*\)\}/);
  assert.match(strip, /pointerEvents: "none"/);
});

test("백엔드를 부르는 도구 화면은 열릴 때 서버를 깨운다", () => {
  for (const tool of [...Object.keys(STRIP), ...Object.keys(OWN)]) {
    if (tool === "company") continue;
    const sources = ["layout.tsx", "page.tsx"].map((f) => `app/${tool}/${f}`).filter((f) => existsSync(join(SRC, f)));
    assert.equal(sources.map(read).join("\n").split("<ApiWarmup />").length - 1, 1, tool);
  }
  // /company 는 업종 목록을 스스로 받아 온다 — 깨우는 주소와 같다
  assert.match(read("app/company/CompanyForm.tsx"), /companyOptions\(\)/);
  const api = read("lib/api.ts");
  assert.match(api, /companyOptions\(\)[^{]*\{\s*return get\("\/company-names\/options"\);/);
  assert.match(api, /fetch\(`\$\{API_BASE\}\/company-names\/options`/);
});

test("같은 탭에서 10분 넘게 지난 뒤 도구 화면이 새로 뜨면 다시 깨운다(열어 둔 채로는 깨우지 않는다 — 그때는 5초 안내가 받는다)", () => {
  const warm = read("components/design/ApiWarmup.tsx");
  assert.match(warm, /const WARM_FOR_MS = 10 \* 60 \* 1000;/);
  assert.match(warm, /if \(age >= 0 && age < WARM_FOR_MS\) return;\s*window\.sessionStorage\.setItem\(SESSION_KEY, String\(now\)\);\s*\} catch \{\s*\}\s*warmUpApi\(\);\s*\}, \[\]\);/);
});

test("/search — 보던 탭을 이 기록 칸에 적고 되살릴 때 읽는다", () => {
  const page = read("app/search/page.tsx");
  // 지금 state 를 펼쳐 담는다 — 표와 Next 내부 값이 사라지면 결과도 못 되살리고 뒤로 가기가 문서를 새로 받는다
  assert.match(page, /window\.history\.replaceState\(\{ \.\.\.window\.history\.state, \[RESTORE_TAB_HISTORY_KEY\]: tab \}, ""\);/);
  assert.match(page, /const tab = state\?\.\[RESTORE_TAB_HISTORY_KEY\];\s*return typeof tab === "string" \? tab : null;/);
  assert.match(page, /outcome: storedOutcome\(found\.outcome\), tab: historyTab\(\) \}/);
  assert.match(page, /onTabSelect=\{markEntryTab\}/);
  // 되살린 그 결과에만 — 조건을 바꿔 새로 받은 결과는 첫 탭부터
  assert.match(page, /initialTab=\{outcome === seed\.outcome \? \(seed\.tab \?\? undefined\) : undefined\}/);
  // 새 추천은 표만 남기고 state 를 새로 쓴다 — 앞 결과의 탭이 남지 않는다
  assert.match(page, /window\.history\.replaceState\(\{ \[RESTORE_HISTORY_KEY\]: token \}, "",/);
});

test("/search — 되살리는 동안만 브라우저의 스크롤 고정을 끈다(보던 자리가 맨 아래로 끌려가지 않게)", () => {
  assert.match(
    read("app/search/page.tsx"),
    /if \(!seed\.outcome\) return;\s*onResultChange\(true\);\s*const root = document\.documentElement;\s*root\.style\.setProperty\("overflow-anchor", "none"\);\s*const release = \(\) => root\.style\.removeProperty\("overflow-anchor"\);\s*const timer = setTimeout\(release, 1000\);[\s\S]*?return \(\) => \{\s*cancelAnimationFrame\(frame\);\s*clearTimeout\(timer\);\s*release\(\);/
  );
});

test("/search — 떠날 때의 자리를 적어 두고 되살릴 때 한 번 쓴다(짧은 첫 문서 끝에서 멈추지 않게)", () => {
  const page = read("app/search/page.tsx");
  assert.match(page, /const y = savedScroll\(seed\.token\);\s*const frame = requestAnimationFrame\(\(\) => \{\s*dropSavedScroll\(\);\s*if \(y !== null\) window\.scrollTo\(\{ top: y, behavior: "instant" \}\);\s*\}\);/);
  // 다른 기록 칸의 자리는 쓰지 않는다
  assert.match(page, /return token && saved\?\.token === token && typeof saved\.y === "number" \? saved\.y : null;/);
  // 결과가 떠 있을 때만 적고, 통째로 되살아난 문서(bfcache)에서는 버린다
  assert.match(page, /if \(!outcome\) return;\s*const save = \(\) => saveScroll\(entryToken\.current\);\s*const restored = \(e: PageTransitionEvent\) => \{\s*if \(e\.persisted\) dropSavedScroll\(\);\s*\};\s*window\.addEventListener\("pagehide", save\);\s*window\.addEventListener\("pageshow", restored\);\s*return \(\) => \{\s*window\.removeEventListener\("pagehide", save\);\s*window\.removeEventListener\("pageshow", restored\);\s*\};\s*\}, \[outcome\]\);/);
  assert.match(page, /function dropSavedScroll\(\) \{\s*try \{\s*window\.sessionStorage\.removeItem\(RESTORE_SCROLL_KEY\);/);
  // 적는 값은 표와 숫자뿐 — 늘리면 처리방침 1항도
  assert.match(page, /JSON\.stringify\(\{ token, y: Math\.round\(window\.scrollY\) \}\)/);
});

test("결과 화면 — 결과에 없는 탭이면 첫 탭, 되살린 탭은 새로 본 것으로 세지 않는다", () => {
  const result = read("components/design/SmartResult.tsx");
  assert.match(result, /const restoredTab = categories\.some\(\(c\) => c\.type === initialTab\) \? initialTab : undefined;/);
  assert.match(result, /const initialTabType = restoredTab \?\? categories\[0\]\?\.type \?\? "standard";/);
  assert.match(result, /const \[tab, setTab\] = useState\(initialTabType\);/);
  assert.match(result, /if \(!restoredTab\) trackTabView\(initialTabType\);/);
  assert.match(result, /setTab\(t\);\s*onTabSelect\?\.\(t\);/);
});
