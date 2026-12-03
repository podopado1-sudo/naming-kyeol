// 한자로 넣은 이름을 한글 소리로 읽는 순수 함수(lib/hanja-name.ts convertNameEntry · lib/hanja-name-script.ts) — `npm test`
//
// 2026-12-03 한자 이름 입력(인계 §3 4번 — docs/plan-hanja-input-2026-11.md §28). 표는 커밋된 역색인(public/data/hanja-reading/v1/readings.json).
// 이 파일의 호환 한자·BMP 밖 글자는 String.fromCodePoint 로만 적는다(글자로 적으면 편집 도구의 NFC 가 통합 한자로 바꾼다 — hanja-pick.test.mjs 가 훑는다).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const NAME = await import("../src/lib/hanja-name.ts");
const SCRIPT = await import("../src/lib/hanja-name-script.ts");
const PICK = await import("../src/lib/hanja-pick.ts");
const INPUT = await import("../src/lib/name-input.ts");
const PARAMS = await import("../src/app/evaluate/evaluate-params.ts");
const SPLIT = await import("../src/lib/name-split.ts");
const { convertNameEntry, parseReadingTable, readingKey, LATER_DUEUM_DEFAULT, HANJA_READING_FILE } = NAME;

const here = (rel) => fileURLToPath(new URL(rel, import.meta.url));
const RAW = JSON.parse(readFileSync(here("../public/data/hanja-reading/v1/readings.json"), "utf8"));
const TABLE = parseReadingTable(RAW);
const U = (...cps) => String.fromCodePoint(...cps);

/** 결과를 한 줄로 — 사례표 비교용 */
function brief(r) {
  switch (r.kind) {
    case "converted":
      return `converted ${r.lastName}/${r.name} h=${r.hanja} lh=${r.lastHanja}`;
    case "choice":
      return `choice ${r.chars.filter((c) => c.chosen === null).map((c) => `${c.character}[${c.options.join("/")}]`).join(" ")}`;
    case "blocked":
      return r.issue.code === "input"
        ? `blocked input ${r.issue.target} ${r.issue.problem}`
        : `blocked not_in_dictionary ${r.issue.target} ${r.issue.index} ${r.issue.character}`;
    default:
      return r.kind;
  }
}
const run = (last, name, overrides) => convertNameEntry({ lastName: last, name }, TABLE, overrides);
const sourceOf = (r, character, target) => r.chars.find((c) => c.character === character && (!target || c.target === target))?.source;

test("고정 주소·상수 — 역색인은 hanja-pick/v1 밖의 새 폴더, 이름 둘째부터 두음 꼴은 련렬례률륜륭, 이름 10자는 /evaluate 와 같다", () => {
  assert.equal(HANJA_READING_FILE, "/data/hanja-reading/v1/readings.json");
  assert.ok(!HANJA_READING_FILE.startsWith(PICK.HANJA_PICK_BASE), "hanja-pick/v1 의 파일 집합은 서버·프런트 테스트가 고정한다");
  assert.equal(LATER_DUEUM_DEFAULT, "련렬례률륜륭");
  assert.equal(NAME.NAME_READING_MAX_LENGTH, PARAMS.EVAL_NAME_MAX_LENGTH);
  assert.equal(SCRIPT.EVALUATE_NAME_MAX_LENGTH, PARAMS.EVAL_NAME_MAX_LENGTH);
  assert.equal(readingKey("name", 1, "蓮"), "name:1:蓮");
  assert.equal(readingKey("surname", 0, "南宮"), "surname:0:南宮");
});

