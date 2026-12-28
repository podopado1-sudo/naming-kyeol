// 2026-12-28 문장 고침 고정 — 점검 review1215 의 content-0·2·5·6·7·8·9, saju-2. `npm test`
//
// 화면이 엔진이 하지 않는 일을 말하던 문장 여덟 가지다. 옛 말이 되살아나지 않는지, 새 말이 엔진·데이터와 아직 같은지를 함께 본다
// (엔진 값·목록이 바뀌면 여기서 걸린다 — 그때는 문장도 같이 고친다).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readdirSync } from "node:fs";

import { read } from "./color-utils.mjs";

const lf = (s) => s.replace(/\r\n/g, "\n");
/** 주석을 걷고 줄바꿈·들여쓰기를 한 칸으로 — JSX 문장은 줄이 나뉘어 있다 */
const text = (...p) =>
  lf(read(...p))
    .replace(/\{\/\*[\s\S]*?\*\/\}/g, "")
    .replace(/\/\*[\s\S]*?\*\//g, "")
    .replace(/(^|[^:"'`])\/\/.*$/gm, "$1")
    .replace(/&lsquo;/g, "‘")
    .replace(/&rsquo;/g, "’")
    .replace(/\s+/g, " ");
const json = (...p) => JSON.parse(read(...p));

const ANALYSIS = text("src", "app", "analysis", "page.tsx");
const SEARCH = text("src", "app", "search", "page.tsx");
const METHOD = text("src", "app", "method", "page.tsx");
const REQUIRED = text("src", "app", "required-char", "page.tsx");
const GUIDE = text("src", "app", "guide", "page.tsx");
const insight = (slug) => lf(read("content", "insights", `${slug}.md`));
const engine = (...p) => lf(read("..", "Application", "Engines", ...p));

const hasBatchim = (ch) => (ch.charCodeAt(0) - 0xac00) % 28 !== 0;

// ─── content-0 — 미학 점수와 성씨 ─────────────────────────────

test("/analysis·/search — 미학 점수가 성씨와 이어지는 소리를 잰다고 말하지 않는다", () => {
  for (const [name, src] of [["analysis", ANALYSIS], ["search", SEARCH]]) {
    assert.doesNotMatch(src, /성씨와 이어 부를 때의 발음/, name);
    assert.match(src, /이름 글자의 발음[·과]/, name);
    assert.ok(src.includes("점수에서 성씨는 부정 연상과 복성·흔하지 않은 성씨의 리듬 보정에만 들어가요."), name);
  }
  assert.ok(ANALYSIS.includes("성씨와 이어지는 소리는 이름 평가의 ‘발음 메모’와 조화 점수의 발음오행에서 봐요."));
  assert.ok(SEARCH.includes("한자 이름은 성씨와 이어지는 소리까지 보고 후보를 모은 뒤,"));
});

test("엔진 — 발음·리듬·음절은 이름만 받고, 성씨는 부정 연상과 성씨 리듬 보정에만 넘긴다", () => {
  const src = engine("AestheticEngine.cs");
  const start = src.indexOf("string name = firstName;");
  const body = src.slice(start, src.indexOf("// ========== 톤 평가", start)).replace(/\/\/.*$/gm, "");
  assert.ok(start > 0 && body.length > 1000, "채점 본문을 찾지 못했다");
  for (const call of ["EvaluatePronunciationDifficulty(name)", "EvaluateRhythm(name)", "EvaluateLength(name)", "MeaningPartsOf(name, tone)"])
    assert.ok(body.includes(call), call);
  const uses = body.split("\n").filter((line) => line.includes("lastName")).map((line) => line.trim());
  assert.deepEqual(uses, [
    "var negative = EvaluateNegativePatterns(_negativePatterns, lastName, name);",
    "if (!string.IsNullOrEmpty(lastName))",
    "surnameBonus = EvaluateUnusualSurnameRhythm(lastName, name, breakdown.Notes);",
  ]);
  assert.match(engine("NamePoolEngine.cs"), /NamingPrinciples\.EvalSurnameFlow\(lastName, h1\.Reading\)/, "후보를 모을 때는 성씨 연결을 본다(/search 문장)");
  assert.match(engine("ExplanationEngine.cs"), /BuildPronunciationEvidence\(name, lastName\)/, "발음 메모는 성씨 연결을 말한다(/analysis 문장)");
});

test("/name 상세의 '성씨와 사주 오행까지 반영한 점수'는 그대로 — 조화의 발음오행·획수가 성씨를 실제로 본다", () => {
  assert.ok(text("src", "app", "name", "[slug]", "page.tsx").includes("성씨와 사주 오행까지 반영한 점수는"));
});

// ─── content-2 — /method 미학 배점 ────────────────────────────

const rowDetail = (label) => {
  const m = new RegExp(`\\{ label: "${label}", weight: (\\d+), detail: "([^"]*)" \\}`).exec(METHOD);
  assert.ok(m, `/method 미학 배점 '${label}' 줄을 찾지 못했다`);
  return m[2];
};

test("/method 미학 배점 — 결과지 풀이와 다른 옛 설명이 없다", () => {
  for (const old of ["동음 반복 회피", "입에 붙는지", "음절 강약", "받침 분포", "단조로움 방지", "성씨와의 결합 길이", "4·5음절", "한자 사전적 뜻", "모음 단조로움", "받침 흐름"])
    assert.ok(!METHOD.includes(old), old);
  assert.match(rowDetail("발음"), /받침 수와 글자 수/);
  assert.match(rowDetail("리듬"), /같은 첫소리\(ㅇ 제외\)[\s\S]*감점, 받침 없는 글자 뒤에 자음이 오면 가점 — 두 글자 이름은 18점이 최고/);
  assert.match(rowDetail("음절"), /^성씨를 뺀 이름 글자 수/);
  assert.match(rowDetail("의미"), /쓸 수 있는 한자들에 자연·덕목·개념 뜻이 있는지\(고른 한자 한 글자가 아니라 전체\)[\s\S]*톤을 고르지 않으면 9점이 최고/);
});

test("/method 음절 배점 숫자 = 엔진 EvaluateLength × 0.15", () => {
  const utils = engine("Utils", "KoreanUtils.cs");
  const body = /public static int EvaluateLength\(string name\)\s*\{([\s\S]*?)\n {4}\}/.exec(utils)[1];
  const raw = (n) => Number(new RegExp(`if \\(length == ${n}\\) return (\\d+);`).exec(body)[1]);
  const rest = Number(/\n\s*return (\d+);/.exec(body)[1]);
  const points = (r) => Math.floor((r * 15) / 100);
  assert.ok(
    rowDetail("음절").endsWith(`두 글자 ${points(raw(2))}점, 세 글자 ${points(raw(3))}점, 외자 ${points(raw(1))}점, 네 글자 이상 ${points(rest)}점`),
    rowDetail("음절")
  );
});

test("/method 센 첫소리 목록 = 리듬 감점이 읽는 strong_plosives", () => {
  const raw = read("..", "scripts", "negative_phonetic_patterns.json");
  const list = JSON.parse(`[${/"strong_plosives":\s*\[([^\]]*)\]/.exec(raw)[1]}]`);
  const shown = /센 첫소리\(([^)]*)\)/.exec(rowDetail("리듬"))[1].split("·");
  assert.deepEqual([...shown].sort(), [...list].sort());
});

test("/method 음운 분석 카드 — 같은 모음 세 번은 점수가 아니라 참고", () => {
  const card = /title: "음운 분석", body: "([^"]*)"/.exec(METHOD)?.[1];
  assert.ok(card, "음운 분석 카드를 찾지 못했다");
  assert.match(card, /같은 모음이 세 번 이어지면 미학 점수에는 넣지 않고 추천 결과에 참고로 알려 드립니다/);
  const vowel = json("..", "data", "phonology-vowel-harmony.json");
  const streak = vowel.characteristics.find((c) => c.id === "same_vowel_three_streak");
  assert.equal(streak.trigger.minLength, 3);
  assert.match(vowel.description, /점수에 영향 없음/);
  assert.doesNotMatch(engine("AestheticEngine.cs"), /PhonologyVowel|DescribePhonology|EvalVowelMonotony/);
});

// ─── content-5 — 유행 이름·어색한 낱말 ────────────────────────

test("/required-char·/method — 유행 이름을 모두 거른다고, 없는 아이돌·드라마 목록으로 거른다고 말하지 않는다", () => {
  assert.doesNotMatch(REQUIRED, /처음부터 빼요/);
  assert.ok(REQUIRED.includes("유행 이름 일부와 뜻이 어색한 낱말은 목록으로 걸러 빼요."));
  assert.doesNotMatch(METHOD, /아이돌|드라마|유행어/);
  assert.ok(METHOD.includes("이 사이트의 유행 이름 목록에 있으면 점수를 덜고, 그 가운데 일부는 추천 후보에서도 뺍니다(부모 이름·영어 이름에서 찾는 추천은 예외)."));
});

test("추천에서 빼는 유행 이름 목록은 감점 목록의 일부다(문장의 '그 가운데 일부')", () => {
  const names = (src) => {
    const body = /HashSet<string> TrendyNames = new\(\)\s*\{([\s\S]*?)\};/.exec(src)[1].replace(/\/\/.*$/gm, "");
    return new Set([...body.matchAll(/"([^"]+)"/g)].map((m) => m[1]));
  };
  const penalized = names(engine("AestheticEngine.cs"));
  const excluded = names(engine("NamingPrinciples.cs"));
  assert.ok(excluded.size > 0 && excluded.size < penalized.size, `${excluded.size} / ${penalized.size}`);
  for (const n of excluded) assert.ok(penalized.has(n), n);
  // 문장의 예외 — 부모 이름 기반·이중 이름은 이 목록으로 빼지 않는다(빼기 시작하면 괄호를 지운다)
  for (const file of ["ParentBasedNamingEngine.cs", "DualNameEngine.cs"])
    assert.doesNotMatch(engine(file), /NamingPrinciples\.IsTrendyName/, file);
});

// ─── content-6·7·8 — 데이터 리포트 ───────────────────────────

test("여자 TOP 50 — 세대 중립 문장의 숫자가 표에 오른 이름의 점수와 같다", () => {
  const md = insight("girl-names-top50");
  assert.doesNotMatch(md, /어느 세대가 들어도|안전한 소리/);
  const listed = [...md.matchAll(/^\| \d+ \| \[([^\]]+)\]\(/gm)].map((m) => m[1]);
  assert.equal(listed.length, 50);
  const { names } = json("src", "data", "name-seo.json");
  const low = listed.filter((n) => names[n].sc.n === 3 || names[n].sc.n === 6).length;
  assert.ok(md.includes(`표의 50개 가운데 ${low}개가 15점 만점에 3점이나 6점입니다.`), `지금 데이터로는 ${low}개`);
});

test("자원오행 리포트 — 이재승(2024) 초록은 '효용성이 없다'", () => {
  const md = insight("resource-element-radicals");
  assert.doesNotMatch(md, /효용이 낮/);
  assert.ok(md.includes("작명에서 효용성이 없다고 봤습니다(두 논문 모두 초록 기준)"));
});

test("받침 패턴 리포트 — 받침 둘인 여자 이름의 예는 받침이 둘이고 여아가 90% 이상", () => {
  const md = insight("batchim-pattern");
  assert.doesNotMatch(md, /발음 점수에 받침 흐름/, "발음 점수는 받침 수를 센다");
  const examples = /받침이 둘인 여자 이름\(([^)]+)\)/.exec(md)?.[1].split("·");
  assert.ok(examples?.length >= 3, "예로 든 이름을 찾지 못했다");
  const stats = json("..", "data", "name-gender-stats.json");
  const table = stats.names ?? stats;
  for (const n of examples) {
    assert.ok([...n].length === 2 && [...n].every(hasBatchim), `${n} 받침`);
    const { m, f } = table[n];
    assert.ok(f / (m + f) >= 0.9, `${n} 여아 ${((100 * f) / (m + f)).toFixed(1)}%`);
  }
});

// ─── content-9 · saju-2 ──────────────────────────────────────

test("/guide 03장 — 혼합형은 3글자 이름에서 고른다고 알리고, 링크는 그 파일의 AdBoundaryLink", () => {
  assert.match(GUIDE, /import \{ AdBoundaryLink as Link \} from "@\/components\/AdBoundaryLink";/);
  assert.match(GUIDE, /혼합형은\{" "\} <Link href="\/three-syllable" style=\{inlineLink\}>3글자 이름<\/Link>에서 고를 수 있어요\./);
  // 두 글자 혼합까지 되는 것처럼 지원 목록에 끼워 넣지 않는다
  assert.ok(GUIDE.includes("이름의 결은 이 가운데 한자형·순우리말형·부모 이름 기반·영어 이름 연동을 지원합니다."));
  assert.match(text("src", "app", "three-syllable", "page.tsx"), /<SelectItem value="mixed">/);
});

test("/analysis 메타 — 받지 않는 출생지를 넣으라고 하지 않는다", () => {
  const layout = text("src", "app", "analysis", "layout.tsx");
  assert.doesNotMatch(layout, /출생지/);
  assert.ok(layout.includes("이름과 출생일·시간을 입력하면 사주 4기둥"));
  assert.doesNotMatch(ANALYSIS, /label="출생지|birthplaceCode/, "출생지 칸이 생기면 메타 설명도 다시 고친다");
});

// ─── 유행·소망·출생지 (같은 날 사용자 결정 '추천대로') ───────

test("유행 이름 — '배제'가 아니라 감점이라고 말하고, 일부만 후보에서 뺀다", () => {
  const about = text("src", "app", "about", "page.tsx");
  const why = text("src", "components", "design", "WhyKyeol.tsx");
  for (const [name, src] of [["about", about], ["method", METHOD], ["home", why]]) assert.doesNotMatch(src, /배제/, name);
  assert.equal(about.match(/유행 이름 감점/g)?.length, 3, "설명·공유 설명·카드 제목");
  assert.ok(about.includes("이 사이트의 유행 이름 목록에 있으면 점수를 더 덜어 냅니다. 목록의 일부는 추천 후보에서도 뺍니다."));
  assert.ok(why.includes("유행 이름과 소망형 표현은 점수를 덜고"));
  // 감점 목록이 제외 목록보다 크다(그래서 '배제'가 아니다)
  const names = (file, open) => {
    const src = engine(file);
    const at = src.indexOf(open);
    assert.ok(at > 0, `${file} 목록을 찾지 못했다`);
    return new Set([...src.slice(at, src.indexOf("};", at)).replace(/\/\/.*$/gm, "").matchAll(/"([가-힣]+)"/g)].map((m) => m[1]));
  };
  const minus = names("AestheticEngine.cs", "HashSet<string> TrendyNames");
  const out = names("NamingPrinciples.cs", "HashSet<string> TrendyNames");
  assert.ok(out.size > 0 && minus.size > out.size, `${minus.size} ${out.size}`);
  assert.deepEqual([...out].filter((n) => !minus.has(n)), []);
});

test("소망형 — '한자'가 아니라 이름·음절이고, 적은 음절은 엔진이 실제로 감점한다", () => {
  for (const src of [METHOD, text("src", "app", "guide", "page.tsx")]) assert.doesNotMatch(src, /소망형 한자/);
  assert.ok(METHOD.includes("‘성공·부자·천재’처럼 금칙 목록에 둔 낱말은 추천 후보에서 빼고, ‘복·부·귀’처럼 소망을 드러내는 음절이 있으면 의미 점수를 덜어 냅니다"));
  assert.ok(METHOD.includes("(‘승리·영광’처럼 실제 이름으로도 쓰는 말은 추천에 나올 수 있습니다)"));
  const src = engine("AestheticEngine.cs");
  const at = src.indexOf("_excessiveWishWords = new()");
  const wish = src.slice(at, src.indexOf("};", at));
  for (const s of ["복", "부", "귀"]) assert.ok(wish.includes(`"${s}"`), s);
  const words = engine("Data", "ForbiddenWordData.cs");
  for (const w of ["성공", "부자", "천재"]) assert.ok(words.includes(`"${w}"`), w);
  for (const w of ["승리", "영광"]) assert.ok(!words.includes(`"${w}"`), w); // 막지 않는 말을 '추천하지 않는다'고 하지 않는다
});

test("/method — 세대 중립의 점수와 사주 보정은 엔진이 하는 대로", () => {
  assert.doesNotMatch(METHOD, /특정 연대 유행 이름 회피|출생지 보정 포함/);
  assert.ok(METHOD.includes("흔한 이름 목록에 있으면 3~6점, 없어도 끝 글자가 윗세대나 요즘 이름에 많으면 7~10점"));
  const src = engine("AestheticEngine.cs");
  const raw = (tier) => Math.trunc(Number(new RegExp(`NeutralityTier\\.${tier}, (\\d+)\\)`).exec(src)?.[1]) * 0.15);
  assert.deepEqual(["VeryCommon", "Common", "OldEnding", "ModernEnding"].map(raw), [3, 6, 7, 10]);
  // 세대: 동떨어진 시기 −2·−5, 어느 세대에나 +3 — 그 무렵에 유행한 이름은 덜지 않는다
  assert.ok(METHOD.includes("태어난 때와 동떨어진 시기에 유행한 이름은 2~5점 덜고, 어느 세대에나 쓰인 이름은 3점 더함"));
  const step = (level) => /NeutralityScore ([+-]) (\d+)\)/.exec(src.slice(src.indexOf(`case "${level}":`)))?.slice(1, 3).join("");
  assert.deepEqual(["mild_mismatch", "strong_mismatch", "timeless"].map(step), ["-2", "-5", "+3"]);
  assert.ok(METHOD.includes("출생 시각을 넣으면 서울 기준으로 진태양시를 보정합니다(출생지는 ‘부족한 오행 찾기’에서만 고를 수 있습니다)"));
  // 출생지를 고르는 화면은 /ohaeng 하나뿐이다 — 다른 화면이 고르게 되면 이 문장도 고칠 것
  const screens = ["app", "components"].flatMap((dir) =>
    readdirSync(new URL(`../src/${dir}`, import.meta.url), { recursive: true })
      .map((f) => `${dir}/${String(f).replaceAll("\\", "/")}`)
      .filter((f) => f.endsWith(".tsx"))
  );
  const withBirthplace = screens.filter((f) => /birthplaceCode/.test(text("src", ...f.split("/"))));
  assert.deepEqual(withBirthplace, ["app/ohaeng/OhaengClient.tsx"]);
});

// ─── 바뀐 날 ─────────────────────────────────────────────────

test("고친 쪽의 날짜 — 리포트 updated 와 sitemap lastModified", () => {
  for (const slug of ["girl-names-top50", "resource-element-radicals", "batchim-pattern"]) {
    const updated = /^updated: "(\d{4}-\d{2}-\d{2})"$/m.exec(insight(slug))?.[1];
    assert.ok(updated >= "2026-12-28", `${slug} ${updated}`);
  }
  const sitemap = lf(read("src", "app", "sitemap.ts"));
  assert.match(sitemap, /url: `\$\{SITE_URL\}\/guide\/\$\{a\.slug\}`,\n\s*lastModified: new Date\(a\.updated\),/, "리포트 lastmod 는 updated 를 따른다");
  for (const path of ["method", "guide", "search", "analysis", "required-char", "about", "company"]) {
    const own = new RegExp(`\\{ path: "${path}",[^\\n]*lastModified: "(\\d{4}-\\d{2}-\\d{2})" \\}`).exec(sitemap)?.[1];
    assert.ok(own >= "2026-12-28", `${path} ${own}`);
  }
});
