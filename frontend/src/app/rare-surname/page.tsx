"use client";

import { useState } from "react";
import { Loader2 } from "lucide-react";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { rareSurname } from "@/lib/api";
import { josa } from "@/lib/josa";
import {
  cleanNameInput,
  nameInputMessage,
  nameInputProblem,
  SURNAME_MAX_LENGTH,
} from "@/lib/name-input";
import { COMPOUND_SURNAMES } from "@/lib/name-split";
import type { RareSurnameCandidate, RareSurnameResponse } from "@/lib/types";
import {
  evaluateHref,
  normalizeGender,
  normalizeTone,
} from "@/app/evaluate/evaluate-params";
import {
  SmartResultRarePage,
  type RareResultData,
  type RareSummary,
  type RareSurnameAnalysis,
  type RareUICandidate,
} from "@/components/design/SmartResultRare";
import { Header } from "@/components/design/Header";
import { Footer } from "@/components/design/Footer";
import { SlowServerNotice } from "@/components/design/SlowServerNotice";
import { useScrollToResult } from "@/lib/use-scroll-to-result";
import { BIRTH_DATE_RANGE } from "@/lib/birth-date-range";

// ============================================================
// 자주 찾는 복성 (사용자 친화 진입로)
// ============================================================
const COMMON_COMPOUND_SURNAMES = [
  "선우",
  "남궁",
  "황보",
  "사공",
  "제갈",
  "독고",
];

/** 백엔드 /recommendations/rare-surname 은 생년월일이 없으면 400 — 제출 전에 막고 이 문장을 오류 상자에 보인다 */
const BIRTH_DATE_MISSING = "생년월일을 입력해 주세요.";

/**
 * 출생일 칸 아래 안내 — 엔진이 출생일을 실제로 쓴다(2026-11-27 사용자 결정 — rare-surname-birthdate-unused). 옛 엔진은 출생일을 받기만 하고
 * 읽지 않아 '(필수)'로 막으면서도 날짜가 달라도 같은 10개를 냈다. 지금은 후보에 '이 이름 평가하기'와 같은 종합 점수(출생 정보 조화 30% 포함)를
 * 매기고 그 점수에 성씨 맞닿음 점수를 조금 섞어(종합 × 0.9 + 성씨 맞닿음 × 0.1 — RareSurnameEngine.RankKey, 2026-12-02) 줄 세우며(1~3위는 출생 통계 30명 이상 먼저 — 2026-12-08), 카드의 기본 한자도
 * 그 계산이 고른 글자다. 시각은 넣으면 같은 계산에 들어간다
 */
const BIRTH_DATE_HINT = "사주 조화를 계산해 종합 점수와 카드 한자에 반영해요(시각을 넣으면 시각까지).";

/** 2026-11-27 서버 응답에 더해진 칸 — 옛 응답(배포 전 서버)에는 없다. lib/types.ts 의 RareSurnameCandidate 는 그대로 두고 여기서만 읽는다 */
interface RareSurnameCandidateV2 extends RareSurnameCandidate {
  /** 종합 점수(/evaluate 와 같은 값) */
  finalScore?: number;
  aestheticScore?: number;
  /** 출생 정보 조화(사주·오행) */
  birthHarmonyScore?: number;
  /** 종합 점수가 쓴 음절별 배정 한자 */
  hanja?: string | null;
  /** 이름 뜻 한 줄 — hanja 의 뜻(2026-12-16) */
  meaningPhrase?: string | null;
  /** 음절별 한자 옵션 — 첫 칸이 배정 한자 */
  hanjaOptionsBySyllable?: { syllable: string; options: { char: string; gloss: string }[] }[];
}

// #region rare-surname-input — 성씨 칸 검사(순수 함수). tests/fix1127-parent-rare.test.mjs 가 이 구간을 떼어 돌린다 —
// 구간 안에는 JSX·import 를 두지 않는다(lib 함수는 테스트가 따로 import 해 넣는다)

/** 빈 성씨 칸 — 옛 화면 문구 그대로 */
const SURNAME_EMPTY = "성씨를 입력해주세요.";

