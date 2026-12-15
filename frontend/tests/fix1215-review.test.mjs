// 2026-12-15 점검(review1215)에서 고친 화면 네 가지 — `npm test`
//
//  1. 생년월일 칸에 20240315 를 이어 치면 연도가 202403 이 되던 것 — 날짜 칸마다 네 자리 연도의 max
//  2. 휴대폰에서 추천 결과가 가운데부터 열리던 것 — 결과가 새로 뜬 순간에만 맨 위로
//  3. 홈에서 시작한 추천의 진행·실패가 화면 밖이던 것 — 폼 위에 그린다, 움직였으면 끌어온다
//  6. 사실과 다른 글 둘 — /dual-name 의 '의미 연결', /hanja 독음 쪽의 '인명용 한자는 모두 N자'
//
// 실제 움직임(연도 넘어가기·스크롤)은 브라우저로 확인했다. 여기서는 화면 코드가 그 장치를 잃지 않는지를 본다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync, statSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { join, relative, sep } from "node:path";

import "./resolve-ts.mjs";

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
    return statSync(p).isDirectory() ? walk(p) : /\.tsx$/.test(name) ? [p] : [];
  });
}

// 다른 화면이 부르지 않는 옛 디자인 파일 둘
const UNUSED = new Set(["components/design/SpecialtyBlocks.tsx", "components/design/SpecialtyPage.tsx"]);

test("날짜 칸의 범위 — 연도는 네 자리, 예정일을 막지 않는 넉넉한 끝", async () => {
  const { BIRTH_DATE_RANGE } = await import("../src/lib/birth-date-range.ts");
  assert.deepEqual({ ...BIRTH_DATE_RANGE }, { min: "1900-01-01", max: "2100-12-31" });
});

test("type=date 칸은 모두 네 자리 연도의 max 를 단다", () => {
  let seen = 0;
  for (const file of walk(SRC)) {
    const rel = relative(SRC, file).split(sep).join("/");
    if (UNUSED.has(rel)) continue;
    const code = read(rel);
    // JSX 속성만(앞이 공백) — CSS 선택자 input[type="date"] 는 아니다
    for (const m of code.matchAll(/\stype="date"/g)) {
      seen++;
      const open = code.slice(0, m.index).match(/<(\w+)(?![\s\S]*<\w+)[\s\S]*$/);
      const name = open[1];
      const tag = code.slice(open.index, m.index + 160);
      if (tag.includes("{...BIRTH_DATE_RANGE}") || /max=\{today\}/.test(tag)) continue;
      // 화면 안의 작은 입력 컴포넌트를 거치면 그 컴포넌트가 단다
      assert.ok(
        new RegExp(`function ${name}\\([\\s\\S]*?type=\\{type\\}\\s*\\{\\.\\.\\.\\(type === "date" \\? BIRTH_DATE_RANGE : null\\)\\}`).test(code),
        `${rel} <${name}> 날짜 칸에 max 가 없다`
      );
    }
  }
  assert.equal(seen, 11, "날짜 칸 수 — 새 칸을 더하면 max 를 확인하고 이 수를 고친다");
});

test("옛 디자인 파일 둘은 여전히 아무 화면도 부르지 않는다(날짜 칸에 max 가 없다)", () => {
  for (const file of walk(SRC)) {
    const rel = relative(SRC, file).split(sep).join("/");
    if (UNUSED.has(rel)) continue;
    assert.doesNotMatch(read(rel), /from "[^"]*(SpecialtyBlocks|SpecialtyPage)"/, rel);
  }
});

test("결과가 새로 뜬 순간에만 맨 위로 — 되살린 결과는 그대로", () => {
  const hook = read("lib/use-scroll-to-result.ts");
  assert.match(hook, /const wasShown = useRef\(shown\);/, "처음부터 있던 결과(되살림)는 세지 않는다");
  assert.match(hook, /if \(shown && !wasShown\.current\) window\.scrollTo\(\{ top: 0, behavior: "instant" \}\);\s*wasShown\.current = shown;\s*\}, \[shown\]\);/, "결과가 생길 때마다 다시 본다");
});

