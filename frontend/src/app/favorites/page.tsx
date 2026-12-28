"use client";

import { useState } from "react";
import { Heart, X } from "lucide-react";
import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";
import { Header } from "@/components/design/Header";
import { Footer } from "@/components/design/Footer";
import { toast } from "sonner";
import {
  FAVORITE_SAVE_FAILED,
  favoriteKey,
  insertInSavedOrder,
  removeFavorite,
  restoreFavorite,
  useFavorites,
  type FavoriteName,
} from "@/lib/favorites";
import { favoriteHanjaLabel } from "@/lib/hanja-summary-text";
import { favoriteNameParts as nameParts } from "@/lib/favorite-parts";
import { compareHref, savedCompareGroups } from "../compare/compare-params";

/**
 * 같은 성씨로 저장한 이름이 둘 이상이면 그 이름들을 /compare 로 보내는 줄(2026-12-16) — 성씨마다 하나, 목록 위에서부터 다섯까지.
 * 조건(생년월일·시각·성별·톤·성씨 한자)은 보낼 이름이 모두 같을 때만 싣는다(compare-params savedCompareGroups). 고른 한자는 이름마다 그대로.
 */
function CompareGroups({ items }: { items: FavoriteName[] }) {
  const groups = savedCompareGroups(
    items.map((f) => ({
      ...nameParts(f),
      hanja: f.hanja,
      lastHanja: f.lastHanja,
      birthDate: f.birthDate,
      birthTime: f.birthTime,
      gender: f.gender,
      tone: f.tone,
    }))
  );
  if (groups.length === 0) return null;
  return (
    <section
      aria-labelledby="favorites-compare"
      style={{
        background: "var(--color-surface-2)",
        borderRadius: 10,
        padding: "16px 20px",
        marginBottom: 20,
      }}
    >
      <h2 id="favorites-compare" style={{ fontSize: 15, fontWeight: 700, color: "var(--color-text)", margin: 0 }}>
        같은 성씨 이름 나란히 비교하기
      </h2>
      <p style={{ fontSize: 12.5, lineHeight: 1.6, color: "var(--color-text-2)", margin: "4px 0 10px" }}>
        뜻·점수·같은 이름 아기 수를 한 화면에서 견줘요. 생년월일·성별 같은 조건은 보낼 이름이 모두 같을 때만 함께 넣어요.
      </p>
      <ul style={{ listStyle: "none", padding: 0, margin: 0, display: "flex", flexWrap: "wrap", gap: 8 }}>
        {groups.map((g) => (
          <li key={g.lastName}>
            {/* 일반 <a> — 아래 '다시 보기'와 같은 까닭(정적 라우트의 클라이언트 라우터 캐시) */}
            <a
              href={compareHref(g.input, { withBirth: true })}
              style={{
                display: "inline-block",
                fontSize: 13.5,
                fontWeight: 600,
                color: "var(--color-teal-800)",
                background: "var(--color-surface)",
                border: "1px solid var(--color-divider)",
                borderRadius: 999,
                padding: "7px 14px",
                textDecoration: "none",
              }}
            >
              {g.lastName} 씨 {g.input.entries.length}개 비교하기{g.total > g.input.entries.length ? ` (${g.total}개 중 위의 ${g.input.entries.length}개)` : ""} →
            </a>
          </li>
        ))}
      </ul>
    </section>
  );
}

/** 줄의 열쇠 — 저장 키 + 저장 시각 */
const rowKey = (f: FavoriteName) => `${favoriteKey(f)}|${f.savedAt}`;

/** '되돌리기'를 보이는 시간 */
const UNDO_MS = 7000;

