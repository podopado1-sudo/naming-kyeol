"use client";

import { useState, type ReactNode } from "react";

/**
 * 그 자리에서 펼치고 접는 칸(2026-12-28) — 누른 카드 안에서 아래로 열리고, 여닫는 도중에 다시 누르면 그 자리에서 되돌아간다
 * (keyframes 가 아니라 CSS transition — globals.css .nk-fold). 여는 단추(aria-expanded)는 부르는 쪽에 둔다.
 * 내용은 처음 펼칠 때 그리고 그 뒤로 남긴다 — 접힌 카드의 한자까지 미리 그리면 보지도 않은 한자 서체 조각을 내려받는다.
 * 접힌 동안은 visibility: hidden 이라 키보드 초점·화면 낭독기·인쇄에 나오지 않는다. 기기가 '움직임 줄이기'면 바로 열린다.
 * /evaluate·/compare 결과와 /report-sample 에는 쓰지 않는다(견본 화면을 걷는 2027-01-18 까지 그 화면들은 그대로 둔다)
 */
export function Foldout({ open, children }: { open: boolean; children: ReactNode }) {
  const [drawn, setDrawn] = useState(open);
  if (open && !drawn) setDrawn(true);
  return (
    <div className="nk-fold" data-open={open ? "true" : "false"}>
      <div className="nk-fold-inner">{drawn && children}</div>
    </div>
  );
}
