"use client";

// 리포트 견본 입구(2027-01-17 까지 — lib/report-sample.ts) — /evaluate 결과 '다음 단계' 카드와 /compare 결과 꼬리말 한 줄.
// 둘 다 쿼리 없는 새 창 링크(<a target="_blank" rel="noopener"> — next/link 아님, 새 창이라 광고 경계 가드가 보지 않는다).
// 화면에 절반 넘게 들어오면 sample-card-*, 누르면 sample-open-* 를 한 번 센다. 끝 시각 뒤에는 그리지 않는다(기기 시계).

import { useEffect, useRef, useSyncExternalStore, type CSSProperties } from "react";

import { trackInterest } from "@/lib/api";
import {
  CARD_LINE2,
  CARD_LINE3,
  CARD_TITLE,
  COMPARE_LINK_TAIL,
  COMPARE_LINK_TEXT,
  SAMPLE_PATH,
  sampleOpen,
  type InterestKey,
} from "@/lib/report-sample";

const subscribeNever = () => () => {};

/** 끝 시각 전인가 — 서버 그림에서는 false(입구를 HTML 에 싣지 않는다), 브라우저에서는 기기 시계로 */
export function useSampleOpen(): boolean {
  return useSyncExternalStore(subscribeNever, () => sampleOpen(), () => false);
}

/** 요소가 화면에 threshold 이상 들어오면 그 키를 한 번 센다(탭마다 한 번은 claimInterest 가 지킨다).
 *  rootMargin 은 화면 판정 상자를 넓힌다 — 끝 표지는 위로 크게 넓혀 '화면 아래 끝보다 위에 있으면' 센다(한 번에 건너뛰어도) */
export function useSeenOnce<T extends Element>(key: InterestKey, threshold = 0.5, rootMargin?: string) {
  const ref = useRef<T | null>(null);
  useEffect(() => {
    const el = ref.current;
    if (!el || typeof IntersectionObserver === "undefined") return;
    const io = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting && e.intersectionRatio >= threshold)) {
          io.disconnect();
          trackInterest(key);
        }
      },
      { threshold, rootMargin },
    );
    io.observe(el);
    return () => io.disconnect();
  }, [key, threshold, rootMargin]);
  return ref;
}

function openHandlers(key: InterestKey) {
  return {
    onClick: () => trackInterest(key),
    // 가운데 단추로 새 탭에 열 때(click 사건이 나지 않는다)
    onAuxClick: (e: React.MouseEvent) => {
      if (e.button === 1) trackInterest(key);
    },
  };
}

export function ReportSampleCard({ linkStyle, subStyle }: { linkStyle: CSSProperties; subStyle: CSSProperties }) {
  const open = useSampleOpen();
  if (!open) return null;
  return <SampleCardLink linkStyle={linkStyle} subStyle={subStyle} />;
}

function SampleCardLink({ linkStyle, subStyle }: { linkStyle: CSSProperties; subStyle: CSSProperties }) {
  const ref = useSeenOnce<HTMLAnchorElement>("sample-card-evaluate");
  return (
    <a ref={ref} href={SAMPLE_PATH} target="_blank" rel="noopener" style={linkStyle} {...openHandlers("sample-open-evaluate")}>
      <span>
        <span style={{ fontSize: 14.5, fontWeight: 600 }}>{CARD_TITLE}</span>
        <span style={subStyle}>{CARD_LINE2}</span>
        <span style={subStyle}>{CARD_LINE3}</span>
      </span>
      <span aria-hidden style={{ color: "var(--color-teal)" }}>
        ↗
      </span>
    </a>
  );
}

export function ReportSampleCompareLine({ style }: { style: CSSProperties }) {
  const open = useSampleOpen();
  if (!open) return null;
  return <CompareLine style={style} />;
}

function CompareLine({ style }: { style: CSSProperties }) {
  const ref = useSeenOnce<HTMLParagraphElement>("sample-card-compare");
  return (
    <p ref={ref} data-hide-print style={style}>
      <a
        href={SAMPLE_PATH}
        target="_blank"
        rel="noopener"
        className="underline underline-offset-2"
        {...openHandlers("sample-open-compare")}
      >
        {COMPARE_LINK_TEXT}
      </a>
      {COMPARE_LINK_TAIL}
    </p>
  );
}
