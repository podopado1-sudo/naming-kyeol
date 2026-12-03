"use client";

/**
 * 한자 → 한글 소리 역색인(public/data/hanja-reading/v1/readings.json)을 받아 두는 곳 — 2026-12-03 한자 이름 입력(docs/plan-hanja-input-2026-11.md §28).
 *
 * 받는 주소는 고정 주소 하나(HANJA_READING_FILE)뿐이다 — 요청에 이름·음절이 들어가지 않는다(처리방침 1항 범위 안).
 * 받는 때: /evaluate 입력 폼의 성·이름 칸에 한자가 들어왔을 때, 한자 이름 주소로 /evaluate 에 왔을 때. 홈 Hero 는 받지 않는다.
 * 한 번 받으면 다시 받지 않고, 진행 중인 요청은 합친다. 받지 못하면 null — 다시 부르면 다시 받는다.
 * 이 모듈은 콘솔·분석 이벤트·브라우저 저장소에 아무것도 남기지 않는다.
 */
import { useSyncExternalStore } from "react";

import { HANJA_READING_FILE, parseReadingTable, type ReadingTable } from "./hanja-name";

export interface ReadingStoreSnapshot {
  /** 역색인 — 아직 못 받았으면 null */
  table: ReadingTable | null;
  /** 받는 중 */
  loading: boolean;
  /** 마지막 시도가 실패했다 — [다시 불러오기] */
  failed: boolean;
}

const EMPTY: ReadingStoreSnapshot = { table: null, loading: false, failed: false };

let snapshot: ReadingStoreSnapshot = EMPTY;
const listeners = new Set<() => void>();

function publish(next: Partial<ReadingStoreSnapshot>) {
  snapshot = { ...snapshot, ...next };
  for (const listener of listeners) listener();
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

/** 지금 받아 둔 것 — 화면 밖(주소 도착 처리)에서 읽는다. 화면은 useReadingStore 로 읽는다 */
export function getReadingSnapshot(): ReadingStoreSnapshot {
  return snapshot;
}

/** 받아 둔 역색인(바뀌면 다시 그린다). 서버 렌더와 첫 하이드레이션에서는 비어 있다 */
export function useReadingStore(): ReadingStoreSnapshot {
  return useSyncExternalStore(subscribe, getReadingSnapshot, () => EMPTY);
}

let request: Promise<ReadingTable | null> | null = null;

/** 역색인을 받는다(한 번). 실패하면 null — 다시 부르면 다시 받는다 */
export function requestReadingTable(): Promise<ReadingTable | null> {
  if (snapshot.table) return Promise.resolve(snapshot.table);
  if (request) return request;
  publish({ loading: true, failed: false });
  request = fetch(HANJA_READING_FILE)
    .then((res) => (res.ok ? res.json() : Promise.reject(new Error("readings"))))
    .then((raw: unknown) => {
      const table = parseReadingTable(raw);
      if (!table) throw new Error("readings");
      request = null;
      publish({ table, loading: false, failed: false });
      return table;
    })
    .catch(() => {
      request = null;
      publish({ loading: false, failed: true });
      return null;
    });
  return request;
}
