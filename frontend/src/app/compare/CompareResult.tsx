/**
 * /compare 결과(클라이언트) — 후보 2~5개를 기준마다 한 줄로 나란히: 후보 · 한눈에 · 이름 뜻과 한자 · 점수 · 같은 이름 아기 수 · 부르고 적기 · 사주 오행 · 참고할 점.
 *
 * 규칙: 넣은 순서 그대로 그리고 이긴 이름을 표시하지 않는다(순위·우승 표시 없음). 문장은 lib/compare-text.ts 한 곳.
 * 칸 너비는 화면에 맞춰 1~5열(auto-fit — 휴대폰은 한 줄에 하나)이고 칸마다 이름을 다시 적어 한 열로 접혀도 어느 이름의 값인지 안다.
 * 인쇄: 결과 뿌리에 data-print-result, 조작 단추는 data-hide-print. 'PDF' 는 /evaluate 와 같은 길 — 인쇄 동안 주소의 입력값(생년월일)을 걷고
 * (lib/print-url) 문서 제목을 '{성명들} 이름 비교'로 바꿨다가 되돌린다.
 */
"use client";

import { useEffect, useRef, type CSSProperties, type ReactNode } from "react";
import { toast } from "sonner";

import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";
import {
  BIRTHS_SOURCE,
  birthsSplitText,
  birthsTotalText,
  callForms,
  compareCautions,
  compareFacts,
  compareTitle,
  entryLabels,
  femaleShare,
  oppositeGenderNote,
  spellingNotes,
  type EntryLabel,
} from "@/lib/compare-text";
import {
  FILL_NOTICE,
  FRAME_NOTICE,
  GISHIN_NOTICE,
  SHARE_FAILED,
  YONGSHIN_METHOD_NOTICE,
  birthTimeNotice,
  fillLabel,
  isPenaltyFill,
  shareFailedDetail,
  shareNotice,
  shareOrCopy,
  syllableTail,
  yongshinLine,
} from "@/lib/hanja-summary-text";
import { shareHanja } from "@/lib/hanja-recalc";
import { evaluationPhrase } from "@/lib/name-phrase";
import { elementLabel } from "@/lib/ohaeng";
import { stripUrlForPrint } from "@/lib/print-url";
import type { ElementFit, NameCompareResponse, NameEvaluationResponse } from "@/lib/types";

import { evaluateHref } from "../evaluate/evaluate-params";
import { compareHref, entryEvalInput, shareEntries, type CompareEntry, type CompareInput } from "./compare-params";
import { ReportSampleCompareLine } from "@/components/ReportSampleEntry";

interface Item {
  entry: CompareEntry;
  e: NameEvaluationResponse;
  births: NameCompareResponse["items"][number]["births"];
  /** 같은 이름을 두 번 넣었을 때 칸 머리에 붙일 꼬리(entryLabels — '한눈에' 사실 줄과 같은 꼬리) */
  label: EntryLabel;
}

/**
 * 카드 이름 아래에 보이는 한자(없으면 빈 글) — 한글 칸만 있는 이름, 순우리말 뜻으로 푼 이름(사용자가 한자를 고르지 않은 순우리말 이름 — 계산용 한자를
 * 이름 한자처럼 적지 않는다, 아래 '이름 뜻과 한자'가 계산에 쓴 글자라고 밝혀 싣는다)은 빈 글. '한눈에' 사실 줄도 이 글자로 같은 이름 두 칸을 가른다
 */
function shownChars(i: Pick<Item, "entry" | "e">): string {
  const chars = i.e.hanjaSummary?.syllables.map((s) => s.hanja?.character ?? s.syllable).join("") ?? "";
  return chars && chars !== i.entry.name && i.e.nameMeaning?.source !== "korean" ? chars : "";
}

const GENDER_TEXT = { male: "남자 아기", female: "여자 아기", none: "성별 정하지 않음" } as const;
const TONE_TEXT = { soft: "부드러운 톤", strong: "강한 톤", neutral: "" } as const;

