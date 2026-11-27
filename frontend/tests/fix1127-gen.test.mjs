// 생성 엔진 1단계(2026-11-27 서버 갈래 be1127-gen) 의 프런트 몫 — `npm test`
//
// '담고 싶은 의미' 키워드(결정 A): 서버가 키워드 뜻 한자(바다 → 海)로 한자 이름 탭 후보를 채점하고, 그 후보에만 평가 링크 한자
// (SmartNameCandidateDto.EvaluateHanja — "海*")를 싣는다. 프런트는 그 값을 받아 그대로 '상세 보기'·저장에 쓴다(standard 탭은
// normalizeSpecialtyTags 가 손대지 않는다). 안내 문구는 옛 '가산점이 부여돼요'(풀 진입 가점뿐이던 동작)에서 실제 동작으로 바꿨다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const { normalizeSpecialtyTags } = await import("../src/lib/specialty-candidates.ts");

const read = (rel) => readFileSync(fileURLToPath(new URL(`../src/${rel}`, import.meta.url)), "utf8");

test("standard 탭 후보의 서버 평가 링크 한자(evaluateHanja)는 그대로 지나간다", () => {
  const c = {
    name: "해선",
    fullName: "이해선",
    meaning: "바다 해 · 신선 선",
    hanja: "海仙",
    evaluateHanja: "海*",
    score: 83,
    tags: ["의미중심", "희귀도:40"],
    reasons: ["담고 싶은 의미 ‘바다’ — 海(바다 해)를 넣은 이름"],
    phonologyNotes: [],
  };
  const out = normalizeSpecialtyTags("standard", c);
  assert.equal(out.evaluateHanja, "海*");
  assert.equal(out.hanja, "海仙");
  // 키워드가 없던 후보(서버가 싣지 않음)는 예전처럼 비어 있다 — /evaluate 가 자동으로 고른다
  assert.equal(normalizeSpecialtyTags("standard", { ...c, evaluateHanja: undefined }).evaluateHanja, undefined);
});

test("결과 화면 카드·TopPick 이 후보의 evaluateHanja 를 '상세 보기'에 넘긴다", () => {
  const sr = read("components/design/SmartResult.tsx");
  assert.match(sr, /evaluateHanja: c\.evaluateHanja,/);
  assert.match(sr, /onDetail\(c\.fullName, c\.evaluateHanja\)/);
  assert.match(sr, /topPick\.candidate\.evaluateHanja/);
});

test("/search '담고 싶은 의미' 안내가 실제 동작(키워드 한자를 넣은 이름)을 말하고 옛 '가산점' 약속을 하지 않는다", () => {
  const page = read("app/search/page.tsx");
  assert.match(page, /뜻이 맞는 한자가 있으면 한자 이름 탭에서/);
  assert.match(page, /뜻이 맞는 한자를 찾지 못한 낱말은 반영되지 않아요/);
  assert.doesNotMatch(page, /가산점이 부여돼요/);
});

test("'담고 싶은 의미' 안내가 점수 하한(10위 − 10점)으로 키워드 카드가 0장인 경우를 약속하지 않는다", () => {
  // 서버 RankerEngine 은 10위보다 10점 넘게 낮은 키워드 후보를 올리지 않는다(허 + 바다는 키워드 없을 때와 같은 목록) —
  // '뜻이 맞는 한자가 있으면 … 함께 보여 드려요'만 쓰면 그 경우에 거짓 약속이 된다(2026-11-27 검토)
  const page = read("app/search/page.tsx");
  assert.match(page, /다른 추천보다 점수가 크게 낮지 않으면 함께 보여 드려요/);
  assert.doesNotMatch(page, /그 한자를 넣은 이름을 함께 보여 드려요/);
});

test("types.ts 의 evaluateHanja 설명이 서버가 싣는 standard 탭 경우를 적는다", () => {
  const types = read("lib/types.ts");
  assert.match(types, /SmartNameCandidateDto\.EvaluateHanja/);
  assert.doesNotMatch(types, /화면 전용\(서버 응답에 없다/);
});
