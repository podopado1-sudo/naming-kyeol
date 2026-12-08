// /evaluate 미학 표 — 2026-11-27 버그 목록 미학 갈래 고정 테스트 — `npm test`
//
// - surname-bonus-hidden: 복성·흔하지 않은 성씨 리듬 보정(서버 aesthetic.surnameBonus)을 표의 한 행으로 그린다 — 행 합 = 총점
// - aesthetic-subscore-max(결정 B): 리듬·의미 막대의 만점은 서버가 주는 실제 최대(rhythmMax·meaningMax — 2음절 리듬 18·중립 톤 의미 9)를 그리고,
//   화면이 엔진 규칙(70 + 5 × 경계 …)을 베끼지 않는다. 옛 백엔드(필드 없음)면 명목 만점 25·10
// - penalty-without-notes: 서버가 새로 다는 부정 연상·성씨 리듬 보정 노트가 노트 목록에서 맞는 극성(감점 ↔ 좋은 점)으로 그려진다
//
// 화면 파일은 소스 원문으로, 노트 극성은 lib/note-polarity.ts 값으로 본다. 표본 노트는 백엔드 AestheticEngine 의 문장 꼴(보간 자리는 지어낸 값).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import { isCautionNote } from "../src/lib/note-polarity.ts";

const read = (...parts) => readFileSync(fileURLToPath(new URL(`../${parts.join("/")}`, import.meta.url)), "utf8");
const result = read("src", "app", "evaluate", "EvaluateResult.tsx");

/** aestheticRows 배열 원문 — 행 순서·필드를 본다 */
function aestheticRowsSource() {
  const m = /const aestheticRows = \[([\s\S]*?)\]\.filter\(\(r\) => r\.max > 0 \|\| r\.value !== 0\);/.exec(result);
  assert.ok(m, "EvaluateResult.tsx 에서 aestheticRows 배열을 찾지 못했다");
  return m[1];
}

test("미학 표에 '성씨 리듬 보정' 행이 있다 — 값은 서버 surnameBonus, 가감 행(bonus), 0 이면 숨김, '감점' 행 바로 앞", () => {
  const rows = aestheticRowsSource();
  assert.match(rows, /\{ label: "성씨 리듬 보정", value: aesthetic\.surnameBonus \?\? 0, max: 0, bonus: true \}/);
  const labels = [...rows.matchAll(/label: "([^"]+)"/g)].map((x) => x[1]);
  assert.deepEqual(labels, ["발음", "리듬", "음절", "세대 중립", "의미", "톤 보너스", "성별 보너스", "성씨 리듬 보정", "감점"]);
});

test("리듬·의미 막대 만점은 서버가 준 실제 최대(옛 백엔드면 명목 25·10) — 화면은 만점을 계산하지 않는다", () => {
  const rows = aestheticRowsSource();
  assert.match(rows, /\{ label: "리듬", value: data\.aesthetic\.rhythm, max: aesthetic\.rhythmMax \|\| 25(, detail: ax\?\.rhythm)? \}/);
  assert.match(rows, /\{ label: "의미", value: data\.aesthetic\.meaning, max: aesthetic\.meaningMax \|\| 10(, detail: ax\?\.meaning)? \}/);
  // 발음·음절·세대 중립은 명목 만점 그대로(이름 길이 감점이 그 행의 평가다)
  assert.match(rows, /\{ label: "발음", value: data\.aesthetic\.pronunciation, max: 30(, detail: ax\?\.pronunciation)? \}/);
  assert.match(rows, /\{ label: "음절", value: data\.aesthetic\.syllable, max: 15(, detail: ax\?\.syllable)? \}/);
  // 엔진 규칙 복사 금지 — 리듬 원점수 70·경계 +5·×0.25 같은 산식이 화면 파일에 없다
  assert.doesNotMatch(result, /70\s*\+\s*5|\*\s*0\.25|RhythmMaxRaw/);
});

test("행 합 = 총점 — 표에 쓰는 미학 필드가 서버 총점 산식의 항목을 모두 덮는다", () => {
  const rows = aestheticRowsSource();
  for (const field of ["pronunciation", "rhythm", "syllable", "neutrality", "meaning", "toneBonus", "genderBonus", "surnameBonus", "penalty"]) {
    assert.match(rows, new RegExp(`aesthetic\\.${field}\\b`), `미학 표에 ${field} 행이 없다`);
  }
});

// 백엔드 AestheticEngine 의 새 노트 꼴(2026-11-27) — 부정 연상은 모두 '감점'(중립 막대), 성씨 리듬 보정은 + 면 좋은 점, − 면 '감점'.
const NOTE_CASES = [
  ["부정 연상 감점 — 이름의 '망' 음절(망하다 연상)", true],
  ["부정 연상 감점 — 이름의 '썩' 음절", true],
  ["부정 연상 감점 — 이름 속 '고독'", true],
  ["부정 연상 감점 — 성씨+이름이 '이상하다'로 읽힘", true],
  ["부정 연상 감점 — 성씨+이름이 '박한'으로 읽힘", true],
  ["부정 연상 감점 — 허+해 조합은 '허해지다'와 연상", true],
  ["성씨 리듬 보정 +5 — 복성 + 두 글자 이름(네 글자)", false],
  ["성씨 리듬 보정 +10 — 복성 + 외자 이름(세 글자)", false],
  ["성씨 리듬 보정 +5 — 흔하지 않은 성씨 + 두 글자 이름(세 글자)", false],
  ["성씨 리듬 보정 +10 — 복성 + 두 글자 이름(네 글자) · 받침 있는 복성 뒤 'ㅇ' 첫소리(소리가 이어짐)", false],
  ["성씨 리듬 보정 -10 — 복성 + 세 글자 이름(다섯 글자 — 길어서 감점)", true],
];

for (const [note, caution] of NOTE_CASES) {
  test(`새 미학 노트 극성: ${JSON.stringify(note)} → ${caution ? "감점·주의" : "좋은 점"}`, () => {
    assert.equal(isCautionNote(note), caution);
  });
}

test("새 미학 노트의 고정 문구가 백엔드 AestheticEngine.cs 에 있다(문구를 바꾸면 여기와 note-polarity 사례를 함께)", () => {
  const engine = read("..", "Application", "Engines", "AestheticEngine.cs");
  for (const piece of [
    "부정 연상 감점 — 이름의 '{syl}' 음절({v.Meaning} 연상)",
    "부정 연상 감점 — 이름의 '{syl}' 음절",
    "부정 연상 감점 — 이름 속 '{shown}'",
    "부정 연상 감점 — 성씨+이름이 '{shown}'{KoreanUtils.EuroRo(shown)} 읽힘",
    "성씨 리듬 보정 ",
    "복성 + 외자 이름(세 글자)",
    "복성 + 두 글자 이름(네 글자)",
    "글자 — 길어서 감점)",
    "흔하지 않은 성씨 + 두 글자 이름(세 글자)",
    "받침 있는 복성 뒤 'ㅇ' 첫소리(소리가 이어짐)",
  ]) {
    assert.ok(engine.includes(piece), `AestheticEngine.cs 에 '${piece}' 가 없다`);
  }
});
