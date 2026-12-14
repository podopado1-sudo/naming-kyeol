// /dual-name 입력 폼·결과 화면 고침 고정 (2026-11-27 버그 목록 G-dual) — `npm test`
//
//   dual-tone-ignored            톤 칸 라벨 '톤 (이름 평가 점수에만 쓰여요)', 결과 칩 '평가 톤 …'(엔진이 톤을 읽지 않는다 — 평가 링크에만)
//   dual-english-label-fallback  영어 이름을 비운 결과에 첫 후보의 영어 이름(Philip)을 '선호 영어 이름'으로 쓰지 않는다.
//                                머리 문장·0건 안내가 기본 목록(겹치는 영어 이름·성별 무관이면 남녀 섞임)과 맞는다(검토 반영)
//   dual-dead-controls           '○○으로 결정하기 ✓'·카드 선택·'다른 연결 방식'·'↻ 연결 방식 바꾸기'·'↻ 새로 생성'을 지우고
//                                '← 조건 수정'은 onRegenerate 단추 하나, footer 는 /about·/contact
//   dual-placeholder-no-results  영어 이름 예시(placeholder)는 실제로 후보가 나오는 이름 — 서버 데이터로 확인.
//                                /dual-name 칸뿐 아니라 /search·홈 Hero 의 영어 이름 칸, 입력 오류 문장의 '(예: …)'도(2026-12-01 — Daniel·Ethan 이 0건이 됐다)
//   labels-dual                  라벨 htmlFor ↔ 칸 id (select 포함)
//   dual-mobile-overflow         폼 격자·매핑 배너가 휴대폰 폭에서 한 열
//
// 화면 파일(.tsx)은 node 가 읽지 못해 소스 문자열로 본다(주석은 빼고 — 지운 이유를 적은 주석에 옛 문구가 남아 있다).
// placeholder 검사는 백엔드 DualNameEngine 의 후보 조건을 데이터로 다시 센다(아래 hasDualCandidate — 그 근거는 함수 주석).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const readUrl = (rel) => readFileSync(fileURLToPath(new URL(rel, import.meta.url)), "utf8");
const PAGE = readUrl("../src/app/dual-name/page.tsx");
const RESULT = readUrl("../src/components/design/DualResult.tsx");
const CARD = readUrl("../src/components/design/DualCard.tsx");

// no-mock-scores.test.mjs 와 같은 주석 걷기 — JSX 주석 {/* … */} 은 {} 로 남는다
const stripComments = (s) => s.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");
const PAGE_CODE = stripComments(PAGE);
const RESULT_CODE = stripComments(RESULT);
const CARD_CODE = stripComments(CARD);

// ------------------------------------------------------------
// dual-placeholder-no-results — 예시 이름마다 후보가 있다
// ------------------------------------------------------------

const MAP = JSON.parse(readUrl("../../data/english_korean_names.json"));
const PICK_INDEX = JSON.parse(readUrl("../public/data/hanja-pick/v1/index.json"));
const ENGINE = readUrl("../../Application/Engines/DualNameEngine.cs");
const FORBIDDEN_DATA = stripComments(readUrl("../../Application/Engines/Data/ForbiddenWordData.cs"));
const BOUNDARY_DATA = stripComments(readUrl("../../Application/Engines/Data/SurnameBoundaryData.cs"));
const GENDER_NAMES = JSON.parse(readUrl("../../data/name-gender-stats.json")).names;

/** DualNameEngine.ForbiddenWords — 엔진 파일에서 그대로 읽는다(목록을 테스트에 베끼지 않게) */
const ENGINE_FORBIDDEN = (() => {
  const m = /ForbiddenWords\s*=\s*new\(\)\s*\{([\s\S]*?)\};/.exec(ENGINE);
  assert.ok(m, "DualNameEngine.ForbiddenWords 를 찾지 못했다 — 엔진 파일이 바뀌었으면 이 테스트를 다시 볼 것");
  return [...m[1].matchAll(/"([^"]+)"/g)].map((x) => x[1]);
})();

/** C# 소스의 `이름 = new…{ … };` 안 문자열 목록(주석은 위에서 걷었다) */
function csStrings(src, declRe, what) {
  const m = declRe.exec(src);
  assert.ok(m, `${what} 를 찾지 못했다 — 서버 파일이 바뀌었으면 이 테스트를 다시 볼 것`);
  return [...m[1].matchAll(/"([^"]+)"/g)].map((x) => x[1]);
}
const setDecl = (name) => new RegExp(`${name}\\s*=\\s*new\\(StringComparer\\.Ordinal\\)\\s*\\{([\\s\\S]*?)\\};`);

// 이중 이름 기본 목록 관문(DualNameEngine.DefaultListRejectReason, 2026-12-01)이 읽는 서버 자료 — 목록을 테스트에 베끼지 않는다
/** 공용 금칙어 ForbiddenWordData.ForbiddenWords(두 글자 이상만 — 이름 안·성 경계) */
const SHARED_FORBIDDEN = csStrings(FORBIDDEN_DATA, setDecl("ForbiddenWords"), "ForbiddenWordData.ForbiddenWords");
/** 생성 전용 낱말 표 둘 + 부정 동음 표 */
const WORD_TABLE = new Set([
  ...csStrings(FORBIDDEN_DATA, setDecl("GeneratedEverydayNouns"), "GeneratedEverydayNouns"),
  ...csStrings(FORBIDDEN_DATA, setDecl("GeneratedNegativeOrKinshipWords"), "GeneratedNegativeOrKinshipWords"),
  ...csStrings(FORBIDDEN_DATA, setDecl("NegativeHomophoneNames"), "NegativeHomophoneNames"),
]);
/** 낱말 표에 있어도 거르지 않는 음역(조지) */
const TRANSLIT_EXCEPTIONS = new Set(csStrings(ENGINE, setDecl("TransliterationExceptions"), "DualNameEngine.TransliterationExceptions"));
/**
 * 막는 성 경계 (성, 이름 앞부분) — SurnameBoundaryData.SurnameBoundaryWords.
 * 소리 기준 항목(넷째 인자 BySound: true — 함 + 아 [하마], 2026-12-08 결정 9-3)도 서버와 같은 앞부분 맞추기로 막는다 — 넷째 인자를 받는 꼴로 읽고,
 * 읽은 수가 표의 `new(` 수와 같은지 본다(꼴이 바뀌어 항목이 말없이 빠지면 시뮬레이션이 서버와 갈린다)
 */