test("사례표 — 설계 §3-4(검토 반영: 한자가 없으면 plain, 한글 아닌 글자·공백·낱자모는 한글로 친 이름과 같은 판정)", () => {
  const cases = [
    // [성, 이름, 고른 소리, 기대]
    ["金", "瑞潤", undefined, "converted 김/서윤 h=瑞潤 lh="],
    ["南宮", "瑞潤", undefined, "converted 남궁/서윤 h=瑞潤 lh="],
    ["南", "宮瑞潤", undefined, "converted 남/궁서윤 h=宮瑞潤 lh="],
    ["허", "瑞潤", undefined, "converted 허/서윤 h=瑞潤 lh="],
    ["김", "瑞윤", undefined, "converted 김/서윤 h=瑞 lh="],
    ["金", "서윤", undefined, "converted 김/서윤 h= lh="],
    ["金", "", undefined, "converted 김/ h= lh="],
    ["李", "瑞蓮", undefined, "converted 이/서연 h=瑞蓮 lh="],
    ["李", "瑞蓮", { "name:1:蓮": "련" }, "converted 이/서련 h=瑞蓮 lh="],
    ["李", "瑞蓮", { "surname:0:李": "리" }, "converted 리/서연 h=瑞蓮 lh="],
    [U(0xf9e1), U(0xf999) + "姬", undefined, "converted 이/연희 h=蓮姬 lh="],
    ["柳", "智玲", undefined, "converted 유/지령 h=智玲 lh="],
    ["林", "秀林", undefined, "converted 임/수림 h=秀林 lh="],
    ["林", "秀" + U(0xf9f4), undefined, "converted 임/수임 h=秀林 lh="],
    ["羅", "羅溫", undefined, "converted 나/나온 h=羅溫 lh="],
    ["朴", "載龍", undefined, "converted 박/재룡 h=載龍 lh="],
    ["崔", "成烈", undefined, "converted 최/성열 h=成烈 lh="],
    ["金", "樂潤", undefined, "choice 樂[낙/락/악/요]"],
    ["金", U(0xf95c) + "潤", undefined, "converted 김/락윤 h=樂潤 lh="],
    ["朴", "金順", undefined, "choice 金[금/김]"],
    ["朴", U(0xf90a) + "順", undefined, "converted 박/금순 h=金順 lh="],
    ["丁", "瑞潤", undefined, "converted 정/서윤 h=瑞潤 lh=丁"],
    ["劉", "瑞潤", undefined, "converted 유/서윤 h=瑞潤 lh=劉"],
    ["愼", "瑞潤", undefined, "choice 愼[신/진]"],
    ["車", "瑞潤", undefined, "converted 차/서윤 h=瑞潤 lh="],
    ["浪", "瑞潤", undefined, "converted 랑/서윤 h=瑞潤 lh="],
    ["髙", "瑞潤", undefined, "blocked not_in_dictionary surname 0 髙"],
    ["金", "楽潤", undefined, "blocked not_in_dictionary name 0 楽"],
    ["金", "乐", undefined, "blocked not_in_dictionary name 0 乐"],
    ["金", "国", undefined, "converted 김/국 h=国 lh="],
    ["金", "病潤", undefined, "converted 김/병윤 h=病潤 lh="],
    // 한자가 없으면 늘 plain — 지금 검사(lib/name-input · canAutoEvaluate)가 판정한다
    ["K", "imSeoyun", undefined, "plain"],
    ["김", "서윤1", undefined, "plain"],
    ["김", "서 윤", undefined, "plain"],
    ["김", "서윤".normalize("NFD"), undefined, "plain"],
    ["", "", undefined, "plain"],
    // 한자가 있으면 한자를 자리 표시로 바꿔 같은 검사 — 한글로 친 이름과 같은 까닭
    ["金", "瑞潤1", undefined, "blocked input name not-hangul"],
    ["金", "瑞 潤", undefined, "blocked input name space"],
    ["金", "瑞ㅇ", undefined, "blocked input name jamo"],
    ["金", "瑞" + U(0xfa6e), undefined, "blocked input name not-hangul"],
    ["Kim", "瑞潤", undefined, "blocked input surname not-hangul"],
    ["金", "瑞" + U(0xd83d, 0xde00), undefined, "blocked input name not-hangul"],
    ["南宮金", "瑞潤", undefined, "blocked input surname too-long"],
    ["金", "瑞".repeat(11), undefined, "blocked input name too-long"],
    // 사전에 없는 글자 — BMP 밖 글자도 서로게이트를 가르지 않고 한 글자로
    [U(0x20000), "瑞潤", undefined, "blocked not_in_dictionary surname 0 " + U(0x20000)],
    // 알려진 한계 — 사전 독음 그대로(궉씨로 읽지 못한다)
    ["鴌", "瑞潤", undefined, "converted 봉/서윤 h=瑞潤 lh=鴌"],
  ];
  for (const [last, name, overrides, expected] of cases) {
    assert.equal(brief(run(last, name, overrides)), expected, JSON.stringify([last, name, overrides]));
  }
  assert.equal(convertNameEntry({ lastName: "金", name: "瑞潤" }, null).kind, "needs-table");
  assert.equal(convertNameEntry({ lastName: "김", name: "서윤" }, null).kind, "plain", "한자가 없으면 표가 없어도 plain");
  // 표가 없어도 막을 것은 막는다(홈 Hero 의 동기 판정과 같은 결과)
  assert.equal(brief(convertNameEntry({ lastName: "金", name: "瑞 潤" }, null)), "blocked input name space");
});

