import type { Metadata } from "next";
import { BASE_OPEN_GRAPH } from "@/lib/og";
import { ApiWarmup } from "@/components/design/ApiWarmup";

// 메타 설명은 page.tsx 안내와 같은 것을 말한다 — 엔진(CreativeNamingEngine)이 실제로 내는 것: 성씨와 이어 읽으면 낱말이 되는 이름
// (검수한 낱말 VerifiedSurnameWords 가 있는 성씨만 — 한솔·정결)과 성씨와 발음이 어울리는 흔치 않은 실명.
// 옛 설명 '성씨의 한자 뜻을 활용해 … 김(金)+빛나리, 박(朴)+소담'은 엔진에 없는 예시(빛나리)와 자리를 받지 않는 뜻 확장 행(소담)이었다(2026-11-27 재검토)
export const metadata: Metadata = {
  title: "창의적 작명",
  description:
    "성씨와 이어 읽으면 낱말이 되는 이름(한솔·정결처럼 그런 짝이 있는 성씨만)과, 성씨와 발음이 어울리는 흔치 않은 실명을 함께 추천합니다.",
  alternates: { canonical: "/creative" },
  openGraph: {
    ...BASE_OPEN_GRAPH,
    title: "창의적 작명 — 이름의 결",
    description: "성씨와 이어 읽으면 낱말이 되는 이름과 성씨와 발음이 어울리는 흔치 않은 실명 추천",
    url: "/creative",
  },
};

export default function CreativeLayout({ children }: { children: React.ReactNode }) {
  return (
    <>
      {children}
      <ApiWarmup />
    </>
  );
}