export default function FavoritesPage() {
  const items = useFavorites();
  // 지우면 저장소에서는 바로 지우고, 화면의 줄만 그 자리에서 접히는 동안(0.2초) 남긴다
  const [leaving, setLeaving] = useState<FavoriteName[]>([]);
  // 방금 되돌린 줄 — 제자리에서 펴지며 들어온다
  const [restored, setRestored] = useState<string | null>(null);
  const rows = leaving.reduce(insertInSavedOrder, items);

  function restore(f: FavoriteName) {
    setLeaving((prev) => prev.filter((l) => rowKey(l) !== rowKey(f)));
    if (!restoreFavorite(f)) {
      toast.error(FAVORITE_SAVE_FAILED);
      return;
    }
    setRestored(rowKey(f));
  }

  function remove(f: FavoriteName) {
    // 저장소에 쓰지 못하면(사이트 데이터 저장 차단) 지워지지 않은 채 남는다 — 알린다
    if (!removeFavorite(f)) {
      toast.error(FAVORITE_SAVE_FAILED);
      return;
    }
    // '움직임 줄이기'면 접는 움직임(animationend)이 없어 줄이 남는다 — 바로 뺀다
    if (!window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      setLeaving((prev) => [...prev, f]);
    }
    toast(`‘${f.fullName}’ 저장을 지웠어요`, {
      duration: UNDO_MS,
      // 전역 알림 자리(오른쪽 위)에 두면 휴대폰에서 이 7초 동안 머리말을 덮어 메뉴 자리를 누르면 '되돌리기'가 눌린다
      position: "bottom-center",
      action: { label: "되돌리기", onClick: () => restore(f) },
    });
  }

  return (
    <>
      <Header />
      <main
        style={{
          maxWidth: 720,
          margin: "0 auto",
          padding: "64px 24px 80px",
        }}
      >
        <p
          style={{
            fontSize: 12,
            fontWeight: 600,
            letterSpacing: "0.1em",
            color: "var(--color-teal)",
            marginBottom: 16,
            textTransform: "uppercase",
          }}
        >
          Favorites
        </p>
        <h1
          style={{
            fontSize: "clamp(26px, 5vw, 36px)",
            fontWeight: 700,
            color: "var(--color-text)",
            lineHeight: 1.3,
            marginBottom: 16,
          }}
        >
          저장한 이름
        </h1>
        <p
          style={{
            fontSize: 14,
            color: "var(--color-text-2)",
            lineHeight: 1.7,
            marginBottom: 32,
          }}
        >
          이 목록은 이 브라우저에만 저장됩니다. 회원가입이나 로그인은 필요 없어요.
        </p>

        {items.length > 0 && <CompareGroups items={items} />}

        {rows.length === 0 ? (
          <EmptyState />
        ) : (
          <ul
            style={{
              listStyle: "none",
              padding: 0,
              margin: "0 0 -12px",
            }}
          >
            {rows.map((f) => {
              const key = rowKey(f);
              const out = leaving.some((l) => rowKey(l) === key);
              return (
                <li
                  key={key}
                  className={`nk-row${out ? " nk-row--out" : key === restored ? " nk-row--in" : ""}`}
                  inert={out}
                  onAnimationEnd={(e) => {
                    if (e.target !== e.currentTarget) return;
                    if (out) setLeaving((prev) => prev.filter((l) => rowKey(l) !== key));
                    else setRestored(null);
                  }}
                >
                  <div>
                    <div
                      style={{
                        background: "var(--color-surface)",
                        border: "1px solid var(--color-divider)",
                        borderRadius: 10,
                        padding: "18px 20px",
                        // 줄 사이 12px — 줄과 함께 접히게 목록의 gap 대신 줄 안에 둔다
                        marginBottom: 12,
                        display: "flex",
                        alignItems: "center",
                        gap: 16,
                      }}
                    >
                      <div style={{ flex: 1, minWidth: 0 }}>
                        <div
                          style={{
                            fontWeight: 700,
                            fontSize: 18,
                            color: "var(--color-text)",
                            marginBottom: 4,
                          }}
                        >
                          {f.fullName}
                        </div>
                        <SavedHanja f={f} />
                        <SavedMeta f={f} />
                      </div>

                      {/* 일반 <a>로 풀 페이지 이동 — /evaluate 정적 라우트의 클라이언트
                          라우터 캐시가 이전 ?name=... 을 재사용하는 잔상 버그 우회 */}
                      <a
                        href={buildEvaluateUrl(f)}
                        style={{
                          fontSize: 13,
                          color: "var(--color-teal)",
                          fontWeight: 600,
                          textDecoration: "none",
                        }}
                      >
                        다시 보기 →
                      </a>
                      <button
                        type="button"
                        // 그 항목의 키(이름·생년월일·시각·성별·톤·한자 — 저장된 칸 그대로)로 지운다. 옛 저장분(성별·톤 칸 없음)도 제 칸으로 지워진다
                        onClick={() => remove(f)}
                        aria-label="제거"
                        style={{
                          appearance: "none",
                          background: "transparent",
                          border: "none",
                          cursor: "pointer",
                          color: "var(--color-text-3)",
                          padding: 4,
                          display: "inline-flex",
                        }}
                      >
                        <X size={16} />
                      </button>
                    </div>
                  </div>
                </li>
              );
            })}
          </ul>
        )}
      </main>
      <Footer />
    </>
  );
}

