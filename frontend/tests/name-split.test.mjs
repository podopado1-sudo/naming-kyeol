// splitFullName 표 테스트 — `npm test` (= node --test "tests/*.test.mjs", Node 22.18+ 의 TypeScript 타입 지우기로 .ts 를 바로 읽는다)
//
// .mjs 인 이유: tsconfig include 가 **/*.ts·**/*.mts 를 잡아서, .ts 확장자 import 가 든 테스트를
// .ts/.mts 로 두면 next build 타입 검사가 allowImportingTsExtensions 오류를 낸다.
// 기대값은 엔진 코드를 옮긴 것이 아니라 손으로 정한 사례표다(2026-10-21 검토 FE-EVAL-2·8).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import {
  COMPOUND_SURNAMES,
  ambiguousCompoundSurname,
  splitFullName,
  splitParentName,
  splitParentPair,
} from "../src/lib/name-split.ts";

/** [입력, 성, 이름] */
const CASES = [
  // 1자 성
  ["김서준", "김", "서준"],
  ["  이하윤 ", "이", "하윤"],
  ["박지", "박", "지"],
  // 붙여 쓴 3자 — 복성이 대개 맞는 앞머리
  ["남궁민", "남궁", "민"],
  ["제갈량", "제갈", "량"],
  ["독고영", "독고", "영"],
  // 붙여 쓴 3자 — 1자 성 + 2자 이름이 더 흔한 앞머리 (황보·서문·강전·선우)
  ["황보라", "황", "보라"],
  ["서문희", "서", "문희"],
  ["강전우", "강", "전우"],
  ["선우진", "선", "우진"],
  ["선우현", "선", "우현"],
  ["선우빈", "선", "우빈"],
  ["선우리", "선", "우리"],
  // 4자 이상은 복성
  ["남궁서연", "남궁", "서연"],
  ["선우하늘", "선우", "하늘"],
  ["황보민준", "황보", "민준"],
  // 띄어 쓰면 그대로 (앞 단어가 1자이거나 복성일 때)
  ["선우 진", "선우", "진"],
  ["황보 람", "황보", "람"],
  ["남 궁민", "남", "궁민"],
  ["김 서준", "김", "서준"],
  // 2자인데 복성이 아닌 앞 단어 띄어쓰기는 오타로 보고 붙여 읽는다
  ["김서 준", "김", "서준"],
  // 빈 입력
  ["", "", ""],
  ["   ", "", ""],
];

for (const [input, lastName, name] of CASES) {
  test(`splitFullName(${JSON.stringify(input)}) → ${lastName} + ${name}`, () => {
    assert.deepEqual(splitFullName(input), { lastName, name });
  });
}

test("복성 목록이 백엔드 SurnameData.TwoCharSurnames 와 같다", () => {
  const path = fileURLToPath(
    new URL("../../Application/Engines/Data/SurnameData.cs", import.meta.url)
  );
  const cs = readFileSync(path, "utf8");
  const block = /TwoCharSurnames\s*=\s*new\(\)\s*\{([^}]*)\}/.exec(cs);
  assert.ok(block, "SurnameData.cs 에서 TwoCharSurnames 블록을 찾지 못했다");
  const backend = [...block[1].matchAll(/"([^"]+)"/g)].map((m) => m[1]);
  assert.deepEqual([...COMPOUND_SURNAMES].sort(), backend.sort());
});

// 홈 평가 입력의 "○○ 씨라면 띄어 써 주세요" 안내 대상 (검토 FTE-4) — [입력, 기대 복성 또는 null]
// 붙여 쓴 3자를 1자 성으로 읽었는데 앞 두 글자가 복성이기도 한 경우만 안내한다.
const HINT_CASES = [
  ["선우진", "선우"],
  ["황보라", "황보"],
  ["서문희", "서문"],
  ["강전우", "강전"],
  [" 선우현 ", "선우"],
  // 복성일 리 없는 앞머리 — 예전에는 성이 1자면 모두 '복성이면 띄어 써 주세요'가 붙었다
  ["김서준", null],
  ["이하윤", null],
  // 복성으로 읽은 입력·4자 이상(복성으로 읽음)·2자
  ["남궁민", null],
  ["선우하늘", null],
  ["선우", null],
  // 사용자가 띄어 써 경계를 정했다
  ["선 우진", null],
  ["선우 진", null],
  ["", null],
];

for (const [input, expected] of HINT_CASES) {
  test(`ambiguousCompoundSurname(${JSON.stringify(input)}) → ${expected}`, () => {
    assert.equal(ambiguousCompoundSurname(input), expected);
  });
}

