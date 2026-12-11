// 11/27 생성 엔진 2단계 — 특화 엔진(서버 갈래 be1127-gen)의 화면 쪽 — `npm test`
//
// 고정하는 것(버그 key):
//  - rare-hanja-per-syllable: 서버 hanjaOptionsBySyllable(음절별 묶음) → 결과 화면 음절별 묶음. 옛 응답(평평한 hanjaOptions)은 한 묶음 그대로.
//    카드 얼굴은 음절마다 고른 글자를 잇는다(元俊 · 으뜸 원 + 준걸 준) — 옛 화면은 첫 음절 한 글자, 고르기는 두 음절 전체에서 하나
//  - rare-surname-birthdate-unused(사용자 결정: 출생일을 쓴다): 카드·Top Pick 점수 = 서버 종합 점수(없으면 옛 발음 조화), 출생일 칸 안내,
//    /search 특이 성씨 탭 이름표는 새 응답이면 종합('FINAL'), 옛 응답만 '발음 조화'
//  - creative-surname-tailored-missing: /creative 안내가 실제 결과(성씨와 이어 읽으면 낱말이 되는 이름 — 그런 짝이 있는 성씨만 + 흔치 않은 실명)를 말하고,
//    문구의 예시가 서버의 검수 낱말 표(CreativeNamingEngine.VerifiedSurnameWords)에 있다
// .tsx 순수 함수는 `// #region 이름` 구간을 떼어 임시 .ts 로 읽는다(fix1127-parent-rare 와 같은 방식). 표본은 지어낸 값(남궁·원준·봉).
import { test, after } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

import "./resolve-ts.mjs";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const SRC = path.join(HERE, "..", "src");
const read = (rel) => readFileSync(path.join(SRC, rel), "utf8").replace(/\r\n/g, "\n");
const fromRepo = (rel) => readFileSync(path.join(HERE, "..", "..", rel), "utf8").replace(/\r\n/g, "\n");
const stripComments = (s) =>
  s.replace(/\{\/\*[\s\S]*?\*\/\}/g, "").replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

const RARE_PAGE = "app/rare-surname/page.tsx";
const RARE_RESULT = "components/design/SmartResultRare.tsx";

let tmp;
after(() => {
  if (tmp) rmSync(tmp, { recursive: true, force: true });
});

async function loadRegion(rel, name, names) {
  const src = read(rel);
  const start = src.indexOf(`// #region ${name}`);
  const end = src.indexOf(`// #endregion ${name}`);
  assert.ok(start >= 0 && end > start, `${rel}: '// #region ${name}' 구간을 찾지 못했다`);
  tmp ??= mkdtempSync(path.join(tmpdir(), "fix1127-gen-specialty-"));
  const file = path.join(tmp, `${name}.ts`);
  writeFileSync(file, `${src.slice(start, end)}\nexport { ${names.join(", ")} };\n`);
  return import(pathToFileURL(file).href);
}

const groups = await loadRegion(RARE_PAGE, "rare-hanja-groups", ["rareHanjaGroups", "parseHanjaOption", "averageOf"]);

// ─── 음절별 한자 묶음 ────────────────────────────────────────────────

test("새 응답 — 음절마다 묶음, 첫 칸이 기본(배정 한자), 뜻은 서버 훈음 그대로", () => {
  const r = groups.rareHanjaGroups(
    [
      { syllable: "원", options: [{ char: "元", gloss: "으뜸 원" }, { char: "園", gloss: "동산 원" }, { char: "源", gloss: "근원 원" }] },
      { syllable: "준", options: [{ char: "俊", gloss: "준걸 준" }, { char: "峻", gloss: "높을 준" }] },
    ],
    ["元(으뜸 원)", "園(동산 원)", "源(근원 원)", "俊(준걸 준, 순임금 순)", "峻(높을 준/준엄할 준)"]
  );
  assert.deepEqual(r, [
    {
      syllable: "원",
      options: [
        { char: "元", meaning: "으뜸 원", isDefault: true },
        { char: "園", meaning: "동산 원", isDefault: false },
        { char: "源", meaning: "근원 원", isDefault: false },
      ],
    },
    {
      syllable: "준",
      options: [
        { char: "俊", meaning: "준걸 준", isDefault: true },
        { char: "峻", meaning: "높을 준", isDefault: false },
      ],
    },
  ]);
});

test("새 응답 — 한자 옵션이 없는 음절도 묶음으로 남긴다(카드가 그 음절을 한글로 그린다), 빈 글자는 뺀다", () => {
  const r = groups.rareHanjaGroups(
    [
      { syllable: "봄", options: [] },
      { syllable: "이", options: [{ char: "", gloss: "" }, { char: "伊", gloss: "저 이" }] },
    ],
    []
  );
  assert.deepEqual(r, [
    { syllable: "봄", options: [] },
    { syllable: "이", options: [{ char: "伊", meaning: "저 이", isDefault: true }] },
  ]);
});

