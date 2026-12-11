// 2026-12-02 사용자 결정 1('추천대로') — /rare-surname 순서에 성씨 소리를 섞었다(RareSurnameEngine.RankKey = 종합 × 0.9 + 성씨 맞닿음 × 0.1) — `npm test`
//
// 고정하는 것: 순서를 말하는 화면 문장이 모두 새 순서를 말한다.
//  - 결과 머리말(SmartResultRare — 새 응답 갈래)이 11/27 의 '종합 점수 순으로 놓았어요'로 남아 같은 화면의 고려사항('…조금 더해 줄 세웠어요')과
//    다른 말을 했다(반박 검토 must — 12/02 덤프 174호출 중 152호출의 상위 10 에서 아래 카드의 종합 점수가 위 카드보다 높다).
//  - 입력 안내·고려사항·전략 설명·결과 머리말이 같은 말('종합 점수에 … 조금 더해 줄 세웠어요')을 하고, 엔진 원문에 그 순서 열쇠가 있다.
//  - 2026-12-08 결정 11-6: 네 문장이 모두 '1~3위에는 출생신고 30명 이상인 이름을 먼저'를 말하고, 그 숫자 둘이 엔진 상수(TopSlotCount 3·TopSlotMinBirths 30)와 같다.
//  - 화면은 응답 순서를 다시 줄 세우지 않는다(Top Pick = 응답 첫 후보) — 문장이 말하는 순서가 서버 순서다.
// 소스 문자열 검사다(주석은 빼고 본다 — 옛 꼴을 적은 주석이 남아 있다).
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const SRC = path.join(HERE, "..", "src");
const read = (rel) => readFileSync(path.join(SRC, rel), "utf8").replace(/\r\n/g, "\n");
const fromRepo = (rel) => readFileSync(path.join(HERE, "..", "..", rel), "utf8").replace(/\r\n/g, "\n");
const stripComments = (s) =>
  s.replace(/\{\/\*[\s\S]*?\*\/\}/g, "").replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'`])\/\/.*$/gm, "$1");

const RARE_PAGE = "app/rare-surname/page.tsx";
const RARE_RESULT = "components/design/SmartResultRare.tsx";

test("/rare-surname 결과 머리말 — 새 응답(종합 점수 있음)은 종합 점수에 성씨 소리를 조금 더한 순서를 말하고, 옛 응답 문장은 그대로", () => {
  const code = stripComments(read(RARE_RESULT));
  assert.match(
    code,
    /data\.topPick\?\.finalScore != null\s*\?\s*"성씨와 이어지는 소리로 두 글자 이름을 고르고, 출생일을 반영한 종합 점수에 그 소리를 조금 더해 줄 세웠어요\. 1~3위에는 출생신고가 30명 이상인 이름을 먼저 놓았어요"\s*:\s*"성씨와 이어지는 소리를 기준으로 두 글자 이름을 골랐어요"/,
  );
});

test("/rare-surname — 화면 문장 어디에도 11/27 순서('종합 점수 순으로')가 남지 않는다", () => {
  for (const rel of [RARE_PAGE, RARE_RESULT]) {
    const code = stripComments(read(rel));
    assert.doesNotMatch(code, /종합 점수 순/, `${rel}`);
    assert.doesNotMatch(code, /종합 점수로 (다시 )?줄 세웠/, `${rel}`);
  }
});

