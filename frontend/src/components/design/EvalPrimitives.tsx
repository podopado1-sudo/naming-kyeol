/**
 * EvalPrimitives — Evaluate 공유 atoms (5요소 chip, ScoreBar, BreakdownPanel, NotesList)
 * Source: NameForm_design/src/EvalPrimitives.jsx (Claude Design 산출물)
 *
 * 등급 뱃지(옛 ConfBadgeE — S/A/B/D 만 있어 백엔드 C 등급이 오면 빈 뱃지였다)는 2026-10-22 S7 에
 * DetailHanja 의 ResourceGradeBadge(size="sm")로 합쳤다 — 자원오행 판정 등급 R·V·X·U.
 */
"use client";

import type { ReactNode } from "react";
import { FIVE_EL } from "./DetailPrimitives";
import { SectionHead } from "./DetailPrimitives";
import { isCautionNote } from "@/lib/note-polarity";
import { formatSignedPoints, signedPointsClass } from "@/lib/signed-points";

// ============================================================
// ElementChip — 5요소 chip (FIVE_EL 토큰)
// ============================================================
export function ElementChip({ el }: { el?: string }) {
  if (!el) return null;
  const def = FIVE_EL[el];
  if (!def) return null;
  return (
    <span
      style={{
        display: "inline-flex",
        alignItems: "center",
        fontSize: 11,
        fontWeight: 600,
        padding: "2px 8px",
        borderRadius: 6,
        background: def.tintBg,
        color: def.text,
        whiteSpace: "nowrap",
        lineHeight: 1.5,
        fontFamily: "var(--font-sans)",
      }}
    >
      <span
        style={{
          fontFamily: "var(--font-serif)",
          fontSize: 12,
          marginRight: 1,
        }}
      >
        {def.label}
      </span>
      <span style={{ margin: "0 2px" }}>·</span>
      <span>{def.name}</span>
    </span>
  );
}

// ============================================================
// ScoreBar — 분기 색상 (80%+ high / 60%+ mid / else low)
// ============================================================
export function ScoreBar({
  label,
  value,
  max,
  bonus,
  detail,
}: {
  label: string;
  value: number;
  max: number;
  bonus?: boolean;
  /** 이 점수가 나온 까닭 한두 문장(/evaluate — 서버 `explain`, 2026-12-08). 막대 아래 줄 전체 폭에 그린다(인쇄에도 찍힌다) */
  detail?: string | null;
}) {
  const pct = max > 0 ? Math.max(2, (value / max) * 100) : 0;
  const ratio = max > 0 ? value / max : 1;
  let color: string, tint: string;
  if (ratio >= 0.8) {
    color = "var(--color-score-high)";
    tint = "rgba(74,124,89,0.14)";
  } else if (ratio >= 0.6) {
    color = "var(--color-score-mid)";
    tint = "rgba(91,127,170,0.14)";
  } else {
    color = "var(--color-score-low)";
    tint = "rgba(181,135,76,0.16)";
  }
  void tint;

  return (
    // 모바일(≤480px)에서는 라벨·값 1줄 + 막대 1줄로 접힌다 — BreakdownPanel의 EVAL_BAR_CSS
    <div
      className="eval-score-bar"
      style={{
        display: "grid",
        // 150px — '전통 81수리(참고)/15'가 한 줄에 들어가는 폭
        gridTemplateColumns: "150px 1fr 64px",
        alignItems: "center",
        columnGap: 14,
      }}
    >
      <div
        style={{
          fontSize: 13,
          color: "var(--color-text)",
          fontWeight: 500,
        }}
      >
        {label}
        {max > 0 && (
          <span
            style={{
              color: "var(--color-text-3)",
              fontWeight: 400,
              marginLeft: 4,
              fontFamily: "Inter",
              fontVariantNumeric: "tabular-nums",
            }}
          >
            /{max}
          </span>
        )}
      </div>
      {/* 가감 행(만점 없음 — 성씨 리듬 보정·톤·성별 보너스·감점)은 막대가 없어 빈 회색 트랙이 0% 막대처럼 보였다(2026-11-27 런타임 검증) —
          칸 자리는 두고 트랙은 그리지 않는다 */}
      <div
        className="eval-score-bar__track"
        aria-hidden={max > 0 ? undefined : true}
        style={{
          height: 12,
          background: max > 0 ? "rgba(43,43,43,0.06)" : "transparent",
          borderRadius: 6,
          overflow: "hidden",
          position: "relative",
        }}
      >
        {max > 0 && (
          <div
            style={{
              width: pct + "%",
              height: "100%",
              background: color,
              opacity: 0.75,
              borderRadius: 6,
              transition: "width 480ms cubic-bezier(.2,.6,.2,1)",
            }}
          />
        )}
      </div>
      {/* 가점·감점 행은 부호와 색을 값으로 — /name 미학 점수 카드와 같은 규칙(lib/signed-points.ts: 가점 teal · 감점 amber-warm-700).
          옛 화면은 '-10'·'-20' 도 다른 행과 같은 글자색이었다(2026-11-27 런타임 검증) */}
      <div
        className={bonus ? signedPointsClass(value) : undefined}
        style={{
          fontFamily: "Inter",
          fontVariantNumeric: "tabular-nums",
          fontSize: 13,
          fontWeight: 600,
          color: bonus ? undefined : "var(--color-text)",
          textAlign: "right",
          letterSpacing: "-0.01em",
        }}
      >
        {bonus
          ? formatSignedPoints(value)
          : max > 0
            ? `${value}/${max}`
            : `${value}`}
      </div>
      {/* 풀이 문장 — 위치를 정하지 않고 줄 전체 폭만 준다: 넓은 화면은 둘째 줄, 접힌 모바일은 막대(둘째 줄 고정) 다음 셋째 줄,
          막대를 숨긴 가감 행은 둘째 줄(자동 배치가 빈 줄을 채운다) */}
      {detail && (
        <p
          className="eval-score-bar__detail"
          style={{
            gridColumn: "1 / -1",
            margin: "2px 0 0",
            fontSize: 12.5,
            lineHeight: 1.6,
            color: "var(--color-text-2)",
            wordBreak: "keep-all",
          }}
        >
          {detail}
        </p>
      )}
    </div>
  );
}

