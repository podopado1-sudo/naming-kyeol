// 2026-12-14 사용자 결정('다시 시작해') — /name 주간 드립을 pa 그대로 2026-12-27 부터 다시 연다(10/28 정지 · 11/23 '재요청 결과까지 미룸'을 바꿈).
// 재개 전에 고친 둘과, 실제 데이터로 본 드립 일정을 고정한다:
// ① sitemap 의 /name 인덱스 lastmod = 가장 최근에 열린 코호트의 개방일(이름 쪽 틀이 그 뒤에 바뀌었으면 그날) — 옛 코드는 공통 날짜(2026-09-03)에 머물러, 코호트마다 바뀌는
//    '새로 실린 이름' 쪽이 크롤러에게는 바뀌지 않은 쪽이었다. 그 날짜로 빌드한 사이트맵을 자식 프로세스로 만들어 본다(tests/app-at-build-date.mjs).
// ② next.config.ts 기준일 — 로컬 빌드는 셸 NEXT_BUILD_DATE_KST 로 고정할 수 있고(전후 빌드 비교가 일요일을 걸칠 때), Vercel 빌드(VERCEL)는 늘 오늘,
//    달력에 없는 값이면 빌드가 멈춘다. 옛 코드는 셸 값을 덮어써 문서의 'NEXT_BUILD_DATE_KST=… npx next build' 가 날짜를 고정하지 못했다.
// ③ 실제 name-seo.json 의 남은 개방일은 모두 일요일이고, 마지막 실제 스탬프(2026-11-22)에서 일요일마다 도는 게이트(정시·늦은 실행 — 실제 실행은
//    00:29Z~08:45Z 에 돌았다)가 코호트를 하나씩 그 주에 연다 — 빈 스탬프 없음. 게이트 규칙 자체는 tests/fix1127-infra.test.mjs.
import { test } from "node:test";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { readFileSync } from "node:fs";
import { fileURLToPath, pathToFileURL } from "node:url";

const FRONTEND = fileURLToPath(new URL("..", import.meta.url));
const REPO = fileURLToPath(new URL("../..", import.meta.url));
const NAME_SEO = JSON.parse(readFileSync(new URL("../src/data/name-seo.json", import.meta.url), "utf8"));
const { decideDripStamp, publishDates } = await import(pathToFileURL(`${REPO}scripts/drip-gate.mjs`).href);

/** 마지막 실제 스탬프(frontend/drip-stamp.txt — 2026-11-22 일 09:29 KST). 재개 첫 코호트 = 그 뒤 첫 개방일 */
const LAST_STAMP = "2026-11-22T00:29:28Z";
const DATES = publishDates(NAME_SEO);
const FUTURE = DATES.filter((d) => d > LAST_STAMP.slice(0, 10));
const RESUME = FUTURE[0];
/** 이름 쪽 전부가 함께 바뀐 날(sitemap.ts namePagesChanged) — 그날까지 열린 이름과 인덱스의 lastmod 는 이 날짜다 */
const PAGES_CHANGED = /const namePagesChanged = new Date\("(\d{4}-\d{2}-\d{2})"\)/.exec(
  readFileSync(new URL("../src/app/sitemap.ts", import.meta.url), "utf8"),
)[1];
const dayBefore = (d) => new Date(Date.parse(`${d}T00:00:00Z`) - 864e5).toISOString().slice(0, 10);
const publishedOn = (date) => Object.values(NAME_SEO.names).filter((r) => !r.pa || r.pa <= date).length;
const kstToday = () => new Date(Date.now() + 9 * 3600 * 1000).toISOString().slice(0, 10);

function appAt(date) {
  const r = spawnSync(process.execPath, ["tests/app-at-build-date.mjs", date], { cwd: FRONTEND, encoding: "utf8", maxBuffer: 64 * 1024 * 1024 });
  assert.equal(r.status, 0, r.stderr);
  return JSON.parse(r.stdout.trim().split("\n").at(-1));
}

test("재개 첫 코호트는 2026-12-27 — 지금 데이터의 남은 개방일(10/28 에 +8주 옮긴 22개)", () => {
  assert.equal(RESUME, "2026-12-27");
  assert.equal(FUTURE.length, 22);
  assert.equal(FUTURE.at(-1), "2027-05-23");
});

test("① 사이트맵 — 코호트가 열리는 날 빌드하면 /name 인덱스 lastmod 가 그 개방일로 오르고, 그 코호트 이름이 개방일 lastmod 로 실린다", () => {
  // 이름 쪽 틀이 바뀐 날보다 뒤에 열리는 첫 코호트로 본다(그 앞 코호트의 lastmod 는 틀이 바뀐 날)
  const OPEN = FUTURE.find((d) => d > PAGES_CHANGED);
  const before = appAt(dayBefore(OPEN));
  const after = appAt(OPEN);
  assert.equal(before.published, publishedOn(dayBefore(OPEN)));
  assert.equal(after.published, publishedOn(OPEN));
  const cohort = Object.entries(NAME_SEO.names).filter(([, r]) => r.pa === OPEN).map(([n]) => n).sort();
  assert.ok(cohort.length > 0);
  assert.equal(after.published - before.published, cohort.length);

  const idx = (s) => new Map(s.entries);
  const b = idx(before), a = idx(after);
  const nameIndex = "https://namingkyeol.com/name";
  const lastOpenedBefore = DATES.filter((d) => d <= dayBefore(OPEN)).at(-1);
  assert.equal(b.get(nameIndex), lastOpenedBefore > PAGES_CHANGED ? lastOpenedBefore : PAGES_CHANGED);
  assert.equal(a.get(nameIndex), OPEN);
  // 이름 쪽은 틀이 바뀐 날보다 앞선 날짜를 말하지 않는다
  for (const [u, d] of b) if (u.startsWith(`${nameIndex}/`)) assert.ok(d >= PAGES_CHANGED, `${u} ${d}`);

  // 새로 든 주소 = 그 코호트 이름(lastmod = 개방일), 나머지 주소·날짜는 /name 인덱스 하나만 빼고 그대로
  const added = [...a.keys()].filter((u) => !b.has(u)).sort();
  assert.deepEqual(added, cohort.map((n) => `${nameIndex}/${n}`));
  for (const u of added) assert.equal(a.get(u), OPEN, u);
  for (const [u, d] of b) if (u !== nameIndex) assert.equal(a.get(u), d, u);
});

