/**
 * NamePhrase — 추천 카드의 이름 뜻 한 줄("두루 미치고 아름다운 이름", 2026-12-16).
 * 한자·훈 줄 아래에 둔다. 서버가 뜻을 주지 않은 카드(한자 없는 이름·말 조각이 없는 글자·옛 응답)는 아무것도 그리지 않는다.
 */
import type { CSSProperties } from "react";

import { cardPhrase } from "@/lib/name-phrase";

export function NamePhrase({
  phrase,
  fontSize = 15,
  style,
}: {
  phrase: string | null | undefined;
  fontSize?: number;
  style?: CSSProperties;
}) {
  const text = cardPhrase(phrase);
  if (!text) return null;
  return (
    <p
      style={{
        margin: "8px 0 0",
        fontFamily: "var(--font-sans)",
        fontSize,
        lineHeight: 1.6,
        color: "var(--color-text)",
        wordBreak: "keep-all",
        overflowWrap: "anywhere",
        ...style,
      }}
    >
      {text}
    </p>
  );
}
