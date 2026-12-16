import type { Metadata } from "next";
import { BASE_OPEN_GRAPH } from "@/lib/og";
import { ApiWarmup } from "@/components/design/ApiWarmup";

export const metadata: Metadata = {
  title: "영어·한자 이중 이름",
  description:
    "영어 이름의 한글 표기에 인명용 한자를 붙여, 영어와 한국어로 함께 쓰는 한·영 이중 이름을 추천해요.",
  alternates: { canonical: "/dual-name" },
  openGraph: {
    ...BASE_OPEN_GRAPH,
    title: "영어·한자 이중 이름 — 이름의 결",
    description: "영어 이름의 한글 표기에 인명용 한자를 붙이는 이중 작명",
    url: "/dual-name",
  },
};

export default function DualNameLayout({ children }: { children: React.ReactNode }) {
  return (
    <>
      {children}
      <ApiWarmup />
    </>
  );
}