const BOUNDARY_WORDS = (() => {
  const m = /SurnameBoundaryWords\s*=\s*new BoundaryWord\[\]\s*\{([\s\S]*?)\};/.exec(BOUNDARY_DATA);
  assert.ok(m, "SurnameBoundaryData.SurnameBoundaryWords 를 찾지 못했다");
  const entries = [...m[1].matchAll(/new\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)"(?:,\s*(?:BySound:\s*)?(true|false))?\)/g)].map((x) => ({
    surname: x[1],
    prefix: x[2],
    reading: x[3],
    bySound: x[4] === "true",
  }));
  assert.equal(entries.length, (m[1].match(/\bnew\(/g) ?? []).length, "SurnameBoundaryWords 항목을 모두 읽지 못했다 — 항목 꼴이 바뀌었으면 이 정규식을 고칠 것");
  return entries;
})();
/** 성명 전체 낱말(값 = 그 성별 요청에서만, null 이면 늘) — SurnameBoundaryData.FullNameWords */
const FULL_NAME_WORDS = (() => {
  const m = /FullNameWords\s*=\s*new Dictionary<string, string\?>\(StringComparer\.Ordinal\)\s*\{([\s\S]*?)\};/.exec(BOUNDARY_DATA);
  assert.ok(m, "SurnameBoundaryData.FullNameWords 를 찾지 못했다");
  return new Map([...m[1].matchAll(/\["([^"]+)"\]\s*=\s*(?:null|"([^"]+)")/g)].map((x) => [x[1], x[2] ?? null]));
})();
/** 악명 인물과 같은 성명 — SurnameBoundaryData.FullNameBlock */
const FULL_NAME_BLOCK = new Set(
  csStrings(BOUNDARY_DATA, /FullNameBlock\s*=\s*new HashSet<string>\(StringComparer\.Ordinal\)\s*\{([\s\S]*?)\};/, "SurnameBoundaryData.FullNameBlock")
);

/** 두 글자 성명은 막지 않고 그 성명으로 시작하는 세 글자 이상 이름만 막는 인물 성명 — SurnameBoundaryData.KnownFullNames(2026-12-14) */
const KNOWN_FULL_NAMES = new Set(
  csStrings(BOUNDARY_DATA, /KnownFullNames\s*=\s*new HashSet<string>\(StringComparer\.Ordinal\)\s*\{([\s\S]*?)\};/, "SurnameBoundaryData.KnownFullNames")
);

/**
 * 받침 연음 — 서버 KoreanUtils.Liaison(표준 발음법 제13·14항, ㅎ 은 제12항 4)과 같은 규칙을 이 파일에서 따로 쓴다: 받침(ㅇ 제외) 뒤에 첫소리 ㅇ 음절이 오면
 * 받침을 그 첫소리로 옮긴다. 홑받침·ㄲ·ㅆ 은 통째로, 겹받침은 뒤 자음만(ㄶ·ㅀ 은 ㅎ 이 떨어져 앞 자음이), ㅎ 은 떨어진다. 왼쪽부터 한 번 훑는다.
 * 음절 = 0xAC00 + (초성 × 21 + 중성) × 28 + 종성.
 */
const LIAISON_OF_FINAL = {
  // 받침 번호 → [남는 받침 번호, 옮는 첫소리 번호(-1 이면 떨어짐)]
  1: [0, 0], 2: [0, 1], 3: [1, 9], 4: [0, 2], 5: [4, 12], 6: [0, 2], 7: [0, 3], 8: [0, 5], 9: [8, 0], 10: [8, 6], 11: [8, 7], 12: [8, 9],
  13: [8, 16], 14: [8, 17], 15: [0, 5], 16: [0, 6], 17: [0, 7], 18: [17, 9], 19: [0, 9], 20: [0, 10], 22: [0, 12], 23: [0, 14], 24: [0, 15],
  25: [0, 16], 26: [0, 17], 27: [0, -1],
};
function liaison(text) {
  const cs = [...text].map((c) => c.codePointAt(0));
  for (let i = 0; i + 1 < cs.length; i++) {
    const a = cs[i] - 0xac00, b = cs[i + 1] - 0xac00;
    if (a < 0 || a > 11171 || b < 0 || b > 11171) continue;
    if (Math.floor(b / 588) !== 11) continue; // 다음 첫소리 ㅇ
    const rule = LIAISON_OF_FINAL[a % 28];
    if (!rule) continue; // 받침 없음·ㅇ
    const [keep, move] = rule;
    cs[i] = 0xac00 + a - (a % 28) + keep;
    if (move >= 0) cs[i + 1] = 0xac00 + move * 588 + (b % 588);
  }
  return String.fromCodePoint(...cs);
}
/** 두 글자 이상 공용 금칙어가 성 경계에 걸치는가 — codaMoved 면 이름 첫 음절에서 시작하는 것도(서버 ForbiddenWordData.ForbiddenWordCrossing) */
function forbiddenCrossing(text, surnameLength, codaMoved) {
  for (const w of SHARED_FORBIDDEN) {
    if (w.length < 2) continue;
    for (let i = text.indexOf(w); i >= 0; i = text.indexOf(w, i + 1)) {
      if (i < surnameLength && i + w.length > surnameLength) return true;
      if (codaMoved && i === surnameLength) return true;
    }
  }
  return false;
}
const finalOf = (ch) => {
  const v = ch.codePointAt(0) - 0xac00;
  return v < 0 || v > 11171 ? 0 : v % 28;
};
/** 서버 ForbiddenWordData.ForbiddenAcrossSurname — 표기, 그리고 소리(연음 — 2026-12-08 결정 9-3: 제갈 + 애슐리 [제가래슐리] '가래') */
function forbiddenAcrossSurname(surname, ko) {
  const full = surname + ko;
  if (forbiddenCrossing(full, surname.length, false)) return true;
  const heard = liaison(full);
  if (heard === full) return false;
  const sl = surname.length;
  return forbiddenCrossing(heard, sl, finalOf(full[sl - 1]) !== finalOf(heard[sl - 1]));
}

