// 후보 이름 비교(/compare, 2026-12-16) — 주소·검사·요청(compare-params.ts), 화면 문장(lib/compare-text.ts), 사이트 곳곳의 연결(꼬리말·robots·사이트맵·처리방침).
// 표본 이름은 지어낸 값이다(김서윤·2024-03-15). 서버 계약은 백엔드 Tests/NameCompare1216Tests.cs 가 본다.
import { test } from "node:test";
import assert from "node:assert/strict";

import { read as readRaw } from "./color-utils.mjs";
import "./resolve-ts.mjs";

const P = await import("../src/app/compare/compare-params.ts");
const T = await import("../src/lib/compare-text.ts");
const R = await import("../src/lib/hanja-recalc.ts");

const read = (...p) => readRaw(...p).replace(/\r\n/g, "\n");

const base = {
  lastName: "김",
  lastHanja: "",
  entries: [
    { name: "서윤", hanja: "" },
    { name: "하늘", hanja: "" },
  ],
  birthDate: "",
  birthTime: "",
  gender: "none",
  tone: "neutral",
};

test("주소 — 이름은 '_' 로, 한자는 '.' 뒤에. 읽고 다시 쓰면 같은 입력", () => {
  const input = P.normalizeCompareInput({
    lastName: " 김 ",
    lastHanja: "金",
    entries: [{ name: "서윤", hanja: "瑞潤" }, { name: "하늘" }, { name: "도윤", hanja: "道*" }],
    birthDate: "2024-03-15",
    birthTime: "09:30",
    gender: "female",
    tone: "soft",
  });
  const href = P.compareHref(input, { withBirth: true });
  assert.equal(
    href,
    "/compare?lastName=%EA%B9%80&lastHanja=%E9%87%91&names=%EC%84%9C%EC%9C%A4.%E7%91%9E%E6%BD%A4_%ED%95%98%EB%8A%98_%EB%8F%84%EC%9C%A4.%E9%81%93&birthDate=2024-03-15&birthTime=09%3A30&gender=female&tone=soft"
  );
  const back = P.inputFromParams(new URL(href, "https://x.test").searchParams);
  assert.deepEqual(back, input);
  assert.equal(P.compareSignature(back), P.compareSignature(input));
});

test("공유 링크 — 생년월일·시각을 빼고, 기본값(none·neutral)·빈 한자는 쓰지 않는다", () => {
  const input = { ...base, birthDate: "2024-03-15", birthTime: "09:30" };
  const share = P.compareHref(input, { withBirth: false });
  assert.ok(!share.includes("birthDate") && !share.includes("birthTime"), share);
  assert.ok(!share.includes("gender") && !share.includes("tone") && !share.includes("lastHanja"), share);
  assert.ok(P.compareHref(input, { withBirth: true }).includes("birthDate=2024-03-15"));
});

test("정리 — 빈 이름은 빼고 다섯까지, 시각은 생년월일이 있을 때만, 한자는 칸 수가 맞을 때만", () => {
  const i = P.normalizeCompareInput({
    lastName: "김",
    entries: [{ name: "" }, { name: " 가온 " }, { name: "나래", hanja: "羅來羅" }, { name: "다솜" }, { name: "라온" }, { name: "마루" }, { name: "바다" }],
    birthTime: "10:00",
  });
  assert.deepEqual(
    i.entries.map((e) => e.name),
    ["가온", "나래", "다솜", "라온", "마루"]
  );
  assert.equal(i.entries[1].hanja, "", "칸 수를 넘는 한자는 버린다");
  assert.equal(i.birthTime, "");
  assert.equal(P.inputFromParams(new URLSearchParams("lastName=김&names=a_b&gender=x&tone=y")).gender, "none");
});

