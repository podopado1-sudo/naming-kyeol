// /required-char 0개 화면의 까닭 안내 — 2026-12-01 이름 품질 묶음 required.Q3. `npm test`
//
//   年(撚·碾·秊)만 넣고 끝 자리 → 본음 '년'이 든 이름은 모두 걸러져 0개인데, 화면은 '조건을 바꿔서 다시 시도해주세요'만 보였다.
//   서버 응답은 후보 배열뿐이라 화면이 표(TAIL_BLOCKED_HANJA)로 판정한다 — 표는 백엔드 테스트
//   RequiredCharQuality1201Tests.FrontendTailBlockedTable_MatchesEngine 가 사전 전체로 다시 세어 대조하고, 끝 자리 0개·첫 자리 결과·
//   글자 '연'을 함께 넣은 끝 자리 결과를 엔진으로 확인한다. 여기서는 문장·판정 조건·화면 배선을 본다.
// 표본 값은 지어낸 것이다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const { TAIL_BLOCKED_HANJA, requiredCharEmptyReason, requiredCharTailNotice } = await import(
  "../src/app/required-char/empty-reason.ts"
);

const read = (rel) => readFileSync(fileURLToPath(new URL(`../src/${rel}`, import.meta.url)), "utf8");

test("표 — 한자 한 글자(BMP) → 본음·첫 자리 꼴(한글 한 음절)", () => {
  const entries = Object.entries(TAIL_BLOCKED_HANJA);
  assert.ok(entries.length > 0);
  for (const [hanja, forms] of entries) {
    assert.equal([...hanja].length, 1, hanja);
    const cp = hanja.codePointAt(0);
    assert.ok(cp >= 0x3400 && cp <= 0xffff, `${hanja} — 화면이 보낼 수 있는 BMP 한자`);
    assert.match(forms.base, /^[가-힣]$/);
    assert.match(forms.lead, /^[가-힣]$/);
    assert.notEqual(forms.base, forms.lead, "첫 자리 꼴이 본음과 같으면 첫 자리도 0개라 이 안내가 맞지 않는다");
  }
  assert.deepEqual(TAIL_BLOCKED_HANJA["年"], { base: "년", lead: "연" });
});

test("0개 까닭 — 표의 항렬자를 끝 자리에 넣었을 때만", () => {
  assert.equal(
    requiredCharEmptyReason({ kind: "hanja", char: "年", position: "last" }, 0),
    "‘年’은 끝 자리에서 본음 ‘년’으로 읽혀요. ‘년’이 든 이름은 이 사이트가 만들지 않아 끝 자리 이름이 없어요 — " +
      "첫 글자로 두거나, 이름 추천(/search)에서 글자 ‘연’과 함께 넣어 주세요."
  );
  // 결과가 있거나, 다른 자리거나, 한글로 넣었거나, 표 밖 한자면 아는 까닭이 아니다(일반 문장)
  assert.equal(requiredCharEmptyReason({ kind: "hanja", char: "年", position: "last" }, 3), null);
  assert.equal(requiredCharEmptyReason({ kind: "hanja", char: "年", position: "first" }, 0), null);
  assert.equal(requiredCharEmptyReason({ kind: "hanja", char: "年", position: "any" }, 0), null);
  assert.equal(requiredCharEmptyReason({ kind: "hangul", char: "년", position: "last" }, 0), null);
  assert.equal(requiredCharEmptyReason({ kind: "hanja", char: "民", position: "last" }, 0), null);
  // Object 내장 이름이 표로 새지 않는다
  assert.equal(requiredCharEmptyReason({ kind: "hanja", char: "constructor", position: "last" }, 0), null);
  for (const hanja of Object.keys(TAIL_BLOCKED_HANJA)) {
    assert.match(requiredCharEmptyReason({ kind: "hanja", char: hanja, position: "last" }, 0), new RegExp(`^‘${hanja}’`));
  }
});

test("'어디든' 결과 위 안내 — 결과가 모두 첫 글자 이름일 때만", () => {
  assert.equal(
    requiredCharTailNotice({ kind: "hanja", char: "年", position: "any" }, ["first", "first"]),
    "‘年’은 끝 자리에서 본음 ‘년’으로 읽혀 첫 글자에 둔 이름만 골랐어요. 끝 자리에 두려면 이름 추천(/search)에서 글자 ‘연’과 함께 넣어 주세요."
  );
  // 끝 자리 이름이 하나라도 있으면 그 말은 거짓이다
  assert.equal(requiredCharTailNotice({ kind: "hanja", char: "年", position: "any" }, ["first", "last"]), null);
  assert.equal(requiredCharTailNotice({ kind: "hanja", char: "年", position: "any" }, []), null);
  assert.equal(requiredCharTailNotice({ kind: "hanja", char: "年", position: "first" }, ["first"]), null);
  assert.equal(requiredCharTailNotice({ kind: "hangul", char: "연", position: "any" }, ["first"]), null);
  assert.equal(requiredCharTailNotice({ kind: "hanja", char: "民", position: "any" }, ["first"]), null);
});

test("/required-char 화면 — 보낸 위치로 판정하고, 0개 화면은 까닭 문장이 있을 때만 그것과 /search 링크", () => {
  const src = read("app/required-char/page.tsx");
  assert.ok(src.includes('import { requiredCharEmptyReason, requiredCharTailNotice } from "./empty-reason";'));
  assert.ok(src.includes("const asked = { kind: req.kind, char: req.char, position };"));
  assert.ok(src.includes("position: asked.position,"), "요청과 판정이 같은 위치 값");
  assert.ok(src.includes("query.emptyReason = requiredCharEmptyReason(asked, list.length);"));
  assert.ok(src.includes("requiredCharTailNotice(asked, list.map((c) => c.position))"));
  assert.ok(src.includes('{result.query.emptyReason ?? "조건을 바꿔서 다시 시도해주세요"}'));
  assert.match(src, /\{result\.query\.emptyReason && \(\s*<Link href="\/search"/);
  // 응답을 기다리는 동안 바뀐 폼 값(position)을 판정에 쓰지 않는다 — 판정은 asked 만
  assert.doesNotMatch(src, /requiredCharEmptyReason\(\{/);
});