/**
 * 영어 이름을 비운 기본 목록에서 서버가 이 한글 표기를 빼는가 — DualNameEngine.DefaultListRejectReason 을 서버 자료로 다시 센다:
 * 낱말 표·부정 동음(원형만, '조지' 예외) → NamingPrinciples.ChosenNameSurnameRejectReason(성과 같은 첫 글자(2026-12-11 — 이 + 이안)·두 글자 이상 금칙어 이름 안·성 경계(표기와 소리),
 * 악명 성명·성명 전체 낱말(성별 한정)·세 글자 이상 이름이 알려진 성명·막는 성명으로 시작(2026-12-14)·막는 성 경계 쌍·세 글자 이상 이름이 성명 전체 낱말로 시작(같은 날 둘째 결정)) → 끝 '자' → 출생 통계 20명 이상 2음절 이름이 요청 성별과 반대로 70% 이상(NamingPrinciples.GenderLeanLabel)
 */
function defaultListRejected(surname, ko, gender) {
  if (!TRANSLIT_EXCEPTIONS.has(ko) && WORD_TABLE.has(ko)) return true;
  if ([...surname].includes(ko[0])) return true;
  if (SHARED_FORBIDDEN.some((w) => w.length >= 2 && ko.includes(w))) return true;
  if (forbiddenAcrossSurname(surname, ko)) return true;
  const full = surname + ko;
  if (FULL_NAME_BLOCK.has(full)) return true;
  if (FULL_NAME_WORDS.has(full) && [null, gender].includes(FULL_NAME_WORDS.get(full))) return true;
  // SurnameBoundaryData.StartsWithKnownFullName — 세 글자 이상 이름이 널리 알려진 성명이나 막는 성명(대통령·악명 인물)으로 시작(박 + 나래솔·박 + 정희X — 두 글자 박나래는 통과)
  const head = surname + ko.slice(0, 2);
  if (ko.length >= 3 && (KNOWN_FULL_NAMES.has(head) || FULL_NAME_BLOCK.has(head))) return true;
  if (BOUNDARY_WORDS.some((b) => b.surname === surname && ko.startsWith(b.prefix))) return true;
  // SurnameBoundaryData.StartsWithFullNameWord — 세 글자 이상 이름이 성명 전체 낱말로 시작(이 + 태원수 — 2026-12-14 둘째 결정, 성별 한정 항목은 그 성별만)
  if (ko.length >= 3 && FULL_NAME_WORDS.has(head) && [null, gender].includes(FULL_NAME_WORDS.get(head))) return true;
  if (ko.endsWith("자")) return true;
  if ((gender === "male" || gender === "female") && ko.length === 2) {
    const c = GENDER_NAMES[ko];
    if (c && c.m + c.f >= 20) {
      const female = c.f / (c.m + c.f);
      if ((gender === "male" ? female : 1 - female) >= 0.7) return true;
    }
  }
  return false;
}

/**
 * 영어 이름을 넣었을 때 DualNameEngine 이 후보를 하나라도 내는가.
 * 엔진(영어 이름 지정 분기): EnglishKoreanNameMap.FindByEnglishName(대소문자 무시 같음) → 한글 표기마다 CreateCandidate —
 * 2음절 이상·금칙어 없음·한글 음절만, 그리고 음절마다 HanjaSelector.Select 가 쓸 수 있는 한자(IsUsableNameHanja)를 낸다.
 * Select 가 비는지는 성별·용신과 무관하다(HanjaInput.AutoIsEmpty 주석 — 불용·뜻 유무로만 갈린다) — 그 값이 hanja-pick index.json 의
 * autoEmpty(dump-hanja-pick 이 AutoIsEmpty 로 쓴다)이고, 목록에 없는 음절(레·스)은 사전 독음이 아니라 Select 가 늘 빈다.
 * 자동 배정이 쓸 수 없는 글자를 내지 않는 것은 백엔드 EvaluateUserHanjaTests.AutoPath_NeverAssignsAnUnusableHanja_DataPremises 가 지킨다
 */
function hasDualCandidate(english) {
  const lower = english.toLowerCase();
  return MAP.filter((m) => m.english.toLowerCase() === lower).some((m) => m.korean.some(koreanMakesCandidate));
}

/** DualNameEngine.CreateCandidate 가 이 한글 표기로 후보를 내는가(근거는 hasDualCandidate 주석) */
function koreanMakesCandidate(ko) {
  const syllableOk = (s) => {
    const e = PICK_INDEX.syllables[s];
    return !!e && e.usable > 0 && !e.autoEmpty;
  };
  return (
    ko.length >= 2 &&
    [...ko].every((c) => c >= "가" && c <= "힣") &&
    !ENGINE_FORBIDDEN.some((f) => ko.includes(f)) &&
    [...ko].every(syllableOk)
  );
}

/**
 * 기본 목록 순서 열쇠 — DualNameEngine.DefaultListBirths: 출생 통계(남녀 합)가 20명 이상이면 그 수, 아니면(통계 없는 음역 포함) 0
 */
function defaultListBirths(ko) {
  const c = GENDER_NAMES[ko];
  return c && c.m + c.f >= 20 ? c.m + c.f : 0;
}

/**
 * 영어 이름을 비웠을 때 DualNameEngine 기본 분기가 내는 [영어 이름, 한글 표기] 목록.
 * EnglishKoreanNameMap.GetByGender — 'none' 이면 지도 전체(파일 순서), 아니면 그 성별 + gender 'none' 항목. 한글 표기마다
 * 성 + 이름 3~5음절만, 기본 목록 관문(defaultListRejected)을 지난 것만 CreateCandidate 해 모두 모은 뒤
 * 출생 수(defaultListBirths) 내림차순 → 지도 순서로 20개(2026-12-08 결정 11-1 — 옛 엔진은 지도 순서 앞 20개에서 멈췄다).
 * 성씨(길이·성 경계·성명)와 성별이 결과를 가른다(용신은 후보 유무를 바꾸지 않는다 — 위 주석)
 */
