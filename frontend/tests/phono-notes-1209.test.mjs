// 2026-12-08 사용자 결정 10-1('추천대로') — 이름 안 소리 바뀜 안내(음운 노트)를 3글자 밖 화면에도 — `npm test`
//
// 서버는 순우리말·창의·필수 글자 후보에 성 + 이름 전체의 노트를, 희귀 성씨 후보에 이름 안 노트만 싣는다(백엔드 Tests/PhonoNotes1209Tests).
// 옛 화면은 네 곳이 `phonologyNotes: []` 를 박아 두어 서버가 노트를 실어도 카드에 안내가 없었다.
// 고정하는 것: 응답의 노트가 카드까지 그대로 간다 · 칸이 없는 옛 응답(배포 순서가 엇갈릴 때)은 빈 목록 · 문장은 칭찬이 아니라 참고다.
// 화면(.tsx)은 node 가 바로 읽지 못해 소스 문자열로 본다(주석은 빼고).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const { wrapPureKoreanResponse, wrapCreativeResponse, wrapThreeSyllableResponse } = await import("../src/lib/specialty-candidates.ts");

const HERE = path.dirname(fileURLToPath(import.meta.url));
const read = (rel) => readFileSync(path.join(HERE, "..", "src", rel), "utf8").replace(/\r\n/g, "\n");
const stripComments = (s) =>
  s.replace(/\{\/\*[\s\S]*?\*\/\}/g, "").replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

// 서버 응답 꼴 그대로(phonologyNotes[{id,name,message,position}]) — 문장은 data/phonology-joint.json explanationHint
const YUN_RAON = {
  id: "liquid_after_n",
  name: "ㄴ받침과 ㄹ초성의 만남",
  message: "받침 'ㄴ'이 뒤의 'ㄹ'을 만나 [ㄹ]로 소리 나 적은 글자와 발음이 달라져요",
  position: 0,
};

const pure = (extra) => ({ fullName: "윤라온", name: "라온", meaning: "즐거운", origin: "", genderFit: "neutral", toneFit: "soft", pronunciationScore: 70, ...extra });
const creative = (extra) => ({
  name: "라온", fullName: "윤라온", meaning: "즐거운", story: "", creativityScore: 80, concept: "자연", surnameConnection: "성씨 연결",
  genderTag: "neutral", toneTag: "soft", surnameTailored: false, ...extra,
});

test("순우리말·창의 — 응답의 음운 노트가 카드까지 그대로 간다(3글자와 같은 꼴)", () => {
  const pk = wrapPureKoreanResponse({ lastName: "윤", candidates: [pure({ phonologyNotes: [YUN_RAON] }), pure({ phonologyNotes: [] })], totalCount: 2 }, "윤");
  assert.deepEqual(pk.categories[0].names.map((n) => n.phonologyNotes), [[YUN_RAON], []]);
  assert.deepEqual(pk.topPick?.candidate.phonologyNotes, [YUN_RAON]);

  const cr = wrapCreativeResponse([creative({ phonologyNotes: [YUN_RAON] }), creative({ phonologyNotes: [] })], "윤");
  assert.deepEqual(cr.categories[0].names.map((n) => n.phonologyNotes), [[YUN_RAON], []]);

  const three = wrapThreeSyllableResponse(
    [{ name: "라온하", fullName: "윤라온하", meaning: "", nameType: "pure-korean", components: ["라온", "하"], pronunciationScore: 70, genderTag: "neutral", toneTag: "soft", phonologyNotes: [YUN_RAON] }],
    "윤",
  );
  assert.deepEqual(three.categories[0].names[0].phonologyNotes, [YUN_RAON]);
});

test("순우리말·창의 — 칸이 없거나 배열이 아닌 옛 응답은 빈 목록(카드는 안내를 그리지 않는다)", () => {
  for (const extra of [{}, { phonologyNotes: undefined }, { phonologyNotes: null }, { phonologyNotes: "x" }]) {
    assert.deepEqual(wrapPureKoreanResponse({ lastName: "윤", candidates: [pure(extra)], totalCount: 1 }, "윤").categories[0].names[0].phonologyNotes, []);
    assert.deepEqual(wrapCreativeResponse([creative(extra)], "윤").categories[0].names[0].phonologyNotes, []);
  }
});

test("/required-char·/rare-surname — 화면이 응답의 노트를 넘긴다(빈 목록을 박지 않는다)", () => {
  for (const page of ["app/required-char/page.tsx", "app/rare-surname/page.tsx"]) {
    const code = stripComments(read(page));
    assert.match(code, /phonologyNotes: Array\.isArray\(c\.phonologyNotes\) \? c\.phonologyNotes : \[\]/, page);
    assert.doesNotMatch(code, /phonologyNotes: \[\]/, `${page}: 빈 목록을 박지 않는다`);
  }
});

test("결과 화면이 노트를 그린다 — 추천 카드(핵심·목록)·희귀 성씨 카드는 이름 + 문장, /search 카드는 알약", () => {
  for (const view of ["components/design/SmartResult.tsx", "components/design/SmartResultRare.tsx"])
    assert.match(stripComments(read(view)), /c\.phonologyNotes\.map\(\(n, i\) => \([\s\S]{0,400}?\{n\.name\}[\s\S]{0,200}?\{n\.message\}/, view);
  assert.match(read("components/design/SmartCards.tsx"), /<PhonologyPill notes=\{candidate\.phonologyNotes\} compact \/>/);
});

test("노트 문장은 참고 문장 — 칭찬·길흉·감점 낱말이 없다(원자료 data/phonology-joint.json)", () => {
  const data = JSON.parse(readFileSync(path.join(HERE, "..", "..", "data", "phonology-joint.json"), "utf8"));
  const hint = Object.fromEntries(data.characteristics.map((c) => [c.id, c.explanationHint]));
  assert.equal(hint.liquid_after_n, YUN_RAON.message);
  assert.equal(hint.liquid_n_after_l, "받침 'ㄹ' 뒤의 'ㄴ'이 [ㄹ]로 소리 나 적은 글자와 발음이 달라져요");
  assert.equal(hint.r_initial_after_final, "받침 뒤의 'ㄹ'이 [ㄴ]으로 소리 나 적은 글자와 발음이 달라져요");
  for (const c of data.characteristics)
    assert.doesNotMatch(`${c.name} ${c.explanationHint}`, /세련|이국적|부드러|아름다|좋은|길한|흉|감점|나쁜|어색/, c.id);
});