test("결과로 화면을 바꾸는 도구마다 그 장치를 쓴다(빈 결과는 폼이 남으니 올리지 않는다)", () => {
  const cond = {
    search: "outcome !== null",
    analysis: "result !== null",
    twin: "result !== null && submitted !== null && result.nameSets.length > 0",
    "dual-name": "candidates !== null && candidates.length > 0 && submitted !== null",
    "parent-based": "hasResult && results.length > 0 && submitted !== null",
    "rare-surname": "result !== null && result.candidates.length > 0 && submitted !== null",
    "required-char": "result !== null && result.data.totalCount > 0",
    "pure-korean": "result !== null && result.data.totalCount > 0",
    creative: "result !== null && result.data.totalCount > 0",
    "three-syllable": "result !== null && result.data.totalCount > 0",
  };
  for (const [tool, c] of Object.entries(cond)) {
    assert.ok(read(`app/${tool}/page.tsx`).includes(`useScrollToResult(${c});`), tool);
  }
});

test("/search — 홈에서 시작한 요청의 진행과 실패는 폼 위에, 실패는 다시 요청할 때까지", () => {
  const page = read("app/search/page.tsx");
  const form = page.indexOf("<form onSubmit={handleSubmit}");
  const progress = page.indexOf("{loading && startedFromHome && (");
  const failTop = page.indexOf("{failure && startedFromHome && (");
  const failForm = page.indexOf("{failure && !startedFromHome && <RecommendFailure");
  assert.ok(progress > 0 && progress < form, "진행이 폼 위");
  assert.ok(failTop > 0 && failTop < form, "홈에서 시작한 실패가 폼 위");
  assert.ok(failForm > form, "폼에서 누른 요청의 실패는 폼 안(제출 단추 위)");
  // 알림 영역은 늘 문서에 있고 안의 글만 바뀐다
  assert.match(page, /<div role="status" aria-live="polite">\s*\{loading && startedFromHome && \(/);
  // 요청이 실패했을 때 사라지는 알림을 함께 띄우지 않는다(두 번 읽힌다)
  const run = page.slice(page.indexOf("async function runRecommend("), page.indexOf("async function handleSubmit("));
  assert.match(run, /\} catch \(err\) \{\s*setFailure\(/);
  assert.match(run, /setStartedFromHome\(fromHome\);\s*setFailure\(null\);\s*setSlow\(false\);\s*setLoading\(true\);/);
  assert.equal(page.split("setFailure(null)").length - 1, 1, "실패 문장은 다시 요청할 때만 지운다");
  assert.match(page, /const timer = setTimeout\(\(\) => setSlow\(true\), SLOW_NOTICE_MS\);/);
  assert.match(page, /slow\s*\?\s*"서버를 깨우는 중이에요\. 길게는 1분 가까이 걸릴 수 있어요\."/);
});

test("/search — 실패 문장은 까닭을 읽어 주고, 화면 밖이면 한 번 끌어온다", () => {
  const page = read("app/search/page.tsx");
  const box = page.slice(page.indexOf("function RecommendFailure("), page.indexOf("function FormFallback("));
  assert.match(box, /ref=\{box\}\s*role="alert"/);
  assert.match(box, /<p>\{message\}<\/p>/);
  // 기다리는 동안 화면을 움직였으면 이 자리가 보이지 않는다 — 옛 알림(toast)은 화면에 붙어 있어 보였다
  assert.match(
    box,
    /useEffect\(\(\) => \{[\s\S]*?if \(top < STICKY_HEADER_PX \|\| bottom > window\.innerHeight\) el\.scrollIntoView\(\{ block: "center" \}\);\s*\}, \[\]\);/
  );
});

test("이중 이름 — 이 도구가 하지 않는 '의미 연결'·'같은 소리'를 말하지 않는다", () => {
  // 대응표에는 소리가 다른 관용 표기(John → 요한, Matthew → 마태)도 있어 '한글 표기'라고만 한다
  for (const rel of ["app/dual-name/page.tsx", "app/dual-name/layout.tsx", "components/design/DualResult.tsx"]) {
    assert.doesNotMatch(read(rel), /의미 연결|의미로 연결|음운·의미|발음·의미|음운과 의미|의미를 잇|같은 소리로|소리를 살린/, rel);
  }
  assert.match(read("components/design/SmartResult.tsx"), /"dual-name": "영어 이름의 한글 표기에 한자를 붙인 이름이에요"/);
  assert.match(read("app/guide/page.tsx"), /이 사이트의 도구는 소리를 맞추는 방식이에요/);
});

test("/hanja 독음 쪽 — 이 사전에 실린 수를 인명용 한자 전부라고 말하지 않는다", () => {
  const page = read("app/hanja/[slug]/page.tsx");
  assert.doesNotMatch(page, /인명용 한자는 모두/);
  assert.match(page, /읽는 인명용 한자는 이 사전에 \{chars\.length\}\s*자 실려 있습니다\./);
});
