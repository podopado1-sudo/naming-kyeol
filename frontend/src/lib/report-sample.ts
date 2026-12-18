// 리포트 견본 화면(/report-sample) — 끝나는 날·세는 키·화면 문장의 한 곳(2026-12-28 ~ 2027-01-17, 끝나면 걷는다 — CLAUDE.md 'report-sample' 절).
//
// 세는 것은 종류 'interest' 의 키 12개뿐이다(서버 Api/Controllers/UsageController.cs AllowedInterestKeys 와 같아야 한다 — tests/report-sample-1228.test.mjs 가 대조).
// 서버에 남는 것은 종류·키·시각뿐(IP 없음). 이름·생년월일 같은 입력값은 키에 넣지 않는다 — 키는 아래 목록의 고정 문자열만.
// 화면이 '센다'고 말하는 범위(견본 안내 상자·개인정보처리방침 1항) = 이 키들이다. 키를 더하면 그 두 곳도 함께 고칠 것.

/** 끝 — 이 시각부터 화면은 보내지 않고, 입구(카드·링크)는 그리지 않으며, 단추 자리는 '마쳤어요' 문장이 된다(이용자 기기 시계 기준) */
export const SAMPLE_END_ISO = "2027-01-18T00:00:00+09:00";
export const SAMPLE_END_MS = Date.parse(SAMPLE_END_ISO);
/** 화면 문장에 쓰는 마지막 날 — 끝 시각의 앞날(테스트가 SAMPLE_END_ISO 와 맞는지 본다) */
export const SAMPLE_LAST_DAY_KO = "2027년 1월 17일";

export const SAMPLE_PATH = "/report-sample";

export function sampleOpen(now: number = Date.now()): boolean {
  return now < SAMPLE_END_MS;
}

export const INTEREST_KEYS = [
  "sample-card-evaluate", // /evaluate 결과의 견본 카드가 화면에 절반 넘게 들어왔다
  "sample-card-compare", // /compare 결과의 견본 링크 줄이 화면에 절반 넘게 들어왔다
  "sample-open-evaluate", // 그 카드를 눌렀다
  "sample-open-compare", // 그 링크를 눌렀다
  "sample-view-in", // 견본 화면이 열렸다 — 이 사이트의 화면에서 열었다(referrer origin 이 같다)
  "sample-view-out", // 견본 화면이 열렸다 — 그 밖(주소를 직접 쳤거나 다른 사이트에서)
  "sample-end", // 견본 끝까지 내려왔다
  "sample-want-top", // 위 단추 '돈을 내야 해도 …'
  "sample-want-end", // 아래 단추 '돈을 내야 해도 …'
  "sample-enough-top", // 위 단추 '지금 있는 … 충분해요'
  "sample-enough-end", // 아래 단추 '지금 있는 … 충분해요'
  "ops-check", // 배포 확인 curl 전용 — 화면은 보내지 않는다
] as const;
export type InterestKey = (typeof INTEREST_KEYS)[number];

export type SampleChoice = "want" | "enough";
export type ChoicePlace = "top" | "end";

export function choiceKey(choice: SampleChoice, place: ChoicePlace): InterestKey {
  return `sample-${choice}-${place}`;
}

/** 견본 화면이 어디서 열렸나 — referrer 의 origin 만 본다(Referrer-Policy strict-origin 이라 주소·입력값은 오지 않는다) */
export function viewKey(referrer: string, origin: string): InterestKey {
  if (!referrer) return "sample-view-out";
  try {
    return new URL(referrer).origin === origin ? "sample-view-in" : "sample-view-out";
  } catch {
    return "sample-view-out";
  }
}

// ── 보낼지 판단(탭마다 키당 한 번 · 운영자 제외 · 끝 시각) ─────────────────────────────

/** 운영자 기기 표시 — 사이트는 읽기만 한다(값 '1' 이면 보내지 않는다). 쓰는 것은 운영자가 개발자 도구에서 손으로 */
export const INTEREST_OFF_KEY = "nameform:interest-off";
/** 이미 보낸 키의 표시 — 그 탭의 sessionStorage, 표시 자체는 서버로 보내지 않는다 */
export const INTEREST_SENT_PREFIX = "nameform:interest:";
/** 위·아래 단추는 탭마다 하나만 고른다 */
export const INTEREST_CHOICE_KEY = "nameform:interest:choice";

type StoreLike = Pick<Storage, "getItem" | "setItem">;
export type InterestStores = { local: StoreLike | null; session: StoreLike | null };

