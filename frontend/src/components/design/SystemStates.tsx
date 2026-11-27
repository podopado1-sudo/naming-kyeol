/**
 * SystemStates — 4 system status screens (NotFound 404 / Loading / Empty / ServerError 500)
 * Source: NameForm_design/src/SystemStates.jsx (Claude Design 산출물)
 *
 * 변환 사항:
 *   - React.useState → 명시적 import
 *   - window 글로벌 → ES Module export
 *   - 모든 화면이 PaperBg 안에 Card 패턴
 */
"use client";

import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";
import { usePathname } from "next/navigation";
import { useEffect, useId, useRef, useState, type CSSProperties, type ReactNode } from "react";
import { Button } from "./Primitives";

// ============================================================
// Helpers
// ============================================================
function PaperBg({
  children,
  style,
}: {
  children: ReactNode;
  style?: CSSProperties;
}) {
  return (
    <div
      style={{
        position: "relative",
        width: "100%",
        minHeight: "100vh",
        background: "var(--color-background)",
        overflow: "hidden",
        ...style,
      }}
    >
      <svg
        aria-hidden="true"
        data-hide-print
        style={{
          position: "absolute",
          inset: 0,
          width: "100%",
          height: "100%",
          pointerEvents: "none",
          opacity: 0.06,
        }}
      >
        <filter id="paperGrain">
          <feTurbulence
            type="fractalNoise"
            baseFrequency="0.85"
            numOctaves="2"
            seed="5"
          />
          <feColorMatrix values="0 0 0 0 0.16  0 0 0 0 0.13  0 0 0 0 0.10  0 0 0 1 0" />
        </filter>
        <rect width="100%" height="100%" filter="url(#paperGrain)" />
      </svg>
      <div style={{ position: "relative", width: "100%", minHeight: "100vh" }}>
        {children}
      </div>
    </div>
  );
}

function Eyebrow({
  children,
  color = "var(--color-text-3)",
}: {
  children: ReactNode;
  color?: string;
}) {
  return (
    <div
      style={{
        fontFamily: "Inter, var(--font-sans)",
        fontSize: 11,
        fontWeight: 500,
        letterSpacing: "0.18em",
        textTransform: "uppercase",
        color,
      }}
    >
      {children}
    </div>
  );
}

function Card({
  children,
  style,
}: {
  children: ReactNode;
  style?: CSSProperties;
}) {
  return (
    <div
      style={{
        width: "100%",
        maxWidth: 480,
        background: "var(--color-surface)",
        borderRadius: "var(--radius-lg)",
        border: "1px solid var(--color-border)",
        boxShadow: "var(--shadow-md)",
        padding: "40px 36px",
        ...style,
      }}
    >
      {children}
    </div>
  );
}

/**
 * Mascot — 붓요정 실사 이미지 (Midjourney 생성)
 * 이전 추상 SVG → /brush-sprite.png 로 통일.
 * pose prop은 호환성 위해 유지 (현재 동일 이미지, 향후 표정별 PNG 추가 시 확장).
 *
 * "puzzled" 포즈는 살짝 회전시켜 어리둥절한 분위기를 흉내.
 */
function Mascot({
  pose = "default",
  size = 84,
  style,
}: {
  pose?: "default" | "puzzled" | "reading";
  size?: number;
  style?: CSSProperties;
}) {
  return (
    <div
      style={{
        width: size,
        height: size * 1.4,
        position: "relative",
        ...style,
      }}
      aria-hidden="true"
    >
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img
        src="/brush-sprite.png"
        alt=""
        style={{
          width: "100%",
          height: "100%",
          objectFit: "contain",
          transform: pose === "puzzled" ? "rotate(-6deg)" : undefined,
          filter: "drop-shadow(0 6px 12px rgba(44, 42, 38, 0.10))",
        }}
      />
      {pose === "puzzled" && (
        <span
          aria-hidden
          style={{
            position: "absolute",
            top: -4,
            right: -8,
            fontFamily: "var(--font-mono)",
            fontSize: size * 0.28,
            fontWeight: 700,
            color: "var(--color-vermilion)",
            transform: "rotate(8deg)",
            lineHeight: 1,
          }}
        >
          ?
        </span>
      )}
    </div>
  );
}

