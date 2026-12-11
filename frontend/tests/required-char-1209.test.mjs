// 필수 글자(/required-char·/search 필수 글자 탭) 12/09 결정 묶음 고정 — `npm test`
//
// - 결정 3 안 S: 카드의 짝 한자·필수 글자 첫 칩은 서버가 같은 이름·출생일·시각·성별의 /evaluate 배정과 같게 고른다
//   (백엔드 Tests/RequiredCharEvaluateParity1209Tests.cs). 글자 모드는 '상세 보기'에 한자를 싣지 않아도 같은 한자로 열리고,
//   항렬자로 고른 한자는 '상세 보기'·저장이 그 자리에 싣는다(民 첫 글자 → '民', 끝 글자 → '*民').
// - 결정 8-1: '늘'·'별' 음절은 한자 칩 없이 한글로 둔다(필수 음절이든 짝 음절이든). 화면은 안내 문장·뜻 줄 '별(한글)'·평가 링크 '-'.
//   서버 표와의 대조는 백엔드 Tests/RequiredCharHangulOnly1209Tests.cs 가 한다.
import "./resolve-ts.mjs";
import { test, after } from "node:test";
import assert from "node:assert/strict";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const { HANGUL_ONLY_SYLLABLES, normalizeSpecialtyTags, requiredCharEvaluateHanja, requiredSyllableNote } = await import("../src/lib/specialty-candidates.ts");
const { apiHanjaFields } = await import("../src/lib/hanja-pick.ts");
const read = (rel) => readFileSync(fileURLToPath(new URL(`../src/${rel}`, import.meta.url)), "utf8").replace(/\r\n/g, "\n");

test("항렬자의 평가 링크 한자 — 고른 글자를 그 자리에, 짝 칸은 자동", () => {
  assert.equal(requiredCharEvaluateHanja("민서", "first", "民"), "民", "끝의 '*'는 주소 꼴에서 생략");
  assert.equal(requiredCharEvaluateHanja("서민", "last", "民"), "*民");
  assert.equal(requiredCharEvaluateHanja("열민", "first", "烈"), "烈", "첫 자리 두음 꼴(烈 → 열)도 같은 글자");
  // 글자 모드 — 한자를 싣지 않는다(자동 배정이 카드와 같다)
  for (const fixed of [null, undefined, ""]) {
    assert.equal(requiredCharEvaluateHanja("민서", "first", fixed), undefined);
    assert.equal(requiredCharEvaluateHanja("서민", "last", fixed), undefined);
  }
  // 자리를 모르거나 두 음절 한글 이름이 아니면 싣지 않는다
  assert.equal(requiredCharEvaluateHanja("민서", "any", "民"), undefined);
  assert.equal(requiredCharEvaluateHanja("민서", "첫글자", "民"), undefined);
  assert.equal(requiredCharEvaluateHanja("민", "first", "民"), undefined);
  assert.equal(requiredCharEvaluateHanja("民서", "first", "民"), undefined);
});

test("평가 링크 한자는 /evaluate 요청에서 전체 길이로 펴진다 — 고른 글자 + 짝 칸 자동", () => {
  const req = (name, hanja) => apiHanjaFields({ name, lastName: "김", hanja }).nameHanja;
  assert.equal(req("민서", requiredCharEvaluateHanja("민서", "first", "民")), "民*");
  assert.equal(req("서민", requiredCharEvaluateHanja("서민", "last", "民")), "*民");
});

test("/search 필수 글자 탭 — 서버 태그 [항렬:X, 자리, …칩]에서 평가 링크 한자를 채우고 칩은 그대로", () => {
  const tab = (name, tags) => ({ name, fullName: `김${name}`, meaning: "", tags, phonologyNotes: [] });
  const first = tab("민서", ["항렬:民", "first", "民(백성 민)", "書(글 서)"]);
  const out = normalizeSpecialtyTags("required-char", first);
  assert.equal(out.evaluateHanja, "民");
  assert.deepEqual(out.tags, first.tags);
  assert.equal(normalizeSpecialtyTags("required-char", tab("서민", ["항렬:民", "last", "書(글 서)", "民(백성 민)"])).evaluateHanja, "*民");
  // 글자 모드·이미 채운 후보(/required-char 화면이 한글 자리 태그로 만든 것)는 같은 객체
  const letter = tab("준서", ["필수:준", "first", "俊(준걸 준)", "峻(높을 준)", "書(글 서)"]);
  assert.equal(normalizeSpecialtyTags("required-char", letter), letter);
  const page = { ...tab("민서", ["항렬:民", "첫글자", "民(백성 민)", "書(글 서)"]), evaluateHanja: "民" };
  assert.equal(normalizeSpecialtyTags("required-char", page), page);
});

