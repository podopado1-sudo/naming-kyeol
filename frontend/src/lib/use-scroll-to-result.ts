"use client";

import { useLayoutEffect, useRef } from "react";

/**
 * 결과가 새로 떴을 때 화면을 맨 위로 올린다(2026-12-15 review1215).
 *
 * 도구 화면은 같은 주소에서 폼을 결과로 바꿔 그려, 휴대폰에서는 폼 아래쪽 제출 단추를 누른 스크롤 위치 그대로 결과 가운데가 열렸다
 * (1위 이름과 탭이 화면 밖). 제출할 때가 아니라 **결과가 없다가 생긴 순간**에만 올린다 — 실패·0건은 폼이 남으니 그대로 두고,
 * 새로 고침·뒤로 가기로 되살린 결과(처음부터 있음)에는 손대지 않는다(결과에서 상세로 갔다가 뒤로 오면 보던 자리로 온다).
 * 남은 것: 기다리는 도중 다른 화면으로 갔다가 뒤로 오면 결과가 제출한 자리에서 열린다 — 떠난 화면에서는 돌지 않기 때문이다.
 */
export function useScrollToResult(shown: boolean): void {
  const wasShown = useRef(shown);
  useLayoutEffect(() => {
    if (shown && !wasShown.current) window.scrollTo({ top: 0, behavior: "instant" });
    wasShown.current = shown;
  }, [shown]);
}
