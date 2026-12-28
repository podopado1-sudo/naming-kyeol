/**
 * 2026-12-28 상호 결과 화면·안내 — 조각 줄이 같은 말을 되풀이하지 않고, 안내 글이 엔진이 실제로 하는 일을 말한다.
 */
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

const read = (p) => readFileSync(new URL(`../${p}`, import.meta.url), "utf8").replace(/\r\n/g, "\n");
const ENGINE = read("../Application/Engines/CompanyNamingEngine.cs");
const GUIDE = read("src/app/company/CompanyGuide.tsx");

test("조각의 뜻은 비었거나 표기와 같으면 그리지 않는다(빛 '빛' · 빛)", () => {
  assert.match(
    read("src/components/design/CompanyResult.tsx"),
    /\{p\.meaning && p\.meaning !== p\.symbol && \(\s*<span className="ml-1\.5 text-text-3">· \{p\.meaning\}<\/span>\s*\)\}/,
  );
});

test("FAQ 가 '앞부분만 따서 쓴다'고 한 어미는 엔진이 실제로 떼는 어미다 — '-는'(맛있는)은 떼지 않는다", () => {
  const endings = ENGINE.match(/AdjectiveEndings =\s*\{([^}]*)\}/)?.[1] ?? "";
  const one = ENGINE.match(/OneSyllableEndings = \{([^}]*)\}/)?.[1] ?? "";
  const line = GUIDE.match(/꾸미는 말 가운데 ([^.]*?)으로 끝나는 것은 앞부분만 따서 쓰고/)?.[1];
  assert.ok(line, "안내 문장이 없다");
  const named = [...line.matchAll(/'-([가-힣]+)'/g)].map((m) => m[1]);
  assert.deepEqual(named, ["한", "스러운", "로운", "다운"]);
  for (const e of named) assert.ok(endings.includes(`"${e}"`) || one.includes(`"${e}"`), e);
  assert.ok(!endings.includes('"는"') && !one.includes('"는"'));
});

test("영문 조어는 '라틴어 계열' — 엔진 문장과 안내가 같은 말을 쓴다(dolce·lago 는 이탈리아어)", () => {
  assert.match(ENGINE, /라틴어 계열 어근/);
  assert.match(GUIDE, /라틴어 계열 어근/);
  assert.doesNotMatch(ENGINE, /\$"라틴 어근/);
});
