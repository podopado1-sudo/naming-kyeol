// /dual-name 영어 이름 0건 안내의 까닭 (2026-12-02 사용자 결정 — Daniel·Ethan 처럼 한글 표기 음절에 쓸 한자가 없으면 그 음절을 밝힌다) — `npm test`
//
//   응답 두 꼴     서버는 includeEmptyReason: true 요청에만 {candidates, emptyReason} 을 준다. 옛 서버(배포 순서가 바뀐 경우)는 그 칸을 무시하고
//                  배열을 주므로 api.ts dualName 이 두 꼴을 모두 읽는다 — 배열이면 까닭 없이 예전 문장
//   까닭 문장      lib/dual-name-empty.ts — 아는 까닭(not-in-map · no-hanja · too-short · forbidden-word)만 문장으로, 모르는 까닭은 예전 문장
//   서버와 같은 말  까닭 코드·JSON 키는 서버 C# 소스에서 읽어 대조하고, 지금 지도의 0개 영어 이름마다 서버가 줄 까닭을 데이터로 다시 세어
//                  모두 구체 문장이 나오는지 본다(백엔드 DualNameEmptyReason1202Tests 가 엔진으로 같은 판정을 고정한다)
import "./resolve-ts.mjs";
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const readUrl = (rel) => readFileSync(fileURLToPath(new URL(rel, import.meta.url)), "utf8");
const stripComments = (s) => s.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

const {
  normalizeDualNameResponse,
  parseDualEmptyReason,
  dualEmptyEnglishCause,
  specificDualEmptyCause,
  genericDualEmptyCause,
  DUAL_BAD_RESPONSE_MESSAGE,
} = await import("../src/lib/dual-name-empty.ts");

const noHanja = (korean, syllables) => ({ korean, reason: "no-hanja", syllables, words: [] });
const tooShort = (korean) => ({ korean, reason: "too-short", syllables: [], words: [] });
const reasonOf = (...transliterations) => ({ code: "no-usable-transliteration", transliterations });

// ------------------------------------------------------------
// 응답 두 꼴
// ------------------------------------------------------------

test("배열(옛 서버·칸을 모르는 서버)은 까닭 없음, 객체는 candidates·emptyReason, 둘 다 아니면 오류", () => {
  const cand = { koreanName: "노아", englishEquivalent: "Noah", hanjaCharacters: ["魯", "雅"], hanjaMeaning: "노나라 노 + 맑을 아" };
  assert.deepEqual(normalizeDualNameResponse([cand]), { candidates: [cand], emptyReason: null });
  assert.deepEqual(normalizeDualNameResponse([]), { candidates: [], emptyReason: null });
  assert.deepEqual(normalizeDualNameResponse({ candidates: [cand], emptyReason: null }), { candidates: [cand], emptyReason: null });
  const daniel = reasonOf(noHanja("다니엘", ["엘"]));
  assert.deepEqual(normalizeDualNameResponse({ candidates: [], emptyReason: daniel }), { candidates: [], emptyReason: daniel });
  // 까닭 칸이 없거나 꼴이 어긋나면 까닭 없음(예전 문장) — 결과는 그대로
  assert.deepEqual(normalizeDualNameResponse({ candidates: [] }), { candidates: [], emptyReason: null });
  assert.equal(normalizeDualNameResponse({ candidates: [], emptyReason: { code: 3 } }).emptyReason, null);
  assert.equal(parseDualEmptyReason({ code: "no-usable-transliteration", transliterations: [{ korean: "다니엘" }] }), null, "reason 없는 표기");
  assert.equal(parseDualEmptyReason({ code: "no-usable-transliteration", transliterations: [{ korean: "다니엘", reason: "no-hanja", syllables: [1] }] }), null);
  assert.deepEqual(parseDualEmptyReason({ code: "not-in-map" }), { code: "not-in-map", transliterations: [] }, "빈 목록은 생략해도 된다");
  // 둘 다 아닌 꼴은 '찾지 못했어요'(사실 아닌 안내)가 아니라 오류 상자
  for (const bad of [null, "x", 1, { error: "x" }, { candidates: "x" }]) {
    assert.throws(() => normalizeDualNameResponse(bad), { message: DUAL_BAD_RESPONSE_MESSAGE });
  }
});

