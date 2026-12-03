// 한자 → 한글 소리 역색인(public/data/hanja-reading/v1/readings.json)의 낡음 검사 — `npm test`
//
// 2026-12-03 한자 이름 입력(docs/plan-hanja-input-2026-11.md §28). 커밋된 파일을 같은 입력(음절 파일 489개 · index.json surnames ·
// 저장소 루트 Unihan_Readings.txt)에서 **이 테스트가 따로** 다시 계산해 대조한다(스크립트 scripts/build-hanja-reading.mjs 를 부르지 않는다).
// 보는 것은 (글자, 음절) 쌍 집합·counts·surnames·compat 이다 — 음절 파일 안의 순서(weak·대표 훈만 바꿔도 흔들린다)는 보지 않는다.
// 실패하면: dump-hanja-pick 뒤 `npm run data:hanja-reading` 로 다시 만든다(쌍 집합이 바뀐 때만 파일이 바뀐다).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

import "./resolve-ts.mjs";

const FRONT = fileURLToPath(new URL("../", import.meta.url));
const ROOT = join(FRONT, "..");
const PICK = join(FRONT, "public", "data", "hanja-pick", "v1");
const FILE = join(FRONT, "public", "data", "hanja-reading", "v1", "readings.json");

const bytes = readFileSync(FILE);
const text = bytes.toString("utf8");
const data = JSON.parse(text);
const index = JSON.parse(readFileSync(join(PICK, "index.json"), "utf8"));

/** 음절 파일에서 따로 센 (글자, 음절) 쌍 — "글자\t음절" 집합 */
function pairsFromPickFiles() {
  const pairs = new Set();
  const syllables = [];
  for (const f of readdirSync(PICK)) {
    if (f === "index.json") continue;
    const file = JSON.parse(readFileSync(join(PICK, f), "utf8"));
    syllables.push(file.syllable);
    for (const h of file.hanja) pairs.add(`${h.character}\t${file.syllable}`);
  }
  return { pairs, syllables };
}

function pairsFromReadings(syllablesField) {
  const pairs = new Set();
  for (const [syllable, chars] of Object.entries(syllablesField)) for (const ch of chars) pairs.add(`${ch}\t${syllable}`);
  return pairs;
}

const cpCompare = (a, b) => {
  const x = [...a].map((c) => c.codePointAt(0));
  const y = [...b].map((c) => c.codePointAt(0));
  for (let i = 0; i < Math.min(x.length, y.length); i++) if (x[i] !== y[i]) return x[i] - y[i];
  return x.length - y.length;
};

test("파일 꼴 — 한 줄, BOM·끝 줄바꿈 없음, version 1, 키 차례 고정", () => {
  assert.notEqual(bytes[0], 0xef, "BOM");
  assert.ok(!text.includes("\n") && !text.includes("\r"), "한 줄");
  assert.equal(data.version, 1);
  assert.deepEqual(Object.keys(data), ["version", "counts", "syllables", "surnames", "compat"]);
  assert.deepEqual(Object.keys(data.counts), ["characters", "pairs", "surnames", "compat"]);
  // 음절은 코드포인트 순, 음절마다 글자도 코드포인트 순(음절 파일의 순서를 따르지 않는다 — weak·대표 훈이 바뀌어도 이 파일은 그대로)
  const keys = Object.keys(data.syllables);
  assert.deepEqual(keys, [...keys].sort(cpCompare));
  for (const [s, chars] of Object.entries(data.syllables)) {
    const list = [...chars];
    assert.deepEqual(list, [...list].sort(cpCompare), s);
    assert.equal(new Set(list).size, list.length, `${s} 글자 중복`);
  }
  assert.deepEqual(Object.keys(data.surnames), Object.keys(data.surnames).sort(cpCompare));
  const compatKeys = Object.keys(data.compat).map((k) => parseInt(k, 16));
  assert.deepEqual(compatKeys, [...compatKeys].sort((a, b) => a - b));
  for (const k of Object.keys(data.compat)) assert.match(k, /^f[9a][0-9a-f]{2}$/);
});

test("syllables — (글자, 음절) 쌍이 음절 파일 489개와 같다(글자 9,105 · 쌍 10,027 · 음절 489)", () => {
  const { pairs, syllables } = pairsFromPickFiles();
  const mine = pairsFromReadings(data.syllables);
  assert.equal(syllables.length, 489);
  assert.deepEqual(Object.keys(data.syllables).sort(), syllables.sort());
  assert.equal(mine.size, pairs.size);
  for (const p of pairs) assert.ok(mine.has(p), p);
  const chars = new Set([...pairs].map((p) => p.split("\t")[0]));
  assert.equal(data.counts.characters, chars.size);
  assert.equal(data.counts.pairs, pairs.size);
  // 화면에 쓰는 숫자의 기준(index.json)과 같다
  assert.equal(data.counts.characters, index.counts.characters);
  assert.equal(data.counts.pairs, index.counts.pairs);
  assert.equal(data.counts.characters, 9105);
  assert.equal(data.counts.pairs, 10027);
});

