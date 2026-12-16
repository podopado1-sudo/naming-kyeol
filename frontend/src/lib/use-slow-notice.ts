"use client";

import { useEffect, useState } from "react";

/** 응답이 이보다 늦으면 콜드스타트 안내로 바꾼다(60초에서 api.ts 가 끊는다) */
export const SLOW_NOTICE_MS = 5_000;

/** 서버가 쉬다가 깨어나는 동안의 안내 — 모든 도구가 같은 문장을 쓴다 */
export const SERVER_WAKING_NOTICE = "서버를 깨우는 중이에요. 길게는 1분 가까이 걸릴 수 있어요.";

/**
 * 요청이 SLOW_NOTICE_MS 넘게 답이 없는지 — 요청이 끝나면 곧바로 false, 다음 요청은 처음부터 다시 센다.
 * /evaluate 는 하단 띠 하나에 오류·다시 계산·완료까지 함께 실어 이 훅을 쓰지 않고 스스로 센다(문장과 시간은 여기 것).
 */
export function useSlowNotice(loading: boolean): boolean {
  const [slow, setSlow] = useState(false);
  useEffect(() => {
    if (!loading) return;
    const timer = setTimeout(() => setSlow(true), SLOW_NOTICE_MS);
    return () => {
      clearTimeout(timer);
      setSlow(false);
    };
  }, [loading]);
  return loading && slow;
}