test("① 사이트맵 — 마지막 코호트(2027-05-23) 뒤에도 /name 인덱스 lastmod 는 마지막 개방일, 전 이름이 실린다", () => {
  const end = appAt("2027-06-06");
  assert.equal(end.published, Object.keys(NAME_SEO.names).length);
  assert.equal(new Map(end.entries).get("https://namingkyeol.com/name"), DATES.at(-1));
});

test("② next.config.ts — 로컬 빌드는 셸 NEXT_BUILD_DATE_KST 로 날짜를 고정하고, Vercel 빌드는 늘 오늘(KST), 달력에 없는 값이면 멈춘다", () => {
  const configDate = (extraEnv) => {
    const env = { ...process.env, ...extraEnv };
    delete env.VERCEL;
    delete env.NEXT_BUILD_DATE_KST;
    Object.assign(env, extraEnv);
    for (const [k, v] of Object.entries(env)) if (v === undefined) delete env[k];
    const code = 'import("./next.config.ts").then((m) => console.log("DATE=" + m.default.env.NEXT_BUILD_DATE_KST), (e) => { console.log("ERR=" + e.message); process.exitCode = 3; })';
    const r = spawnSync(process.execPath, ["-e", code], { cwd: FRONTEND, encoding: "utf8", env });
    const line = r.stdout.trim().split("\n").at(-1) ?? "";
    return { status: r.status, out: line, stderr: r.stderr };
  };
  const todayBefore = kstToday();
  const unset = configDate({});
  const onVercel = configDate({ VERCEL: "1", NEXT_BUILD_DATE_KST: "2026-12-27" });
  const todayAfter = kstToday();
  for (const r of [unset, onVercel]) assert.ok([`DATE=${todayBefore}`, `DATE=${todayAfter}`].includes(r.out), `${r.out} ${r.stderr}`);
  assert.equal(configDate({ NEXT_BUILD_DATE_KST: "2026-12-27" }).out, "DATE=2026-12-27");
  assert.equal(configDate({ NEXT_BUILD_DATE_KST: " 2027-05-23 " }).out, "DATE=2027-05-23");
  for (const bad of ["2026-02-30", "2026-13-01", "12/27", "garbage"]) {
    const r = configDate({ NEXT_BUILD_DATE_KST: bad });
    assert.equal(r.status, 3, bad);
    assert.match(r.out, /^ERR=NEXT_BUILD_DATE_KST 는 달력에 있는 YYYY-MM-DD 날짜여야 합니다/, bad);
  }
});

test("③ 남은 개방일은 모두 일요일 — 일요일마다 도는 게이트(정시 토 20:23Z · 늦은 실행 일 08:45Z · 일 14:59Z)가 코호트를 하나씩 그 주에 연다", () => {
  for (const d of FUTURE) assert.equal(new Date(`${d}T00:00:00Z`).getUTCDay(), 0, `${d} 는 일요일이 아니다`);
  const lastSunday = Date.parse(`${FUTURE.at(-1)}T00:00:00Z`);
  for (const [hour, minute, dayShift] of [[20, 23, -1], [8, 45, 0], [14, 59, 0]]) {
    let stamp = `${LAST_STAMP}\n`;
    const opened = [];
    // 마지막 스탬프 다음 일요일(정지 기간 11/29~12/20 포함)부터 마지막 코호트 2주 뒤까지
    for (let sunday = Date.parse(`${LAST_STAMP.slice(0, 10)}T00:00:00Z`) + 7 * 864e5; sunday <= lastSunday + 14 * 864e5; sunday += 7 * 864e5) {
      const s = new Date(sunday);
      assert.equal(s.getUTCDay(), 0);
      const nowMs = Date.UTC(s.getUTCFullYear(), s.getUTCMonth(), s.getUTCDate() + dayShift, hour, minute);
      const r = decideDripStamp({ publishDates: DATES, stampText: stamp, nowMs });
      const sundayKst = s.toISOString().slice(0, 10);
      if (FUTURE.includes(sundayKst)) {
        assert.equal(r.stamp, true, `${sundayKst} ${hour}:${minute}Z — ${r.reason}`);
        assert.deepEqual(r.opening, [sundayKst]);
        opened.push(sundayKst);
        stamp = `${new Date(nowMs).toISOString().replace(/\.\d{3}Z$/, "Z")}\n`;
      } else {
        assert.equal(r.stamp, false, `${sundayKst} 빈 스탬프 — ${r.reason}`);
      }
    }
    assert.deepEqual(opened, FUTURE, `${hour}:${minute}Z`);
  }
});