/** 두 글자인데 복성 목록에 없는 성씨 — 성 + 이름 첫 글자('김민')나 '김씨'를 넣은 경우 */
function compoundSurnameMessage(label: string, value: string): string {
  return `${label} '${value}'${josa(value, "은/는")} 복성 목록(${COMPOUND_SURNAMES.join("·")})에 없어요. 성씨만 적어 주세요.`;
}

/**
 * 성씨 칸의 문제 문장 — 없으면 null. 한글 음절 1~2자(lib/name-input)이고, 두 글자면 복성 목록(lib/name-split COMPOUND_SURNAMES —
 * 백엔드 SurnameData.TwoCharSurnames 와 같은 10개)에 있어야 한다. 한 글자는 목록을 보지 않는다(희귀 성씨 도구라 목록 밖 성도 받는다).
 * 옛 화면은 빈 칸만 보아 '金'·'ㄱ'·'김씨'·'남궁민'을 그대로 보냈고, 서버는 그 값을 희귀 성씨(두 글자 이상이면 화면이 '복성')로
 * 판정해 '金원준'·'김씨원준' 같은 이름과 초성이 빈 발음 분석을 냈다(2026-11-27)
 */
function rareSurnameError(raw: string): string | null {
  const value = cleanNameInput(raw);
  const problem = nameInputProblem(value, SURNAME_MAX_LENGTH);
  if (problem === "empty") return SURNAME_EMPTY;
  if (problem) return nameInputMessage(problem, "성씨", SURNAME_MAX_LENGTH);
  if (value.length === 2 && !COMPOUND_SURNAMES.includes(value)) return compoundSurnameMessage("성씨", value);
  return null;
}
// #endregion rare-surname-input

/** 제출 때 잡은 조건 — 결과의 평가 링크·조건 칩은 이 값으로 만든다(응답을 기다리는 사이 폼을 고쳐도 결과와 어긋나지 않게) */
interface RareSubmitted {
  birthDate: string;
  birthTime: string;
  gender: string;
  tone: string;
}

// ============================================================
// 어댑터: RareSurnameResponse → RareResultData
// ============================================================

// #region rare-hanja-groups — 서버 한자 옵션 → 음절별 묶음(순수 함수). tests/fix1127-gen-specialty.test.mjs 가 이 구간을 떼어 돌린다 —
// 구간 안에는 JSX·import 를 두지 않는다(타입은 결과 화면 RareHanjaGroup 과 같은 꼴을 여기 적는다)

interface ServerSyllableHanja {
  syllable?: string;
  options?: { char?: string; gloss?: string }[];
}
interface HanjaChoice {
  char?: string;
  meaning: string;
  isDefault?: boolean;
}
interface HanjaChoiceGroup {
  syllable: string;
  options: HanjaChoice[];
}

/**
 * 옛 평평한 목록의 한 칸 → 글자·뜻. 형식은 `${글자}(${사전 뜻})` — 뜻 안에도 괄호가 올 수 있어("연꽃 련(연)") 첫 '(' 앞을 글자,
 * 첫 '(' 와 마지막 ')' 사이를 뜻으로 본다. 형식이 다르면 통째로 글자 칸에 두고 뜻은 비운다(뜻 자리를 그리지 않는다).
 * 옛 어댑터는 문자열 하나를 글자·뜻 양쪽에 넣어 카드에 '美(아름다울 미) · 美(아름다울 미)'가 찍혔다(2026-10-28)
 */
