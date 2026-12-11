// 2026-12-11 사용자 결정 — 추천 순서 세 규칙(같은 끝 글자 2개까지 · 순우리말·3글자 같은 첫·끝 글자 2개까지 · 1위에서 반대 성별이 더 많은 이름 빼기) — `npm test`
//
// 셋 다 서버가 순서만 바꾼다. 화면에서 고정하는 것:
//  - 화면이 응답을 다시 줄 세우지 않는다 — 점수순으로 세우면 규칙이 화면에서 사라진다(옮기는 함수를 실제로 돌려 보고, 화면 파일에 정렬이 없는지도 본다).
//  - 점수가 더 높은 카드가 아래에 보이는 목록에만 안내 한 줄(lib/order-note) — 점수 차례 그대로인 목록·안내가 없는 탭에는 그리지 않는다.
//  - 사이트 문장 어디에도 '점수 높은 순'이라고 적지 않는다.
// 표본 값은 지어낸 것이다.
import "./resolve-ts.mjs";
import { test, after } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const SRC = path.join(path.dirname(fileURLToPath(import.meta.url)), "..", "src");
const read = (rel) => readFileSync(path.join(SRC, rel), "utf8").replace(/\r\n/g, "\n");
const stripComments = (s) =>
  s.replace(/\{\/\*[\s\S]*?\*\/\}/g, "").replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

const { scoreOrderNote } = await import("../src/lib/order-note.ts");
const { wrapPureKoreanResponse, wrapThreeSyllableResponse } = await import("../src/lib/specialty-candidates.ts");

const SR = read("components/design/SmartResult.tsx");

/** `function NAME(` 부터 본문 끝 `}` 까지(tests/fix1127-smart.test.mjs 와 같은 방식) */
function extractFunction(name) {
  const start = SR.search(new RegExp(`(?:export )?function ${name}\\(`));
  assert.ok(start >= 0, `SmartResult.tsx 에서 function ${name} 을 찾지 못했다`);
  let i = SR.indexOf("(", start);
  let depth = 0;
  for (; i < SR.length; i++) {
    if (SR[i] === "(") depth++;
    else if (SR[i] === ")" && --depth === 0) break;
  }
  i = SR.indexOf("{\n", i);
  depth = 0;
  for (let j = i; j < SR.length; j++) {
    if (SR[j] === "{") depth++;
    else if (SR[j] === "}" && --depth === 0) return SR.slice(start, j + 1);
  }
  throw new Error(`function ${name} 의 끝을 찾지 못했다`);
}

function extractConst(name) {
  const start = SR.indexOf(`const ${name}`);
  assert.ok(start >= 0, `SmartResult.tsx 에서 const ${name} 을 찾지 못했다`);
  return SR.slice(start, SR.indexOf("\n};", start) + 3);
}

// mapResponse(서버 응답 → 화면 탭)를 소스에서 잘라 돌린다 — .tsx 는 node 가 바로 읽지 못한다
const dir = mkdtempSync(path.join(tmpdir(), "order-rules-1211-"));
after(() => rmSync(dir, { recursive: true, force: true }));
const modulePath = path.join(dir, "map-response.ts");
writeFileSync(
  modulePath,
  [
    `import { isHangulOnlySyllable, normalizeSpecialtyTags } from ${JSON.stringify(pathToFileURL(path.join(SRC, "lib", "specialty-candidates.ts")).href)};`,
    extractConst("REQUIRED_CHAR_POSITION_TAG"),
    extractConst("CATEGORY_DESCRIPTIONS"),
    ...["rarityFromTags", "mapCandidate", "parseHanjaOption", "glossForSyllable", "requiredCharMeaning", "normalizeRequiredCharCandidate"].map(extractFunction),
    `export ${extractFunction("mapResponse")}`,
  ].join("\n\n"),
);
const { mapResponse } = await import(pathToFileURL(modulePath).href);

const card = (name, score, extra = {}) => ({ name, fullName: `김${name}`, meaning: "", score, tags: [], phonologyNotes: [], ...extra });
const fullNames = (list) => list.map((c) => c.fullName);
/** CategoryBanner 가 넘기는 값과 같은 꼴 */
const shown = (cat) => cat.names.map((n) => (n.hasScore ? n.finalScore : null));