test("/rare-surname — 순서를 말하는 네 문장(입력 안내·고려사항·전략 설명·결과 머리말)이 같은 순서를 말하고, 엔진 원문에 그 열쇠가 있다", () => {
  const page = stripComments(read(RARE_PAGE));
  const result = stripComments(read(RARE_RESULT));
  // 입력 안내(머리 문단)
  assert.match(page, /출생일을 반영한 종합 점수에 그 소리를 조금 더해 줄 세워 보여 드릴게요/);
  // 고려사항(새 응답만)
  assert.match(page, /그 점수에 성씨와 이어지는 소리\(첫소리 연결·음령오행·모음 소리\)를 조금 더해 줄 세웠어요/);
  // 전략 설명(새 응답)
  assert.match(page, /출생일을 반영한 종합 점수에 성씨와 이어지는 소리를 조금 더해 줄 세웠어요\./);
  // 결과 머리말
  assert.match(result, /출생일을 반영한 종합 점수에 그 소리를 조금 더해 줄 세웠어요/);

  // 엔진: 순서 열쇠 = 종합 × (1 − 0.1) + 성씨 맞닿음 × 0.1, 결과를 그 열쇠로 줄 세운다(성씨 맞닿음 = 첫소리 연결·음령오행·모음 소리 세 항목)
  const engine = fromRepo("Application/Engines/RareSurnameEngine.cs");
  assert.match(engine, /public const double SurnameFitRankWeight = 0\.1;/);
  assert.match(engine, /finalScore \* \(1 - SurnameFitRankWeight\) \+ surnameFit \* SurnameFitRankWeight/);
  assert.match(engine, /double Key\(RareSurnameCandidate c\) => RankKey\(c\.FinalScore, surnameFit\[c\]\);/);
  assert.match(engine, /PickDiverse\(byRank\.Except\(topSlots\)\.ToList\(\), count - topSlots\.Count, Key, topSlots\)\s*\.OrderByDescending\(Key\)/);
  assert.match(engine, /b\.JointRatio \* JointPoints\s*\+ \(b\.SurnameOhaeng \?\? 0\) \* SurnameOhaengPoints\s*\+ \(b\.SameVowel is bool same/);
});

test("/rare-surname — 네 문장이 모두 1~3위 규칙(출생신고 30명 이상 먼저 — 2026-12-08 결정 11-6)을 말하고, 숫자가 엔진 상수와 같다", () => {
  const page = stripComments(read(RARE_PAGE));
  const result = stripComments(read(RARE_RESULT));
  const engine = fromRepo("Application/Engines/RareSurnameEngine.cs");
  const slots = engine.match(/public const int TopSlotCount = (\d+);/)?.[1];
  const births = engine.match(/public const int TopSlotMinBirths = (\d+);/)?.[1];
  assert.deepEqual([slots, births], ["3", "30"]);

  // 입력 안내(머리 문단) — 순서 문장 바로 뒤
  assert.match(page, /줄 세워 보여 드릴게요\.\s*1~3위에는 출생신고가 30명 이상인 이름을 먼저 놓아요/);
  // 고려사항(새 응답만) — 통계의 범위와, 그래서 종합 점수 순서와 다를 수 있음을 함께
  assert.match(
    page,
    /"1~3위에는 출생신고 통계\(2008~2019년\)에 30명 이상 있는 이름을 먼저 놓았어요\. 그래서 종합 점수가 더 높은 이름이 그 아래에 있을 수 있어요\."/,
  );
  // 전략 설명(새 응답)
  assert.match(page, /조금 더해 줄 세웠어요\. 1~3위에는 출생신고가 30명 이상인 이름을 먼저 놓았어요\./);
  // 결과 머리말(새 응답)
  assert.match(result, /조금 더해 줄 세웠어요\. 1~3위에는 출생신고가 30명 이상인 이름을 먼저 놓았어요/);
  // 화면이 말하는 '1~N위'·'N명 이상'이 엔진 상수와 다른 곳이 없다
  for (const [rel, code] of [[RARE_PAGE, page], [RARE_RESULT, result]]) {
    for (const m of code.matchAll(/1~(\d+)위/g)) assert.equal(m[1], slots, `${rel} ${m[0]}`);
    for (const m of code.matchAll(/(\d+)명 이상/g)) assert.equal(m[1], births, `${rel} ${m[0]}`);
  }
  // 엔진 — 결과 = 먼저 앉힌 1~3위 + 나머지(거르지 않는다: 나머지에서 뺀 것은 앉힌 후보뿐)
  assert.match(engine, /var topSlots = PickTopSlots\(byRank, Math\.Min\(TopSlotCount, count\)\);/);
  assert.match(engine, /NameGenderData\.NameCounts\(c\.Name, TopSlotMinBirths\) != null/);
  assert.match(engine, /var scoredCandidates = topSlots\.Concat\(rest\)\.ToList\(\);/);
});

test("/rare-surname — 화면은 응답 순서를 다시 줄 세우지 않는다(Top Pick = 응답 첫 후보)", () => {
  const page = stripComments(read(RARE_PAGE));
  const result = stripComments(read(RARE_RESULT));
  assert.match(page, /topPick: uiCandidates\[0\] \?\? null,/);
  for (const [rel, code] of [[RARE_PAGE, page], [RARE_RESULT, result]]) {
    assert.doesNotMatch(code, /\.sort\(|\.toSorted\(/, `${rel} 에 정렬이 생겼다 — 순서 문장(서버 RankKey 순)과 다시 맞출 것`);
  }
});