function defaultDualList(surname, gender) {
  const mappings = gender === "none" ? MAP : MAP.filter((m) => m.gender === gender || m.gender === "none");
  const passed = [];
  for (const m of mappings) {
    for (const ko of m.korean) {
      const total = surname.length + ko.length;
      if (total < 3 || total > 5) continue;
      if (defaultListRejected(surname, ko, gender)) continue;
      if (koreanMakesCandidate(ko)) {
        passed.push({ english: m.english, korean: ko, gender: m.gender, births: defaultListBirths(ko), order: passed.length });
      }
    }
  }
  return passed
    .sort((a, b) => b.births - a.births || a.order - b.order)
    .slice(0, 20)
    .map(({ english, korean, gender: g }) => ({ english, korean, gender: g }));
}
const DEFAULT_CASES = ["김", "남궁"].flatMap((surname) => ["none", "male", "female"].map((g) => [surname, g]));

/**
 * 서버가 실제로 준 기본 목록(성 김·2025-03-02·영어 이름 비움 — dump-gen 이중 이름 격자, 2026-12-08 결정 11-1 재덤프 · 김·박·최·허 같음, 이는 성과 같은 첫 글자라 이안이 빠진다).
 * 백엔드 NameQualityGate1201Tests.DualDefaultList_Kim_MatchesFrontendSimulation 이 같은 목록을 엔진으로 고정한다 — 엔진을 고치면 둘을 함께 고칠 것.
 * 결정 11-1 전(지도 순서 앞 20개)은 남아 필립·요한·피터 …, 여아 소피아·올리비아·한나 …, 무관 필립·요한·피터 …(남 14·여 6)였다
 */
const SERVER_KIM_DEFAULT = {
  none: [
    "Eugene 유진", "Yuna 유나", "Ian 이안", "Hana 하나", "Sean 시안", "Ryan 리안", "Hannah 한나", "John 요한", "Rina 리나", "Noah 노아",
    "Nara 나라", "Isaac 이삭", "Harry 해리", "Sera 세라", "Dana 다나", "Sarah 사라", "Aaron 아론", "Luna 루나", "Philip 필립", "Zoe 조이",
  ],
  male: [
    "Ian 이안", "Sean 시안", "Ryan 리안", "John 요한", "Noah 노아", "Isaac 이삭", "Aaron 아론", "Philip 필립", "Nathan 나단", "Liam 리암",
    "Adam 아담", "Peter 피터", "Ryan 라이언", "Isaac 아이작", "Anthony 안토니", "George 조지", "Jonathan 조나단", "Jonathan 요나단", "Matthew 마태",
  ],
  female: [
    "Yuna 유나", "Hana 하나", "Hannah 한나", "Rina 리나", "Nara 나라", "Sera 세라", "Dana 다나", "Sarah 사라", "Luna 루나", "Zoe 조이",
    "Ruby 루비", "Sora 소라", "Irene 이린", "Rosa 로사", "Nina 니나", "Sophia 소피아", "Olivia 올리비아", "Naomi 나오미", "Maria 마리아", "Julia 줄리아",
  ],
};

test("기본 목록은 출생 수 내림차순 → 지도 순서(2026-12-08 결정 11-1) — 통계 없는 음역은 뒤, 같은 값은 지도 순서", () => {
  // 기대 순서를 시뮬레이션의 정렬과 따로 센다 — 목록의 이웃한 두 카드마다 출생 수(name-gender-stats.json 원자료, 20명 미만은 0)가 늘지 않고,
  // 같은 값이면 지도 파일(english_korean_names.json)에서 먼저 나온 표기가 앞이다
  const mapOrder = new Map();
  MAP.forEach((m, i) => m.korean.forEach((ko, j) => mapOrder.set(`${m.english} ${ko}`, i * 100 + j)));
  const births = (ko) => {
    const c = GENDER_NAMES[ko];
    return c && c.m + c.f >= 20 ? c.m + c.f : 0;
  };
  for (const [gender, list] of Object.entries(SERVER_KIM_DEFAULT)) {
    for (let i = 1; i < list.length; i++) {
      const a = list[i - 1], b = list[i];
      const ba = births(a.split(" ")[1]), bb = births(b.split(" ")[1]);
      assert.ok(ba >= bb, `김·${gender}: ${a}(${ba}) → ${b}(${bb}) 출생 수가 늘었다`);
      if (ba === bb) assert.ok(mapOrder.get(a) < mapOrder.get(b), `김·${gender}: 같은 출생 수 ${a} · ${b} 는 지도 순서`);
    }
  }
  // 결정 문서의 손 사례 — 남아 1~3위 이안·시안·리안, 여아 유나·하나·한나, 무관은 남녀가 섞인다(영어 이름 성별 남 10·여 10)
  assert.deepEqual(SERVER_KIM_DEFAULT.male.slice(0, 3), ["Ian 이안", "Sean 시안", "Ryan 리안"]);
  assert.deepEqual(SERVER_KIM_DEFAULT.female.slice(0, 3), ["Yuna 유나", "Hana 하나", "Hannah 한나"]);
  const noneGenders = defaultDualList("김", "none").map((c) => c.gender);
  assert.equal(noneGenders.filter((g) => g === "male").length, 10);
  assert.equal(noneGenders.filter((g) => g === "female").length, 10);
  // 통계 없는 음역(피터·라이언·소피아 — 20명 미만)은 통계 있는 이름 뒤
  for (const [gender, list] of Object.entries(SERVER_KIM_DEFAULT)) {
    const firstZero = list.findIndex((x) => births(x.split(" ")[1]) === 0);
    if (firstZero >= 0) assert.ok(list.slice(firstZero).every((x) => births(x.split(" ")[1]) === 0), `김·${gender}: 0 뒤에 통계 있는 이름`);
  }
  assert.equal(births("피터"), 0, "피터 — 남 14명(20명 미만)");
  assert.ok(births("이안") > births("필립"), "이안이 필립보다 많다");
});

