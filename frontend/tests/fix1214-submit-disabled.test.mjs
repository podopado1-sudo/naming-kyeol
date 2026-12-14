// 제출 단추 두 번 누르기 막기 고정(2026-12-14 버그 묶음 C) — `npm test`
//
// components/design/Primitives.tsx 의 Button 은 disabled 를 받아 모양만 흐리게 하고 onClick 만 뗐다 — DOM 단추에는 disabled 가 없어,
// type="submit" 단추(/twin·/dual-name·/analysis·/ohaeng)는 '생성 중...'에도 눌리면 폼을 그대로 제출했다. 제출 처리기에도 loading 가드가 없는
// 화면은 같은 요청을 두 번 보냈다(분당 20회 리미터를 깎는다). 이제 DOM 단추에 disabled 를 달고, 제출 처리기 맨 앞에 if (loading) return; 을 둔다.
// 화면 파일은 JSX 라 바로 import 하지 못한다 — 주석을 뺀 원문으로 본다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

// core.autocrlf 저장소라 작업 트리 파일은 CRLF 일 수 있다 — 줄 끝을 LF 로 맞춰 읽는다
const read = (rel) =>
  readFileSync(fileURLToPath(new URL(`../src/${rel}`, import.meta.url)), "utf8").replace(/\r\n/g, "\n");
/** 주석을 지운 소스 — 까닭을 적은 주석의 글자에 걸리지 않게(JSX 주석 포함) */
const code = (src) =>
  src
    .replace(/\{\/\*[\s\S]*?\*\/\}/g, "")
    .replace(/\/\*[\s\S]*?\*\//g, "")
    .replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

test("Primitives Button 은 disabled 를 DOM 단추에 그대로 단다(누름 막기는 브라우저가 한다)", () => {
  const src = code(read("components/design/Primitives.tsx"));
  const start = src.indexOf("export function Button(");
  assert.ok(start >= 0, "Button 을 찾지 못했다");
  const body = src.slice(start, src.indexOf("\n}\n", start));
  assert.match(body, /<button\s+type=\{type\}\s+disabled=\{disabled\}/);
  // onClick 떼기는 받침으로 남는다(disabled 를 단 단추는 클릭 사건이 오지 않는다)
  assert.match(body, /onClick=\{disabled \? undefined : onClick\}/);
});

// 제출 단추가 type="submit" 이거나 폼 제출로 요청을 보내는 화면 — 처리기 맨 앞에서 기다리는 중이면 돌아간다
const SUBMIT_HANDLERS = [
  ["app/twin/page.tsx", "async function handleSubmit(e: FormEvent) {"],
  ["app/dual-name/page.tsx", "async function handleSubmit(e: FormEvent) {"],
  ["app/analysis/page.tsx", "async function handleSubmit(e: FormEvent) {"],
  ["app/ohaeng/OhaengClient.tsx", "function handleSubmit(e: FormEvent<HTMLFormElement>) {"],
  ["app/parent-based/page.tsx", "async function handleSubmit(e: React.FormEvent) {"],
  ["app/rare-surname/page.tsx", "async function handleSubmit(e: React.FormEvent) {"],
  ["app/company/CompanyForm.tsx", "async function handleSubmit(e: React.FormEvent) {"],
];

for (const [file, head] of SUBMIT_HANDLERS) {
  test(`${file}: 제출 처리기는 응답을 기다리는 동안 다시 보내지 않는다`, () => {
    const src = code(read(file));
    const start = src.indexOf(head);
    assert.ok(start >= 0, `${head} 를 찾지 못했다`);
    const opening = src.slice(start + head.length, start + head.length + 200);
    assert.match(opening, /^\s*e\.preventDefault\(\);\s*if \(loading\) return;/, `${file} 의 처리기 첫머리: ${opening}`);
  });
}

test("Primitives Button 을 제출 단추로 쓰는 화면은 기다리는 동안 disabled 를 넘긴다", () => {
  for (const file of ["app/twin/page.tsx", "app/dual-name/page.tsx", "app/analysis/page.tsx", "app/ohaeng/OhaengClient.tsx"]) {
    const src = code(read(file));
    const submit = src.match(/<Button\b[^>]*?type="submit"[^>]*>|<Button\b(?:(?!<\/Button>)[\s\S])*?type="submit"/);
    assert.ok(submit, `${file} 의 제출 단추를 찾지 못했다`);
    assert.match(submit[0], /disabled=\{loading\}/, `${file} 제출 단추: ${submit[0]}`);
  }
});