// ------------------------------------------------------------ 순서
test("/search 결과 — 서버 순서 그대로 그린다(1위보다 점수가 높은 2위도), Top Pick 은 응답의 topPick", () => {
  const standard = [card("도윤", 82), card("하주", 86), card("서진", 84), card("은호", 85)];
  const three = [card("누리빛", 72.7), card("해오름", 70), card("나루빛", 72.1)];
  const { topPick, categories } = mapResponse({
    lastName: "김",
    isRareSurname: false,
    totalCount: 7,
    topPick: { categoryType: "standard", categoryLabel: "한자 이름", candidate: standard[0] },
    categories: [
      { type: "standard", label: "한자 이름", engineUsed: "", names: standard },
      { type: "three-syllable", label: "3글자 이름", engineUsed: "", names: three },
    ],
  });
  assert.deepEqual(categories.map((c) => c.type), ["standard", "three-syllable"]);
  assert.deepEqual(fullNames(categories[0].names), ["김도윤", "김하주", "김서진", "김은호"]);
  assert.deepEqual(fullNames(categories[1].names), ["김누리빛", "김해오름", "김나루빛"]);
  assert.equal(topPick.candidate.fullName, "김도윤");
});

test("/pure-korean·/three-syllable — 응답 순서 그대로, Top Pick 은 첫 후보(점수가 더 높은 이름이 뒤에 있어도)", () => {
  const pk = wrapPureKoreanResponse(
    { lastName: "김", totalCount: 3, candidates: [["이슬", 79], ["하늘", 71], ["이룸", 78]].map(([name, pronunciationScore]) => ({ name, fullName: `김${name}`, meaning: "", origin: "", genderFit: "neutral", toneFit: "soft", pronunciationScore })) },
    "김",
  );
  assert.deepEqual(fullNames(pk.categories[0].names), ["김이슬", "김하늘", "김이룸"]);
  assert.equal(pk.topPick.candidate.fullName, "김이슬");

  const ts = wrapThreeSyllableResponse(
    [["솔바람", 70], ["해오름", 66], ["누리빛", 73]].map(([name, pronunciationScore]) => ({ name, fullName: `김${name}`, meaning: "", nameType: "pure-korean", components: [], pronunciationScore, genderTag: "neutral", toneTag: "neutral", phonologyNotes: [] })),
    "김",
  );
  assert.deepEqual(fullNames(ts.categories[0].names), ["김솔바람", "김해오름", "김누리빛"]);
  assert.equal(ts.topPick.candidate.fullName, "김솔바람");
});