export function CompareResult({
  input,
  data,
  onEdit,
}: {
  input: CompareInput;
  data: NameCompareResponse;
  onEdit: () => void;
}) {
  const base = data.items.map((it, i) => ({ entry: input.entries[i] ?? { name: it.evaluation.fullName, hanja: "" }, e: it.evaluation, births: it.births }));
  const labels = entryLabels(base.map((i) => ({ name: i.entry.name, hanja: shownChars(i) })));
  const items: Item[] = base.map((i, idx) => ({ ...i, label: labels[idx] }));
  const fullNames = items.map((i) => i.e.fullName);
  const title = compareTitle(fullNames);
  const hasBirth = input.birthDate !== "";
  const fit: ElementFit | null = items.find((i) => i.e.hanjaSummary?.elementFit)?.e.hanjaSummary?.elementFit ?? null;
  const facts = compareFacts(
    items.map((i) => ({ name: i.entry.name, hanja: shownChars(i), evaluation: i.e, births: i.births })),
    input.gender
  );
  const maxBirths = Math.max(0, ...items.map((i) => i.births?.total ?? 0));
  // 사용자가 고르지 않아 서버가 정한 한자가 있는가 — 생년월일 없는 줄의 '기본 글자' 문장은 이때만(고른 한자·한글 칸은 해당하지 않는다)
  const hasAutoHanja = items.some((i) => i.e.hanjaSummary?.syllables.some((s) => s.source === "auto" && s.hanja));
  const hasGishin = items.some((i) => i.e.hanjaSummary?.syllables.some((s) => s.hanja && s.fills.includes("gishin")));

  const headingRef = useRef<HTMLHeadingElement>(null);
  useEffect(() => {
    headingRef.current?.focus({ preventScroll: true });
  }, []);

  const conditions = [
    hasBirth ? `생년월일 ${input.birthDate}${input.birthTime ? ` ${input.birthTime}` : ""}` : null,
    GENDER_TEXT[input.gender],
    TONE_TEXT[input.tone] || null,
    input.lastHanja ? `성씨 한자 ${input.lastHanja}` : null,
  ].filter(Boolean) as string[];

  // ---------- 공유 — 생년월일을 뺀 링크. 한자를 고른 후보는 보인 글자를 모두 싣는다(순우리말 뜻으로 푼 이름은 넣은 그대로 — /evaluate 공유와 같은 규칙, lib/hanja-recalc shareHanja) ----------
  async function onShare() {
    if (typeof window === "undefined") return;
    const pinned = items.map((i) => ({ name: i.entry.name, hanja: shareHanja(i.e.hanjaSummary, { hanja: i.entry.hanja, lastHanja: input.lastHanja }, i.e.nameMeaning).hanja }));
    // 보인 글자를 박아 두 칸이 같아지면 넣은 그대로 싣는다(받은 쪽이 '두 번 넣었어요'로 막히지 않게)
    const shared: CompareInput = { ...input, entries: shareEntries(pinned, items.map((i) => i.entry)) };
    const url = `${window.location.origin}${compareHref(shared, { withBirth: false })}`;
    const outcome = await shareOrCopy(
      { title: `${title} - 이름의 결`, text: title, url },
      typeof navigator.share === "function" ? (d) => navigator.share(d) : undefined,
      typeof navigator.clipboard?.writeText === "function" ? (t) => navigator.clipboard.writeText(t) : undefined
    );
    if (outcome === "failed") {
      toast.error(SHARE_FAILED, { description: shareFailedDetail(url), duration: 15_000 });
      return;
    }
    const notice = shareNotice(outcome, hasBirth);
    if (notice) toast.success(notice);
  }

  // ---------- PDF — EvaluateResult.onPdf 와 같은 길(제목 바꾸기 · 인쇄 동안 주소의 쿼리 걷기) ----------
  const restoreTitleRef = useRef<(() => void) | null>(null);
  useEffect(() => () => restoreTitleRef.current?.(), []);
  const restoreUrlRef = useRef<(() => void) | null>(null);
  const stripPrintUrl = useRef(() => {});
  useEffect(() => {
    const restore = () => {
      const r = restoreUrlRef.current;
      restoreUrlRef.current = null;
      window.removeEventListener("pointerdown", restore, true);
      window.removeEventListener("keydown", restore, true);
      r?.();
    };
    const strip = () => {
      if (restoreUrlRef.current) return;
      restoreUrlRef.current = stripUrlForPrint(window.history, window.location);
      if (!restoreUrlRef.current) return;
      window.addEventListener("pointerdown", restore, true);
      window.addEventListener("keydown", restore, true);
    };
    stripPrintUrl.current = strip;
    window.addEventListener("beforeprint", strip);
    window.addEventListener("afterprint", restore);
    return () => {
      window.removeEventListener("beforeprint", strip);
      window.removeEventListener("afterprint", restore);
      restore();
    };
  }, []);

  function onPdf() {
    if (typeof window === "undefined") return;
    stripPrintUrl.current();
    if (!restoreTitleRef.current) {
      const previous = document.title;
      const restore = () => {
        window.removeEventListener("afterprint", restore);
        if (restoreTitleRef.current === restore) restoreTitleRef.current = null;
        if (document.title === title) document.title = previous;
      };
      restoreTitleRef.current = restore;
      window.addEventListener("afterprint", restore);
    }
    document.title = title;
    window.print();
  }

  return (
    <main className="mx-auto w-full max-w-5xl px-4 py-10 print:py-0" data-print-result>
      <p className="hidden print:block" style={{ ...smallNote, marginBottom: 8 }}>
        이름의 결 · 후보 이름 비교 (namingkyeol.com/compare)
      </p>

      <header style={{ marginBottom: 28 }}>
        <p className="eyebrow">COMPARE · 후보 비교</p>
        <h1
          ref={headingRef}
          tabIndex={-1}
          className="font-serif"
          style={{ fontSize: 28, fontWeight: 700, color: "var(--color-text)", margin: "6px 0 0", letterSpacing: "-0.01em", outline: "none" }}
        >
          {input.lastName} 씨 후보 이름 {items.length}개
        </h1>
        <ul aria-label="견준 조건" style={{ listStyle: "none", padding: 0, margin: "12px 0 0", display: "flex", flexWrap: "wrap", gap: 6 }}>
          {conditions.map((c) => (
            <li key={c} style={chip}>
              {c}
            </li>
          ))}
        </ul>
        {!hasBirth && (
          <p style={{ ...note, marginTop: 10 }}>
            생년월일 없이 견줬어요 — 조화 점수는 매기지 않았고 종합 점수는 미학 점수와 같아요.
            {hasAutoHanja && " 직접 고르지 않은 칸의 한자는 생년월일 없이 정한 기본 글자예요."}
          </p>
        )}
        <div data-hide-print style={{ display: "flex", gap: 8, flexWrap: "wrap", marginTop: 16 }}>
          <button type="button" onClick={onEdit} style={actionBtn}>
            ← 이름·조건 고치기
          </button>
          <button type="button" onClick={onShare} style={actionBtn}>
            공유
          </button>
          <button type="button" onClick={onPdf} style={actionBtn}>
            PDF
          </button>
        </div>
      </header>

      {/* 후보 카드 — 이름·한자·뜻 한 줄·종합 점수·자세히 보기 */}
      <Grid label="후보">
        {items.map((i) => {
          const phrase = evaluationPhrase(i.e.nameMeaning, i.e.hanjaSummary);
          const chars = shownChars(i);
          // 같은 조건(생년월일·시각 포함)이라 /evaluate 가 같은 자동 한자를 고른다 — 보인 글자를 박지 않는다(박으면 자동 칸이 '고른 한자'로 보인다)
          const href = evaluateHref(entryEvalInput(input, i.entry), { withBirth: true });
          return (
            <Cell key={i.e.fullName + i.entry.hanja}>
              <p className="font-serif" style={{ fontSize: 24, fontWeight: 700, color: "var(--color-text)", margin: 0 }}>
                {i.e.fullName}
                {i.label.byPosition && (
                  <span style={{ fontSize: 14, fontWeight: 500, color: "var(--color-text-2)" }}> {i.label.suffix}</span>
                )}
              </p>
              {/* 보이는 한자는 shownChars 한 곳에서(순우리말 뜻으로 푼 이름은 빈 글 — 위 주석) */}
              {chars && (
                <p lang="zh-Hant" className="font-serif" style={{ fontSize: 17, color: "var(--color-text-2)", margin: "2px 0 0" }}>
                  {chars}
                </p>
              )}
              <p style={{ ...body, marginTop: 8 }}>
                {phrase ? (
                  <>
                    <span lang={phrase.hanja ? "zh-Hant" : undefined} className={phrase.hanja ? "font-serif" : undefined}>
                      {phrase.lead}
                    </span>{" "}
                    — {phrase.text}
                  </>
                ) : (
                  <span style={{ color: "var(--color-text-3)" }}>뜻 한 줄을 짓지 못한 조합이에요</span>
                )}
              </p>
              <p style={{ margin: "12px 0 0", fontSize: 13, color: "var(--color-text-2)" }}>
                종합 <strong style={{ fontSize: 22, color: "var(--color-text)", fontFamily: "var(--font-mono)" }}>{i.e.finalScore}</strong>점
              </p>
              {/* /evaluate 로 가는 링크는 새 문서로(next/link 금지 — DualCard·TwinResultCards·favorites 와 같은 약속, 정적 라우트의 클라이언트 라우터 캐시) */}
              <p data-hide-print style={{ margin: "10px 0 0" }}>
                <a href={href} className="text-teal-800 underline underline-offset-2" style={{ fontSize: 13 }}>
                  {i.entry.name} 자세히 보기 →
                </a>
              </p>
            </Cell>
          );
        })}
      </Grid>

      {facts.length > 0 && (
        <Section title="한눈에 보는 차이">
          <ul style={{ margin: 0, paddingLeft: 20, display: "grid", gap: 6 }}>
            {facts.map((f) => (
              <li key={f} style={body}>
                {f}
              </li>
            ))}
          </ul>
        </Section>
      )}

      <Section title="이름 뜻과 한자" lead="계산에 쓴 한자와 그 음절의 훈이에요.">
        <Grid label="이름 뜻과 한자">
          {items.map((i) => (
            <Cell key={i.e.fullName + i.entry.hanja} name={i.e.fullName + i.label.suffix}>
              {i.e.hanjaSummary ? (
                <ul style={{ listStyle: "none", padding: 0, margin: 0, display: "grid", gap: 10 }}>
                  {i.e.hanjaSummary.syllables.map((s, idx) => {
                    const tail = syllableTail({ source: s.source, hanja: s.hanja, waiting: false }, fit) ?? "쓸 수 있는 인명용 한자 없음";
                    return (
                      <li key={idx} className="print:break-inside-avoid">
                        <p style={{ margin: 0, display: "flex", gap: 8, alignItems: "baseline", flexWrap: "wrap" }}>
                          <span style={{ fontSize: 15, fontWeight: 600, color: "var(--color-text)" }}>{s.syllable}</span>
                          {s.hanja && (
                            <span lang="zh-Hant" className="font-serif" style={{ fontSize: 20, color: "var(--color-text)" }}>
                              {s.hanja.character}
                            </span>
                          )}
                          {s.hanja?.gloss && <span style={body}>{s.hanja.gloss}</span>}
                        </p>
                        <p style={{ ...smallNote, margin: "2px 0 0" }}>{tail}</p>
                        {s.hanja?.forbidden && (
                          <p className="text-amber-warm-700" style={{ fontSize: 12, margin: "2px 0 0" }}>
                            이 사이트가 이름에 피하는 글자로 둔 한자예요.
                          </p>
                        )}
                        {s.note && <p style={{ ...note, margin: "4px 0 0" }}>{s.note}</p>}
                      </li>
                    );
                  })}
                </ul>
              ) : (
                <p style={note}>한자를 살펴볼 수 없는 이름이에요.</p>
              )}
            </Cell>
          ))}
        </Grid>
      </Section>

      <Section
        title="점수"
        lead={
          hasBirth
            ? "이름 평가와 같은 점수예요. 종합 = 미학 70% + 조화 30%."
            : "이름 평가와 같은 점수예요. 생년월일이 없어 종합은 미학 점수와 같아요."
        }
      >
        <Grid label="점수">
          {items.map((i) => (
            <Cell key={i.e.fullName + i.entry.hanja} name={i.e.fullName + i.label.suffix}>
              <ScoreRow label="종합" value={i.e.finalScore} />
              <ScoreRow label="미학" value={i.e.aestheticScore} />
              {i.e.birthDateProvided === false ? (
                <p style={{ ...smallNote, margin: "8px 0 0" }}>조화 — 생년월일이 없어 매기지 않았어요</p>
              ) : (
                <ScoreRow label="조화" value={i.e.harmonyScore} />
              )}
            </Cell>
          ))}
        </Grid>
        <p style={{ ...smallNote, marginTop: 10 }}>
          점수는 이 사이트가 정한 규칙으로 매긴 값이에요. 몇 점 차이로 이름의 좋고 나쁨이 갈리지는 않아요.
        </p>
      </Section>

      <Section title="같은 이름을 쓰는 아기 수" lead="같은 이름(성 없이)으로 출생신고된 아기 수예요.">
        <Grid label="같은 이름을 쓰는 아기 수">
          {items.map((i) => {
            const split = birthsSplitText(i.births);
            const share = femaleShare(i.births);
            const opposite = oppositeGenderNote(i.births, input.gender);
            const width = i.births && maxBirths > 0 ? Math.max(2, Math.round((i.births.total / maxBirths) * 100)) : 0;
            return (
              <Cell key={i.e.fullName + i.entry.hanja} name={i.entry.name + i.label.suffix}>
                <p style={{ margin: 0, fontSize: 20, fontWeight: 700, color: "var(--color-text)" }}>{birthsTotalText(i.births)}</p>
                {width > 0 && (
                  <div aria-hidden style={{ height: 6, background: "var(--color-navy-50)", borderRadius: 3, marginTop: 8 }}>
                    <div style={{ width: `${width}%`, height: 6, background: "var(--color-teal)", borderRadius: 3 }} />
                  </div>
                )}
                {split && (
                  <p style={{ ...note, marginTop: 8 }}>
                    {split}
                    {share !== null && ` (여 ${Math.round(share * 100)}%)`}
                  </p>
                )}
                {opposite && (
                  <p className="text-amber-warm-700" style={{ fontSize: 12.5, margin: "6px 0 0" }}>
                    {opposite}
                  </p>
                )}
              </Cell>
            );
          })}
        </Grid>
        <p style={{ ...smallNote, marginTop: 10 }}>{BIRTHS_SOURCE}</p>
      </Section>

      <Section title="부르고 적기" lead="이름만 부를 때의 꼴과 소리, 말로 불러 줄 때 받아 적기 헷갈릴 수 있는 글자예요.">
        <Grid label="부르고 적기">
          {items.map((i) => {
            const call = callForms(i.entry.name);
            const spelling = spellingNotes(i.entry.name);
            return (
              <Cell key={i.e.fullName + i.entry.hanja} name={i.entry.name + i.label.suffix}>
                {call && (
                  <p style={{ ...body, margin: 0 }}>
                    {call.forms.join(" · ")}
                    {call.spoken && (
                      <span style={{ color: "var(--color-text-3)" }}> [{call.spoken.join(" · ")}]</span>
                    )}
                  </p>
                )}
                {spelling.length > 0 ? (
                  <ul style={{ margin: "8px 0 0", paddingLeft: 18, display: "grid", gap: 4 }}>
                    {spelling.map((s) => (
                      <li key={s.syllable} style={note}>
                        {s.text}
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p style={{ ...smallNote, margin: "8px 0 0" }}>받아 적을 때 헷갈릴 만한 모음은 없어요.</p>
                )}
              </Cell>
            );
          })}
        </Grid>
      </Section>

      {hasBirth && fit && (
        <Section title="사주 오행과 이름 글자" lead={yongshinLine(fit) ?? undefined}>
          <p style={{ ...note, margin: "0 0 12px" }}>
            {fit.lacking.length > 0 && `사주에 부족한 오행 ${fit.lacking.map(elementLabel).join(" · ")}. `}
            {fit.excessive.length > 0 && `많은 오행 ${fit.excessive.map(elementLabel).join(" · ")}. `}
            {birthTimeNotice(input.birthTime !== "")}
          </p>
          <Grid label="사주 오행과 이름 글자">
            {items.map((i) => (
              <Cell key={i.e.fullName + i.entry.hanja} name={i.e.fullName + i.label.suffix}>
                <ul style={{ listStyle: "none", padding: 0, margin: 0, display: "grid", gap: 8 }}>
                  {(i.e.hanjaSummary?.syllables ?? []).map((s, idx) => (
                    <li key={idx}>
                      <p style={{ margin: 0, fontSize: 14, color: "var(--color-text)" }}>
                        {s.syllable}{" "}
                        {s.hanja ? (
                          <>
                            <span lang="zh-Hant" className="font-serif">
                              {s.hanja.character}
                            </span>{" "}
                            <span style={{ color: "var(--color-text-2)" }}>{s.hanja.fiveElement ? elementLabel(s.hanja.fiveElement) : "오행 미상"}</span>
                          </>
                        ) : (
                          <span style={{ color: "var(--color-text-3)" }}>한자 없음</span>
                        )}
                      </p>
                      {s.hanja && s.fills.length > 0 && (
                        <p style={{ margin: "2px 0 0", fontSize: 12, display: "flex", flexWrap: "wrap", gap: 6 }}>
                          {s.fills.map((f) => (
                            <span key={f} className={isPenaltyFill(f) ? "text-amber-warm-700" : undefined} style={isPenaltyFill(f) ? undefined : { color: "var(--color-text-2)" }}>
                              {fillLabel(f, s.hanja!.fiveElement, fit)}
                            </span>
                          ))}
                        </p>
                      )}
                    </li>
                  ))}
                </ul>
                <p style={{ ...smallNote, margin: "8px 0 0" }}>조화 {i.e.harmonyScore}점</p>
              </Cell>
            ))}
          </Grid>
          <p style={{ ...smallNote, marginTop: 10 }}>
            {FILL_NOTICE} {YONGSHIN_METHOD_NOTICE} {FRAME_NOTICE}
          </p>
          {/* '기신(감점)' 꼬리표가 보이면 이름이 나쁘다는 판정이 아니라는 말을 곁에 둔다(/evaluate HanjaSummaryBlock 과 같은 규칙 — 길흉 단정 금지) */}
          {hasGishin && <p style={{ ...smallNote, marginTop: 6 }}>{GISHIN_NOTICE}</p>}
        </Section>
      )}

      <Section title="참고할 점" lead="이름 평가가 적는 소리·뜻의 참고 사항이에요.">
        <Grid label="참고할 점">
          {items.map((i) => {
            const lines = compareCautions(i.e);
            return (
              <Cell key={i.e.fullName + i.entry.hanja} name={i.e.fullName + i.label.suffix}>
                {lines.length > 0 ? (
                  <ul style={{ margin: 0, paddingLeft: 18, display: "grid", gap: 4 }}>
                    {lines.map((l) => (
                      <li key={l} style={note}>
                        {l}
                      </li>
                    ))}
                  </ul>
                ) : (
                  <p style={{ ...smallNote, margin: 0 }}>적힌 참고할 점이 없어요.</p>
                )}
              </Cell>
            );
          })}
        </Grid>
      </Section>

      <footer style={{ marginTop: 40, borderTop: "1px solid var(--color-divider)", paddingTop: 16 }}>
        <p style={smallNote}>
          이름 뜻과 글자 풀이 문장은 AI 도구로 썼어요(
          <Link href="/about#ai" className="underline underline-offset-2">
            만드는 방식
          </Link>
          ). 점수를 매기는 방식은{" "}
          <Link href="/method" className="underline underline-offset-2">
            작명 원리
          </Link>
          에 있어요.
        </p>
        {/* 리포트 견본(2027-01-17 까지 — lib/report-sample.ts) — 쿼리 없는 새 창 링크, 끝나면 그리지 않는다 */}
        <ReportSampleCompareLine style={{ ...smallNote, marginTop: 8 }} />
        <p data-hide-print style={{ ...smallNote, marginTop: 8 }}>
          <Link href="/search" className="underline underline-offset-2">
            다른 후보 찾기
          </Link>
          {" · "}
          <Link href="/favorites" className="underline underline-offset-2">
            저장한 이름
          </Link>
        </p>
      </footer>
    </main>
  );
}

function Section({ title, lead, children }: { title: string; lead?: string; children: ReactNode }) {
  return (
    <section style={{ marginTop: 36 }}>
      <h2 className="font-serif" style={{ fontSize: 19, fontWeight: 700, color: "var(--color-text)", margin: 0 }}>
        {title}
      </h2>
      {lead && <p style={{ ...note, margin: "6px 0 14px" }}>{lead}</p>}
      {!lead && <div style={{ height: 12 }} />}
      {children}
    </section>
  );
}

/** 후보 칸 줄 — 넓은 화면은 한 줄에 다섯까지, 휴대폰은 하나씩(칸마다 이름을 적는다) */
function Grid({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div
      role="list"
      aria-label={label}
      style={{ display: "grid", gridTemplateColumns: "repeat(auto-fit, minmax(min(100%, 168px), 1fr))", gap: 12 }}
    >
      {children}
    </div>
  );
}

function Cell({ name, children }: { name?: string; children: ReactNode }) {
  return (
    <div
      role="listitem"
      className="print:break-inside-avoid"
      style={{
        background: "var(--color-surface)",
        border: "1px solid var(--color-border)",
        borderRadius: "var(--radius-lg)",
        padding: "14px 16px",
        minWidth: 0,
      }}
    >
      {name && (
        <p style={{ margin: "0 0 8px", fontSize: 13, fontWeight: 600, color: "var(--color-text-2)" }}>{name}</p>
      )}
      {children}
    </div>
  );
}

function scoreColor(v: number): string {
  if (v >= 85) return "var(--color-teal)";
  if (v >= 70) return "var(--color-navy)";
  if (v >= 55) return "var(--color-gold)";
  return "var(--color-navy-100)";
}

function ScoreRow({ label, value }: { label: string; value: number }) {
  const v = Math.max(0, Math.min(100, value));
  return (
    <div className="print:break-inside-avoid" style={{ marginTop: 8 }}>
      <p style={{ margin: 0, display: "flex", justifyContent: "space-between", fontSize: 13, color: "var(--color-text-2)" }}>
        <span>{label}</span>
        <span style={{ color: "var(--color-text)", fontWeight: 600 }}>{value}</span>
      </p>
      <div aria-hidden style={{ height: 6, background: "var(--color-navy-50)", borderRadius: 3, marginTop: 4 }}>
        <div style={{ width: `${v}%`, height: 6, background: scoreColor(value), borderRadius: 3 }} />
      </div>
    </div>
  );
}

const body: CSSProperties = { fontSize: 14, lineHeight: 1.6, color: "var(--color-text)", margin: 0 };
const note: CSSProperties = { fontSize: 13, lineHeight: 1.6, color: "var(--color-text-2)", margin: 0 };
const smallNote: CSSProperties = { fontSize: 12, lineHeight: 1.6, color: "var(--color-text-3)", margin: 0 };
const chip: CSSProperties = {
  fontSize: 12.5,
  color: "var(--color-text-2)",
  background: "var(--color-surface-2)",
  borderRadius: 999,
  padding: "4px 10px",
};
const actionBtn: CSSProperties = {
  appearance: "none",
  background: "transparent",
  border: "1px solid var(--color-divider)",
  borderRadius: 999,
  padding: "8px 14px",
  fontFamily: "var(--font-sans)",
  fontSize: 13,
  fontWeight: 500,
  color: "var(--color-text)",
  cursor: "pointer",
};
