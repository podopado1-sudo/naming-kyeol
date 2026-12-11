/**
 * 추천 탭의 순서 안내 한 줄 — 위 카드보다 점수가 높은 카드가 아래에 보이는 목록에만 카테고리 띠에 적는다(2026-12-11 순서 규칙 셋).
 *
 * 서버는 점수만으로 줄 세우지 않고, 화면은 응답 순서를 그대로 그린다(다시 줄 세우지 않는다 — tests/order-rules-1211.test.mjs).
 *  - 한자 이름: 실명 먼저·1~3위는 요청 성별 출생 100명 이상 먼저·반대 성별로 기우는 이름은 아래로·1위에서는 반대 성별이 더 많은 이름 빼기 — 모두 출생신고 통계로 정한다
 *  - 순우리말: 같은 첫·끝 음절이 몰리지 않게(셋째부터 뒤로), 성별 무관이면 상위 3에 남녀 이름을 섞는다
 *  - 3글자: 위에 더해 큐레이션 사전 이름이 조합 이름보다 먼저
 *
 * 늘 띄우지 않는 까닭(날짜 두 개 덤프에 규칙을 흉내 낸 어림): 순우리말·3글자 단독 화면은 10개를 청하면 점수 차례 그대로인 목록이 대부분이고(95%·89%), 30개면 모든 목록에서
 * 미룬 이름의 점수가 뒤집힌다. 한자 이름 탭은 핵심 추천보다 점수가 높은 카드가 있는 호출이 남아 218 중 25 → 92 로 늘고, 뒤집힌 쌍은 모두 출생 통계(노트·100명·10명·반대 성별)로 설명된다.
 * 내부 문턱은 화면에 적지 않는다. 희귀 성씨 화면은 자기 순서 문장이 있고(SmartResultRare), 나머지 탭은 이 규칙들의 자리가 아니다.
 */
const TAIL = "점수가 더 높은 이름이 아래에 있을 수 있어요";

const ORDER_NOTES: ReadonlyMap<string, string> = new Map([
  ["standard", `출생신고 통계도 함께 보고 순서를 정해서, ${TAIL}`],
  ["pure-korean", `비슷한 이름이 몰리지 않게 섞어 놓아서, ${TAIL}`],
  ["three-syllable", `사전에 모아 둔 이름을 먼저 놓고 비슷한 이름이 몰리지 않게 해서, ${TAIL}`],
]);

/**
 * @param type 카테고리 타입("standard" · "pure-korean" · "three-syllable" …)
 * @param shownScores 카드 순서대로, 화면에 보이는 점수(정수로 반올림한 값). 점수를 보이지 않는 카드는 null
 * @returns 위 카드보다 점수가 높은 카드가 아래에 있으면 안내 한 줄, 없거나 안내가 없는 탭이면 null
 */
export function scoreOrderNote(type: string, shownScores: readonly (number | null)[]): string | null {
  const note = ORDER_NOTES.get(type);
  if (!note) return null;
  const scores = shownScores.filter((s): s is number => s != null);
  return scores.some((s, i) => i > 0 && s > scores[i - 1]) ? note : null;
}