function parseHanjaOption(opt: string): { char?: string; meaning: string } {
  const raw = opt.trim();
  const m = /^([^(]+)\((.*)\)$/.exec(raw);
  if (!m) return { char: raw || undefined, meaning: "" };
  return { char: m[1].trim(), meaning: m[2].trim() };
}

/**
 * 음절별 한자 묶음 — 새 응답(hanjaOptionsBySyllable, 2026-11-27)은 음절마다 그대로(첫 칸 = 종합 점수가 쓴 배정 한자 = 기본 선택,
 * 뜻 = 그 음절 독음의 훈음), 옛 응답(평평한 hanjaOptions 뿐 — 배포 전 서버)은 이름표 없는 한 묶음(옛 화면처럼 첫 칸만 기본).
 * 평평한 목록을 3개씩 잘라 음절에 나눠 주지 않는다 — 서버는 음절마다 3개 미만일 수 있어 어긋난다.
 * 한자 칸이 빈 음절도 묶음으로 둔다(카드가 그 음절을 한글로 그린다)
 */
function rareHanjaGroups(bySyllable: ServerSyllableHanja[] | null | undefined, flat: string[] | null | undefined): HanjaChoiceGroup[] {
  if (Array.isArray(bySyllable) && bySyllable.length > 0) {
    return bySyllable.map((g) => ({
      syllable: typeof g?.syllable === "string" ? g.syllable : "",
      options: (Array.isArray(g?.options) ? g.options : [])
        .filter((o) => o && typeof o.char === "string" && o.char.length > 0)
        .map((o, i) => ({ char: o.char, meaning: (o.gloss ?? "").trim(), isDefault: i === 0 })),
    }));
  }
  const options = (Array.isArray(flat) ? flat : []).map((opt, idx) => ({ ...parseHanjaOption(opt), isDefault: idx === 0 }));
  return options.length > 0 ? [{ syllable: "", options }] : [];
}

/** 정수 평균(반올림) — 값이 하나라도 없으면 undefined(옛 응답) */
function averageOf(values: (number | undefined)[]): number | undefined {
  if (values.length === 0 || values.some((v) => typeof v !== "number")) return undefined;
  return Math.round((values as number[]).reduce((s, v) => s + v, 0) / values.length);
}
// #endregion rare-hanja-groups

/** harmonyReason 은 ScoreCandidateCore 의 근거 문장들을 '; '로 이은 한 줄 — 나눠 목록 한 벌로 보인다 */
function splitHarmonyReason(reason: string | undefined): string[] {
  return (reason ?? "")
    .split(";")
    .map((s) => s.trim())
    .filter(Boolean);
}

function buildRareResultData(
  response: RareSurnameResponse,
  inputs: { birthDate: string; birthTime: string; gender: string; tone: string }
): RareResultData {
  const isCompound = response.lastName.length >= 2;

  // 후보 변환 — backend의 RareSurnameCandidate에서 RareUICandidate로. 숫자는 응답 값만 쓴다(2026-10-28 — 옛 어댑터가 순위로 미학 70~92·
  // 희귀도 90/75를 지어내 별 75~90개가 찍혔다). 2026-11-27 서버는 /evaluate 와 같은 종합 점수(finalScore — 미학·출생 정보 조화)를 싣고,
  // 2026-12-02 부터는 종합 점수 × 0.9 + 성씨 맞닿음 점수 × 0.1 순서로 준다(응답 순서 그대로 — 화면에서 다시 줄 세우지 않는다. 종합이 몇 점 낮은 카드가 위에 올 수 있다 — 12/02 덤프 상위 10 에서 최대 4점).
  // 2026-12-08(사용자 결정 11-6) 부터 1~3위에는 출생신고 통계(2008~2019) 30명 이상인 후보를 그 순서로 먼저 놓는다(거르지 않는다 — RareSurnameEngine.TopSlotMinBirths).
  // 그 뒤 같은 덤프 격자에서 그 폭은 최대 7점이다(/search 희귀 성씨 탭 5점. 1위가 종합 최고점이 아닌 호출 45/174, 1위와의 차 최대 5점)
  // 옛 응답에는 성씨 발음 조화(harmonyScore)만 있어 종합 칸이 비고, 화면은 발음 조화를 점수 자리에 그린다
  const uiCandidates: RareUICandidate[] = (response.candidates as RareSurnameCandidateV2[]).map((c) => {
    const name = c.name || c.fullName.slice(response.lastName.length);
    return {
      fullName: c.fullName,
      harmonyScore: c.harmonyScore,
      finalScore: typeof c.finalScore === "number" ? c.finalScore : undefined,
      aestheticScore: typeof c.aestheticScore === "number" ? c.aestheticScore : undefined,
      birthHarmonyScore: typeof c.birthHarmonyScore === "number" ? c.birthHarmonyScore : undefined,
      // 옛 reasons = [harmonyReason] 은 펼침에서 같은 한 줄을 금색 상자와 목록에 두 번 그렸다 — 항목별로 나눠 한 번만
      reasons: splitHarmonyReason(c.harmonyReason),
      // 옛 고정 ["희귀 성씨"]는 김·이 같은 흔한 성씨 카드에도 붙었다 — 응답 isRareSurname(희귀 단계 3 이상)일 때만
      tags: response.isRareSurname ? ["희귀 성씨"] : [],
      // 음절별 묶음(새 응답) — 옛 응답은 평평한 목록 한 묶음
      hanjaGroups: rareHanjaGroups(c.hanjaOptionsBySyllable, c.hanjaOptions),
      meaningPhrase: c.meaningPhrase,
      // 음운 노트 — 이름 안만(성씨 경계는 발음 분석이 말한다, 2026-12-08 결정 10-1). 옛 응답에는 칸이 없다
      phonologyNotes: Array.isArray(c.phonologyNotes) ? c.phonologyNotes : [],
      // 성별 'none'·톤 'neutral'은 기본값이라 링크에서 뺀다. 시각은 날짜가 있을 때만(evaluateHref 규칙)
      evaluateHref: evaluateHref(
        {
          lastName: response.lastName,
          name,
          birthDate: inputs.birthDate,
          birthTime: inputs.birthTime,
          gender: normalizeGender(inputs.gender),
          tone: normalizeTone(inputs.tone),
        },
        { withBirth: true }
      ),
    };
  });

  // 배너의 평균 — 새 응답은 종합 점수 평균(averageFinal), 옛 응답은 발음 조화 평균(결과 화면은 후보가 1개 이상일 때만 그린다)
  const avgFinal = averageOf(uiCandidates.map((c) => c.finalScore));
  const avgHarmony =
    uiCandidates.length > 0
      ? Math.round(
          uiCandidates.reduce((s, c) => s + c.harmonyScore, 0) /
            uiCandidates.length
        )
      : 0;

  // 성씨 분석 — 발음 분석 문장은 backend phoneticAnalysis 그대로(점수와 같은 표에서 만든 문장 — RareSurnameEngine.AnalyzePhonetics).
  // 고려사항·발음 패턴은 엔진이 실제로 하는 일만 적는다
  // (RareSurnameEngine: GenerateNameCandidates 는 두 글자 이름만 만든다 — 외자 없음. ScoreCandidateCore 는 성씨 끝 글자와
  //  이름 첫소리 연결(받침 때문에 이름 첫소리가 바뀌면 낮게 — 탁수 [탁쑤]·설나 [설라], 성씨 받침만 바뀌면 부드럽게 — 탁나 [탕나])·
  //  성씨 끝 글자 → 이름 첫 글자 음령오행·성씨와 이름 첫 글자의 모음 소리(같으면 낮게)·이름 두 글자 음령오행·성+이름 초성 다양성·리듬·
  //  이름 자리에 흔한 소리인지·받침 수로 발음 조화를 매기고(2026-11-27 — 옛 산식의 음절 길이 가산은 뺐다), 그 앞쪽 후보를 ScoringService 종합 점수로 매긴 뒤
  //  종합 × 0.9 + 성씨 맞닿음 점수 × 0.1 로 다시 줄 세운다 — 2026-12-02). 옛 문구는 외자 이름 배치·종성 조절·'이름이 튀지 않게 균형'·의미 선별처럼 엔진에 없는 일을 말했고, 흔한 성씨(김)에도
  //  '단음 희귀형'이라 했다(2026-10-28). 11/27 재검토: 고려사항 첫 줄이 음령오행·모음 소리 항목을 말하지 않았다
  const lastChar = response.lastName.slice(-1);
  const totalSyllables = isCompound ? "네" : "세";
  const surnameAnalysis: RareSurnameAnalysis = {
    hanja: undefined,
    phoneticAnalysis:
      response.phoneticAnalysis || "성씨 발음 분석 정보를 불러올 수 없었어요.",
    considerations: [
      `성씨 끝 글자 '${lastChar}'${josa(lastChar, "과/와")} 이름 첫 글자가 이어지는 소리(받침 때문에 이름 첫소리가 바뀌는지), 두 글자의 음령오행과 모음 소리를 점수에 넣었어요.`,
      `성과 이름 ${totalSyllables} 글자의 첫소리(초성)가 서로 겹치지 않는지, 이어 읽을 때 리듬이 고른지, 이름에 흔히 쓰는 소리인지도 함께 봤어요.`,
      ...(avgFinal != null
        ? [
            "이렇게 고른 후보에 출생일로 계산한 사주 조화와 미학 점수를 합친 종합 점수(‘이 이름 평가하기’와 같은 점수)를 매기고, 그 점수에 성씨와 이어지는 소리(첫소리 연결·음령오행·모음 소리)를 조금 더해 줄 세웠어요.",
            // 2026-12-08 결정 11-6 — 서버 TopSlotMinBirths(30)·TopSlotCount(3). 30명 미만 이름도 빼지 않고 4위부터 그대로 나온다
            "1~3위에는 출생신고 통계(2008~2019년)에 30명 이상 있는 이름을 먼저 놓았어요. 그래서 종합 점수가 더 높은 이름이 그 아래에 있을 수 있어요.",
          ]
        : []),
    ],
    pattern: isCompound ? "복성 · 두 글자 이름" : "단성 · 두 글자 이름",
    patternDetail: isCompound
      ? "두 글자 성 뒤에 두 글자 이름을 붙여 네 글자로 읽혀요(외자 이름은 만들지 않아요)."
      : "한 글자 성 뒤에 두 글자 이름을 붙여 세 글자로 읽혀요.",
    strategies: [
      {
        key: "phonetic",
        label: "발음 균형",
        detail:
          // 첫 문장은 후보를 고르는 단계의 기준이다. 최종 순서(2026-12-02 사용자 결정 1 — RareSurnameEngine.RankKey)는 종합 점수 × 0.9 + 성씨 맞닿음 점수
          // (발음 조화의 성씨 쪽 세 항목 — 첫소리 연결·음령오행·모음 소리) × 0.1 이라, 첫소리가 바뀌는 연결은 종합 약 3점·같은 모음 소리는 약 1점만큼 뒤로 간다 —
          // 종합 점수가 그보다 앞서면 소리가 바뀌는 이름도 위에 온다(2026-11-27 런타임 검증: 옛 순서(종합만)에서 탁 상위 10 중 5개가 경음화·격음화.
          // 12/02 덤프 29성 × 성별 3 × 시각 2 의 상위 10: 첫소리 바뀜·딱딱함 126 → 68개)
          "후보를 고를 때 성씨 받침 때문에 이름 첫소리가 된소리·거센소리 등으로 바뀌지 않고 부드럽게 이어지며, 같은 자음이 잇달아 나오지 않고 성씨와 이름 첫 글자의 모음 소리가 겹치지 않는 이름에 발음 조화 점수를 더 줬어요. 최종 순서에도 이 소리를 조금 더해, 종합 점수가 몇 점 차이면 소리가 바뀌지 않고 이어지는 이름을 앞에 뒀어요. 종합 점수가 그보다 크게 앞서면 소리가 바뀌는 이름도 위에 올 수 있어요 — 카드의 ‘발음 조화’ 근거에서 볼 수 있어요.",
      },
      {
        // 옛 '희귀도 매칭'(성씨에 맞춰 흔하지 않은 이름 선별)은 엔진에 없는 단계였다 — 엔진이 실제로 거르는 것만 적는다
        // (RareSurnameEngine.GenerateNameCandidates: 유행 이름·금칙어·일반 낱말 충돌·부정 동음 제외)
        key: "filter",
        label: "유행 이름 제외",
        detail:
          "유행하는 이름, 금칙어나 일반 낱말과 겹치는 이름, 좋지 않은 말과 소리가 같은 이름, 성과 같은 글자로 시작하는 이름은 후보에서 뺐어요. 성별을 골랐다면 반대 성별로 뚜렷이 기우는 이름도 뺐어요.",
      },
      ...(avgFinal != null
        ? [
            {
              key: "birth",
              label: "출생일 반영",
              detail:
                "출생일(넣었다면 시각까지)로 사주 조화를 계산해 종합 점수와 카드의 기본 한자에 반영했어요. ‘이 이름 평가하기’를 누르면 같은 계산의 자세한 풀이를 볼 수 있어요.",
            },
          ]
        : []),
    ],
    averageHarmony: avgHarmony,
    averageFinal: avgFinal,
  };

  const requestSummary: RareSummary = {
    lastName: response.lastName,
    isCompound,
    date: inputs.birthDate || undefined,
    gender:
      inputs.gender === "none"
        ? undefined
        : inputs.gender === "male"
          ? "남"
          : "여",
    tone:
      inputs.tone === "neutral"
        ? "중립"
        : inputs.tone === "soft"
          ? "부드러움"
          : "강함",
  };

  const rareCategory = {
    type: "rare-surname",
    // 탭·배너 제목 — 김·이처럼 흔한 성씨(isRareSurname 거짓)에 '희귀 성씨'라고 붙이지 않는다(옆 칩이 '희귀도 (흔함)')
    label: response.isRareSurname ? "희귀 성씨" : "성씨 맞춤",
    description:
      avgFinal != null
        ? "성씨와의 발음 조화로 후보를 고르고, 출생일을 반영한 종합 점수에 성씨와 이어지는 소리를 조금 더해 줄 세웠어요. 1~3위에는 출생신고가 30명 이상인 이름을 먼저 놓았어요."
        : "성씨와의 발음 조화를 우선해 골랐어요.",
    engineUsed: "RareSurnameEngine",
    totalInCategory: uiCandidates.length,
    names: uiCandidates,
  };

  return {
    requestSummary,
    isRareSurname: response.isRareSurname,
    rarityLevel: response.rarityLevel,
    surnameAnalysis,
    topPick: uiCandidates[0] ?? null,
    categories: [rareCategory],
    totalCount: response.totalCount ?? uiCandidates.length,
  };
}

// ============================================================
// 메인 페이지
// ============================================================
export default function RareSurnamePage() {
  const [lastName, setLastName] = useState("");
  const [birthDate, setBirthDate] = useState("");
  const [birthTime, setBirthTime] = useState("");
  const [gender, setGender] = useState("none");
  const [tone, setTone] = useState("neutral");
  const [count, setCount] = useState("10");

  const [result, setResult] = useState<RareSurnameResponse | null>(null);
  const [submitted, setSubmitted] = useState<RareSubmitted | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  useScrollToResult(result !== null && result.candidates.length > 0 && submitted !== null);
  /** 오류 상자의 문장이 성씨 칸 문제인지 — 그 칸에 aria-invalid·aria-describedby */
  const [lastNameInvalid, setLastNameInvalid] = useState(false);
  const birthDateMissing = error === BIRTH_DATE_MISSING;

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    // 응답을 기다리는 동안 다시 내지 않는다 — 같은 요청이 두 번 가 분당 리미터를 깎는다(단추의 disabled 와 함께, 2026-12-14)
    if (loading) return;
    // 성씨 — 한글 1~2자, 두 글자는 복성 목록(rareSurnameError). 다듬은 값(NFC·앞뒤 공백 제거)을 보낸다
    const surname = cleanNameInput(lastName);
    const surnameProblem = rareSurnameError(surname);
    if (surnameProblem) {
      setError(surnameProblem);
      setLastNameInvalid(true);
      document.getElementById("lastName")?.focus();
      return;
    }
    setLastNameInvalid(false);
    // 생년월일 — 백엔드 필수(없으면 400 '생년월일은 필수이며 YYYY-MM-DD 형식이어야 합니다'). 날짜를 덜 채운 칸도 value 가 "" 다
    if (!birthDate) {
      setError(BIRTH_DATE_MISSING);
      document.getElementById("birthDate")?.focus();
      return;
    }
    // 제출 때 조건 — 응답을 기다리는 동안(콜드 스타트면 30초 안팎) 폼을 고쳐도 결과의 평가 링크·칩은 이 값으로 만든다.
    // 기다리는 동안은 입력 칸도 잠근다(아래 fieldset disabled)
    const snapshot: RareSubmitted = { birthDate, birthTime, gender, tone };
    setLoading(true);
    setError(null);
    setResult(null);

    try {
      const data = await rareSurname({
        lastName: surname,
        birthDate,
        birthTime: birthTime || undefined,
        gender:
          gender === "none"
            ? undefined
            : gender === "male"
              ? "Male"
              : "Female",
        tone:
          tone === "neutral"
            ? "Neutral"
            : tone === "soft"
              ? "Soft"
              : "Strong",
        count: parseInt(count, 10),
      });
      setSubmitted(snapshot);
      setResult(data);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "요청 중 오류가 발생했어요."
      );
    } finally {
      setLoading(false);
    }
  }

  function handleReset() {
    setResult(null);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  // ============================================================
  // 결과 화면
  // ============================================================
  if (result && result.candidates.length > 0 && submitted) {
    // 살아 있는 폼 값이 아니라 제출 때 잡은 값으로 — 옛 화면은 기다리는 사이 고친 날짜로 평가 링크를 만들었다(2026-11-27)
    const data = buildRareResultData(result, submitted);
    return <SmartResultRarePage data={data} onRegenerate={handleReset} />;
  }

  // ============================================================
  // 입력 폼
  // ============================================================
  return (
    <>
      <Header current="search" />
      <div className="container mx-auto max-w-5xl px-4 py-12">
      {/* Hero */}
      <header className="mb-10 space-y-3 text-center">
        <p className="eyebrow">RARE SURNAME · 희귀 성씨</p>
        <h1 className="text-3xl md:text-4xl font-medium leading-snug tracking-tight text-navy">
          복성과 희귀 성씨를 위한 작명
        </h1>
        <p className="mx-auto max-w-md text-sm leading-relaxed text-muted-foreground">
          성씨와 이어지는 소리로 두 글자 이름을 고르고, 출생일을 반영한 종합 점수에 그 소리를 조금 더해 줄 세워 보여 드릴게요.
          1~3위에는 출생신고가 30명 이상인 이름을 먼저 놓아요
        </p>
      </header>

      {/* Input Form */}
      <Card className="mb-8 border-paper-line bg-paper-card shadow-sm">
        <CardHeader>
          <CardTitle className="text-navy">기본 정보</CardTitle>
          <CardDescription>
            희귀 성씨 또는 복성(複姓)을 입력해주세요
          </CardDescription>
        </CardHeader>
        <CardContent>
          <form onSubmit={handleSubmit} className="space-y-5">
            {/* 응답을 기다리는 동안 입력을 잠근다 — 결과는 제출 때 값(submitted)으로 그리지만, 고친 값이 반영된 것처럼 보이지 않게 */}
            <fieldset disabled={loading} className="m-0 min-w-0 space-y-5 border-0 p-0">
              <div className="space-y-2">
                <Label htmlFor="lastName">성씨</Label>
                {/* 한글 1~2자(복성까지) — 칸도 2자에서 멈춘다. 검사는 제출 때 rareSurnameError */}
                <Input
                  id="lastName"
                  placeholder="예: 선우, 남궁, 봉, 빈, 탁"
                  maxLength={SURNAME_MAX_LENGTH}
                  value={lastName}
                  onChange={(e) => {
                    setLastName(e.target.value);
                    if (lastNameInvalid) {
                      setLastNameInvalid(false);
                      setError(null);
                    }
                  }}
                  required
                  aria-invalid={lastNameInvalid || undefined}
                  aria-describedby={lastNameInvalid ? "rare-surname-error" : undefined}
                />
                <div className="flex flex-wrap items-center gap-1.5 pt-1">
                  <span className="text-[10px] text-muted-foreground">
                    자주 찾는 복성:
                  </span>
                  {COMMON_COMPOUND_SURNAMES.map((s) => (
                    <button
                      key={s}
                      type="button"
                      onClick={() => {
                        setLastName(s);
                        if (lastNameInvalid) {
                          setLastNameInvalid(false);
                          setError(null);
                        }
                      }}
                      className="rounded-full border border-paper-line bg-paper-tint px-2 py-0.5 text-[10px] text-navy/70 transition hover:border-teal hover:text-teal"
                    >
                      {s}
                    </button>
                  ))}
                </div>
              </div>

              <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
                {/* Base UI Select 는 트리거(button)에 id 를 넘겨 라벨과 잇는다(components/ui/select.tsx 는 그대로) */}
                <div className="space-y-2">
                  <Label htmlFor="gender">성별</Label>
                  <Select
                    value={gender}
                    onValueChange={(v) => setGender(v ?? "none")}
                  >
                    <SelectTrigger id="gender" className="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="none">무관</SelectItem>
                      <SelectItem value="male">남</SelectItem>
                      <SelectItem value="female">여</SelectItem>
                    </SelectContent>
                  </Select>
                </div>

                <div className="space-y-2">
                  <Label htmlFor="tone">톤</Label>
                  <Select
                    value={tone}
                    onValueChange={(v) => setTone(v ?? "neutral")}
                  >
                    <SelectTrigger id="tone" className="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="neutral">중립</SelectItem>
                      <SelectItem value="soft">부드러움</SelectItem>
                      <SelectItem value="strong">강함</SelectItem>
                    </SelectContent>
                  </Select>
                </div>

                {/* 출생일 — 백엔드 필수(없으면 400)이고 엔진이 실제로 쓴다(종합 점수·기본 한자 — BIRTH_DATE_HINT). 표시는 옆 '(선택)'과 같은 꼴의
                    '(필수)'(/search·/required-char 와 같은 말). 네이티브 required 를 걸면 브라우저 말풍선이 먼저 떠 아래 오류 상자의 안내가
                    나오지 않아 aria-required 로 알린다 */}
                <div className="space-y-2">
                  <Label htmlFor="birthDate">
                    출생일{" "}
                    <span className="text-[10px] text-muted-foreground">(필수)</span>
                  </Label>
                  <Input
                    id="birthDate"
                    type="date"
                    {...BIRTH_DATE_RANGE}
                    value={birthDate}
                    onChange={(e) => {
                      setBirthDate(e.target.value);
                      if (e.target.value && birthDateMissing) setError(null);
                    }}
                    aria-required="true"
                    aria-invalid={birthDateMissing || undefined}
                    aria-describedby={
                      birthDateMissing ? "rare-birth-hint rare-surname-error" : "rare-birth-hint"
                    }
                  />
                  <p id="rare-birth-hint" className="text-[11px] leading-relaxed text-muted-foreground">
                    {BIRTH_DATE_HINT}
                  </p>
                </div>

                <div className="space-y-2">
                  <Label htmlFor="birthTime">
                    출생 시각{" "}
                    <span className="text-[10px] text-muted-foreground">(선택)</span>
                  </Label>
                  <Input
                    id="birthTime"
                    type="time"
                    value={birthTime}
                    onChange={(e) => setBirthTime(e.target.value)}
                  />
                </div>

                <div className="space-y-2">
                  <Label htmlFor="count">추천 개수</Label>
                  <Select
                    value={count}
                    onValueChange={(v) => setCount(v ?? "10")}
                  >
                    <SelectTrigger id="count" className="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="5">5개</SelectItem>
                      <SelectItem value="10">10개</SelectItem>
                      <SelectItem value="20">20개</SelectItem>
                    </SelectContent>
                  </Select>
                </div>
              </div>
            </fieldset>

            <Button
              type="submit"
              disabled={loading}
              className="w-full"
              size="lg"
            >
              {loading && <Loader2 className="size-4 animate-spin" />}
              {loading ? "추천 생성 중..." : "희귀 성씨 이름 추천받기"}
            </Button>
          </form>
        </CardContent>
      </Card>

      {/* Error */}
      {error && (
        <div
          id="rare-surname-error"
          role="alert"
          className="mb-6 rounded-lg border border-amber-warm/50 bg-amber-50 p-4 text-sm text-amber-warm-700"
        >
          {error}
        </div>
      )}

      {/* Empty result */}
      {result && result.candidates.length === 0 && (
        <div className="rounded-2xl border border-paper-line bg-paper-card p-10 text-center shadow-sm">
          <p className="eyebrow mb-3">RESULT · EMPTY</p>
          <h2 className="mb-3 text-2xl font-medium text-navy">
            추천 결과를 찾지 못했어요
          </h2>
          <p className="mb-6 text-sm text-muted-foreground">
            조건을 바꿔서 다시 시도해주세요
          </p>
          <Button variant="outline" onClick={handleReset}>
            조건 바꿔서 다시 추천받기
          </Button>
        </div>
      )}
      </div>
      <Footer />
      <SlowServerNotice loading={loading} />
    </>
  );
}
