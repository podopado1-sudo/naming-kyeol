// 한자로 넣은 이름의 화면 문장(lib/hanja-name-text.ts) — `npm test`
//
// 2026-12-03 한자 이름 입력(docs/plan-hanja-input-2026-11.md §28). 문장 원문 표 · 금지어 · 조사 꼴 · 안내 묶음(nameNoticeView)의 갈래.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const T = await import("../src/lib/hanja-name-text.ts");
const { convertNameEntry, parseReadingTable } = await import("../src/lib/hanja-name.ts");

const here = (rel) => fileURLToPath(new URL(rel, import.meta.url));
const read = (rel) => readFileSync(here(rel), "utf8").replace(/\r\n/g, "\n");
const TABLE = parseReadingTable(JSON.parse(read("../public/data/hanja-reading/v1/readings.json")));
const entry = (last, name, table = TABLE, overrides) => convertNameEntry({ lastName: last, name }, table, overrides);

test("문장 원문 — 화면에 그대로 나가는 글(바꾸면 이 표도 함께)", () => {
  assert.deepEqual(T.NAME_SCRIPT_ONLY, {
    surname: "성씨는 한글이나 한자로만 입력해주세요.",
    name: "이름은 한글이나 한자로만 입력해주세요.",
  });
  assert.equal(T.NAME_READING_LOADING, "넣은 한자의 소리를 확인하는 중이에요…");
  assert.equal(T.NAME_READING_UNAVAILABLE, "한자를 한글 소리로 바꾸는 자료를 불러오지 못했어요. 다시 불러오거나 이름을 한글로 넣어 주세요.");
  assert.equal(T.NAME_READING_RETRY, "다시 불러오기");
  assert.equal(
    T.nameNotInDictionary("name", "楽"),
    "‘楽’ 글자는 이 사이트 사전에 없어 한글 소리로 바꾸지 못했어요. 사전에 없다고 인명용 한자가 아니라는 뜻은 아니에요. 이름을 한글로 넣어 주세요."
  );
  assert.equal(T.nameNotInDictionary("surname", "髙"), "‘髙’ 글자는 이 사이트 사전에 없어 한글 소리로 바꾸지 못했어요. 성씨를 한글로 넣어 주세요.");
  assert.equal(
    T.nameConvertedForm("김서윤"),
    "넣은 한자는 한글 ‘김서윤’ 소리로 읽었어요. 이 이름으로 살펴보고, 넣은 한자는 고른 한자로 함께 계산해요."
  );
  // 성·이름 한쪽이 비었다 — 살펴볼 이름이 아직 없으니 읽은 소리만(검토 지적 12/03)
  assert.equal(T.nameConvertedForm("김", false), "넣은 한자는 한글 ‘김’ 소리로 읽었어요.");
  // 결과 화면에서 소리를 바꿔 다시 살펴보는 동안 — 한자는 그대로라 '고른 한자로 …'·'이전 한자 기준 …'과 나눈다(검토 지적 12/03)
  assert.equal(T.NAME_REREAD_PROGRESS, "고른 소리로 다시 살펴보는 중이에요…");
  assert.equal(T.NAME_REREAD_WAITING_BADGE, "이전 소리 기준 · 다시 살펴보는 중");
  assert.equal(T.NAME_SWITCH_HINT, "소리를 여러 가지로 적을 수 있는 글자는 아래에서 바꿀 수 있어요.");
  assert.equal(T.nameChoiceNeeded(["樂", "金"]), "‘樂’·‘金’ 글자는 소리가 여러 가지라 하나로 정하지 못했어요. 아래에서 소리를 골라 주세요.");
  assert.equal(T.nameConvertedResult("金瑞潤", "김서윤"), "넣은 ‘金瑞潤’ 이름을 한글 ‘김서윤’ 소리로 읽어 살펴봤어요.");
  assert.equal(T.NAME_REREAD_HINT, "소리를 다르게 적는다면 아래에서 골라 주세요. 고르면 그 소리로 다시 살펴봐요.");
  assert.equal(T.nameRereadFailed("요청이 몰려 있어요."), "고른 소리로 다시 살펴보지 못했어요. 요청이 몰려 있어요.");
  assert.equal(T.readingGroupLabel("name", "蓮"), "‘蓮’ 글자의 소리");
  assert.equal(T.readingGroupLabel("surname", "李"), "성씨 ‘李’ 글자의 소리");
  // 자리는 우리말 꼴(옛 '1번째'·'2번째' — 검토 지적 12/03). 이름은 10자까지
  assert.equal(T.readingGroupLabel("name", "林", 0), "첫 번째 ‘林’ 글자의 소리");
  assert.equal(T.readingGroupLabel("name", "林", 1), "두 번째 ‘林’ 글자의 소리");
  assert.equal(T.readingGroupLabel("surname", "李", 1), "성씨 두 번째 ‘李’ 글자의 소리");
  assert.deepEqual(
    Array.from({ length: 10 }, (_, i) => T.readingGroupLabel("name", "林", i).split(" ‘")[0]),
    ["첫 번째", "두 번째", "세 번째", "네 번째", "다섯 번째", "여섯 번째", "일곱 번째", "여덟 번째", "아홉 번째", "열 번째"]
  );
  assert.equal(T.readingOptionLabel("련"), "‘련’ 소리로 읽기");
  assert.equal(T.HERO_HANJA_NOTE, "한자로 넣은 글자는 다음 화면에서 한글 소리로 읽어 살펴봐요.");
  // 제출 단추 — 같은 폼 단추(SUBMIT_LABELS '…입력해주세요')와 같은 꼴(띄어 쓰지 않은 '…해주세요')
  assert.equal(T.SUBMIT_CHOICE_LABEL, "한자 소리를 골라주세요");
  assert.equal(T.SUBMIT_NOT_IN_DICTIONARY_LABEL, "사전에 없는 한자가 있어요");
  assert.equal(T.SUBMIT_READING_LOADING_LABEL, "한자 소리를 확인하고 있어요");
  assert.equal(T.SUBMIT_READING_FAILED_LABEL, "한자 소리 자료를 다시 불러와주세요");
  for (const label of [T.SUBMIT_CHOICE_LABEL, T.SUBMIT_NOT_IN_DICTIONARY_LABEL, T.SUBMIT_READING_LOADING_LABEL, T.SUBMIT_READING_FAILED_LABEL]) {
    assert.doesNotMatch(label, / 주세요$/, label);
  }
});

