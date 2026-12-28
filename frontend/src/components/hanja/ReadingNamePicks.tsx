import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";
import { HanjaGradeBadge } from "@/components/hanja/HanjaBadges";
import { ELEMENT_KO, getHanja } from "@/lib/hanja-seo";
import { getReadingPicks, glossForReading } from "@/lib/name-seo";

/**
 * 독음 쪽 맨 위의 '이름에 권하는 한자' — 글자마다 그 글자로 지은 이름을 붙인다(宇 → 지우 智宇).
 * 이름의 결 이름 뜻 사전(/name)의 한자 조합에서 뽑은 것이라 이름을 누르면 그 조합 카드가 있는 쪽이 열린다.
 * 이 사이트의 추천이지 출생신고 한자 통계가 아니다 — '이름에 많이 쓰는'이라고 쓰지 않는다.
 * 서버 컴포넌트에서만 쓴다(큰 JSON 을 읽는 lib/name-seo·lib/hanja-seo).
 */
export function ReadingNamePicks({ reading }: { reading: string }) {
  const picks = getReadingPicks(reading, 4);
  if (picks.length === 0) return null;
  return (
    <section className="mb-12">
      <h2 className="mb-2 text-base font-semibold text-navy">
        이름에 권하는 &lsquo;{reading}&rsquo; 한자
      </h2>
      <p className="mb-4 max-w-2xl text-sm leading-relaxed text-text-2">
        이름 뜻 사전의 한자 조합에서 &lsquo;{reading}&rsquo; 자리에 자주 고른 글자와 그 글자로 지은 이름입니다.
        이 사이트의 추천이며, 출생신고에 실제로 쓰인 한자 통계는 아닙니다.
      </p>
      <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2">
        {picks.map(({ char, names }) => {
          const record = getHanja(char)!;
          return (
            <li key={char} className="min-w-0 rounded-lg border border-paper-line bg-paper-card p-4">
              <Link
                href={`/hanja/${encodeURIComponent(char)}`}
                className="flex items-center gap-3 no-underline"
              >
                <span className="font-hanja text-4xl font-medium text-navy">{char}</span>
                <span className="min-w-0">
                  <span className="block text-sm font-medium text-navy">{glossForReading(record.m, reading)}</span>
                  <span className="flex flex-wrap items-center gap-x-1.5 gap-y-1 text-xs text-text-2">
                    <span>
                      <span className="font-tabular">{record.s}획</span>
                      {record.e && <> · {ELEMENT_KO[record.e]}</>}
                    </span>
                    {/* 아래 목록과 같은 등급 — 자료가 갈리는 글자(禮·娥·亞)의 오행을 표시 없이 단정하지 않는다 */}
                    {record.e && <HanjaGradeBadge grade={record.g} vReasons={record.v_reasons} />}
                  </span>
                </span>
              </Link>
              <ul className="mt-3 flex flex-wrap gap-2">
                {names.map(({ name, combo }) => (
                  <li key={name}>
                    <Link
                      href={`/name/${encodeURIComponent(name)}`}
                      className="block rounded-full border border-paper-line px-3 py-1.5 text-sm text-navy no-underline transition hover:border-teal"
                    >
                      {name} <span className="font-hanja text-text-2">{combo}</span>
                    </Link>
                  </li>
                ))}
              </ul>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
