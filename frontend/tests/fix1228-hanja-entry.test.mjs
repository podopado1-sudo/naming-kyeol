/**
 * 2026-12-28 — 이름 평가가 한자로 넣은 이름도 받는다는 것을 넣기 전에 알린다(그 전에는 한자를 쳐 봐야 알 수 있었다).
 * 예로 든 한자 이름이 화면이 말하는 그 소리로 정말 읽히는지도 함께 본다.
 */
import "./resolve-ts.mjs";
import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";

const read = (path) => readFileSync(new URL(`../${path}`, import.meta.url), "utf8").replace(/\r\n/g, "\n").replace(/\s+/g, " ");
const { convertNameEntry, parseReadingTable } = await import("../src/lib/hanja-name.ts");
const { SLOTS_EMPTY_GUIDE } = await import("../src/lib/hanja-pick-text.ts");
const table = parseReadingTable(JSON.parse(readFileSync(new URL("../public/data/hanja-reading/v1/readings.json", import.meta.url), "utf8")));

const INPUT = read("src/components/design/EvaluateInput.tsx");
const HERO = read("src/components/design/Hero.tsx");
const GUIDE = read("src/app/evaluate/EvaluateHanjaGuide.tsx");

test("평가 화면: 이름을 넣기 전에 한자로도 넣을 수 있다고 말한다 — 소개·칸 예시·칸 아래 안내·설명 글", () => {
  assert.ok(INPUT.includes("이미 정한 한자 이름은 金瑞潤처럼 한자로 바로 넣어도 됩니다."));
  assert.ok(INPUT.includes('placeholder="예: 서윤·瑞潤"'));
  assert.match(SLOTS_EMPTY_GUIDE, /^한글로 넣어도, 金瑞潤처럼 한자로 넣어도 됩니다\./);
  assert.ok(GUIDE.includes('<Faq q="이름을 한자로 넣어도 되나요?">'));
});

test("홈 '이름 평가' 탭도 같은 말을 한다", () => {
  assert.ok(HERO.includes('placeholder="예: 김서준·金瑞俊"'));
  assert.ok(HERO.includes("평가할 이름을 한글이나 한자로 입력하세요(예: 김서준, 金瑞俊)."));
});

test("예로 든 한자 이름은 말한 그 소리로 읽힌다 — 성만 한글로 넣어도", () => {
  const sound = (lastName, name) => {
    const r = convertNameEntry({ lastName, name }, table);
    assert.equal(r.kind, "converted", `${lastName}${name}`);
    return r.lastName + r.name;
  };
  assert.equal(sound("金", "瑞潤"), "김서윤");
  assert.equal(sound("김", "瑞潤"), "김서윤");
  assert.equal(sound("金", "瑞俊"), "김서준");
});
