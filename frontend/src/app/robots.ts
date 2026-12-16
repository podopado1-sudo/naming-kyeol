import type { MetadataRoute } from "next";

/**
 * /robots.txt 자동 생성
 *
 * 정책:
 * - 검색 엔진 봇 (Googlebot, Bingbot, Naverbot/Yeti, Daumoa) → 전체 허용
 * - AI 학습/스크래퍼 봇 → 전체 차단 (콘텐츠 학습 데이터로 쓰이는 것 방지)
 * - /favorites(이 브라우저의 저장 목록)는 수집을 막지 않는다 — 색인 제외는 그 쪽의 robots 메타(noindex, follow — favorites/layout.tsx)가 맡는다.
 *   disallow 로 막으면 봇이 그 noindex 를 읽지 못해, 머리말 링크만 보고 '차단되었지만 색인됨'이 될 수 있다(2026-11-27 favorites-robots-only).
 * - sitemap.xml 위치 명시
 *
 * 환경변수 NEXT_PUBLIC_SITE_URL 로 도메인 주입.
 */
const SITE_URL = process.env.NEXT_PUBLIC_SITE_URL ?? "https://namingkyeol.com";

// AI 학습/스크래퍼 봇 차단 목록
// 좋은 봇은 robots.txt를 존중하므로 명시 차단으로 트래픽 절감 + 콘텐츠 보호
const BLOCKED_AI_BOTS = [
  // OpenAI
  "GPTBot",           // ChatGPT 학습용 크롤러
  "ChatGPT-User",     // ChatGPT 브라우징
  "OAI-SearchBot",    // OpenAI 검색
  // Anthropic
  "ClaudeBot",
  "anthropic-ai",
  "Claude-Web",
  // Google AI (검색 Googlebot은 별도, 학습용만 차단)
  "Google-Extended",  // Bard/Gemini 학습
  // Meta/Facebook
  "FacebookBot",
  "Meta-ExternalAgent",
  // 기타 학습 봇
  "CCBot",            // Common Crawl (대형 AI 학습 데이터셋)
  "Bytespider",       // TikTok/ByteDance
  "PerplexityBot",
  "Amazonbot",
  "Applebot-Extended",
  "Diffbot",
  "ImagesiftBot",
  "Omgilibot",
  "YouBot",
];

// 도구 페이지의 쿼리 변형(/required-char?char=熙, /evaluate?name=지우 …)은 수집 금지.
// 한자·이름 페이지의 CTA 링크를 타고 네이버가 /required-char?char= 118개를 따로 수집해
// "동일 제목/설명 다수"로 진단(2026-09-26 사이트진단) — canonical(/required-char)만으로는
// 네이버가 중복 집계를 멈추지 않았다. 접두 일치라 /required-char 자체는 허용된다.
// /search?는 JSON-LD SearchAction 대상이라 막지 않는다. /compare? 는 결과 주소에 성씨·이름·생년월일이 들어간다(2026-12-16).
const TOOL_QUERY_VARIANTS = ["/required-char?", "/evaluate?", "/analysis?", "/compare?"];

// 화면이 fetch 로 읽는 정적 데이터(/data/hanja-pick/v1/*.json — /evaluate 한자 고르기의 음절별 후보 목록)는 수집 금지.
// 색인할 본문이 아니라 화면 재료이고, 같은 사실(글자·훈·자원오행·획수·이름에 피하는 글자)은 /hanja 쪽마다 HTML 로 이미 공개돼 있다.
// robots 는 따르는 봇만 막는다(접근 제한이 아니다) — 색인돼야 하는 내용을 /data/ 에서만 읽어 그리는 화면을 만들지 말 것.
const STATIC_DATA = "/data/";

export default function robots(): MetadataRoute.Robots {
  return {
    rules: [
      // 1. 검색 엔진 봇 — 명시적으로 허용 (SEO 인덱싱)
      {
        userAgent: ["Googlebot", "Bingbot", "Naverbot", "Yeti", "Daumoa"],
        allow: "/",
        disallow: ["/api/", STATIC_DATA, ...TOOL_QUERY_VARIANTS],
      },
      // 2. AI 학습/스크래퍼 봇 — 전체 차단
      {
        userAgent: BLOCKED_AI_BOTS,
        disallow: "/",
      },
      // 3. 그 외 모든 봇 — 기본 정책 (사이트 허용, 민감 영역 제외)
      {
        userAgent: "*",
        allow: "/",
        disallow: ["/api/", STATIC_DATA, ...TOOL_QUERY_VARIANTS],
      },
    ],
    sitemap: `${SITE_URL}/sitemap.xml`,
    host: SITE_URL,
  };
}
