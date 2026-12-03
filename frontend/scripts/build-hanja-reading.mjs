// 한자 → 한글 소리 역색인(public/data/hanja-reading/v1/readings.json)을 만든다 — `npm run data:hanja-reading` (`-- --check` 는 대조만)
//
// 왜 있나(2026-12-03 한자 이름 입력 — 설계 tmp/handoff-2026-11-26/research/한자이름입력-설계-1126.md §2, 구현 기록 docs/plan-hanja-input-2026-11.md §28):
// /evaluate 이름 칸에 한자(金瑞潤)를 넣으면 화면이 한글 소리(김서윤)로 읽어 평가한다. 그 읽기에 쓰는 표다.
// 서버의 판정 API(/hanja/resolve)는 글자마다 요청이고 넣은 글자가 요청에 실리므로 쓰지 않는다 — 이 파일은 고정 주소 하나라
// 요청에 이름이 들어가지 않는다(처리방침 1항 범위 안).
//
// 입력(모두 커밋된 파일 — 손으로 고치지 않는다)
// - public/data/hanja-pick/v1/{음절}.json 489개: 서버 덤프(`dotnet run -- dump-hanja-pick`). (글자, 음절) 쌍 = 서버 HanjaInput.AcceptedSyllables
// - public/data/hanja-pick/v1/index.json 의 surnames: 성씨 → 기본으로 두는 한자(대표 한자 표). 뒤집어 한자 → 한글 성씨 후보로 싣는다
// - 저장소 루트 Unihan_Readings.txt 의 U+F900~FA0B kHangul: KS X 1001 호환 한자 코드가 뜻하는 소리(입력기로 '금' + 한자 키 → U+F90A).
//   그 소리가 통합 글자의 받는 음절 안에 있을 때만 싣는다(268개 중 264개)
//
// 꼴(한 줄 JSON, 끝 줄바꿈 없음 — core.autocrlf 저장소라 줄바꿈 바이트가 흔들리지 않게)
// {"version":1,"counts":{…},"syllables":{"가":"加可…"},"surnames":{"金":["김"],"李":["리","이"]},"compat":{"f90a":"금"}}
// - syllables: 음절(코드포인트 순) → 그 음절 파일의 글자를 **코드포인트 순으로** 이은 문자열. 음절 파일 안의 순서(먼저 보여 드리는 글자·
//   약자·불용 묶음)는 weak·대표 훈만 바꿔도 흔들리므로 따르지 않는다 — (글자, 음절) 쌍이 바뀔 때만 이 파일이 바뀐다.
// - 순수 Node(TS import 없음). 테스트(tests/hanja-reading-data.test.mjs)가 같은 입력에서 따로 다시 계산해 대조한다.
import { readFileSync, readdirSync, writeFileSync, mkdirSync, existsSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const FRONT = fileURLToPath(new URL("../", import.meta.url));
const ROOT = join(FRONT, "..");
const PICK_DIR = join(FRONT, "public", "data", "hanja-pick", "v1");
const OUT = join(FRONT, "public", "data", "hanja-reading", "v1", "readings.json");
const UNIHAN = join(ROOT, "Unihan_Readings.txt");

/** 호환 한자 가운데 KS X 1001 이 쓰는 구간(U+F900~FA0B) — 그 뒤(FA0C~)는 다른 출처의 호환 글자다 */
const COMPAT_FIRST = 0xf900;
const COMPAT_LAST = 0xfa0b;

const byCodePoint = (a, b) => {
  const x = [...a].map((c) => c.codePointAt(0));
  const y = [...b].map((c) => c.codePointAt(0));
  for (let i = 0; i < Math.min(x.length, y.length); i++) if (x[i] !== y[i]) return x[i] - y[i];
  return x.length - y.length;
};

export function buildReadings({ pickDir = PICK_DIR, unihanPath = UNIHAN } = {}) {
  const index = JSON.parse(readFileSync(join(pickDir, "index.json"), "utf8"));
  const files = readdirSync(pickDir).filter((f) => f !== "index.json" && f.endsWith(".json"));

  /** 음절 → 글자 목록 · 글자 → 받는 음절 */
  const bySyllable = new Map();
  const byChar = new Map();
  for (const f of files) {
    const data = JSON.parse(readFileSync(join(pickDir, f), "utf8"));
    const syllable = data.syllable;
    if (typeof syllable !== "string" || syllable.length !== 1) throw new Error(`음절이 아닌 파일: ${f}`);
    if (f !== `${syllable.charCodeAt(0).toString(16)}.json`) throw new Error(`파일 이름과 음절이 다르다: ${f}`);
    const chars = [];
    for (const h of data.hanja) {
      if ([...h.character].length !== 1) throw new Error(`한 글자가 아닌 줄: ${f} ${h.character}`);
      chars.push(h.character);
      if (!byChar.has(h.character)) byChar.set(h.character, []);
      byChar.get(h.character).push(syllable);
    }
    bySyllable.set(syllable, [...new Set(chars)].sort(byCodePoint));
  }

  const syllables = {};
  for (const s of [...bySyllable.keys()].sort(byCodePoint)) syllables[s] = bySyllable.get(s).join("");
  const pairs = [...bySyllable.values()].reduce((n, list) => n + list.length, 0);

  // 대표 한자 표를 뒤집는다 — 한자(1~2자) → 그 한자를 기본으로 두는 한글 성씨들(李 → 리·이)
  const reversed = new Map();
  for (const [hangul, hanja] of Object.entries(index.surnames)) {
    if (!reversed.has(hanja)) reversed.set(hanja, []);
    reversed.get(hanja).push(hangul);
  }
  const surnames = {};
  for (const hanja of [...reversed.keys()].sort(byCodePoint)) surnames[hanja] = reversed.get(hanja).sort(byCodePoint);

  // 호환 코드 → 소리. 통합 글자(정규형)가 그 소리를 받는 음절로 가질 때만
  const compat = {};
  const unihan = readFileSync(unihanPath, "utf8");
  for (const line of unihan.split(/\r?\n/)) {
    const m = /^U\+([0-9A-F]{4,5})\tkHangul\t(.+)$/.exec(line);
    if (!m) continue;
    const cp = parseInt(m[1], 16);
    if (cp < COMPAT_FIRST || cp > COMPAT_LAST) continue;
    const readings = m[2].trim().split(/\s+/).map((r) => r.split(":")[0]);
    if (readings.length !== 1) throw new Error(`호환 코드의 소리가 하나가 아니다: U+${m[1]}`);
    const unified = String.fromCodePoint(cp).normalize("NFKC");
    const accepted = byChar.get(unified);
    if (accepted && accepted.includes(readings[0])) compat[cp.toString(16)] = readings[0];
  }

  const out = {
    version: 1,
    counts: {
      characters: byChar.size,
      pairs,
      surnames: Object.keys(surnames).length,
      compat: Object.keys(compat).length,
    },
    syllables,
    surnames,
    compat,
  };
  return JSON.stringify(out);
}

function main() {
  const check = process.argv.includes("--check");
  const text = buildReadings();
  const current = existsSync(OUT) ? readFileSync(OUT, "utf8") : null;
  if (check) {
    if (current === text) {
      console.log(`readings.json 최신 (${Buffer.byteLength(text)}바이트)`);
      return;
    }
    console.error("readings.json 이 음절 파일·index.json·Unihan 과 다르다 — npm run data:hanja-reading 로 다시 만들 것");
    process.exitCode = 1;
    return;
  }
  mkdirSync(dirname(OUT), { recursive: true });
  writeFileSync(OUT, text, "utf8");
  console.log(`${current === text ? "바뀐 것 없음" : "썼다"}: ${OUT} (${Buffer.byteLength(text)}바이트)`);
}

if (process.argv[1] && resolve(fileURLToPath(import.meta.url)) === resolve(process.argv[1])) main();