test("검사 — 성씨 → 이름 칸 차례 → 개수 → 같은 이름(조사 맞춤)", () => {
  assert.equal(P.compareProblem({ ...base, lastName: "" })?.message, "성씨를 입력해주세요.");
  assert.equal(P.compareProblem({ ...base, lastName: "a" })?.kind, "surname");
  const bad = P.compareProblem({ ...base, entries: [{ name: "서윤", hanja: "" }, { name: "하 늘", hanja: "" }] });
  assert.equal(bad?.kind, "name");
  assert.equal(bad?.index, 1);
  assert.match(bad.message, /^2번째 이름/);
  assert.equal(P.compareProblem({ ...base, entries: [{ name: "서윤", hanja: "" }] })?.kind, "count");
  const dup = P.compareProblem({ ...base, entries: [{ name: "서윤", hanja: "" }, { name: "서윤", hanja: "" }] });
  assert.equal(dup?.kind, "duplicate");
  assert.equal(dup?.message, "서윤을 두 번 넣었어요. 하나를 지우거나 다른 이름을 넣어 주세요.");
  // 한자가 다르면 다른 후보
  assert.equal(P.compareProblem({ ...base, entries: [{ name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "序潤" }] }), null);
  assert.equal(P.canAutoCompare(base), true);
  assert.equal(P.canAutoCompare({ ...base, entries: base.entries.slice(0, 1) }), false);
});

test("요청 본문 — 한자는 정한 칸만, 생년월일·시각은 넣었을 때만", () => {
  assert.deepEqual(P.compareRequest(base), {
    lastName: "김",
    names: [{ name: "서윤" }, { name: "하늘" }],
    gender: "none",
    tone: "neutral",
  });
  const req = P.compareRequest({
    ...base,
    lastHanja: "金",
    entries: [{ name: "서윤", hanja: "瑞潤" }, { name: "하늘", hanja: "" }],
    birthDate: "2024-03-15",
    birthTime: "09:30",
    gender: "female",
  });
  assert.equal(req.lastNameHanja, "金");
  assert.deepEqual(req.names, [{ name: "서윤", nameHanja: "瑞潤" }, { name: "하늘" }]);
  assert.equal(req.birthDate, "2024-03-15");
  assert.equal(req.birthTime, "09:30");
});

test("저장한 이름 — 같은 성씨 둘 이상만, 다섯까지, 조건은 모두 같을 때만", () => {
  const groups = P.savedCompareGroups([
    { lastName: "김", name: "서윤", hanja: "瑞潤", birthDate: "2024-03-15", gender: "female" },
    { lastName: "김", name: "하늘", birthDate: "2024-03-15", gender: "female" },
    { lastName: "김", name: "서윤", hanja: "瑞潤", birthDate: "2024-03-15", gender: "female" },
    { lastName: "이", name: "도윤" },
    { lastName: "김", name: "나래", birthDate: "2023-01-01", gender: "female" },
  ]);
  assert.equal(groups.length, 1);
  const [g] = groups;
  assert.equal(g.lastName, "김");
  assert.equal(g.total, 3);
  assert.deepEqual(g.input.entries, [
    { name: "서윤", hanja: "瑞潤" },
    { name: "하늘", hanja: "" },
    { name: "나래", hanja: "" },
  ]);
  assert.equal(g.input.birthDate, "", "생년월일이 다르면 싣지 않는다");
  assert.equal(g.input.gender, "female");
  const six = P.savedCompareGroups(["가온", "나래", "다솜", "라온", "마루", "바다"].map((name) => ({ lastName: "박", name })));
  assert.equal(six[0].total, 6);
  assert.equal(six[0].input.entries.length, 5);
});

test("평가 결과에서 — 그 이름을 첫 칸에(고른 한자 그대로), 하나라 바로 견주지 않는다", () => {
  const seed = P.compareSeedFromEval({
    lastName: "김", name: "서윤", hanja: "瑞潤", lastHanja: "", birthDate: "2024-03-15", birthTime: "", gender: "female", tone: "neutral",
  });
  assert.deepEqual(seed.entries, [{ name: "서윤", hanja: "瑞潤" }]);
  assert.equal(P.canAutoCompare(seed), false);
  const src = read("src", "app", "evaluate", "EvaluateResult.tsx");
  assert.match(src, /compareHref\(compareSeedFromEval\(input\), \{ withBirth: true \}\)/);
});

