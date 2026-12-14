// /evaluate 입력 폼(EvaluateInput) 2026-11-27 버그 묶음 G-evaluate-input — `npm test`
//
// - evaluate-input-validation: 낱자모('ㅋㅋ')가 제출되고, 끝 공백('김 ')·영문 성('Kim')은 까닭 없이 '이름을 입력해주세요'로 잠겼다.
//   → 검사는 lib/name-input(다듬기·판정·문구) 하나로, 단추 글은 까닭마다, 성 칸에도 경고·aria-invalid.
// - evaluate-date-style-leak: <head> 에 넣고 지우지 않은 범위 없는 날짜 칸 규칙이 다른 화면의 생년월일을 빈칸처럼 보이게 했고,
//   /evaluate 안에서는 포커스 때 덮개와 기본 날짜 글자가 겹쳤다. → 폼 안의 <style>, 규칙은 .eval-date 아래로만.
// - labels-evaluate: 출생일 칸이 라벨과 이어져 있지 않았다. → <label htmlFor> ↔ 칸 id, 칸이 여럿인 절은 묶음 aria-labelledby.
// - evaluate-tone-help-text: 톤 도움말이 결과에 없는 줄('실제 톤')을 약속했다. → 실제 점수 규칙과 결과의 줄만 말한다
//   (톤이 닿는 두 길 — '톤 보너스' 줄(EvaluateToneBonus)과 '의미' 줄 +1(EvaluateMeaning 의 톤 가점, 검토 반영)).
// - evaluate-time-field-overflow: 375 폭에서 시각 칸이 카드 밖으로 밀리고 날짜 덮개가 달력 아이콘에 붙었다.
// - 2026-12-03 한자 이름 입력(K1 — docs/plan-hanja-input-2026-11.md §28): 이 폼은 한자로 친 이름(金瑞潤)을 한글 소리로 읽어 낸다. 옛 기대값
//   (한자는 '한글로만 입력해주세요. 한자는 … 한자 칸에서 고를 수 있어요.'로 막힘)은 새 꼴로 맞췄다 — 한자는 막지 않고, 한글·한자 밖의 글자는
//   '한글이나 한자로만', 소리를 정하지 못한 글자·사전에 없는 글자·자료를 기다림은 단추 글이 알린다. 소리 규칙 자체는 tests/hanja-name.test.mjs.
//
// 화면 컴포넌트(.tsx)는 node 로 읽을 수 없으므로 두 갈래로 본다:
// ① 폼 파일의 '성·이름 칸 검사(순수 함수)' 구역을 떼어 임시 .mts 로 써서 값으로 돌린다(그 구역은 lib/name-input 넷 ·
//    lib/hanja-name-script 의 hasHanja·hanjaNameProblem · lib/hanja-name-text 의 NAME_SCRIPT_ONLY 만 쓴다). 한자 쪽(convertNameEntry)은 구역 밖에서
//    구해 단추 글만 넘기므로 아래 form() 이 폼과 같은 조립을 한다(실제 역색인 public/data/hanja-reading/v1/readings.json).
// ② 그 함수들을 폼이 어떻게 잇는지·스타일·라벨·문구는 원문으로 고정한다(tests/evaluate-hanja-pages.test.mjs 와 같은 방식).
import { test } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, readdirSync, rmSync, statSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, relative } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

import "./resolve-ts.mjs";

const FRONT = fileURLToPath(new URL("../", import.meta.url));
const SRC = join(FRONT, "src");
/** 원문 — 줄바꿈을 LF 로(저장소가 core.autocrlf 라 작업 트리는 CRLF 일 수 있다) */
const readAt = (...p) => readFileSync(join(...p), "utf8").replace(/\r\n/g, "\n");
const INPUT_FILE = join(SRC, "components", "design", "EvaluateInput.tsx");
const input = readAt(INPUT_FILE);
/** 주석을 뺀 코드 — 옛 동작을 설명하는 주석의 낱말에 걸리지 않게 */
const code = (src) => src.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:])\/\/.*$/gm, "$1");
const inputCode = code(input);

/** `function 이름(` 줄부터 같은 들여쓰기의 닫는 `}` 줄까지 */
function functionBody(src, fn) {
  const head = new RegExp(`^([ \\t]*)(?:export )?(?:async )?function ${fn}\\(`, "m").exec(src);
  assert.ok(head, `${fn} 함수를 찾지 못했다`);
  const close = `\n${head[1]}}\n`;
  const end = src.indexOf(close, head.index);
  assert.ok(end > head.index, `${fn} 함수의 끝을 찾지 못했다`);
  return src.slice(head.index, end + close.length);
}

// ─── ① 성·이름 칸 검사 — 값 ───────────────────────────────────

const START = "// ── 성·이름 칸 검사(순수 함수) — 시작";
const END = "// ── 성·이름 칸 검사 — 끝";

