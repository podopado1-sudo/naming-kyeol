// /required-char 결과의 까닭 안내 — 0개 화면의 문장과 결과 위 안내(2026-12-01 이름 품질 묶음 required.Q3).
//
// 서버 응답은 후보 배열뿐이라(까닭 코드 없음) 화면이 판정한다. 판정 재료는 아래 표 하나이고, 문장을 띄우기 전에 실제 결과로 한 번 더 확인한다
// (끝 자리 0개 · '어디든'에서 첫 글자 이름만) — 결과와 맞지 않으면 아무 말도 하지 않는다.
// 상대 경로 import — 테스트(node 타입 지우기 + tests/resolve-ts.mjs)는 '@/' 별칭을 풀지 못한다
import { josa } from "../../lib/josa";

/**
 * 한자만 넣으면 끝 자리 이름이 나오지 않는 항렬자 — 첫 자리는 두음 꼴(lead), 끝 자리는 본음(base)인데 본음이 이 사이트가 이름에서 거르는
 * 한 글자 낱말이다(年 — 본음 '년'). 서버 RequiredCharEngine.ReadingFormsOf 가 정하는 꼴 그대로이고, 백엔드 테스트
 * (RequiredCharQuality1201Tests.FrontendTailBlockedTable_MatchesEngine)가 사전 전체로 다시 세어 이 표와 대조하고 끝 자리 0개·첫 자리 결과를 확인한다.
 * 글자 칸에 두음 꼴을 함께 넣으면(이름 추천 /search 의 항렬자 칸) 끝 자리도 두음 꼴로 나온다(서버 RequiredHanjaForms.TailUsesLead).
 */
export const TAIL_BLOCKED_HANJA: Readonly<Record<string, { base: string; lead: string }>> = {
  "年": { base: "년", lead: "연" },
  "撚": { base: "년", lead: "연" },
  "碾": { base: "년", lead: "연" },
  "秊": { base: "년", lead: "연" },
};

/** 결과를 받은 요청의 필수 글자 — 화면이 제출 때 잡은 값 */
export interface RequiredCharAsked {
  kind: "hangul" | "hanja";
  char: string;
  /** first · last · any */
  position: string;
}

function tailBlocked(asked: RequiredCharAsked): { base: string; lead: string } | null {
  if (asked.kind !== "hanja") return null;
  return Object.prototype.hasOwnProperty.call(TAIL_BLOCKED_HANJA, asked.char) ? TAIL_BLOCKED_HANJA[asked.char] : null;
}

/** '‘年’은 끝 자리에서 본음 ‘년’으로 읽혀' — 조사는 본음으로 고른다 */
function readsAtTail(char: string, base: string): string {
  return `‘${char}’${josa(base, "은/는")} 끝 자리에서 본음 ‘${base}’${josa(base, "으로/로")} 읽혀`;
}

/**
 * 0개 화면의 까닭 문장 — 아는 까닭이 아니면 null(화면은 일반 문장 '조건을 바꿔서 다시 시도해주세요').
 * 지금 아는 까닭은 하나: 표의 항렬자를 끝 자리에 넣었을 때(본음이 든 이름은 모두 걸러진다).
 */
export function requiredCharEmptyReason(asked: RequiredCharAsked, resultCount: number): string | null {
  if (resultCount !== 0 || asked.position !== "last") return null;
  const forms = tailBlocked(asked);
  if (!forms) return null;
  return (
    `${readsAtTail(asked.char, forms.base)}요. ‘${forms.base}’${josa(forms.base, "이/가")} 든 이름은 이 사이트가 만들지 않아 끝 자리 이름이 없어요 — ` +
    `첫 글자로 두거나, 이름 추천(/search)에서 글자 ‘${forms.lead}’${josa(forms.lead, "과/와")} 함께 넣어 주세요.`
  );
}

/**
 * '어디든'으로 넣은 표의 항렬자 — 결과가 모두 첫 글자 이름일 때 그 까닭을 결과 위에 알린다. 그 밖에는 null.
 * @param positions 받은 후보들의 자리(first · last)
 */
export function requiredCharTailNotice(asked: RequiredCharAsked, positions: readonly string[]): string | null {
  if (asked.position !== "any" || positions.length === 0 || !positions.every((p) => p === "first")) return null;
  const forms = tailBlocked(asked);
  if (!forms) return null;
  return (
    `${readsAtTail(asked.char, forms.base)} 첫 글자에 둔 이름만 골랐어요. ` +
    `끝 자리에 두려면 이름 추천(/search)에서 글자 ‘${forms.lead}’${josa(forms.lead, "과/와")} 함께 넣어 주세요.`
  );
}