test("부르는 꼴 — 받침 없으면 '-야', 있으면 '-아·-이', 소리는 끝 받침이 넘어갈 때만", () => {
  assert.deepEqual(T.callForms("서아"), { forms: ["서아야"], spoken: null });
  assert.deepEqual(T.callForms("서윤"), { forms: ["서윤아", "서윤이"], spoken: ["서유나", "서유니"] });
  assert.deepEqual(T.callForms("하늘").spoken, ["하느라", "하느리"]);
  // ㅇ 받침은 적은 대로, ㄷ·ㅎ 등은 장담하지 않는다
  assert.equal(T.callForms("서영").spoken, null);
  assert.equal(T.callForms("곧").spoken, null);
  // 앞 음절에도 받침이 있으면 이름 안 소리가 바뀔 수 있어(석민 [성민]) 적지 않는다
  assert.equal(T.callForms("은결").spoken, null);
  assert.equal(T.callForms("석민").spoken, null);
  assert.equal(T.callForms("abc"), null);
  // 자음 뒤 ㅢ 는 [ㅣ](표준 발음법 제5항 다만 3 — 희망 [히망]), 첫소리 ㅇ 의 '의'는 적은 대로
  assert.deepEqual(T.callForms("희진").spoken, ["히지나", "히지니"]);
  assert.deepEqual(T.callForms("하늰").spoken, ["하니나", "하니니"], "끝 음절의 ㅢ 도 [ㅣ]");
  assert.deepEqual(T.callForms("의진").spoken, ["의지나", "의지니"]);
});

test("받아 적기 — ㅐ·ㅔ, '예·례' 밖의 ㅖ, ㅚ·ㅙ·ㅞ, 자음 뒤 ㅢ 만(같은 음절은 한 번)", () => {
  assert.match(T.spellingNotes("나래")[0].text, /‘래’의 ㅐ는 .*‘레’로 받아 적을 수/);
  assert.match(T.spellingNotes("지혜")[0].text, /^‘혜’는 표준 발음에서도 \[헤\]로/);
  assert.match(T.spellingNotes("외솔")[0].text, /‘왜’·‘웨’와 거의 같게/);
  assert.equal(T.spellingNotes("예린").length, 0);
  assert.equal(T.spellingNotes("서윤").length, 0);
  assert.equal(T.spellingNotes("래래").length, 1);
  assert.equal(T.spellingNotes("희진")[0].text, "‘희’는 표준 발음에서 [히]로 소리 나서, 말로 불러 줄 때 ‘히’로 받아 적을 수 있어요.");
  assert.equal(T.spellingNotes("의진").length, 0, "첫소리 ㅇ 의 '의'는 [의]");
});

