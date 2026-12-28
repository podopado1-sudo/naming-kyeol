// 2026-12-28 글자 상세 제목에 훈을 넣어 보는 40쪽(lib/hanja-title.ts). 나머지 글자의 제목은 옛 틀 그대로여야 한다
// (네이버 유입이 가장 많은 쪽들이라 한꺼번에 바꾸지 않는다 — 사용자 결정).
import "./resolve-ts.mjs";
import assert from "node:assert/strict";
import { existsSync, readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import { test } from "node:test";

registerHooks({
  resolve(specifier, context, nextResolve) {
    if (!specifier.startsWith("@/")) return nextResolve(specifier, context);
    const base = new URL(`../src/${specifier.slice(2)}`, import.meta.url);
    const url = [base, new URL(`${base.href}.ts`)].find((u) => /\.\w+$/.test(u.pathname) && existsSync(u));
    return url.pathname.endsWith(".json")
      ? { url: url.href, format: "json", importAttributes: { type: "json" }, shortCircuit: true }
      : nextResolve(url.href, context);
  },
});
const { charTitle, GLOSS_TITLE_CHANGED, GLOSS_TITLE_CHARS } = await import("../src/lib/hanja-title.ts");
const { getAllDetailChars, getHanja } = await import("../src/lib/hanja-seo.ts");
const { GET } = await import("../src/app/sitemap-hanja.xml/route.ts");

test("훈을 넣은 제목 — 40자, 독음이 하나이고 '훈 음' 꼴이며 화면 큰 제목의 첫 훈과 같다", () => {
  assert.equal(GLOSS_TITLE_CHARS.size, 40);
  for (const char of GLOSS_TITLE_CHARS) {
    const rec = getHanja(char);
    assert.ok(rec && rec.m && rec.s, `${char} 상세 쪽이 없다`);
    assert.equal(rec.r.length, 1, `${char} 독음 ${rec.r.join("·")}`);
    assert.ok(!rec.nf, `${char} 는 이름에 피하는 글자`);
    const gloss = /^.\((.+)\) — 뜻·획수·오행$/u.exec(charTitle(char))?.[1] ?? "";
    assert.match(gloss, new RegExp(`^[가-힣]+( [가-힣]+)* ${rec.r[0]}$`), `${char} '${gloss}'`);
    assert.ok(rec.m.startsWith(gloss), `${char} 큰 제목은 '${rec.m}' 인데 검색 제목은 '${gloss}'`);
  }
  assert.equal(charTitle("抒"), "抒(풀 서) — 뜻·획수·오행");
  assert.equal(charTitle("祉"), "祉(복 지) — 뜻·획수·오행");
  assert.equal(charTitle("潤"), "潤(윤택할 윤) — 뜻·획수·오행");
  assert.equal(charTitle("素"), "素(본디 소) — 뜻·획수·오행");
});

test("훈은 사전에 있는 것만 — 이름 풀이용으로 앞에 붙인 훈(至 지극할 지 등)은 찾는 말이 아니다", () => {
  const dict = new Map();
  for (const line of readFileSync(new URL("../../data/data-naver.csv", import.meta.url), "utf8").split(/\r?\n/)) {
    const cols = line.split(",");
    if (cols.length >= 5) dict.set(cols[3], [...(dict.get(cols[3]) ?? []), ...cols[4].split("/").map((s) => s.trim())]);
  }
  for (const char of GLOSS_TITLE_CHARS) {
    const gloss = /\((.+)\)/.exec(charTitle(char))[1];
    assert.ok(dict.get(char)?.includes(gloss), `${char} '${gloss}' — 사전에는 ${dict.get(char)}`);
  }
  for (const char of "荷始至") assert.ok(!GLOSS_TITLE_CHARS.has(char), char);
});

test("나머지 글자의 제목은 옛 틀 그대로 — 전수", () => {
  const rest = getAllDetailChars().filter((c) => !GLOSS_TITLE_CHARS.has(c));
  assert.ok(rest.length > 8900, `${rest.length}자`);
  for (const char of rest) assert.equal(charTitle(char), `${char}(${getHanja(char).r.join("·")}) — 뜻·획수·오행`);
});

test("글자 사이트맵 — 제목이 바뀐 40쪽에만 바뀐 날을 적는다", async () => {
  const xml = await GET().text();
  const urls = xml.match(/<url>.*?<\/url>/g);
  assert.equal(urls.length, getAllDetailChars().length);
  const dated = urls.filter((u) => u.includes("<lastmod>"));
  assert.deepEqual(
    dated.map((u) => decodeURIComponent(/hanja\/([^<]+)<\/loc><lastmod>2026-12-28<\/lastmod><changefreq>/.exec(u)[1])).sort(),
    [...GLOSS_TITLE_CHARS].sort(),
  );
  assert.equal(GLOSS_TITLE_CHANGED, "2026-12-28");
});

test("제목은 한 곳에서 만들고 공유 제목도 같은 값을 쓴다", () => {
  const page = readFileSync(new URL("../src/app/hanja/[slug]/page.tsx", import.meta.url), "utf8");
  assert.equal(page.split("charTitle(char)").length, 2);
  assert.ok(!page.includes('record.r.join("·")}) — 뜻'));
  assert.equal(page.split("openGraph: { ...BASE_OPEN_GRAPH, title, description,").length, 3);
});
