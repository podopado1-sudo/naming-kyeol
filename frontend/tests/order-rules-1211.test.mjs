// 2026-12-11 사용자 결정 — 추천 순서 세 규칙(같은 끝 글자 2개까지 · 순우리말·3글자 같은 첫·끝 글자 2개까지 · 1위에서 반대 성별이 더 많은 이름 빼기) — `npm test`
//
// 셋 다 서버가 순서만 바꾼다. 화면에서 고정하는 것:
//  - 화면이 응답을 다시 줄 세우지 않는다 — 점수순으로 세우면 규칙이 화면에서 사라진다(옮기는 함수를 실제로 돌려 보고, 화면 파일에 정렬이 없는지도 본다).
//  - 점수가 더 높은 카드가 아래에 보이는 목록에만 안내 한 줄(lib/order-note) — 점수 차례 그대로인 목록·안내가 없는 탭에는 그리지 않는다.
//    문장의 까닭은 그 목록에서 실제로 차례를 바꾼 것이어야 한다 — 서버가 차례를 정하는 줄까지 본다.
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
// 2026-12-11 순서 규칙을 넣은 엔진의 출력에서 안내가 뜨는 목록(카드에 보이는 정수 점수로 셈 — 규칙을 바꾸면 다시 셀 것):
//  - 한자 이름(dump-gen smart 격자 654호출 — 키워드 없음): 291목록·뒤집힌 쌍 1,110. 모두 lib/order-note 머리말의 통계 까닭 넷으로 설명된다. 핵심 추천보다 점수가 높은 카드가 있는 호출은
//    남아 218 가운데 25 → 92(여아 10·무관 1 은 그대로). 키워드를 넣은 1,800호출에서는 넷으로 설명되지 않는 쌍이 둘 있다 — 청한 이름은 '1위에서 빼기'의 예외라 영주 82 가 하주 83·84 위에 선다
//  - 순우리말(89성 × 성별 3 × 톤 3): 무관 267목록 가운데 10개 131 · 20개 247 · 30개 258, 남녀 534목록 가운데 0 · 403 · 467. 뒤집히는 자리는 4·11·21위뿐이다
//  - 3글자(× 유형 3): 무관 '순우리말' 유형 267목록은 모두(4위 — 30개의 14목록에는 모아 둔 이름보다 점수가 높은 조합 이름도 아래에 있다). 그 밖의 2,136목록은 10개 369 · 20개 1,386 · 30개 2,049 이고, 그 까닭이 같은 글자 미루기뿐인 것이 179 · 510 · 530,
//    모아 둔 이름 먼저뿐인 것이 181 · 204 · 187, 둘 다인 것이 9 · 672 · 1,332 다. /search 3글자 탭은 801 가운데 0
const TAIL = ", 점수가 더 높은 이름이 아래에 있을 수 있어요";
const STATS = `출생신고 통계도 함께 보고 순서를 정해서${TAIL}`;
const SPREAD = `비슷한 이름이 몰리지 않게 섞어 놓아서${TAIL}`;
const CURATED = `미리 모아 둔 이름을 먼저 놓고 비슷한 이름은 흩어 놓아서${TAIL}`;
const MIX_SPREAD = `앞쪽에는 성별을 섞어 놓고 비슷한 이름이 몰리지 않게 해서${TAIL}`;
const PURE = ["순우리말", "3글자"];
const MIXED = ["혼합", "3글자"];

/** 카테고리 띠에 넘어가는 꼴 — 점수 null 은 점수를 보이지 않는 카드 */
const catOf = (type, scores, tags = []) => ({ type, names: scores.map((s) => ({ hasScore: s != null, finalScore: s ?? 0, tags })) });