test("옛 응답(평평한 목록뿐) — 이름표 없는 한 묶음, 첫 칸만 기본(3개씩 잘라 음절에 나누지 않는다)", () => {
  const r = groups.rareHanjaGroups(undefined, ["元(으뜸 원)", "園(동산 원)", "俊(준걸 준, 순임금 순)", "蓮(연꽃 련(연))"]);
  assert.equal(r.length, 1);
  assert.equal(r[0].syllable, "");
  assert.deepEqual(r[0].options.map((o) => o.char), ["元", "園", "俊", "蓮"]);
  assert.deepEqual(r[0].options.map((o) => o.isDefault), [true, false, false, false]);
  assert.equal(r[0].options[3].meaning, "연꽃 련(연)", "뜻 안의 괄호");
  assert.deepEqual(groups.rareHanjaGroups(null, null), []);
  assert.deepEqual(groups.rareHanjaGroups([], []), []);
});

test("평균 — 값이 모두 있을 때만(옛 응답의 종합 점수 칸은 비어 있다)", () => {
  assert.equal(groups.averageOf([85, 86, 88]), 86);
  assert.equal(groups.averageOf([85, undefined]), undefined);
  assert.equal(groups.averageOf([]), undefined);
});

// ─── 결과 화면 ────────────────────────────────────────────────────

test("카드·Top Pick — 음절별 묶음을 쓰고, 고르기는 음절마다(옛 칸 하나 activeHanjaIdx 없음)", () => {
  const code = stripComments(read(RARE_RESULT));
  assert.doesNotMatch(code, /activeHanjaIdx/);
  assert.doesNotMatch(code, /\bhanjaOptions\b/, "결과 화면 후보 타입은 음절별 묶음(hanjaGroups)만");
  assert.match(code, /hanjaGroups: RareHanjaGroup\[\];/);
  assert.match(code, /const \[picks, setPicks\] = useState<number\[\]>\(\(\) => initialPicks\(c\.hanjaGroups\)\);/);
  assert.match(code, /setPicks\(\(prev\) => prev\.map\(\(v, j\) => \(j === gi \? i : v\)\)\);/);
  // Top Pick 도 음절마다 기본 한자를 잇는다
  assert.match(code, /const face = hanjaFace\(top\.hanjaGroups, initialPicks\(top\.hanjaGroups\)\);/);
  // 뜻은 ' + '로 잇는다
  assert.match(code, /meaning: meanings\.join\(" \+ "\)/);
});

test("점수 자리 — 서버 종합 점수가 있으면 '종합'(아래 작게 발음 조화), 없으면 옛 '발음 조화'", () => {
  const code = stripComments(read(RARE_RESULT));
  assert.match(code, /c\.finalScore != null\s*\? \{ value: c\.finalScore, label: "종합", eyebrow: "TOTAL" \}\s*: \{ value: c\.harmonyScore, label: "발음 조화", eyebrow: "HARMONY" \}/);
  assert.match(code, /label=\{sa\.averageFinal != null \? "평균 종합 점수" : "평균 발음 조화"\}/);
  // 종합 풀이는 응답의 세 값으로만(지어낸 값 없음)
  assert.match(code, /종합 \{c\.finalScore\}점은 미학 \{c\.aestheticScore\}점과 출생 정보 조화 \{c\.birthHarmonyScore\}점을 7:3으로 합친 점수예요/);
});

test("/rare-surname — 출생일 칸 아래 안내가 출생일을 쓰는 곳을 말하고, 칸이 그 안내를 가리킨다", () => {
  const code = read(RARE_PAGE);
  assert.match(code, /const BIRTH_DATE_HINT = "사주 조화를 계산해 종합 점수와 카드 한자에 반영해요\(시각을 넣으면 시각까지\)\.";/);
  assert.match(code, /aria-describedby=\{\s*birthDateMissing \? "rare-birth-hint rare-surname-error" : "rare-birth-hint"\s*\}/);
  // 서버가 실제로 출생일·시각을 엔진에 넘긴다(옛 컨트롤러는 BirthTime 을 읽지 않았다)
  const controller = fromRepo("Api/Controllers/RecommendationsController.cs");
  assert.match(controller, /_rareSurnameEngine\.AnalyzeAndRecommendAsync\(\s*request\.LastName,\s*birthDate,[\s\S]{0,240}request\.Count,\s*birthTime\);/);
});

// ─── /creative 안내 ───────────────────────────────────────────────

test("/creative — 안내는 실제 결과를 말하고, 예시 낱말은 서버의 검수 낱말 표에 있다", () => {
  const page = stripComments(read("app/creative/page.tsx"));
  assert.doesNotMatch(page, /의미·어원을 활용해/, "한 번도 나오지 않는 결과를 약속하던 옛 문구");
  const m = /성씨와 이어 읽으면 낱말이 되는 이름\(([^)]*)처럼 그런 짝이 있는 성씨만\)과, 성씨와 발음이 어울리는 흔치 않은 실명/.exec(page);
  assert.ok(m, "안내 문구");
  const words = verifiedSurnameWords();
  for (const ex of m[1].split("·")) assert.ok(words.has(ex), `예시 '${ex}'가 서버 표에 없다`);
});

