"use client";

/**
 * 한자로 넣은 이름의 안내 묶음 — 입력 폼(성·이름 칸 아래)과 결과 화면(제목 아래)이 함께 쓴다(2026-12-03 — docs/plan-hanja-input-2026-11.md §28).
 * 무엇을 그릴지는 lib/hanja-name-text.ts nameNoticeView 가 정하고(문장도 그 모듈에서만), 이 컴포넌트는 그리기만 한다.
 *
 * 입력 폼(where="form")
 * - 알림 영역(role="status")은 늘 두고 안의 글만 바꾼다 — 자료를 불러오는 중·불러오지 못함만 싣는다(상태가 바뀌는 순간의 글).
 *   한자를 칠 때마다(瑞 → 瑞ㅇ → 瑞유 → 瑞潤) 읽히지 않게, 읽은 결과·고르기 안내는 라이브가 아닌 글로 두고 칸의 aria-describedby 로 잇는다.
 * - 사전에 없는 글자는 그때 끼우는 role="alert" 한 줄(작은 글씨 amber-warm-700).
 * 결과 화면(where="result")
 * - 읽은 결과 한 줄은 라이브가 아닌 <p>(새로 그려지는 결과 화면이라 처음부터 글이 든 알림 영역은 읽히지 않거나 엉뚱한 때 읽힌다) — 인쇄에 남긴다.
 * - 소리 단추 묶음과 그 위 한 줄은 인쇄하지 않는다(data-hide-print). 카드는 짧아 쪽 경계에서 가르지 않는다.
 * 공통
 * - 글자마다 단추 묶음(role="group" + 화면에 보이는 묶음 이름을 aria-labelledby 로) · 단추는 aria-pressed · 누름 영역 44px.
 *   375 폭에서 가로 스크롤 없이 접는다(flexWrap). 상태를 흐림으로 알리지 않는다. 콤보·탭 역할을 쓰지 않는다.
 */
import type { CSSProperties } from "react";

import { NAME_READING_RETRY, nameRereadFailed, type NameNoticeView } from "@/lib/hanja-name-text";

/** 읽은 결과·고르기 안내 글의 id — 입력 폼의 한자 칸이 aria-describedby 로 잇는다 */
export function noticeTextId(idBase: string): string {
  return `${idBase}-text`;
}

/** 막힘 문장의 id — 그 칸의 aria-describedby */
export function noticeAlertId(idBase: string): string {
  return `${idBase}-alert`;
}