test("추천 화면 파일에 후보를 줄 세우는 코드가 없다(/search 의 정렬 하나는 세션에 담아 둔 결과를 시각순으로 추리는 것)", () => {
  const SORT = /\.(?:sort|toSorted|reverse|toReversed)\([^\n]*/g;
  for (const rel of [
    "components/design/SmartResult.tsx",
    "lib/specialty-candidates.ts",
    "lib/order-note.ts",
    "app/pure-korean/page.tsx",
    "app/three-syllable/page.tsx",
    "app/creative/page.tsx",
    "app/required-char/page.tsx",
  ]) assert.deepEqual(stripComments(read(rel)).match(SORT) ?? [], [], rel);
  assert.deepEqual(stripComments(read("app/search/page.tsx")).match(SORT), [".sort((a, b) => entries[b].savedAt - entries[a].savedAt)"]);
});

// ------------------------------------------------------------ 안내 한 줄
const NOTES = {
  standard: "출생신고 통계도 함께 보고 순서를 정해서, 점수가 더 높은 이름이 아래에 있을 수 있어요",
  "pure-korean": "비슷한 이름이 몰리지 않게 섞어 놓아서, 점수가 더 높은 이름이 아래에 있을 수 있어요",
  "three-syllable": "사전에 모아 둔 이름을 먼저 놓고 비슷한 이름이 몰리지 않게 해서, 점수가 더 높은 이름이 아래에 있을 수 있어요",
};

test("순서 안내 — 위 카드보다 점수가 높은 카드가 아래에 있을 때만, 탭마다 그 까닭 한 줄", () => {
  for (const [type, text] of Object.entries(NOTES)) {
    assert.equal(scoreOrderNote(type, [82, 86, 84]), text, `${type}: 2위가 1위보다 높다`);
    assert.equal(scoreOrderNote(type, [90, 80, 81]), text, `${type}: 3위가 2위보다 높다`);
    assert.equal(scoreOrderNote(type, [90, 84, 84, 70]), null, `${type}: 점수 차례 그대로(같은 점수 포함)`);
    assert.equal(scoreOrderNote(type, [84]), null);
    assert.equal(scoreOrderNote(type, []), null);
    assert.equal(scoreOrderNote(type, [null, null]), null, `${type}: 점수를 보이지 않는 카드뿐`);
    assert.equal(scoreOrderNote(type, [80, null, 85]), text, `${type}: 점수 없는 카드는 건너뛰고 본다`);
  }
});

test("순서 안내 — 세 규칙의 자리가 아닌 탭에는 순서가 어떻든 그리지 않는다", () => {
  for (const type of ["creative", "parent-based", "required-char", "dual-name", "twin", "rare-surname", "constructor", ""])
    assert.equal(scoreOrderNote(type, [70, 90]), null, type);
});

test("순서 안내 — 카드에 보이는 정수 점수로 본다(79.4 → 79.1 → 79.4 처럼 같은 79 로 보이면 안내하지 않는다)", () => {
  const cat = (scores) =>
    mapResponse({ lastName: "김", topPick: null, categories: [{ type: "pure-korean", label: "", engineUsed: "", names: scores.map((s, i) => card(`이름${i}`, s)) }] }).categories[0];
  assert.equal(scoreOrderNote("pure-korean", shown(cat([79.4, 79.1, 79.4]))), null);
  assert.equal(scoreOrderNote("pure-korean", shown(cat([79.4, 78.4, 78.6]))), NOTES["pure-korean"]);
  // 카테고리 띠가 이 값을 넘기고, 설명 아래에 한 번만 그린다
  const banner = stripComments(extractFunction("CategoryBanner"));
  assert.match(banner, /scoreOrderNote\(\s*cat\.type,\s*cat\.names\.map\(\(n\) => \(n\.hasScore \? n\.finalScore : null\)\)\s*\)/);
  assert.equal(banner.match(/\{orderNote\}/g)?.length, 1);
  assert.ok(banner.indexOf("{orderNote}") > banner.indexOf("{cat.description}"));
});

test("순서 안내 — 짧고 사실만: 내부 문턱 숫자·순위 자랑·길흉·사람 검수 낱말이 없고, 한자 이름 순서는 서버가 출생 통계로 정한다", () => {
  for (const [type, text] of Object.entries(NOTES)) {
    assert.ok([...text].length <= 70, `${type}: ${[...text].length}자`);
    assert.doesNotMatch(text, /\d|최고|1위|가장|검수|전문가|길한|흉|운이/, type);
  }
  // '출생신고 통계도 함께 보고'의 근거 — 탭 순서·Top Pick 을 정하는 곳이 출생 통계를 읽는다. 바뀌면 문장도 다시 볼 것
  const service = readFileSync(path.join(SRC, "..", "..", "Application", "Services", "SmartRecommendationService.cs"), "utf8");
  assert.match(service, /NameGenderData\.NameCounts\(/);
});

// ------------------------------------------------------------ 거짓이 되는 문장
test("사이트 문장 어디에도 점수 높은 순이라고 적지 않는다(주석은 빼고 src 전체)", () => {
  const files = readdirSync(SRC, { recursive: true }).map(String).filter((f) => /\.tsx?$/.test(f));
  assert.ok(files.length > 100, `${files.length}개`);
  const claim = /점수[가이]?\s*(?:가장\s*)?(?:높은|좋은)\s*(?:순|차례|이름부터|것부터)|점수\s?순|최고점\s*(?:후보|이름)|높은 점수\s*(?:순|부터)/;
  for (const f of files) {
    const hit = claim.exec(stripComments(read(f)));
    assert.equal(hit, null, `${f}: '${hit?.[0]}'`);
  }
  // 핵심 추천의 뜻 — 옛 주석 '전 카테고리 통합 중 최고점'은 사실이 아니다(한자 이름 탭 1위)
  assert.doesNotMatch(read("lib/types.ts"), /통합 중 최고점/);
});
