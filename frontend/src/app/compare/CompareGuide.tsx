/**
 * /compare 설명 글(서버 컴포넌트) — 폼 아래에 서버 렌더 HTML 로 싣는다. 결과가 뜨면 CompareClient 가 빼고 그린다.
 * 문구 규칙: 이긴 이름을 고르지 않는다 · 길흉 단정·사람 검수 주장 없음 · 기준은 '이 사이트'의 것 · AI 도구로 쓴 문장은 /about·/method 가 공개한다.
 */
import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";

const h2 = "mb-3 font-serif text-xl font-bold text-navy";
const p = "text-[15px] leading-relaxed text-text-2";
const li = "text-[15px] leading-relaxed text-text-2";

export function CompareGuide() {
  return (
    <section aria-labelledby="compare-guide" className="mx-auto mt-16 max-w-2xl space-y-10">
      <h2 id="compare-guide" className="sr-only">
        후보 이름 비교 안내
      </h2>
      <div>
        <h3 className={h2}>무엇을 나란히 보나요</h3>
        <ul className="list-disc space-y-1.5 pl-5">
          <li className={li}>
            <strong>이름 뜻과 한자</strong> — 이름마다 계산에 쓴 한자와 그 뜻, 한자 뜻을 이은 한 줄. 한자를 고르지 않은 이름은 이름 평가와
            같은 규칙으로 자동으로 고른 한자예요.
          </li>
          <li className={li}>
            <strong>점수</strong> — 이름 평가와 같은 종합·미학·조화 점수. 조화 점수는 생년월일을 넣었을 때만 매겨요.
          </li>
          <li className={li}>
            <strong>같은 이름을 쓰는 아기 수</strong> — 대법원 출생신고 이름 통계(2008~2019년 합산)의 그 이름 아기 수와 남녀 나눔.
          </li>
          <li className={li}>
            <strong>부르고 적기</strong> — ‘서윤아’·‘서윤이’처럼 부를 때의 꼴과 소리, 말로 불러 줄 때 받아 적기 헷갈릴 수 있는 글자(ㅐ와 ㅔ 등).
          </li>
          <li className={li}>
            <strong>사주 오행</strong> — 생년월일을 넣으면 이름 글자의 자원오행이 이 사이트가 계산한 용신·부족한 오행과 어떻게 맞는지.
          </li>
          <li className={li}>
            <strong>참고할 점</strong> — 이름 평가가 적는 소리·뜻의 참고 사항.
          </li>
        </ul>
      </div>

      <div>
        <h3 className={h2}>이 화면이 하지 않는 일</h3>
        <p className={p}>
          가장 좋은 이름을 골라 드리지 않습니다. 점수는 이 사이트가 정한 규칙으로 매긴 값이라 몇 점 차이로 이름의 좋고 나쁨이 갈리지는
          않아요. 아기 수는 2019년까지의 통계라 그 뒤에 많이 쓰이게 된 이름은 실제보다 적게 보일 수 있습니다. 점수를 매기는 방식은{" "}
          <Link href="/method" className="text-teal underline underline-offset-2">
            작명 원리
          </Link>
          에, 이름 뜻과 글자 풀이 문장을 AI 도구로 쓴 사실은{" "}
          <Link href="/about#ai" className="text-teal underline underline-offset-2">
            소개
          </Link>
          에 적어 두었어요.
        </p>
      </div>

      <div>
        <h3 className={h2}>한자를 정해서 견주려면</h3>
        <p className={p}>
          이름 평가에서 음절마다 한자를 고른 뒤 ‘저장’을 누르면, 이 화면의 ‘저장한 이름에서 넣기’에 그 한자와 함께 나타납니다. 같은 이름도
          한자가 다르면 다른 후보로 넣을 수 있어요. 저장한 이름 목록에서도 같은 성씨 이름을 한 번에 비교 화면으로 보낼 수 있습니다.
        </p>
      </div>
    </section>
  );
}
