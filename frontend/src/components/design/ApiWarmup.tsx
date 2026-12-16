/**
 * ApiWarmup — 화면이 뜨면 백엔드를 한 번 깨운다 (출력 없음, 같은 탭에서는 10분에 한 번).
 *
 * 왜 있나(2026-10-21): Render Free 콜드스타트 때문에 첫 평가가 30초 가까이 멈춘 듯 보였다(감사 UX-1).
 * 사용자가 이름·출생일을 입력하는 10~30초 동안 미리 깨워 대기를 숨긴다.
 * 호출 대상과 리미터 이유는 lib/api.ts warmUpApi 주석 참고.
 * 백엔드를 부르는 도구 화면은 모두 단다(2026-12-16 — 쌍둥이·이중 이름·부모·희귀 성씨·순우리말·창의·3글자에는 없었다).
 * /company 는 화면이 뜰 때 업종 목록을 스스로 받아 와서(같은 주소) 따로 달지 않는다.
 */
"use client";

import { useEffect } from "react";
import { warmUpApi } from "@/lib/api";

const SESSION_KEY = "nameform:api-warmup:v1";
/** 이 탭에서 마지막으로 깨운 뒤 이만큼 지났으면 다시 깨운다 — 서버는 15분 쉬면 잠든다(옛 값 "1" 은 아주 오래전으로 읽힌다) */
const WARM_FOR_MS = 10 * 60 * 1000;

export function ApiWarmup() {
  useEffect(() => {
    try {
      const now = Date.now();
      const age = now - Number(window.sessionStorage.getItem(SESSION_KEY));
      if (age >= 0 && age < WARM_FOR_MS) return;
      window.sessionStorage.setItem(SESSION_KEY, String(now));
    } catch {
      // 저장소를 쓸 수 없는 환경(사생활 보호 모드 등) — 화면마다 한 번 깨워도 비용이 작다
    }
    warmUpApi();
  }, []);

  return null;
}

export default ApiWarmup;