test("한눈에 — 점수 폭, 아기 수의 많고 적음, 10명 미만, 반대 성별, 참고할 점. 낫다는 말은 없다", () => {
  const ev = (finalScore, cautions = []) => ({ finalScore, cautions, fullName: "" });
  const facts = T.compareFacts(
    [
      { name: "서윤", evaluation: ev(80, ["유니크 30점 — 흔한 이름"]), births: { male: 120, female: 32728, total: 32848 } },
      { name: "하늘", evaluation: ev(74, ["음령오행 상극 — 水(ㅎ) ✕ 火(ㄴ)"]), births: { male: 4100, female: 3447, total: 7547 } },
      { name: "별솔", evaluation: ev(77), births: null },
    ],
    "female"
  );
  assert.deepEqual(facts, [
    "종합 점수는 74~80점이고, 가장 큰 차이는 6점이에요.",
    "같은 이름의 아기는 ‘서윤’이 32,848명으로 가장 많고, ‘하늘’이 7,547명으로 가장 적어요.",
    "‘별솔’은 출생신고 통계에 10명 미만이거나 없어요.",
    "여자 아기로 넣었는데, ‘하늘’은 출생신고에서 남자 아기가 더 많았어요.",
    "참고할 점이 적힌 이름: ‘하늘’ 1개.",
  ]);
  for (const f of facts) assert.doesNotMatch(f, /추천|더 좋|낫|1위|최고/);
  assert.equal(T.compareFacts([{ name: "가", evaluation: ev(70), births: null }, { name: "나", evaluation: ev(70), births: null }], "none")[0], "종합 점수는 모두 70점으로 같아요.");
  // 가장 많은·적은 수가 같은 이름이 여럿이면 모두 적는다
  const tie = T.compareFacts(
    [
      { name: "가람", evaluation: ev(70), births: { male: 10, female: 2, total: 12 } },
      { name: "나래", evaluation: ev(71), births: { male: 6, female: 6, total: 12 } },
      { name: "다솜", evaluation: ev(72), births: { male: 3, female: 8, total: 11 } },
    ],
    "none"
  );
  assert.equal(tie[1], "같은 이름의 아기는 ‘가람’·‘나래’가 12명으로 가장 많고, ‘다솜’이 11명으로 가장 적어요.");

  // 같은 이름을 한자만 달리 두 번 — 아기 수·반대 성별·받아 적기는 이름에만 달려 있어 한 번만, 참고할 점은 칸마다 보인 한자로 가른다
  const seoyun = { male: 120, female: 32728, total: 32848 };
  const twice = T.compareFacts(
    [
      { name: "서윤", hanja: "瑞潤", evaluation: ev(80, ["음령오행 상극 — 金(ㅅ) ✕ 木(ㄱ)"]), births: seoyun },
      { name: "서윤", hanja: "序潤", evaluation: ev(78, ["음령오행 상극 — 金(ㅅ) ✕ 木(ㄱ)", "획수 — 참고"]), births: seoyun },
      { name: "하늘", hanja: "", evaluation: ev(74), births: { male: 4100, female: 3447, total: 7547 } },
      { name: "희진", hanja: "喜眞", evaluation: ev(70), births: { male: 3, female: 1765, total: 1768 } },
      { name: "희진", hanja: "熙眞", evaluation: ev(71), births: { male: 3, female: 1765, total: 1768 } },
    ],
    "female"
  );
  assert.deepEqual(twice, [
    "종합 점수는 70~80점이고, 가장 큰 차이는 10점이에요.",
    "같은 이름의 아기는 ‘서윤’이 32,848명으로 가장 많고, ‘희진’이 1,768명으로 가장 적어요.",
    "여자 아기로 넣었는데, ‘하늘’은 출생신고에서 남자 아기가 더 많았어요.",
    "참고할 점이 적힌 이름: ‘서윤(瑞潤)’ 1개 · ‘서윤(序潤)’ 2개.",
    "받아 적을 때 헷갈릴 수 있는 글자가 든 이름: ‘희진’.",
  ]);
  // 보인 한자가 같거나 없으면 넣은 차례로 가른다(폼의 'N번째 이름')
  const sameShown = T.compareFacts(
    [
      { name: "서윤", hanja: "瑞潤", evaluation: ev(80, ["획수 — 참고"]), births: seoyun },
      { name: "서윤", hanja: "瑞潤", evaluation: ev(80, ["획수 — 참고"]), births: seoyun },
      { name: "하늘", hanja: "", evaluation: ev(74, ["음령오행 상극 — 水(ㅎ) ✕ 火(ㄴ)"]), births: { male: 4100, female: 3447, total: 7547 } },
      { name: "하늘", hanja: "", evaluation: ev(74, ["음령오행 상극 — 水(ㅎ) ✕ 火(ㄴ)"]), births: { male: 4100, female: 3447, total: 7547 } },
    ],
    "none"
  );
  assert.equal(sameShown.at(-1), "참고할 점이 적힌 이름: ‘서윤(1번째)’ 1개 · ‘서윤(2번째)’ 1개 · ‘하늘(3번째)’ 1개 · ‘하늘(4번째)’ 1개.");
  // 넣은 이름이 모두 같은 한글 이름이면 아기 수는 한 줄로
  const same = T.compareFacts(
    [
      { name: "서윤", hanja: "瑞潤", evaluation: ev(80), births: seoyun },
      { name: "서윤", hanja: "序潤", evaluation: ev(78), births: seoyun },
    ],
    "none"
  );
  assert.equal(same[1], "같은 이름의 아기는 ‘서윤’ 32,848명이에요.");
  const sameMissing = T.compareFacts(
    [
      { name: "별솔", hanja: "", evaluation: ev(70), births: null },
      { name: "별솔", hanja: "別率", evaluation: ev(71), births: null },
    ],
    "none"
  );
  assert.equal(sameMissing[1], "‘별솔’은 출생신고 통계에 10명 미만이거나 없어요.");
});

