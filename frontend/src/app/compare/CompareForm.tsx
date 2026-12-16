/**
 * /compare 입력 폼(클라이언트) — 성씨 하나, 이름 칸 2~5개(처음 3칸), 선택 조건(생년월일·시각·성별·톤).
 *
 * - 검사는 compare-params.ts compareProblem 한 곳(성씨 → 이름 칸 차례 → 개수 → 같은 이름). 반쯤 친 날짜·시각은 그 앞에서 막는다(lib/partial-input).
 * - 한자는 이 폼에서 고르지 않는다 — 주소·저장한 이름으로 온 한자만 칸 아래 글로 보이고 '한자 빼기'로 지운다. 이름을 고치면 그 칸의 한자도 지운다
 *   (다른 이름의 한자가 남지 않게).
 * - '저장한 이름에서 넣기'는 성씨 칸과 같은 성의 저장한 이름(이름 + 한자)을 칩으로 — 누르면 빈 칸에 넣고, 칸이 없으면 하나 더한다.
 * - 칸에 name 속성을 달지 않는다(브라우저 자동 완성이 아이 이름을 다른 사이트에 채우지 않게 — /evaluate 와 같은 선택).
 */
"use client";

import { useId, useMemo, useRef, useState, type FormEvent } from "react";

import { Button } from "@/components/design/Primitives";
import { spField, spHelper, spLabel } from "@/components/design/SpecialtyPrimitives";
import { BIRTH_DATE_RANGE } from "@/lib/birth-date-range";
import { entryHanjaText } from "@/lib/compare-text";
import { favoriteNameParts } from "@/lib/favorite-parts";
import { useFavorites } from "@/lib/favorites";
import { josa } from "@/lib/josa";
import { cleanNameInput } from "@/lib/name-input";
import { PARTIAL_BIRTH_DATE, PARTIAL_BIRTH_TIME, fieldStateOf, isPartialInput } from "@/lib/partial-input";

import {
  COMPARE_MAX,
  COMPARE_MIN,
  COMPARE_START_ROWS,
  compareProblem,
  entryKey,
  normalizeCompareInput,
  type CompareInput,
} from "./compare-params";

interface Row {
  /** 칸 열쇠(React key) — 칸을 지워도 다른 칸의 입력이 옮겨 가지 않게 */
  key: number;
  name: string;
  /** 주소 꼴 한자 — "" = 지정 없음 */
  hanja: string;
}

type ErrorTarget = { field: "surname" } | { field: "row"; row: number } | { field: "date" } | { field: "time" } | null;

const GENDERS: Array<{ value: CompareInput["gender"]; label: string }> = [
  { value: "none", label: "정하지 않음" },
  { value: "male", label: "남자 아기" },
  { value: "female", label: "여자 아기" },
];
const TONES: Array<{ value: CompareInput["tone"]; label: string }> = [
  { value: "neutral", label: "중립" },
  { value: "soft", label: "부드러운" },
  { value: "strong", label: "강한" },
];

/** 저장한 이름 칩 — 같은 성씨 묶음에서 이만큼만 보인다(목록 순서 = 최근에 저장한 것부터) */
const SAVED_CHIP_LIMIT = 12;

/** 첫 칸들의 열쇠는 1부터 — 서버와 브라우저가 같은 id 를 그려야 한다(모듈 전역 순번은 서버 요청마다 늘어 하이드레이션이 어긋났다).
 *  처음 칸은 많아야 COMPARE_MAX 개라, 나중에 더하는 칸은 그다음 수부터(폼마다 rowSeqRef) */
function makeRows(seed: CompareInput | null): Row[] {
  const rows: Row[] = (seed?.entries ?? []).map((e, i) => ({ key: i + 1, name: e.name, hanja: e.hanja }));
  while (rows.length < COMPARE_START_ROWS) rows.push({ key: rows.length + 1, name: "", hanja: "" });
  return rows;
}