test("source — 성씨 표·자리 규칙·입력기 힌트·고른 소리가 어디서 왔는지", () => {
  const a = run("李", "瑞蓮");
  assert.equal(sourceOf(a, "李"), "rule");
  assert.equal(sourceOf(a, "瑞"), "only");
  assert.equal(sourceOf(a, "蓮"), "rule");
  assert.equal(sourceOf(run(U(0xf9e1), U(0xf999) + "姬"), "李"), "typed");
  assert.equal(sourceOf(run(U(0xf9e1), U(0xf999) + "姬"), "蓮"), "typed");
  assert.equal(sourceOf(run("李", "瑞蓮", { "name:1:蓮": "련" }), "蓮"), "user");
  assert.equal(sourceOf(run("金", "瑞潤"), "金"), "surname");
  assert.equal(sourceOf(run("金", U(0xf95c) + "潤"), "樂"), "typed");
  assert.equal(sourceOf(run("金", "樂潤"), "樂"), "open");
  // 성씨 金 을 호환 코드(U+F90A '금')로 쳐도 성씨 표(김 하나)가 이긴다
  const f90a = run(U(0xf90a), "瑞潤");
  assert.equal(brief(f90a), "converted 김/서윤 h=瑞潤 lh=");
  assert.equal(sourceOf(f90a, "金"), "surname");
});

test("자리 규칙 — 성씨·이름 첫 글자는 두음 꼴, 둘째부터 본음, 본음이 련렬례률륜륭이면 두음 꼴", () => {
  // 짝 글자: [글자, 본음, 두음 꼴]
  const later = [["蓮", "련", "연"], ["烈", "렬", "열"], ["禮", "례", "예"], ["律", "률", "율"], ["倫", "륜", "윤"]];
  const plainOriginal = [["林", "림", "임"], ["玲", "령", "영"], ["龍", "룡", "용"], ["羅", "라", "나"], ["理", "리", "이"]];
  for (const [ch, original, dueum] of [...later, ...plainOriginal]) {
    assert.deepEqual([...TABLE.readings.get(ch)].sort(), [original, dueum].sort(), ch);
    const first = run("김", ch + "瑞");
    assert.equal(first.name, dueum + "서", `${ch} 이름 첫 글자`);
    const second = run("김", "瑞" + ch);
    const expected = LATER_DUEUM_DEFAULT.includes(original) ? dueum : original;
    assert.equal(second.name, "서" + expected, `${ch} 이름 둘째 글자`);
    // 셋째 글자도 둘째와 같은 규칙
    assert.equal(run("김", "瑞瑞" + ch).name, "서서" + expected, `${ch} 이름 셋째 글자`);
  }
  // 성씨 자리 — 표 밖 한 글자(劉)는 두음 꼴
  assert.equal(run("劉", "瑞潤").lastName, "유");
  // 성씨 칸의 한자는 자리와 무관하게 두음 꼴 — 표 밖 두 글자 성씨(지어낸 값 丁柳)의 둘째 글자 柳 는 '류'(이름 둘째 자리 규칙)가 아니라 '유'
  const twoChar = run("丁柳", "瑞潤");
  assert.equal(brief(twoChar), "converted 정유/서윤 h=瑞潤 lh=丁柳");
  assert.equal(run("김", "瑞柳").name, "서류", "같은 글자가 이름 둘째 자리면 본음");
  // 성씨 표의 두 표기(李 리·이 · 柳 류·유 · 林 림·임 · 羅 라·나)는 두음 꼴, 고르면 그 표기
  for (const [ch, dueum, original] of [["李", "이", "리"], ["柳", "유", "류"], ["林", "임", "림"], ["羅", "나", "라"]]) {
    assert.equal(run(ch, "瑞潤").lastName, dueum, ch);
    assert.equal(run(ch, "瑞潤", { [readingKey("surname", 0, ch)]: original }).lastName, original, ch);
    assert.equal(run(ch, "瑞潤").lastHanja, "", `${ch} — 표의 한자는 싣지 않는다(서버가 접는다)`);
  }
});