test("순서 안내 — 위 카드보다 점수가 높은 카드가 아래에 있을 때만 한 줄", () => {
  for (const [type, gender, tags, text] of [
    ["standard", "male", [], STATS],
    ["standard", "none", [], STATS],
    ["pure-korean", "none", [], MIX_SPREAD],
    ["pure-korean", "female", [], SPREAD],
    ["three-syllable", "none", PURE, MIX_SPREAD],
    ["three-syllable", "none", MIXED, CURATED],
    ["three-syllable", "female", PURE, CURATED],
  ]) {
    const note = (scores) => scoreOrderNote(catOf(type, scores, tags), gender);
    const label = `${type}·${gender}·${tags[0] ?? ""}`;
    assert.equal(note([82, 86, 84]), text, `${label}: 2위가 1위보다 높다`);
    assert.equal(note([90, 80, 81]), text, `${label}: 3위가 2위보다 높다`);
    assert.equal(note([90, 84, 84, 70]), null, `${label}: 점수 차례 그대로(같은 점수 포함)`);
    assert.equal(note([84]), null);
    assert.equal(note([]), null);
    assert.equal(note([null, null]), null, `${label}: 점수를 보이지 않는 카드뿐`);
    assert.equal(note([80, null, 85]), text, `${label}: 점수 없는 카드는 건너뛰고 본다`);
    assert.equal(note([85, null, 80]), null, `${label}: 점수 없는 카드를 0점으로 보지 않는다`);
  }
});

test("순서 안내의 까닭 — 성별 섞기는 성별 무관 요청의 순우리말·3글자 '순우리말' 유형에만 적는다", () => {
  const up = [80, 79, 70, 78];
  // 순우리말: 무관은 1~3위 섞기(4위에서 뒤집힘)와 같은 글자 미루기(11·21위)가 함께, 성별을 고른 요청은 미루기만이 까닭이다
  for (const g of ["none", undefined, ""]) assert.equal(scoreOrderNote(catOf("pure-korean", up), g), MIX_SPREAD, String(g));
  for (const g of ["male", "female"]) assert.equal(scoreOrderNote(catOf("pure-korean", up), g), SPREAD, g);
  // 3글자: 섞는 것은 무관 + 순우리말 유형뿐
  for (const g of ["none", undefined]) assert.equal(scoreOrderNote(catOf("three-syllable", up, PURE), g), MIX_SPREAD, String(g));
  for (const g of ["male", "female"]) assert.equal(scoreOrderNote(catOf("three-syllable", up, PURE), g), CURATED, g);
  for (const tags of [MIXED, ["한자", "3글자"], ["3글자"]]) assert.equal(scoreOrderNote(catOf("three-syllable", up, tags), "none"), CURATED, tags[0]);
  // /search 3글자 탭은 세 유형이 함께다
  const tab = catOf("three-syllable", up, PURE);
  tab.names[2] = { ...tab.names[2], tags: MIXED };
  assert.equal(scoreOrderNote(tab, "none"), CURATED);
});

test("순서 안내 — 세 규칙의 자리가 아닌 탭에는 순서가 어떻든 그리지 않는다", () => {
  for (const type of ["creative", "parent-based", "required-char", "dual-name", "twin", "rare-surname", "constructor", ""])
    for (const g of ["none", "male"]) assert.equal(scoreOrderNote(catOf(type, [70, 90]), g), null, `${type}·${g}`);
});

test("순서 안내 — 카드에 보이는 정수 점수로 본다(79.4 → 79.1 → 79.4 처럼 같은 79 로 보이면 안내하지 않는다)", () => {
  const cat = (scores) =>
    mapResponse({ lastName: "김", topPick: null, categories: [{ type: "pure-korean", label: "", engineUsed: "", names: scores.map((s, i) => card(`이름${i}`, s)) }] }).categories[0];
  assert.equal(scoreOrderNote(cat([79.4, 79.1, 79.4]), "none"), null);
  assert.equal(scoreOrderNote(cat([79.4, 78.4, 78.6]), "none"), MIX_SPREAD);
});

test("순서 안내 — 단독 화면 응답이 그대로 이어진다: 3글자는 유형 칩으로, 성별은 페이지가 넘긴 요청 값으로 가른다", () => {
  const three = (nameType) =>
    mapResponse(wrapThreeSyllableResponse([["아라별", 76.4], ["누리빛", 72.7], ["솔바람", 63.05], ["나래솔", 71.9]].map(([name, pronunciationScore]) => ({ name, fullName: `김${name}`, meaning: "", nameType, components: [], pronunciationScore, phonologyNotes: [] })), "김")).categories[0];
  assert.equal(scoreOrderNote(three("pure-korean"), "none"), MIX_SPREAD);
  assert.equal(scoreOrderNote(three("mixed"), "none"), CURATED);
  assert.equal(scoreOrderNote(three("pure-korean"), "male"), CURATED);
  // 띠가 카테고리와 요청 성별을 넘기고, 설명 아래에 한 번만 그린다
  const banner = stripComments(extractFunction("CategoryBanner"));
  assert.match(banner, /scoreOrderNote\(cat, gender\)/);
  assert.equal(banner.match(/\{orderNote\}/g)?.length, 1);
  assert.ok(banner.indexOf("{orderNote}") > banner.indexOf("{cat.description}"));
  assert.match(stripComments(SR), /<CategoryBanner cat=\{activeCat\} gender=\{favoriteContext\?\.gender\} \/>/);
  for (const [rel, query] of [["app/pure-korean/page.tsx", "q"], ["app/three-syllable/page.tsx", "q"], ["app/search/page.tsx", "query"]])
    assert.match(stripComments(read(rel)), new RegExp(`favoriteContext=\\{\\{[^}]*gender: ${query}\\.gender\\b`), rel);
});

