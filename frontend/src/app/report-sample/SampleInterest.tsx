"use client";

// 견본 화면의 세는 부분(2027-01-17 까지 — lib/report-sample.ts): 열림(view in/out)·끝 도달·위/아래 단추.
// 단추는 탭마다 하나만 고른다 — 고르면 두 상자 모두 같은 문장이 된다. 입력 칸 없음, 연락처를 받지 않는다.
// 끝 시각 판단은 처음 그림(서버) 뒤 브라우저에서만 한다(useSyncExternalStore — 하이드레이션이 어긋나지 않게).

import { useEffect, useLayoutEffect, useRef, useSyncExternalStore } from "react";

import { useSeenOnce } from "@/components/ReportSampleEntry";
import { trackInterest } from "@/lib/api";
import {
  CHOICE_ALREADY,
  CHOICE_ENDED,
  CHOICE_ENOUGH,
  CHOICE_EXPLAIN,
  CHOICE_QUESTION,
  CHOICE_QUESTION_TOP_TAIL,
  CHOICE_THANKS,
  CHOICE_WANT,
  choiceKey,
  readChoice,
  sampleOpen,
  takeChoice,
  viewKey,
  type ChoicePlace,
  type SampleChoice,
} from "@/lib/report-sample";

const CHOICE_EVENT = "nameform:interest-choice";
type Phase = "idle" | "chosen" | "before" | "ended";

/** 이 화면에서 방금 고른 상자 — 감사 문장을 읽어 줄 곳(다른 상자는 같은 문장을 조용히 보인다).
 *  상자가 사라지면(다른 화면으로 옮김) 지운다 — 돌아오면 새로 고친 탭처럼 '이미 골라 주셨어요'(sessionStorage 의 고른 값) */
let pickedPlace: ChoicePlace | null = null;

function subscribe(cb: () => void) {
  window.addEventListener(CHOICE_EVENT, cb);
  return () => window.removeEventListener(CHOICE_EVENT, cb);
}
function snapshot(): Phase {
  if (!sampleOpen()) return "ended";
  if (pickedPlace) return "chosen";
  return readChoice() ? "before" : "idle";
}
const serverSnapshot = (): Phase => "idle";

/** 견본 화면이 열린 것 — 이 사이트의 화면에서 열었는지(referrer origin)만 가른다 */
export function SampleViewTracker() {
  useEffect(() => {
    trackInterest(viewKey(document.referrer, window.location.origin));
  }, []);
  return null;
}

/** 마지막 묶음과 아래 단추 상자 사이 — 글자 없는 표지. 판정 상자를 위로 넓혀, 화면 아래 끝이 이 표지를 지나면 센다
 *  (스크롤 막대를 끌어 한 번에 맨 아래로 가도 — 표지가 화면을 건너뛰어도 빠지지 않게. 아래 단추를 누른 탭은 늘 여기를 지났다) */
export function SampleEndMarker() {
  const ref = useSeenOnce<HTMLDivElement>("sample-end", 0, "1000000px 0px 0px 0px");
  return <div ref={ref} aria-hidden style={{ height: 1 }} />;
}

export function SampleChoiceBox({ place }: { place: ChoicePlace }) {
  const phase = useSyncExternalStore(subscribe, snapshot, serverSnapshot);
  const boxRef = useRef<HTMLElement | null>(null);
  const checkPlace = useRef(false);
  useEffect(
    () => () => {
      pickedPlace = null;
    },
    [],
  );
  // 고르면 상자가 질문·단추에서 감사 한 줄로 줄어든다 — 휴대폰에서 단추만 보이게 내려 둔 채 누르면 남은 문장이 화면 위로 숨는다.
  // 그려진 직후(칠하기 전) 이 상자가 머리말 아래 화면 안에 다 있지 않으면 가운데로 옮긴다
  useLayoutEffect(() => {
    if (!checkPlace.current) return;
    checkPlace.current = false;
    const el = boxRef.current;
    if (!el) return;
    const r = el.getBoundingClientRect();
    const headerBottom = Math.max(0, document.querySelector("header")?.getBoundingClientRect().bottom ?? 0);
    if (r.top < headerBottom || r.bottom > window.innerHeight) el.scrollIntoView({ block: "center" });
  }, [phase]);

  const pick = (choice: SampleChoice) => {
    if (sampleOpen() && takeChoice(choice)) {
      pickedPlace = place;
      trackInterest(choiceKey(choice, place));
    }
    checkPlace.current = true;
    window.dispatchEvent(new Event(CHOICE_EVENT));
    // 누른 단추는 사라진다 — 초점을 이 상자로 옮겨 키보드 자리를 잃지 않게(감사 문장은 알림 영역이 읽는다)
    boxRef.current?.focus({ preventScroll: true });
  };

  const announced = phase === "chosen" && pickedPlace === place ? CHOICE_THANKS : "";
  const quiet = phase === "chosen" && pickedPlace !== place ? CHOICE_THANKS : phase === "before" ? CHOICE_ALREADY : "";

  return (
    <section
      ref={boxRef}
      tabIndex={-1}
      data-hide-print
      className="rs-choice"
      aria-label={place === "top" ? "견본을 보고 고르기(위)" : "견본을 보고 고르기(끝)"}
    >
      {phase === "ended" ? (
        <p className="rs-choice-done">{CHOICE_ENDED}</p>
      ) : phase === "idle" ? (
        <>
          <p className="rs-choice-q">
            {CHOICE_QUESTION}
            {place === "top" ? <span className="rs-choice-q-tail"> {CHOICE_QUESTION_TOP_TAIL}</span> : null}
          </p>
          <p className="rs-choice-x">{CHOICE_EXPLAIN}</p>
          <div className="rs-choice-btns">
            <button type="button" onClick={() => pick("want")}>
              {CHOICE_WANT}
            </button>
            <button type="button" onClick={() => pick("enough")}>
              {CHOICE_ENOUGH}
            </button>
          </div>
        </>
      ) : quiet ? (
        <p className="rs-choice-done">{quiet}</p>
      ) : null}
      {/* 알림 영역은 처음부터 있어야 바뀐 글을 읽어 준다 — 비어 있을 때는 여백만 없앤다(CSS :empty) */}
      <p role="status" className="rs-choice-status">
        {announced}
      </p>
    </section>
  );
}