test("서로 다른 독음 — 정하지 않고 고르게 한다. 두음 짝을 품은 글자(率 률/솔/율)도 받는 음절 전부가 단추", () => {
  const r = run("金", "率");
  assert.equal(r.kind, "choice");
  const ch = r.chars.find((c) => c.character === "率");
  assert.deepEqual(ch.options, ["률", "솔", "율"]);
  assert.equal(ch.chosen, null);
  // 고르면 그 소리 — 받는 음절 모두 서버가 받는다
  for (const s of ch.options) assert.equal(run("金", "率", { "name:0:率": s }).name, s);
  // 성씨 칸의 서로 다른 독음(愼 신/진)도 같다
  assert.equal(run("愼", "瑞潤", { "surname:0:愼": "진" }).lastName, "진");
});

test("고른 소리 — 받는 음절 밖·다른 자리·다른 글자의 키는 무시, choice 는 고르면 converted", () => {
  assert.equal(run("金", "樂潤", { "name:0:樂": "김" }).kind, "choice", "받는 음절 밖");
  assert.equal(run("金", "樂潤", { "name:1:樂": "락" }).kind, "choice", "다른 자리");
  assert.equal(run("金", "樂潤", { "name:0:金": "락" }).kind, "choice", "다른 글자");
  assert.equal(brief(run("金", "樂潤", { "name:0:樂": "악" })), "converted 김/악윤 h=樂潤 lh=");
  // 받는 음절 밖이면 규칙으로 돌아간다
  assert.equal(run("李", "瑞蓮", { "name:1:蓮": "서" }).name, "서연");
  // 입력기 힌트보다 고른 소리가 먼저
  assert.equal(run("金", U(0xf95c) + "潤", { "name:0:樂": "요" }).name, "요윤");
});

test("판정 순서 — 칸 검사(성씨 칸 먼저) > 사전에 없음(첫 글자 하나) > 소리 미정", () => {
  assert.equal(brief(run("Kim", "瑞潤1")), "blocked input surname not-hangul", "성씨 칸 먼저");
  assert.equal(brief(run("髙", "楽潤")), "blocked not_in_dictionary surname 0 髙", "사전에 없음 — 성씨 칸 먼저");
  assert.equal(brief(run("金", "瑞楽乐")), "blocked not_in_dictionary name 1 楽", "첫 글자 하나만");
  assert.equal(brief(run("愼", "楽")), "blocked not_in_dictionary name 0 楽", "사전에 없음이 소리 미정보다 먼저");
  assert.equal(brief(run("金", "瑞ㅇ")), "blocked input name jamo", "낱자모가 사전 확인보다 먼저(표 없이도 판정)");
});