test("같은 뜻의 기존 문장과 맞춘다 — '사전에 없다고 인명용 한자가 아니라는 뜻은 아니에요.'(lib/specialty-candidates.ts)", () => {
  assert.equal(T.NOT_IN_DICTIONARY_IS_NOT_VERDICT, "사전에 없다고 인명용 한자가 아니라는 뜻은 아니에요.");
  assert.ok(read("../src/lib/specialty-candidates.ts").includes(T.NOT_IN_DICTIONARY_IS_NOT_VERDICT));
  // 해요체 안에 합니다체가 섞이지 않는다
  assert.doesNotMatch(read("../src/lib/hanja-name-text.ts"), /아닙니다/);
});

test("성씨 문장은 인명용 판정을 말하지 않는다 · 길흉·검수·빈도·출생신고 단정이 없다 · 변수 뒤 조사가 없다", () => {
  const surnameTexts = [T.nameNotInDictionary("surname", "髙"), T.readingGroupLabel("surname", "李"), T.NAME_SCRIPT_ONLY.surname];
  for (const s of surnameTexts) assert.doesNotMatch(s, /인명용/, s);
  const src = read("../src/lib/hanja-name-text.ts");
  const code = src.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:])\/\/.*$/gm, "$1");
  const banned = /길하|흉하|대길|대흉|전문가|감수|검수했|많이 쓰는 순|자주 쓰는 글자|가장 흔한|출생신고에 쓸 수 없는|대법원 목록에 없는|인명용 한자 전(체|부)/;
  assert.doesNotMatch(code, banned);
  assert.doesNotMatch(code, /\$\{[^}]*\}[’」]?(을|를|은|는|이|가|와|과|로|으로|나|이나)[\s,.]/);
  assert.doesNotMatch(code, /은\(는\)|이\(가\)|을\(를\)|\(으\)로|과\(와\)/);
});