// ============================================================
// NotesList — 좋은 점은 청록 ✓, 감점·주의·참고는 중립 막대
// ============================================================

// 감점·주의·참고 노트 판정은 lib/note-polarity.ts — 키워드 목록과 근거는 그 파일 머리 주석,
// 사례표는 tests/note-polarity.test.mjs (React 없이 node --test로 검사하려고 뺐다)

export function NotesList({ items }: { items?: string[] }) {
  if (!items || items.length === 0) return null;
  return (
    <ul
      style={{
        margin: "16px 0 0",
        padding: 0,
        listStyle: "none",
        display: "flex",
        flexDirection: "column",
        gap: 8,
      }}
    >
      {items.map((it, i) => {
        const caution = isCautionNote(it);
        return (
          <li
            key={i}
            style={{
              position: "relative",
              paddingLeft: 22,
              fontSize: 13.5,
              lineHeight: 1.65,
              color: "var(--color-text-2)",
            }}
          >
            <svg
              viewBox="0 0 14 14"
              width="12"
              height="12"
              style={{
                position: "absolute",
                left: 0,
                top: 6,
                color: caution ? "var(--color-text-3)" : "var(--color-teal)",
              }}
              fill="none"
              aria-hidden="true"
            >
              {caution ? (
                <path
                  d="M3.5 7 L10.5 7"
                  stroke="currentColor"
                  strokeWidth="1.6"
                  strokeLinecap="round"
                />
              ) : (
                <path
                  d="M2.5 7.5 L5.5 10.5 L11.5 3.5"
                  stroke="currentColor"
                  strokeWidth="1.4"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                />
              )}
            </svg>
            {it}
          </li>
        );
      })}
    </ul>
  );
}

// ============================================================
// BreakdownPanel — Section + ScoreBar 묶음
// ============================================================
export function BreakdownPanel({
  title,
  total,
  rows,
  notes,
  footer,
}: {
  title: string;
  total: number;
  rows: { label: string; value: number; max: number; bonus?: boolean; detail?: string | null }[];
  notes?: string[];
  footer?: ReactNode;
}) {
  // 풀이 문장이 붙은 표는 행 사이를 조금 더 띄운다(막대·문장이 다음 행 라벨과 붙어 보이지 않게)
  const hasDetail = rows.some((r) => r.detail);
  return (
    <div>
      <SectionHead title={`${title} — ${total}점 / 100점`} />
      <div
        className="eval-breakdown"
        style={{
          background: "var(--color-surface)",
          borderRadius: "var(--radius-lg)",
          boxShadow: "var(--shadow-sm)",
          padding: "24px 26px",
        }}
      >
        <div style={{ display: "flex", flexDirection: "column", gap: hasDetail ? 16 : 10 }}>
          {rows.map((r, i) => (
            <ScoreBar key={i} {...r} />
          ))}
        </div>
        <NotesList items={notes} />
        {footer}
      </div>
      <style>{EVAL_BAR_CSS}</style>
    </div>
  );
}

// 360px 기기에서 라벨 150px + 값 64px를 빼면 막대가 25px로 짓눌렸다(감사 UX-2) —
// 480px 이하에서는 라벨·값을 위 줄, 막대를 아래 줄 전체 폭으로 둔다.
const EVAL_BAR_CSS = `
  @media (max-width: 480px) {
    .eval-breakdown { padding: 20px 16px !important; }
    .eval-score-bar {
      grid-template-columns: 1fr auto !important;
      row-gap: 6px;
    }
    .eval-score-bar__track { grid-column: 1 / -1; grid-row: 2; }
    /* 가감 행(만점 없음)은 막대 줄이 비어 있어 접힌 둘째 줄을 두지 않는다 */
    .eval-score-bar__track[aria-hidden="true"] { display: none; }
  }
`;
