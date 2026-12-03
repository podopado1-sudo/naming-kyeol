// 독음 역색인 저장소(lib/hanja-reading-store.ts) — `npm test`
//
// 2026-12-03 한자 이름 입력(docs/plan-hanja-input-2026-11.md §28). 저장소는 모듈 안에 한 벌이라 테스트는 **순서대로** 돌며 상태를 이어 쓴다.
// fetch 는 가짜로 바꿔 부른 주소를 적는다 — 받는 주소가 고정 주소 하나뿐(요청에 이름이 들어가지 않는다)인 것이 이 모듈의 계약이다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const RAW = JSON.parse(readFileSync(fileURLToPath(new URL("../public/data/hanja-reading/v1/readings.json", import.meta.url)), "utf8"));

const calls = [];
let respond = () => ({ reject: true });
globalThis.fetch = (url) => {
  calls.push(String(url));
  const plan = respond(String(url));
  if (plan instanceof Promise) return plan;
  if (plan.reject) return Promise.reject(new Error("offline"));
  return Promise.resolve({ ok: plan.status >= 200 && plan.status < 300, status: plan.status, json: async () => plan.body });
};

const { getReadingSnapshot, requestReadingTable } = await import("../src/lib/hanja-reading-store.ts");
const { HANJA_READING_FILE } = await import("../src/lib/hanja-name.ts");

test("처음에는 비어 있고 아무것도 받지 않았다", () => {
  assert.deepEqual(getReadingSnapshot(), { table: null, loading: false, failed: false });
  assert.deepEqual(calls, []);
});

test("받지 못하면 null · failed — 다시 부르면 다시 받는다(받는 동안 loading)", async () => {
  respond = () => ({ reject: true });
  const p = requestReadingTable();
  assert.equal(getReadingSnapshot().loading, true);
  assert.equal(await p, null);
  assert.deepEqual(getReadingSnapshot(), { table: null, loading: false, failed: true });
  respond = () => ({ status: 500 });
  assert.equal(await requestReadingTable(), null);
  respond = () => ({ status: 200, body: { version: 2 } });
  assert.equal(await requestReadingTable(), null, "꼴이 틀린 파일도 실패");
  assert.equal(getReadingSnapshot().failed, true);
  assert.equal(calls.length, 3);
});

test("동시에 부른 둘은 요청 하나 — 받은 뒤에는 다시 받지 않는다", async () => {
  calls.length = 0;
  respond = () => ({ status: 200, body: RAW });
  const [a, b] = await Promise.all([requestReadingTable(), requestReadingTable()]);
  assert.ok(a);
  assert.equal(a, b);
  assert.equal(calls.length, 1);
  assert.deepEqual(getReadingSnapshot(), { table: a, loading: false, failed: false });
  assert.deepEqual(a.readings.get("潤"), ["윤"]);
  assert.equal(await requestReadingTable(), a);
  assert.equal(calls.length, 1);
});

test("받는 주소는 고정 주소 하나뿐 — 원문에도 fetch 는 HANJA_READING_FILE 한 곳", () => {
  assert.ok(calls.every((url) => url === HANJA_READING_FILE));
  assert.equal(HANJA_READING_FILE, "/data/hanja-reading/v1/readings.json");
  const src = readFileSync(fileURLToPath(new URL("../src/lib/hanja-reading-store.ts", import.meta.url)), "utf8");
  const code = src.replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:])\/\/.*$/gm, "$1");
  assert.deepEqual([...code.matchAll(/\bfetch\(([^)]*)\)/g)].map((m) => m[1].trim()), ["HANJA_READING_FILE"]);
  assert.match(src, /^"use client";/);
  for (const re of [/console\./, /localStorage/, /sessionStorage/, /sendBeacon/]) assert.doesNotMatch(code, re);
});