async function loadCheckBlock() {
  const a = input.indexOf(START);
  const b = input.indexOf(END);
  assert.ok(a >= 0 && b > a, "EvaluateInput.tsx 의 '성·이름 칸 검사' 구역 표시 줄을 찾지 못했다");
  const block = input.slice(a, b);
  // 구역은 아래 다섯 이름 말고 파일의 다른 값을 쓰지 않는다(쓰면 여기서 떼어 돌릴 수 없다)
  assert.doesNotMatch(code(block), /\b(useState|useMemo|store|settled|committed|seed|React)\b/);
  const nameInputUrl = new URL("../src/lib/name-input.ts", import.meta.url).href;
  const scriptUrl = new URL("../src/lib/hanja-name-script.ts", import.meta.url).href;
  const textUrl = new URL("../src/lib/hanja-name-text.ts", import.meta.url).href;
  const head =
    `import { SURNAME_MAX_LENGTH, cleanNameInput, nameInputMessage, nameInputProblem, type NameInputProblem } from ${JSON.stringify(nameInputUrl)};\n` +
    `import { hasHanja, hanjaNameProblem } from ${JSON.stringify(scriptUrl)};\n` +
    `import { NAME_SCRIPT_ONLY } from ${JSON.stringify(textUrl)};\n`;
  const tail = "\nexport { NAME_MAX_LENGTH, NAME_FIELDS, SUBMIT_READY, checkNameField, shownProblem, nameFieldWarning, submitLabel };\n";
  const dir = mkdtempSync(join(tmpdir(), "fix1127-evaluate-input-"));
  try {
    const file = join(dir, "name-field-check.mts");
    writeFileSync(file, head + block + tail, "utf8");
    return await import(pathToFileURL(file).href);
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
}

const check = await loadCheckBlock();
const { SURNAME_MAX_LENGTH, nameInputProblem } = await import("../src/lib/name-input.ts");
const { convertNameEntry, parseReadingTable } = await import("../src/lib/hanja-name.ts");
const NAME_TEXT = await import("../src/lib/hanja-name-text.ts");
const TABLE = parseReadingTable(JSON.parse(readAt(FRONT, "public", "data", "hanja-reading", "v1", "readings.json")));

/**
 * 폼과 같은 조립 — canSubmit·단추 글 식은 아래 ② 가 원문으로 고정한다. settledJamo = 칸 줄을 맞춘 뒤에도 그 값 그대로인가.
 * 한자가 든 칸이 있으면 convertNameEntry(지금 값 · 역색인 · 고른 소리)로 낼 수 있는지와 단추 글(submitReadingLabel)을 정한다
 */
function form(last, first, { settledJamo = true, table = TABLE, failed = false, overrides = {} } = {}) {
  const lastCheck = check.checkNameField("lastName", last);
  const firstCheck = check.checkNameField("firstName", first);
  const lastSettled = lastCheck.problem === "jamo" && settledJamo;
  const firstSettled = firstCheck.problem === "jamo" && settledJamo;
  const hanja = lastCheck.hanja || firstCheck.hanja;
  const entry = convertNameEntry({ lastName: last, name: first }, table, overrides);
  const reading = hanja ? NAME_TEXT.submitReadingLabel(entry, { failed }) : null;
  return {
    last: lastCheck.value,
    first: firstCheck.value,
    entry,
    canSubmit: hanja
      ? entry.kind === "converted" &&
        nameInputProblem(entry.lastName, SURNAME_MAX_LENGTH) === null &&
        nameInputProblem(entry.name, check.NAME_MAX_LENGTH) === null
      : lastCheck.problem === null && firstCheck.problem === null,
    label: check.submitLabel(check.shownProblem(lastCheck, lastSettled), check.shownProblem(firstCheck, firstSettled), reading),
    lastWarning: check.nameFieldWarning("lastName", lastCheck, lastSettled),
    firstWarning: check.nameFieldWarning("firstName", firstCheck, firstSettled),
  };
}

const READY = "이 이름 살펴보기";
const JAMO_LAST = "성씨는 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.";
const JAMO_FIRST = "이름은 ㄱ·ㅏ 같은 낱자 없이 완성된 한글로 입력해주세요.";
/** 한글·한자 밖의 글자 — 이 폼은 한자도 받는다(옛 '한글로만 … 한자는 한글로 넣은 뒤 아래 한자 칸에서 고를 수 있어요.'는 지웠다) */
const SCRIPT_LAST = "성씨는 한글이나 한자로만 입력해주세요.";
const SCRIPT_FIRST = "이름은 한글이나 한자로만 입력해주세요.";

test("앞뒤 공백은 다듬어 받는다 — '김 '·' 김'·' 서윤 ' 은 제출되고, 다듬은 값이 나간다(EA-03 · CF-09)", () => {
  for (const [last, first] of [["김 ", "서윤"], [" 김", "서윤"], ["김", " 서윤 "], ["\t김\n", "서윤 "]]) {
    const f = form(last, first);
    assert.equal(f.canSubmit, true, JSON.stringify([last, first]));
    assert.equal(f.label, READY);
    assert.equal(f.lastWarning, null);
    assert.equal(f.firstWarning, null);
    assert.equal(f.last, "김");
    assert.equal(f.first, "서윤");
  }
  // 풀어 쓴 한글(NFD)은 모아서 보낸다
  const nfd = form("김".normalize("NFD"), "서윤".normalize("NFD"));
  assert.equal(nfd.canSubmit, true);
  assert.equal(nfd.first, "서윤");
});

test("낱자모만 든 이름은 제출되지 않는다 — 'ㅋㅋ'·'ㅅ'·성 'ㅅ'(EA-04 · CF-11)", () => {
  for (const [last, first, lastWarning, firstWarning] of [
    ["김", "ㅋㅋ", null, JAMO_FIRST],
    ["김", "ㅅ", null, JAMO_FIRST],
    ["김", "서ㅇ", null, JAMO_FIRST],
    ["ㅅ", "ㅅ", JAMO_LAST, JAMO_FIRST],
    ["ㄱ", "서윤", JAMO_LAST, null],
  ]) {
    const f = form(last, first);
    assert.equal(f.canSubmit, false, `${last}${first}`);
    assert.equal(f.label, "글자를 끝까지 입력해주세요", `${last}${first}`);
    assert.equal(f.lastWarning, lastWarning, `${last}${first}`);
    assert.equal(f.firstWarning, firstWarning, `${last}${first}`);
  }
});

test("한글을 치는 동안(칸 줄을 맞추기 전)의 첫 자음은 알리지 않는다 — 경고·단추 모양은 그대로, 제출은 막는다", () => {
  const typing = form("김", "서ㅇ", { settledJamo: false });
  assert.equal(typing.canSubmit, false, "낱자모가 남은 값은 보내지 않는다");
  assert.equal(typing.firstWarning, null);
  assert.equal(typing.label, READY, "음절마다 단추가 깜빡이지 않게");
  // 낱자모가 아닌 문제는 바로 알린다
  assert.equal(form("Kim", "서ㅇ", { settledJamo: false }).label, "성씨를 한글이나 한자로 입력해주세요");
  // 한자 키로 바꾸는 도중(瑞ㅇ)도 같다 — 알리지 않고 막는다
  const hanjaTyping = form("김", "瑞ㅇ", { settledJamo: false });
  assert.equal(hanjaTyping.canSubmit, false);
  assert.equal(hanjaTyping.firstWarning, null);
  assert.equal(hanjaTyping.label, READY);
  assert.equal(form("김", "瑞ㅇ").firstWarning, JAMO_FIRST, "칸 줄을 맞춘 뒤에도 남은 낱자모는 한글로 친 이름과 같은 문장");
  assert.equal(form("", "ㅅ", { settledJamo: false }).label, "성씨를 입력해주세요");
});

test("성 칸의 문제도 까닭과 함께 막는다 — 'Kim'·띄어쓰기·세 글자(성 칸 경고가 없던 것). 한자 성씨(金)는 이제 막지 않는다(K1)", () => {
  const kim = form("Kim", "서윤");
  assert.equal(kim.canSubmit, false);
  assert.equal(kim.label, "성씨를 한글이나 한자로 입력해주세요", "옛 단추는 이름이 있어도 '이름을 입력해주세요'였다");
  assert.equal(kim.lastWarning, SCRIPT_LAST);
  assert.equal(kim.firstWarning, null);

  // 옛 기대값: 막힘('성씨를 한글로 입력해주세요' · '성씨는 한글로만 … 한자 칸에서 고를 수 있어요.'). K1 뒤로는 김으로 읽어 낸다
  const han = form("金", "서윤");
  assert.equal(han.canSubmit, true);
  assert.equal(han.label, READY);
  assert.equal(han.lastWarning, null);
  assert.equal(han.entry.kind, "converted");
  assert.equal(han.entry.lastName, "김");
  // 한자 성씨 + 영문 이름 — 이름 칸이 까닭
  const hanKim = form("金", "Seoyun");
  assert.equal(hanKim.canSubmit, false);
  assert.equal(hanKim.label, "이름을 한글이나 한자로 입력해주세요");
  assert.equal(hanKim.firstWarning, SCRIPT_FIRST);
  // 한자 세 글자 성씨 — 성씨 칸의 길이(복성 2)
  const longHan = form("南宮金", "瑞潤");
  assert.equal(longHan.canSubmit, false);
  assert.equal(longHan.label, "성씨가 너무 길어요");
  assert.equal(longHan.lastWarning, `성씨는 ${SURNAME_MAX_LENGTH}글자까지 입력할 수 있어요.`);

  const spaced = form("남 궁", "민");
  assert.equal(spaced.label, "띄어쓰기 없이 입력해주세요");
  assert.equal(spaced.lastWarning, "성씨는 띄어 쓰지 말고 붙여서 입력해주세요.");

  const long = form("남궁민", "서");
  assert.equal(long.label, "성씨가 너무 길어요");
  assert.equal(long.lastWarning, `성씨는 ${SURNAME_MAX_LENGTH}글자까지 입력할 수 있어요.`);
  assert.equal(form("남궁", "민").canSubmit, true, "복성 두 글자");
});

test("이름 칸 — 한자는 소리로 읽어 낸다(K1), 영문·숫자·기호는 '한글이나 한자로만'. 옛 '한글로 입력해주세요'는 하나로 정리", () => {
  // 옛 기대값: 막힘('이름을 한글로 입력해주세요' · '이름은 한글로만 … 한자 칸에서 고를 수 있어요.'). K1 뒤로는 서윤으로 읽어 낸다
  const han = form("김", "瑞潤");
  assert.equal(han.canSubmit, true);
  assert.equal(han.label, READY);
  assert.equal(han.firstWarning, null);
  assert.deepEqual([han.entry.lastName, han.entry.name, han.entry.hanja], ["김", "서윤", "瑞潤"]);
  for (const first of ["Seoyun", "서윤2", "서윤!"]) {
    const f = form("김", first);
    assert.equal(f.canSubmit, false, first);
    assert.equal(f.label, "이름을 한글이나 한자로 입력해주세요", first);
    assert.equal(f.firstWarning, SCRIPT_FIRST, first);
  }
  // 단추 글도 칸 경고와 같은 뜻 — 옛 '성씨를/이름을 한글로 입력해주세요'는 한자를 받는 이 폼에서 한자를 지우라는 말로 읽혔다(검토 지적 12/03).
  // 한자 칸 + 영문(金 / 瑞潤a)도 같은 단추 글
  assert.equal(form("金", "瑞潤a").label, "이름을 한글이나 한자로 입력해주세요");
  assert.equal(form("Kim", "瑞潤").label, "성씨를 한글이나 한자로 입력해주세요");
  assert.doesNotMatch(inputCode, /"(성씨를|이름을) 한글로 입력해주세요"/);
  // 섞인 한자 — 한글 자리는 자동
  const mixed = form("김", "서潤");
  assert.equal(mixed.firstWarning, null);
  assert.equal(mixed.canSubmit, true);
  assert.deepEqual([mixed.entry.name, mixed.entry.hanja], ["서윤", "*潤"]);
  // 한자에 붙은 한글 밖의 글자는 한글로 친 이름과 같은 까닭 — 띄어쓰기·숫자
  const hanSpaced = form("김", "瑞 潤");
  assert.equal(hanSpaced.canSubmit, false);
  assert.equal(hanSpaced.label, "띄어쓰기 없이 입력해주세요");
  assert.equal(hanSpaced.firstWarning, "이름은 띄어 쓰지 말고 붙여서 입력해주세요.");
  const hanDigit = form("김", "瑞潤1");
  assert.equal(hanDigit.canSubmit, false);
  assert.equal(hanDigit.firstWarning, SCRIPT_FIRST);
  const spaced = form("김", "서 윤");
  assert.equal(spaced.label, "띄어쓰기 없이 입력해주세요");
  assert.equal(spaced.firstWarning, "이름은 띄어 쓰지 말고 붙여서 입력해주세요.");
});

test("한자 이름 — 소리를 정하지 못한 글자·사전에 없는 글자·자료를 기다림·받지 못함은 단추 글이 알리고 막는다(칸 경고는 없다 — 안내 묶음이 말한다)", () => {
  const choice = form("金", "樂潤");
  assert.equal(choice.canSubmit, false);
  assert.equal(choice.label, NAME_TEXT.SUBMIT_CHOICE_LABEL);
  assert.equal(choice.label, "한자 소리를 골라주세요");
  assert.equal(choice.firstWarning, null);
  // 고르면 낼 수 있다
  const picked = form("金", "樂潤", { overrides: { "name:0:樂": "락" } });
  assert.equal(picked.canSubmit, true);
  assert.equal(picked.label, READY);
  assert.equal(picked.entry.name, "락윤");

  const missing = form("金", "楽潤");
  assert.equal(missing.canSubmit, false);
  assert.equal(missing.label, NAME_TEXT.SUBMIT_NOT_IN_DICTIONARY_LABEL);

  const waiting = form("金", "瑞潤", { table: null });
  assert.equal(waiting.canSubmit, false);
  assert.equal(waiting.label, NAME_TEXT.SUBMIT_READING_LOADING_LABEL);
  const failed = form("金", "瑞潤", { table: null, failed: true });
  assert.equal(failed.label, NAME_TEXT.SUBMIT_READING_FAILED_LABEL);

  // 칸 문제가 먼저다(빈 칸 포함) — 한자 쪽 까닭은 칸이 모두 괜찮을 때만
  assert.equal(form("", "樂潤").label, "성씨를 입력해주세요");
  assert.equal(form("Kim", "樂潤").label, "성씨를 한글이나 한자로 입력해주세요");
  // 한자 이름 + 빈 성씨 — 낼 수 없다(바꾼 이름은 성씨 빈 값)
  const noSurname = form("", "瑞潤");
  assert.equal(noSurname.canSubmit, false);
  assert.equal(noSurname.label, "성씨를 입력해주세요");
  // 한자 이름 11자 — 이름 칸 길이
  const long = form("金", "瑞".repeat(11));
  assert.equal(long.canSubmit, false);
  assert.equal(long.label, "이름이 너무 길어요");
});

test("이름 길이 — 서버(NameEvaluateRequestDto)와 같이 10글자까지", () => {
  assert.equal(check.NAME_MAX_LENGTH, 10);
  assert.equal(form("김", "가나다라마바사아자차").canSubmit, true);
  const over = form("김", "가나다라마바사아자차카");
  assert.equal(over.canSubmit, false);
  assert.equal(over.label, "이름이 너무 길어요");
  assert.equal(over.firstWarning, "이름은 10글자까지 입력할 수 있어요.");
  // 서버 DTO 의 글자 수 — 바뀌면 폼의 한계도 함께
  const dto = readAt(FRONT, "..", "Application", "DTOs", "NameEvaluationResultDto.cs");
  assert.match(dto, /StringLength\(10, MinimumLength = 1, ErrorMessage = "이름은 1~10자여야 합니다\."\)\]\s*public string Name \{/);
  assert.match(dto, new RegExp(`StringLength\\(${SURNAME_MAX_LENGTH}, MinimumLength = 1, ErrorMessage = "성씨는 1~${SURNAME_MAX_LENGTH}자여야 합니다\\."\\)\\]\\s*public string LastName \\{`));
});

test("빈 칸 — 단추가 알리고(옛 문구 그대로) 칸 아래 경고는 띄우지 않는다", () => {
  for (const [last, first, label] of [
    ["", "", "이름을 입력해주세요"],
    ["", "서윤", "성씨를 입력해주세요"],
    ["  ", "서윤", "성씨를 입력해주세요"],
    ["김", "", "이름을 입력해주세요"],
    ["김", "   ", "이름을 입력해주세요"],
  ]) {
    const f = form(last, first);
    assert.equal(f.canSubmit, false);
    assert.equal(f.label, label, JSON.stringify([last, first]));
    assert.equal(f.lastWarning, null);
    assert.equal(f.firstWarning, null);
  }
  // 성 칸이 먼저 — 둘 다 문제면 성씨 까닭
  assert.equal(form("Kim", "ㅋㅋ").label, "성씨를 한글이나 한자로 입력해주세요");
  assert.equal(form("", "Seoyun").label, "성씨를 입력해주세요");
  assert.equal(form("", "Seoyun").firstWarning, SCRIPT_FIRST);
});

// ─── ② 폼이 검사를 잇는 방식 — 원문 ─────────────────────────────

test("폼은 다듬은 값으로 판정하고 그 값을 보낸다 — canSubmit 은 한자가 없으면 두 칸의 문제가 없을 때, 있으면 소리로 바꾼 값이 같은 검사를 지날 때(K1)", () => {
  assert.match(input, /import \{\s*SURNAME_MAX_LENGTH,\s*cleanNameInput,\s*nameInputMessage,\s*nameInputProblem,\s*type NameInputProblem,\s*\} from "@\/lib\/name-input";/);
  assert.match(inputCode, /const lastCheck = checkNameField\("lastName", lastName\);\s*const firstCheck = checkNameField\("firstName", firstName\);/);
  // 옛 꼴(K1 전): const canSubmit = lastCheck.problem === null && firstCheck.problem === null; — 한자가 없을 때의 갈래로 남았다
  assert.match(
    inputCode,
    /const canSubmit = hasHanjaNow\s*\? submitEntry\.kind === "converted" &&\s*nameInputProblem\(submitEntry\.lastName, SURNAME_MAX_LENGTH\) === null &&\s*nameInputProblem\(submitEntry\.name, NAME_MAX_LENGTH\) === null\s*: lastCheck\.problem === null && firstCheck\.problem === null;/
  );
  assert.match(inputCode, /const hasHanjaNow = lastCheck\.hanja \|\| firstCheck\.hanja;/);
  // 제출 판정은 지금 칸 값(원문 — NFC 전, 호환 한자 힌트), 화면 안내는 칸 줄을 맞춘 값(committed — 역시 원문)
  assert.match(inputCode, /const submitEntry = convertNameEntry\(\{ lastName, name: firstName \}, reading\.table, readingOverrides\);/);
  assert.match(
    inputCode,
    /const shownEntry = convertNameEntry\(\s*\{ lastName: committed\.lastName, name: committed\.firstName \},\s*reading\.table,\s*readingOverrides\s*\);/
  );
  assert.doesNotMatch(inputCode, /HANJA_GOES_IN_SLOTS|firstHanCodePoint/, "옛 '한자는 한글로 넣은 뒤 아래 한자 칸에서' 안내는 지웠다");
  assert.doesNotMatch(inputCode, /KOREAN_RE|lastValid|firstValid/, "옛 정규식 검사(다듬지 않은 값·낱자모 허용)가 남았다");
  assert.doesNotMatch(inputCode, />\s*한글로 입력해주세요\s*</, "옛 이름 칸 힌트는 lib/name-input 문구로 정리했다");
  // 제출 — 다듬은 값으로 칸을 다시 계산하고 보낸다
  const submit = functionBody(input, "handleSubmit");
  assert.match(submit, /if \(!canSubmit \|\| loading\) return;/);
  assert.match(submit, /const lastName = lastCheck\.value;\s*const firstName = firstCheck\.value;[\s\S]*const now = deriveSlots\(\{ lastName, firstName \}/);
  // 한자로 친 이름은 소리로 바꾼 값(한자로 친 칸의 한자는 친 글자, 한글로 친 칸은 칸 줄에서 고른 것). 옛 꼴: onSubmit?.({ lastName, firstName, …
  assert.match(submit, /const read = submitEntry\.kind === "converted" \? submitEntry : null;/);
  assert.match(submit, /onSubmit\?\.\(\{\s*lastName: read \? read\.lastName : lastName,\s*firstName: read \? read\.name : firstName,/);
  assert.match(
    submit,
    /hanja: read\?\.hanjaIn\.name \? read\.hanja : picked\.hanja,\s*lastHanja: read\?\.hanjaIn\.surname \? read\.lastHanja : picked\.lastHanja,\s*nameSource: read \? \{ \.\.\.typedName, overrides: readingOverrides \} : undefined,/
  );
  // 칸 줄을 맞추는 값도 같은 다듬기
  assert.match(functionBody(input, "settleable"), /const text = cleanNameInput\(value\);/);
  // 미리보기·글자 수도 다듬은 값
  assert.match(inputCode, /<NamePreview lastName=\{lastCheck\.value\} firstName=\{firstCheck\.value\} \/>/);
  assert.match(inputCode, /const total = \(lastCheck\.value \+ firstCheck\.value\)\.replace\(\/\\s\/g, ""\)\.length;/);
});

test("낱자모 안내는 칸 줄을 맞춘 그 값 그대로일 때만 — 맞춘 값(committed)과 지금 값을 견준다", () => {
  assert.match(inputCode, /const lastJamoSettled = lastCheck\.problem === "jamo" && committed\.lastName === lastName;/);
  assert.match(inputCode, /const firstJamoSettled = firstCheck\.problem === "jamo" && committed\.firstName === firstName;/);
  assert.match(inputCode, /const jamoPending = firstJamoSettled \|\| lastJamoSettled;/);
  assert.match(functionBody(input, "commitSettle"), /setCommitted\(\(prev\) =>\s*prev\.lastName === next\.lastName && prev\.firstName === next\.firstName\s*\? prev\s*: \{ lastName: next\.lastName, firstName: next\.firstName \}\s*\);/);
  assert.doesNotMatch(inputCode, /\bunsettled\b/);
});

test("성·이름 칸 모두 경고 문장·aria-invalid·aria-describedby 를 단다(성 칸에 없던 것)", () => {
  assert.match(inputCode, /const lastWarning = nameFieldWarning\("lastName", lastCheck, lastJamoSettled\);/);
  assert.match(inputCode, /const firstWarning = nameFieldWarning\("firstName", firstCheck, firstJamoSettled\);/);
  for (const [w, id, has, target] of [
    ["lastWarning", "lastHintId", "lastHasHanja", "surname"],
    ["firstWarning", "firstHintId", "firstHasHanja", "name"],
  ]) {
    // 한자로 친 칸은 안내 묶음(읽은 결과·사전에 없음)도 잇고, 막힘·소리 미정이 있는 칸에만 invalid(K1).
    // 옛 꼴: invalid={w !== null} describedBy={w !== null ? id : undefined}
    assert.match(
      inputCode,
      new RegExp(
        `invalid=\\{${w} !== null \\|\\| \\(${has} && noticeView\\?\\.invalid\\.${target} === true\\)\\}\\s*describedBy=\\{hanjaDescribedBy\\(${w} !== null \\? ${id} : undefined, ${has}\\)\\}`
      ),
      w
    );
    assert.match(inputCode, new RegExp(`\\{${w} !== null && \\(\\s*<FieldHint kind="warn" id=\\{${id}\\}>\\s*\\{${w}\\}\\s*</FieldHint>`), w);
  }
  const atom = functionBody(input, "Input");
  assert.match(atom, /aria-invalid=\{invalid \|\| undefined\}\s*aria-describedby=\{describedBy\}/);
  assert.match(functionBody(input, "FieldHint"), /<div\s+id=\{id\}/);
  // 단추 — 누를 수 있는지는 canSubmit, 글·모양은 화면에 알린 문제로
  assert.match(inputCode, /const buttonReady = canSubmit && !loading;/);
  assert.match(inputCode, /disabled=\{!buttonReady\}/);
  // 칸 문제가 없을 때의 한자 쪽 까닭(소리 고르기·사전에 없음·자료) — 단추 글·모양에도(K1)
  assert.match(inputCode, /\{loading \? "살펴보는 중이에요…" : submitLabel\(shownLast, shownFirst, readingLabel\)\}/);
  assert.match(inputCode, /const buttonLooksReady = shownLast === null && shownFirst === null && readingLabel === null && !loading;/);
  assert.match(inputCode, /const readingLabel = hasHanjaNow \? submitReadingLabel\(submitEntry, reading\) : null;/);
});

// ─── 날짜 칸 스타일 ──────────────────────────────────────────

function cssOf(src) {
  const m = /const EVAL_INPUT_CSS = `([\s\S]*?)`;/.exec(src);
  assert.ok(m, "EVAL_INPUT_CSS 를 찾지 못했다");
  return m[1];
}

/** 규칙의 선택자 목록들(@keyframes 안의 from·to, @media 머리는 뺀다) */
function selectorLists(css) {
  const lists = [];
  const flat = css.replace(/@keyframes[^{]*\{(?:[^{}]*\{[^{}]*\})*[^{}]*\}/g, ""); // 키프레임 덩이
  for (const m of flat.matchAll(/([^{}]+)\{[^{}]*\}/g)) {
    const sel = m[1].replace(/^[\s\S]*@media[^{]*\{/, "").trim();
    if (!sel || sel.startsWith("@")) continue;
    lists.push(sel);
  }
  return lists;
}

test("날짜 칸 규칙은 폼 안의 <style> 하나 — <head> 에 넣지 않고, 규칙은 모두 .eval-date·.eval-birth-row 아래(EA-12 · 다른 화면 누수)", () => {
  assert.doesNotMatch(inputCode, /document\.head|createElement\("style"\)|eval-input-style/);
  assert.equal([...inputCode.matchAll(/<style>\{EVAL_INPUT_CSS\}<\/style>/g)].length, 1);
  assert.equal([...inputCode.matchAll(/<style\b/g)].length, 1);
  const css = cssOf(input);
  const lists = selectorLists(css);
  assert.ok(lists.length >= 6, lists.join(" | "));
  for (const list of lists) {
    for (const sel of list.split(",").map((s) => s.trim())) {
      assert.match(sel, /^\.eval-(date|birth-row)\b/, `범위 없는 선택자: ${sel}`);
    }
    // Firefox 가 모르는 선택자는 다른 선택자와 한 규칙에 묶지 않는다(묶으면 규칙째 버려진다)
    if (list.includes("-webkit-")) assert.ok(!list.includes(","), list);
  }
  // 값이 있으면 기본 글자를 숨기고, 포커스 때 되살리며 덮개를 숨긴다(겹치지 않게)
  assert.match(css, /\.eval-date\[data-filled\] input\[type="date"\] \{ color: transparent; \}/);
  assert.match(css, /\.eval-date input\[type="date"\]:focus \{ color: var\(--color-text\); \}/);
  assert.match(css, /\.eval-date input\[type="date"\]::-webkit-datetime-edit \{ color: transparent; \}/);
  assert.match(css, /\.eval-date input\[type="date"\]:focus::-webkit-datetime-edit \{ color: var\(--color-text\); \}/);
  assert.match(css, /\.eval-date:focus-within \.eval-date-overlay \{ visibility: hidden; \}/);
  // 포커스 규칙이 '값 있음' 규칙보다 뒤(같은 우선순위 — 뒤가 이긴다)
  assert.ok(css.indexOf('.eval-date input[type="date"]:focus {') > css.indexOf('.eval-date[data-filled] input[type="date"]'));
  // 미리보기 등장 움직임은 그대로
  assert.match(css, /@keyframes evalFadeIn/);
  assert.match(inputCode, /animation: "evalFadeIn 220ms/);
});

test("날짜 칸 — 색은 인라인이 아니라 .eval-date 규칙이 정하고(포커스 규칙이 이기게), 덮개는 이름표·글 끊기", () => {
  const date = functionBody(input, "DateInput");
  assert.match(date, /<div className="eval-date" data-filled=\{value \? "" : undefined\} style=\{\{ position: "relative", minWidth: 0 \}\}>/);
  assert.match(date, /<input\s+id=\{id\}\s+type="date"/);
  assert.doesNotMatch(code(date), /color: value \?/, "인라인 색은 :focus 규칙을 이긴다");
  assert.match(date, /className="eval-date-overlay"\s+aria-hidden/);
  for (const re of [/left: 14,\s*right: 40,/, /overflow: "hidden",\s*textOverflow: "ellipsis",\s*whiteSpace: "nowrap",/]) assert.match(date, re);
});

test("화면 코드 어디에도 범위 없는 날짜 칸 글자 규칙이 없다 — /search·/twin 등 다른 화면의 생년월일은 기본 표시", () => {
  const offenders = [];
  const walk = (dir) => {
    for (const name of readdirSync(dir)) {
      const p = join(dir, name);
      if (statSync(p).isDirectory()) {
        if (name !== "data") walk(p);
      } else if (/\.(ts|tsx|css)$/.test(name)) {
        readAt(p)
          .split("\n")
          .forEach((line, i) => {
            if (/^\s*(\/\/|\/?\*)/.test(line)) return;
            if (/datetime-edit/.test(line) && !/^\s*\.eval-date\b/.test(line)) offenders.push(`${relative(SRC, p)}:${i + 1}`);
          });
      }
    }
  };
  walk(SRC);
  assert.deepEqual(offenders, []);
});

// ─── 라벨 ─────────────────────────────────────────────────────

test("출생일 칸은 라벨과 이어진다 — <label htmlFor> ↔ 날짜 칸 id(useId), 짝 없는 <label> 이 없다(PS-03)", () => {
  assert.match(inputCode, /const birthDateId = `\$\{uid\}-birth-date`;/);
  assert.match(inputCode, /<Section title="출생일" htmlFor=\{birthDateId\}>/);
  // 2026-12-14 부터 반쯤 친 값을 읽는 ref·onBlur·invalid 가 뒤에 붙는다(tests/fix1214-partial-input.test.mjs)
  assert.match(inputCode, /<DateInput\s+id=\{birthDateId\}\s+value=\{birth\}\s+onChange=\{setBirth\}\s/);
  const section = functionBody(input, "Section");
  assert.match(section, /<label htmlFor=\{htmlFor\} style=\{sectionTitleStyle\}>/);
  assert.match(section, /<span id=\{titleId\} style=\{sectionTitleStyle\}>/);
  // 이 파일의 모든 <label> 에 htmlFor 가 있다(DevTools FormLabelHasNeitherForNorNestedInput 0건)
  const labels = [...inputCode.matchAll(/<label\b[^>]*>/g)].map((m) => m[0]);
  assert.ok(labels.length > 0);
  for (const l of labels) assert.match(l, /htmlFor=/, l);
  // 칸이 여럿인 절 — 묶음이 제목을 이름으로 쓴다(성·이름 두 칸, 성별·톤 단추)
  assert.match(inputCode, /<Section title="이름" subtitle=\{`총 \$\{total\}자`\} titleId=\{nameTitleId\}>\s*<div\s+role="group"\s+aria-labelledby=\{nameTitleId\}/);
  assert.match(inputCode, /<Section title="성별" titleId=\{genderTitleId\}>[\s\S]*?labelledBy=\{genderTitleId\}/);
  assert.match(inputCode, /<Section title="톤" titleId=\{toneTitleId\}>[\s\S]*?labelledBy=\{toneTitleId\}/);
  const seg = functionBody(input, "Segmented");
  assert.match(seg, /role="group"\s+aria-labelledby=\{labelledBy\}/);
  assert.match(seg, /aria-pressed=\{active\}/);
  // 시각 칸은 제 이름표가 있다
  assert.match(inputCode, /aria-label="출생 시각 \(선택, 시주 반영\)"/);
});

// ─── 출생일·시각 줄 폭 ─────────────────────────────────────────

test("출생일·시각 줄 — 칸 나눔은 클래스 규칙(480px 이하 한 줄에 하나), 칸은 줄어들 수 있다(MP-10)", () => {
  const css = cssOf(input);
  assert.match(css, /\.eval-birth-row \{ grid-template-columns: minmax\(0, 1\.4fr\) minmax\(0, 1fr\); \}/);
  assert.match(css, /@media \(max-width: 480px\) \{ \.eval-birth-row \{ grid-template-columns: minmax\(0, 1fr\); \} \}/);
  const row = /<div\s+className="eval-birth-row"\s+style=\{\{([^}]*)\}\}/.exec(inputCode);
  assert.ok(row, "출생일 줄을 찾지 못했다");
  assert.doesNotMatch(row[1], /gridTemplateColumns/, "인라인 칸 나눔은 좁은 폭 규칙을 이긴다");
  assert.match(inputCode, /type="time"[\s\S]{0,400}?width: "100%",\s*minWidth: 0,/);
});

// ─── 톤 도움말 ────────────────────────────────────────────────

test("톤 도움말은 결과에 실제로 보이는 것만 말한다 — 엔진 규칙(±8·부드러운 톤의 된소리 감점·중립 0)과 결과의 '톤 보너스' 줄", () => {
  assert.doesNotMatch(inputCode, /실제 톤/);
  const flat = inputCode.replace(/\s+/g, " ");
  assert.ok(flat.includes("고른 톤에 이름의 자음·모음이 잘 맞으면 미학 점수에 톤 보너스가 붙고, 부드러운 톤인데 된소리(ㄲ·ㄸ·ㅃ·ㅆ·ㅉ)로 시작하는 음절이 있으면 줄어요."));
  assert.ok(flat.includes("붙거나 줄어든 톤 보너스는 결과의 미학 점수에 ‘톤 보너스’ 줄로 보여요."));
  assert.ok(flat.includes("중립을 고르면 톤은 점수에 들어가지 않아요."));
  // 옛 문장('붙거나 줄어든 점수는 … 톤 보너스 줄로')은 톤의 효과가 모두 그 줄에 있다고 읽혀 의미 +1 을 찾지 못하게 했다
  assert.ok(!flat.includes("붙거나 줄어든 점수는 결과의 미학 점수에"));
  // 그 줄이 결과 화면에 있다(이름을 바꾸면 이 도움말도 함께)
  assert.match(readAt(SRC, "app", "evaluate", "EvaluateResult.tsx"), /\{ label: "톤 보너스", value: data\.aesthetic\.toneBonus, max: 0, bonus: true(, detail: ax\?\.tone)? \}/);
  // 엔진 규칙 — 부드러운 톤만 된소리 첫소리로 깎고, 중립은 보너스 0
  const engine = readAt(FRONT, "..", "Application", "Engines", "AestheticEngine.cs");
  assert.match(engine, /\["soft"\] = new ToneProfile\s*\{[\s\S]*?PenaltyConsonants = new\[\] \{ 'ㄲ', 'ㄸ', 'ㅃ', 'ㅆ', 'ㅉ' \},\s*BonusPoints = 8/);
  assert.match(engine, /\["strong"\] = new ToneProfile\s*\{[\s\S]*?PenaltyConsonants = Array\.Empty<char>\(\),\s*BonusPoints = 8/);
  assert.match(engine, /\["neutral"\] = new ToneProfile \{ BonusPoints = 0 \}/);
  assert.match(engine, /if \(profile\.PenaltyConsonants\.Length > 0 && profile\.PenaltyConsonants\.Contains\(initChar\)\)/);
});

/** C# 메서드 — 시그니처 줄부터 같은 들여쓰기의 닫는 `}` 줄까지(readAt 이 줄바꿈을 LF 로 맞춘 원문) */
function csMethodBody(src, signature) {
  const at = src.indexOf(signature);
  assert.ok(at >= 0, `${signature} 를 찾지 못했다`);
  const lineStart = src.lastIndexOf("\n", at) + 1;
  const indent = /^[ \t]*/.exec(src.slice(lineStart))[0];
  const close = `\n${indent}}\n`;
  const end = src.indexOf(close, at);
  assert.ok(end > at, `${signature} 의 끝을 찾지 못했다`);
  return src.slice(at, end + close.length);
}

test("톤 도움말은 '의미' 줄의 톤 가점(+1)도 말한다 — AestheticEngine.EvaluateMeaning 의 톤 경로", () => {
  const flat = inputCode.replace(/\s+/g, " ");
  assert.ok(
    flat.includes(
      "또 이름 음절로 읽는 한자 가운데 고른 톤으로 분류된 글자가 하나라도 있으면(화면에 보이는 한자가 아니어도) 의미 점수가 1점 올라요. 이 1점은 따로 줄 없이 ‘의미’ 줄에 들어가요.",
    ),
  );
  // 결과 화면의 '의미' 줄(늘 그린다). 2026-11-27 미학 갈래 결정 B: 막대 만점은 서버가 주는 실제 최대(meaningMax — 중립 9·부드러운/강한 10,
  // 옛 백엔드면 10)라 고정 'max: 10' 대신 그 값을 본다 — 톤 가점 1점이 이 줄의 10점 만점을 채우는 것은 그대로다
  assert.match(readAt(SRC, "app", "evaluate", "EvaluateResult.tsx"), /\{ label: "의미", value: data\.aesthetic\.meaning, max: aesthetic\.meaningMax \|\| 10(, detail: ax\?\.meaning)? \}/);

  const engine = readAt(FRONT, "..", "Application", "Engines", "AestheticEngine.cs");
  // 고른 톤이 의미 평가로 들어가고, 원점수 ×0.10 이 '의미' 줄이다
  // 2026-12-08 결과지 풀이: 의미 원점수 산식이 MeaningPartsOf 로 옮겨 갔다(가감을 풀이 문장에도 넘긴다) — EvaluateMeaning 은 그 .Raw 를 돌려주는 한 줄
  assert.match(engine, /var meaningParts = MeaningPartsOf\(name, tone\);\s*int meaningRaw = meaningParts\.Raw;\s*breakdown\.MeaningScore = \(int\)\(meaningRaw \* 0\.10\);/);
  assert.match(engine, /private int EvaluateMeaning\(string name, string tone\) => MeaningPartsOf\(name, tone\)\.Raw;/);
  const meaning = csMethodBody(engine, "private (int Raw, List<string> WishHits, bool HasCategory, bool ToneMatch) MeaningPartsOf(string name, string tone)");
  // '1점' 이 참인 조건: 원점수가 10 단위(기본 70·카테고리 +20·톤 +10 — 합 100 이라 위 상한에 잘리지 않는다)
  assert.match(meaning, /int score = 70;/);
  assert.match(meaning, /if \(hanjaInfo\.Any\(h => h\.Category == "자연" \|\| h\.Category == "덕목" \|\| h\.Category == "개념"\)\)\s*\{\s*score \+= 20;/);
  assert.match(meaning, /if \(tone == "soft"\)\s*\{\s*if \(hanjaInfo\.Any\(h => h\.TonePref == HanjaData\.TonePreference\.Soft\)\)\s*\{\s*score \+= 10;/);
  assert.match(meaning, /else if \(tone == "strong"\)\s*\{\s*if \(hanjaInfo\.Any\(h => h\.TonePref == HanjaData\.TonePreference\.Strong\)\)\s*\{\s*score \+= 10;/);
  assert.match(meaning, /return \(Math\.Max\(0, Math\.Min\(100, score\)\), wishHits, hasCategory, toneMatch\);/);
  assert.doesNotMatch(meaning, /neutral/, "중립 톤은 의미 가점이 없다('중립을 고르면 톤은 점수에 들어가지 않아요')");
  // '화면에 보이는 한자가 아니어도' — 톤 가점은 음절마다 쓸 수 있는 글자 전부를 본다(보이는·고른 한자 인자 없음)
  assert.match(meaning, /var hanjaInfo = GetHanjaInfo\(name\);/);
  const info = csMethodBody(engine, "private List<HanjaData.HanjaInfo>? GetHanjaInfo(string name)");
  assert.match(info, /result\.AddRange\(HanjaSelector\.UsableByReading\(c\.ToString\(\)\)\);/);
});