/**
 * 조화 점수를 보일지 — 출생일 없이 평가한 옛 저장분은 API가 준 harmonyScore 0을 그대로 담아
 * '조화 0'으로 보였다(지금 저장분은 출생일이 없으면 harmonyScore를 비운다). 출생일이 없고
 * 0인 항목만 숨긴다: 출생일을 넣고 평가해 실제 조화 점수를 가진 옛 저장분은 그대로 보인다.
 */
function showHarmony(f: FavoriteName): boolean {
  if (typeof f.harmonyScore !== "number") return false;
  return !(!f.birthDate && f.harmonyScore === 0);
}

/**
 * 저장 조건 조각 — 생년월일(·출생 시각)·성별·톤. 같은 이름·같은 생년월일이라도 성별·시각·톤이 다르면 따로 저장되므로
 * (lib/favorites.ts 의 키, 2026-12-14) 줄마다 적어 두 줄을 가를 수 있게 한다. 키에서 기본값과 같게 보는 값(성별 무관·중립 톤·
 * 생년월일 없는 시각)은 적지 않는다 — '다시 보기'도 그 값을 평가에 쓰지 않는다.
 */
function savedConditions(f: FavoriteName): string[] {
  const parts: string[] = [];
  if (f.birthDate) parts.push(f.birthTime ? `${f.birthDate} ${f.birthTime}` : f.birthDate);
  if (f.gender === "male") parts.push("남");
  else if (f.gender === "female") parts.push("여");
  if (f.tone === "soft") parts.push("부드러운 톤");
  else if (f.tone === "strong") parts.push("강한 톤");
  return parts;
}

/**
 * 이름 아래 한 줄 — 점수(종합·미학·조화)와 저장 조건(출생일·시각·성별·톤). '·'와 간격은 둘 다 있을 때만 사이에 넣는다
 * (2026-10-27 — /required-char TopPick 저장분은 출생일만 있고 점수가 없어 '· 2024-03-15'처럼
 * 앞에 점이 매달렸다). 둘 다 없으면 줄을 그리지 않는다.
 */
function SavedMeta({ f }: { f: FavoriteName }) {
  const hasScore = typeof f.finalScore === "number";
  const conditions = savedConditions(f).join(" · ");
  if (!hasScore && !conditions) return null;
  return (
    <div
      style={{
        fontSize: 12,
        color: "var(--color-text-3)",
        fontVariantNumeric: "tabular-nums",
      }}
    >
      {hasScore && (
        <>
          종합 {f.finalScore}
          {typeof f.aestheticScore === "number" &&
            ` · 미학 ${f.aestheticScore}`}
          {showHarmony(f) && ` · 조화 ${f.harmonyScore}`}
        </>
      )}
      {conditions &&
        (hasScore ? (
          <span style={{ marginLeft: 8 }}>· {conditions}</span>
        ) : (
          <span>{conditions}</span>
        ))}
    </div>
  );
}