test("기본 목록 시뮬레이션이 서버 기본 목록 관문과 같다 — 성 김 성별 셋 전체, 거른 표기", () => {
  for (const [gender, expected] of Object.entries(SERVER_KIM_DEFAULT)) {
    assert.deepEqual(defaultDualList("김", gender).map((c) => `${c.english} ${c.korean}`), expected, `김·${gender}`);
  }
  // 거른 까닭별 손 사례(DualNameEngine.DefaultListRejectReason — 백엔드 DualDefaultList_RejectReason 과 같은 사례)
  assert.equal(defaultListRejected("김", "미아", "female"), true, "미아(迷兒) — 낱말 표");
  assert.equal(defaultListRejected("김", "로자", "female"), true, "로자 — 끝 '자'");
  assert.equal(defaultListRejected("김", "로사", "female"), false, "로사 — 두음 꼴 노사는 보지 않는다(음역)");
  assert.equal(defaultListRejected("김", "해리", "male"), true, "해리 — 남아 요청에 여 89%");
  assert.equal(defaultListRejected("김", "해리", "female"), false, "해리 — 여아 요청");
  assert.equal(defaultListRejected("김", "유진", "male"), true, "유진 — 남아 요청에 여 85%");
  assert.equal(defaultListRejected("김", "유진", "none"), false, "유진 — 성별 무관은 성별을 보지 않는다");
  assert.equal(defaultListRejected("김", "조지", "male"), false, "조지 — George 의 표준 음역 예외");
  assert.equal(defaultListRejected("김", "소피아", "female"), false, "소피아 — 한 글자 금칙어 '피'는 음역에 대지 않는다");
  assert.equal(defaultListRejected("이", "이안", "male"), true, "이이안 — 성과 같은 첫 글자");
  assert.equal(defaultListRejected("유", "유나", "female"), true, "유유나 — 성과 같은 첫 글자");
  assert.equal(defaultListRejected("김", "이안", "male"), false, "김이안");
  // 서버 파일에서 읽은 표가 비지 않았는지 — 성 경계·성명 표는 성 김 목록에 걸리는 것이 없어 손 사례로 본다
  assert.ok(WORD_TABLE.size > 1000 && SHARED_FORBIDDEN.length > 100, "낱말 표·공용 금칙어");
  assert.ok(TRANSLIT_EXCEPTIONS.has("조지"), "음역 예외");
  assert.equal(defaultListRejected("피", "해리", "female"), true, "피 + 해X — 막는 성 경계(피해)");
  assert.equal(defaultListRejected("김", "정은", "none"), true, "김정은 — 악명 인물 성명");
  assert.equal(defaultListRejected("남", "성미", "female"), true, "남성미 — 여아 요청의 성명 전체 낱말");
  assert.equal(defaultListRejected("남", "성미", "none"), false, "남성미 — 성별 한정 항목은 그 성별만(성별 무관은 통과)");
  assert.equal(defaultListRejected("천", "민아", "female"), true, "천 + 민X — 성 경계 금칙어(천민)");
  // 2026-12-08 결정 9-3 — 소리(받침 연음)로도 본다. 기대 소리는 손으로 적었다(표준 발음법 제13·14항)
  assert.equal(liaison("제갈애슐리"), "제가래슐리");
  assert.equal(liaison("김우식"), "기무식");
  assert.equal(liaison("함아론"), "하마론");
  assert.equal(liaison("닭이"), "달기");
  assert.equal(liaison("좋아"), "조아");
  assert.equal(liaison("않아"), "아나");
  assert.equal(liaison("선우아라"), "서누아라");
  assert.equal(defaultListRejected("제갈", "애슐리", "female"), true, "제갈애슐리 [제가래슐리] — 금칙어 '가래'");
  assert.equal(defaultListRejected("김", "애슐리", "female"), false, "김애슐리 [기매슐리] — 금칙어 없음");
  assert.equal(defaultListRejected("함", "아론", "male"), true, "함 + 아X [하마] — 소리 기준 성 경계(BySound)");
  assert.equal(defaultListRejected("김", "아론", "male"), false, "김아론 — 막는 경계 없음");
  // 애슐리는 '슐' 음절에 한자가 없어 관문과 무관하게 후보가 되지 않는다 — 소리 대조가 이중 이름 화면에 내는 차이는 없다(관문 판정만 바뀐다)
  assert.equal(koreanMakesCandidate("애슐리"), false, "애슐리 — '슐' 음절");
  assert.ok(BOUNDARY_WORDS.some((b) => b.bySound && b.surname === "함" && b.prefix === "아" && b.reading === "하마"), "소리 기준 항목을 읽었다");
  assert.ok(BOUNDARY_WORDS.some((b) => !b.bySound && b.surname === "노" && b.prefix === "예"), "표기 항목을 읽었다");
  // 세 글자 이상만 막는 알려진 성명(2026-12-14) — 표를 읽었는지와 서버와 같은 판정인지
  assert.equal(KNOWN_FULL_NAMES.size, 3, "KnownFullNames 를 모두 읽었다");
  assert.equal(defaultListRejected("박", "나래솔", "none"), true, "박 + 나래솔 [박나래 + 솔]");
  assert.equal(defaultListRejected("박", "나래", "none"), false, "두 글자 박나래는 12/08 결정 9-4 그대로");
  assert.equal(defaultListRejected("최", "나래솔", "none"), false, "다른 성은 그대로");
  assert.equal(defaultListRejected("박", "정희윤", "none"), true, "막는 성명으로 시작하는 세 글자(2026-12-14 둘째 결정)");
  assert.equal(defaultListRejected("최", "정희윤", "none"), false, "다른 성은 그대로");
  assert.equal(defaultListRejected("이", "태원수", "none"), true, "성명 전체 낱말로 시작하는 세 글자(2026-12-14 둘째 결정)");
  assert.equal(defaultListRejected("남", "성미아", "male"), false, "성별 한정 항목은 그 성별만");
  assert.equal(defaultListRejected("남", "성미아", "female"), true, "성별 한정 항목은 그 성별만");
  // 지도에서 지운 표기(단열 斷熱·이단 異端)는 기본 목록에 없다
  for (const surname of ["김", "남궁"]) {
    for (const gender of ["none", "male", "female"]) {
      const names = defaultDualList(surname, gender).map((c) => c.korean);
      for (const gone of ["단열", "이단", "미아", "로자"]) assert.ok(!names.includes(gone), `${surname}·${gender}: ${gone}`);
    }
  }
});