// ------------------------------------------------------------
// 까닭 문장
// ------------------------------------------------------------

test("한글 표기 음절에 쓸 한자가 없으면 그 음절을 밝힌다 — Daniel 엘 · Ethan 든 · Michael 클·카·엘", () => {
  assert.equal(
    dualEmptyEnglishCause("Daniel", reasonOf(noHanja("다니엘", ["엘"]))),
    "입력한 영어 이름(Daniel)의 한글 표기는 ‘다니엘’인데, ‘엘’ 음절에는 이름에 쓸 만한 인명용 한자가 없어 한자 이중 이름을 만들지 못했어요."
  );
  assert.equal(
    dualEmptyEnglishCause("Ethan", reasonOf(noHanja("이든", ["든"]))),
    "입력한 영어 이름(Ethan)의 한글 표기는 ‘이든’인데, ‘든’ 음절에는 이름에 쓸 만한 인명용 한자가 없어 한자 이중 이름을 만들지 못했어요."
  );
  // 표기가 둘이면 음절은 나온 순서로 한 번씩(카·엘 — 미카엘, 클 — 마이클)
  assert.equal(
    dualEmptyEnglishCause("Michael", reasonOf(noHanja("마이클", ["클"]), noHanja("미카엘", ["카", "엘"]))),
    "입력한 영어 이름(Michael)의 한글 표기는 ‘마이클’·‘미카엘’인데, ‘클’·‘카’·‘엘’ 음절에는 이름에 쓸 만한 인명용 한자가 없어 한자 이중 이름을 만들지 못했어요."
  );
  assert.equal(
    dualEmptyEnglishCause("Lucas", reasonOf(noHanja("루카스", ["카", "스"]), noHanja("루카", ["카"]))),
    "입력한 영어 이름(Lucas)의 한글 표기는 ‘루카스’·‘루카’인데, ‘카’·‘스’ 음절에는 이름에 쓸 만한 인명용 한자가 없어 한자 이중 이름을 만들지 못했어요."
  );
});

test("한 음절 표기·지도에 없는 이름·금칙어 — 서버가 실제로 거른 까닭대로", () => {
  assert.equal(
    dualEmptyEnglishCause("Paul", reasonOf(noHanja("바울", ["바"]), tooShort("폴"))),
    "입력한 영어 이름(Paul)의 한글 표기는 ‘바울’·‘폴’인데, ‘바’ 음절에는 이름에 쓸 만한 인명용 한자가 없고, ‘폴’은 한 음절이라 후보로 쓰지 않아 한자 이중 이름을 만들지 못했어요."
  );
  assert.equal(
    dualEmptyEnglishCause("Sam", reasonOf(tooShort("샘"))),
    "입력한 영어 이름(Sam)의 한글 표기는 ‘샘’인데, 한 음절이라 후보로 쓰지 않아 한자 이중 이름을 만들지 못했어요."
  );
  assert.equal(
    dualEmptyEnglishCause("Ella", { code: "not-in-map", transliterations: [] }),
    "입력한 영어 이름(Ella)은 아직 한글 표기를 준비하지 않은 이름이라 한자 이중 이름을 찾지 못했어요."
  );
  assert.equal(
    dualEmptyEnglishCause("Byeong", reasonOf({ korean: "병철", reason: "forbidden-word", syllables: [], words: ["병"] })),
    "입력한 영어 이름(Byeong)의 한글 표기는 ‘병철’인데, ‘병철’에는 이름에 피하는 말(‘병’)이 들어 있어 한자 이중 이름을 만들지 못했어요."
  );
});