function CommonCTAs({
  primary = "홈으로 돌아가기",
  secondary = "도움말 보기",
  primaryHref = "/",
  secondaryHref = "#",
}: {
  primary?: string;
  secondary?: string;
  primaryHref?: string;
  secondaryHref?: string;
}) {
  return (
    <div
      style={{
        display: "flex",
        flexDirection: "column",
        gap: 10,
        marginTop: 28,
      }}
    >
      <Link href={primaryHref} style={{ textDecoration: "none" }}>
        <Button
          variant="primary"
          style={{ width: "100%", padding: "14px 22px" }}
        >
          {primary}
        </Button>
      </Link>
      <Link href={secondaryHref} style={{ textDecoration: "none" }}>
        <Button
          variant="secondary"
          style={{ width: "100%", padding: "14px 22px" }}
        >
          {secondary}
        </Button>
      </Link>
    </div>
  );
}

// ============================================================
// Frame 1 — 404 Not Found
// ============================================================
export function NotFoundScreen() {
  const items = [
    { label: "이름 추천 받기", href: "/search" },
    { label: "이름 평가 받기", href: "/evaluate" },
    { label: "이름의 결에 대하여", href: "/about" },
  ];

  return (
    <PaperBg>
      {/* 2026-11-27: 마스코트는 화면 기준 absolute(left 8%)라 카드(가운데, 최대 480px)와 떨어지려면 폭이 약 771px 이상이어야 한다
          (0.08W + 84 ≤ (W − 480) / 2). 휴대폰 폭(375)에서는 카드 머리표 '404' 글자를 덮어 '· NOT FOUND'만 읽혔다 —
          768px 미만에서는 그리지 않는다(장식 — aria-hidden) */}
      <div
        className="hidden md:block"
        style={{ position: "absolute", top: "12%", left: "8%" }}
      >
        <Mascot
          pose="puzzled"
          size={84}
          style={{ opacity: 0.7, transform: "scale(0.95)" }}
        />
      </div>
      <div
        style={{
          display: "flex",
          justifyContent: "center",
          paddingTop: "16vh",
          paddingBottom: 40,
          paddingInline: 24,
        }}
      >
        <Card>
          <Eyebrow>404 · Not Found</Eyebrow>
          <h1
            style={{
              fontFamily: "var(--font-sans)",
              fontSize: 30,
              fontWeight: 500,
              lineHeight: 1.3,
              marginTop: 12,
              marginBottom: 14,
              letterSpacing: "-0.015em",
            }}
          >
            그 이름은 아직
            <br />
            만나지 못했어요
          </h1>
          <p
            style={{
              fontSize: 15,
              color: "var(--color-text-2)",
              lineHeight: 1.65,
              margin: 0,
            }}
          >
            찾으시는 페이지가 사라졌거나, 주소가 잘못 입력된 것 같아요.
          </p>

          <div
            style={{
              marginTop: 24,
              background: "var(--color-background)",
              borderRadius: "var(--radius-md)",
              padding: "18px 20px",
              border: "1px solid var(--color-divider)",
            }}
          >
            <div
              style={{
                fontSize: 12,
                color: "var(--color-text-3)",
                letterSpacing: "0.08em",
                textTransform: "uppercase",
                fontFamily: "Inter, var(--font-sans)",
                marginBottom: 10,
              }}
            >
              자주 찾는 경로
            </div>
            {items.map((it, i) => (
              <Link
                key={i}
                href={it.href}
                style={{
                  display: "flex",
                  alignItems: "center",
                  justifyContent: "space-between",
                  padding: "10px 0",
                  borderTop:
                    i === 0 ? "none" : "1px dashed var(--color-divider)",
                  fontSize: 14,
                  color: "var(--color-text)",
                  textDecoration: "none",
                }}
              >
                <span
                  style={{ flex: 1, minWidth: 0, whiteSpace: "nowrap" }}
                >
                  {it.label}
                </span>
                <span style={{ color: "var(--color-teal)" }}>→</span>
              </Link>
            ))}
          </div>

          {/* 2026-11-03: 기본 둘째 버튼 '도움말 보기'는 href="#"(제자리)였다 — 404 에서는 작명 가이드로 */}
          <CommonCTAs secondary="작명 가이드 보기" secondaryHref="/guide" />
        </Card>
      </div>
    </PaperBg>
  );
}

