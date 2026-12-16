"use client";

import { SERVER_WAKING_NOTICE, useSlowNotice } from "@/lib/use-slow-notice";

/**
 * 하단 띠 — 응답이 5초 넘게 없으면 서버를 깨우는 중이라고 알린다(2026-12-16, 점검 목록 screen-3).
 *
 * 옛 도구 화면은 단추의 '추천 생성 중...' 뿐이라, 서버가 쉬고 있으면 1분 가까이 까닭 없이 멈춘 듯 보였다.
 * 단추 아래가 아니라 화면에 붙인다 — 휴대폰에서는 누른 단추가 화면 맨 아래에 있어 그 아래 글이 보이지 않는다(/evaluate 하단 띠와 같은 모양).
 * 알림 영역(role="status")은 늘 문서에 두고 안의 글만 바꾼다 — 폼이 있는 동안 조건 없이 그릴 것.
 * 누를 것이 없어 클릭을 가로채지 않고, position: fixed 라 인쇄에서는 숨긴다.
 */
export function SlowServerNotice({ loading }: { loading: boolean }) {
  const slow = useSlowNotice(loading);
  return (
    <div
      role="status"
      aria-live="polite"
      data-hide-print
      style={{
        position: "fixed",
        bottom: 24,
        left: 16,
        right: 16,
        zIndex: 100,
        display: "flex",
        justifyContent: "center",
        pointerEvents: "none",
      }}
    >
      {slow && (
        <div
          style={{
            boxSizing: "border-box",
            textAlign: "center",
            lineHeight: 1.5,
            background: "var(--color-navy)",
            color: "#fff",
            padding: "10px 20px",
            borderRadius: 16,
            fontSize: 13,
            boxShadow: "var(--shadow-md)",
          }}
        >
          {SERVER_WAKING_NOTICE}
        </div>
      )}
    </div>
  );
}