test("까닭이 없거나(옛 서버) 모르는 까닭이면 예전 문장 그대로 — 지어낸 까닭을 말하지 않는다", () => {
  const generic = genericDualEmptyCause("Daniel");
  assert.equal(
    generic,
    "입력한 영어 이름(Daniel)으로는 한자 이중 이름을 찾지 못했어요. 한글로 옮긴 소리 가운데 이름에 쓸 만한 인명용 한자가 없는 음절이 있거나, 아직 준비되지 않은 영어 이름이에요."
  );
  assert.equal(dualEmptyEnglishCause("Daniel", null), generic);
  assert.equal(dualEmptyEnglishCause("Daniel", { code: "future-code", transliterations: [] }), generic);
  assert.equal(dualEmptyEnglishCause("Daniel", reasonOf()), generic, "표기 없는 no-usable-transliteration");
  assert.equal(dualEmptyEnglishCause("Daniel", reasonOf(noHanja("다니엘", ["엘"]), { korean: "Da", reason: "not-hangul", syllables: [], words: [] })), generic, "모르는 까닭이 섞임");
  assert.equal(dualEmptyEnglishCause("Daniel", reasonOf(noHanja("다니엘", []))), generic, "음절 없는 no-hanja");
  assert.equal(specificDualEmptyCause("Daniel", null), null);
});

// ------------------------------------------------------------
// 서버와 같은 말 — 코드·JSON 키, 지금 지도의 0개 영어 이름 전부
// ------------------------------------------------------------

const ENGINE = readUrl("../../Application/Engines/DualNameEngine.cs");
const DTO = readUrl("../../Application/DTOs/DualNameResponseDto.cs");
const REQUEST_DTO = readUrl("../../Application/DTOs/DualNameRequestDto.cs");
const LIB = stripComments(readUrl("../src/lib/dual-name-empty.ts"));

test("까닭 코드·JSON 키가 서버 소스와 같다", () => {
  const constOf = (name) => {
    const m = new RegExp(`const string ${name} = "([^"]+)";`).exec(ENGINE);
    assert.ok(m, `DualNameEngine.cs 의 ${name}`);
    return m[1];
  };
  assert.equal(constOf("NotInMap"), "not-in-map");
  assert.equal(constOf("NoUsableTransliteration"), "no-usable-transliteration");
  for (const [name, code] of [["NoHanja", "no-hanja"], ["TooShort", "too-short"], ["ForbiddenWord", "forbidden-word"]]) {
    assert.equal(constOf(name), code);
    assert.ok(LIB.includes(`"${code}"`), `화면이 ${code} 를 문장으로 옮긴다`);
  }
  // ASP.NET 기본 camelCase — candidates·emptyReason·code·transliterations·korean·reason·syllables·words
  for (const prop of ["Candidates", "EmptyReason", "Code", "Transliterations", "Korean", "Reason", "Syllables", "Words"]) {
    assert.match(DTO, new RegExp(`public [^\\n]+ ${prop} \\{ get; set; \\}`), `DualNameResponseDto.cs 의 ${prop}`);
  }
  assert.match(REQUEST_DTO, /public bool IncludeEmptyReason \{ get; set; \}/, "요청 칸 includeEmptyReason(기본 false — 옛 꼴)");
});

const MAP = JSON.parse(readUrl("../../data/english_korean_names.json"));
const PICK_INDEX = JSON.parse(readUrl("../public/data/hanja-pick/v1/index.json"));
const ENGINE_FORBIDDEN = (() => {
  const m = /ForbiddenWords\s*=\s*new\(\)\s*\{([\s\S]*?)\};/.exec(ENGINE);
  assert.ok(m, "DualNameEngine.ForbiddenWords");
  return [...m[1].matchAll(/"([^"]+)"/g)].map((x) => x[1]);
})();

