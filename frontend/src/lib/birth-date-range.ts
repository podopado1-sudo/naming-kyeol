import { MIN_BIRTH_DATE } from "./ohaeng";

/**
 * 생년월일 칸(`<input type="date">`)의 min·max — 도구 화면과 홈 Hero 가 함께 쓴다(2026-12-15 review1215).
 *
 * max 가 없으면 Chrome 의 연도 조각이 여섯 자리까지 받아, PC 에서 20240315 를 이어 치면 연도가 202403 이 되고 제출이 막혔다.
 * max 의 연도가 네 자리면 네 자리에서 월로 넘어간다. 그래서 max 는 '오늘'이 아니라 넉넉한 고정값이다 —
 * 출산 예정일도 받는 칸이고(서버 범위 = 오늘 + 1년, 넘으면 서버가 문장으로 알린다), 정적 페이지라 빌드 날짜가 박히면 안 된다.
 */
export const BIRTH_DATE_RANGE = { min: MIN_BIRTH_DATE, max: "2100-12-31" } as const;
