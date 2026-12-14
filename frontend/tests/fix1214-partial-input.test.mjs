// 반쯤 친 생년월일·출생 시각 막기 고정(2026-12-14 버그 묶음 A) — `npm test`
//
// Chrome 의 날짜·시각 칸은 조각을 다 채우기 전까지 value 가 "" 이고 validity.badInput 만 true 다(input 사건도 없다).
// 옛 /evaluate 입력 폼·홈 Hero·/ohaeng 은 반쯤 친 값을 '넣지 않음'으로 알고 날짜 없이·시주 없이 계산했다(/ohaeng 은 '시각을 몰라 시주를 빼고'까지 적었다).
// 이제 lib/partial-input 이 칸 요소 꼴로 판정하고, 세 화면은 제출(그리고 칸을 떠날 때)에 칸에서 읽어 막고 그 칸에 문장을 띄운다.
// /analysis 는 noValidate 가 없는 <form> 이라 브라우저가 막는다 — 날짜 없는 시각 안내만 더했다.
// 순수 모듈은 값으로, 화면 파일(JSX)은 주석을 뺀 원문으로 본다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const P = await import("../src/lib/partial-input.ts");
const { problemField } = await import("../src/lib/ohaeng.ts");

// core.autocrlf 저장소라 작업 트리 파일은 CRLF 일 수 있다 — 줄 끝을 LF 로 맞춰 읽는다
const read = (rel) =>
  readFileSync(fileURLToPath(new URL(`../src/${rel}`, import.meta.url)), "utf8").replace(/\r\n/g, "\n");