test("한글로 두는 음절(늘·별)의 평가 링크 — 그 자리만 '-'(한자 없이)", () => {
  assert.deepEqual([...HANGUL_ONLY_SYLLABLES].sort(), ["늘", "별"]);
  assert.equal(requiredCharEvaluateHanja("별하", "first", null), "-");
  assert.equal(requiredCharEvaluateHanja("하별", "last", null), "*-");
  // 짝 음절이 별·늘인 이름도 같다(필수 '하' 첫 글자 → 하별, 필수 '하' 끝 글자 → 별하)
  assert.equal(requiredCharEvaluateHanja("하별", "first", null), "*-");
  assert.equal(requiredCharEvaluateHanja("별하", "last", null), "-");
  assert.equal(requiredCharEvaluateHanja("하늘", "last", null), "*-");
  assert.equal(requiredCharEvaluateHanja("늘별", "first", null), "--");
  // 항렬자와 함께 — 고른 한자는 그 글자(별 자리에 고른 潎 도), 짝 별은 한글
  assert.equal(requiredCharEvaluateHanja("민별", "first", "民"), "民-");
  assert.equal(requiredCharEvaluateHanja("별하", "first", "潎"), "潎");
  // 솔·새·름은 그대로 자동
  for (const name of ["솔하", "새솔", "아름"]) assert.equal(requiredCharEvaluateHanja(name, "first", null), undefined, name);
  // /evaluate 요청 꼴(전체 길이)
  assert.equal(apiHanjaFields({ name: "하별", lastName: "김", hanja: "*-" }).nameHanja, "*-");
  assert.equal(apiHanjaFields({ name: "별하", lastName: "김", hanja: "-" }).nameHanja, "-*");
  // /search 탭 — 서버 태그 [필수:별, 자리, 짝 칩]
  const c = { name: "별하", fullName: "김별하", meaning: "별(한글) + 여름 하", tags: ["필수:별", "first", "夏(여름 하)"], phonologyNotes: [] };
  assert.equal(normalizeSpecialtyTags("required-char", c).evaluateHanja, "-");
});

test("한글로 두는 음절 안내 문장 — 입력 칸 아래·결과 위", () => {
  assert.equal(requiredSyllableNote("별"), "‘별’은 순우리말로 쓰는 음절로 보고 한자를 붙이지 않아요. 한자 후보는 짝 글자에만 붙어요.");
  assert.equal(requiredSyllableNote("늘"), "‘늘’은 순우리말로 쓰는 음절로 보고 한자를 붙이지 않아요. 한자 후보는 짝 글자에만 붙어요.");
  for (const s of ["솔", "새", "름", "하"]) assert.equal(requiredSyllableNote(s), null, s);
});

// SmartResult.tsx 는 JSX 라 node 가 바로 읽지 못한다 — 뜻 줄 함수 셋만 잘라 임시 모듈로 읽는다(fix1127-smart.test.mjs 와 같은 방식)
const SR = read("components/design/SmartResult.tsx");
function topLevelFunction(name) {
  const m = new RegExp(`^(?:export )?function ${name}\\([\\s\\S]*?^\\}$`, "m").exec(SR);
  assert.ok(m, `SmartResult.tsx 에서 function ${name} 을 찾지 못했다`);
  return m[0];
}
const dir = mkdtempSync(path.join(tmpdir(), "required-char-1209-"));
after(() => rmSync(dir, { recursive: true, force: true }));
const modulePath = path.join(dir, "required-char-meaning.ts");
writeFileSync(
  modulePath,
  [
    `import { isHangulOnlySyllable } from ${JSON.stringify(new URL("../src/lib/specialty-candidates.ts", import.meta.url).href)};`,
    ...["parseHanjaOption", "glossForSyllable", "requiredCharMeaning"].map(topLevelFunction),
  ].join("\n\n")
);
const { requiredCharMeaning } = await import(pathToFileURL(modulePath).href);

test("뜻 줄 — 한글로 두는 음절은 '별(한글)', 짝이 별이면 남은 칩을 짝 칩으로 읽지 않는다", () => {
  // 필수 음절이 별·늘 — 서버는 짝 칩 하나만(봄·빛과 같은 길)
  assert.equal(requiredCharMeaning("별하", "first", ["夏(여름 하)"], "엔진 뜻"), "별(한글) + 여름 하");
  assert.equal(requiredCharMeaning("하늘", "last", ["夏(여름 하)"], "엔진 뜻"), "여름 하 + 늘(한글)");
  // 짝 음절이 별 — 서버 칩은 모두 필수 글자 것이다. 서버 뜻('{음절}(한글)'이 든 이름 순서 문자열)을 그대로
  assert.equal(requiredCharMeaning("새별", "first", ["璽(옥새 새)"], "옥새 새 + 별(한글)"), "옥새 새 + 별(한글)");
  assert.equal(requiredCharMeaning("서별", "first", ["瑞(상서 서)", "書(글 서)"], "상서 서 + 별(한글)"), "상서 서 + 별(한글)");
  assert.equal(requiredCharMeaning("별하", "last", ["夏(여름 하)", "河(물 하)"], "별(한글) + 여름 하"), "별(한글) + 여름 하");
  assert.equal(requiredCharMeaning("늘별", "first", [], "늘(한글) + 별(한글)"), "늘(한글) + 별(한글)");
  // 보통 이름은 그대로 칩에서
  assert.equal(requiredCharMeaning("서하", "first", ["瑞(상서 서)", "書(글 서)", "夏(여름 하)"], "엔진 뜻"), "상서 서 + 여름 하");
});

test("두 화면이 평가 링크 한자를 '상세 보기'·저장에 싣는다", () => {
  const page = read("app/required-char/page.tsx");
  assert.match(page, /evaluateHanja: requiredCharEvaluateHanja\(c\.name, c\.position, c\.fixedHanja\),/);
  assert.match(page, /onCandidateDetail=\{\(fn, hanja\) => navDetail\(q\.lastName, fn, \{ \.\.\.ctx, hanja \}\)\}/);
  const sr = read("components/design/SmartResult.tsx");
  // /search 탭: 자리 태그를 한글로 바꾸기 전에 채운다(채운 뒤 바꾼 후보를 만든다)
  assert.match(sr, /function normalizeRequiredCharCandidate\(raw: SmartNameCandidate\): SmartNameCandidate \{\n {2}const c = normalizeSpecialtyTags\("required-char", raw\);/);
  // Top Pick 저장 한자 — 같은 함수
  assert.match(sr, /\? normalizeSpecialtyTags\(data\.topPick\?\.categoryType \?\? "", rawTop\)\.evaluateHanja/);
});