// ============================================================
// Frame 2 — Loading
// ============================================================
function ProgressRing({
  progress = 0.62,
  size = 140,
}: {
  progress?: number;
  size?: number;
}) {
  const r = (size - 16) / 2;
  const c = 2 * Math.PI * r;
  return (
    <div style={{ position: "relative", width: size, height: size }}>
      <svg
        width={size}
        height={size}
        style={{ transform: "rotate(-90deg)" }}
      >
        <circle
          cx={size / 2}
          cy={size / 2}
          r={r}
          fill="none"
          stroke="var(--color-teal-50)"
          strokeWidth="4"
        />
        <circle
          cx={size / 2}
          cy={size / 2}
          r={r}
          fill="none"
          stroke="var(--color-teal)"
          strokeWidth="4"
          strokeLinecap="round"
          strokeDasharray={c}
          strokeDashoffset={c * (1 - progress)}
        />
      </svg>
      <div
        style={{
          position: "absolute",
          inset: 0,
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
        }}
      >
        <div
          style={{
            fontFamily: "var(--font-serif)",
            fontSize: 38,
            color: "var(--color-teal)",
            animation: "kSpin 4s linear infinite",
            transformOrigin: "50% 55%",
          }}
        >
          ✦
        </div>
      </div>
    </div>
  );
}

function StepBullet({ status }: { status: "done" | "active" | "pending" }) {
  if (status === "done") {
    return (
      <div
        style={{
          width: 18,
          height: 18,
          borderRadius: 999,
          background: "var(--color-teal)",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          flexShrink: 0,
        }}
      >
        <svg width="10" height="10" viewBox="0 0 10 10" fill="none">
          <path
            d="M2 5l2 2 4-4"
            stroke="white"
            strokeWidth="1.5"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </svg>
      </div>
    );
  }
  if (status === "active") {
    return (
      <div
        style={{
          width: 18,
          height: 18,
          borderRadius: 999,
          background: "var(--color-teal-50)",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          flexShrink: 0,
        }}
      >
        <div
          style={{
            width: 8,
            height: 8,
            borderRadius: 999,
            background: "var(--color-teal)",
            animation: "kPulse 1.4s ease-in-out infinite",
          }}
        />
      </div>
    );
  }
  return (
    <div
      style={{
        width: 18,
        height: 18,
        borderRadius: 999,
        border: "1.5px solid var(--color-border)",
        flexShrink: 0,
      }}
    />
  );
}

