// 결과지 풀이 문장 — `npm test`
//
// 2026-12-08 인계 §3 5번 '결과지 풀이 보강'(11/26 PDF 진단 (2) '정상 결과도 숫자와 짧은 꼬리표뿐'):
//   서버가 미학·조화 표의 행마다 '왜 이 점수인지' 한두 문장을 준다(aesthetic.explain · harmony.explain — Application/Engines/Utils/ScoreExplain.cs,
//   숫자 = 그 행의 점수는 백엔드 Tests/ScoreExplain1208Tests 가 격자로 대조). 화면은 막대 아래 줄 전체 폭에 그대로 그린다(인쇄에도 찍힌다).
// 여기서는 ① 타입의 키가 서버 DTO 의 속성과 같은지(C# 원문을 읽어 camelCase 로 대조) ② 표의 행마다 맞는 키를 넘기는지
// ③ ScoreBar 가 문장을 줄 전체 폭에 그리고 접힌 모바일에서 막대 줄과 겹치지 않는지를 원문으로 본다.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const ROOT = fileURLToPath(new URL("../", import.meta.url));
const read = (...p) => readFileSync(join(ROOT, ...p), "utf8").replace(/\r\n/g, "\n");

const DTO = read("..", "Application", "DTOs", "NameEvaluationResultDto.cs");
const TYPES = read("src", "lib", "types.ts");
const RESULT = read("src", "app", "evaluate", "EvaluateResult.tsx");
const PRIMS = read("src", "components", "design", "EvalPrimitives.tsx");

function csProps(className) {
  const m = DTO.match(new RegExp(`public class ${className}\\s*\\{([\\s\\S]*?)\\n\\}`));
  assert.ok(m, `${className} 이 DTO 파일에 있다`);
  return [...m[1].matchAll(/public string\? (\w+) \{ get; set; \}/g)].map((x) => x[1][0].toLowerCase() + x[1].slice(1));
}

function tsKeys(name) {
  const m = TYPES.match(new RegExp(`export interface ${name} \\{([\\s\\S]*?)\\n\\}`));
  assert.ok(m, `${name} 이 types.ts 에 있다`);
  return [...m[1].matchAll(/^\s+(\w+)\?: string \| null;/gm)].map((x) => x[1]);
}

test("풀이 타입의 키 = 서버 DTO 속성(camelCase)", () => {
  assert.equal(csProps("AestheticExplainDto").length, 7); // 발음·리듬·음절·세대 중립·의미·톤·감점
  assert.equal(csProps("HarmonyExplainDto").length, 5);
  assert.deepEqual(tsKeys("AestheticExplain").sort(), csProps("AestheticExplainDto").sort());
  assert.deepEqual(tsKeys("HarmonyExplain").sort(), csProps("HarmonyExplainDto").sort());
  assert.match(DTO, /public AestheticExplainDto Explain \{ get; set; \} = new\(\);/);
  assert.match(DTO, /public HarmonyExplainDto Explain \{ get; set; \} = new\(\);/);
  // 옛 백엔드 응답에는 없다 — 선택 필드
  assert.match(TYPES, /explain\?: AestheticExplain;/);
  assert.match(TYPES, /explain\?: HarmonyExplain;/);
});

test("표의 행마다 같은 이름의 풀이를 넘긴다", () => {
  const aesthetic = {
    발음: "pronunciation",
    리듬: "rhythm",
    음절: "syllable",
    "세대 중립": "neutrality",
    의미: "meaning",
    "톤 보너스": "tone",
    감점: "penalty",
  };
  for (const [label, key] of Object.entries(aesthetic)) {
    const row = RESULT.match(new RegExp(`\\{ label: "${label}",[^\\n]*\\}`));
    assert.ok(row, `미학 행 ${label}`);
    assert.match(row[0], new RegExp(`detail: ax\\?\\.${key} \\}`), `미학 행 ${label} → explain.${key}`);
  }
  const harmony = {
    "자원오행 보완": "fiveElement",
    "획수 조화": "resourceElement",
    음양: "yinYang",
    발음오행: "pronunciationElement",
    "전통 81수리\\(참고\\)": "suriSagyeok",
  };
  for (const [label, key] of Object.entries(harmony)) {
    const row = RESULT.match(new RegExp(`\\{ label: "${label}",[^\\n]*\\}`));
    assert.ok(row, `조화 행 ${label}`);
    assert.match(row[0], new RegExp(`detail: hx\\?\\.${key} \\}`), `조화 행 ${label} → explain.${key}`);
  }
  assert.match(RESULT, /const ax = data\.aesthetic\.explain;/);
  assert.match(RESULT, /const hx = data\.harmony\.explain;/);
});

test("ScoreBar 는 풀이를 줄 전체 폭에 그리고, 줄 자리는 정하지 않는다(접힌 모바일의 막대 줄과 겹치지 않게)", () => {
  const p = PRIMS.match(/<p\s+className="eval-score-bar__detail"[\s\S]*?<\/p>/);
  assert.ok(p, "eval-score-bar__detail 문단");
  assert.match(p[0], /gridColumn: "1 \/ -1"/);
  assert.doesNotMatch(p[0], /gridRow/);
  assert.match(p[0], /\{detail\}/);
  // 막대는 접힌 모바일에서 둘째 줄 고정 — 풀이는 자동 배치로 셋째 줄(막대를 숨긴 가감 행은 둘째 줄)
  assert.match(PRIMS, /\.eval-score-bar__track \{ grid-column: 1 \/ -1; grid-row: 2; \}/);
  assert.doesNotMatch(PRIMS, /eval-score-bar__detail \{[^}]*grid-row/);
  // 표의 행 타입이 detail 을 받는다
  assert.match(PRIMS, /rows: \{ label: string; value: number; max: number; bonus\?: boolean; detail\?: string \| null \}\[\];/);
  // 상호 카드처럼 detail 을 주지 않는 곳은 예전 그대로(문단 없음)
  assert.match(PRIMS, /\{detail && \(/);
});
