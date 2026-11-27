// 11/27 서버 갈래 '조화·설명'(BE-2 + 수리사격 결정)의 화면 문장 — `npm test`
// 수리사격을 통용 원형이정으로 바꿨다(백엔드 HarmonyEngine.SuriSagyeok — 사용자 결정 '추천대로'). 사이트가 계산법을 적는 두 곳(/method 조화 표·/evaluate 조화 카드 아래)이
// 백엔드 식과 같은 정의를 적는지 본다. 옛 산식(원격 = 이름 첫 글자 · 이격 = 이름 두 글자)을 적은 문장이 되살아나지 않게 한다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const read = (rel) => readFileSync(fileURLToPath(new URL(`../${rel}`, import.meta.url)), "utf8").replace(/\r\n/g, "\n");
const code = (s) => s.replace(/\{\/\*[\s\S]*?\*\/\}/g, "").replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:])\/\/.*$/gm, "$1");
const flat = (s) => s.replace(/\s+/g, " ");

const DEFINITION = "원격(이름 글자 합)·형격(성 + 이름 첫 글자)·이격(성 + 이름 첫 글자 뒤의 글자, 외자는 성만)·정격(성과 이름 전체)";

test("/method 조화 표와 /evaluate 조화 카드 아래 설명이 통용 원형이정 네 격을 적는다", () => {
  const method = code(read("src/app/method/page.tsx"));
  assert.ok(method.includes(`"${DEFINITION} 네 격의 전통 길흉 — 참고 지표"`), "/method HARMONY_ROWS 81수리");
  const result = flat(code(read("src/app/evaluate/EvaluateResult.tsx")));
  assert.ok(result.includes(`네 격은 ${DEFINITION}으로 셉니다.`), "/evaluate 조화 카드 아래");
  for (const src of [method, result]) {
    assert.doesNotMatch(src, /원격\s*\(?\s*=?\s*이름 첫 글자/);
    assert.doesNotMatch(src, /이격\s*\(?\s*=?\s*이름 (두 글자|전체)/);
  }
});

test("백엔드 식이 화면 문장과 같은 정의다 — 외자는 이격 = 성, 두 글자 이상은 원격 = 이름 합·이격 = 성 + 첫 글자 뒤의 합", () => {
  const engine = read("../Application/Engines/HarmonyEngine.cs");
  assert.match(engine, /public static \(int Won, int Hyeong, int I, int Jeong\) SuriSagyeok\(int surnameStrokes, IReadOnlyList<int> nameStrokes\)/);
  assert.match(engine, /return \(first, s \+ first, s, s \+ first\);\s*\/\/ 외자 — 이격은 성씨 획수만/);
  assert.match(engine, /return \(nameSum, s \+ first, s \+ \(nameSum - first\), s \+ nameSum\);/);
});