test("참고할 점 — 유니크 줄만 뺀다(아기 수를 그대로 보여 준다). 세대 감각 줄은 서버가 이미 싣는다 — 두 번 적지 않는다", () => {
  // 서버 꼴 그대로(ExplanationEngine.BuildCautions — 세대 감각이 어긋나면 '세대 감각 — {description}')
  const serverLine = "세대 감각 — 1950년대에 많이 쓰인 이름이라, 2024년생에게는 또래보다 한층 예스러운 느낌을 줄 수 있어요";
  const lines = T.compareCautions({
    cautions: ["유니크 10점 — 아주 흔한 이름", "음령오행 상극 — 木(ㄱ) ✕ 土(ㅎ)", serverLine],
    generationFit: { fitLevel: "strong_mismatch", direction: "older", headline: "또래보다 예스러운 느낌", description: "", peakDecade: null },
  });
  assert.deepEqual(lines, ["음령오행 상극 — 木(ㄱ) ✕ 土(ㅎ)", serverLine]);
  assert.equal(lines.filter((l) => l.startsWith("세대 감각")).length, 1);
  const server = read("..", "Application", "Engines", "ExplanationEngine.cs");
  assert.match(server, /cautions\.Add\(\$"세대 감각 — \{generationFit\.Description\}"\)/, "서버가 세대 감각 줄을 싣는다는 전제");
});