test("surnames — index.json 대표 한자 표를 뒤집은 것(한자 151개, 두 표기 10개)", () => {
  const reversed = new Map();
  for (const [hangul, hanja] of Object.entries(index.surnames)) {
    if (!reversed.has(hanja)) reversed.set(hanja, []);
    reversed.get(hanja).push(hangul);
  }
  assert.equal(Object.keys(data.surnames).length, reversed.size);
  for (const [hanja, list] of reversed) assert.deepEqual(data.surnames[hanja], [...list].sort(cpCompare), hanja);
  assert.equal(data.counts.surnames, 151);
  const two = Object.entries(data.surnames).filter(([, v]) => v.length > 1).map(([k]) => k).sort(cpCompare);
  // 羅 盧 雷 梁 呂 廉 龍 柳 李 林
  assert.equal(two.length, 10);
  for (const h of ["羅", "盧", "雷", "梁", "呂", "廉", "龍", "柳", "李", "林"]) assert.ok(two.includes(h), h);
  // 표의 한글은 늘 그 한자가 받는 음절이다 — 표로 읽은 성씨는 서버가 받는다
  const { pairs } = pairsFromPickFiles();
  for (const [hanja, list] of Object.entries(data.surnames)) {
    for (const hangul of list) {
      const chars = [...hanja];
      assert.equal(chars.length, hangul.length, hanja);
      chars.forEach((c, i) => assert.ok(pairs.has(`${c}\t${hangul[i]}`), `${hanja} ${hangul}`));
    }
  }
});

test("compat — Unihan kHangul(U+F900~FA0B 268개) 가운데 통합 글자가 받는 음절 안의 소리 264개, 빠지는 넷은 F95D·F95F·F960·F962", () => {
  const { pairs } = pairsFromPickFiles();
  const unihan = readFileSync(join(ROOT, "Unihan_Readings.txt"), "utf8");
  const all = [];
  for (const line of unihan.split(/\r?\n/)) {
    const m = /^U\+(F[9A][0-9A-F]{2})\tkHangul\t(.+)$/.exec(line);
    if (!m) continue;
    const cp = parseInt(m[1], 16);
    if (cp > 0xfa0b) continue;
    all.push({ cp, reading: m[2].trim().split(":")[0] });
  }
  assert.equal(all.length, 268);
  const expected = {};
  const dropped = [];
  for (const { cp, reading } of all) {
    const unified = String.fromCodePoint(cp).normalize("NFKC");
    if (pairs.has(`${unified}\t${reading}`)) expected[cp.toString(16)] = reading;
    else dropped.push(cp.toString(16));
  }
  assert.deepEqual(data.compat, expected);
  assert.equal(data.counts.compat, 264);
  assert.deepEqual(dropped, ["f95d", "f95f", "f960", "f962"]);
  // 손 사례(Unihan 원문과 같다) — 金 U+F90A 금, 李 U+F9E1 이, 蓮 U+F999 연, 樂 U+F95C 락, 林 U+F9F4 임
  assert.deepEqual(
    [0xf90a, 0xf9e1, 0xf999, 0xf95c, 0xf9f4].map((cp) => data.compat[cp.toString(16)]),
    ["금", "이", "연", "락", "임"]
  );
});

test("parseReadingTable 이 커밋된 파일을 읽고, 꼴이 틀린 입력은 null", async () => {
  const { parseReadingTable } = await import("../src/lib/hanja-name.ts");
  const table = parseReadingTable(data);
  assert.ok(table);
  assert.equal(table.readings.size, 9105);
  assert.deepEqual(table.readings.get("金"), ["금", "김"]);
  assert.deepEqual(table.surnames.get("李"), ["리", "이"]);
  assert.equal(table.compat.get(0xf90a), "금");
  for (const bad of [null, 1, "x", {}, { ...data, version: 2 }, { ...data, syllables: null }, { ...data, surnames: { 金: "김" } }, { ...data, compat: { zz: "금" } }, { ...data, syllables: { ab: "金" } }]) {
    assert.equal(parseReadingTable(bad), null, JSON.stringify(bad)?.slice(0, 40));
  }
});

test("스크립트가 지금 입력으로 만든 것과 커밋된 파일이 바이트까지 같다(--check 와 같은 판정)", async () => {
  const { buildReadings } = await import("../scripts/build-hanja-reading.mjs");
  assert.equal(buildReadings(), text);
});
