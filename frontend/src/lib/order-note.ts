/**
 * 추천 탭의 순서 안내 한 줄 — 위 카드보다 점수가 높은 카드가 아래에 보이는 목록에만 카테고리 띠에 적는다(2026-12-11 순서 규칙 셋).
 *
 * 서버는 점수만으로 줄 세우지 않고, 화면은 응답 순서를 그대로 그린다(다시 줄 세우지 않는다). 문장에는 그 탭의 차례를 정하는 규칙을 적는다 — 목록마다 그 규칙이 다 걸리지는 않는다.
 *  - 한자 이름: 실명 먼저·1~3위는 요청 성별 출생 100명 이상 먼저·반대 성별로 기우는 이름은 아래로·1위에서는 반대 성별이 더 많은 이름 빼기 — 모두 출생신고 통계다
 *  - 순우리말: 같은 첫·끝 글자는 열 칸마다 2개까지라 미룬 이름이 다음 칸 앞(11·21위)에 온다(서버 SyllableSpread.ByPage). 성별 무관이면 1~3위에 여자·남자·공용 이름을 하나씩 놓아
 *    (NoneGenderTopMix) 4위에서도 뒤집힌다
 *  - 3글자: 미리 모아 둔 이름(서버 큐레이션 파일)이 조합해 만든 이름보다 먼저이고, 같은 첫·끝 글자는 셋째부터 뒤로. 성별 무관 '순우리말' 유형은 위 섞기가 늘 걸려 문장이 따로다.
 *    모아 둔 이름만 보이는 목록도 같은 문장이다 — 응답에 모아 둔 이름인지 알리는 칸이 없다. /search 3글자 탭은 고른 뒤 점수순이라 뜨지 않는다
 * 안내가 뜨는 목록 수와 뒤집힌 까닭을 센 값은 tests/order-rules-1211.test.mjs '안내 한 줄' 머리 주석 한 곳에 둔다.
 *
 * 섞기는 '남녀'라고 적지 않는다 — 올린 이름이 공용인 때가 많고(순우리말 131 중 116), 3글자 부드러운 톤은 모아 둔 이름에 남자 이름이 없어 여자·공용만 섞인다.
 * 내부 문턱은 화면에 적지 않는다. 희귀 성씨 화면은 자기 순서 문장이 있고(SmartResultRare), 나머지 탭은 이 규칙들의 자리가 아니다.
 */
import { NAME_TYPE_LABEL } from "./specialty-candidates";

const TAIL = "점수가 더 높은 이름이 아래에 있을 수 있어요";

/** mixed = 서버가 1~3위의 성별을 섞은 목록(mixesGenders), plain = 그 밖. 없으면 안내하지 않는다 */
const ORDER_REASONS: ReadonlyMap<string, { plain: string; mixed?: string }> = new Map([
  ["standard", { plain: "출생신고 통계도 함께 보고 순서를 정해서" }],
  [
    "pure-korean",
    {
      plain: "비슷한 이름이 몰리지 않게 섞어 놓아서",
      mixed: "앞쪽에는 성별을 섞어 놓고 비슷한 이름이 몰리지 않게 해서",
    },
  ],
  [
    "three-syllable",
    {
      plain: "미리 모아 둔 이름을 먼저 놓고 비슷한 이름은 흩어 놓아서",
      mixed: "앞쪽에는 성별을 섞어 놓고 비슷한 이름이 몰리지 않게 해서",
    },
  ],
]);

/** 결과 화면 카테고리에서 여기에 쓰는 칸만(SmartResult UICategory) */
export interface OrderNoteCategory {
  type: string;
  names: readonly {
    hasScore: boolean;
    /** 카드에 보이는 점수(정수로 반올림한 값) */
    finalScore: number;
    tags: readonly string[];
  }[];
}

/** 서버가 1~3위의 성별을 섞는 목록인가 — 성별 무관 요청의 순우리말 탭, 3글자는 '순우리말' 유형만(한자·혼합 유형과 남녀 요청은 섞지 않는다) */
function mixesGenders(cat: OrderNoteCategory, gender: string | undefined): boolean {
  if (gender === "male" || gender === "female") return false;
  if (cat.type === "pure-korean") return true;
  return cat.type === "three-syllable" && cat.names.every((n) => n.tags.includes(NAME_TYPE_LABEL["pure-korean"]));
}

/**
 * @param cat 카테고리 — 카드는 화면에 그리는 차례
 * @param gender 요청 성별(API 값). male·female 이 아니면 성별 무관
 * @returns 위 카드보다 점수가 높은 카드가 아래에 있으면 안내 한 줄, 없거나 까닭을 적어 둔 목록이 아니면 null. 점수를 보이지 않는 카드는 건너뛴다
 */
export function scoreOrderNote(cat: OrderNoteCategory, gender: string | undefined): string | null {
  const reasons = ORDER_REASONS.get(cat.type);
  const reason = mixesGenders(cat, gender) ? reasons?.mixed : reasons?.plain;
  if (!reason) return null;
  const scores = cat.names.filter((n) => n.hasScore).map((n) => n.finalScore);
  return scores.some((s, i) => i > 0 && s > scores[i - 1]) ? `${reason}, ${TAIL}` : null;
}
