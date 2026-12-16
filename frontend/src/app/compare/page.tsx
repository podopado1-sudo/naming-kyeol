/**
 * /compare — 후보 이름 비교 (2026-12-16 — 결제 전 순서의 둘째 단계: 이름을 거의 정한 부모가 2~5개 후보를 같은 조건으로 나란히 본다)
 *
 * 서버 컴포넌트다. 머리말(h1·리드)과 설명 글(CompareGuide)을 서버 렌더 HTML 에 싣고 CompareClient 에 넘긴다 — 폼이 보일 때만 그리고
 * 결과가 뜨면 빼서(결과가 화면 맨 위부터) /evaluate 의 guide 와 같은 꼴이다. metadata 는 서버 컴포넌트에서만 export 할 수 있어 이 파일에 둔다.
 * openGraph 는 얕은 병합이라 BASE_OPEN_GRAPH 를 펼친다(CLAUDE.md). 주소에 입력값이 들어가므로 robots 가 `/compare?` 를 막는다(TOOL_QUERY_VARIANTS).
 * 광고 로더는 싣지 않는다(lib/ad-scope.ts 목록 밖 — 도구 화면).
 */
import type { Metadata } from "next";

import { ApiWarmup } from "@/components/design/ApiWarmup";
import { Footer } from "@/components/design/Footer";
import { Header } from "@/components/design/Header";
import { BASE_OPEN_GRAPH } from "@/lib/og";

import { CompareClient } from "./CompareClient";
import { CompareGuide } from "./CompareGuide";

export const metadata: Metadata = {
  title: "후보 이름 비교 — 뜻·한자·점수 나란히 보기",
  description:
    "마음에 둔 아기 이름 2~5개를 같은 성씨·같은 조건으로 나란히 비교합니다. 이름 뜻과 한자, 종합·미학·조화 점수, 같은 이름을 쓰는 아기 수(출생신고 통계), 부를 때의 소리를 한 화면에서 무료로 볼 수 있어요.",
  alternates: { canonical: "/compare" },
  openGraph: {
    ...BASE_OPEN_GRAPH,
    title: "후보 이름 비교 — 이름의 결",
    description: "아기 이름 후보 2~5개의 뜻·한자·점수·같은 이름 아기 수를 나란히",
    url: "/compare",
  },
};

export default function ComparePage() {
  return (
    <>
      {/* 헤더 메뉴에 없는 화면이라 아무것도 켜지 않는다(기본값 'none') */}
      <Header />
      <CompareClient intro={<CompareIntro />} guide={<CompareGuide />} />
      <Footer />
      <ApiWarmup />
    </>
  );
}

function CompareIntro() {
  return (
    <header className="mb-10 space-y-3 text-center">
      <p className="eyebrow">COMPARE · 후보 비교</p>
      <h1 className="font-serif text-3xl font-bold leading-snug tracking-tight text-navy md:text-4xl">후보 이름 비교</h1>
      <div className="mx-auto max-w-xl space-y-2 text-[15px] leading-relaxed text-text-2">
        <p>
          마음에 둔 이름 2~5개를 같은 성씨·같은 조건으로 나란히 봅니다. 이름 뜻과 한자, 점수, 같은 이름을 쓰는 아기 수,
          부를 때의 소리를 한 화면에서 견줄 수 있어요. 어느 이름이 낫다고 골라 드리지는 않습니다.
        </p>
        <p className="text-sm text-text-3">
          입력한 값은 결과를 만드는 데 쓰고 이 화면의 주소에 남습니다. 공유 링크에는 생년월일을 싣지 않아요.
        </p>
      </div>
    </header>
  );
}
