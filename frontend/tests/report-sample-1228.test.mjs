// 리포트 견본 화면(/report-sample, 2026-12-28 ~ 2027-01-17) — 화면 문장의 금지·필수 말, 세는 키(서버와 같은지), 보낼지 판단(탭마다 한 번·운영자 제외·끝 시각),
// 화면의 자리(광고 밖·일반 noindex·사이트맵 제외·쿼리 없는 새 창 링크), 처리방침 시행일. 서버 계약은 백엔드 Tests/UsageTrackingTests.cs 가 본다.
import { test } from "node:test";
import assert from "node:assert/strict";

import { read as readRaw } from "./color-utils.mjs";
import "./resolve-ts.mjs";

const RS = await import("../src/lib/report-sample.ts");
const SC = await import("../src/app/report-sample/sample-content.ts");

const read = (...p) => readRaw(...p).replace(/\r\n/g, "\n");
const stripComments = (src) => src.replace(/\{\/\*[\s\S]*?\*\/\}/g, "").replace(/\/\*[\s\S]*?\*\//g, "").replace(/(^|[^:"'])\/\/[^\n]*/g, "$1");
const htmlText = (html) =>
  html
    .replace(/<[^>]+>/g, "")
    .replace(/&amp;/g, "&")
    .replace(/&lt;/g, "<")
    .replace(/&gt;/g, ">")
    .replace(/&#39;|&apos;/g, "'")
    .replace(/&quot;/g, '"');

const PAGE = read("src", "app", "report-sample", "page.tsx");
const INTEREST = read("src", "app", "report-sample", "SampleInterest.tsx");
const ENTRY = read("src", "components", "ReportSampleEntry.tsx");
const SERVER = read("..", "Api", "Controllers", "UsageController.cs");

/** 화면에 나오는 문장 — 문장 상수 전부 + 화면 파일의 JSX 글(주석 뺌) */
const SCREEN_STRINGS = Object.entries(RS)
  .filter(([, v]) => typeof v === "string")
  .map(([k, v]) => [k, v])
  .concat([["noticeComputedOn", RS.noticeComputedOn(SC.SAMPLE_COMPUTED_ON)]]);
const SAMPLE_TEXT = SC.SAMPLE_SECTIONS.map((s) => s.title + "\n" + htmlText(s.html)).join("\n");
const SCREEN_TEXT = [
  ...SCREEN_STRINGS.map(([, v]) => v),
  stripComments(PAGE),
  stripComments(INTEREST),
  stripComments(ENTRY),
].join("\n");

// 81수리 분류 이름(HarmonyEngine — 사이트 공통 이름표)과 그 계산 말 — 판정이 아니라 분류의 이름이라 허용
const ALLOWED_LABELS = ["비교적 길한 수", "다소 꺼리는 수", "길한 수", "피하는 수", "꺼리는 합"];
const withoutAllowed = (t) => ALLOWED_LABELS.reduce((acc, w) => acc.split(w).join(""), t);

const FORBIDDEN = [
  "가격", "유료", "결제", "구매", "주문", "신청", "구독", "알림", "출시", "전문가", "작명가", "감수", "사람이 검토",
  "좋은 이름", "나쁜 이름", "흉한 이름",
  // 계획 9절의 '받아 보기'와 값·출시 약속의 흔한 말(지금 화면·본문에 없다 — 급히 문장을 고칠 때 새지 않게)
  "받아 보기", "무료", "공짜", "할인", "정가", "오픈 예정", "₩",
];

function forbiddenHits(text) {
  const t = withoutAllowed(text);
  const hits = FORBIDDEN.filter((w) => t.includes(w));
  if (/(^|[^가-힣])곧([^가-힣]|$)|곧바로|곧\s*나|조만간|머지않|알려\s*드릴/.test(t)) hits.push("곧·알림 약속");
  // 숫자·천·만 + 원 — 원 뒤가 끝·한글 밖·조사(이·으로·에·을·은·도·만·짜리·대·씩·부터·까지·정도·쯤·가·과·와·어치)일 때만 값으로 본다.
  // 그래서 '원격'(81수리 네 격)·'원획'(강희 원획 — 표 칸)·'…만 원하는'(이 화면의 말)·'2원칙'은 걸리지 않는다
  if (/(\d[\d,]*|천|만)\s*원(?=$|[^가-힣]|이|으|에|을|은|도|만|짜리|대|씩|부터|까지|정도|쯤|가|과|와|어치)/.test(t)) hits.push("숫자+원");
  if (/흉하|흉한|흉해|길하|길한|길해/.test(t)) hits.push("길흉 꼴");
  // '판매'는 '판매하지 않'(묶음 머리 줄 SECTION_LINE)만 허용
  if (/판매(?!하지 않)/.test(t)) hits.push("판매");
  return hits;
}

test("화면 문장 — 값·판매·알림·출시 약속, 사람 검토, 이름 좋고 나쁨, 길흉 꼴이 없다(81수리 분류 이름은 허용)", () => {
  assert.deepEqual(forbiddenHits(SCREEN_TEXT), []);
  assert.deepEqual(forbiddenHits(SAMPLE_TEXT), []);
  // 허용 목록을 걷기 전에는 걸리던 말이 본문에 실제로 있다(허용 목록이 헛돌지 않는다)
  assert.ok(ALLOWED_LABELS.some((w) => SAMPLE_TEXT.includes(w)), "견본 본문에 81수리 분류 이름이 있다");
  // 검사기 자체 — 걸러야 할 꼴을 잡는다
  // (보기 금액은 일부러 0 — 공개 저장소에 값처럼 읽히는 숫자를 두지 않는다)
  for (const bad of [
    "0원", "0원이에요", "0원으로", "0,000원에", "0천 원", "0만 원", "0천원", "0만원대", "0원짜리", "₩0",
    "곧 나와요", "곧나와요", "조만간 나와요", "머지않아", "결과가 나오면 알려 드릴게요", "오픈 예정이에요", "지금은 무료예요", "받아 보기",
    "길한 이름", "흉하다", "길해요", "흉해요", "좋은 이름", "알림 받기", "전문가가", "판매 예정", "판매를 시작하면",
  ]) {
    assert.ok(forbiddenHits(bad).length > 0, bad);
  }
  for (const ok of [
    "곧게 자라는", "원격 14", "36 원획(14·16)", "비교적 길한 수", "다소 꺼리는 수", "판매하지 않는 시험판", "예로 정한 값",
    "이런 문서만 원하는 분", "견본만 원하시면", "2원칙", "따로 알려 드리지 않아요",
  ]) {
    assert.deepEqual(forbiddenHits(ok), [], ok);
  }
});

test("화면 문장 — 들어 있어야 할 말", () => {
  for (const must of ["아직 팔지 않", "예로 지어낸", "AI 도구", "2027년 1월 17일", "이름·생년월일을 싣지 않"]) {
    assert.ok(SCREEN_TEXT.includes(must), must);
  }
  // 입구 둘 — 누르기 전에 보이는 글에 '팔지 않아요'·'돈'·'연락처'·끝나는 날
  for (const entry of [RS.CARD_TITLE + RS.CARD_LINE2 + RS.CARD_LINE3, RS.COMPARE_LINK_TEXT + RS.COMPARE_LINK_TAIL]) {
    assert.match(entry, /팔지 않/);
    assert.match(entry, /돈/);
    assert.match(entry, /연락처/);
    assert.match(entry, /2027년 1월 17일/);
    assert.match(entry, /이름·생년월일을 싣지 않/);
  }
  // 단추 설명 — 누르면 무엇이 일어나는지
  assert.match(RS.CHOICE_EXPLAIN, /횟수 하나만/);
  assert.match(RS.CHOICE_EXPLAIN, /연락처/);
  assert.match(RS.CHOICE_EXPLAIN, /약속하지도 않/);
  // 안내 상자는 센다고 말하는 다섯 가지를 모두 적는다(키를 더하면 이 문장도)
  for (const w of ["보인 횟수", "누른 횟수", "열린 횟수", "끝까지 내려온 횟수", "단추를 누른 횟수"]) assert.ok(RS.NOTICE_COUNTS.includes(w), w);
});

test("화면이 문장 상수를 실제로 그린다 — 상수만 남고 JSX 에서 빠지면 위 검사가 헛돈다", () => {
  const page = stripComments(PAGE);
  for (const w of [
    "{PAGE_TITLE}", "{NOTICE_LEAD}", "{NOTICE_COUNTS}", "{NOTICE_BABY}", "noticeComputedOn(SAMPLE_COMPUTED_ON)",
    "{NOTICE_AI_HEAD}", "{NOTICE_AI_TAIL}", 'href="/about#ai"', 'href="/method"', "{NOTICE_PAGES}", "{SECTION_LINE}",
    "<SampleViewTracker />", '<SampleChoiceBox place="top" />', "<SampleEndMarker />", '<SampleChoiceBox place="end" />',
  ]) {
    assert.ok(page.includes(w), w);
  }
  // 차례 — 위 상자 · 묶음들 · 끝 표지 · 끝 상자(끝 표지가 묶음 앞에 오면 열자마자 '끝까지 내려옴'이 세진다)
  const order = ['<SampleChoiceBox place="top" />', "SAMPLE_SECTIONS.map", "<SampleEndMarker />", '<SampleChoiceBox place="end" />'].map((w) => page.indexOf(w));
  assert.deepEqual([...order].sort((a, b) => a - b), order, "위 상자 → 묶음 → 끝 표지 → 끝 상자");
  const box = stripComments(INTEREST);
  for (const w of [
    "{CHOICE_QUESTION}", "{CHOICE_QUESTION_TOP_TAIL}", "{CHOICE_EXPLAIN}", "{CHOICE_WANT}", "{CHOICE_ENOUGH}", "{CHOICE_ENDED}",
    'role="status"',
  ]) {
    assert.ok(box.includes(w), w);
  }
  // 감사·'이미 골랐어요' 문장 — import 줄이 아니라 그리는 식에 있어야 한다(누른 상자는 알림 영역, 다른 상자는 조용한 문장)
  assert.match(box, /const announced = phase === "chosen" && pickedPlace === place \? CHOICE_THANKS : "";/);
  assert.match(box, /const quiet = phase === "chosen" && pickedPlace !== place \? CHOICE_THANKS : phase === "before" \? CHOICE_ALREADY : "";/);
  assert.match(box, /<p role="status" className="rs-choice-status">\s*\{announced\}\s*<\/p>/);
  assert.match(box, /<p className="rs-choice-done">\{quiet\}<\/p>/);
  // 고른 뒤 줄어든 상자를 화면 안으로(휴대폰에서 단추만 보이게 내려 두고 눌렀을 때)
  assert.match(box, /el\.scrollIntoView\(\{ block: "center" \}\)/);
  // 두 상자는 이름이 다른 영역(같은 이름의 영역 둘은 화면 읽기 프로그램이 가르지 못한다)
  assert.match(box, /aria-label=\{place === "top" \? "견본을 보고 고르기\(위\)" : "견본을 보고 고르기\(끝\)"\}/);
  // 끝 표지는 판정 상자를 위로 넓힌다 — 한 번에 맨 아래로 가도 센다(아래 단추를 누른 탭은 늘 끝 도달)
  assert.match(box, /useSeenOnce<HTMLDivElement>\("sample-end", 0, "\d+px 0px 0px 0px"\)/);
  const entry = stripComments(ENTRY);
  for (const w of ["{CARD_TITLE}", "{CARD_LINE2}", "{CARD_LINE3}", "{COMPARE_LINK_TEXT}", "{COMPARE_LINK_TAIL}"]) assert.ok(entry.includes(w), w);
  // 넓힌 판정 상자가 실제로 IntersectionObserver 에 들어간다(인자만 받고 버리면 위 검사가 헛돈다)
  assert.match(entry, /useSeenOnce<T extends Element>\(key: InterestKey, threshold = 0\.5, rootMargin\?: string\)/);
  assert.match(entry, /\{ threshold, rootMargin \}/);
});

test("견본 본문 — 8묶음(1~5, A~C), '부모가' 없음, 지어낸 아기 한 줄, 숫자 계산 날, 링크·그림·스크립트 없음", () => {
  assert.deepEqual(
    SC.SAMPLE_SECTIONS.map((s) => s.no),
    ["1", "2", "3", "4", "5", "A", "B", "C"],
  );
  assert.ok(!SAMPLE_TEXT.includes("부모가"));
  assert.ok(SAMPLE_TEXT.includes("예로 지어낸 아기로 만든 견본이에요"));
  assert.ok(SAMPLE_TEXT.includes("(예로 정한 값)"));
  assert.match(SC.SAMPLE_COMPUTED_ON, /^\d{4}년 \d{1,2}월 \d{1,2}일$/);
  assert.ok(SAMPLE_TEXT.includes(`계산한 날${SC.SAMPLE_COMPUTED_ON}`), "표지의 계산한 날 = 안내 상자의 날");
  for (const s of SC.SAMPLE_SECTIONS) {
    assert.doesNotMatch(s.html, /<(script|style|img|iframe|a)\b|\bhref=|\bsrc=|javascript:|file:|\son[a-z]+=/i, s.no);
    for (const m of s.html.matchAll(/style=([^ >]*)/g)) assert.match(m[1], /^width:\d+%$/, s.no);
  }
});

test("세는 키 — 서버 AllowedInterestKeys 와 같고, 고정 문자열이며 열 길이(40) 안", () => {
  const m = /AllowedInterestKeys\s*=\s*new\(StringComparer\.Ordinal\)\s*\{([\s\S]*?)\};/.exec(SERVER);
  assert.ok(m, "UsageController.AllowedInterestKeys 를 찾지 못했다 — 서버 파일이 바뀌었으면 이 테스트를 다시 볼 것");
  // 주석으로 막은 키는 서버가 받지 않는다 — 주석을 걷고 센다
  const block = m[1].replace(/\/\*[\s\S]*?\*\//g, "").replace(/\/\/[^\n]*/g, "");
  const serverKeys = [...block.matchAll(/"([^"]+)"/g)].map((x) => x[1]);
  assert.deepEqual([...RS.INTEREST_KEYS].sort(), serverKeys.sort());
  assert.equal(new Set(RS.INTEREST_KEYS).size, 12);
  for (const k of RS.INTEREST_KEYS) assert.ok(/^[a-z-]+$/.test(k) && k.length <= 40, k);
  // 화면이 보내는 키는 ops-check 밖 11개 — choiceKey·viewKey 가 만드는 꼴이 목록 안
  for (const c of ["want", "enough"]) for (const p of ["top", "end"]) assert.ok(RS.INTEREST_KEYS.includes(RS.choiceKey(c, p)));
  assert.ok(!stripComments(PAGE + INTEREST + ENTRY).includes("ops-check"), "ops-check 는 화면이 보내지 않는다");
});

test("끝 시각 — 2027-01-18 00:00 KST, 화면 문장의 마지막 날은 그 앞날", () => {
  assert.equal(RS.SAMPLE_END_ISO, "2027-01-18T00:00:00+09:00");
  const lastDay = new Date(RS.SAMPLE_END_MS - 1 + 9 * 3600 * 1000); // KST 로 본 마지막 순간
  assert.equal(RS.SAMPLE_LAST_DAY_KO, `${lastDay.getUTCFullYear()}년 ${lastDay.getUTCMonth() + 1}월 ${lastDay.getUTCDate()}일`);
  // 날짜를 적는 문장은 모두 이 상수를 쓴다(다른 날짜가 끼지 않는다) — 견본 본문의 예로 든 날짜·계산한 날은 밖
  for (const [k, v] of SCREEN_STRINGS) {
    for (const d of v.match(/\d{4}년 \d{1,2}월 \d{1,2}일/g) ?? []) {
      if (k === "NOTICE_BABY" || k === "noticeComputedOn" || k === "SAMPLE_COMPUTED_ON") continue;
      assert.equal(d, RS.SAMPLE_LAST_DAY_KO, k);
    }
  }
  assert.equal(RS.sampleOpen(RS.SAMPLE_END_MS - 1), true);
  assert.equal(RS.sampleOpen(RS.SAMPLE_END_MS), false);
});

function fakeStore(init = {}) {
  const m = new Map(Object.entries(init));
  return { getItem: (k) => (m.has(k) ? m.get(k) : null), setItem: (k, v) => m.set(k, String(v)), _m: m };
}
const throwing = {
  getItem: () => {
    throw new Error("blocked");
  },
  setItem: () => {
    throw new Error("blocked");
  },
};

test("보낼지 판단 — 탭마다 키당 한 번, 운영자 표시면 보내지 않음, 끝 시각 뒤 없음, 저장소가 막혀도 문서 안에서 한 번", () => {
  const now = RS.SAMPLE_END_MS - 1000;
  RS.resetInterestMemoryForTest();
  const session = fakeStore();
  const stores = { local: fakeStore(), session };
  assert.equal(RS.claimInterest("sample-end", now, stores), true);
  assert.equal(RS.claimInterest("sample-end", now, stores), false);
  assert.equal(session.getItem(RS.INTEREST_SENT_PREFIX + "sample-end"), "1");
  // 열린 횟수는 탭마다 하나 — 밖에서 연 탭을 새로 고쳐(referrer 가 그 화면 주소) '안'이 와도 다시 세지 않는다
  RS.resetInterestMemoryForTest();
  const viewSession = fakeStore();
  assert.equal(RS.claimInterest("sample-view-out", now, { local: fakeStore(), session: viewSession }), true);
  assert.equal(RS.claimInterest("sample-view-in", now, { local: fakeStore(), session: viewSession }), false);
  RS.resetInterestMemoryForTest();
  assert.equal(RS.claimInterest("sample-view-in", now, { local: fakeStore(), session: viewSession }), false, "새 문서여도 그 탭의 표시를 본다");
  // 새 탭(새 문서·빈 sessionStorage)이면 다시 센다
  RS.resetInterestMemoryForTest();
  assert.equal(RS.claimInterest("sample-end", now, { local: fakeStore(), session: fakeStore() }), true);
  // 운영자 기기 — 읽기만 하고 아무것도 쓰지 않는다
  RS.resetInterestMemoryForTest();
  const offLocal = fakeStore({ [RS.INTEREST_OFF_KEY]: "1" });
  const offSession = fakeStore();
  assert.equal(RS.claimInterest("sample-view-in", now, { local: offLocal, session: offSession }), false);
  assert.equal(offSession._m.size, 0);
  assert.equal(offLocal._m.size, 1);
  // 끝 시각 뒤
  RS.resetInterestMemoryForTest();
  assert.equal(RS.claimInterest("sample-view-in", RS.SAMPLE_END_MS, { local: fakeStore(), session: fakeStore() }), false);
  // 저장소가 막힌 브라우저
  RS.resetInterestMemoryForTest();
  const blocked = { local: throwing, session: throwing };
  assert.equal(RS.claimInterest("sample-card-evaluate", now, blocked), true);
  assert.equal(RS.claimInterest("sample-card-evaluate", now, blocked), false);
  assert.equal(RS.claimInterest("sample-open-evaluate", now, { local: null, session: null }), true);
  RS.resetInterestMemoryForTest();
});

test("고르기 — 탭마다 하나만(위·아래 상자 공용), 다시 누르면 세지 않음", () => {
  RS.resetInterestMemoryForTest();
  const stores = { local: fakeStore(), session: fakeStore() };
  assert.equal(RS.readChoice(stores), null);
  assert.equal(RS.takeChoice("want", stores), true);
  assert.equal(RS.readChoice(stores), "want");
  assert.equal(RS.takeChoice("enough", stores), false);
  assert.equal(RS.readChoice(stores), "want");
  // 같은 탭에서 다시 연 문서(메모리 비고 sessionStorage 는 남음)
  RS.resetInterestMemoryForTest();
  assert.equal(RS.readChoice(stores), "want");
  assert.equal(RS.takeChoice("enough", stores), false);
  RS.resetInterestMemoryForTest();
});

test("열린 곳 — referrer 의 origin 만 본다", () => {
  const o = "https://namingkyeol.com";
  assert.equal(RS.viewKey("https://namingkyeol.com/", o), "sample-view-in");
  assert.equal(RS.viewKey("https://namingkyeol.com/evaluate", o), "sample-view-in");
  assert.equal(RS.viewKey("", o), "sample-view-out");
  assert.equal(RS.viewKey("https://search.naver.com/", o), "sample-view-out");
  assert.equal(RS.viewKey("https://namingkyeol.com.evil.example/", o), "sample-view-out");
  assert.equal(RS.viewKey("not a url", o), "sample-view-out");
});

test("화면의 자리 — 광고 밖, 일반 noindex(follow), 사이트맵·robots 에 없음, 깨우기·광고 로더 없음", () => {
  assert.match(PAGE, /robots:\s*\{\s*index:\s*false,\s*follow:\s*true\s*\}/);
  assert.match(PAGE, /alternates:\s*\{\s*canonical:\s*SAMPLE_PATH\s*\}/);
  assert.match(PAGE, /\.\.\.BASE_OPEN_GRAPH/);
  assert.doesNotMatch(stripComments(PAGE), /AdsenseLoader|ApiWarmup|next\/image/);
  assert.ok(!read("src", "app", "sitemap.ts").includes("report-sample"));
  assert.ok(!read("src", "app", "robots.ts").includes("report-sample"));
  assert.ok(!read("src", "lib", "ad-scope.ts").includes("report-sample"));
  // 레이아웃을 두지 않는다(메타데이터는 쪽이 싣는다)
  assert.throws(() => read("src", "app", "report-sample", "layout.tsx"));
});

test("입구 — 쿼리 없는 새 창 링크(<a target=_blank rel=noopener>), next/link 아님, 끝나면 그리지 않음", () => {
  assert.equal(RS.SAMPLE_PATH, "/report-sample");
  const code = stripComments(ENTRY);
  const anchors = [...code.matchAll(/<a\b[\s\S]*?>/g)].map((m) => m[0]);
  assert.equal(anchors.length, 2);
  for (const a of anchors) {
    assert.match(a, /href=\{SAMPLE_PATH\}/);
    assert.match(a, /target="_blank"/);
    assert.match(a, /rel="noopener"/);
  }
  assert.doesNotMatch(code, /from "next\/link"|AdBoundaryLink|href=\{`|href="[^"]*\?/);
  assert.equal(code.match(/if \(!open\) return null;/g)?.length, 2, "카드·꼬리말 줄 둘 다 끝나면 그리지 않는다");
  // 결과 화면 두 곳에 걸려 있다
  const evalRes = read("src", "app", "evaluate", "EvaluateResult.tsx");
  const cmpRes = read("src", "app", "compare", "CompareResult.tsx");
  assert.match(evalRes, /<ReportSampleCard linkStyle=\{linkStyle\} subStyle=\{subStyle\} \/>/);
  // 꼬리말에서는 '다른 후보 찾기 · 저장한 이름' 줄 위(계획 2-1 ②)
  assert.match(cmpRes, /<ReportSampleCompareLine style=[^\n]*\n\s*<p data-hide-print[^\n]*\n\s*<Link href="\/search"/);
});

test("보내기 — fetch keepalive(sendBeacon 아님), 종류 interest, 판단은 claimInterest", () => {
  const api = stripComments(read("src", "lib", "api.ts"));
  const m = /export function trackInterest\(key: InterestKey\): void \{([\s\S]*?)\n\}/.exec(api);
  assert.ok(m);
  assert.match(m[1], /if \(!claimInterest\(key\)\) return;/);
  assert.match(m[1], /eventType: "interest", key/);
  assert.match(m[1], /keepalive: true/);
  assert.match(m[1], /\.catch\(\(\) => \{\}\)/);
  assert.doesNotMatch(api, /sendBeacon\(/);
});

test("처리방침 — 견본 통계·sessionStorage 표시·이용 목적, 시행일 = 사이트맵 privacy lastmod", () => {
  const privacy = read("src", "app", "privacy", "page.tsx");
  const flat = privacy.replace(/\s+/g, " ");
  assert.ok(flat.includes("2027년 1월 17일까지는 리포트 견본 안내가 화면에 보인 것·그 안내를 누른 것·견본 화면이 열린 것과 이 사이트 안에서 열었는지 여부·견본 끝까지 내려온 것·견본의 단추를 누른 것 등"));
  assert.ok(flat.includes("리포트 견본 안내·견본 화면·단추의 횟수는 같은 탭에서 두 번 세지 않으려고, 이미 보낸 항목과 고른 단추의 표시를 그 탭의 브라우저 저장소(sessionStorage)에 둡니다. 이 표시 자체는 서버로 보내지 않고, 탭을 닫으면 브라우저가 지웁니다."));
  assert.ok(flat.includes("서비스 이용 통계(어떤 기능이 쓰이는지, 아직 만들지 않은 기능을 원하는 분이 있는지 파악)"));
  const d = /시행일: (\d{4})년 (\d{1,2})월 (\d{1,2})일/.exec(privacy);
  const iso = `${d[1]}-${d[2].padStart(2, "0")}-${d[3].padStart(2, "0")}`;
  assert.equal(iso, "2026-12-28");
  assert.match(read("src", "app", "sitemap.ts"), new RegExp(`path: "privacy"[^\\n]*lastModified: "${iso}"`));
});