test("순서 안내 — 짧고 사실만: 내부 문턱 숫자·순위 자랑·길흉·사람 검수 낱말이 없다", () => {
  for (const text of [STATS, SPREAD, CURATED, MIX_SPREAD]) {
    assert.ok([...text].length <= 70, `${[...text].length}자: ${text}`);
    assert.doesNotMatch(text, /\d|최고|1위|가장|검수|전문가|길한|흉|운이/, text);
  }
});

// 문장이 말하는 까닭을 서버 코드가 실제로 하는지 — 차례를 정하는 줄 자체를 본다(보조 함수에 글자만 남아도 통과하지 않게). 깨지면 엔진만 고치지 말고 lib/order-note 의 문장도 다시 볼 것
const cs = (rel) => stripComments(readFileSync(path.join(SRC, "..", "..", "Application", rel), "utf8").replace(/\r\n/g, "\n"));
/** C# 멤버 하나의 본문 — `이름(` 선언부터 같은 들여쓰기의 다음 빈 줄까지 */
function csMember(src, name) {
  const m = new RegExp(`^    (?:public|private) static [^\\n]* ${name}\\([\\s\\S]*?(?:\\n\\s*\\n    (?=\\S)|\\n    \\}\\n)`, "m").exec(src);
  assert.ok(m, `${name} 을 찾지 못했다`);
  return m[0];
}

test("한자 이름 문장의 근거 — 탭 순서가 성별 노트와 요청 성별 출생 수로 정해진다", () => {
  const svc = cs("Services/SmartRecommendationService.cs");
  const task = svc.slice(svc.indexOf('RunSafeAsync("standard"'), svc.indexOf('"standard", "한자 이름"'));
  assert.match(task, /names = names\s*\.OrderByDescending\(n => string\.IsNullOrEmpty\(n\.GenderNote\)\)/);
  assert.match(task, /names = PromoteRequestedGenderTopTier\(names, gender\);/);
  assert.match(csMember(svc, "PromoteRequestedGenderTopTier"), /\bQualifiesForTopTier\(n, gender\)/);
  assert.match(csMember(svc, "QualifiesForTopTier"), /\bRequestedGenderBirths\(candidate\.Name, gender\) >= /);
  assert.match(csMember(svc, "RequestedGenderBirths"), /NameGenderData\.NameCounts\(name, 1\)/);
});

test("순우리말·3글자 문장의 근거 — 성별 무관 1~3위 섞기, 모아 둔 이름 먼저, 같은 글자 미루기", () => {
  const pure = cs("Engines/PureKoreanNameEngine.cs");
  assert.match(pure, /if \(normalizedGender == "none"\)\s*ordered = NoneGenderTopMix\.Arrange\(ordered, c => c\.GenderFit\b/);
  assert.match(pure, /var candidates = SyllableSpread\.ByPage\(ordered, SpreadKeys, count\);/);
  const three = cs("Engines/ThreeSyllableEngine.cs");
  // 섞기는 무관 + 순우리말 유형만 — lib/order-note 의 mixesGenders 와 같은 조건
  assert.match(three, /if \(normalizedGender == "none" && nameType\.ToLower\(\) is not \("hanja" or "mixed"\)\)[^;]*(?:;\s*)?[^;]*\bNoneGenderTopMix\.Arrange\(\w+, c => c\.GenderTag\b/);
  assert.match(three, /\bcurated\w*(?:\.Concat\(curated\w*\))*\.Concat\(fallback\w*\)/);
  assert.match(three, /\bSyllableSpread\.Split\(curated\b/);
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