test("후보 판정이 운영에서 확인한 사례와 맞는다 — Grace·Emily 0건, Philip·Noah·Hannah 있음", () => {
  // Grace(그레이스): 레·스가 사전 독음이 아니다 — 운영 'grace'+여 → 빈 배열(버그 목록 rt-specialty/SP-13)
  assert.equal(hasDualCandidate("Grace"), false, "Grace");
  assert.equal(hasDualCandidate("grace"), false, "grace(소문자 — 엔진은 대소문자를 보지 않는다)");
  // Emily(에밀리): '에'는 글자가 모두 불용이라 자동 배정이 빈다(autoEmpty — 2026-10-26 점수 정책 뒤 후보 0)
  assert.equal(hasDualCandidate("Emily"), false, "Emily");
  // 영어 이름을 비운 운영 결과 첫 카드가 Philip 필립이었다
  assert.equal(hasDualCandidate("Philip"), true, "Philip");
  assert.equal(hasDualCandidate("Noah"), true, "Noah");
  assert.equal(hasDualCandidate("Hannah"), true, "Hannah");
  // 2026-12-01 지도에서 단열(斷熱)·이단(異端)을 지운 뒤 — 다니엘('엘')·이든('든')은 쓸 한자가 없다(백엔드 DualUserEnteredName_NotFiltered_AndEmptyResultHandled)
  assert.equal(hasDualCandidate("Daniel"), false, "Daniel");
  assert.equal(hasDualCandidate("Ethan"), false, "Ethan");
  // 지도에 없는 이름은 엔진이 직접 음역하지 않는다(GenerateDirectPhonetics 가 빈 목록)
  assert.equal(hasDualCandidate("Zzyzx"), false, "지도 밖 이름");
});

test("영어 이름 칸의 예시는 모두 후보가 나오는 이름이다(예전 'Grace'는 0건)", () => {
  const m = /const ENGLISH_NAME_PLACEHOLDER = "예: ([^"]+)";/.exec(PAGE);
  assert.ok(m, "ENGLISH_NAME_PLACEHOLDER 상수를 찾지 못했다");
  assert.match(PAGE_CODE, /placeholder=\{ENGLISH_NAME_PLACEHOLDER\}/, "영어 이름 칸이 그 상수를 쓴다");
  const names = m[1].split(/,\s*/).map((s) => s.trim()).filter(Boolean);
  assert.ok(names.length >= 2, "예시가 두 개 이상");
  for (const name of names) {
    assert.ok(MAP.some((e) => e.english === name), `${name}: 지도(data/english_korean_names.json) 표기 그대로`);
    assert.ok(hasDualCandidate(name), `${name}: 후보가 없다`);
  }
  assert.doesNotMatch(PAGE_CODE, /Grace/, "Grace 를 예시로 권하지 않는다");
});

test("/search·홈 Hero 의 영어 이름 칸 예시와 입력 오류 문장의 '(예: …)'도 후보가 나오는 이름이다(Daniel·Ethan 은 0건)", () => {
  // 같은 DualNameEngine 이 받는 칸이다 — /search '영어 이름 겸용'·홈 Hero '영어 이름(이중 이름 연결)' → preferredEnglishName.
  // 2026-12-01 지도에서 Daniel '단열'(斷熱)·Ethan '이단'(異端)을 지우자 남은 다니엘('엘')·이든('든')에 쓸 한자가 없어 둘 다 0건이 됐다
  const SEARCH = stripComments(readUrl("../src/app/search/page.tsx"));
  const HERO = stripComments(readUrl("../src/components/design/Hero.tsx"));
  const ENGLISH_NAME_LIB = stripComments(readUrl("../src/lib/english-name.ts"));
  const examples = [];
  const search = /id="englishName"[\s\S]{0,200}?placeholder="예: ([^"]+)"/.exec(SEARCH);
  assert.ok(search, "/search 영어 이름 칸의 placeholder");
  examples.push(["/search", search[1]]);
  const hero = /id="hero-englishName"[\s\S]{0,300}?placeholder="예: ([^"]+)"/.exec(HERO);
  assert.ok(hero, "Hero 영어 이름 칸의 placeholder");
  examples.push(["Hero", hero[1]]);
  const libExamples = [...ENGLISH_NAME_LIB.matchAll(/\(예: ([^)]+)\)/g)].map((x) => x[1]);
  assert.ok(libExamples.length >= 2, "englishNameProblem 문장 둘(한글 입력·그 밖)의 예시");
  for (const e of libExamples) examples.push(["english-name.ts", e]);
  for (const [where, text] of examples) {
    for (const name of text.split(/,\s*/).map((s) => s.trim()).filter(Boolean)) {
      assert.ok(MAP.some((e) => e.english === name), `${where} ${name}: 지도(data/english_korean_names.json) 표기 그대로`);
      assert.ok(hasDualCandidate(name), `${where} ${name}: 후보가 없다`);
    }
  }
  for (const code of [SEARCH, HERO, ENGLISH_NAME_LIB]) assert.doesNotMatch(code, /예: (Daniel|Ethan)\b/, "0건 이름을 예시로 권하지 않는다");
});

// ------------------------------------------------------------
// labels-dual — 라벨 ↔ 칸
// ------------------------------------------------------------

test("폼의 라벨마다 htmlFor 가 있고 그 칸이 같은 id 를 받는다(select 포함)", () => {
  const fields = [...PAGE_CODE.matchAll(/<Field label="([^"]+)" htmlFor=\{(\w+)\}>([\s\S]*?)<\/Field>/g)];
  const fieldCount = (PAGE_CODE.match(/<Field\b/g) ?? []).length;
  assert.equal(fields.length, fieldCount, "htmlFor 없는 <Field> 가 있다");
  assert.equal(fieldCount, 6, "성씨·영어 이름·성별·톤·출생일·출생 시각");
  const ids = new Set();
  for (const [, label, idVar, inner] of fields) {
    assert.match(inner, new RegExp(`\\bid=\\{${idVar}\\}`), `'${label}' 칸에 id={${idVar}}`);
    ids.add(idVar);
  }
  assert.equal(ids.size, fields.length, "칸 id 가 서로 다르다");
  // id 는 useId 로(같은 화면이 두 번 그려져도 겹치지 않게 — /ohaeng 과 같은 방식)
  assert.match(PAGE_CODE, /const uid = useId\(\);/);
  // 공용 Field 는 htmlFor 를 반드시 받고, Select 는 id 를 <select> 에 넘긴다
  assert.match(PAGE_CODE, /htmlFor: string;/, "Field.htmlFor 필수");
  assert.match(PAGE_CODE, /<select\s+id=\{id\}/, "<select id>");
});

// ------------------------------------------------------------
// dual-tone-ignored
// ------------------------------------------------------------