/** 서버 TransliterationRejectReason 을 데이터로 — 음절 판정은 hanja-pick 색인(usable > 0 · autoEmpty 아님, 목록에 없으면 독음 아님) */
function rejectionOf(korean) {
  if (korean.length < 2) return tooShort(korean);
  const words = ENGINE_FORBIDDEN.filter((f) => korean.includes(f));
  if (words.length) return { korean, reason: "forbidden-word", syllables: [], words };
  if (![...korean].every((c) => c >= "가" && c <= "힣")) return { korean, reason: "not-hangul", syllables: [], words: [] };
  const missing = [...new Set([...korean].filter((s) => {
    const e = PICK_INDEX.syllables[s];
    return !(e && e.usable > 0 && !e.autoEmpty);
  }))];
  return missing.length ? noHanja(korean, missing) : null;
}

test("지금 지도에서 0개인 영어 이름마다 구체 문장이 나온다 — 쓸 한자가 없는 음절을 모두 밝힌다", () => {
  const english = [...new Set(MAP.map((m) => m.english))];
  let empty = 0;
  for (const name of english) {
    const translits = [...new Set(MAP.filter((m) => m.english.toLowerCase() === name.toLowerCase()).flatMap((m) => m.korean))];
    const rejections = translits.map(rejectionOf);
    if (rejections.some((r) => r === null)) continue; // 후보가 있다 — 까닭 없음
    empty++;
    const sentence = specificDualEmptyCause(name, reasonOf(...rejections));
    assert.ok(sentence, `${name}: 구체 문장이 없다(${JSON.stringify(rejections)})`);
    for (const r of rejections) {
      assert.ok(sentence.includes(`‘${r.korean}’`), `${name}: 표기 ${r.korean}`);
      for (const s of r.syllables) assert.ok(sentence.includes(`‘${s}’`), `${name}: 음절 ${s}`);
    }
  }
  // 2026-12-02 — 지도 110개 중 67개(Daniel·Ethan 포함). 백엔드 DualNameEmptyReason1202Tests 가 엔진으로 같은 수를 센다
  assert.ok(empty >= 60, `0개 영어 이름 ${empty}`);
  assert.ok(specificDualEmptyCause("Daniel", reasonOf(rejectionOf("다니엘"))).includes("‘엘’ 음절"));
  assert.ok(specificDualEmptyCause("Ethan", reasonOf(rejectionOf("이든"))).includes("‘든’ 음절"));
});

// ------------------------------------------------------------
// 화면·API 연결
// ------------------------------------------------------------

test("api.ts dualName 은 includeEmptyReason 을 싣고 두 꼴을 읽으며, 화면은 서버 까닭으로 첫 문장을 고른다", () => {
  const API = stripComments(readUrl("../src/lib/api.ts"));
  const PAGE = stripComments(readUrl("../src/app/dual-name/page.tsx"));
  assert.match(API, /export async function dualName\(req: DualNameRequest\): Promise<DualNameResult> \{/);
  assert.match(API, /includeEmptyReason: true,/);
  assert.match(API, /return normalizeDualNameResponse\(raw\);/);
  assert.match(PAGE, /setCandidates\(data\.candidates\);\s*setEmptyReason\(data\.emptyReason\);/);
  // 새로 보낼 때 앞 결과의 까닭을 지운다(다른 영어 이름의 까닭이 남지 않게)
  assert.match(PAGE, /setCandidates\(null\);\s*setEmptyReason\(null\);/);
  assert.match(PAGE, /`\$\{dualEmptyEnglishCause\(shownEnglish, emptyReason\)\} 다른 영어 이름을 넣거나 칸을 비워 두면 \$\{blankEnglishSuggestion\(shownGender\)\}\.`/);
  // 예전 문장은 lib 한 곳에만(화면에 따로 박아 두지 않는다)
  assert.doesNotMatch(PAGE, /아직 준비되지 않은 영어 이름이에요/);
});
