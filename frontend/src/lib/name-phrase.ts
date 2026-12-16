/**
 * 이름 뜻 한 줄의 글(2026-12-16) — 서버가 준 말(Application/Engines/Utils/NameMeaningPhrase.cs)을 화면 글로 옮긴다.
 * 한자 이름의 말은 '이름'을 꾸미는 꼴이라 뒤에 '이름'을 붙인다("상서롭고 윤택한 이름"). 순우리말 이름의 뜻은
 * 꾸미는 꼴('하늘처럼 드넓고 포용력 있는' 110개)이면 붙이고, 이름씨로 끝나면('새벽별'·'환한 빛' 10개) 그대로 둔다.
 */
import type { HanjaSummary, NameMeaning } from "./types";

/** 카드의 이름 뜻 — 없으면 null(카드는 그 줄을 그리지 않는다) */
export function cardPhrase(phrase: string | null | undefined): string | null {
  const text = phrase?.trim();
  return text ? `${text} 이름` : null;
}

/** 끝 글자의 받침이 ㄴ 인가 — 순우리말 뜻 120개에서 꾸미는 꼴(…는·한·은·찬)과 이름씨(…별·빛·강·사람)가 이것으로 갈린다(테스트가 전부 센다) */
export function endsAdnominal(text: string): boolean {
  const code = text.charCodeAt(text.length - 1) - 0xac00;
  return code >= 0 && code < 11172 && code % 28 === 4;
}

export interface EvaluationPhrase {
  /** 앞머리 — 뜻을 푼 한자("瑞潤") 또는 '순우리말' */
  lead: string;
  /** lead 가 한자인가(세리프로 그린다) */
  hanja: boolean;
  text: string;
}

/**
 * 평가 결과의 이름 뜻. 앞머리에 뜻을 푼 글자를 함께 적는다 — 한자를 바꿔 다시 계산하는 동안 이 줄은 바로 앞 결과의 뜻이라,
 * 어느 글자의 뜻인지 줄 안에서 알 수 있어야 한다. 한자를 읽을 수 없으면(옛 응답) null.
 */
export function evaluationPhrase(
  meaning: NameMeaning | null | undefined,
  summary: HanjaSummary | null | undefined
): EvaluationPhrase | null {
  const phrase = meaning?.phrase?.trim();
  if (!meaning || !phrase) return null;
  if (meaning.source === "korean")
    return { lead: "순우리말", hanja: false, text: endsAdnominal(phrase) ? `${phrase} 이름` : phrase };
  const chars = summary?.syllables.map((s) => s.hanja?.character ?? "") ?? [];
  if (chars.length === 0 || chars.some((c) => !c)) return null;
  return { lead: chars.join(""), hanja: true, text: `${phrase} 이름` };
}
