/**
 * /compare 폼·결과 상태(클라이언트) — 성씨·이름 2~5개·조건을 받아 POST /api/v1/recommendations/compare 를 부르고, 결과가 오면 폼 대신 결과를 그린다.
 *
 * 주소(compare-params.ts): 결과가 뜨면 정규 꼴로 고쳐 쓴다(생년월일까지 — 새로 고침해도 같은 결과). 공유 링크는 생년월일을 뺀다.
 * URL 은 Suspense 안의 SearchParamsWatcher 만 읽고(useSearchParams 가 정적 프리렌더에서 가장 가까운 Suspense 까지를 클라이언트 렌더로 돌린다),
 * 우리가 쓴 주소가 감시로 되돌아올 때 다시 비교하지 않게 urlSigRef 로 '지금 주소가 뜻하는 입력'을 기억한다 — /evaluate 와 같은 방식.
 * 늦게 도착한 이전 응답이 새 결과를 덮지 않게 요청 번호(reqIdRef), 떠난 뒤 도착한 응답은 버린다(mountedRef).
 */
"use client";

import { Suspense, useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import { useSearchParams } from "next/navigation";

import { SlowServerNotice } from "@/components/design/SlowServerNotice";
import { compareNames } from "@/lib/api";
import type { NameCompareResponse } from "@/lib/types";
import { useScrollToResult } from "@/lib/use-scroll-to-result";

import { CompareForm } from "./CompareForm";
import { CompareResult } from "./CompareResult";
import {
  canAutoCompare,
  compareHref,
  compareRequest,
  compareSignature,
  inputFromParams,
  type CompareInput,
} from "./compare-params";

interface Shown {
  id: number;
  input: CompareInput;
  data: NameCompareResponse;
}

const EMPTY_SIG = compareSignature(inputFromParams(new URLSearchParams()));
const FAILED = "비교하지 못했어요. 잠시 후 다시 시도해 주세요.";

export function CompareClient({ intro, guide }: { intro: ReactNode; guide: ReactNode }) {
  const [seed, setSeed] = useState<CompareInput | null>(null);
  const [formKey, setFormKey] = useState(0);
  const [shown, setShown] = useState<Shown | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const mountedRef = useRef(false);
  const reqIdRef = useRef(0);
  const urlSigRef = useRef(EMPTY_SIG);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  // 폼이 결과로 바뀐 순간에만 맨 위로(결과 분기의 조건과 같다)
  useScrollToResult(shown !== null);

  const run = useCallback(async (input: CompareInput) => {
    const id = ++reqIdRef.current;
    setLoading(true);
    setError(null);
    try {
      const data = await compareNames(compareRequest(input));
      if (!mountedRef.current || id !== reqIdRef.current) return;
      setShown({ id, input, data });
      urlSigRef.current = compareSignature(input);
      replaceUrl(compareHref(input, { withBirth: true }));
    } catch (err) {
      if (!mountedRef.current || id !== reqIdRef.current) return;
      setShown(null);
      setError(err instanceof Error && err.message ? err.message : FAILED);
    } finally {
      if (mountedRef.current && id === reqIdRef.current) setLoading(false);
    }
  }, []);

  // 주소가 바뀌었을 때(첫 진입·저장한 이름의 '비교하기'·공유 링크·뒤로 가기)
  const handleUrl = useCallback(
    (params: URLSearchParams) => {
      const input = inputFromParams(params);
      const sig = compareSignature(input);
      if (sig === urlSigRef.current) return; // 우리가 쓴 주소이거나 이미 처리한 주소
      urlSigRef.current = sig;
      setSeed(input);
      setFormKey((k) => k + 1);
      if (canAutoCompare(input)) {
        void run(input);
        return;
      }
      // 바로 비교할 수 없는 주소 — 진행 중 요청을 버리고 값을 채운 폼으로(폼이 제출할 때 까닭을 알린다)
      reqIdRef.current++;
      setShown(null);
      setLoading(false);
      setError(null);
    },
    [run]
  );

  // '이름·조건 고치기' — 입력값을 채운 폼으로(주소는 그대로 — 새로 고치면 같은 결과가 다시 뜬다)
  function handleEdit() {
    if (!shown) return;
    reqIdRef.current++;
    setSeed(shown.input);
    setFormKey((k) => k + 1);
    setShown(null);
    setLoading(false);
    setError(null);
    window.scrollTo({ top: 0 });
  }

  return (
    <>
      <Suspense fallback={null}>
        <SearchParamsWatcher onChange={handleUrl} />
      </Suspense>
      {shown ? (
        <CompareResult key={shown.id} input={shown.input} data={shown.data} onEdit={handleEdit} />
      ) : (
        <main className="mx-auto w-full max-w-3xl px-4 py-12">
          {intro}
          <CompareForm
            key={formKey}
            seed={seed}
            loading={loading}
            serverError={error}
            onClearServerError={() => setError(null)}
            onSubmit={(input) => void run(input)}
          />
          {guide}
        </main>
      )}
      <SlowServerNotice loading={loading} />
    </>
  );
}

/**
 * 주소창만 바꾼다(라우터 이동·RSC 요청 없음). state 는 반드시 null — Next 가 패치한 replaceState 가 자기 내부 상태를 넣고
 * useSearchParams 를 갱신한다(EvaluateClient.replaceUrl 과 같은 까닭).
 */
function replaceUrl(href: string) {
  window.history.replaceState(null, "", href);
}

function SearchParamsWatcher({ onChange }: { onChange: (params: URLSearchParams) => void }) {
  const searchParams = useSearchParams();
  const qs = searchParams.toString();
  useEffect(() => {
    onChange(new URLSearchParams(qs));
  }, [qs, onChange]);
  return null;
}