// ─── 11/27 재검토 반영 — /creative 메타 설명 · /rare-surname 고려사항 ───────────────────────

// 검수 낱말은 성별 결과 함께 VerifiedSurnameWordGenders 표에 있다(2026-12-08 결정 6-4 — VerifiedSurnameWords 는 그 표의 낱말). 안내 예시는 성별을 고르기 전
// 화면에도 보이므로 중성 낱말이어야 한다(남아·여아 어느 요청에서도 먼저 자리를 받는다)
function verifiedSurnameWords() {
  const engine = fromRepo("Application/Engines/CreativeNamingEngine.cs");
  const table = /VerifiedSurnameWordGenders = new Dictionary<string, string>\(StringComparer\.Ordinal\)\s*\{([\s\S]*?)\n    \};/.exec(engine.replace(/\r\n/g, "\n"));
  assert.ok(table, "서버 검수 낱말 표");
  const rows = [...table[1].matchAll(/\["([가-힣]+)"\] = "(male|female|neutral)"/g)];
  assert.ok(rows.length >= 40, `검수 낱말 ${rows.length}개`);
  return new Set(rows.filter((x) => x[2] === "neutral").map((x) => x[1]));
}

test("/creative 메타 설명 — 엔진에 없는 예시를 쓰지 않고 page.tsx 안내와 같은 것을 말한다", () => {
  // 옛 설명 '성씨의 한자 뜻을 활용해 … 김(金)+빛나리, 박(朴)+소담 같은 의미 연결형 작명'은 엔진에 없는 예시(빛나리)와 자리를 받지 않는 뜻 확장 행(소담)이었다
  const layout = stripComments(read("app/creative/layout.tsx"));
  const page = stripComments(read("app/creative/page.tsx"));
  for (const gone of ["빛나리", "소담", "한자 뜻", "의미 연결형", "문장형", "하나의 문장"])
    assert.ok(!layout.includes(gone), `메타 설명의 옛 약속 '${gone}'`);
  const desc = /description:\s*"([^"]+)"/.exec(layout);
  assert.ok(desc, "메타 description");
  const m = /성씨와 이어 읽으면 낱말이 되는 이름\(([^)]*)처럼 그런 짝이 있는 성씨만\)과, 성씨와 발음이 어울리는 흔치 않은 실명/.exec(desc[1]);
  assert.ok(m, `메타 설명이 page.tsx 안내와 같은 두 갈래를 말한다: ${desc[1]}`);
  const words = verifiedSurnameWords();
  for (const ex of m[1].split("·")) assert.ok(words.has(ex), `메타 설명 예시 '${ex}'가 서버 표에 없다`);
  // page.tsx 안내의 예시와 같은 낱말
  const pageEx = /성씨와 이어 읽으면 낱말이 되는 이름\(([^)]*)처럼/.exec(page);
  assert.ok(pageEx);
  assert.equal(m[1], pageEx[1]);
  const og = /openGraph:[\s\S]*?description:\s*"([^"]+)"/.exec(layout);
  assert.ok(og && og[1].includes("낱말이 되는 이름") && og[1].includes("흔치 않은 실명"), `OG 설명: ${og && og[1]}`);
});

test("/rare-surname 고려사항·추천 전략 — 엔진 발음 조화 항목(받침 소리 변화·음령오행·모음 소리)을 말하고, 엔진 원문에 그 항목이 있다", () => {
  // 11/27 재검토: 첫 줄이 '이어지는 소리'만 말해 카드 근거('성씨와 이름 첫 글자 음령오행 상생'·'모음 소리가 같아')와 어긋났다
  const page = stripComments(read(RARE_PAGE));
  assert.match(page, /이름 첫 글자가 이어지는 소리\(받침 때문에 이름 첫소리가 바뀌는지\), 두 글자의 음령오행과 모음 소리를 점수에 넣었어요/);
  assert.match(page, /이름 첫소리가 된소리·거센소리 등으로 바뀌지 않고 부드럽게 이어지며/);
  assert.match(page, /성씨와 이름 첫 글자의 모음 소리가 겹치지 않는 이름/);
  const engine = fromRepo("Application/Engines/RareSurnameEngine.cs");
  // 2026-12-08 결정 10-3 — 옛 EvalOhaengSynergy(역방향도 상생·상극) 대신 조화·/evaluate 와 같은 정방향 판정
  assert.match(
    engine,
    /GetEumryeongRelation\(\s*KoreanUtils\.GetEumryeongFiveElement\(lastName\[\^1\]\), KoreanUtils\.GetEumryeongFiveElement\(first\[0\]\)\)/,
    "성씨 끝 글자 → 이름 첫 글자 음령오행",
  );
  assert.match(engine, /SameVowelSound\(lastName\[\^1\], first\[0\]\)/, "성씨와 이름 첫 글자 모음 소리");
  assert.match(engine, /JointChange\.NameTense/, "이름 첫소리가 된소리로 바뀌는 칸");
});
