// 2026-12-14 /name 대표 뜻의 맺음 — `npm test`
//
// /name 쪽은 대표 뜻(name-seo.json 의 mean) 뒤에 '이름'을 붙이고(본문 첫 문단·JSON-LD description·공유 카드),
// 검색 설명은 "'{뜻}' 뜻으로 풀이합니다"로 싣는다(app/name/[slug]/page.tsx). 그래서 뜻이 '-처럼'·'-게'·'-의'·'-로'로 끝나면
// '…연꽃처럼 이름'·'…마음의 뜻으로'처럼 깨진 문장이 나갔다(수연·주연·여울·연후 등 공개 32쪽, 개방 대기 48쪽 — 12/14 운영 확인).
// 고친 곳은 뜻의 원천(data/creative-name-meanings.json·data/combo-meanings.json — 조합 뜻이 대표 뜻이 되는 이름)이고,
// 이 테스트는 빌드 결과(name-seo.json)를 본다 — 원천을 다시 만들거나 1순위 조합이 바뀌어 그런 뜻이 다시 대표가 되면 실패한다.
// 외래 이름(fx)의 어원 문장('…라는')은 "…이름입니다"로 싣는 다른 틀이라 같은 규칙이지만 따로 적지 않는다(지금 맺음이 모두 '-는').
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";

const seo = JSON.parse(
  readFileSync(fileURLToPath(new URL("../src/data/name-seo.json", import.meta.url)), "utf8")
);

/** '이름' 앞에 둘 수 없는 맺음 — 부사격·관형격 조사와 부사형 어미 */
const BROKEN_ENDINGS = ["처럼", "게", "의", "로"];

test("/name 대표 뜻은 '-처럼'·'-게'·'-의'·'-로'로 끝나지 않는다('… 이름'·'… 뜻으로'가 깨진다)", () => {
  const bad = Object.entries(seo.names)
    .filter(([, r]) => typeof r.mean === "string" && r.mean !== "")
    .filter(([, r]) => BROKEN_ENDINGS.some((e) => r.mean.endsWith(e)))
    .map(([name, r]) => `${name}: ${r.mean}`);
  assert.deepEqual(bad, []);
});

test("12/14 에 고친 대표 뜻 표본 — 공개 이름(수연·주연·여울·연후)", () => {
  const expect = {
    수연: "맑고 빼어나게 피어나는 연꽃 같은",
    주연: "맑고 온화하게 세상을 품는 연꽃 같은",
    여울: "힘차게 흐르는 맑은 여울 같은",
    연후: "한결같이 두터운 마음을 지닌",
  };
  for (const [name, mean] of Object.entries(expect)) {
    assert.equal(seo.names[name]?.mean, mean, name);
  }
});

test("조합 뜻이 대표 뜻인 이름은 그 조합 뜻도 함께 고쳤다(같은 쪽 첫 조합 카드와 대표 뜻이 같은 문장)", () => {
  // 강림 剛林·연담 蓮湛 — creative-name-meanings 에 뜻이 없어 1순위 조합 뜻이 대표 뜻이다
  assert.equal(seo.comboMeans["剛林"], seo.names["강림"].mean);
  assert.equal(seo.comboMeans["蓮湛"], seo.names["연담"].mean);
  assert.equal(seo.names["연담"].mean, "맑은 물 위에 피어난 연꽃 같은");
});

test("창의 뜻이 대표 뜻이고 전에 1순위 조합 뜻과 같은 문장이던 8명 — 조합 뜻도 같은 문장으로(반박 검토 1214)", () => {
  // 대표 뜻만 고치면 같은 쪽 '추천 1순위' 카드에 옛 맺음('…기상의'·'…영웅의')이 대표 뜻 바로 아래 남는다
  for (const name of ["기호", "대연", "보석", "소진", "연후", "예랑", "준구", "창연"]) {
    const r = seo.names[name];
    const top = r.combos[0].join("");
    assert.equal(seo.comboMeans[top], r.mean, `${name} ${top}`);
  }
  assert.equal(seo.comboMeans["奇豪"], "기개 넘치는 뛰어난 호걸 같은");
});