test("한자에 붙은 폭 없는 문자·이체 선택자만 지운다 — 공백·한자 앞의 폭 없는 문자는 남겨 같은 검사에 맡긴다", () => {
  for (const cp of [0xfe00, 0xfe0f, 0x200b, 0xfeff, 0xe0100]) {
    assert.equal(brief(run("金", "瑞" + U(cp) + "潤")), "converted 김/서윤 h=瑞潤 lh=", cp.toString(16));
  }
  assert.equal(brief(run("金", U(0x200b) + "瑞潤")), "blocked input name not-hangul", "한자 앞");
  assert.equal(brief(run("金", "서" + U(0x200b) + "瑞")), "blocked input name not-hangul");
  // 앞뒤 공백은 다듬는다(cleanNameInput 과 같은 trim)
  assert.equal(brief(run(" 金 ", "\t瑞潤 ")), "converted 김/서윤 h=瑞潤 lh=");
  // 풀어 쓴 한글(NFD)은 한자를 뺀 조각만 모은다 — 자리 셈도 모은 뒤의 음절로
  const nfd = run("金", "瑞" + "윤".normalize("NFD"));
  assert.equal(brief(nfd), "converted 김/서윤 h=瑞 lh=");
  const nfd2 = run("金", "서".normalize("NFD") + "蓮");
  assert.equal(brief(nfd2), "converted 김/서연 h=*蓮 lh=", "蓮 은 둘째 자리(풀어 쓴 '서' 는 한 음절)");
});

test("바꾼 결과는 늘 서버로 보낼 수 있다 — 한글 음절(또는 빈 값) · 주소 꼴 한자 · apiHanjaFields 가 nameHanja 를 낸다", () => {
  const samples = [
    ["金", "瑞潤"], ["南宮", "瑞潤"], ["丁", "瑞潤"], ["劉", "瑞潤"], ["김", "瑞윤"], ["金", "서윤"], ["李", "瑞蓮"],
    [U(0xf9e1), U(0xf999) + "姬"], ["丁柳", "瑞潤"], ["허", "瑞潤"], ["羅", "羅溫"], ["金", "瑞瑞瑞瑞瑞瑞瑞瑞瑞瑞"],
  ];
  for (const [last, name] of samples) {
    const r = run(last, name);
    assert.equal(r.kind, "converted", `${last}${name}`);
    for (const v of [r.lastName, r.name]) assert.ok(v === "" || PICK.isHangulSyllables(v), v);
    assert.equal(PICK.canonicalHanja(r.hanja, r.name.length), r.hanja, `${last}${name} hanja`);
    assert.equal(PICK.canonicalHanja(r.lastHanja, r.lastName.length, { allowNone: false }), r.lastHanja, `${last}${name} lastHanja`);
    if (r.lastName && r.name) {
      const fields = PICK.apiHanjaFields(r);
      if (r.hanja) assert.equal(fields.nameHanja, PICK.toApiHanja(PICK.decodeHanjaParam(r.hanja, r.name.length)));
      assert.equal(INPUT.nameInputProblem(r.lastName, INPUT.SURNAME_MAX_LENGTH), null);
      assert.equal(INPUT.nameInputProblem(r.name, NAME.NAME_READING_MAX_LENGTH), null);
    }
  }
});

test("전수 — 역색인의 (글자, 음절) 10,027쌍을 이름 한 글자로 넣고 그 음절을 고르면 converted 이고, 그 글자는 그 음절 파일에 있다", () => {
  const pickDir = "../public/data/hanja-pick/v1/";
  const files = new Map();
  let n = 0;
  for (const [syllable, chars] of TABLE.readings) {
    for (const s of chars) {
      let facts = files.get(s);
      if (!facts) {
        facts = PICK.parsePickFile(JSON.parse(readFileSync(here(`${pickDir}${s.charCodeAt(0).toString(16)}.json`), "utf8")));
        files.set(s, facts);
      }
      const r = run("김", syllable, { [readingKey("name", 0, syllable)]: s });
      assert.equal(r.kind, "converted", `${syllable} ${s}`);
      assert.equal(r.name, s);
      assert.equal(r.hanja, syllable);
      // 칸 검사(주소로 온 한자의 시드 검사 ⓒ)도 그 글자를 받는다
      const seed = PICK.checkSeed("name", s, syllable, files);
      assert.equal(seed[0].status, "ok", `${syllable} → ${s}`);
      n++;
    }
  }
  assert.equal(n, 10027);
});

