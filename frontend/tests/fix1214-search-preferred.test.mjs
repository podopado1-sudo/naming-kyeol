// /search 의 '용신 적용 중' 배너를 지운 것 고정(2026-12-14 버그 묶음 D) — `npm test`
//
// 옛 화면은 옛 링크의 ?preferredElement=(용신 오행)를 읽어 '용신 X 적용 중 — 해당 오행 한자를 포함한 이름이 상위에 표시돼요' 배너를 띄우고
// /smart 에 preferredFiveElement 로 보냈다. 그런데 서버 SmartRecommendationService 는 그 값을 한자 이름(standard) 탭에 넘기지 않아
// 결과가 하나도 달라지지 않았다 — 배너가 거짓이다(CLAUDE.md 알려진 이슈 '/smart 가 선호 오행을 넘기지 않는다', 넘길지는 사용자 결정).
// 그래서 배너를 지우고 그 값을 보내지도 읽지도 않는다. 옛 주소는 그대로 열린다(쓰이지 않는 쿼리일 뿐 — 요청을 시작하면 주소에서 함께 걷힌다).
// page.tsx 는 JSX 라 바로 import 하지 못한다 — 주석을 뺀 원문을 읽어 확인한다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync, statSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const SRC = fileURLToPath(new URL("../src/", import.meta.url));
// core.autocrlf 저장소라 작업 트리 파일은 CRLF 일 수 있다 — 줄 끝을 LF 로 맞춰 읽는다
const read = (rel) => readFileSync(join(SRC, rel), "utf8").replace(/\r\n/g, "\n");
/** 주석을 지운 소스 — 까닭을 적은 주석의 글자에 걸리지 않게(JSX 주석 {/* *\/} 포함) */
const code = (src) =>
  src
    .replace(/\{\/\*[\s\S]*?\*\/\}/g, "")
    .replace(/\/\*[\s\S]*?\*\//g, "")
    .replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

const PAGE = code(read("app/search/page.tsx"));

test("/search 에 '용신 적용 중' 배너가 없다", () => {
  assert.doesNotMatch(PAGE, /적용 중/);
  assert.doesNotMatch(PAGE, /해당 오행 한자를 포함한 이름이 상위에/);
  assert.doesNotMatch(PAGE, /용신/);
});

test("/search 는 ?preferredElement= 를 읽지 않고 /smart 에 preferredFiveElement 를 보내지 않는다", () => {
  assert.doesNotMatch(PAGE, /preferredElement/);
  assert.doesNotMatch(PAGE, /preferredFiveElement/);
  // 다른 요청 필드는 그대로(같은 객체에서 빠진 것이 하나뿐인지)
  assert.match(PAGE, /birthTime: birthTime \|\| undefined,\s*tone: tone,\s*includePureKorean,/);
});

test("배너 문구가 화면 소스 어디에도 남지 않는다", () => {
  const files = [];
  (function walk(dir) {
    for (const name of readdirSync(dir)) {
      const full = join(dir, name);
      if (statSync(full).isDirectory()) walk(full);
      else if (/\.(tsx?|mjs)$/.test(name)) files.push(full);
    }
  })(SRC);
  assert.ok(files.length > 50, `소스 파일 ${files.length}개만 찾음`);
  for (const file of files) {
    const src = code(readFileSync(file, "utf8").replace(/\r\n/g, "\n"));
    assert.doesNotMatch(src, /해당 오행 한자를 포함한 이름이 상위에/, file);
    assert.doesNotMatch(src, /\/search\?preferredElement=/, file);
  }
});

test("/ohaeng '다음 단계'는 /search 를 쿼리 없는 맨 경로로 건다(배너를 지운 까닭을 주석이 적는다)", () => {
  const raw = read("components/design/OhaengResult.tsx");
  assert.match(code(raw), /href="\/search"/);
  assert.match(raw, /2026-12-14 에 지웠고 \/search 는 이제 그 쿼리를 읽지 않는다/);
});
