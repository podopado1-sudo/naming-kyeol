/**
 * /report-sample — 이름 결정 리포트 견본(2026-12-28 ~ 2027-01-17 시험, 끝나면 걷는다 — CLAUDE.md 'report-sample' 절).
 *
 * 광고 밖 화면(lib/ad-scope.ts 목록에 넣지 않는다 — /guide 아래도 아님), 일반 noindex(follow), 사이트맵에 넣지 않는다.
 * 들어오는 길은 /evaluate 결과 카드와 /compare 결과 꼬리말의 쿼리 없는 새 창 링크뿐이다(components/ReportSampleEntry.tsx).
 * 본문은 저장소 밖 견본 생성기가 만든 고정 HTML(sample-content.ts — 예로 지어낸 아기, 사용자 입력이 섞이지 않는다).
 * 화면이 '센다'고 말하는 다섯 가지 = lib/report-sample.ts 의 키(서버 UsageController.AllowedInterestKeys) — 키를 더하면 안내 상자와 처리방침도.
 */
import type { Metadata } from "next";

import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";
import { Footer } from "@/components/design/Footer";
import { Header } from "@/components/design/Header";
import { BASE_OPEN_GRAPH } from "@/lib/og";
import {
  META_DESCRIPTION,
  META_TITLE,
  NOTICE_AI_HEAD,
  NOTICE_AI_TAIL,
  NOTICE_BABY,
  NOTICE_COUNTS,
  NOTICE_LEAD,
  NOTICE_PAGES,
  PAGE_TITLE,
  SAMPLE_PATH,
  SECTION_LINE,
  noticeComputedOn,
} from "@/lib/report-sample";

import { SAMPLE_COMPUTED_ON, SAMPLE_SECTIONS } from "./sample-content";
import { SampleChoiceBox, SampleEndMarker, SampleViewTracker } from "./SampleInterest";
import "./report-sample.css";

export const metadata: Metadata = {
  title: META_TITLE,
  description: META_DESCRIPTION,
  robots: { index: false, follow: true },
  alternates: { canonical: SAMPLE_PATH },
  openGraph: {
    ...BASE_OPEN_GRAPH,
    title: `${META_TITLE} — 이름의 결`,
    description: META_DESCRIPTION,
    url: SAMPLE_PATH,
  },
};

const linkClass = "underline underline-offset-2";

export default function ReportSamplePage() {
  return (
    <>
      <Header />
      <main className="rs-page">
        <SampleViewTracker />
        <h1 className="rs-h1">{PAGE_TITLE}</h1>

        <div className="rs-notice">
          <p>
            <strong>{NOTICE_LEAD}</strong> {NOTICE_COUNTS}
          </p>
          <p>{NOTICE_BABY}</p>
          <p>{noticeComputedOn(SAMPLE_COMPUTED_ON)}</p>
          <p>
            {NOTICE_AI_HEAD}
            <Link href="/about#ai" className={linkClass}>
              만드는 방식
            </Link>
            {" · "}
            <Link href="/method" className={linkClass}>
              작명 원리
            </Link>
            {NOTICE_AI_TAIL}
          </p>
        </div>

        <SampleChoiceBox place="top" />

        <p className="rs-pages-note">{NOTICE_PAGES}</p>

        {SAMPLE_SECTIONS.map((s) => (
          <section key={s.no} className="rs-section" aria-labelledby={`rs-sec-${s.no}`}>
            <p className="rs-section-line">{SECTION_LINE}</p>
            <h2 id={`rs-sec-${s.no}`} className="rs-h2">
              <span className="rs-no">{s.no}</span>
              {s.title}
            </h2>
            {/* 고정 문자열(sample-content.ts) — 사용자 입력이 섞이지 않는다 */}
            <div className="rs-body" dangerouslySetInnerHTML={{ __html: s.html }} />
          </section>
        ))}

        <SampleEndMarker />
        <SampleChoiceBox place="end" />

        <p className="rs-back" data-hide-print>
          <Link href="/evaluate" className={linkClass}>
            이름 평가
          </Link>
          {" · "}
          <Link href="/compare" className={linkClass}>
            후보 이름 비교
          </Link>
        </p>
      </main>
      <Footer />
    </>
  );
}
