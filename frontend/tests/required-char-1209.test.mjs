// 필수 글자(/required-char·/search 필수 글자 탭) 12/09 결정 묶음 고정 — `npm test`
//
// - 결정 3 안 S: 카드의 짝 한자·필수 글자 첫 칩은 서버가 같은 이름·출생일·시각·성별의 /evaluate 배정과 같게 고른다
//   (백엔드 Tests/RequiredCharEvaluateParity1209Tests.cs). 글자 모드는 '상세 보기'에 한자를 싣지 않아도 같은 한자로 열리고,
//   항렬자로 고른 한자는 '상세 보기'·저장이 그 자리에 싣는다(民 첫 글자 → '民', 끝 글자 → '*民').
import "./resolve-ts.mjs";
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const { normalizeSpecialtyTags, requiredCharEvaluateHanja } = await import("../src/lib/specialty-candidates.ts");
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
