// 테스트 공용 헬퍼 — 앱 코드(sitemap.ts 등)를 '그 날짜(KST)에 빌드한' 것처럼 읽어 요약을 JSON 한 줄로 낸다.
// (*.test.mjs 가 아니라 따로 돌지 않는다.) 쓰는 법: node tests/app-at-build-date.mjs <YYYY-MM-DD>  (cwd = frontend)
//
// name-seo.ts 의 드립 게이트 날짜(BUILD_TODAY_KST)는 모듈을 읽을 때 한 번 정해지므로 날짜마다 새 프로세스로 돌린다 —
// tests/drip-resume-1214.test.mjs 가 자식 프로세스로 부른다. 앱 코드의 import 꼴을 node 가 읽게 하는 훅 둘:
// - '@/…' 경로 → src/…(확장자가 없으면 .ts) — tsconfig paths 와 같다
// - 앱 코드는 JSON 을 import attributes 없이 읽는다(Next 번들러 규칙) — 그런 JSON 은 'export default …' 모듈로 바꿔 읽는다
// 확장자 없는 상대 import 풀기는 tests/resolve-ts.mjs 와 같다.
import { registerHooks } from "node:module";
import { existsSync, readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const SRC = new URL("../src/", import.meta.url);

registerHooks({
  resolve(specifier, context, nextResolve) {
    if (specifier.startsWith("@/")) {
      const target = new URL(specifier.slice(2), SRC);
      return { url: existsSync(fileURLToPath(target)) ? target.href : `${target.href}.ts`, shortCircuit: true };
    }
    try {
      return nextResolve(specifier, context);
    } catch (err) {
      const relativeNoExt = /^\.\.?\//.test(specifier) && !/\.[cm]?[jt]sx?$/.test(specifier);
      if (err?.code === "ERR_MODULE_NOT_FOUND" && relativeNoExt && context.parentURL?.endsWith(".ts")) {
        return nextResolve(`${specifier}.ts`, context);
      }
      throw err;
    }
  },
  load(url, context, nextLoad) {
    if (url.startsWith("file:") && url.endsWith(".json") && !context.importAttributes?.type) {
      return { format: "module", source: `export default ${readFileSync(fileURLToPath(url), "utf8")};`, shortCircuit: true };
    }
    return nextLoad(url, context);
  },
});

const date = process.argv[2];
if (!/^\d{4}-\d{2}-\d{2}$/.test(date ?? "")) throw new Error(`날짜(YYYY-MM-DD)를 넘길 것: ${date}`);
process.env.NEXT_BUILD_DATE_KST = date; // name-seo.ts 를 읽기 전에 — next.config.ts 가 빌드에 넣는 값과 같은 자리
delete process.env.NEXT_PUBLIC_SITE_URL;

const { default: sitemap } = await import("../src/app/sitemap.ts");
const { getAllNames, getReadingPicks, NAME_PICK_READINGS } = await import("../src/lib/name-seo.ts");
const day = (d) => new Date(d).toISOString().slice(0, 10);
const entries = sitemap().map((e) => [decodeURIComponent(e.url), day(e.lastModified)]);
const picks = Object.fromEntries([...NAME_PICK_READINGS].map((r) => [r, getReadingPicks(r, 4)]));
console.log(JSON.stringify({ date, published: getAllNames().length, entries, picks }));
