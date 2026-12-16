// 이름 뜻 한 줄(평가·추천 결과, 2026-12-16) — 화면 글(lib/name-phrase.ts)과 그 줄이 놓이는 자리.
import { test } from "node:test";
import assert from "node:assert/strict";

import { read as readRaw } from "./color-utils.mjs";
import "./resolve-ts.mjs";

const { cardPhrase, endsAdnominal, evaluationPhrase } = await import("../src/lib/name-phrase.ts");
const { blockView } = await import("../src/lib/hanja-pick.ts");

const read = (...p) => readRaw(...p).replace(/\r\n/g, "\n");
const DESIGN = ["src", "components", "design"];
// 순우리말 뜻이 이름씨로 끝나는 이름 — 뒤에 '이름'을 붙이지 않는다
const NOUN_ENDING = ["바로", "밝음", "벼리", "빛가람", "빛나", "샛별", "솜이", "윤별", "한빛", "해솜"];

const fact = (character, gloss) => ({
  character, gloss, fiveElement: "金", resourceGrade: "R", vReasons: [], strokeCount: 10, yinYang: "陰",
  common: true, forbidden: false, hasMeaning: true, basic: true,
});
const summaryOf = (...chars) => ({
  userHanja: false, nameHanja: "", lastNameHanja: "",
  surname: { hangul: "김", source: "default", strokes: 8, chars: [fact("金", "쇠 금")] },
  syllables: chars.map((c) => ({
    syllable: "가", source: c ? "auto" : "unavailable", fills: [], hanja: c ? fact(c, "훈") : null, note: c ? `${c} 풀이` : null,
  })),
  elementFit: null,
});

test("추천 카드 — 뜻이 있으면 뒤에 '이름'을 붙이고, 없거나 빈 값이면 그리지 않는다", () => {
  assert.equal(cardPhrase("두루 미치고 아름다운"), "두루 미치고 아름다운 이름");
  for (const empty of [null, undefined, "", "  "]) assert.equal(cardPhrase(empty), null);
});

test("평가 결과 — 줄 앞에 뜻을 푼 한자를 적는다(다시 계산하는 동안 어느 글자의 뜻인지 줄이 말한다)", () => {
  const line = evaluationPhrase({ phrase: "상서롭고 윤택한", source: "pair" }, summaryOf("瑞", "潤"));
  assert.deepEqual(line, { lead: "瑞潤", hanja: true, text: "상서롭고 윤택한 이름" });
  assert.equal(evaluationPhrase({ phrase: "환한", source: "composed" }, summaryOf("炫")).lead, "炫");
});

test("평가 결과 — 순우리말 이름은 한자를 적지 않는다. 꾸미는 꼴이면 '이름'을 붙이고 이름씨로 끝나면 그대로", () => {
  const line = (phrase) => evaluationPhrase({ phrase, source: "korean" }, summaryOf("瑞", null));
  assert.deepEqual(line("하늘처럼 드넓고 포용력 있는"), { lead: "순우리말", hanja: false, text: "하늘처럼 드넓고 포용력 있는 이름" });
  assert.deepEqual(line("밝고 선명하게 빛나는 새벽별"), { lead: "순우리말", hanja: false, text: "밝고 선명하게 빛나는 새벽별" });
  // 이름 사전의 순우리말 뜻 120개 전부 — 그대로 두는 것은 이름씨로 끝나는 이 이름들뿐이다
  const { names } = JSON.parse(readRaw("src", "data", "name-seo.json"));
  const bare = Object.entries(names).filter(([, n]) => n.pk && !endsAdnominal(n.mean)).map(([name]) => name);
  assert.deepEqual(bare.sort(), NOUN_ENDING.sort());
});

test("평가 결과 — 뜻이 없거나 한자를 읽을 수 없으면 줄이 없다(옛 응답 포함)", () => {
  assert.equal(evaluationPhrase(undefined, summaryOf("瑞", "潤")), null);
  assert.equal(evaluationPhrase(null, summaryOf("瑞", "潤")), null);
  assert.equal(evaluationPhrase({ phrase: " ", source: "pair" }, summaryOf("瑞", "潤")), null);
  assert.equal(evaluationPhrase({ phrase: "상서롭고", source: "pair" }, null), null);
  assert.equal(evaluationPhrase({ phrase: "상서롭고", source: "pair" }, summaryOf("瑞", null)), null);
});

test("한자를 바꾸고 기다리는 동안 — 바꾼 칸에는 옛 글자의 풀이가 남지 않고, 안 바꾼 칸의 풀이는 그대로다", () => {
  const view = blockView(summaryOf("瑞", "潤"), { surname: [null], name: [{ kind: "hanja", fact: fact("書", "글 서") }, null] });
  assert.equal(view.waiting, true);
  assert.equal(view.syllables[0].hanja.character, "書");
  assert.equal(view.syllables[0].note ?? null, null);
  assert.equal(view.syllables[1].note, "潤 풀이");
  const none = blockView(summaryOf("瑞", "潤"), { surname: [null], name: [{ kind: "none" }, null] });
  assert.equal(none.syllables[0].note ?? null, null);
});

test("자리 — 평가는 이름 아래·요약 위, 글자 풀이는 훈 아래, 추천은 한자가 있는 카드마다", () => {
  const result = read("src", "app", "evaluate", "EvaluateResult.tsx");
  const at = result.indexOf('className="eval-name-phrase"');
  assert.ok(at > result.indexOf("<HanjaNameNotice") && at < result.indexOf("{data.summary}"));
  assert.match(read(...DESIGN, "HanjaSummaryBlock.tsx"), /"뜻 풀이 없음"\}<\/p>\}\n[^\n]*\n\s*\{fact && syllable\.note && /);
  for (const [file, count] of [["SmartResult.tsx", 2], ["SmartResultParent.tsx", 3], ["SmartResultRare.tsx", 2], ["TwinResultCards.tsx", 1], ["DualCard.tsx", 1]])
    assert.equal((read(...DESIGN, file).match(/<NamePhrase /g) ?? []).length, count, file);
  // 희귀 성씨 카드는 한자 칸을 바꿔 볼 수 있다 — 기본 글자일 때만 그 뜻을 보인다
  assert.match(read(...DESIGN, "SmartResultRare.tsx"), /picks\.every\(\(pick\) => pick === 0\) && <NamePhrase/);
});

test("인쇄 — 글자 한 칸은 쪽 경계에서 갈리지 않는다(글자 풀이 줄이 늘어 칸이 길어졌다)", () => {
  assert.match(read(...DESIGN, "HanjaSummaryBlock.tsx"), /\.eval-hanja-block \[role="group"\] > div \{\n\s*break-inside: avoid;/);
});

test("AI 도구로 쓴 문장이라는 공개에 이 줄도 들어 있다", () => {
  assert.match(read("src", "app", "about", "page.tsx"), /평가·추천 결과의 이름 뜻 한 줄과 글자 풀이/);
  assert.match(read("src", "app", "method", "page.tsx"), /평가·추천 결과의 이름 뜻은 AI 도구로 지은 문장/);
});