function browserStores(): InterestStores {
  const pick = (name: "localStorage" | "sessionStorage"): StoreLike | null => {
    try {
      return typeof window === "undefined" ? null : window[name];
    } catch {
      return null; // 저장소를 막은 브라우저는 접근만으로 예외를 던진다
    }
  };
  return { local: pick("localStorage"), session: pick("sessionStorage") };
}

function safeGet(store: StoreLike | null, key: string): string | null {
  try {
    return store ? store.getItem(key) : null;
  } catch {
    return null;
  }
}

function safeSet(store: StoreLike | null, key: string, value: string): void {
  try {
    store?.setItem(key, value);
  } catch {
    /* 저장소가 막히면 아래 메모리 표시만 남는다(그 문서 안에서만 한 번) */
  }
}

/** 저장소가 막힌 브라우저의 받침 — 같은 문서 안에서는 다시 세지 않는다 */
const sentInThisDocument = new Set<string>();
let choiceInThisDocument: SampleChoice | null = null;

/** 견본이 열린 횟수는 탭마다 하나 — 안(in)·밖(out) 가운데 처음 것만 센다.
 *  스크립트로 새로 고치면(location.reload) Chrome 이 그 화면 주소를 referrer 로 실어, 밖에서 연 탭이 '안'으로 한 번 더 세였다(2026-12-18 헤드리스 확인 —
 *  주소창 새로 고침은 보지 않았다). 같은 탭에서 다시 그려지는 길(새로 고침·뒤로·화면 안 이동)은 한 번만 */
const VIEW_KEYS: readonly InterestKey[] = ["sample-view-in", "sample-view-out"];

/** 이 키를 지금 보내도 되면 true 를 돌려주고 '보냈음'을 적는다 */
export function claimInterest(key: InterestKey, now: number = Date.now(), stores: InterestStores = browserStores()): boolean {
  if (!sampleOpen(now)) return false;
  if (safeGet(stores.local, INTEREST_OFF_KEY) === "1") return false;
  const mark = INTEREST_SENT_PREFIX + key;
  for (const k of VIEW_KEYS.includes(key) ? VIEW_KEYS : [key]) {
    const m = INTEREST_SENT_PREFIX + k;
    if (sentInThisDocument.has(m) || safeGet(stores.session, m) !== null) return false;
  }
  sentInThisDocument.add(mark);
  safeSet(stores.session, mark, "1");
  return true;
}

/** 이 탭에서 이미 고른 것 — 없으면 null */
export function readChoice(stores: InterestStores = browserStores()): SampleChoice | null {
  if (choiceInThisDocument) return choiceInThisDocument;
  const v = safeGet(stores.session, INTEREST_CHOICE_KEY);
  return v === "want" || v === "enough" ? v : null;
}

/** 처음 고르면 true(그때만 센다). 이미 골랐으면 false */
export function takeChoice(choice: SampleChoice, stores: InterestStores = browserStores()): boolean {
  if (readChoice(stores)) return false;
  choiceInThisDocument = choice;
  safeSet(stores.session, INTEREST_CHOICE_KEY, choice);
  return true;
}

/** 테스트 전용 — 메모리 표시를 비운다 */
export function resetInterestMemoryForTest(): void {
  sentInThisDocument.clear();
  choiceInThisDocument = null;
}

// ── 화면 문장 ─────────────────────────────────────────────────────────────
// 원칙: 누르기 전에 '아직 팔지 않아요 · 돈이나 연락처를 받지 않아요'가 보인다. 출시 시기·'곧'은 약속하지 않는다.
// 결과 화면은 이름·생년월일을 서버로 보낸 화면이라 '받지 않아요'가 아니라 '이 횟수에는 싣지 않아요'라고 쓴다.

/** /evaluate 결과 '다음 단계' 카드 */
export const CARD_TITLE = "이름 결정 리포트 견본 보기 · 아직 팔지 않아요";
export const CARD_LINE2 =
  "후보 2~3개를 같은 조건으로 한 문서에 정리하면 어떤 모습일지, 예로 지어낸 아기로 만든 견본이에요(새 창).";
export const CARD_LINE3 =
  `만들어 팔지 아직 정하지 않았어요. 정하려고 ${SAMPLE_LAST_DAY_KO}까지 횟수만 세요 — 이 횟수에는 이름·생년월일을 싣지 않고, 연락처는 받지 않아요. 돈을 내는 일도 없어요.`;

