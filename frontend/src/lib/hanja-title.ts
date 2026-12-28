import { getHanja } from "@/lib/hanja-seo";
import { glossForReading } from "@/lib/name-seo";

/**
 * 글자 상세 제목의 괄호 안 — 기본은 독음만('瑞(서) — 뜻·획수·오행')이고, 아래 40자만 화면의 큰 제목처럼 훈까지 적는다
 * ('抒(풀 서) — 뜻·획수·오행'). '풀 서'·'복 지 한자'처럼 뜻으로 글자를 찾는 검색이 있어 몇십 쪽에서만 먼저 해 본다(2026-12-28).
 *
 * 고른 기준: 네이버 검색어 표에 훈으로 나온 글자 셋(抒·祉 는 12/28 표, 㥠 는 11/19 표) + 이름 사전에서 고른 37자 —
 * 이름마다 첫째 한자 조합의 글자에 그 이름의 출생신고 건수를 더해(순우리말 이름 제외) 많은 순. 신고된 한자의 통계가 아니다.
 * 모두 독음이 하나이고, 첫 훈이 '훈 음' 꼴이며, 그 훈이 사전(data/data-naver.csv)에 있다. 이 사이트가 이름 풀이용으로
 * 앞에 붙인 훈은 찾는 말이 아니라 뺐다(荷 연꽃 하·始 처음 시·至 지극할 지). 넓힐지는 검색어 표를 보고 사용자가 정한다 — 그 전에는 목록을 늘리지 않는다.
 */
export const GLOSS_TITLE_CHARS: ReadonlySet<string> = new Set(
  "抒祉㥠俊炫恩潤智民敏宇緖佑眞書元秀豪星娥柔彬勝在素燦雅喜瑞正周榮有道珠采東夏赫園",
);

/** 위 40쪽의 제목이 바뀐 날 — /sitemap-hanja.xml 의 lastmod */
export const GLOSS_TITLE_CHANGED = "2026-12-28";

export function charTitle(char: string): string {
  const record = getHanja(char)!;
  const label = GLOSS_TITLE_CHARS.has(char)
    ? glossForReading(record.m, record.r[0])
    : record.r.join("·");
  return `${char}(${label}) — 뜻·획수·오행`;
}