// /search 부모 이름 칸(성 포함 전체 이름) → 백엔드 FatherSurname·FatherName (2026-10-28) — [입력, 성, 이름]
// 붙여 쓴 2자는 이름만(성 '민' + 이름 '호'로 자르지 않는다), 외자 부모는 띄어 쓴다
const PARENT_CASES = [
  ["김철수", "김", "철수"],
  ["이영희", "이", "영희"],
  [" 박지훈 ", "박", "지훈"],
  ["남궁서연", "남궁", "서연"],
  ["선우진", "선", "우진"],
  // 붙여 쓴 3자 복성 — 백엔드 Utils/ParentNameSplit(옛 /search 꼴 방어)과 같은 표(2026-10-28: 백엔드가 남 + 궁민·제 + 갈량으로 나눠 설명이 거짓이 됐다)
  ["남궁민", "남궁", "민"],
  ["제갈량", "제갈", "량"],
  ["황보라", "황", "보라"],
  ["김 철", "김", "철"],
  ["민호", "", "민호"],
  ["김철", "", "김철"],
  ["철", "", "철"],
  ["", "", ""],
];

for (const [input, surname, name] of PARENT_CASES) {
  test(`splitParentName(${JSON.stringify(input)}) → ${surname} + ${name}`, () => {
    assert.deepEqual(splitParentName(input), { surname, name });
  });
}

// 홈 Hero 한 칸 '부모 이름' → [아버지, 어머니]
const PAIR_CASES = [
  ["김민호 · 이수정", ["김민호", "이수정"]],
  ["김민호·이수정", ["김민호", "이수정"]],
  ["김민호, 이수정", ["김민호", "이수정"]],
  ["김민호 이수정", ["김민호", "이수정"]],
  ["김민호", ["김민호", ""]],
  ["김 민호", ["김 민호", ""]],
  ["", ["", ""]],
  // 가름표 없이 2자 낱말이 섞인 두 분(2026-11-27 hero-parent-name-split — 옛 규칙은 아버지 '지 + 호서윤'으로 합쳤다)
  ["지호 서윤", ["지호", "서윤"]],
  ["김지호 서윤", ["김지호", "서윤"]],
  ["지호 이서윤", ["지호", "이서윤"]],
  // 세 낱말·네 낱말 꼴 — 1자 낱말·복성 뒤 낱말은 그 사람의 이름
  ["김 철 이서윤", ["김 철", "이서윤"]],
  ["남궁 민 이서윤", ["남궁 민", "이서윤"]],
  ["김민호 이 수정", ["김민호", "이 수정"]],
  ["김 민호 이 수정", ["김 민호", "이 수정"]],
  // 한 분 — 복성 + 이름은 띄어 써도 한 분, 끝에 1자 낱말이 남는 오타 띄어쓰기는 예전처럼 통째로
  ["남궁 민호", ["남궁 민호", ""]],
  ["선우 진", ["선우 진", ""]],
  ["김민 호", ["김민 호", ""]],
  // 가름표 하나만 있고 한쪽이 비면 그 한 분
  ["김민호 ·", ["김민호", ""]],
  // 휴대폰 자판의 다른 가운뎃점 꼴과 기호도 가름표(2026-11-27 검토 — 'ㆍ'·'・'는 한 분으로, 띄어 쓴 'ㆍ'·'-'는 어머니 성씨가 기호가 됐다)
  ["김민호ㆍ이수정", ["김민호", "이수정"]],
  ["김민호・이수정", ["김민호", "이수정"]],
  ["김민호 ㆍ 이수정", ["김민호", "이수정"]],
  ["김민호 - 이수정", ["김민호", "이수정"]],
  ["김민호 ･ 이수정", ["김민호", "이수정"]],
  ["김민호‧이수정", ["김민호", "이수정"]],
  ["김민호 ∙ 이수정", ["김민호", "이수정"]],
  ["김민호⋅이수정", ["김민호", "이수정"]],
  ["김민호|이수정", ["김민호", "이수정"]],
  ["김민호; 이수정", ["김민호", "이수정"]],
  ["김민호、이수정", ["김민호", "이수정"]],
  ["김민호，이수정", ["김민호", "이수정"]],
  // 가름표 밖 기호·영문·숫자가 든 낱말은 성으로 묶지 않는다 — 통째로 한 분
  ["김민호 1 이수정", ["김민호 1 이수정", ""]],
  ["a 김민호", ["a 김민호", ""]],
];

for (const [input, expected] of PAIR_CASES) {
  test(`splitParentPair(${JSON.stringify(input)}) → ${expected.join(" / ")}`, () => {
    assert.deepEqual(splitParentPair(input), expected);
  });
}

