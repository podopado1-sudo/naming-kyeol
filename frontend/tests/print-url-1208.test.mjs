// 인쇄 바닥글에 /evaluate 입력값(생년월일 등)이 든 주소가 찍히지 않게 — `npm test`
//
// 2026-12-08(인계 §3 5번 — 11/26 PDF 진단 (3), K5 남은 절반): 브라우저가 쪽마다 찍는 바닥글의 주소에 /evaluate?lastName=…&name=…&birthDate=… 가 그대로 실렸다.
//   ① globals.css 인쇄 @page 의 아래 여백 상자(@bottom-left 사이트 이름 · @bottom-right 쪽 번호) — Chrome 131+ 는 그 가장자리의 브라우저 바닥글을 찍지 않는다.
//      Chrome 158 printToPDF 로 확인: 상자 없음 = 바닥글에 주소·쪽 번호, 아래 상자만 = 아래 바닥글 없음·위 머리글(날짜·제목) 그대로.
//   ② lib/print-url.ts — 여백 상자를 모르는 브라우저용으로 인쇄하는 동안만 주소의 쿼리를 걷는다('PDF' 단추는 window.print() 전에 — Chrome 은
//      beforeprint 에서 바꾼 주소를 바닥글에 싣지 않았다, 같은 날 printToPDF 로 확인).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const { stripUrlForPrint, isRouterHistoryState } = await import("../src/lib/print-url.ts");

const ROOT = fileURLToPath(new URL("../", import.meta.url));
const read = (p) => readFileSync(ROOT + p, "utf8").replace(/\r\n/g, "\n");
const stripCssComments = (s) => s.replace(/\/\*[\s\S]*?\*\//g, "");

function matchBrace(s, open) {
  let depth = 0;
  for (let i = open; i < s.length; i++) {
    if (s[i] === "{") depth++;
    else if (s[i] === "}" && --depth === 0) return i;
  }
  throw new Error("중괄호 짝이 맞지 않는다");
}

function block(s, re) {
  const m = re.exec(s);
  assert.ok(m, `${re} 가 없다`);
  const open = m.index + m[0].length - 1;
  return s.slice(open + 1, matchBrace(s, open));
}

/** 주소창 흉내 — replaceState 가 location 을 바꾸고 기록한다 */
function fakeWindow(url, state) {
  const u = new URL(url, "https://namingkyeol.com");
  const calls = [];
  const location = { pathname: u.pathname, search: u.search, hash: u.hash };
  const history = {
    state,
    replaceState(data, _unused, next) {
      calls.push({ data, url: next });
      this.state = data;
      const n = new URL(next, "https://namingkyeol.com");
      location.pathname = n.pathname;
      location.search = n.search;
      location.hash = n.hash;
    },
  };
  return { history, location, calls, href: () => location.pathname + location.search + location.hash };
}

const NEXT_STATE = { __NA: true, __PRIVATE_NEXTJS_INTERNALS_TREE: { tree: 1 } };
const EVAL = "/evaluate?lastName=김&name=서윤&birthDate=2024-03-15&gender=female&hanja=瑞潤";

test("인쇄 @page — 아래 여백 상자 둘(사이트 이름·쪽 번호)이 있고 입력값을 싣지 않는다", () => {
  const css = stripCssComments(read("src/app/globals.css"));
  const print = block(css, /@media print\s*\{/g);
  const page = block(print, /@page\s*\{/g);
  const left = block(page, /@bottom-left\s*\{/g);
  const right = block(page, /@bottom-right\s*\{/g);
  assert.match(left, /content:\s*"이름의 결 · namingkyeol\.com"/);
  assert.match(right, /content:\s*counter\(page\)\s*" \/ "\s*counter\(pages\)/);
  // 주소·쿼리를 그리는 값(attr()·url())이 없다 — 고정 글자와 쪽 번호만
  assert.doesNotMatch(page, /attr\(|url\(|string\(/);
  // 위 가장자리 상자는 두지 않는다 — 브라우저 머리글(날짜·문서 제목 '{성명} 이름 평가')은 그대로 둔다
  assert.doesNotMatch(page, /@top-/);
  assert.match(page, /margin:\s*16mm/);
});

test("주소 걷기 — 쿼리·해시를 걷고, 되돌리면 원래 주소. Next 기록 표시(state)를 그대로 넘긴다", () => {
  const w = fakeWindow(EVAL + "#pick=瑞", NEXT_STATE);
  const original = w.href();
  const restore = stripUrlForPrint(w.history, w.location);
  assert.equal(typeof restore, "function");
  assert.equal(w.href(), "/evaluate");
  assert.equal(w.calls[0].data, NEXT_STATE, "라우터를 건드리지 않게 지금 state 를 그대로");
  restore();
  assert.equal(w.href(), original);
  assert.equal(w.calls[1].data, NEXT_STATE);
  restore(); // 두 번째 호출은 일하지 않는다
  assert.equal(w.calls.length, 2);
});

test("주소 걷기 — Next 기록 표시가 없으면 걷지 않는다(null state 는 라우터 복원 동작 → 빈 폼)", () => {
  for (const state of [null, undefined, {}, { other: 1 }, "x"]) {
    const w = fakeWindow(EVAL, state);
    assert.equal(stripUrlForPrint(w.history, w.location), null);
    assert.equal(w.calls.length, 0);
  }
  assert.equal(isRouterHistoryState({ _N: true }), true);
  assert.equal(isRouterHistoryState({ __NA: true }), true);
});

test("주소 걷기 — 걷을 쿼리·해시가 없으면 아무것도 하지 않는다", () => {
  const w = fakeWindow("/evaluate", NEXT_STATE);
  assert.equal(stripUrlForPrint(w.history, w.location), null);
  assert.equal(w.calls.length, 0);
});

test("주소 걷기 — 그사이 주소가 바뀌었으면(다른 평가·빈 폼) 되돌리지 않는다", () => {
  const w = fakeWindow(EVAL, NEXT_STATE);
  const restore = stripUrlForPrint(w.history, w.location);
  w.history.replaceState(NEXT_STATE, "", "/evaluate?lastName=이&name=하린");
  restore();
  assert.equal(w.href(), "/evaluate?lastName=%EC%9D%B4&name=%ED%95%98%EB%A6%B0");
  assert.equal(w.calls.length, 2);
});

test("결과 화면 — 'PDF' 단추는 window.print() 전에 걷고, beforeprint·afterprint·떠날 때를 함께 잇는다", () => {
  const src = read("src/app/evaluate/EvaluateResult.tsx");
  const onPdf = src.slice(src.indexOf("function onPdf()"));
  const body = onPdf.slice(0, onPdf.indexOf("\n  }\n"));
  const stripAt = body.indexOf("stripPrintUrl.current()");
  const printAt = body.indexOf("window.print()");
  assert.ok(stripAt >= 0 && printAt > stripAt, "window.print() 앞에서 걷는다(Chrome 은 인쇄를 시작할 때 주소를 잡는다)");
  for (const ev of ['"beforeprint", strip', '"afterprint", restore', '"pointerdown", restore', '"keydown", restore']) {
    assert.ok(src.includes(`addEventListener(${ev}`), ev);
  }
  assert.match(src, /stripUrlForPrint\(window\.history, window\.location\)/);
});