test("사전 9,105자 분류 — 한 소리 8,219 · 본음/두음 짝 642(모두 두음 꼴 하나를 갖는다) · 서로 다른 독음 244", () => {
  let only = 0;
  let pair = 0;
  let distinct = 0;
  for (const acc of TABLE.readings.values()) {
    if (acc.length === 1) only++;
    else if (acc.length === 2 && PICK.applyInitialDueum(acc[0]) === PICK.applyInitialDueum(acc[1])) {
      pair++;
      assert.equal(acc.filter((s) => PICK.applyInitialDueum(s) === s).length, 1, acc.join("/"));
    } else distinct++;
  }
  assert.deepEqual([TABLE.readings.size, only, pair, distinct], [9105, 8219, 642, 244]);
});

test("호환 코드 힌트 — 서로 다른 독음 글자에서 고르기를 건너뛰는 코드 62개(글자 57). 받는 음절 밖의 힌트는 쓰지 않는다", () => {
  const distinctCodes = [];
  for (const [cp, reading] of TABLE.compat) {
    const unified = U(cp).normalize("NFKC");
    const acc = TABLE.readings.get(unified);
    assert.ok(acc.includes(reading), cp.toString(16));
    const isPair = acc.length === 2 && PICK.applyInitialDueum(acc[0]) === PICK.applyInitialDueum(acc[1]);
    if (acc.length > 1 && !isPair) {
      distinctCodes.push(cp);
      // 이 코드로 친 글자는 고르지 않아도 그 소리로 읽힌다(이름 둘째 자리 — 성씨 표와 무관한 자리)
      const r = run("김", "瑞" + U(cp));
      assert.equal(r.kind, "converted", cp.toString(16));
      assert.equal(r.name, "서" + reading);
      assert.equal(r.chars[1].source, "typed");
      // 같은 글자를 통합 코드로 치면 고르기
      assert.equal(run("김", "瑞" + unified).kind, "choice", unified);
    }
  }
  assert.equal(distinctCodes.length, 62);
  assert.equal(new Set(distinctCodes.map((cp) => U(cp).normalize("NFKC"))).size, 57);
  // 힌트가 받는 음절 밖이면 쓰지 않는다(지어낸 표 — 金 의 힌트를 '락'으로)
  const fake = { ...TABLE, compat: new Map([[0xf90a, "락"]]) };
  assert.equal(convertNameEntry({ lastName: "朴", name: U(0xf90a) + "順" }, fake).kind, "choice");
});

test("호환 코드 힌트는 NFC 를 거치지 않는 두 길 모두에서 산다 — 홈 Hero 주소(나누기 → 주소 → inputFromParams)와 폼 원문", () => {
  // 힌트가 결과를 바꾸는 자리만 — 李(U+F9E1 '이')를 이름 둘째 자리(규칙이면 본음 '리'), 林(U+F9F4 '임')도 둘째 자리, 金(U+F90A '금')은 고르기를 건너뛴다
  for (const [full, expectName, expectLast] of [
    ["김瑞" + U(0xf9e1), "서이", "김"],
    ["林秀" + U(0xf9f4), "수임", "임"],
    ["朴" + U(0xf90a) + "順", "금순", "박"],
  ]) {
    // Hero: splitFullName(원문 그대로) → evaluateHref 와 같은 주소 → /evaluate 의 inputFromParams(trim 만)
    const parts = SPLIT.splitFullName(full);
    const params = new URLSearchParams();
    params.set("lastName", parts.lastName);
    params.set("name", parts.name);
    const input = PARAMS.inputFromParams(new URLSearchParams(params.toString()));
    const viaUrl = convertNameEntry({ lastName: input.lastName, name: input.name }, TABLE);
    assert.equal(viaUrl.kind, "converted", full);
    assert.deepEqual([viaUrl.lastName, viaUrl.name], [expectLast, expectName]);
    assert.ok(viaUrl.chars.some((c) => c.source === "typed"), "typed");
    // 폼: 칸의 원문(state) 그대로
    const viaForm = convertNameEntry({ lastName: parts.lastName, name: parts.name }, TABLE);
    assert.deepEqual([viaForm.lastName, viaForm.name], [expectLast, expectName]);
    // NFC(cleanNameInput)를 거치면 힌트가 사라진다 — 그래서 원문을 넘긴다
    const nfc = convertNameEntry({ lastName: INPUT.cleanNameInput(parts.lastName), name: INPUT.cleanNameInput(parts.name) }, TABLE);
    assert.notDeepEqual(nfc.kind === "converted" ? [nfc.lastName, nfc.name] : nfc.kind, [expectLast, expectName]);
  }
});