export function CompareForm({
  seed,
  loading,
  serverError,
  onClearServerError,
  onSubmit,
}: {
  seed: CompareInput | null;
  loading: boolean;
  serverError: string | null;
  onClearServerError: () => void;
  onSubmit: (input: CompareInput) => void;
}) {
  const uid = useId();
  const surnameId = `${uid}-surname`;
  const dateId = `${uid}-date`;
  const timeId = `${uid}-time`;
  const errorId = `${uid}-error`;
  const namesHelpId = `${uid}-names-help`;
  const timeHelpId = `${uid}-time-help`;
  const genderTitleId = `${uid}-gender`;
  const toneTitleId = `${uid}-tone`;

  const [lastName, setLastName] = useState(seed?.lastName ?? "");
  // 성씨 한자는 주소로 온 값만 싣는다(폼에서 고르지 않는다) — 성씨를 고치면 지운다
  const [lastHanja, setLastHanja] = useState(seed?.lastHanja ?? "");
  const [rows, setRows] = useState<Row[]>(() => makeRows(seed));
  const rowSeqRef = useRef(COMPARE_MAX);
  const [birthDate, setBirthDate] = useState(seed?.birthDate ?? "");
  const [birthTime, setBirthTime] = useState(seed?.birthTime ?? "");
  const [gender, setGender] = useState<CompareInput["gender"]>(seed?.gender ?? "none");
  const [tone, setTone] = useState<CompareInput["tone"]>(seed?.tone ?? "neutral");
  const [error, setError] = useState<{ message: string; target: ErrorTarget } | null>(null);

  const surnameRef = useRef<HTMLInputElement>(null);
  const dateRef = useRef<HTMLInputElement>(null);
  const timeRef = useRef<HTMLInputElement>(null);
  const rowRefs = useRef(new Map<number, HTMLInputElement>());

  const favorites = useFavorites();
  const cleanLast = cleanNameInput(lastName);
  const saved = useMemo(() => {
    if (!cleanLast) return [];
    const seen = new Set<string>();
    const out: Array<{ name: string; hanja: string; label: string }> = [];
    for (const f of favorites) {
      const parts = favoriteNameParts(f);
      if (parts.lastName !== cleanLast) continue;
      const one = normalizeCompareInput({ lastName: parts.lastName, entries: [{ name: parts.name, hanja: f.hanja }] }).entries[0];
      if (!one) continue;
      const key = entryKey(one);
      if (seen.has(key)) continue;
      seen.add(key);
      const hanjaText = entryHanjaText(one.name, one.hanja);
      out.push({ name: one.name, hanja: one.hanja, label: hanjaText ? `${one.name} ${hanjaText}` : one.name });
      if (out.length >= SAVED_CHIP_LIMIT) break;
    }
    return out;
  }, [favorites, cleanLast]);

  const shownError = error?.message ?? serverError;
  const isTarget = (t: Exclude<ErrorTarget, null>) => {
    const cur = error?.target;
    if (!cur || cur.field !== t.field) return false;
    return t.field !== "row" || (cur.field === "row" && cur.row === t.row);
  };
  const invalidBorder = (t: Exclude<ErrorTarget, null>) =>
    isTarget(t) ? { border: "1px solid var(--color-amber-warm-700)" } : null;
  const describedBy = (t: Exclude<ErrorTarget, null>, helpId?: string) =>
    [helpId, isTarget(t) ? errorId : undefined].filter(Boolean).join(" ") || undefined;

  /** 칸을 고치면 그 칸을 가리킨 문장만 지운다(다른 칸의 문장은 그대로). 서버 문장은 어느 칸을 고쳐도 지운다 */
  function settle(t: Exclude<ErrorTarget, null>) {
    if (isTarget(t)) setError(null);
    if (serverError) onClearServerError();
  }

  function updateRow(key: number, patch: Partial<Row>) {
    setRows((rs) => rs.map((r) => (r.key === key ? { ...r, ...patch } : r)));
  }

  function removeRow(key: number) {
    setRows((rs) => (rs.length <= COMPARE_MIN ? rs.map((r) => (r.key === key ? { ...r, name: "", hanja: "" } : r)) : rs.filter((r) => r.key !== key)));
    setError(null);
  }

  function addRow() {
    setRows((rs) => (rs.length >= COMPARE_MAX ? rs : [...rs, { key: ++rowSeqRef.current, name: "", hanja: "" }]));
  }

  const rowKeys = new Set(
    rows.filter((r) => cleanNameInput(r.name)).map((r) => entryKey({ name: cleanNameInput(r.name), hanja: r.hanja }))
  );
  const hasRoom = rows.some((r) => !cleanNameInput(r.name)) || rows.length < COMPARE_MAX;

  function addSaved(s: { name: string; hanja: string }) {
    setRows((rs) => {
      const empty = rs.findIndex((r) => !cleanNameInput(r.name));
      if (empty >= 0) return rs.map((r, i) => (i === empty ? { ...r, name: s.name, hanja: s.hanja } : r));
      if (rs.length >= COMPARE_MAX) return rs;
      return [...rs, { key: ++rowSeqRef.current, name: s.name, hanja: s.hanja }];
    });
    setError(null);
    if (serverError) onClearServerError();
  }

  /** 칸을 떠날 때 — 반쯤 친 날짜·시각이면 그 칸의 문장, 다 쳤거나 비웠으면 그 문장만 지운다. 시각은 생년월일이 있을 때만 본다(없으면 쓰지 않는 값) */
  function checkPartialOnBlur(field: "date" | "time") {
    const el = field === "date" ? dateRef.current : timeRef.current;
    const message = field === "date" ? PARTIAL_BIRTH_DATE : PARTIAL_BIRTH_TIME;
    if (isPartialInput(fieldStateOf(el)) && (field === "date" || birthDate !== "")) {
      if (error === null || error.target?.field === field) setError({ message, target: { field } });
    } else if (error?.message === message) {
      setError(null);
    }
  }

  function handleSubmit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    if (loading) return;
    if (isPartialInput(fieldStateOf(dateRef.current))) {
      setError({ message: PARTIAL_BIRTH_DATE, target: { field: "date" } });
      dateRef.current?.focus();
      return;
    }
    // 생년월일이 없으면 시각은 쓰지 않는다(normalizeCompareInput 이 버린다) — 반쯤 친 시각으로 막지 않는다
    if (birthDate !== "" && isPartialInput(fieldStateOf(timeRef.current))) {
      setError({ message: PARTIAL_BIRTH_TIME, target: { field: "time" } });
      timeRef.current?.focus();
      return;
    }
    // 빈 칸은 빼고 센다 — 이름이 든 칸의 자리를 기억해 두어 문제가 가리키는 칸을 찾는다
    const filled = rows.filter((r) => cleanNameInput(r.name) !== "");
    const input = normalizeCompareInput({
      lastName,
      lastHanja,
      entries: filled.map((r) => ({ name: r.name, hanja: r.hanja })),
      birthDate,
      birthTime,
      gender,
      tone,
    });
    // 문장의 'N번째 이름'은 화면 칸 번호(가운데 칸을 비우면 entries 자리와 다르다)
    const problem = compareProblem(input, (index) => rows.indexOf(filled[index]) + 1);
    if (problem) {
      if (problem.kind === "surname") {
        setError({ message: problem.message, target: { field: "surname" } });
        surnameRef.current?.focus();
      } else if (problem.kind === "name" || problem.kind === "duplicate") {
        const row = filled[problem.index];
        setError({ message: problem.message, target: row ? { field: "row", row: row.key } : null });
        if (row) rowRefs.current.get(row.key)?.focus();
      } else {
        const empty = rows.find((r) => cleanNameInput(r.name) === "");
        setError({ message: problem.message, target: empty ? { field: "row", row: empty.key } : null });
        if (empty) rowRefs.current.get(empty.key)?.focus();
      }
      return;
    }
    setError(null);
    onSubmit(input);
  }

  return (
    <form
      onSubmit={handleSubmit}
      noValidate
      aria-label="후보 이름 비교 입력"
      style={{
        background: "var(--color-surface)",
        borderRadius: "var(--radius-lg)",
        boxShadow: "var(--shadow-sm)",
        border: "1px solid var(--color-border)",
        padding: "22px 22px 20px",
      }}
    >
      <div style={{ maxWidth: 220 }}>
        <label htmlFor={surnameId} style={spLabel}>
          성씨
        </label>
        <input
          ref={surnameRef}
          id={surnameId}
          type="text"
          autoComplete="off"
          inputMode="text"
          maxLength={4}
          placeholder="예: 김"
          value={lastName}
          onChange={(e) => {
            setLastName(e.target.value);
            setLastHanja("");
            settle({ field: "surname" });
          }}
          aria-invalid={isTarget({ field: "surname" }) || undefined}
          aria-describedby={describedBy({ field: "surname" })}
          style={{ ...spField, ...invalidBorder({ field: "surname" }) }}
        />
      </div>

      <fieldset style={{ border: "none", padding: 0, margin: "20px 0 0" }} aria-describedby={namesHelpId}>
        <legend style={{ ...spLabel, padding: 0 }}>견줄 이름 (성 없이, {COMPARE_MIN}~{COMPARE_MAX}개)</legend>
        <ol style={{ listStyle: "none", padding: 0, margin: 0, display: "grid", gap: 10 }}>
          {rows.map((row, i) => {
            const hanjaText = entryHanjaText(cleanNameInput(row.name), row.hanja);
            const target = { field: "row" as const, row: row.key };
            const inputId = `${uid}-row-${row.key}`;
            return (
              <li key={row.key}>
                <div style={{ display: "flex", gap: 8, alignItems: "center" }}>
                  <label htmlFor={inputId} className="sr-only">
                    {i + 1}번째 이름
                  </label>
                  <span aria-hidden style={{ width: 18, fontSize: 13, color: "var(--color-text-3)", textAlign: "right" }}>
                    {i + 1}
                  </span>
                  <input
                    ref={(el) => {
                      if (el) rowRefs.current.set(row.key, el);
                      else rowRefs.current.delete(row.key);
                    }}
                    id={inputId}
                    type="text"
                    autoComplete="off"
                    maxLength={12}
                    placeholder={i === 0 ? "예: 서윤" : i === 1 ? "예: 하늘" : "이름"}
                    value={row.name}
                    onChange={(e) => {
                      updateRow(row.key, { name: e.target.value, hanja: "" });
                      settle(target);
                    }}
                    aria-invalid={isTarget(target) || undefined}
                    aria-describedby={describedBy(target)}
                    style={{ ...spField, flex: 1, ...invalidBorder(target) }}
                  />
                  <button
                    type="button"
                    onClick={() => removeRow(row.key)}
                    aria-label={`${i + 1}번째 이름 ${rows.length > COMPARE_MIN ? "칸 지우기" : "비우기"}`}
                    style={removeButtonStyle}
                  >
                    ✕
                  </button>
                </div>
                {hanjaText && (
                  <p style={{ ...spHelper, marginLeft: 26, display: "flex", gap: 8, alignItems: "baseline", flexWrap: "wrap" }}>
                    <span>
                      {/* 조사는 한자의 소리(= 이름 음절)로 고른다 — 瑞潤 → 서윤 → '으로' */}
                      한자 <span lang="zh-Hant" style={{ fontFamily: "var(--font-serif)", color: "var(--color-text-2)" }}>{hanjaText}</span>
                      {josa(cleanNameInput(row.name), "으로/로")} 견줘요
                    </span>
                    <button type="button" onClick={() => updateRow(row.key, { hanja: "" })} style={linkButtonStyle}>
                      한자 빼기
                    </button>
                  </p>
                )}
              </li>
            );
          })}
        </ol>
        {rows.length < COMPARE_MAX && (
          <button type="button" onClick={addRow} style={{ ...linkButtonStyle, marginTop: 10, fontSize: 14 }}>
            + 이름 칸 더하기
          </button>
        )}
        <p id={namesHelpId} style={spHelper}>
          한글로 넣어 주세요. 빈 칸은 빼고 견줘요. 한자를 정해서 견주려면 이름 평가에서 한자를 고르고 저장한 뒤 아래 ‘저장한 이름에서 넣기’를 쓰세요.
        </p>
      </fieldset>

      {saved.length > 0 && (
        <div style={{ marginTop: 16 }}>
          <p style={{ ...spLabel, marginBottom: 8 }}>저장한 이름에서 넣기 ({cleanLast} 씨)</p>
          <ul style={{ listStyle: "none", padding: 0, margin: 0, display: "flex", flexWrap: "wrap", gap: 8 }}>
            {saved.map((s) => {
              const already = rowKeys.has(entryKey(s));
              return (
                <li key={entryKey(s)}>
                  <button
                    type="button"
                    onClick={() => addSaved(s)}
                    disabled={already || !hasRoom}
                    aria-pressed={already}
                    style={{
                      ...chipStyle,
                      ...(already
                        ? { background: "var(--color-teal-50)", color: "var(--color-teal-800)", borderColor: "var(--color-teal)" }
                        : null),
                      cursor: already || !hasRoom ? "default" : "pointer",
                    }}
                  >
                    {already ? "✓ " : "+ "}
                    {s.label}
                  </button>
                </li>
              );
            })}
          </ul>
        </div>
      )}

      <div
        className="nk-stack-mobile"
        style={{ display: "grid", gridTemplateColumns: "repeat(2, minmax(0, 1fr))", gap: 16, marginTop: 22 }}
      >
        <div>
          <label htmlFor={dateId} style={spLabel}>
            생년월일 (양력) <span style={{ color: "var(--color-text-3)", fontWeight: 400 }}>(선택)</span>
          </label>
          <input
            ref={dateRef}
            id={dateId}
            type="date"
            {...BIRTH_DATE_RANGE}
            value={birthDate}
            onChange={(e) => {
              setBirthDate(e.target.value);
              settle({ field: "date" });
              // 날짜를 비우면 시각은 쓰지 않으니 시각 칸의 문장도 거둔다
              if (e.target.value === "" && error?.target?.field === "time") setError(null);
            }}
            onBlur={() => checkPartialOnBlur("date")}
            aria-invalid={isTarget({ field: "date" }) || undefined}
            aria-describedby={describedBy({ field: "date" })}
            style={{ ...spField, ...invalidBorder({ field: "date" }) }}
          />
          <p style={spHelper}>넣으면 사주와의 조화 점수까지 견줘요. 출산 예정일도 돼요.</p>
        </div>
        <div>
          <label htmlFor={timeId} style={spLabel}>
            태어난 시각 <span style={{ color: "var(--color-text-3)", fontWeight: 400 }}>(선택)</span>
          </label>
          <input
            ref={timeRef}
            id={timeId}
            type="time"
            value={birthTime}
            onChange={(e) => {
              setBirthTime(e.target.value);
              settle({ field: "time" });
            }}
            onBlur={() => checkPartialOnBlur("time")}
            aria-invalid={isTarget({ field: "time" }) || undefined}
            aria-describedby={describedBy({ field: "time" }, timeHelpId)}
            style={{ ...spField, ...invalidBorder({ field: "time" }) }}
          />
          {/* 칸을 막지 않는다(다른 화면과 같다) — 막으면 반쯤 친 시각을 고치거나 지울 수 없었다 */}
          <p id={timeHelpId} style={spHelper}>
            {birthDate ? "모르면 비워 두세요." : "생년월일과 함께 넣을 때만 써요."}
          </p>
        </div>
      </div>

      <div className="nk-stack-mobile" style={{ display: "grid", gridTemplateColumns: "repeat(2, minmax(0, 1fr))", gap: 16, marginTop: 16 }}>
        <div>
          <p id={genderTitleId} style={spLabel}>
            성별
          </p>
          <Segmented options={GENDERS} value={gender} onChange={(v) => setGender(v)} labelledBy={genderTitleId} />
        </div>
        <div>
          <p id={toneTitleId} style={spLabel}>
            톤
          </p>
          <Segmented options={TONES} value={tone} onChange={(v) => setTone(v)} labelledBy={toneTitleId} />
        </div>
      </div>

      {shownError && (
        <p
          id={errorId}
          role="alert"
          style={{
            margin: "18px 0 0",
            fontSize: 13.5,
            lineHeight: 1.6,
            color: "var(--color-amber-warm-700)",
            background: "rgba(181,135,76,0.08)",
            border: "1px solid rgba(181,135,76,0.3)",
            borderRadius: "var(--radius-md)",
            padding: "10px 14px",
          }}
        >
          {shownError}
        </p>
      )}

      <div style={{ marginTop: 20 }}>
        <Button type="submit" variant="primary" disabled={loading} style={{ width: "100%", padding: "14px 28px", fontSize: 15 }}>
          {loading ? "견주는 중…" : "나란히 비교하기"}
        </Button>
      </div>
    </form>
  );
}

