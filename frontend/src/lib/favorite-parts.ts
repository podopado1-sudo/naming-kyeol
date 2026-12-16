/**
 * 저장한 이름(즐겨찾기)의 성·이름 — /favorites 의 '다시 보기'와 /compare 의 '저장한 이름에서 넣기'·'비교하기'가 함께 쓴다
 * (2026-12-16 — /favorites 화면 파일에 있던 nameParts 를 옮겼다. 규칙은 그대로).
 *
 * 저장된 값을 믿되 두 경우는 splitFullName 으로 다시 나눈다 (감사 EV-6).
 * - 성·이름이 비었거나 합쳐도 fullName 이 안 되는 항목
 * - 2026-10-21 이전 평가 화면 저장분: fullName[0]으로 성을 잘라 '남궁민'이 '남'+'궁민'으로 들어갔다.
 *   그때 저장분은 gender 가 없으므로, gender 없는 1자 성 항목이 복성으로 읽히면 복성을 따른다
 *   (지금 저장분은 gender 를 늘 담고, 입력한 성을 그대로 쓴다)
 */
import type { FavoriteName } from "./favorites";
import { splitFullName } from "./name-split";

export function favoriteNameParts(
  f: Pick<FavoriteName, "fullName" | "lastName" | "name" | "gender">
): { lastName: string; name: string } {
  const split = splitFullName(f.fullName);
  if (!f.lastName || !f.name || f.lastName + f.name !== f.fullName) return split;
  const legacyCut = f.gender === undefined && f.lastName.length === 1 && split.lastName.length === 2;
  return legacyCut ? split : { lastName: f.lastName, name: f.name };
}