export function LoadingScreen() {
  const steps = [
    { label: "한자 후보 분석", time: "1.2s", status: "done" as const },
    { label: "음운 리듬 평가", time: "2.4s", status: "active" as const },
    { label: "사주 조화 계산", time: "—", status: "pending" as const },
  ];
  return (
    <PaperBg>
      <style>{`
        @keyframes kSpin { from { transform: rotate(0deg); } to { transform: rotate(360deg); } }
        @keyframes kPulse { 0%, 100% { transform: scale(1); opacity: 1; } 50% { transform: scale(1.35); opacity: 0.45; } }
      `}</style>
      <div
        style={{
          display: "flex",
          justifyContent: "center",
          paddingTop: "16vh",
          paddingBottom: 40,
          paddingInline: 24,
        }}
      >
        <Card style={{ padding: "44px 36px 36px" }}>
          <div
            style={{
              display: "flex",
              flexDirection: "column",
              alignItems: "center",
              textAlign: "center",
            }}
          >
            <ProgressRing progress={0.62} />
            <h1
              style={{
                fontFamily: "var(--font-sans)",
                fontSize: 22,
                fontWeight: 500,
                marginTop: 24,
                marginBottom: 6,
                letterSpacing: "-0.01em",
              }}
            >
              이름을 분석하고 있어요
            </h1>
            <p
              style={{
                fontSize: 13,
                color: "var(--color-text-2)",
                margin: 0,
              }}
            >
              보통 5초 안에 끝나요
            </p>
          </div>

          <div
            style={{
              marginTop: 28,
              background: "var(--color-background)",
              borderRadius: "var(--radius-md)",
              padding: "18px 20px",
              border: "1px solid var(--color-divider)",
              display: "flex",
              flexDirection: "column",
              gap: 12,
            }}
          >
            {steps.map((s, i) => (
              <div
                key={i}
                style={{
                  display: "flex",
                  alignItems: "center",
                  gap: 12,
                }}
              >
                <StepBullet status={s.status} />
                <div
                  style={{
                    fontSize: 14,
                    color:
                      s.status === "pending"
                        ? "var(--color-text-3)"
                        : "var(--color-text)",
                    fontWeight: s.status === "active" ? 600 : 400,
                    flex: 1,
                  }}
                >
                  {s.label}
                </div>
                <div
                  style={{
                    fontFamily: "Inter, var(--font-mono)",
                    fontSize: 12,
                    color:
                      s.status === "pending"
                        ? "var(--color-text-3)"
                        : "var(--color-text-2)",
                    letterSpacing: "0.02em",
                  }}
                >
                  {s.time}
                </div>
              </div>
            ))}
          </div>

          <p
            style={{
              marginTop: 20,
              fontSize: 12,
              color: "var(--color-text-3)",
              textAlign: "center",
            }}
          >
            결과는 자동 저장되며, 새로고침해도 안전해요
          </p>
          <div
            style={{
              display: "flex",
              justifyContent: "center",
              marginTop: 8,
            }}
          >
            <Link
              href="/"
              style={{
                fontSize: 13,
                color: "var(--color-text-2)",
                textDecoration: "none",
              }}
            >
              ← 다른 조건으로 돌아가기
            </Link>
          </div>
        </Card>
      </div>
    </PaperBg>
  );
}

// ============================================================
// Frame 3 — Empty Result
// ============================================================
export function EmptyResultScreen({
  chips = ["기피 한자 줄이기", "톤 범위 넓히기", "세대 중립 강도 낮추기"],
  onRevise,
}: {
  chips?: string[];
  onRevise?: () => void;
}) {
  return (
    <PaperBg>
      <div style={{ position: "absolute", top: "12%", right: "8%" }}>
        <Mascot
          pose="reading"
          size={84}
          style={{ opacity: 0.7, transform: "scale(0.95)" }}
        />
      </div>
      <div
        style={{
          display: "flex",
          justifyContent: "center",
          paddingTop: "16vh",
          paddingBottom: 40,
          paddingInline: 24,
        }}
      >
        <Card>
          <Eyebrow>Result · Empty</Eyebrow>
          <h1
            style={{
              fontFamily: "var(--font-sans)",
              fontSize: 28,
              fontWeight: 500,
              lineHeight: 1.35,
              marginTop: 12,
              marginBottom: 14,
              letterSpacing: "-0.015em",
            }}
          >
            이번엔 어울리는 이름을
            <br />
            찾지 못했어요
          </h1>
          <p
            style={{
              fontSize: 15,
              color: "var(--color-text-2)",
              lineHeight: 1.65,
              margin: 0,
            }}
          >
            조건이 너무 까다로워서 후보가 모두 걸러졌어요.
            <br />한 가지만 살짝 풀어볼까요?
          </p>

          <div
            style={{
              marginTop: 24,
              background: "var(--color-background)",
              borderRadius: "var(--radius-md)",
              padding: "18px 20px",
              border: "1px solid var(--color-divider)",
            }}
          >
            <div
              style={{
                fontSize: 12,
                color: "var(--color-text-3)",
                letterSpacing: "0.08em",
                textTransform: "uppercase",
                fontFamily: "Inter, var(--font-sans)",
                marginBottom: 12,
              }}
            >
              이런 조건을 조정해보세요
            </div>
            <div
              style={{
                display: "flex",
                gap: 8,
                overflowX: "auto",
                paddingBottom: 4,
                scrollbarWidth: "thin",
              }}
            >
              {chips.map((label, i) => (
                <button
                  key={i}
                  type="button"
                  onClick={onRevise}
                  style={{
                    appearance: "none",
                    flexShrink: 0,
                    padding: "8px 14px",
                    fontSize: 13,
                    fontFamily: "var(--font-sans)",
                    background: "var(--color-surface)",
                    border: "1px solid var(--color-teal-100)",
                    borderRadius: 999,
                    color: "var(--color-teal)",
                    cursor: "pointer",
                    whiteSpace: "nowrap",
                    fontWeight: 500,
                  }}
                >
                  {label}
                </button>
              ))}
            </div>
          </div>

          <CommonCTAs
            primary="조건 수정하러 가기"
            secondary="다른 경로로 작명하기"
            primaryHref="/"
            secondaryHref="/"
          />
        </Card>
      </div>
    </PaperBg>
  );
}

