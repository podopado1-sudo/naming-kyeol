import type { MetadataRoute } from "next";
import { getAllReadings } from "@/lib/hanja-seo";
import { getCuratedNames, getPublishedDripNames, NAME_PICK_READINGS } from "@/lib/name-seo";
import { getAllInsights } from "@/lib/insights";

/**
 * /sitemap.xml 자동 생성
 *
 * 모든 정적 라우트를 우선순위와 함께 노출.
 * - 홈/메서드/가이드: priority 1.0 (랜딩/SEO 핵심)
 * - 추천 도구: priority 0.8 (전환 페이지)
 * - 보조 도구(쌍둥이/이중이름 등): priority 0.6
 * - 운영(소개/문의): priority 0.4
 * - 사용자 데이터 페이지(favorites)는 사이트맵에 넣지 않는다(색인 제외는 favorites/layout.tsx 의 noindex 메타 — 2026-11-27 robots.txt 차단을 걷었다)
 *
 * 환경변수 NEXT_PUBLIC_SITE_URL 로 도메인 주입.
 */
const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "https://namingkyeol.com";

// 경로 + 우선순위 + 변경 빈도 매핑
const ROUTES: Array<{
  path: string;
  priority: number;
  changeFrequency: MetadataRoute.Sitemap[number]["changeFrequency"];
  /**
   * 그 화면의 내용이 바뀐 날(YYYY-MM-DD) — 없으면 아래 공통 lastModified. 새 화면·내용이 바뀐 화면만 준다
   * (2026-11 /ohaeng 설계 §7 — '2026-11-25' 는 /ohaeng·순우리말 리포트 배포일(2파), '2026-11-26' 은 /evaluate 한자 입력 배포일(3파))
   */
  lastModified?: string;
}> = [
  // 랜딩/교육 — 최상위
  { path: "", priority: 1.0, changeFrequency: "weekly" },
  { path: "method", priority: 0.9, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 11-25 자원오행 보완 카드 → /ohaeng 링크, 11-27 수리사격 원형이정·미학 행 설명, 12-28 미학 배점·음운 카드·유행 이름 문장
  { path: "guide", priority: 0.9, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 11-25 04장 → /ohaeng 링크(D7)·리포트 목록에 순우리말 리포트, 11-27 04장 점수 비중 문장, 12-28 03장 혼합형 → /three-syllable 링크

  // 핵심 추천 도구
  { path: "search", priority: 0.8, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 소개 글 — 미학 점수가 성씨를 보는 범위
  { path: "evaluate", priority: 0.8, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 한자로 넣어도 된다는 안내(2026-12-28). 그 전 2026-11-26: 음절별 한자 칸·설명 글 '아기 이름 한자 정하기'·메타(2026-11 한자 입력 — 3파 배포일)
  { path: "analysis", priority: 0.8, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 소개 글(미학 점수의 성씨)·메타 설명(출생지 뺌)

  // 보조 추천 도구
  { path: "pure-korean", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-11-27" }, // 순우리말 리포트 링크 · 11/27 설명 숫자·결과 화면
  { path: "creative", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-11-27" }, // 안내·메타 설명을 실제 결과(성씨 낱말 이름·흔치 않은 실명)로
  { path: "three-syllable", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-11-27" }, // 머리말 '성 뒤에 세 글자'(옛 '성씨 포함' — 엔진은 성 + 세 음절)·결과 화면이 처음으로 그려짐
  { path: "required-char", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 소개 글 — 유행 이름·낱말을 거르는 범위
  { path: "parent-based", priority: 0.7, changeFrequency: "monthly" },
  { path: "twin", priority: 0.6, changeFrequency: "monthly" },
  { path: "dual-name", priority: 0.6, changeFrequency: "monthly" },
  { path: "rare-surname", priority: 0.6, changeFrequency: "monthly", lastModified: "2026-11-27" }, // 종합 점수·음절별 한자·출생일 안내·고려사항
  // 부족한 오행 찾기 — 이름 대신 생년월일만 받는 보조 도구(2026-11)
  { path: "ohaeng", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-11-26" }, // 11-25 첫 배포, 11-26 한자 예 설명 문장(3파)
  // 후보 이름 비교 — 마음에 둔 이름 2~5개를 같은 조건으로 나란히(2026-12-16 첫 배포)
  { path: "compare", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-12-16" },

  // 상호 작명 (인명과 별도 벌티컬)
  { path: "company", priority: 0.7, changeFrequency: "monthly", lastModified: "2026-12-28" }, // 안내 글(넣은 말이 이름에 들어가지 않는 까닭 — 업종어·활용한 꼴)

  // 운영 페이지
  { path: "about", priority: 0.4, changeFrequency: "yearly", lastModified: "2026-12-28" }, // 원칙 카드·설명 '유행 배제' → '유행 이름 감점'(빼는 것은 목록의 일부뿐)
  { path: "contact", priority: 0.4, changeFrequency: "yearly" },
  { path: "privacy", priority: 0.3, changeFrequency: "yearly", lastModified: "2026-12-28" }, // 출생지 항목·오행 찾기 입력값(11-25)·이름 평가의 한자 입력(11-26)·광고 스크립트를 싣는 화면(11-27)·후보 이름 비교(12-16)·리포트 견본 사용 통계(12-28 — 시행일)

  // 한자 사전 인덱스
  { path: "hanja", priority: 0.8, changeFrequency: "monthly", lastModified: "2026-11-27" }, // 11-26 인덱스에 이름 평가 한 줄(HanjaEvaluateLine), 11-27 머리말 글자 수

  // 이름 뜻 사전 인덱스 — lastmod 는 아래 sitemap() 이 가장 최근 코호트 개방일로 올린다
  { path: "name", priority: 0.8, changeFrequency: "weekly" },
];

export default function sitemap(): MetadataRoute.Sitemap {
  // 실제 콘텐츠가 바뀐 날짜로 수동 갱신 — new Date()로 매 빌드 전 URL을 재도장하면
  // 주간 드립 빌드마다 무변경 URL 수천 개의 lastmod가 갱신돼 구글이 lastmod 신호를
  // 도메인 단위로 무시하게 된다. 드립 이름은 아래에서 자기 개방일(pa)을 쓴다.
  const lastModified = new Date("2026-09-03");
  // 이름 쪽(/name/…) 전부와 /name 인덱스가 함께 바뀐 날 — 순위의 기간(2008~2019년)·출생신고 건수, '다른 이름' 목록(첫 음절·끝 음절).
  // 이름 쪽 틀을 다시 고치면 이 날짜를 올린다. 그 뒤에 열리는 드립 이름은 자기 개방일이 더 늦어 그대로 개방일이다
  const namePagesChanged = new Date("2026-12-28");

  // 공개된 드립 이름(개방일 오름차순) — 아래 dripRoutes 와 /name 인덱스 lastmod 가 함께 쓴다
  const dripNames = getPublishedDripNames();
  // /name 인덱스의 '새로 실린 이름'·'인기 이름 N개'는 코호트가 열릴 때마다 바뀐다 — 그 쪽 lastmod 는
  // 가장 최근에 열린 코호트의 개방일(namePagesChanged 보다 늦을 때만). 옛 사이트맵은 9/06~10/25 드립 내내 공통 날짜에 머물렀다
  // (2026-12-14 드립 재개 결정 때 — tests/drip-resume-1214.test.mjs).
  const latestDripDate = dripNames.length ? new Date(dripNames[dripNames.length - 1].publishedAt) : null;
  const routeLastModified = (r: (typeof ROUTES)[number]): Date => {
    const own = r.lastModified ? new Date(r.lastModified) : lastModified;
    if (r.path !== "name") return own;
    return latestDripDate && latestDripDate > namePagesChanged ? latestDripDate : namePagesChanged;
  };

  const staticRoutes: MetadataRoute.Sitemap = ROUTES.map((r) => ({
    url: r.path ? `${SITE_URL}/${r.path}` : SITE_URL,
    lastModified: routeLastModified(r),
    changeFrequency: r.changeFrequency,
    priority: r.priority,
  }));

  // 한자 사전 — 독음 페이지만 등재한다(글자 상세는 아래 참조).
  const readingRoutes: MetadataRoute.Sitemap = getAllReadings().map(
    (reading) => ({
      url: `${SITE_URL}/hanja/${encodeURIComponent(reading)}`,
      // 맨 위에 '이름에 권하는 한자'를 실은 쪽만 그날로(2026-12-28)
      lastModified: NAME_PICK_READINGS.has(reading) ? new Date("2026-12-28") : lastModified,
      changeFrequency: "monthly" as const,
      priority: 0.6,
    }),
  );

  // 글자 상세 페이지는 사이트맵에서 뺀다 (2026-10-06).
  // 이력: 2026-07-15 2단계로 전체 상세 글자 9,096쪽을 등재했으나(당시 색인 70%·thin 경보 없음),
  // 나흘 뒤 구글 유입 급락 + 2026-10-06 애드센스 "가치가 별로 없는 콘텐츠" 거절. 페이지는
  // 그대로 두고(hanja/[slug] generateMetadata에서 noindex,follow) 검색 축인 독음·이름 페이지만 등재한다.

  // 이름 뜻 페이지 — 단계적 공개 전략:
  // 1차로 대법원 실명 빈도 상위 1,000개만 등재(전부 빈도 80+·자연어 뜻 보유).
  // "○○ 이름 뜻" 검색 수요가 큰 핵심부터 색인 가속하고, 색인율 확인 후 확대한다.
  // (1,001~3,305위 미등재 이름 페이지는 생성은 되며 내부링크로 크롤된다)
  const nameRoutes: MetadataRoute.Sitemap = getCuratedNames(1000).map(
    (name) => ({
      url: `${SITE_URL}/name/${encodeURIComponent(name)}`,
      lastModified: namePagesChanged,
      changeFrequency: "monthly" as const,
      priority: 0.6,
    }),
  );

  // 주간 드립 코호트 — 공개된 이름은 전부 등재한다 (lastmod = 개방일, 이름 쪽 틀이 그 뒤에 바뀌었으면 그날).
  // 드립 이름은 전부 rank 3,306 이하라 위 상위 1,000과 겹치지 않는다. 2026-12-28 부터는 '다른 이름' 목록이
  // 순위가 가까운 이름을 골라 이 이름들도 거의 모두 다른 이름 쪽에서 이어진다(그 전에는 코호트의 78%가 사이트맵으로만 닿았다).
  const dripRoutes: MetadataRoute.Sitemap = dripNames.map(
    ({ name, publishedAt }) => ({
      url: `${SITE_URL}/name/${encodeURIComponent(name)}`,
      lastModified: new Date(publishedAt) > namePagesChanged ? new Date(publishedAt) : namePagesChanged,
      changeFrequency: "monthly" as const,
      priority: 0.5,
    }),
  );

  // 데이터 리포트(/guide/[slug]) — 갱신일을 lastmod로.
  const insightRoutes: MetadataRoute.Sitemap = getAllInsights().map((a) => ({
    url: `${SITE_URL}/guide/${a.slug}`,
    lastModified: new Date(a.updated),
    changeFrequency: "monthly" as const,
    priority: 0.7,
  }));

  return [...staticRoutes, ...insightRoutes, ...readingRoutes, ...nameRoutes, ...dripRoutes];
}
