// 2026-12-28 한자 화면(우·유·예·아)의 '이름에 권하는 한자'와 이름 화면의 순위 기간·신고 건수·'다른 이름'.
// ① 독음 쪽 맨 위의 글자와 이름은 이름 사전의 조합 그대로다(화면이 '이 사이트의 추천'이라 말한다 — 출생신고 한자 통계라고 하지 않는다)
// ② 순위를 적는 자리마다 기간(2008~2019년)이 있다 ③ '다른 이름'은 같은 성별 먼저, 순위가 가까운 이름, 첫 음절·끝 음절
import "./resolve-ts.mjs";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { existsSync, readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

// 앱의 '@/…' 경로와 JSON import 를 node 가 읽게 한다(drip-resume-1214 와 같은 방식). 빌드 기준일을 못박아 날마다 결과가 바뀌지 않게
process.env.NEXT_BUILD_DATE_KST = "2026-12-28";
registerHooks({
  resolve(specifier, context, nextResolve) {
    if (!specifier.startsWith("@/")) return nextResolve(specifier, context);
    const base = new URL(`../src/${specifier.slice(2)}`, import.meta.url);
    const url = [base, new URL(`${base.href}.ts`)].find((u) => /\.\w+$/.test(u.pathname) && existsSync(u));
    return url.pathname.endsWith(".json")
      ? { url: url.href, format: "json", importAttributes: { type: "json" }, shortCircuit: true }
      : nextResolve(url.href, context);
  },
});
const { genderSplit, getAllNames, getName, getReadingPicks, getSiblingNames, NAME_PICK_READINGS, NAME_STATS_PERIOD } =
  await import("../src/lib/name-seo.ts");

const HANJA = JSON.parse(readFileSync(new URL("../src/data/hanja-seo.json", import.meta.url), "utf8"));
const src = (path) => readFileSync(new URL(`../src/${path}`, import.meta.url), "utf8").replace(/\r\n/g, "\n");
const flat = (path) => src(path).replace(/\s+/g, " ");

test("독음 쪽 맨 위 — 네 독음만, 글자마다 이름 예가 있고 이름은 되풀이하지 않는다", () => {
  assert.deepEqual([...NAME_PICK_READINGS], ["우", "유", "예", "아"]);
  for (const reading of NAME_PICK_READINGS) {
    const picks = getReadingPicks(reading, 4);
    assert.ok(picks.length >= 2 && picks.length <= 6, `${reading} ${picks.length}자`);
    const names = picks.flatMap((p) => p.names.map((n) => n.name));
    assert.equal(new Set(names).size, names.length, `${reading} 이름이 겹친다`);
    for (const { char, names } of picks) {
      const rec = (HANJA.chars ?? HANJA)[char];
      assert.ok(rec.r.includes(reading), `${char} 는 ${reading} 로 읽지 않는다`);
      assert.ok(!rec.nf, `${char} 는 이름에 피하는 글자`);
      assert.ok(!rec.wk, `${char} 는 뜻이 약한 글자`);
      assert.ok(rec.m && rec.s, `${char} 상세 쪽이 없다`);
      assert.ok(names.length >= 2, `${reading} ${char} 이름 예 ${names.length}`);
      for (const { name, combo } of names) {
        const r = getName(name);
        assert.ok(r && !r.pk, `${name} 은 공개되지 않았거나 순우리말 이름`);
        assert.ok(r.combos.some((c) => c.join("") === combo), `${name} ${combo} 는 이름 쪽에 없는 조합`);
        assert.equal([...name][[...combo].indexOf(char)], reading, `${name} ${combo} 의 ${char} 자리가 ${reading} 이 아니다`);
      }
    }
  }
  // 실리는 글자를 못박는다 — 화면이 '자주 고른 글자'라 하므로 드물게 고른 글자(祐·維·叡)가 끼면 안 된다
  assert.deepEqual(
    [...NAME_PICK_READINGS].map((r) => getReadingPicks(r, 4).map((p) => p.char).join("")),
    ["佑宇", "柔裕有", "禮藝譽", "娥雅亞"],
  );
});

test("독음 쪽 맨 위 — 주간 드립이 끝까지 열린 날에도 글자와 이름이 그대로고, 추천 엔진이 거르는 낱말 이름이 없다", () => {
  const r = spawnSync(process.execPath, ["tests/app-at-build-date.mjs", "2027-06-06"], {
    cwd: fileURLToPath(new URL("..", import.meta.url)),
    encoding: "utf8",
    maxBuffer: 64 * 1024 * 1024,
  });
  assert.equal(r.status, 0, r.stderr);
  const today = Object.fromEntries([...NAME_PICK_READINGS].map((reading) => [reading, getReadingPicks(reading, 4)]));
  assert.deepEqual(JSON.parse(r.stdout.trim().split("\n").at(-1)).picks, today);

  // 추천 결과에서 빼는 낱말 표 둘(서버) — 유래(由來)가 維 의 이름 예로 실렸던 것
  const cs = readFileSync(new URL("../../Application/Engines/Data/ForbiddenWordData.cs", import.meta.url), "utf8");
  const words = ["GeneratedEverydayNouns", "GeneratedNegativeOrKinshipWords"].flatMap((name) => {
    const from = cs.indexOf(`HashSet<string> ${name} `);
    assert.ok(from > 0, name);
    const body = cs.slice(from, cs.indexOf("};", from)).replace(/\/\/.*$/gm, "");
    return [...body.matchAll(/"([가-힣]+)"/g)].map((m) => m[1]);
  });
  assert.ok(words.length > 1000 && words.includes("유래"), `${words.length}`);
  const banned = new Set(words);
  const shown = Object.values(today).flatMap((picks) => picks.flatMap((p) => p.names.map((n) => n.name)));
  assert.deepEqual(shown.filter((n) => banned.has(n)), []);
});

test("독음 쪽 맨 위 — 추천이라 말하고 통계라 하지 않는다, 목록과 기존 문단은 그 아래 그대로", () => {
  const block = src("components/hanja/ReadingNamePicks.tsx");
  const shown = block.slice(block.indexOf("return (")).replace(/\s+/g, " ");
  assert.ok(shown.includes("이 사이트의 추천이며, 출생신고에 실제로 쓰인 한자 통계는 아닙니다."));
  assert.doesNotMatch(shown, /많이 쓰는|인기|검수|전문가|길한|흉한/);
  // 오행 옆에 아래 목록과 같은 등급 — '이견 있음' 글자의 오행을 단정하지 않는다
  assert.ok(shown.includes("<HanjaGradeBadge grade={record.g} vReasons={record.v_reasons} />"));
  const page = flat("app/hanja/[slug]/page.tsx");
  assert.match(page, /<\/h1> \{NAME_PICK_READINGS\.has\(reading\) && \( <> <ReadingNamePicks reading=\{reading\} \/>/);
  assert.ok(page.indexOf("<ReadingNamePicks") < page.indexOf("읽는 인명용 한자는 이 사전에"));
  assert.match(src("app/sitemap.ts"), /NAME_PICK_READINGS\.has\(reading\) \? new Date\("2026-12-28"\) : lastModified/);
});

test("순위를 적는 자리마다 기간이 있다 — 이름 쪽 배지·공유 카드·인덱스", () => {
  assert.equal(NAME_STATS_PERIOD, "2008~2019년");
  const page = flat("app/name/[slug]/page.tsx");
  assert.ok(page.includes("{NAME_STATS_PERIOD} 인기 {rec.rank.toLocaleString()}위"));
  assert.ok(page.includes("{NAME_STATS_PERIOD} 합산"));
  assert.ok(page.includes("{rec.t.toLocaleString()}건"));
  assert.ok(page.includes("2020년 이후에 태어난 아기는 들어 있지 않습니다."));
  // '관련 데이터 리포트'의 순위 문장(남아·여아 50위 안 96명)도
  assert.ok(page.includes("${NAME_STATS_PERIOD} 남자 이름 ${rec.rm}위입니다."));
  assert.ok(page.includes("${NAME_STATS_PERIOD} 여자 이름 ${rec.rf}위입니다."));
  assert.ok(src("app/name/[slug]/opengraph-image.tsx").includes("{`${NAME_STATS_PERIOD} 인기 ${rec.rank.toLocaleString()}위`}"));
  assert.ok(flat("app/name/page.tsx").includes("{NAME_STATS_PERIOD} 출생신고를 합산한 순위입니다."));
  // 남 + 여 = 전체 — 건수 줄의 세 수가 맞는다
  for (const name of getAllNames()) {
    const { m, f, t } = getName(name);
    assert.equal(m + f, t, name);
  }
});

test("건수와 비율이 어긋나 보이지 않는다 — 1건이라도 있는 쪽은 0%가 아니라 '1% 미만', 그때 다른 쪽은 '99% 이상'", () => {
  let rounded = 0;
  for (const name of getAllNames()) {
    const rec = getName(name);
    const { maleText, femaleText } = genderSplit(rec);
    for (const [n, text] of [[rec.m, maleText], [rec.f, femaleText]]) {
      assert.equal(text === "0%", n === 0, `${name} ${n}건 ${text}`);
      assert.equal(text === "100%", n === rec.t, `${name} ${n}/${rec.t} ${text}`);
      if (text === "1% 미만") rounded++;
    }
  }
  assert.ok(rounded > 300, `${rounded}`);
  const page = flat("app/name/[slug]/page.tsx");
  assert.ok(page.includes("남자 {maleText}</span>") && page.includes("여자 {femaleText}</span>"));
  assert.ok(page.includes('{gender === "male" ? maleText : femaleText})'));
});

test("공유 카드의 글자 — 서체 조각을 만드는 스크립트의 고정 문구에 기간이 있다(빠지면 다음에 다시 만들 때 네모로 찍힌다)", () => {
  const py = readFileSync(new URL("../../scripts/build_og_font.py", import.meta.url), "utf8");
  assert.ok(py.slice(py.indexOf("OG_LABELS = ("), py.indexOf("EXTRA_PUNCT")).includes(`${NAME_STATS_PERIOD} 인기 위`));
});

test("'다른 이름' — 같은 성별 먼저, 모자랄 때만 남녀 공용(표시), 두 묶음이 겹치지 않고 순위순", () => {
  const linked = new Map();
  const genderOf = new Map(getAllNames().map((n) => [n, genderSplit(getName(n)).gender]));
  const bySyllable = (at) => Map.groupBy(getAllNames(), (n) => n.at(at));
  const [byFirst, byLast] = [bySyllable(0), bySyllable(-1)];
  for (const name of getAllNames()) {
    const mine = genderOf.get(name);
    const { first, last } = getSiblingNames(name, 8);
    const all = [...first, ...last];
    assert.ok(first.length <= 8 && last.length <= 8);
    assert.equal(new Set(all.map((n) => n.name)).size, all.length, `${name} 겹침`);
    assert.ok(all.every((n) => n.name !== name));
    assert.ok(first.every((n) => n.name[0] === name[0]) && last.every((n) => n.name.at(-1) === name.at(-1)), name);
    for (const n of all) {
      linked.set(n.name, (linked.get(n.name) ?? 0) + 1);
      const g = genderOf.get(n.name);
      if (mine === "neutral") assert.equal(n.unisex, false);
      else {
        assert.ok(g === mine || g === "neutral", `${name}(${mine}) 에 ${n.name}(${g})`);
        assert.equal(n.unisex, g === "neutral", `${name} → ${n.name}`);
      }
    }
    // 같은 성별(공용 이름은 공용)을 먼저 채우고 모자랄 때만 나머지 — 공용을 섞거나 먼저 넣으면 여기서 어긋난다
    const placed = new Set(first.map((n) => n.name));
    for (const [group, pool] of [
      [first, byFirst.get(name[0])],
      [last, byLast.get(name.at(-1)).filter((n) => !placed.has(n))],
    ]) {
      const others = pool.filter((n) => n !== name);
      const same = others.filter((n) => genderOf.get(n) === mine).length;
      const usable = mine === "neutral" ? others.length : same + others.filter((n) => genderOf.get(n) === "neutral").length;
      assert.equal(group.filter((n) => genderOf.get(n.name) === mine).length, Math.min(8, same), `${name} 같은 성별`);
      assert.equal(group.length, Math.min(8, usable), `${name} 묶음 길이`);
    }
    for (const group of [first, last]) {
      const ranks = group.map((n) => getName(n.name).rank);
      assert.deepEqual(ranks, [...ranks].sort((a, b) => a - b), name);
    }
  }
  // 어느 이름 쪽에서도 이어지지 않는 이름(옛 규칙 2,521명) — 첫·끝 음절이 드문 이름 8명(앤드류·햇살 …)만 남는다
  const orphans = getAllNames().filter((n) => !linked.has(n));
  assert.ok(orphans.length <= 10, `${orphans.length}명: ${orphans.slice(0, 20)}`);
  // 인기 있는 공용 이름으로 오는 길 — 공용 이름끼리 잇지 않으면 하나로 줄었다
  for (const n of ["현서", "지율", "수현", "연우"]) assert.ok(linked.get(n) >= 5, `${n} ${linked.get(n)}`);
  assert.deepEqual(getSiblingNames("서준", 8).last.map((n) => n.name).slice(0, 3), ["민준", "예준", "하준"]);

  // 화면이 두 묶음을 모두 그리고, 제목의 성별과 '남녀 공용' 표시가 있다
  const page = flat("app/name/[slug]/page.tsx");
  assert.ok(page.includes("const siblings = getSiblingNames(name, 8);"));
  assert.ok(page.includes("names={siblings.first}") && page.includes("names={siblings.last}"));
  assert.ok(page.includes('const genderWord = gender === "male" ? "남자 " : gender === "female" ? "여자 " : "";'));
  // 이름과 표시 사이에 공백 글자 — 없으면 링크 글이 '이재남녀 공용'이 된다
  assert.match(page, /\{name\} \{unisex && \( <> \{" "\} <span className="[^"]*">남녀 공용<\/span>/);
});

test("추천 단추 — 하는 일을 그대로 말하고 이름의 성별을 들고 간다(쿼리 링크는 nofollow)", () => {
  const page = flat("app/name/[slug]/page.tsx");
  assert.ok(page.includes('const genderQuery = gender === "neutral" ? "" : `?gender=${gender}`;'));
  assert.ok(page.includes('href={`/search${genderQuery}`} rel={genderQuery ? "nofollow" : undefined}'));
  assert.ok(page.includes("내 성씨에 맞는 {genderWord}이름 추천받기"));
  assert.doesNotMatch(page, /> 비슷한 느낌 이름 추천받기/);
  assert.match(src("app/search/page.tsx"), /gender: g === "male" \|\| g === "female" \? g : "none"/);
});