/** /compare 결과 꼬리말 한 줄 — 링크 글과 뒤 문장 */
export const COMPARE_LINK_TEXT = "아직 팔지 않는 ‘이름 결정 리포트’ 견본 보기(새 창)";
export const COMPARE_LINK_TAIL =
  ` — ${SAMPLE_LAST_DAY_KO}까지 횟수만 세요. 이 횟수에는 이름·생년월일을 싣지 않고, 돈이나 연락처는 받지 않아요.`;

/** 견본 화면 */
export const META_TITLE = "이름 결정 리포트 견본 · 아직 팔지 않는 시험판";
export const META_DESCRIPTION =
  "예로 지어낸 아기의 후보 이름 세 개를 같은 조건으로 정리한 견본 문서예요. 지금 팔지 않아요.";
export const PAGE_TITLE = "이름 결정 리포트 견본";

export const NOTICE_LEAD =
  "이 화면은 ‘이름 결정 리포트’의 견본이에요. 지금 팔지 않고, 팔지 말지도 아직 정하지 않았어요.";
export const NOTICE_COUNTS =
  `이런 문서를 원하는 분이 얼마나 있는지 보려고 ${SAMPLE_LAST_DAY_KO}까지 다섯 가지 횟수를 세고, 그 뒤에는 세지 않아요 — ` +
  "결과 화면에 이 견본 안내가 보인 횟수, 그 안내를 누른 횟수, 이 견본이 열린 횟수(이 사이트 안에서 열었는지 함께), 끝까지 내려온 횟수, 위·아래 단추를 누른 횟수. " +
  "이 횟수에는 이름·생년월일이 실리지 않고, 연락처를 받지 않으며, 돈을 내는 일도 없어요.";
export const NOTICE_BABY =
  "견본 속 아기와 가족은 예로 지어낸 사람이에요. 성 김, 후보 서윤·하윤·다온, 2026년 12월 8일생이라는 조건을 정해 이 사이트의 계산 규칙으로 돌린 결과예요. 실제 가족의 자료가 아니에요.";
export function noticeComputedOn(day: string): string {
  return `숫자는 ${day}에 계산했어요. 그 뒤에 고친 자료가 있으면 지금 이름 평가·후보 비교 화면의 숫자와 다를 수 있어요.`;
}
/** AI·판정 문단 — 링크 두 개(만드는 방식 /about#ai · 작명 원리 /method)는 화면이 끼운다 */
export const NOTICE_AI_HEAD = "이름 뜻·글자 풀이와 설명 문장은 AI 도구로 썼고, 점수는 이 사이트의 규칙으로 계산했어요(";
export const NOTICE_AI_TAIL =
  "). 이 문서는 이름의 좋고 나쁨이나 길흉을 정하지 않고, 세 이름 가운데 하나를 골라 주지도 않아요.";
export const NOTICE_PAGES =
  "아래 견본은 A4 8쪽(본문 1~5쪽, 부록 A~C)으로 짠 문서라, 본문의 ‘3쪽’ 같은 말은 묶음 머리의 번호를 가리켜요.";

/** 묶음(쪽)마다 머리 줄 — 화면·인쇄 모두 */
export const SECTION_LINE = "견본 · 판매하지 않는 시험판 · 예로 지어낸 아기의 자료";

/** 단추 상자 */
export const CHOICE_QUESTION = "이런 문서가 있으면 쓰시겠어요?";
export const CHOICE_QUESTION_TOP_TAIL = "아래 견본을 끝까지 보고 맨 아래에서 골라도 돼요.";
export const CHOICE_EXPLAIN =
  "아직 팔지 않아요. 둘 가운데 하나를 누르면 횟수 하나만 세요. 돈을 내는 일도, 연락처를 남기는 일도, 나중에 연락드리는 일도 없어요. 언제 나온다고 약속하지도 않아요.";
export const CHOICE_WANT = "돈을 내야 해도 이런 리포트를 쓰고 싶어요";
export const CHOICE_ENOUGH = "지금 있는 이름 평가·비교 화면으로 충분해요";
export const CHOICE_THANKS =
  "눌러 주셔서 고마워요. 횟수 하나만 셌어요. 연락처를 받지 않으니 따로 알려 드리지 않아요. 이 리포트를 만들지는 아직 정하지 않았어요. 이름 평가와 후보 비교는 지금처럼 쓸 수 있어요.";
export const CHOICE_ALREADY = "이 탭에서는 이미 골라 주셨어요. 한 번만 세요.";
export const CHOICE_ENDED =
  `견본을 보고 고르는 일은 ${SAMPLE_LAST_DAY_KO}에 마쳤어요. 눌러 주신 분들 고마워요. 이름 평가와 후보 비교는 그대로 쓰실 수 있어요.`;