test("hanja-name-script — 한자가 없으면 nameInputProblem 과 같고, 한자는 자리 표시 '각'으로 센다", () => {
  for (const v of ["", " ", "김", "서윤", "서 윤", "ㅋㅋ", "Kim", "가나다라마바사아자차카", "서윤".normalize("NFD")]) {
    assert.equal(SCRIPT.hanjaNameProblem(v, 10), INPUT.nameInputProblem(v, 10), JSON.stringify(v));
    assert.equal(SCRIPT.hasHanja(v), false);
  }
  assert.equal(SCRIPT.HANJA_PLACEHOLDER, "각");
  assert.equal(SCRIPT.hanjaNameProblem("瑞潤", 10), null);
  assert.equal(SCRIPT.hanjaNameProblem("瑞潤", 1), "too-long");
  assert.equal(SCRIPT.hanjaNameProblem("瑞" + "ᆫ", 10), "jamo", "받침 자모가 자리 표시와 합쳐지지 않는다");
  assert.equal(SCRIPT.hasHanja(U(0xf90a)), true, "호환 한자");
  assert.equal(SCRIPT.hasHanja(U(0x2fa6)), true, "강희 부수 金 — 서버도 한자로 받는다");
  assert.equal(SCRIPT.hasHanja(U(0xfa6e)), false, "배정되지 않은 호환 코드는 한자가 아니다");
  assert.equal(SCRIPT.hasHanja(U(0x20000)), true);
  const tokens = SCRIPT.nameTokens(" 김" + U(0xf90a) + U(0xfe00) + "서 ");
  assert.deepEqual(tokens, [
    { kind: "text", text: "김" },
    { kind: "hanja", character: "金", codePoint: 0xf90a },
    { kind: "text", text: "서" },
  ]);
});

test("순수 모듈 — 지시어·네트워크·콘솔·저장소·큰 JSON import 가 없다. Hero 가 쓰는 나누기 모듈은 표·규칙 모듈을 import 하지 않는다", () => {
  for (const rel of ["../src/lib/hanja-name.ts", "../src/lib/hanja-name-script.ts", "../src/lib/hanja-name-text.ts"]) {
    const src = readFileSync(here(rel), "utf8");
    const code = src.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:])\/\/.*$/gm, "$1");
    assert.doesNotMatch(src, /^\s*["']use client["']/m, rel);
    for (const re of [/console\./, /localStorage/, /sessionStorage/, /\bfetch\(/, /sendBeacon/, /lib\/hanja-seo/, /lib\/name-seo/, /@\/data\//, /\.json"/]) {
      assert.doesNotMatch(code, re, `${rel}: ${re}`);
    }
  }
  const script = readFileSync(here("../src/lib/hanja-name-script.ts"), "utf8");
  assert.doesNotMatch(script, /from "\.\/hanja-name"/);
  // 텍스트 모듈은 변환 모듈의 타입만 가져온다(값 import 가 있으면 Hero 번들에 표·규칙이 실린다)
  const text = readFileSync(here("../src/lib/hanja-name-text.ts"), "utf8");
  for (const m of text.matchAll(/^import (type )?\{[^}]*\} from "\.\/hanja-name";$/gm)) assert.equal(m[1], "type ", m[0]);
});