// ============================================================
// Frame 4 — Error (app/error.tsx — 렌더 중 예외)
// ============================================================
//
// 2026-11-27 고침(디자인 시안의 자리표시 값이 남아 있던 것):
// - 문의 메일 hello@naming.kyeol 은 없는 주소(.kyeol 최상위 도메인 없음)였다 → 실제 메일 주소가 있는 /contact 링크
// - 본문에 error.message(영문 예외 문구 — 'Cannot read properties of undefined …')를 그대로 보였다 → 고정 한국어 문장
// - REF·'요청 ID req_…'는 digest 가 없으면 예외 문구 앞 8글자였고 기본값 '8a3f2c'는 지어낸 값 → digest 가 있을 때만 '오류 번호'로
// - '마지막 액션 -'(늘 같은 값) 줄은 지웠다. 머리표 'Error · 500'은 클라이언트 오류에도 붙어 'Error'로
// - '기술 정보 복사하기'는 '✓ 복사됨'만 띄우고 아무것도 복사하지 않았다 → navigator.clipboard 로 실제 복사, 실패하면 알리고 글을 선택해 둔다
// - '발생 시각'은 그릴 때마다 새로 찍는 UTC 문자열이었다 → 마운트 때 한 번 잡은 한국 시간

const KST_OFFSET_MS = 9 * 60 * 60 * 1000;

/** 'YYYY-MM-DD HH:mm:ss (한국 시간)' — 기기 시간대와 무관하게 UTC + 9시간 */
function formatKst(ms: number): string {
  return `${new Date(ms + KST_OFFSET_MS).toISOString().slice(0, 19).replace("T", " ")} (한국 시간)`;
}

/** 주소 경로를 읽을 수 있는 글자로(/name/%EC%84%9C… → /name/서…). 풀 수 없는 % 꼴이면 그대로 */
function readablePath(path: string): string {
  try {
    return decodeURIComponent(path);
  } catch {
    return path;
  }
}

function Row({ k, v }: { k: string; v: string }) {
  return (
    <div style={{ display: "flex", gap: 10 }}>
      <div
        style={{
          width: 84,
          color: "var(--color-text-3)",
          flexShrink: 0,
        }}
      >
        {k}
      </div>
      <div style={{ color: "var(--color-text)", minWidth: 0, overflowWrap: "anywhere" }}>{v}</div>
    </div>
  );
}

type CopyState = "idle" | "copied" | "failed";