test("톤 칸 라벨은 쓰이는 곳(평가 점수)을 말하고, 결과 칩은 '평가 톤 …'", () => {
  assert.match(PAGE_CODE, /<Field label="톤 \(이름 평가 점수에만 쓰여요\)"/);
  assert.match(RESULT_CODE, /`평가 톤 \$\{TONE_LABEL\[ctx\.tone\]\}`/);
  for (const old of ["소프트 톤", "강한 톤", "중립 톤"]) {
    assert.ok(!RESULT_CODE.includes(old), `옛 칩 '${old}'`);
  }
  // 톤 칸을 남겼으니 평가 링크는 고른 톤을 그대로 싣는다(지울 때만 neutral 로 고정)
  assert.match(RESULT_CODE, /params\.set\("tone", ctx\.tone\)/);
  // 낡은 주석('톤·출생일은 … 쓰지 않아') — 출생일·시각은 2026-10-28 부터 용신 배정에 쓰인다
  assert.ok(!PAGE.includes("톤·출생일은"), "낡은 '톤·출생일은' 주석");
});

// ------------------------------------------------------------
// dual-english-label-fallback
// ------------------------------------------------------------

test("영어 이름을 비우면 첫 후보의 영어 이름으로 채우지 않는다 — 제목·칩·배너", () => {
  assert.doesNotMatch(PAGE_CODE, /preferredEnglishName\s*\|\|\s*candidates\[0\]/, "페이지의 첫 후보 폴백");
  assert.doesNotMatch(PAGE_CODE, /candidates\[0\]\??\.englishEquivalent/, "첫 후보 영어 이름");
  // 칩: 넣었을 때 '영어 이름 X', 비우면 '영어 이름 미지정'
  assert.match(RESULT_CODE, /"영어 이름 미지정"/);
  // 배너는 영어 이름을 넣었을 때만
  assert.match(RESULT_CODE, /\{english && \(\s*<div[^>]*>\s*<MappingBanner/);
  // 제목: 비우면 '한·영 이중 이름 N가지'
  assert.match(RESULT_CODE, /한·영 이중 이름 \$\{candidates\.length\}가지/);
  // 비교 표에 영어 이름 열
  assert.match(RESULT_CODE, /\["#", "영어", "한국어", "한자", "의미", "평가"\]/);
  assert.match(RESULT_CODE, /\{c\.englishName\}/);
});

test("영어 이름을 비운 결과의 머리 문장은 참이다 — 같은 영어 이름이 한글 표기마다 두 장 나올 때만 그 예를 든다", () => {
  // 기본 목록은 한글 표기마다 카드를 따로 낸다 — 같은 영어 이름이 두 장 나오는 목록도, 아닌 목록도 있다(2026-12-08 결정 11-1 출생 수 순서 뒤:
  // 남아는 성 김·남궁 모두 Ryan 리안·라이언·Isaac 이삭·아이작, 남궁 여아는 Irene 이린·아이린 — 김 여아·무관 목록에는 겹침이 없다.
  // 지도 순서 앞 20개이던 때는 여섯 목록 모두 겹쳤다). 그래서 '카드마다 영어 이름이 달라요'는 거짓이었고, 머리 문장은 겹침이 보일 때만 예를 든다(아래 spellingRepeat)
  const repeats = new Map();
  for (const [surname, gender] of DEFAULT_CASES) {
    const list = defaultDualList(surname, gender);
    assert.ok(list.length > 0, `성 ${surname}·${gender}: 기본 목록이 비지 않는다`);
    const counts = new Map();
    for (const c of list) counts.set(c.english, (counts.get(c.english) ?? 0) + 1);
    repeats.set(`${surname}·${gender}`, [...counts.values()].some((n) => n > 1));
  }
  assert.deepEqual(Object.fromEntries(repeats), {
    "김·none": false, "김·male": true, "김·female": false,
    "남궁·none": false, "남궁·male": true, "남궁·female": true,
  });
  // 서버가 준 첫 카드와 같다 — 시뮬레이션이 엔진과 어긋나지 않았는지(성 김·2025-03-02·성별 무관·영어 이름 비움 — 2026-12-08 결정 11-1 뒤.
  // 2026-11-27 운영은 Philip 필립 · Daniel 단열 · John 요한 … 이었고 단열은 2026-12-01 지도에서 지웠다)
  assert.deepEqual(
    defaultDualList("김", "none").slice(0, 5).map((c) => `${c.english} ${c.korean}`),
    ["Eugene 유진", "Yuna 유나", "Ian 이안", "Hana 하나", "Sean 시안"]
  );
  assert.ok(!RESULT_CODE.includes("카드마다 영어 이름이 달라요"), "옛 거짓 문장");
  assert.match(RESULT_CODE, /영어 이름을 모았어요\. 카드마다 영어 이름을 함께 적었어요\./);
  // 겹침 예는 화면의 카드에서 찾았을 때만(영어 이름을 넣은 결과에서는 찾지 않는다)
  assert.match(RESULT_CODE, /const spellingRepeat = english \? null : firstRepeatedEnglish\(candidates\);/);
  assert.match(
    RESULT_CODE,
    /spellingRepeat\s*\?\s*` 같은 영어 이름도 한글 표기마다 카드가 따로 있어요\(\$\{spellingRepeat\.english\}: \$\{spellingRepeat\.koreans\.join\("·"\)\}\)\.`\s*:\s*""/
  );
  assert.match(RESULT_CODE, /if \(koreans\.length > 1\) return \{ english, koreans \};/, "두 장 이상인 영어 이름만 예로 든다");
});

test("영어 이름 0건 안내의 '칸을 비워 두면 …'은 성별 무관이면 '성별에 맞는'이라고 하지 않는다", () => {
  // 비운 기본 목록: 성별을 고르면 그 성별 영어 이름만, 무관이면 지도 전체(남녀가 섞인다 — 성 김 지금 남자 10·여자 10(2026-12-08 결정 11-1 출생 수 순서 뒤),
  // 지도 순서 앞 20개이던 때 14·6, 2026-12-01 단열이 빠지기 전 16·4)
  for (const surname of ["김", "남궁"]) {
    const none = new Set(defaultDualList(surname, "none").map((c) => c.gender));
    assert.ok(none.has("male") && none.has("female"), `성 ${surname}·무관: 남녀가 섞인 목록`);
    for (const g of ["male", "female"]) {
      assert.ok(defaultDualList(surname, g).every((c) => c.gender === g), `성 ${surname}·${g}: 그 성별 영어 이름만`);
    }
  }
  assert.match(
    PAGE_CODE,
    /function blankEnglishSuggestion\(gender: SubmittedQuery\["gender"\]\): string \{\s*return gender === "none"\s*\?\s*"한자를 붙일 수 있는 영어 이름으로 이중 이름을 추천해 드려요"\s*:\s*"성별에 맞는 이중 이름을 추천해 드려요";/
  );
  assert.match(PAGE_CODE, /칸을 비워 두면 \$\{blankEnglishSuggestion\(shownGender\)\}\./);
  // 결과와 같은 요청의 성별(제출 스냅샷) — 응답을 기다리는 동안 성별 칸을 바꿔도 그 값으로 말하지 않게
  assert.match(PAGE_CODE, /const shownGender = submitted\?\.gender \?\? "none";/);
  assert.doesNotMatch(PAGE_CODE, /칸을 비워 두면 성별에 맞는/, "성별과 무관하게 '성별에 맞는'으로 고정한 옛 문장");
});

// ------------------------------------------------------------
// dual-dead-controls
// ------------------------------------------------------------

test("없는 기능·동작 없는 단추가 없다 — 결정하기·카드 선택·다른 연결 방식·연결 방식 바꾸기·새로 생성·빈 링크", () => {
  for (const [code, rel] of [[RESULT_CODE, "DualResult"], [CARD_CODE, "DualCard"], [PAGE_CODE, "page"]]) {
    for (const re of [/결정하기/, /connect=/, /의미 유사형/, /자유형/, /연결 방식 바꾸기/, /새로 생성/, /href="#"/, /\bonSelect\b/, /\bselected\b/, /DualMode/]) {
      assert.doesNotMatch(code, re, `${rel}: ${re}`);
    }
  }
  // 설명 상자의 고정 예시 'Philip(필+립)' — 첫 카드로 든다
  assert.ok(!RESULT_CODE.includes("Philip"), "고정 예시 Philip");
  assert.ok(!RESULT_CODE.includes("필+립"), "고정 예시 필+립");
  assert.match(RESULT_CODE, /<MethodExplainer example=\{candidates\[0\]\} \/>/);
});

test("'← 조건 수정'은 onRegenerate 를 부르는 단추 하나(같은 경로 Link 아님)이고 인쇄에서 숨는다", () => {
  const at = RESULT_CODE.indexOf("← 조건 수정");
  assert.ok(at > 0, "'← 조건 수정'");
  assert.equal(RESULT_CODE.indexOf("← 조건 수정", at + 1), -1, "'← 조건 수정'은 하나");
  const open = RESULT_CODE.lastIndexOf("<button", at);
  const segment = RESULT_CODE.slice(open, at);
  assert.ok(open >= 0 && !segment.includes("</button>") && !segment.includes("<Link"), "<button> 안의 글자");
  assert.match(segment, /onClick=\{onRegenerate\}/);
  assert.match(segment, /data-hide-print/);
  assert.equal((RESULT_CODE.match(/onClick=\{onRegenerate\}/g) ?? []).length, 1, "폼으로 가는 단추는 하나");
  assert.doesNotMatch(RESULT_CODE, /editHref/, "자기 경로 Link(editHref)");
  // 단추가 있으니 콜백은 필수(넘기지 않으면 눌러도 아무 일 없는 단추가 된다)
  assert.match(RESULT_CODE, /onRegenerate: \(\) => void;/);
  assert.match(PAGE_CODE, /onRegenerate=\{handleReset\}/);
});

test("footer 의 소개·문의는 /about·/contact 이고 인쇄에서 숨는다", () => {
  assert.match(RESULT_CODE, /<div data-hide-print[^>]*>\s*<Link\s+href="\/about"[\s\S]*?이름의 결에 대하여[\s\S]*?<Link\s+href="\/contact"[\s\S]*?문의/);
});

test("카드에 선택 상태가 없고 평가 링크는 인쇄에서 숨는다, 카드는 쪽 경계에서 갈리지 않는다", () => {
  assert.doesNotMatch(CARD_CODE, /onClick=\{\(\) => onSelect/);
  assert.doesNotMatch(CARD_CODE, /stopPropagation/, "카드 클릭이 없으니 전파 막기도 필요 없다");
  assert.match(CARD_CODE, /className="print:break-inside-avoid"/);
  assert.match(CARD_CODE, /aria-label=\{`이 이름 평가하기: [^`]*`\}\s*data-hide-print/);
  // 결과 화면 아래 '다른 경로로 작명하기' 묶음도 인쇄에서 숨긴다
  assert.match(RESULT_CODE, /<div\s+data-hide-print[\s\S]{0,400}?<Link\s+href="\/"[\s\S]*?다른 경로로 작명하기/);
});

// ------------------------------------------------------------
// dual-mobile-overflow
// ------------------------------------------------------------

test("휴대폰 폭에서 폼 격자·매핑 배너는 한 열(640px 부터 여러 열), 칸은 줄어들 수 있다", () => {
  // 인라인 gridTemplateColumns 는 미디어 쿼리를 못 받는다 — 예전 '1.4fr 1fr'·'1fr 1fr'·'1fr auto 1fr'
  assert.doesNotMatch(PAGE_CODE, /gridTemplateColumns/);
  assert.doesNotMatch(RESULT_CODE, /gridTemplateColumns/);
  assert.match(PAGE_CODE, /className="grid grid-cols-1 gap-3 sm:grid-cols-\[1\.4fr_1fr\]"/, "출생일·시각");
  assert.match(PAGE_CODE, /className="grid grid-cols-1 gap-3 sm:grid-cols-2"/, "성별·톤");
  assert.match(RESULT_CODE, /className="grid grid-cols-1 gap-3 sm:grid-cols-\[minmax\(0,1fr\)_auto_minmax\(0,1fr\)\] sm:gap-7"/, "매핑 배너");
  // 격자 칸(Field)과 입력은 minWidth 0 — date·time 의 최소 폭에 칸이 밀려 카드 밖으로 나가지 않게
  assert.match(PAGE_CODE, /<div style=\{\{ minWidth: 0 \}\}>/, "Field 칸");
  assert.equal((PAGE_CODE.match(/minWidth: 0,/g) ?? []).length, 2, "<input>·<select>");
});