test("칸 머리 꼬리 — 같은 이름이 두 번일 때만, 보인 한자가 모두 다르면 한자로, 아니면 넣은 차례로", () => {
  assert.deepEqual(T.entryLabels([{ name: "서윤", hanja: "瑞潤" }, { name: "하늘", hanja: "" }]), [
    { suffix: "", byPosition: false },
    { suffix: "", byPosition: false },
  ]);
  assert.deepEqual(T.entryLabels([{ name: "서윤", hanja: "瑞潤" }, { name: "하늘" }, { name: "서윤", hanja: "序潤" }]), [
    { suffix: "(瑞潤)", byPosition: false },
    { suffix: "", byPosition: false },
    { suffix: "(序潤)", byPosition: false },
  ]);
  // 셋 중 둘의 보인 한자가 같으면 그 이름의 칸은 모두 차례로(한자와 차례가 섞이지 않게)
  assert.deepEqual(
    T.entryLabels([{ name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "序潤" }]).map((l) => l.suffix),
    ["(1번째)", "(2번째)", "(3번째)"]
  );
  assert.deepEqual(T.entryLabels([{ name: "하늘", hanja: "" }, { name: "도윤", hanja: "道允" }, { name: "하늘", hanja: "" }]).map((l) => l.suffix), ["(1번째)", "", "(3번째)"]);
  // 화면 — 칸 머리 여섯 곳이 모두 꼬리를 붙이고, 후보 카드는 차례 꼬리일 때만 이름 옆에(한자 꼬리는 카드 아래 줄이 이미 보인다)
  const result = read("src", "app", "compare", "CompareResult.tsx");
  assert.equal((result.match(/name=\{i\.(e\.fullName|entry\.name) \+ i\.label\.suffix\}>/g) ?? []).length, 6);
  assert.doesNotMatch(result, /name=\{i\.(e\.fullName|entry\.name)\}>/);
  assert.match(result, /\{i\.label\.byPosition && \(/);
});

test("링크 한자 — 공유는 보인 글자를 박되(shareHanja) 순우리말 뜻으로 푼 이름은 넣은 그대로, '자세히 보기'는 넣은 그대로", () => {
  const summary = (userHanja, chars) => ({
    userHanja,
    nameHanja: chars,
    lastNameHanja: "",
    surname: { hangul: "유", source: "user", strokes: 9, chars: [] },
    syllables: [...chars].map((c, i) => ({ syllable: "하늘"[i], source: "auto", fills: [], hanja: { character: c } })),
    elementFit: null,
  });
  // 성씨 한자만 고른 결과(userHanja) — 한자 이름은 보인 글자를 박는다(설계 §10-3)
  assert.deepEqual(R.shareHanja(summary(true, "夏乻"), { hanja: "", lastHanja: "兪" }, { source: "pair" }), { hanja: "夏乻", lastHanja: "兪" });
  // 순우리말 뜻이면 박지 않는다 — 박으면 받는 쪽이 한자 뜻으로 연다
  assert.deepEqual(R.shareHanja(summary(true, "夏乻"), { hanja: "", lastHanja: "兪" }, { source: "korean" }), { hanja: "", lastHanja: "兪" });
  assert.deepEqual(R.shareHanja(summary(true, "夏乻"), { hanja: "-", lastHanja: "" }, { source: "korean" }), { hanja: "-", lastHanja: "" });
  // 한자를 고르지 않은 결과는 예전처럼 넣은 그대로, 뜻 인자 없이 부르면 예전 규칙 그대로
  assert.deepEqual(R.shareHanja(summary(false, "瑞潤"), { hanja: "", lastHanja: "" }, null), { hanja: "", lastHanja: "" });
  assert.deepEqual(R.shareHanja(summary(true, "夏乻"), { hanja: "", lastHanja: "兪" }), { hanja: "夏乻", lastHanja: "兪" });
  const result = read("src", "app", "compare", "CompareResult.tsx");
  assert.match(result, /hanja: shareHanja\(i\.e\.hanjaSummary, \{ hanja: i\.entry\.hanja, lastHanja: input\.lastHanja \}, i\.e\.nameMeaning\)\.hanja/);
  assert.equal((result.match(/shareHanja\(/g) ?? []).length, 1, "공유만 박는다");
  // '자세히 보기'는 같은 조건(생년월일 포함)으로 가니 넣은 그대로 — 자동 칸이 /evaluate 에서 '고른 한자'로 보이지 않게
  assert.match(result, /const href = evaluateHref\(entryEvalInput\(input, i\.entry\), \{ withBirth: true \}\);/);
  // /evaluate 자기 공유도 같은 규칙
  assert.match(read("src", "app", "evaluate", "EvaluateResult.tsx"), /shareHanja\(data\.hanjaSummary, input, data\.nameMeaning\)/);
});

test("검사 문장의 칸 번호 — 폼은 화면 칸 번호로(가운데 칸을 비우면 entries 자리와 다르다), 주소는 entries 자리", () => {
  const input = P.normalizeCompareInput({ ...base, entries: [{ name: "서윤" }, { name: "하 늘" }] });
  assert.match(P.compareProblem(input).message, /^2번째 이름은/);
  assert.match(P.compareProblem(input, (index) => [1, 3][index]).message, /^3번째 이름은/);
  assert.match(read("src", "app", "compare", "CompareForm.tsx"), /compareProblem\(input, \(index\) => rows\.indexOf\(filled\[index\]\) \+ 1\)/);
});

test("공유 — 보인 글자를 박아 두 칸이 같아지면 그 칸만 넣은 그대로", () => {
  const original = [{ name: "서윤", hanja: "瑞" }, { name: "서윤", hanja: "瑞潤" }];
  const pinnedSame = [{ name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "瑞潤" }];
  assert.deepEqual(P.shareEntries(pinnedSame, original), original);
  const pinned = [{ name: "서윤", hanja: "瑞潤" }, { name: "하늘", hanja: "" }];
  assert.deepEqual(P.shareEntries(pinned, [{ name: "서윤", hanja: "瑞" }, { name: "하늘", hanja: "" }]), pinned);
  // 넣은 그대로 실은 링크는 받은 쪽에서 바로 견준다
  const href = P.compareHref({ ...base, entries: P.shareEntries(pinnedSame, original) }, { withBirth: false });
  assert.equal(P.canAutoCompare(P.inputFromParams(new URLSearchParams(href.split("?")[1]))), true);
  // 겹치지 않은 칸은 박은 글자 그대로 — 받은 쪽도 보낸 사람이 본 글자로 본다
  const three = P.shareEntries(
    [{ name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "瑞潤" }, { name: "도윤", hanja: "道允" }],
    [{ name: "서윤", hanja: "瑞" }, { name: "서윤", hanja: "瑞潤" }, { name: "도윤", hanja: "道" }]
  );
  assert.deepEqual(three, [{ name: "서윤", hanja: "瑞" }, { name: "서윤", hanja: "瑞潤" }, { name: "도윤", hanja: "道允" }]);
  // 겹친 칸을 되돌린 값이 겹치지 않은 칸의 박은 값과 같아지면 모두 넣은 그대로(받침 — 보인 글자는 칸 수가 차서 실제로는 생기지 않는다)
  const original3 = [{ name: "서윤", hanja: "序潤" }, { name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "序" }];
  const still = P.shareEntries(
    [{ name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "瑞潤" }, { name: "서윤", hanja: "序潤" }],
    original3
  );
  assert.deepEqual(still, original3);
});

test("화면 — /evaluate·/compare 로 가는 쿼리 링크는 새 문서(next/link 금지), 조사·기신 고지·시각 칸", () => {
  const result = read("src", "app", "compare", "CompareResult.tsx");
  assert.doesNotMatch(result, /<Link href=\{href\}/, "'자세히 보기'는 plain <a>");
  assert.match(result, /<a href=\{href\}/);
  assert.match(result, /\{hasGishin && <p[^>]*>\{GISHIN_NOTICE\}<\/p>\}/, "'기신(감점)' 꼬리표 곁에 판정이 아니라는 문장(/evaluate 와 같은 규칙)");
  assert.match(result, /hasAutoHanja && " 직접 고르지 않은 칸의 한자는 생년월일 없이 정한 기본 글자예요\."/);
  assert.equal((result.match(/hanja: shownChars\(i\)/g) ?? []).length, 2, "칸 머리 꼬리(entryLabels)와 '한눈에' 사실 줄에 카드와 같은 보인 한자를 넘긴다");
  assert.match(result, /entries: shareEntries\(pinned, items\.map\(\(i\) => i\.entry\)\)/);
  assert.doesNotMatch(result, /한자는 생년월일 없이 고른 기본 글자예요/);
  const evalResult = read("src", "app", "evaluate", "EvaluateResult.tsx");
  assert.match(evalResult, /<a href=\{compareHref\(compareSeedFromEval\(input\), \{ withBirth: true \}\)\} style=\{linkStyle\}>/);
  const form = read("src", "app", "compare", "CompareForm.tsx");
  assert.doesNotMatch(form, /\}<\/span>로 견줘요/, "한자 뒤 조사를 박지 않는다");
  assert.match(form, /\{hanjaText\}<\/span>\r?\n\s*\{josa\(cleanNameInput\(row\.name\), "으로\/로"\)\} 견줘요/, "한자와 조사 사이에 빈칸 없이(줄바꿈은 JSX 가 지운다)");
  assert.doesNotMatch(form, /disabled=\{!birthDate\}/, "시각 칸을 막지 않는다(반쯤 친 시각을 지울 수 있게)");
  assert.match(form, /if \(birthDate !== "" && isPartialInput\(fieldStateOf\(timeRef\.current\)\)\)/, "생년월일이 없으면 반쯤 친 시각으로 막지 않는다");
  const page = read("src", "app", "compare", "page.tsx");
  assert.doesNotMatch(page, /발음·조화 점수/, "화면에 없는 '발음 점수'를 적지 않는다");
  assert.match(page, /종합·미학·조화 점수/);
});

test("아기 수 — 쉼표, 10명 미만, 남녀 나눔", () => {
  assert.equal(T.birthsTotalText({ male: 1303, female: 639, total: 1942 }), "1,942명");
  assert.equal(T.birthsTotalText(null), "10명 미만");
  assert.equal(T.birthsSplitText({ male: 1303, female: 639, total: 1942 }), "남 1,303명 · 여 639명");
  assert.equal(T.oppositeGenderNote({ male: 5, female: 5, total: 10 }, "male"), null, "같은 수는 해당 없음");
  assert.match(T.BIRTHS_SOURCE, /2008~2019년 합산/);
  assert.match(T.BIRTHS_SOURCE, /아기가 10명 이상인 이름만/, "자료 문턱도 '10명 미만'과 같은 단위(명)");
  assert.doesNotMatch(T.BIRTHS_SOURCE, /10건/);
});

test("화면 — 결과 뿌리 data-print-result, 조작 단추 data-hide-print, 이긴 이름 표시 없음, 광고 로더 없음", () => {
  const result = read("src", "app", "compare", "CompareResult.tsx");
  assert.match(result, /data-print-result/);
  assert.ok((result.match(/data-hide-print/g) ?? []).length >= 3);
  assert.doesNotMatch(result, /추천 1위|가장 좋은|베스트|왕관/);
  const page = read("src", "app", "compare", "page.tsx");
  assert.match(page, /\.\.\.BASE_OPEN_GRAPH/);
  assert.match(page, /canonical: "\/compare"/);
  assert.doesNotMatch(page, /AdsenseLoader/);
  const scope = read("src", "lib", "ad-scope.ts");
  assert.doesNotMatch(scope, /"\/compare"/);
});

test("사이트 — 꼬리말 링크, robots 의 /compare? 막기, 사이트맵, 처리방침", () => {
  assert.match(read("src", "components", "design", "Footer.tsx"), /\{ label: "후보 이름 비교", href: "\/compare" \}/);
  assert.match(read("src", "app", "robots.ts"), /"\/compare\?"/);
  const sitemap = read("src", "app", "sitemap.ts");
  assert.match(sitemap, /path: "compare"/);
  const privacy = read("src", "app", "privacy", "page.tsx");
  assert.match(privacy, /추천·평가·비교·분석·오행 찾기 입력값/);
  assert.match(privacy, /후보 이름 비교&rsquo;\(\/compare\)/);
  assert.match(privacy, /견준 이름의 개수만/);
  assert.match(privacy, /이름 추천·평가·비교·분석과 오행 찾기 결과의 생성/);
  // 시행일과 사이트맵 privacy lastmod 가 같은 날
  const date = /시행일: (\d{4})년 (\d{1,2})월 (\d{1,2})일/.exec(privacy);
  const iso = `${date[1]}-${date[2].padStart(2, "0")}-${date[3].padStart(2, "0")}`;
  assert.match(sitemap, new RegExp(`path: "privacy"[^\\n]*lastModified: "${iso}"`));
});

test("서버 로그 — 비교 요청은 이름 개수만 남긴다(처리방침 문장의 근거)", () => {
  const ctrl = readRaw("..", "Api", "Controllers", "RecommendationsController.cs");
  const start = ctrl.indexOf("CompareNames(");
  assert.ok(start > 0);
  const body = ctrl.slice(start, ctrl.indexOf("\n    }", start));
  for (const m of body.matchAll(/_logger\.Log\w+\(([^;]*)\);/g)) {
    assert.doesNotMatch(m[1], /\{(Name|LastName|FullName|BirthDate)\}/, m[1]);
  }
});