/**
 * 고른 한자 한 줄 — 같은 이름·같은 생년월일이라도 한자 조합이 다르면 따로 저장되므로(lib/favorites.ts 의 키),
 * 어느 조합인지 줄마다 적는다(2026-11 한자 입력). 저장분에는 고른 칸의 글자만 있다 — 자동 칸은 '음절(자동)',
 * 한자 없이 둔 칸은 '음절(한글)'(lib/hanja-summary-text.ts favoriteHanjaLabel). 한자를 고르지 않은 저장분에는 줄이 없다.
 */
function SavedHanja({ f }: { f: FavoriteName }) {
  const { lastName, name } = nameParts(f);
  const label = favoriteHanjaLabel({ lastName, name, hanja: f.hanja, lastHanja: f.lastHanja });
  if (!label) return null;
  return (
    <div
      style={{
        fontSize: 13,
        lineHeight: 1.5,
        color: "var(--color-text-2)",
        marginBottom: 4,
        overflowWrap: "anywhere",
      }}
    >
      한자{" "}
      {/* 한자 글자만 사이트 한자 서체로 — 나머지 글(성씨·이름·(자동))은 줄의 서체 그대로 */}
      {label.split(HAN_RUN).map((part, i) =>
        i % 2 === 1 ? (
          <span key={i} className="font-hanja" style={{ fontSize: 15, color: "var(--color-text)" }}>
            {part}
          </span>
        ) : (
          part
        )
      )}
    </div>
  );
}

/** 한자가 이어진 토막(통합 한자 — 기본·확장 영역). split 의 홀수 번째 조각이 한자다 */
const HAN_RUN = /([㐀-䶿一-鿿\u{20000}-\u{323af}]+)/u;

function buildEvaluateUrl(f: FavoriteName) {
  const params = new URLSearchParams();
  const { lastName, name } = nameParts(f);
  if (lastName) params.set("lastName", lastName);
  if (name) params.set("name", name);
  // 고른 한자(주소 꼴)가 저장돼 있으면 같은 조합으로 다시 연다 — evaluate-params evaluateHref 와 같은 자리(name 바로 뒤)
  if (f.hanja) params.set("hanja", f.hanja);
  if (f.lastHanja) params.set("lastHanja", f.lastHanja);
  if (f.birthDate) params.set("birthDate", f.birthDate);
  if (f.birthTime) params.set("birthTime", f.birthTime);
  if (f.gender) params.set("gender", f.gender);
  if (f.tone) params.set("tone", f.tone);
  return `/evaluate?${params.toString()}`;
}

function EmptyState() {
  return (
    <div
      style={{
        textAlign: "center",
        padding: "64px 24px",
        background: "var(--color-surface-2)",
        border: "1px solid var(--color-divider)",
        borderRadius: 12,
      }}
    >
      <Heart
        size={32}
        strokeWidth={1.5}
        color="var(--color-text-3)"
        style={{ marginBottom: 12 }}
      />
      <div
        style={{
          fontSize: 14,
          color: "var(--color-text-2)",
          marginBottom: 16,
          lineHeight: 1.6,
        }}
      >
        아직 저장한 이름이 없어요.
        <br />
        평가 결과 페이지에서 ♥ 버튼을 눌러 저장하세요.
      </div>
      <Link
        href="/search"
        style={{
          fontSize: 13,
          color: "var(--color-teal)",
          fontWeight: 600,
          textDecoration: "none",
        }}
      >
        이름 추천 받으러 가기 →
      </Link>
    </div>
  );
}