/** 주석을 지운 소스 — 까닭을 적은 주석의 글자에 걸리지 않게(JSX 주석 포함) */
const code = (src) =>
  src
    .replace(/\{\/\*[\s\S]*?\*\/\}/g, "")
    .replace(/\/\*[\s\S]*?\*\//g, "")
    .replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

/** 칸 요소 꼴 — Chrome 이 보이는 세 상태 */
const partial = { value: "", validity: { badInput: true } };
const empty = { value: "", validity: { badInput: false } };
const filledDate = { value: "2024-03-15", validity: { badInput: false } };
const filledTime = { value: "09:30", validity: { badInput: false } };

test("isPartialInput — 값이 비었는데 badInput 일 때만", () => {
  assert.equal(P.isPartialInput({ value: "", badInput: true }), true);
  assert.equal(P.isPartialInput({ value: "", badInput: false }), false, "아예 빈 칸");
  assert.equal(P.isPartialInput({ value: "2024-03-15", badInput: false }), false, "다 친 칸");
  assert.equal(P.isPartialInput({ value: "2024-03-15", badInput: true }), false, "값이 있으면 그 값을 쓴다");
  assert.equal(P.isPartialInput(null), false, "칸을 못 찾음");
  assert.equal(P.isPartialInput(undefined), false);
});

test("fieldStateOf — 칸 요소의 value·validity.badInput 을 읽는다(validity 없는 꼴도)", () => {
  assert.deepEqual(P.fieldStateOf(partial), { value: "", badInput: true });
  assert.deepEqual(P.fieldStateOf(filledDate), { value: "2024-03-15", badInput: false });
  assert.deepEqual(P.fieldStateOf({ value: "" }), { value: "", badInput: false });
  assert.deepEqual(P.fieldStateOf({ value: "", validity: null }), { value: "", badInput: false });
  assert.equal(P.fieldStateOf(null), null);
});

test("partialBirthField — 생년월일 먼저, 그다음 시각", () => {
  assert.equal(P.partialBirthField(partial, partial), "date");
  assert.equal(P.partialBirthField(partial, empty), "date");
  assert.equal(P.partialBirthField(filledDate, partial), "time");
  assert.equal(P.partialBirthField(empty, partial), "time");
  assert.equal(P.partialBirthField(filledDate, filledTime), null);
  assert.equal(P.partialBirthField(empty, empty), null);
  assert.equal(P.partialBirthField(null, null), null);
});

test("문장 — 정한 두 문장이고, /ohaeng problemField 가 그 칸으로 읽는다", () => {
  assert.equal(P.PARTIAL_BIRTH_DATE, "생년월일을 끝까지, 달력에 있는 날짜로 넣어 주세요.");
  assert.equal(P.PARTIAL_BIRTH_TIME, "출생 시각을 끝까지 넣어 주세요(시·분·오전/오후). 모르면 비워 두세요.");
  assert.equal(P.partialBirthMessage("date"), P.PARTIAL_BIRTH_DATE);
  assert.equal(P.partialBirthMessage("time"), P.PARTIAL_BIRTH_TIME);
  assert.equal(problemField(P.PARTIAL_BIRTH_DATE), "date");
  assert.equal(problemField(P.PARTIAL_BIRTH_TIME), "time");
});

test("lib/partial-input 은 순수 모듈 — 클라이언트 지시어·React·브라우저 전역이 없다", () => {
  const src = code(read("lib/partial-input.ts"));
  assert.doesNotMatch(src, /"use client"|from "react"|\bwindow\b|\bdocument\b/);
});

test("/evaluate 입력 폼 — 제출할 때 칸에서 읽어 막고(맨 앞 검사 다음), 그 칸에 문장·aria-invalid·aria-describedby", () => {
  const src = code(read("components/design/EvaluateInput.tsx"));
  assert.match(src, /import \{ partialBirthField, partialBirthMessage \} from "@\/lib\/partial-input";/);
  const start = src.indexOf("function handleSubmit() {");
  assert.ok(start >= 0);
  const body = src.slice(start, src.indexOf("onSubmit?.({", start));
  assert.match(
    body,
    /if \(!canSubmit \|\| loading\) return;\s*const partial = partialBirthField\(birthDateRef\.current, birthTimeRef\.current\);\s*if \(partial\) \{\s*setPartialBirth\(partial\);\s*\(partial === "date" \? birthDateRef\.current : birthTimeRef\.current\)\?\.focus\(\);\s*return;\s*\}/
  );
  // 칸을 떠날 때 다시 보고 문장을 띄운다. 값이 바뀔 때는 띄운 문장을 지우거나 고치기만 한다(반박 검토 — 다 친 날짜의 한 조각을 지우면
  // Chrome 이 value "" 로 input 사건을 내 고치는 도중에 알림이 떴다)
  assert.match(src, /<DateInput\s+id=\{birthDateId\}\s+value=\{birth\}\s+onChange=\{setBirth\}\s+inputRef=\{birthDateRef\}\s+onCheck=\{recheckPartialBirth\}\s+onSettle=\{settlePartialBirth\}\s+invalid=\{partialBirth === "date"\}\s+describedBy=\{partialBirth === "date" \? partialBirthId : undefined\}/);
  assert.match(src, /<TimeInput\s+value=\{birthTime\}\s+onChange=\{setBirthTime\}\s+inputRef=\{birthTimeRef\}\s+onCheck=\{recheckPartialBirth\}\s+onSettle=\{settlePartialBirth\}\s+invalid=\{partialBirth === "time"\}/);
  assert.match(src, /const settlePartialBirth = \(\) =>\s*setPartialBirth\(\(prev\) => \(prev \? partialBirthField\(birthDateRef\.current, birthTimeRef\.current\) : null\)\);/);
  for (const fn of ["DateInput", "TimeInput"]) {
    const at = src.indexOf(`function ${fn}(`);
    const part = src.slice(at, src.indexOf("\n}\n", at));
    assert.match(part, /ref=\{inputRef\}/, fn);
    assert.match(part, /onBlur=\{onCheck\}/, fn);
    assert.match(part, /onChange\(e\.target\.value\);\s*onSettle\?\.\(\);/, fn);
    assert.doesNotMatch(part, /onChange\(e\.target\.value\);\s*onCheck\?\.\(\);/, fn);
    assert.match(part, /aria-invalid=\{invalid \|\| undefined\}/, fn);
    assert.match(part, /aria-describedby=\{describedBy\}/, fn);
  }
  // 문장 — 칸과 이어지고 뜨면 읽는다
  assert.match(src, /\{partialBirth && \(\s*<FieldHint kind="warn" id=\{partialBirthId\} alert>\s*\{partialBirthMessage\(partialBirth\)\}/);
  assert.match(src, /role=\{alert \? "alert" : undefined\}/);
  // 칸을 떠나도 친 조각이 보인다(날짜 칸 글자는 평소 투명 — 덮개가 대신 보인다)
  assert.match(src, /\.eval-date input\[type="date"\]\[aria-invalid="true"\]::-webkit-datetime-edit \{ color: var\(--color-text\); \}/);
  // 반쯤 친 날짜에는 '시각은 생년월일과 함께' 대신 반쯤 친 날짜 문장만
  assert.match(src, /\{birthTime && !birth && partialBirth !== "date" && \(/);
  // 단추 아래 '출생일 없이 진행하면 미학 점수만' 안내도 반쯤 친 날짜에는 싣지 않는다(단추가 막는데 진행하라고 말하게 된다 — 반박 검토)
  assert.match(src, /\{buttonLooksReady && !birth && partialBirth !== "date" && \(/);
});

test("홈 Hero — 두 단추 모두 이동 전에 막고, 격자 줄 아래 alert(성씨 칸 오류와 같은 꼴), 모드를 바꾸면 지운다", () => {
  const src = code(read("components/design/Hero.tsx"));
  assert.match(src, /import \{ partialBirthField, partialBirthMessage \} from "@\/lib\/partial-input";/);
  assert.match(src, /const birthTimeRef = useRef<HTMLInputElement \| null>\(null\);/);
  // 추천 — 성씨 검사 뒤, 빈 생년월일 검사 앞
  assert.match(src, /notifyField\(lastNameRef\.current\);\s*return;\s*\}\s*if \(blockPartialBirth\(\)\) return;\s*if \(!birth\) \{/);
  // 평가 — 이름 검사 뒤, 이동(start) 앞
  const evalClick = /const parts = splitFullName\(evalQuery\);([\s\S]*?)start\(\{\s*mode: "evaluate"/.exec(src);
  assert.ok(evalClick);
  assert.match(evalClick[1], /if \(blockPartialBirth\(\)\) return;\s*$/);
  // 칸 넷(두 모드 × 날짜·시각)이 모두 ref·onBlur·aria 를 단다
  assert.equal([...src.matchAll(/ref=\{birthTimeRef\}/g)].length, 2);
  assert.equal([...src.matchAll(/ref=\{birthRef\}/g)].length, 2);
  assert.equal([...src.matchAll(/onBlur=\{recheckPartialBirth\}/g)].length, 4);
  // 값이 바뀔 때는 지우거나 고치기만(새로 띄우는 것은 칸을 떠날 때·단추를 누를 때)
  assert.equal([...src.matchAll(/\(e\.target\.value\);\s*settlePartialBirth\(\);/g)].length, 4);
  assert.doesNotMatch(src, /\(e\.target\.value\);\s*recheckPartialBirth\(\);/);
  assert.match(src, /const settlePartialBirth = \(\) =>\s*setPartialBirth\(\(prev\) => \(prev \? partialBirthField\(birthRef\.current, birthTimeRef\.current\) : null\)\);/);
  // '자주 찾는' 이름 링크도 단추처럼 막는다(이름은 먼저 칸에 — 반박 검토)
  assert.match(src, /setEvalQuery\(n\);[\s\S]{0,400}?if \(blockPartialBirth\(\)\) return;\s*start\(\{ mode: "evaluate", name: n,/);
  assert.equal([...src.matchAll(/start\(\{\s*mode: "evaluate"/g)].length, 2);
  assert.equal([...src.matchAll(/aria-describedby=\{partialBirth === "(date|time)" \? partialBirthId : undefined\}/g)].length, 4);
  assert.equal(
    [...src.matchAll(/<p id=\{partialBirthId\} role="alert" style=\{\{ \.\.\.fieldErrorStyle, margin: "-4px 0 12px" \}\}>\s*\{partialBirthMessage\(partialBirth\)\}/g)].length,
    2
  );
  assert.match(src, /setMode\(t\.key\);\s*setPartialBirth\(null\);/);
});

test("/ohaeng — 반쯤 친 칸이 다른 검사보다 먼저, 칸을 떠날 때도 문장, 그 칸으로 커서", () => {
  const src = code(read("app/ohaeng/OhaengClient.tsx"));
  assert.match(src, /import \{ PARTIAL_BIRTH_DATE, PARTIAL_BIRTH_TIME, fieldStateOf, isPartialInput \} from "@\/lib\/partial-input";/);
  const start = src.indexOf("function handleSubmit(");
  const body = src.slice(start, src.indexOf("void run();", start));
  assert.match(body, /if \(loading\) return;\s*const partialDate = isPartialInput\(fieldStateOf\(dateRef\.current\)\);\s*const partialTime = isPartialInput\(fieldStateOf\(timeRef\.current\)\);/);
  assert.match(body, /\(partialDate \? PARTIAL_BIRTH_DATE : birthDateProblem\(birthDate, today \?\? todayKst\(\)\)\) \?\?\s*\(partialTime \? PARTIAL_BIRTH_TIME : birthTimeProblem\(birthTime\)\)/);
  assert.match(body, /if \(field === "date"\) dateRef\.current\?\.focus\(\);\s*else if \(field === "time"\) timeRef\.current\?\.focus\(\);/);
  assert.match(src, /ref=\{dateRef\}\s+id=\{dateId\}\s+type="date"/);
  assert.match(src, /ref=\{timeRef\}\s+id=\{timeId\}\s+type="time"/);
  assert.match(src, /onBlur=\{\(\) => checkPartialOnBlur\("date"\)\}/);
  assert.match(src, /onBlur=\{\(\) => checkPartialOnBlur\("time"\)\}/);
  // 칸 표시는 그대로 오류 문장이 정한다(problemField — 문장 머리 '생년월일'·'출생 시각')
  assert.match(src, /aria-invalid=\{errorField === "date" \|\| undefined\}/);
  assert.match(src, /aria-invalid=\{errorField === "time" \|\| undefined\}/);
  // 입력값을 남기지 않는 규칙은 그대로 — name 속성 없음
  assert.doesNotMatch(src, /\sname=/);
});

test("/analysis — 날짜 없는 시각 안내(/evaluate·홈 Hero 와 같은 말), 폼은 noValidate 없이 브라우저가 반쯤 친 칸을 막는다", () => {
  const src = code(read("app/analysis/page.tsx"));
  assert.match(src, /\{birthTime && !birthDate && \(\s*<p\s+id=\{ids\.timeHint\}[\s\S]*?출생 시각은 생년월일과 함께 넣어야 반영돼요\.\s*<\/p>/);
  assert.match(src, /ariaDescribedBy=\{birthTime && !birthDate \? ids\.timeHint : undefined\}/);
  assert.match(src, /timeHint: `\$\{uid\}-time-hint`,/);
  assert.doesNotMatch(src, /noValidate/);
});
