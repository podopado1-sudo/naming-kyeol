/**
 * 인쇄하는 동안만 주소창에서 쿼리·해시를 걷는다(2026-12-08 — 11/26 PDF 진단 (3)).
 *
 * 브라우저는 인쇄 쪽 바닥글에 문서 주소를 찍는데, /evaluate 결과 화면의 주소에는 입력값(성·이름·생년월일·시각·한자)이 실려 있다
 * (새로 고침·뒤로 가기·주소 복사로 같은 평가를 다시 열려고 — EV-7. 평가 뒤에 걷으면 그 동작이 바뀌어 사용자 결정 몫이었다, K5).
 * Chrome 131+ 는 globals.css 인쇄 규칙의 @page 아래 여백 상자가 브라우저 바닥글을 대신하므로 이것은 그 상자를 모르는 브라우저용 받침이다.
 *
 * ⚠️ 걷는 때가 중요하다 — Chrome 은 인쇄를 시작할 때 주소를 잡아 두어, 인쇄 대화상자가 여는 beforeprint 에서 바꾸면 늦다
 *   (2026-12-08 Chrome 158 printToPDF: 문서를 읽을 때 바꾼 주소는 바닥글에 실리고, beforeprint 에서 바꾼 주소는 실리지 않았다).
 *   그래서 'PDF' 단추는 window.print() 를 부르기 **전에** 걷는다. 단축키(Ctrl+P)는 beforeprint 가 첫 기회라 그때 걷는다
 *   (Chrome 에서는 효과가 없고 여백 상자가 막는다 — 다른 브라우저에서 효과가 있는지는 확인하지 못했다).
 *
 * ⚠️ Next 가 패치한 history.replaceState 는 넘긴 state 에 `__NA`·`_N` 이 있으면 라우터를 건드리지 않고, 없으면 그 주소로
 *   복원 동작(ACTION_RESTORE)을 해 useSearchParams 가 바뀐다 — /evaluate 는 쿼리가 바뀌면 다시 평가하거나 빈 폼을 보인다.
 *   그래서 지금 state 를 그대로 넘기고, 그 표시가 없으면(라우터가 기록을 아직 잡지 않음) 걷지 않는다.
 *   EvaluateClient 의 replaceUrl 이 일부러 null 을 넘기는 것(라우터가 주소를 알아야 한다)과 반대 경우다.
 */

export interface PrintUrlHistory {
  readonly state: unknown;
  replaceState(data: unknown, unused: string, url?: string | null): void;
}

export interface PrintUrlLocation {
  readonly pathname: string;
  readonly search: string;
  readonly hash: string;
}

/** 라우터를 건드리지 않고 바꿀 수 있는 기록인가 — Next 앱 라우터가 남긴 표시(__NA·_N) */
export function isRouterHistoryState(state: unknown): boolean {
  if (!state || typeof state !== "object") return false;
  const s = state as { __NA?: unknown; _N?: unknown };
  return Boolean(s.__NA || s._N);
}

/**
 * 주소에서 쿼리·해시를 걷고, 되돌리는 함수를 준다. 걷을 것이 없거나 걷을 수 없으면 null.
 * 되돌리기는 한 번만 일하고, 그사이 주소가 다른 것으로 바뀌었으면(다른 평가·빈 폼) 건드리지 않는다.
 */
export function stripUrlForPrint(history: PrintUrlHistory, location: PrintUrlLocation): (() => void) | null {
  if (!location.search && !location.hash) return null;
  if (!isRouterHistoryState(history.state)) return null;
  const original = location.pathname + location.search + location.hash;
  const stripped = location.pathname;
  history.replaceState(history.state, "", stripped);
  let done = false;
  return () => {
    if (done) return;
    done = true;
    if (location.pathname + location.search + location.hash !== stripped) return;
    history.replaceState(history.state, "", original);
  };
}