export function HanjaNameNotice({
  view,
  where,
  idBase,
  onPick,
  onRetry,
  error = null,
}: {
  view: NameNoticeView | null;
  where: "form" | "result";
  idBase: string;
  /** 소리 단추를 눌렀다 — 키(lib/hanja-name readingKey) · 음절 */
  onPick: (key: string, syllable: string) => void;
  /** [다시 불러오기] — 자료를 받지 못했을 때(입력 폼) */
  onRetry?: () => void;
  /** 결과 화면 — 고른 소리로 다시 살펴보지 못한 까닭(서버·연결 문장) */
  error?: string | null;
}) {
  const groups = view?.groups ?? [];
  const buttons =
    groups.length > 0 ? (
      <div style={{ display: "flex", flexWrap: "wrap", gap: "10px 20px", marginTop: 8 }}>
        {groups.map((group, gi) => {
          const labelId = `${idBase}-group-${gi}`;
          return (
            <div key={group.key} style={{ minWidth: 0 }}>
              <span id={labelId} style={groupLabelStyle}>
                {group.label}
              </span>
              <div role="group" aria-labelledby={labelId} style={{ display: "flex", flexWrap: "wrap", gap: 6, marginTop: 4 }}>
                {group.options.map((option) => (
                  <button
                    key={option.syllable}
                    type="button"
                    aria-pressed={option.selected}
                    aria-label={option.label}
                    onClick={() => onPick(group.key, option.syllable)}
                    style={optionStyle(option.selected)}
                  >
                    {option.syllable}
                  </button>
                ))}
              </div>
            </div>
          );
        })}
      </div>
    ) : null;

  if (where === "result") {
    if (!view?.text) return null;
    return (
      <div className="print:break-inside-avoid" style={resultCardStyle}>
        <p style={{ ...noteText, margin: 0, color: "var(--color-text)" }}>{view.text}</p>
        {(view.hint || buttons || error) && (
          <div data-hide-print>
            {view.hint && <p style={{ ...noteText, marginTop: 6 }}>{view.hint}</p>}
            {buttons}
            {error && (
              <p role="alert" style={{ ...alertText, marginTop: 8 }}>
                {nameRereadFailed(error)}
              </p>
            )}
          </div>
        )}
      </div>
    );
  }

  return (
    <div>
      {/* 알림 영역 — 늘 문서에 두고 글만 바꾼다(빈 동안 높이 0) */}
      <p role="status" style={view?.status ? { ...noteText, marginTop: 8 } : emptyStatus}>
        {view?.status ?? ""}
      </p>
      {view?.retry && onRetry && (
        <button type="button" onClick={onRetry} style={retryButton}>
          {NAME_READING_RETRY}
        </button>
      )}
      {view?.alert && (
        <p id={noticeAlertId(idBase)} role="alert" style={{ ...alertText, marginTop: 8 }}>
          {view.alert}
        </p>
      )}
      {view?.text && (
        <p id={noticeTextId(idBase)} style={{ ...noteText, marginTop: 8 }}>
          {view.text}
        </p>
      )}
      {view?.hint && <p style={{ ...noteText, marginTop: 4 }}>{view.hint}</p>}
      {buttons}
    </div>
  );
}

const noteText: CSSProperties = {
  margin: 0,
  fontSize: 12.5,
  lineHeight: 1.6,
  color: "var(--color-text-2)",
  wordBreak: "keep-all",
};

/** 막힘·실패 문장 — 작은 글씨는 amber-warm-700(종이·흰 카드 위 4.5:1 이상 — tests/amber-contrast.test.mjs) */
const alertText: CSSProperties = { ...noteText, color: "var(--color-amber-warm-700)" };

/** 비어 있는 알림 영역 — 늘 문서에 두고 글만 바꾼다. 빈 동안 높이 0 */
const emptyStatus: CSSProperties = { margin: 0 };

const groupLabelStyle: CSSProperties = {
  display: "block",
  fontSize: 12.5,
  lineHeight: 1.5,
  fontWeight: 600,
  color: "var(--color-text)",
};

function optionStyle(selected: boolean): CSSProperties {
  return {
    appearance: "none",
    minWidth: 44,
    minHeight: 44,
    padding: "0 12px",
    borderRadius: "var(--radius-sm)",
    border: `1px solid ${selected ? "var(--color-teal)" : "var(--color-border)"}`,
    background: selected ? "var(--color-teal-50)" : "var(--color-surface)",
    color: selected ? "var(--color-teal-800)" : "var(--color-text)",
    fontFamily: "var(--font-sans)",
    fontSize: 15,
    fontWeight: selected ? 700 : 500,
    cursor: "pointer",
  };
}

const retryButton: CSSProperties = {
  appearance: "none",
  marginTop: 6,
  minHeight: 44,
  padding: "0 14px",
  background: "transparent",
  border: "1px solid var(--color-teal)",
  borderRadius: "var(--radius-sm)",
  fontFamily: "var(--font-sans)",
  fontSize: 13,
  fontWeight: 500,
  color: "var(--color-text)",
  cursor: "pointer",
};

const resultCardStyle: CSSProperties = {
  marginTop: 14,
  padding: "12px 16px",
  background: "var(--color-surface)",
  border: "1px solid var(--color-divider)",
  borderRadius: "var(--radius-md)",
};