// 두 분으로 가른 값이 /search 의 splitParentName 을 거쳐 어떤 성·이름이 되나 — 어머니 이름이 사라지지 않는다
test("'지호 서윤' → 아버지 이름 '지호'·어머니 이름 '서윤'(2자는 성을 자르지 않는다)", () => {
  const [father, mother] = splitParentPair("지호 서윤");
  assert.deepEqual(splitParentName(father), { surname: "", name: "지호" });
  assert.deepEqual(splitParentName(mother), { surname: "", name: "서윤" });
});

test("'김민호 ㆍ 이수정'·'김민호 - 이수정' → 어머니 성씨가 기호가 되지 않는다(이 + 수정)", () => {
  for (const input of ["김민호 ㆍ 이수정", "김민호 - 이수정", "김민호ㆍ이수정", "김민호・이수정"]) {
    const [father, mother] = splitParentPair(input);
    assert.deepEqual(splitParentName(father), { surname: "김", name: "민호" }, input);
    assert.deepEqual(splitParentName(mother), { surname: "이", name: "수정" }, input);
  }
});

test("'김 철 이서윤' → 아버지 김 + 철 · 어머니 이 + 서윤", () => {
  const [father, mother] = splitParentPair("김 철 이서윤");
  assert.deepEqual(splitParentName(father), { surname: "김", name: "철" });
  assert.deepEqual(splitParentName(mother), { surname: "이", name: "서윤" });
});

// ─── 한자로 넣은 이름(2026-12-03 — /evaluate 가 한글 소리로 읽는다, docs/plan-hanja-input-2026-11.md §28) ───
// 호환 한자·BMP 밖 글자는 String.fromCodePoint 로만 적는다(글자로 적으면 편집 도구의 NFC 가 통합 한자로 바꾼다)
import { COMPOUND_SURNAME_HANJA } from "../src/lib/name-split.ts";

const U = (...cps) => String.fromCodePoint(...cps);

/** [입력, 성, 이름] — 한자·섞인 입력 */
const HANJA_CASES = [
  ["金瑞潤", "金", "瑞潤"],
  ["南宮瑞潤", "南宮", "瑞潤"],
  ["南宮 瑞潤", "南宮", "瑞潤"],
  ["南宮瑞", "南宮", "瑞"],
  ["南宮", "南", "宮"], // 두 글자는 복성으로 읽지 않는다(이름이 없다)
  ["皇甫瑞", "皇甫", "瑞"], // 한자 복성은 3자도 복성(황보라처럼 1자 성으로 읽을 일이 없다)
  ["金 瑞潤", "金", "瑞潤"],
  ["김瑞潤", "김", "瑞潤"],
  ["金서윤", "金", "서윤"],
  [U(0x20000) + "瑞潤", U(0x20000), "瑞潤"], // 확장 B 글자 — 서로게이트 쌍을 가르지 않는다
  [U(0x20000) + " 瑞潤", U(0x20000), "瑞潤"], // 띄어 쓴 한 글자(코드포인트 하나)
  ["朴" + U(0xf90a) + "順", "朴", U(0xf90a) + "順"], // 호환 코드는 넣은 그대로(소리 힌트)
];

for (const [input, lastName, name] of HANJA_CASES) {
  test(`splitFullName — 한자 ${JSON.stringify(input)}`, () => {
    assert.deepEqual(splitFullName(input), { lastName, name });
  });
}

test("한자 복성 — 대표 한자 표(index.json surnames)의 두 글자 항목과 같고 COMPOUND_SURNAMES 와 같은 차례", () => {
  const index = JSON.parse(readFileSync(fileURLToPath(new URL("../public/data/hanja-pick/v1/index.json", import.meta.url)), "utf8"));
  assert.deepEqual(COMPOUND_SURNAME_HANJA, COMPOUND_SURNAMES.map((s) => index.surnames[s]));
  for (const h of COMPOUND_SURNAME_HANJA) assert.equal(h, h.normalize("NFC"), h);
});

test("호환 코드로 적힌 복성도 알아보고, 돌려주는 값은 넣은 코드포인트 그대로(諸 U+FA22 · 切 U+FA00)", () => {
  const zhuge = U(0xfa22) + "葛";
  assert.equal(zhuge.normalize("NFKC"), "諸葛");
  assert.deepEqual(splitFullName(zhuge + "亮"), { lastName: zhuge, name: "亮" });
  assert.deepEqual(splitFullName(zhuge + " 亮"), { lastName: zhuge, name: "亮" });
  const wangjeol = "網" + U(0xfa00);
  assert.deepEqual(splitFullName(wangjeol + "瑞潤"), { lastName: wangjeol, name: "瑞潤" });
});

test("한글 사례는 그대로 — 코드포인트 단위로 바꿔도 위 표(CASES)와 결과가 같다", () => {
  for (const [input, lastName, name] of CASES) assert.deepEqual(splitFullName(input), { lastName, name }, input);
});
