/**
 * 추천 탭의 순서 안내 한 줄 — 위 카드보다 점수가 높은 카드가 아래에 보이는 목록에만 카테고리 띠에 적는다(2026-12-11 순서 규칙 셋).
 *
 * 서버는 점수만으로 줄 세우지 않고, 화면은 응답 순서를 그대로 그린다(다시 줄 세우지 않는다 — tests/order-rules-1211.test.mjs). 문장에는 그 목록에서 실제로 차례를 바꾼 까닭만 적는다.
 * 아래 수는 규칙을 넣은 엔진의 출력으로 센 것(한자 이름은 덤프 654호출, 나머지는 89성 × 성별 3 × 톤 3):
 *  - 한자 이름: 실명 먼저·1~3위는 요청 성별 출생 100명 이상 먼저·반대 성별로 기우는 이름은 아래로·1위에서는 반대 성별이 더 많은 이름 빼기 — 모두 출생신고 통계다.
 *    안내가 뜨는 목록 291, 점수가 뒤집힌 쌍 1,131개가 모두 이 넷으로 설명된다. 핵심 추천보다 점수가 높은 카드가 있는 호출은 남아 218 중 25 → 92
 *  - 순우리말: 같은 첫·끝 글자는 열 칸마다 2개까지라 미룬 이름이 다음 칸 앞(11·21위)에 온다(서버 SyllableSpread.ByPage). 성별 무관이면 1~3위에 여자·남자·공용 이름을 하나씩 놓아
 *    (NoneGenderTopMix) 4위에서도 뒤집힌다. 안내가 뜨는 목록은 무관 267 중 10개 131 · 20개 247 · 30개 258, 남녀 534 중 0 · 403 · 467 이고 뒤집힘은 이 세 자리뿐이다
 *  - 3글자: 사전 이름이 조합 이름보다 먼저이고, 같은 첫·끝 글자는 셋째부터 뒤로. 성별 무관 '순우리말' 유형은 위 섞기도 한다 — 그 267목록은 늘 4위에서 뒤집혀 문장이 따로다
 *    (10개에 보이는 뒤집힘은 섞기 몫이고 20개의 110 · 30개의 267목록에는 미룬 이름의 것도 있다). 그 밖의 유형·성별은 2,136호출 중 10개 369 · 20개 1,386 · 30개 2,049.
 *    /search 3글자 탭은 고른 뒤 점수순이라 뜨지 않는다(801 중 0)
 *
 * 섞기는 '남녀'라고 적지 않는다 — 올린 이름이 공용인 때가 많고(순우리말 131 중 116), 3글자 부드러운 톤은 사전에 남자 이름이 없어 여자·공용만 섞인다.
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
      mixed: "앞쪽 이름은 성별을 섞고 비슷한 이름이 몰리지 않게 해서",
    },
  ],
  [
    "three-syllable",
    {
      plain: "사전에 모아 둔 이름을 먼저 놓고 비슷한 이름이 몰리지 않게 해서",
      mixed: "앞쪽 이름은 성별을 섞고 비슷한 이름이 몰리지 않게 해서",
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
