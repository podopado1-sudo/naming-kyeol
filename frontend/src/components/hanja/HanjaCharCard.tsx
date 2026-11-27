import { AdBoundaryLink as Link } from "@/components/AdBoundaryLink";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import type { HanjaSeoRecord } from "@/lib/hanja-seo";
import {
  hasDetailPage,
  isAvoidedForNames,
  standardCharOf,
} from "@/lib/hanja-seo";
import {
  HanjaAvoidBadge,
  HanjaElementBadge,
  HanjaGradeBadge,
} from "./HanjaBadges";

/**
 * 카드를 흐리게 그리는 글자 — 옛 규칙은 획수 자동 판정(D등급)이었다(2026-10-22 폐지).
 * 지금은 자원오행을 정하지 못한 글자(U 미상)와 이름에 피하는 글자(불용 nf)만 흐린다.
 * 이견 있음(V)은 흐리지 않는다 — 祐·禮처럼 이름에 흔한 글자가 많고, 값이 틀렸다는 뜻이 아니다.
 * 흐리는 것은 큰 한자 글리프(30px — 큰 글씨 3:1)만이다. 옛 카드 전체 opacity-75 는 오행·등급 배지 12px 글자까지 반투명이라
 * 木 3.03·水 3.09·火 3.30·'이견 있음' 3.50:1 로 AA(4.5:1) 아래였다(2026-10-26 팔레트 #2 보완). 상태는 '미상'·'이름에 피함' 배지
 * (불용 소구획은 묶음 제목)가 글로 알린다 — tests/palette-contrast.test.mjs
 */
export function isDimmedCard(record: HanjaSeoRecord): boolean {
  return record.g === "U" || isAvoidedForNames(record);
}

/**
 * 독음 페이지 / 상세 페이지 "같은 음 한자" 그리드에서 쓰는 글자 카드.
 * 상세 페이지가 있는 글자만 링크 처리 (뜻/획수 미비 글자는 정보만 표시).
 * showAvoidBadge=false 는 '이름에 피하는 글자' 소구획처럼 묶음 제목이 이미 그렇게 말하는 곳에서 쓴다.
 */
export function HanjaCharCard({
  char,
  record,
  showAvoidBadge = true,
}: {
  char: string;
  record: HanjaSeoRecord;
  showAvoidBadge?: boolean;
}) {
  const linked = hasDetailPage(record);
  const standard = standardCharOf(record);

  // min-w-0(카드·링크 둘 다): 격자 칸 안에서 카드가 훈 줄(truncate — 줄바꿈 없음)의 글 폭으로 늘어나지 않게 한다. 휴대폰 폭에서 훈이 긴 카드
  // 하나가 1열 격자 폭을 끌어올려 쪽이 옆으로 넘쳤다(2026-11-27 — /hanja/돈 375 폭 문서 폭 496px). 격자 쪽은 grid-cols-1 로 열을 정한다
  const body = (
    <div
      className={cn(
        "flex h-full min-w-0 items-center gap-3 rounded-lg border border-paper-line bg-paper-card p-3 transition",
        linked && "hover:border-teal hover:shadow-sm",
      )}
    >
      <span
        className={cn(
          "font-hanja text-3xl font-medium text-navy",
          isDimmedCard(record) && "opacity-75",
        )}
      >
        {char}
      </span>
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-medium text-navy">
          {record.m ?? record.r.join(", ")}
        </p>
        {standard && (
          <p className="truncate text-xs text-text-2">
            <span className="font-hanja">{standard}</span>의 이체자
          </p>
        )}
        <div className="mt-1 flex flex-wrap gap-1">
          <HanjaGradeBadge grade={record.g} vReasons={record.v_reasons} />
          <HanjaElementBadge element={record.e} rationale={record.note} />
          {record.s != null && (
            <Badge
              variant="outline"
              className="border-paper-line font-tabular text-xs"
            >
              {record.s}획
            </Badge>
          )}
          {showAvoidBadge && isAvoidedForNames(record) && <HanjaAvoidBadge />}
        </div>
      </div>
    </div>
  );

  if (!linked) return body;
  return (
    <Link
      href={`/hanja/${encodeURIComponent(char)}`}
      className="block min-w-0 no-underline"
    >
      {body}
    </Link>
  );
}