export function ServerErrorScreen({
  digest,
  onRetry,
}: {
  /** Next 가 서버 오류에 붙이는 digest(서버 로그와 맞춰 볼 번호). 클라이언트 오류에는 없다 — 없으면 줄을 그리지 않는다 */
  digest?: string;
  onRetry?: () => void;
}) {
  const [open, setOpen] = useState(false);
  const [copyState, setCopyState] = useState<CopyState>("idle");
  // 발생 시각 — 이 화면이 처음 그려질 때(오류 직후) 한 번만 잡는다. 기술 정보는 사용자가 펼친 뒤에만 그리므로
  // 서버 HTML·첫 클라이언트 렌더에 시각 글자가 들어가지 않는다(하이드레이션 불일치 없음)
  const [occurredAt] = useState(() => Date.now());
  // 경로만 싣는다 — 쿼리(?lastName=…&birthDate=…)에는 사용자가 넣은 이름·생년월일이 들어갈 수 있다
  const pathname = usePathname();
  const infoRef = useRef<HTMLDivElement>(null);
  const refCode = digest?.trim() ? digest.trim() : null;
  const infoId = useId();

  const rows: { k: string; v: string }[] = [
    ...(refCode ? [{ k: "오류 번호", v: refCode }] : []),
    { k: "발생 시각", v: formatKst(occurredAt) },
    ...(pathname ? [{ k: "주소", v: readablePath(pathname) }] : []),
  ];

  // '✓ 복사됨'은 1.5초 뒤 원래 글로(화면을 떠나면 타이머도 지운다)
  useEffect(() => {
    if (copyState !== "copied") return;
    const timer = setTimeout(() => setCopyState("idle"), 1500);
    return () => clearTimeout(timer);
  }, [copyState]);

  function selectInfoText() {
    try {
      const sel = window.getSelection();
      if (sel && infoRef.current) sel.selectAllChildren(infoRef.current);
    } catch {
      // 선택을 못 해도 글은 화면에 그대로 있다
    }
  }

  function copyInfo() {
    const text = ["이름의 결 오류 기술 정보", ...rows.map((r) => `${r.k}: ${r.v}`)].join("\n");
    const clipboard = typeof navigator !== "undefined" ? navigator.clipboard : undefined;
    if (!clipboard?.writeText) {
      // http 주소·오래된 브라우저 — 클립보드 API 가 없다
      setCopyState("failed");
      selectInfoText();
      return;
    }
    clipboard.writeText(text).then(
      () => setCopyState("copied"),
      () => {
        setCopyState("failed");
        selectInfoText();
      },
    );
  }

  return (
    <PaperBg>
      <div
        style={{
          display: "flex",
          justifyContent: "center",
          paddingTop: "16vh",
          paddingBottom: 40,
          paddingInline: 24,
        }}
      >
        <Card>
          <Eyebrow color="var(--color-gold-800)">Error</Eyebrow>
          <h1
            style={{
              fontFamily: "var(--font-sans)",
              fontSize: 28,
              fontWeight: 500,
              lineHeight: 1.35,
              marginTop: 12,
              marginBottom: 14,
              letterSpacing: "-0.015em",
            }}
          >
            잠깐, 우리 쪽에서
            <br />
            문제가 생겼어요
          </h1>
          <p
            style={{
              fontSize: 15,
              color: "var(--color-text-2)",
              lineHeight: 1.65,
              margin: 0,
            }}
          >
            일시적인 오류가 발생했어요. 다시 시도하거나, 잠시 후 다시 방문해주세요.
          </p>

          <div
            style={{
              marginTop: 22,
              background: "var(--color-gold-50)",
              borderRadius: "var(--radius-md)",
              border: "1px solid var(--color-gold-100)",
              padding: "14px 18px",
            }}
          >
            <button
              type="button"
              aria-expanded={open}
              aria-controls={infoId}
              onClick={() => setOpen((o) => !o)}
              style={{
                appearance: "none",
                background: "transparent",
                border: "none",
                cursor: "pointer",
                padding: 0,
                display: "flex",
                alignItems: "center",
                gap: 8,
                width: "100%",
                fontFamily: "var(--font-sans)",
                fontSize: 13,
                color: "var(--color-text)",
                fontWeight: 500,
              }}
            >
              <span
                aria-hidden="true"
                style={{
                  display: "inline-block",
                  transition: "transform 180ms",
                  transform: open ? "rotate(90deg)" : "rotate(0deg)",
                  color: "var(--color-text-2)",
                }}
              >
                ▸
              </span>
              <span style={{ flex: 1, textAlign: "left" }}>
                기술 정보 보기
              </span>
              {refCode && (
                <span
                  style={{
                    fontFamily: "Inter, var(--font-mono)",
                    fontSize: 12,
                    color: "var(--color-text-2)",
                    letterSpacing: "0.02em",
                  }}
                >
                  REF: {refCode}
                </span>
              )}
            </button>
            {open && (
              <div
                id={infoId}
                style={{
                  marginTop: 14,
                  paddingTop: 14,
                  borderTop: "1px dashed var(--color-gold-100)",
                  fontFamily: "Inter, var(--font-mono)",
                  fontSize: 12,
                  color: "var(--color-text-2)",
                  lineHeight: 1.8,
                }}
              >
                <div ref={infoRef}>
                  {rows.map((r) => (
                    <Row key={r.k} k={r.k} v={r.v} />
                  ))}
                </div>
                <button
                  type="button"
                  onClick={copyInfo}
                  style={{
                    marginTop: 10,
                    fontFamily: "var(--font-sans)",
                    fontSize: 12,
                    appearance: "none",
                    background: "var(--color-surface)",
                    border: "1px solid var(--color-border)",
                    borderRadius: "var(--radius-sm)",
                    padding: "6px 12px",
                    cursor: "pointer",
                    color: "var(--color-text)",
                  }}
                >
                  {copyState === "copied" ? "✓ 복사됨" : "기술 정보 복사하기"}
                </button>
                {/* 복사 결과 알림 — 실패는 눈에 보이게, 성공은 단추 글('✓ 복사됨')과 함께 화면 읽기 프로그램에만 */}
                <p
                  role="status"
                  className={copyState === "failed" ? undefined : "sr-only"}
                  style={{
                    margin: "8px 0 0",
                    fontFamily: "var(--font-sans)",
                    fontSize: 12,
                    lineHeight: 1.6,
                    color: "var(--color-amber-warm-700)",
                  }}
                >
                  {copyState === "failed"
                    ? "복사하지 못했어요. 위 내용을 직접 선택해 복사해 주세요."
                    : copyState === "copied"
                      ? "기술 정보를 복사했어요."
                      : ""}
                </p>
              </div>
            )}
          </div>

          <div
            style={{
              display: "flex",
              flexDirection: "column",
              gap: 10,
              marginTop: 28,
            }}
          >
            {onRetry ? (
              <Button
                variant="primary"
                onClick={onRetry}
                style={{ width: "100%", padding: "14px 22px" }}
              >
                다시 시도하기
              </Button>
            ) : (
              <Link href="/" style={{ textDecoration: "none" }}>
                <Button
                  variant="primary"
                  style={{ width: "100%", padding: "14px 22px" }}
                >
                  다시 시도하기
                </Button>
              </Link>
            )}
            <Link href="/" style={{ textDecoration: "none" }}>
              <Button
                variant="secondary"
                style={{ width: "100%", padding: "14px 22px" }}
              >
                홈으로 돌아가기
              </Button>
            </Link>
          </div>

          {/* 실제 메일 주소(contact@namingkyeol.com)는 문의 페이지에 있다 — 주소를 여기 따로 적어 두면 또 어긋난다 */}
          <p
            style={{
              marginTop: 18,
              fontSize: 12,
              color: "var(--color-text-3)",
              textAlign: "center",
              lineHeight: 1.6,
            }}
          >
            이 문제가 계속된다면 위 기술 정보를 복사해{" "}
            <Link href="/contact" style={{ color: "var(--color-teal)", whiteSpace: "nowrap" }}>
              문의 페이지
            </Link>
            의 메일로 보내 주세요.
          </p>
        </Card>
      </div>
    </PaperBg>
  );
}