test("nameNoticeView(폼) — 한자가 없거나 칸 검사에 걸리면 없음, 자료를 기다리면 status, 사전에 없으면 alert, 고르기·읽은 결과는 글 + 단추", () => {
  assert.equal(T.nameNoticeView(entry("김", "서윤"), "form"), null, "plain");
  assert.equal(T.nameNoticeView(entry("金", "瑞 潤"), "form"), null, "칸 검사 — 칸 아래 경고가 알린다");

  const loading = T.nameNoticeView(entry("金", "瑞潤", null), "form", { loading: true, failed: false });
  assert.equal(loading.status, T.NAME_READING_LOADING);
  assert.equal(loading.retry, false);
  assert.equal(loading.text, null);
  const failed = T.nameNoticeView(entry("金", "瑞潤", null), "form", { loading: false, failed: true });
  assert.equal(failed.status, T.NAME_READING_UNAVAILABLE);
  assert.equal(failed.retry, true);

  const missing = T.nameNoticeView(entry("金", "楽潤"), "form");
  assert.equal(missing.alert, T.nameNotInDictionary("name", "楽"));
  assert.deepEqual(missing.invalid, { surname: false, name: true });
  assert.equal(missing.status, "");
  const missingSurname = T.nameNoticeView(entry("髙", "瑞潤"), "form");
  assert.deepEqual(missingSurname.invalid, { surname: true, name: false });

  const choice = T.nameNoticeView(entry("金", "樂潤"), "form");
  assert.equal(choice.text, T.nameChoiceNeeded(["樂"]));
  assert.deepEqual(choice.invalid, { surname: false, name: true });
  assert.equal(choice.groups.length, 1);
  assert.equal(choice.groups[0].required, true);
  assert.equal(choice.groups[0].label, "‘樂’ 글자의 소리");
  assert.deepEqual(choice.groups[0].options.map((o) => [o.syllable, o.selected]), [["낙", false], ["락", false], ["악", false], ["요", false]]);
  assert.equal(choice.groups[0].options[1].label, "‘락’ 소리로 읽기");

  const converted = T.nameNoticeView(entry("李", "瑞蓮"), "form");
  assert.equal(converted.text, T.nameConvertedForm("이서연"));
  assert.equal(converted.hint, T.NAME_SWITCH_HINT);
  assert.deepEqual(converted.groups.map((g) => [g.key, g.label, g.options.filter((o) => o.selected).map((o) => o.syllable)]), [
    ["surname:0:李", "성씨 ‘李’ 글자의 소리", ["이"]],
    ["name:1:蓮", "‘蓮’ 글자의 소리", ["연"]],
  ]);
  assert.deepEqual(converted.invalid, { surname: false, name: false });

  // 소리가 하나뿐이면 단추도 한 줄 안내도 없다
  const single = T.nameNoticeView(entry("金", "瑞潤"), "form");
  assert.equal(single.text, T.nameConvertedForm("김서윤"));
  assert.equal(single.hint, null);
  assert.deepEqual(single.groups, []);
  // 같은 칸에 같은 글자가 둘이면 묶음 이름에 자리
  const twice = T.nameNoticeView(entry("김", "林林"), "form");
  assert.deepEqual(twice.groups.map((g) => g.label), ["첫 번째 ‘林’ 글자의 소리", "두 번째 ‘林’ 글자의 소리"]);

  // 성만 한자로 넣고 이름이 빈 동안(이름만 넣고 성이 빈 동안도) — '이 이름으로 살펴보고'를 말하지 않는다(같은 때 단추는 '이름을 입력해주세요')
  const surnameOnly = entry("金", "");
  assert.equal(surnameOnly.kind, "converted");
  assert.equal(T.nameNoticeView(surnameOnly, "form").text, "넣은 한자는 한글 ‘김’ 소리로 읽었어요.");
  const nameOnly = entry("", "瑞潤");
  assert.equal(nameOnly.kind, "converted");
  assert.equal(T.nameNoticeView(nameOnly, "form").text, "넣은 한자는 한글 ‘서윤’ 소리로 읽었어요.");
});

test("nameNoticeView(결과) — 바꾼 이름만, 넣은 이름 그대로 · 읽은 한글 이름, 소리 단추 위 한 줄", () => {
  const r = T.nameNoticeView(entry("金", "瑞蓮"), "result");
  assert.equal(r.text, "넣은 ‘金瑞蓮’ 이름을 한글 ‘김서연’ 소리로 읽어 살펴봤어요.");
  assert.equal(r.hint, T.NAME_REREAD_HINT);
  assert.equal(r.status, "");
  assert.equal(r.alert, null);
  assert.equal(r.groups.length, 1);
  assert.equal(T.nameNoticeView(entry("金", "瑞潤"), "result").hint, null);
  for (const e of [entry("김", "서윤"), entry("金", "樂潤"), entry("金", "楽潤"), entry("金", "瑞潤", null)]) {
    assert.equal(T.nameNoticeView(e, "result"), null, e.kind);
  }
});

test("submitReadingLabel — 자료를 기다림·받지 못함·소리 미정·사전에 없음만, 그 밖은 null", () => {
  assert.equal(T.submitReadingLabel(entry("金", "瑞潤", null), { failed: false }), T.SUBMIT_READING_LOADING_LABEL);
  assert.equal(T.submitReadingLabel(entry("金", "瑞潤", null), { failed: true }), T.SUBMIT_READING_FAILED_LABEL);
  assert.equal(T.submitReadingLabel(entry("金", "樂潤"), { failed: false }), T.SUBMIT_CHOICE_LABEL);
  assert.equal(T.submitReadingLabel(entry("金", "楽潤"), { failed: false }), T.SUBMIT_NOT_IN_DICTIONARY_LABEL);
  assert.equal(T.submitReadingLabel(entry("金", "瑞 潤"), { failed: false }), null, "칸 검사는 칸 문구");
  assert.equal(T.submitReadingLabel(entry("金", "瑞潤"), { failed: false }), null);
  assert.equal(T.submitReadingLabel(entry("김", "서윤"), { failed: false }), null);
});