function Segmented<V extends string>({
  options,
  value,
  onChange,
  labelledBy,
}: {
  options: Array<{ value: V; label: string }>;
  value: V;
  onChange: (v: V) => void;
  labelledBy: string;
}) {
  return (
    <div
      role="group"
      aria-labelledby={labelledBy}
      style={{
        display: "grid",
        gridTemplateColumns: `repeat(${options.length}, 1fr)`,
        gap: 6,
        background: "var(--color-surface-2)",
        padding: 4,
        borderRadius: "var(--radius-md)",
      }}
    >
      {options.map((opt) => {
        const active = value === opt.value;
        return (
          <button
            type="button"
            key={opt.value}
            aria-pressed={active}
            onClick={() => onChange(opt.value)}
            style={{
              appearance: "none",
              border: "none",
              padding: "9px 6px",
              borderRadius: "var(--radius-sm)",
              fontFamily: "var(--font-sans)",
              fontSize: 14,
              fontWeight: active ? 600 : 500,
              background: active ? "var(--color-teal-50)" : "transparent",
              color: active ? "var(--color-teal-800)" : "var(--color-text-2)",
              cursor: "pointer",
              whiteSpace: "nowrap",
            }}
          >
            {opt.label}
          </button>
        );
      })}
    </div>
  );
}

const removeButtonStyle = {
  appearance: "none",
  border: "1px solid var(--color-border)",
  background: "var(--color-surface)",
  color: "var(--color-text-2)",
  borderRadius: "var(--radius-md)",
  width: 40,
  height: 40,
  flex: "0 0 auto",
  cursor: "pointer",
  fontSize: 13,
} as const;

const linkButtonStyle = {
  appearance: "none",
  border: "none",
  background: "none",
  padding: 0,
  color: "var(--color-teal-800)",
  textDecoration: "underline",
  textUnderlineOffset: 2,
  cursor: "pointer",
  fontSize: 12,
} as const;

const chipStyle = {
  appearance: "none",
  border: "1px solid var(--color-border)",
  background: "var(--color-surface)",
  color: "var(--color-text-2)",
  borderRadius: 999,
  padding: "6px 12px",
  fontSize: 13,
  fontFamily: "var(--font-sans)",
} as const;
