# CLAUDE.md

이 파일은 Claude Code (claude.ai/code)가 이 저장소의 코드를 다룰 때 참고하는 안내서입니다.

> 🔄 **세션 인수인계**: 최근 세션의 변경 로그와 다음 작업 후보는 [`SESSION_HANDOFF.md`](./SESSION_HANDOFF.md) 참조.
> 새 세션 시작 시 이 파일과 함께 읽어보세요.

## 프로젝트 개요

**NameForm** (이름의 결 / namingkyeol.com) — 미학 기반 + 출생 정보 조화로 한국어 이름을 추천하는 웹 서비스. "사주로 이름을 만들지 않는다"는 철학 아래, 먼저 미학적으로 좋은 이름을 고르고 조화 점수로 추천률을 조정한다.

> 🚀 **운영 중**: https://namingkyeol.com (2026-05-20 출범) — Vercel(프론트) + Render Free(백엔드 API) + Supabase PostgreSQL(서울). 상세 인프라는 `SESSION_HANDOFF.md` 참조.

> 📝 **AI 사용 공개 (2026-11-03 애드센스 재검토 전 점검)**: 이름 뜻·서사·조합 뜻·글자 풀이·가이드·리포트 본문은 AI 도구로 쓴 문장이고, 사이트는 이를
> `/about#ai`(만드는 방식)·`/method` §05('점수는 규칙으로, 문장은 AI 도구로')·리포트 머리 줄로 공개한다. 옛 /method 'AI는 이야기, 우리는 리포트'
> (AI 를 안 쓴다)는 사실과 반대여서 지웠다. **사람·전문가가 검토·감수한다는 문장, '운영자는 글마다 읽지 않는다' 같은 문장은 쓰지 않는다**(실제로
> 하지 않는 일 — 같은 사용자의 꽃전보·시험달력과 같은 결정). 개인정보처리방침은 실제 처리(이름 추천 기록 DB·서버 로그 평문 이름·처리 위탁/국외·문의 메일)와
> 맞춰 두었으니 저장·로그·호스팅을 바꾸면 방침도 함께 고치고 시행일을 올릴 것

### 백엔드
- **언어:** C# (.NET 10.0)
- **프레임워크:** ASP.NET Core Web API
- **아키텍처:** Clean Architecture (Api → Application → Domain ← Infrastructure)
- **데이터베이스:** EF Core 10.0
  - 개발: SQLite (`nameform.db`)
  - 프로덕션: PostgreSQL (Connection string에 따라 자동 분기)
- **한자 사전:** JSON/CSV 9,595자 수록, 이 중 9,105자를 로드 (유니코드 미등재 코드포인트 405자는 `HanjaData.IsHanCodePoint`가 제외,
  호환 한자 85자는 `MergeCompatibilityIdeographs`가 통합 한자에 병합 — 2026-10-22). 수록 범위는 이 사전 파일이 정한다:
  Unihan·core_v1 로더는 사전에 있는 글자만 보강하고 새 글자를 넣지 않는다(백엔드 집합 = /hanja 집합)
- **로깅:** Serilog (Console + 파일 `logs/nameform-{date}.log`, 최근 30개 파일 보존 — 일 롤링)
- **인증:** API Key 미들웨어 (`UseApiKeyAuthentication`)
- **CORS:** `localhost:3000` 허용 (appsettings에서 환경별 오리진 관리)
- **테스트:** xUnit (5,368 테스트, 2026-12-30 솔 이름 뜻 뒤 — 2026-12-28 활용한 꼴의 상호 키워드 뒤 5,366, 같은 날 상호·의미 길이(co1228) 뒤 5,270, 2026-12-18 사용 통계 요청 꼴(빈 키도 한국어 400) 뒤 5,077, 같은 날 interest 종류 뒤 5,076, 2026-12-16 후보 이름 비교(compare1216) 뒤 5,056, 같은 날 이름 뜻 한 줄(mean1216) 뒤 5,029, 2026-12-15 점검 묶음(review1215) 뒤 5,015, 2026-12-14 저녁 버그·이름 묶음(review1214) 뒤 4,988, 같은 날 sb1214 둘째 결정 뒤 4,934, 같은 날 성 경계 목록(sb1214) 뒤 4,905, 같은 날 성명 두 개·3글자 폴백 넷째 판 nq1214 뒤 4,820, 2026-12-11 nq1211 뒤 4,813, 같은 날 nq1209 뒤 4,771, 2026-12-08 nq1208 뒤 4,367. 엔진별 단위 테스트 + 품질 회귀 테스트 포함)

### 프론트엔드
- **프레임워크:** Next.js 16.5 (App Router — 16.5.1 고정, 2026-12-15 보안 업그레이드) + React 19.2 + TypeScript 5
- **스타일:** Tailwind CSS 4 + shadcn 4 + Base UI (Headless)
- **상태/UX:** sonner (토스트) / next-themes / lucide-react (아이콘)
- **위치:** `frontend/` 디렉토리
- ⚠️ **metadata.openGraph는 얕은 병합** — 하위 페이지·레이아웃이 `openGraph`를 쓰면 루트 값(이미지·siteName·locale)이 통째로 사라진다.
  `lib/og.ts`의 `...BASE_OPEN_GRAPH`를 펼친 뒤 title·description·url을 덮고, 세그먼트에 `opengraph-image.tsx`가 있는 곳(`/name/[이름]`)은
  이미지 키 없는 `...OG_SITE`만 펼친다. 아예 안 쓰면 og:url·og:title이 홈 값으로 상속된다(`"use client"` 페이지는 옆 `layout.tsx`에 metadata)
- **조사는 `lib/josa.ts`(`withJosa`·`josa`·`hasBatchim`)로 고른다** — 이름·독음 같은 변수 뒤 조사를 템플릿에 '은(는)'·'(으)로'·'이(가)'로
  박지 말 것(검색 설명문에 "지우은(는)"이 노출됐던 AS-5). 괄호형은 헬퍼가 비한글로 끝나는 말에만 폴백으로 쓴다
- ⚠️ **애드센스 로더·사이트 확인 메타는 편집·허브 화면에만 싣는다 (2026-11-27 — 개인정보)**: 홈·/guide(리포트 포함)·/method·/about·/name·/hanja **인덱스**
  (`lib/ad-scope.ts` `isAdPage` 가 단일 목록, 그리는 곳은 `components/AdsenseLoader.tsx` 를 쓰는 여섯 파일). 루트 레이아웃 `<head>` 에 있던 시절에는 도구 화면을
  새로 열면 광고 요청(`googleads.g.doubleclick.net/pagead/ads` 의 url)에 `/evaluate?lastName=…&name=…&birthDate=…` 가 통째로 실려 Google 로 갔다(11/26 운영 확인).
  범위는 11/23 애드센스 2차 거절 진단 권고 1(사용자 결정 — 원래 4파 12/14 주, 같은 틀 자동 쪽·도구·404 제외)을 당겨 적용한 것이다.
  한 번 돈 광고 스크립트는 클라이언트 이동 뒤에도 문서에 남으므로 **광고 화면 ↔ 광고 밖 화면 경계를 넘는 이동은 양쪽 모두 새 문서**다(루트의
  `components/AdsenseNavigationGuard.tsx` — 캡처 단계 클릭 가로채기·Next 보다 먼저 받는 popstate·경로 감시 받침, Hero 의 /search 이동은 `needsFreshDocument`).
  광고 ID 가 없는 빌드(로컬)에서는 아무 일도 하지 않는다. 판정은 우리 로더 `<script>` 태그로만 한다(`window.adsbygoogle` 은 광고 차단 확장이 만들어 두기도 해
  끝없는 새로 읽기가 된다). `next.config.ts` Referrer-Policy 는 **strict-origin**(옛 strict-origin-when-cross-origin 은 같은 사이트 이동에 쿼리까지 넘겨 다음 화면의
  document.referrer — 광고 요청의 ref — 에 입력값이 실렸다). 방침 5항이 이 셋을 그대로 적는다. `tests/adsense-placement.test.mjs` 가 싣는 곳·가드·헤더를 고정한다.
  새 편집 화면에 광고를 실으려면 `AD_EXACT_PATHS` 와 그 화면 파일을 함께 고치고, 그 화면 주소에 입력값이 들어가지 않는지 확인할 것
- **3글자·순우리말 단독 화면의 응답 꼴 (2026-11-27)**: 서버는 3글자에 후보 배열(`ThreeSyllableCandidate[]`), 순우리말에 `{lastName, candidates, totalCount}` 를 준다 —
  옛 화면은 둘 다 `{names,totalCount}` 로 읽어 결과를 한 번도 그리지 못했다(처음부터). `lib/specialty-candidates.ts` 가 /search 탭과 같은 규칙으로 옮기고, /search 탭 칩도
  `normalizeSpecialtyTags` 로 같은 꼴(영문 코드 칩 → 한글, 점수 이름표 '발음', 순우리말 성별 칩 없음). '상세 보기'·저장은 `SmartNameCandidate.evaluateHanja`(주소 꼴)를
  /evaluate 에 싣는다 — 순우리말 음절 '-', 엔진 한자 조각 '主(주)' 는 그 한자, 서버가 '-'를 접는 음절(색인에 없음·autoEmpty — 바·봄·몰)은 '*'
  (서버 `hanjaSummary.nameHanja` 와 같은 꼴이어야 즐겨찾기 키가 하나다 — 색인 `public/data/hanja-pick/v1/index.json` 을 import). 3글자 큐레이션은 2026-12-01 부터
  서버 `BuildCuratedComponents` 가 데이터의 한자 열로 조각을 만들어(해나은 → 海(해)·娜(나)·恩(은), 하늘빈 → 하늘 + 彬(빈) → '--彬') 한자·혼합 60개 중 54개가 한자를 싣는다.
  한자 열 없이 남긴 옛 혼합 6개(별이슬·솔이슬 …)만 앞 두 음절 + 끝 음절로 기계적으로 잘라(솔이슬 → 솔이 + 슬) 어느 음절이 한글인지 몰라 싣지 않는다
  필수 글자(2026-12-11): 항렬자로 고른 한자는 그 자리에 싣고(民 첫 글자 '民', 끝 글자 '*民'), 늘·별은 '-'(별하 '-', 하별 '*-'). 그 밖의 글자 모드는 자동 배정이 카드와 같아 싣지 않는다
  (`requiredCharEvaluateHanja` — /required-char·/search 필수 글자 탭의 '상세 보기'·저장. 전에 한자 없이 저장한 같은 이름은 새 카드에서 '저장 안 됨'으로 보인다)
- **2026-11-27 버그 목록 프런트 81건 수정에서 정한 약속** (목록·묶음은 저장소 밖 tmp/handoff-2026-11-26/research/버그목록-1127.md, 묶음별 테스트 `tests/fix1127-<묶음>.test.mjs`):
  - **입력 검사는 `lib/name-input.ts`** — `cleanNameInput`(NFC + 앞뒤 공백)·`nameInputProblem`(빈 칸·낱자모·가운데 공백·한글 아님·길이)·`nameInputMessage`(조사 맞춤)·
    `SURNAME_MAX_LENGTH`(2, 복성). 성·이름 칸을 새로 만들면 이것으로 다듬고 막는다(실제 성씨 사전은 보지 않는다 — 희귀 성씨 도구가 있다). 서버도 같은 규칙·같은 문장(`Application/Engines/Utils/NameInput.cs` — 서버 묶음 BE-3).
    주소로 들어오는 /evaluate 자동 평가(`app/evaluate/evaluate-params.ts` canAutoEvaluate)도 같은 검사(못 지나가면 값을 채운 입력 폼 — 2026-11-27)
    단 **한자로 넣은 이름(2026-12-03 K1)** 은 /evaluate 입력 폼·/evaluate 주소 도착·홈 Hero 평가 탭만 받는다 — 한자를 자리 표시('각')로 바꾼 값으로
    같은 검사(`lib/hanja-name-script.ts` hanjaNameProblem — 공백·낱자모·한글 아님·길이가 한글로 친 이름과 같은 까닭)를 하고, 한글 소리로 바꾼 값
    (`lib/hanja-name.ts` convertNameEntry)이 이 검사를 다시 지나야 평가한다. `canAutoEvaluate` 는 그대로다(한자 이름 주소는 EvaluateClient.handleUrl 의
    변환 가지가 받는다). 한글·한자 밖 글자의 문장은 이 두 화면만 '성씨는/이름은 한글이나 한자로만 입력해주세요.'(NAME_SCRIPT_ONLY) — 다른 9개 도구는 공용 '한글로만' 그대로
  - **인쇄**: 숨길 조작 요소는 `data-hide-print`(globals.css 인쇄 규칙). 전역 규칙은 **사이트 머리말·꼬리말만** 숨긴다 — 결과 화면 안의 `<header>`·`<footer>`(미니 머리·
    /company 카드 머리·도구 제목)는 인쇄되니 그 안 단추·링크에 data-hide-print 를 단다. `print-color-adjust: exact` 가 전역이라(막대·타일이 '배경 그래픽' 꺼짐에서도 찍힌다)
    인쇄에 필요 없는 짙은 단추·링크도 data-hide-print. 큰 section 은 쪽 경계에서 나뉘게 두고 점수 행·타일·짧은 카드만 break-inside: avoid(옛 section 전체 avoid 가 K5 의 5쪽 원인).
    결과가 있으면 입력 폼을 빼는 `[data-print-result]`·`[data-hide-print-with-result]`(/ohaeng·/company). 알림(sonner)도 숨긴다.
    인쇄에서는 종이색 토큰(`--color-background-token`)이 흰색이고(결과 화면 감싸개·오류 화면 PaperBg 가 main 밖에서 종이색을 깔아 쪽마다 찍혔다),
    인라인 `position: sticky` 요소(`[style*="sticky"]` — 결과 화면 미니 머리)는 제자리·바탕 없음(인쇄 때의 스크롤 위치에 찍혀 카드를 덮었다).
    카드 위에 걸친 꼬리표는 `data-print-inline-tag`(카드 안 첫 줄 — 부모 기반 후보 카드), 옆으로 넘겨 보는 줄은 `data-print-wrap`(접어 내림).
    **인쇄물에 주소가 찍히지 않게(2026-12-08 — K5 남은 절반)**: globals.css 인쇄 `@page` 에 아래 여백 상자 둘(`@bottom-left` '이름의 결 · namingkyeol.com'·`@bottom-right` 쪽 번호)을 둔다 —
    Chrome(131+, 158 에서 확인)은 여백 상자가 있는 가장자리의 브라우저 머리글·바닥글을 그리지 않아 생년월일이 든 주소·쪽 번호가 빠진다(위쪽 날짜·제목은 남는다 — 위 상자를 두지 않았다).
    상자 내용에 `attr()`·`url()`·`string()` 을 쓰지 않는다(주소가 다시 찍힌다). 받침으로 `lib/print-url.ts` `stripUrlForPrint` — /evaluate 'PDF 저장' 단추(onPdf)가 `window.print()` **전에**
    주소에서 쿼리·해시를 걷고(Chrome 은 beforeprint 전에 주소를 잡는다) afterprint·다음 클릭/키에 되돌린다. replaceState 는 `history.state` 를 그대로 넘긴다(Next 라우터 표시 `__NA`/`_N`
    가 있어야 라우터가 이 변경을 무시한다 — null 을 넘기면 useSearchParams 가 바뀌어 다시 평가·빈 폼, EvaluateClient.replaceUrl 은 일부러 null). 표시가 없으면 걷지 않는다.
    브라우저 메뉴 인쇄(Ctrl+P)는 beforeprint 에서 같은 처리 — Chrome 에서는 효과가 없고(여백 상자가 막는다) 다른 브라우저용 최선(확인 안 함). 회귀 `tests/print-url-1208.test.mjs`
    새 결과 화면은 375·인쇄(스크롤을 내린 뒤 포함)를 헤드리스 크롬 printToPDF(printBackground false)로 본다 — 11/27 런타임 검증에서 이 셋이 모두 그렇게 드러났다
  - **결과 화면 단추**: '← 조건 바꾸기' = 각 페이지의 handleReset(`onRegenerate` — 입력값 남은 폼으로). 자기 경로로 가는 Link 는 페이지 useState 를 지우지 않아 눌러도 그대로였다.
    결정적 엔진이라 '↻ 새로 생성'은 두지 않는다. 결과 꼬리말 링크는 /about·/contact. 추천 카드는 2위 이하도 '상세 보기'(onCandidateDetail(fullName, evaluateHanja)).
    결과의 조건 칩·상세·저장 값은 **제출 때 잡은 값**(SubmittedQuery 스냅샷) — 응답을 기다리는 동안 폼을 고친 값이 실리지 않게
  - **/search 주소 쿼리**: 추천 요청을 시작하면 주소에서 쿼리를 걷고(history.replaceState), 새로 고침·뒤로 가기는 기록 칸 표로 이 탭의 sessionStorage
    (`nameform:search-restore`, 칸 최대 5개)에서 폼 값·결과를 되살린다(자동 재요청 없음). 처리방침 1항 '브라우저 저장 정보'가 이것을 적는다 — 저장 값을 늘리면 방침도.
    보던 탭은 sessionStorage 가 아니라 이 기록 칸의 `history.state.nameformSearchTab`(2026-12-16) — 탭을 바꿀 때 지금 state 를 펼쳐 담고, 새 추천을 시작하면 표만 남기고 지워진다(첫 탭부터)
  - **광고 경계 미리 받기**: `lib/ad-scope.ts` `adBoundaryPrefetch(from, href)` — 광고를 켠 빌드에서 광고 화면 ↔ 광고 밖 화면 링크만 `prefetch={false}`(가드가 새 문서로
    열어 미리 받은 RSC 를 버린다 — /name 인덱스 한 번에 약 200건). /name·/hanja 인덱스·상세, Header(usePathname), Footer(`components/AdBoundaryLink.tsx`)가 쓴다
  - **/favorites 는 일반 noindex**(`favorites/layout.tsx` robots index:false) + robots.txt 차단 없음 — 개인 저장 화면이라 네이버 색인도 필요 없다. 내용 쪽 숨김의
    googlebot 전용 noindex 규칙과는 별개다(차단만 하면 noindex 를 읽지 못해 '차단되었지만 색인됨'이 될 수 있었다)
  - **Hero 그림**은 미리 만든 WebP(`public/hero-illustration-{800,1200,1600}.webp`, srcSet) — next/image 는 Vercel 이미지 최적화 과금이라 쓰지 않는다. og-image.png 는
    Hero 원본과 같은 1672×941 파일이고 메타도 그 크기로 적는다(1200×630 전용 카드는 디자인 결정)
  - **저장(favorites)**: `addFavorite`·`removeFavorite`·`toggleFavorite` 는 저장소에 쓰지 못하면 false — 부르는 곳은 `FAVORITE_SAVE_FAILED` 로 알린다. 꼴이 깨진 저장 항목은
    읽을 때 거른다(`isFavoriteRecord` — 하나가 /favorites 전체를 오류 화면으로 만들었다)
- **2026-12-14 저녁 버그 묶음(review1214 — 사용자 결정 '추천대로', 테스트 `tests/fix1214-*.test.mjs`)에서 정한 약속**:
  - **반쯤 친 생년월일·시각은 막고 알린다** — `lib/partial-input.ts`(칸 요소의 `validity.badInput` + 빈 value = 친 조각이 있는데 읽지 못한 값. Chrome 은 그동안 사건도 내지 않는다).
    /evaluate 입력 폼·홈 Hero(두 단추와 '자주 찾는' 이름 링크)·/ohaeng 이 제출할 때와 칸을 떠날 때 보고, 그 칸에 문장(role=alert)·aria-invalid 를 단다. **값이 바뀔 때는 띄운 문장을 지우거나 고치기만**
    (settle — 다 친 날짜의 한 조각을 지우면 Chrome 이 value "" 로 input 사건을 내서, 바뀔 때마다 다시 보면 고치는 도중에 알림이 뜬다). 달력에 없는 날(2023-02-29)도 같은 badInput 이라
    날짜 문장은 '생년월일을 끝까지, 달력에 있는 날짜로 넣어 주세요.'(머리 '생년월일'을 /ohaeng problemField 가 날짜 칸으로 읽는다). 반쯤 친 날짜에는 '날짜 없이 진행하면'류 안내를 싣지 않는다.
    폼이 있는(noValidate 아닌) 화면은 브라우저가 막는다. Firefox·Safari 의 badInput 동작과 실제 브라우저 화면은 확인하지 않았다
  - **공용 단추 `components/design/Primitives.tsx` Button 은 `disabled` 를 DOM 에 단다** — 옛 단추는 모양만 흐리게 하고 onClick 만 떼서 type="submit" 이 기다리는 동안에도 폼을 제출했다
    (/twin·/dual-name·/analysis·/ohaeng 두 번 요청 — 분당 20회 리미터를 깎는다). 제출 처리기의 `if (loading) return;` 이 받침이다(/parent-based·/rare-surname·CompanyForm 포함).
    지금 이 단추에 넘기는 disabled 는 모두 loading 이라 '막힌 단추를 눌러 까닭 보기'를 잃은 화면은 없다 — 그런 화면을 새로 만들면 막지 말고 문장으로
  - **즐겨찾기 키 = `이름|생년월일|시각|성별|톤|이름 한자|성씨 한자`**(`lib/favorites.ts` makeKey — 성별은 male·female 만, 톤은 soft·strong 만 칸에 남고(none·neutral = 빈 칸), 시각은 생년월일이 있을 때만,
    한자는 끝의 `*` 를 뗀 꼴). 옛 키는 이름·생년월일·한자뿐이라 성별·시각·톤만 다른 결과가 한 칸을 썼다. 옛 저장분은 저장된 칸에서 키를 그때그때 다시 만든다.
    `isFavorite`·`removeFavorite`·`useIsFavorite` 는 객체(저장 항목 꼴)를 받는다. /favorites 행은 저장한 조건(생년월일·시각·성별·톤)을 함께 보인다
  - **/search 는 `?preferredElement=` 를 읽지 않고 `preferredFiveElement` 도 보내지 않는다** — 서버가 /smart standard 에 넘기지 않아 결과가 같은데 '용신 적용 중' 배너가 떴다('알려진 이슈'의 /smart 선호 오행 줄)
- **2026-12-15 점검 묶음(review1215 — 사용자 결정 '추천대로', 목록은 저장소 밖 tmp/handoff-2026-11-26/research/review1215/목록.md, 테스트 `tests/fix1215-review.test.mjs`)에서 정한 약속**:
  - **날짜 칸에는 네 자리 연도의 `max` 를 단다** — 새 `type="date"` 칸은 `{...BIRTH_DATE_RANGE}`(`lib/birth-date-range.ts` 1900-01-01 ~ 2100-12-31). Chrome 은 max 가 없으면 연도를 여섯 자리까지
    받아 20240315 를 이어 치면 202403년이 되고 제출이 막힌다. 예정일을 막지 않게 끝을 넉넉히 두었다(서버 범위는 오늘 + 1년). /evaluate·/ohaeng 은 `max={today}`
  - **폼을 결과로 바꿔 그리는 도구는 `useScrollToResult(결과가 보이는 조건)`**(`lib/use-scroll-to-result.ts` — 이른 return 앞, 조건은 결과 분기의 if 와 같게). 결과가 없다가 생긴 순간에만 맨 위로 올리고
    되살린 결과에는 손대지 않는다. 남은 것: 기다리다 다른 화면으로 갔다가 뒤로 오면 제출한 자리에서 열린다
  - **/search 의 진행과 실패**: 홈에서 바로 시작한 요청(`runRecommend(true)`)은 폼 위, 폼에서 누른 요청은 단추 자리. 실패 문장(`RecommendFailure` role=alert)은 다시 요청할 때까지 남고 화면 밖이면 한 번 끌어온다 —
    사라지는 알림(toast)을 함께 띄우지 않는다(두 번 읽힌다)
  - **이중 이름은 '한글 표기'라고만 말한다** — 대응표(`data/english_korean_names.json`)에 뜻을 잇는 자료가 없고 소리가 다른 관용 표기(John → 요한)도 있다. '의미 연결'·'같은 소리'라고 쓰지 않는다
  - **Next 16.5**: `experimental.agentUpgrade: false`(기본값은 AGENTS.md 에 '알림의 지시를 따르라'는 블록을 넣고, 권고가 나온 날 에이전트가 돌린 빌드를 끝에서 멈춘다 — 권고 확인은 npm audit 로).
    `next dev` 가 켤 때마다 `frontend/AGENTS.md` 의 agent-rules 블록을 다시 쓴다 — 커밋된 것이 생성물 그대로라 바뀌지 않는다(버전을 올리면 한 번 켜고 함께 커밋). 빌드 캐시가 남아 있어도
    `NEXT_BUILD_DATE_KST` 가 바뀌면 이름 쪽이 새로 정해진다(12/15 빌드 뒤 12/27 빌드로 확인 — 3,935쪽).
    Vercel 에 올라간 스크립트 주소는 `/_next/static/immutable/chunks/…`(로컬은 `/_next/static/chunks/…`) — 운영을 읽는 점검 스크립트는 둘 다 찾을 것
- **2026-12-16 기다림 안내·보던 탭(목록 screen-3·screen-4, 테스트 `tests/fix1216-slow-tab.test.mjs`)에서 정한 약속**:
  - **백엔드를 부르는 새 도구 화면은 둘을 단다** — 레이아웃(또는 쪽)에 `<ApiWarmup />`(화면이 뜰 때 서버를 깨운다, 같은 탭에서 10분에 한 번. 열어 둔 채로는 다시 깨우지 않는다), 폼이 있는 가지에
    조건 없이 `<SlowServerNotice loading={loading} />`(5초 넘게 답이 없으면 하단 띠). 문장·5초는 `lib/use-slow-notice.ts` 한 곳. 단추 아래 글로 두지 않는다 — 휴대폰에서는 누른 단추가 화면 맨 아래라 보이지 않는다.
    예외: /company 는 업종 목록을 스스로 받아 깨우기를 대신하고, /evaluate 는 자기 하단 띠가 오류·진행·완료를 함께 싣는다. /search 는 홈에서 시작한 요청이면 폼 위 진행 줄, 폼에서 누른 요청이면 하단 띠
  - **/search 를 되살리는 1초 동안 `overflow-anchor: none`** — 첫 문서(폼 자리)가 결과로 바뀔 때 브라우저가 푸터를 붙잡아 맨 아래로 끌고 갔다(운영에서도 가끔 900 → 4028). 그래도 짧은 첫 문서의 끝
    (PC 약 820)보다 깊은 자리는 브라우저가 거기서 멈추기도 해(첫 배포 ce2e433 운영 PC 14번 중 5번), 결과를 보다 문서를 떠날 때(`pagehide`) 자리를 sessionStorage `nameform:search-scroll`(표와 숫자 하나뿐 —
    입력값이 아니라 처리방침은 그대로)에 적고 되살릴 때 한 번 쓰고 지운다. 문서가 통째로 되살아나면(bfcache, `pageshow` persisted) 버린다
- **2026-12-16 이름 뜻 한 줄(mean1216, 테스트 `Tests/NameMeaningPhrase1216Tests.cs`·`frontend/tests/name-phrase-1216.test.mjs`)에서 정한 약속** — /evaluate 이름 아래와 한자가 있는 추천 카드에 '瑞潤 — 상서롭고 윤택한 이름' 한 줄,
  /evaluate '이 이름의 한자' 칸에 글자 풀이 한 줄. **점수·순서에 쓰지 않는다**(dump-gen 전체 격자 494,379줄 차이 0). 규칙은 `Application/Engines/Utils/NameMeaningPhrase.cs` 한 곳, 화면 글은 `lib/name-phrase.ts` 한 곳:
  - **고르는 차례**: ① 순우리말 이름(`IsPureKoreanSeoName`)은 사용자가 이름 칸의 한자를 고르지 않은 한 한글 뜻(`SeoMeaning`, '-' 로 둔 칸은 고른 것이 아니다). 추천 카드는 순우리말 이름에 뜻 줄을 붙이지 않는다
    ② `data/name-pair-phrases.json`(이름 사전 조합의 문장 그대로) ③ `data/hanja-name-phrases.json` 의 글자 조각 잇기(한 글자 b · 두 글자 a+b · 세 글자 a+a+b, 같은 뜻이면 '옥에 옥을 더한'·'거듭 밝은').
    글자 하나라도 조각이 없으면 줄 자체가 없다. 네 글자 이름은 ②에 없으면 없다
  - **뜻이 없는 글자에 뜻을 지어 붙이지 않는다** — 훈이 사람 이름·여자의 자·어조사·어찌·성씨·음차뿐인 91자(哉·垞·乻·釗·伊 등)는 글자 풀이(`d`)만 있고 이름 뜻은 만들지 않는다
  - **화면**: 한자 뜻은 뒤에 '이름'을 붙인다. 순우리말 뜻은 꾸미는 꼴이면 붙이고 이름씨로 끝나는 열 이름(한빛·샛별 등)은 그대로. 평가 화면은 줄 앞에 뜻을 푼 한자를 적는다 — 한자를 바꿔 다시 계산하는 동안 옛 뜻이 새 한자의 뜻으로 읽히지 않게
  - **카드 설명이 다른 훈을 말하면 그 훈으로** — 부모 이름 키워드 카드는 키워드에 맞은 훈(旼 '하늘 민')으로 풀므로 `HanjaGlosses` 를 넘긴다. 그 훈의 조각이 없으면 줄을 숨긴다
  - AI 도구로 쓴 문장이라는 공개는 /about 과 /method §05 에 있다. 새 자리에 뜻 줄을 내면 그 두 곳의 말도 맞는지 본다
- **2026-12-16 후보 이름 비교(/compare — compare1216, 테스트 `Tests/NameCompare1216Tests.cs`·`frontend/tests/compare-1216.test.mjs`)에서 정한 약속** — 이름을 거의 정한 부모가 후보 2~5개를 같은 조건(성·성씨 한자·생년월일·시각·성별·톤)으로 나란히 본다.
  무료 도구 화면이고 광고 로더 없음. 얼마나 쓰이는지는 `GET /api/v1/usage/summary?days=N` 의 키 `compare`(결과를 만든 요청 하나에 1)
  - **이긴 이름을 고르지 않는다** — 넣은 순서 그대로, 순위·우승 표시·'추천'·'더 좋은' 같은 말 없음. '한눈에 보는 차이'는 사실(점수 폭·아기 수의 많고 적음·10명 미만·반대 성별·참고할 점·받아 적기)만
  - **점수·한자·뜻은 /evaluate 와 같은 계산** — 서버(`CompareNames`)가 이름마다 같은 검사(`CheckEvaluation` — /evaluate 와 한 함수)를 모두 지난 뒤 `EvaluateNameAsync` 를 부른다(한자 후보 표만 빈 배열). 비교 전용 점수를 만들지 말 것.
    리미터 expensive(한 번 = 분 20회 가운데 1회 — 이름이 다섯이어도), 로그는 '이름 비교 요청: N개'뿐(처리방침이 그렇게 적는다 — 이름·생년월일을 로그 템플릿에 넣으면 프런트 compare-1216 테스트가 실패)
  - **아기 수** = `data/name-gender-stats.json` 의 names(2음절) + otherNames(그 밖의 길이 492명 — `scripts/build_name_gender_data.py` 가 함께 만든다, 옛 칸은 바이트 그대로) — `NameGenderData.BirthCounts`, 10명 미만·통계 없음은 null → 화면 '10명 미만'. 2008~2019 합산이라 화면이 출처·2020년 이후 없음을 적는다
  - **화면 문장은 `lib/compare-text.ts` 한 곳** — 부르는 꼴(받침 없으면 '-야', 있으면 '-아·-이')의 [소리]는 끝 받침이 넘어가는 자음이고 앞 음절에 받침이 없을 때만(석민 [성민]처럼 이름 안 소리가 바뀌는 꼴은 장담하지 않는다),
    자음 뒤 ㅢ 는 [ㅣ]로 적는다(희진 [히지나] — 표준 발음법 제5항 다만 3). 받아 적기 안내는 ㅐ·ㅔ, '예·례' 밖의 ㅖ, ㅚ·ㅙ·ㅞ, 자음 뒤 ㅢ 만. '참고할 점'은 /evaluate cautions 에서 유니크 줄만 뺀다(아기 수를 그대로 보여 준다 —
    세대 감각 줄은 서버 BuildCautions 가 이미 싣는다, 화면이 더하면 두 번 나온다). 아기 수의 '가장 많고·적어요'는 같은 수의 이름을 모두 적는다.
    같은 이름을 한자만 달리 두 번 넣으면(서윤 瑞潤 · 서윤 序潤 — 넣을 수 있다) 아기 수·반대 성별·받아 적기 줄은 이름을 한 번만 적고, '참고할 점' 줄과 결과 칸 머리 여섯 곳은 같은 꼬리로 가른다
    (`entryLabels` — 그 이름의 칸마다 보인 한자(`shownChars`)가 있고 모두 다르면 '서윤(瑞潤)', 같거나 없으면 넣은 차례 '서윤(2번째)' — 후보 카드는 차례 꼬리일 때만 이름 옆에). 순우리말 뜻으로 푼 이름 카드에는 계산용 한자를 이름 한자처럼 적지 않는다.
    '기신(감점)' 꼬리표가 보이면 `GISHIN_NOTICE`(판정이 아니라는 문장 — /evaluate 와 같은 규칙), 생년월일 없는 줄의 '기본 글자' 문장은 자동으로 정한 칸이 있을 때만
  - **주소** `/compare?lastName=김&names=서윤.瑞潤_하늘&birthDate=…`(이름은 '_', 고른 한자는 '.' 뒤 — `app/compare/compare-params.ts`), 이름이 둘 이상이면 주소로 와도 바로 견준다. 공유 링크는 생년월일·시각을 빼고 고른 한자만 보인 글자 그대로(`shareHanja`).
    보인 글자를 박아 다른 칸과 같아진 칸만(서윤 '瑞' — 자동 칸이 潤 · 서윤 '瑞潤') 넣은 그대로 싣는다(`shareEntries` — 받은 쪽이 '두 번 넣었어요'로 막혔다. 겹치지 않은 칸은 박은 그대로).
    순우리말 뜻으로 푼 이름(`nameMeaning.source` 'korean')은 박지 않고 넣은 그대로(`shareHanja` 셋째 인자 — 성씨 한자만 골라도 userHanja 라 계산용 乻 이 박혀 받는 쪽이 한자 뜻으로 열었다.
    /evaluate 자기 공유 링크도 같은 규칙 — 2026-12-16). '자세히 보기'는 생년월일까지 같은 조건이라 박지 않는다(박으면 자동 칸이 /evaluate 에서 '고른 한자'로 보였다).
    폼 검사 문장의 'N번째 이름'은 화면 칸 번호(`compareProblem` 둘째 인자 — 가운데 칸을 비우면 entries 자리와 다르다)
    robots 가 `/compare?` 를 막는다. '자세히 보기'는 같은 조건의 /evaluate(plain `<a>` — next/link 금지, /evaluate 결과의 비교 링크·/favorites 묶음도 새 문서). PDF 는 /evaluate 와 같은 길(주소의 입력값을 걷고 제목을 '{성명들} 이름 비교'로)
  - **들어오는 길**: 꼬리말 '후보 이름 비교', /evaluate 결과 '다음 단계'(그 이름·고른 한자를 첫 칸에 — 이름이 하나라 폼이 열린다), /favorites 의 같은 성씨 묶음(`savedCompareGroups` — 둘 이상인 성씨만, 목록 위에서부터 다섯,
    생년월일·시각·성별·톤·성씨 한자는 보낼 이름이 모두 같을 때만). 비교 폼은 같은 성씨로 저장한 이름을 칩으로 보인다(브라우저 안에서만 읽는다 — 처리방침 1항). /favorites 의 성·이름 자르기는 `lib/favorite-parts.ts`(옛 nameParts 그대로)
  - 폼 칸의 열쇠는 처음 칸 1부터(서버·브라우저가 같은 id — 모듈 전역 순번은 하이드레이션이 어긋났다). 시각 칸은 막지 않고, 생년월일이 없으면 반쯤 친 시각으로 막지 않는다(그 값은 버린다)
  - 서버 DTO `NameCompareRequestDto.Names` 에는 개수 검사 특성을 달지 않고 널 허용 꼴이다 — 달면(또는 널 불가면 MVC 의 암묵적 [Required]) 모델 검증이 먼저 막아 `{error}` 가 아니라 ASP.NET 기본 꼴(errors.Names)이 나간다.
    HTTP 층 회귀 `NameCompare1216Tests.Compare_Http_WrongCount_IsErrorShapedBody_LikeApiTable`

- **2026-12-28 누른 자리의 움직임(테스트 `frontend/tests/fix1228-motion.test.mjs`)에서 정한 약속** — 디자인은 그대로 두고 **사용자가 누를 때만** 움직인다(들어올 때·스크롤할 때 저절로 움직이는 것을 더하지 않는다). 모양은 globals.css '누른 자리의 움직임' 한 곳:
  - **단추 눌림** `.nk-press` — `ui/button.tsx` 는 늘, 공용 `Primitives.tsx` Button 은 `press` 를 준 곳만(기본 꺼짐 — /evaluate 결과·/compare 폼이 같은 단추를 쓴다)
  - **그 자리에서 펼치기** `components/design/Foldout.tsx` — `{open && …}` 대신 쓴다. 내용은 처음 펼칠 때 그려 그 뒤로 남는다(접힌 카드의 한자까지 미리 그리면 서체 조각을 받는다). 접힌 동안 visibility: hidden(초점·낭독기 제외),
    인쇄에서는 접힌 칸을 display: none 으로 뺀다(안 빼면 펼쳤다 접은 카드가 쪽을 늘린다). 여는 단추에 `aria-expanded`
  - **결과 탭의 흰 알약**(SmartResult CategoryTabs) — 탭마다 바탕을 갈지 않고 하나가 옮겨 다닌다(`placeTabPill`, 첫 자리는 움직임 없이). 고른 탭은 `aria-pressed` 가 정한다
  - **모바일 메뉴** — 줄 셋이 X 로 돌아가고 메뉴가 0.16초에 여닫힌다. `display … allow-discrete` 는 `transition` 한 줄 안에 적는다(따로 적은 `transition-behavior` 는 빌드의 Lightning CSS 가 지운다). 닫히는 동안 pointer-events: none
  - **/favorites 되돌리기** — 저장소에서 먼저 지우고 줄만 접는다. 되돌리면 `restoreFavorite` 가 저장 시각으로 제자리를 찾는다(상한으로 자르지 않는다 — `addFavorite` 도 넘긴 수를 지켜, 저장 한 번에 하나만 지운다. 알림이 "1개를 지웠어요"라고 말한다).
    이 알림만 화면 아래(`position: "bottom-center"`)다 — 전역 자리(오른쪽 위)는 휴대폰에서 7초 동안 머리말을 덮어 메뉴 대신 되돌리기가 눌렸다
  - 되도록 transition 으로(keyframes 는 도중에 다시 누르면 끝에서 다시 시작한다 — '추가 옵션' 아코디언도 그래서 바꿈), `prefers-reduced-motion` 이면 모두 바로 바뀐다
  - **/evaluate·/compare 결과와 /report-sample 에는 쓰지 않았다** — 견본 화면을 걷은 뒤(2027-01-18~)에 넣을지 정한다(머리말 메뉴만 함께 바뀜)
- **2026-12-28 한자·이름 화면(improve1228 — 사용자 결정, 테스트 `frontend/tests/improve1228-pages.test.mjs`)에서 정한 약속**:
  - **독음 쪽 맨 위의 '이름에 권하는 한자'** — `/hanja/우`·`유`·`예`·`아` 네 쪽만(`lib/name-seo.ts` `NAME_PICK_READINGS` — 넓히는 것은 결과를 보고 사용자가 정한다. 사이트맵의 그 쪽 날짜도 이 목록을 따른다).
    글자와 이름은 `getReadingPicks` 가 /name 의 한자 조합에서 센다(공개된 이름만, 순우리말 pk 의 참고 조합은 빼고, 그 음절이 든 이름의 25% 이상에 든 글자, 많은 순 — 그림은 `components/hanja/ReadingNamePicks.tsx`).
    이 사이트가 고른 조합을 센 것이라 '이름에 많이 쓰는 한자'라고 쓰지 않는다(출생신고 한자 통계는 없다). 이 블록에 도구 링크를 더하지 않는다 — 아래 배너가 맡는다.
    추천 엔진이 거르는 낱말 이름(유래)이 예로 실리지 않는지는 테스트가 서버 표와 대조한다(넓힐 때도). 오행 옆에는 목록과 같은 등급 배지
  - **인기 순위에는 늘 기간을 함께** — `NAME_STATS_PERIOD`(2008~2019년) 한 곳(이름 쪽 배지·통계 칸·리포트 줄, 공유 카드, /name 인덱스). 건수가 보이므로 비율은 `genderSplit` 의 maleText·femaleText('1% 미만'·'99% 이상')로 적는다. 공유 카드의 고정 문구를 바꾸면 `scripts/build_og_font.py` OG_LABELS 도
  - **'다른 이름'**(`getSiblingNames` — 첫 음절 8 + 끝 음절 8, 겹치지 않게): 같은 성별(`genderSplit`)에서 인기 순위가 가까운 이름, 8개가 안 될 때만 남녀 공용 이름을 표시와 함께. 공용 이름의 목록은 공용 이름 먼저, 모자랄 때 남자·여자 이름.
    인기 이름이 아니라 순위가 가까운 이름을 고르는 까닭은 연결이다 — 다른 이름 쪽에서 이어지지 않는 이름이 2,521 → 8명. 그 대신 인기 100위 안의 이름으로
    오는 길은 평균 63 → 12개로 줄었다(검색 유입에 영향이 있는지는 모른다 — 네이버 유입을 볼 때 함께 볼 것)
  - **추천 단추**는 '내 성씨에 맞는 남자 이름 추천받기' → `/search?gender=male`(nofollow, 공용 이름은 `/search`) — 비슷한 이름을 찾는 도구가 아니라 성씨·생년월일로 새로 추천한다
  - 이름 쪽 틀을 다시 고치면 `sitemap.ts` `namePagesChanged` 를 그날로 올린다(드립으로 열린 이름은 개방일과 이 날짜 중 늦은 쪽)
- **2026-12-28 리포트 견본 화면(/report-sample — 2027-01-17 까지, 끝나면 걷는다. 테스트 `frontend/tests/report-sample-1228.test.mjs`)에서 정한 약속** — 후보 2~3개를 한 문서로 정리한 견본을 보여 주고,
  그런 문서를 원하는 분이 있는지 횟수만 센다. 화면은 지금 팔지 않는다고 먼저 말한다 — 값·결제·연락처·출시 시기 없음
  - **자리**: 광고 밖(`lib/ad-scope.ts` 목록에 넣지 않는다 — /guide 아래도 아님), 일반 noindex(follow — `page.tsx` metadata, 레이아웃 없음), 사이트맵·robots 에 없음, ApiWarmup·광고 로더 없음.
    들어오는 길은 /evaluate 결과 '다음 단계' 카드와 /compare 결과 꼬리말 한 줄뿐(`components/ReportSampleEntry.tsx`) — 쿼리 없는 새 창 `<a target="_blank" rel="noopener">`(next/link 아님), 끝 시각 뒤에는 그리지 않는다
  - **본문** = 저장소 밖 견본 생성기가 만든 고정 HTML(`app/report-sample/sample-content.ts` — 손으로 고치지 않는다. 예로 지어낸 아기, 숫자는 `SAMPLE_COMPUTED_ON` 에 로컬 API 로 계산).
    `dangerouslySetInnerHTML` 로 싣고(사용자 입력 없음 — /guide/[slug] 선례), 클래스는 생성기의 것 그대로 `report-sample.css`(.rs-page 아래로만). 계산 규칙을 바꾸면 숫자가 낡는다 — 시험 기간에 바꾸면 다시 만들어 옮길 것
  - **세는 것** = 사용 통계 종류 `interest` 의 키 12개(`lib/report-sample.ts` INTEREST_KEYS = 서버 `UsageController.AllowedInterestKeys` — 테스트가 C# 소스로 대조, `ops-check` 는 배포 확인 curl 전용):
    입구가 화면에 절반 넘게 보임·누름·견본 열림(referrer origin 이 같으면 in)·끝 도달·위/아래 단추. 서버에 남는 것은 종류·키·시각뿐. 보내기는 `trackInterest`(fetch keepalive),
    보낼지는 `claimInterest` — 끝 시각(`SAMPLE_END_ISO` 2027-01-18 00:00 KST, 기기 시계) 뒤 없음 · 운영자 기기 표시 localStorage `nameform:interest-off` = '1' 이면 없음(사이트는 읽기만) ·
    같은 탭에서 키마다 한 번(sessionStorage `nameform:interest:{키}`, 단추는 `nameform:interest:choice` 하나로 잠금, 견본 열림 in·out 은 둘 중 처음 것 하나 — 스크립트로 새로 고치면(location.reload) Chrome 이 그 화면 주소를 referrer 로 싣는다).
    끝 도달 표지는 판정 상자를 위로 넓혀(rootMargin) 한 번에 맨 아래로 가도 센다. 두 단추 상자는 이름이 다른 영역(위·끝), 고르면 초점이 그 상자로 가고 줄어든 상자가 화면 밖이면 가운데로 옮긴다(휴대폰). **화면이 '센다'고 말하는 범위(안내 상자 `NOTICE_COUNTS`·처리방침 1항) = 실제로 보내는 키** —
    키를 더하면 그 두 곳도 함께 고칠 것
  - **문장**은 `lib/report-sample.ts` 한 곳(화면이 상수를 실제로 그리는지도 테스트가 본다) — 금지 말(가격·유료·결제·구매·주문·신청·구독·알림·출시·받아 보기·무료·공짜·할인·정가·오픈 예정·₩·전문가·작명가·감수·사람이 검토·
    좋은/나쁜/흉한 이름, 홀로 쓴 '곧'·곧바로·곧 나·조만간·머지않·알려 드릴, 숫자·천·만 + 원 + 끝·조사(원격·원획·'만 원하는'은 밖), '판매'('판매하지 않'만 — 묶음 머리 줄),
    길하·길한·길해·흉하·흉한·흉해 — 81수리 분류 이름만 허용)·필수 말('아직 팔지 않'·'예로 지어낸'·'AI 도구'·끝나는 날·'이름·생년월일을 싣지 않')을 테스트가 본다.
    '값'이라는 낱말은 보지 않는다(견본 본문의 '예로 정한 값') — 값 이야기는 숫자 꼴과 위 낱말로만 막는다.
    결과 화면은 이름·생년월일을 서버로 보낸 화면이라 '받지 않아요'가 아니라 '이 횟수에는 싣지 않아요'
  - **걷을 때**(2027-01-18~19, 한 배포): 화면·입구·`lib/report-sample.ts`·`trackInterest`·훅·테스트를 지우고 adsense-placement 목록에서도 뺀다. 처리방침 1항·2항·브라우저 저장 문장을 되돌리고
    **시행일·사이트맵 privacy lastmod 는 그날로 올린다**(되돌리지 않는다 — 12-28 판이 있었다). 서버 `interest` 종류·키도 **같은 날** 지운다(끝 시각 뒤 화면은 이미 보내지 않아 순서 무관 — 지우기 전까지는 누구나 POST 할 수 있다).
    서버 테스트는 지우지 말고 고친다 — `UsageEvent_Http_EmptyOrMissingFields_KoreanErrorShape`(널 허용 요청 꼴의 유일한 HTTP 회귀 — 'interest' 사례를 tab_view·모르는 종류로, 맞는 요청은 tab_view 키로,
    종류 문장은 새 문장으로)·`UsageTrackingTests` 의 interest 사례·`Domain/Models/UsageEvent.cs` 종류 주석. API 표 `/usage/event` 줄은 interest 부분만 지운다(널 허용 꼴 설명·fetch keepalive 는 남긴다).
    이 절은 한 줄 기록('2026-12-28~2027-01-17 리포트 견본 화면 시험 — 1/18 걷음')만 남긴다

## 빌드 명령어

### 백엔드 (루트 디렉토리)

```bash
# 프로젝트 복원
dotnet restore

# 프로젝트 실행 (포트 5000/5001)
dotnet run

# 테스트 실행 (NameForm.slnx 경유 — 5,368개, 2026-12-30 솔 이름 뜻 뒤)
dotnet test

# 생성 결과 덤프(이름 품질 심사용, 2026-12-01) — 엔진 9종(/smart 탭 전부·쌍둥이·필수 글자·희귀 성씨·부모·이중·3글자·순우리말·창의)을 지어낸 입력 격자로,
# 운영과 같은 DI 등록(Program.cs NamingServiceRegistration.AddNamingServices)의 컨트롤러 메서드로 부른다(HTTP·리미터·DB·사용량 기록 없음, 전체 약 20초).
# 출력 raw/<엔진>.jsonl(후보 한 줄 — 입력·탭·순위 + 응답 DTO 그대로)·names.json(이름별 등장·탭·최고 순위·성 예시·실명 수·여성 비·한자·뜻)·fullnames.json(성 경계)·summary.txt(호출·결과·시간·빈 결과·경고 로그)
dotnet run -- dump-gen <출력폴더> [--quick]   # --quick = 격자 1/10, 격자·꼴은 Api/Tools/GenerationDump.cs 머리말

# Swagger UI: https://localhost:5001/swagger
# DB는 EF Core EnsureCreated()로 자동 생성됨
```

### 프론트엔드 (`frontend/` 디렉토리)

```bash
cd frontend

# 의존성 설치
npm install

# 개발 서버 (포트 3000)
npm run dev

# 빌드
npm run build

# 린트
npm run lint

npm test   # 테스트 — node --test "tests/*.test.mjs" (Node 22.18+, lib/*.ts 를 타입 지우기로 바로 읽는다 — 2026-12-28 글자 쪽 제목 40쪽 뒤 1,123개, 같은 날 한자·이름 화면(improve1228) 뒤 1,118개, 같은 날 한자로 넣어도 된다는 안내 뒤 1,110개, 같은 날 유행·소망 문장 뒤 1,107개, 같은 날 설명 문장·움직임·상호 화면 뒤 1,104개, 같은 날 리포트 견본 화면 뒤 1,074개, 2026-12-16 후보 이름 비교 뒤 1,061개, 같은 날 이름 뜻 한 줄 뒤 1,040개, 같은 날 기다림 안내·보던 탭 뒤 1,032개, 2026-12-15 점검 묶음 뒤 1,023개, 2026-12-14 저녁 버그 묶음 뒤 1,009개, 2026-12-11 nq1211 뒤 975개, 같은 날 nq1209 뒤 963개, 2026-12-08 949개, 2026-11-27 861개)
           # 대비 테스트: tests/amber-contrast.test.mjs(amber-warm-700)·tests/palette-contrast.test.mjs(text-3·오행·골드·결과 화면 글자 토큰),
           # 공용 헬퍼 tests/color-utils.mjs(globals.css·Tailwind theme.css 실제 값, WCAG 대비, CIEDE2000 — *.test.mjs 가 아니라 따로 돌지 않는다)
           # 앱 코드(.ts)를 읽는 테스트는 tests/resolve-ts.mjs 훅을 먼저 import 하고 앱 모듈을 동적 import 한다(확장자 없는 상대 import 풀기)

# ⚠️ git worktree 에서는 frontend/node_modules 가 본 트리로 가는 정션이라 Turbopack(기본 번들러)이 거부한다 —
#    next dev --webpack · next build --webpack 으로 돌린다(정션을 지우거나 npm install 하지 않는다)
```

### 환경 변수
- 프론트: `NEXT_PUBLIC_API_URL` (기본값: `http://localhost:5000/api/v1`)
- 백엔드: `ConnectionStrings:DefaultConnection`, `Cors:AllowedOrigins`

## 폴더 구조

```
D:\MyDev\NameForm\
├── CLAUDE.md                           ← 이 파일
├── Program.cs                          ← 진입점 (DI 등록, 미들웨어, Serilog/CORS)
├── NameForm.slnx                       ← 솔루션 (메인 + Tests — 루트 dotnet test용)
├── NameForm.csproj                     ← 프로젝트 파일 (.NET 10.0)
├── nameform.db (+ .db-shm, .db-wal)    ← SQLite DB (개발)
├── appsettings.json / .Development.json ← 설정 (DB 연결, CORS, API Key 등)
├── Api/
│   ├── Controllers/                    ← REST API 엔드포인트
│   └── Middleware/                     ← ApiKeyAuthentication 등
├── Application/
│   ├── DTOs/                           ← 요청/응답 DTO (Smart, Twin, Dual, Eval, Saju 등)
│   ├── Services/                       ← 오케스트레이터 서비스 다수
│   └── Engines/                        ← 추천 엔진 16개 (인터페이스+구현)
│       ├── Data/                       ← HanjaData, HanjaCsvLoader, CategoryKeywordsLoader
│       └── Utils/                      ← KoreanUtils, FortuneUtils, MorphemeAnalyzer 등
├── Domain/
│   └── Models/                         ← Recommendation, UserFeedback
├── Infrastructure/
│   ├── Data/                           ← AppDbContext (EF Core)
│   └── Repositories/                   ← EfRecommendationRepository (운영)
│                                          + InMemoryRecommendationRepository (legacy)
├── Tests/                              ← xUnit 테스트
├── data/                               ← JSON/CSV 한자 데이터
├── scripts/                            ← Python 데이터 수집 스크립트
├── docs/                               ← 디자인 브리프, 시스템 프롬프트
├── logs/                               ← Serilog 일별 로그 파일
├── frontend/                           ← Next.js 16 프로젝트 (별도 워크스페이스)
│   ├── CLAUDE.md / AGENTS.md           ← 프론트 전용 안내서 (Next.js 16 주의사항)
│   ├── src/
│   │   ├── app/                        ← App Router 라우트 (12개 화면)
│   │   ├── components/                 ← layout / results / ui (shadcn)
│   │   └── lib/                        ← api.ts (API 클라이언트), types.ts, utils.ts
│   └── public/                         ← 정적 자산. data/hanja-pick/v1 = /evaluate 한자 고르기의 음절별 후보 파일(dump-hanja-pick 산출 — 손으로 고치지 않는다) · data/hanja-reading/v1 = 한자로 넣은 이름의 독음 역색인(build-hanja-reading.mjs 산출 — 손으로 고치지 않는다)
└── Unihan_*.txt                        ← Unicode 한자 원본 데이터 (3파일, ~13MB)
```

## 아키텍처

### 추천 엔진 파이프라인 (16 엔진)

```
요청 → SmartRecommendationService (메인 오케스트레이터)
          │
          ├── 핵심 엔진
          │     NamePoolEngine          → 한자 기반 이름 후보 100개 생성
          │     AestheticEngine         → 미학 점수 0~100 (발음 30 + 리듬 25 + 음절 15 + 세대중립 15 + 의미 10 - 감점)
          │     HarmonyEngine           → 조화 점수 0~100 (자원오행 보완 30 + 획수 조화 20 + 음양 10 + 발음오행 25 + 전통 81수리 15(통용 원형이정 네 격 — 2026-11-27) — 성조화 필드는 폐기, 항상 0)
          │                               ⚠️ 2026-10-22 S4 축 이름: '자원오행 보완' = 배정 한자의 부수 기준 자원오행 ↔ 사주(옛 '오행 30'),
          │                               '획수 조화' = 두 글자 획수 합 구간(옛 '자원오행 20' — 오행 무관). 산식·DTO 필드명(fiveElement·resourceElement) 유지
          │                               ⚠️ S5a 수리 15 의 성씨 획수 = 성씨 대표 한자 표(`SurnameData.RepresentativeHanja` — 이 李·박 朴·유 柳, 복성은
          │                               두 글자 합). 표 밖 성씨만 음절마다 독음 1순위 한자로 추정(옛 방식: 이 → 11획, 남궁 → '남'만)
          │                               ⚠️ S5b 자원오행 보완 30: 사주 과다 오행 감점(−10)에서 용신·희신은 뺀다(EV-5 — 옛 노트 '가점 일부 상쇄 (감점)' 없음)
          │                               ⚠️ S5c-1 음양 10 = 배정 한자 획수 홀짝(홀수 陽) 하나 — 옛 hanja_unihan.json 의 거꾸로 된 음양(짝수 陽)·Core 원획 홀짝 없음
          │                               ⚠️ S5c-2 획수 조화 20·음양 10·수리 15 의 한자 획수 = data/hanja_strokes.json(Unicode 18.0 kTotalStrokes, S5c-3) — /hanja 와 같은 파일·같은 값
          │                               ⚠️ 2026-10-26 B3 획수 조화의 'Core 아니면 ×0.85 · 획수 자료 미검수 글자 포함' 폐기(획수가 한 출처라 Core 여부와 무관 —
          │                               계획 §2-4). 획수 미상(음절에 한자 없음 → 5로 채움) ×0.75 와 '획수 정보 부족' 노트만 남는다
          │                               ⚠️ 2026-10-26 '남긴 칸' 처리: 배정 한자가 없는 음절(순우리말 음절·글자가 모두 불용인 괵·몰 등) 노트는
          │                               '일부 음절에 배정할 한자가 없어 획수 기반 추정을 사용했습니다'·전 음절 '배정할 한자가 없어 기본값을 사용했습니다'
          │                               (옛 '한자 정보를 찾지 못해'·'한자 정보가 부족하여' — 불용으로 뺀 음절은 사전에 있다). 프론트
          │                               tests/note-polarity.test.mjs 사례 표가 이 리터럴을 대조하니 문구를 바꾸면 같이 고칠 것. /evaluate 조화 카드의
          │                               usedFallback 경고도 같은 말('배정할 한자가 없는 음절이 있어 기본값으로 계산했어요' — 옛 '한자 정보 부족으로')
          │                               ⚠️ 2026-11 한자 입력: 사용자가 한자를 고른 /evaluate 요청(선택 인자 picks — `HanjaPicks`)은 자동 배정을 지금과 똑같이 먼저 구한 뒤
          │                               고른 칸만 덮어쓴다. 지정 없는 요청은 옛 코드 경로 그대로다(`HarmonyAutoPathPinTests` 가 고치기 전 산식 사본과 격자를 대조).
          │                               지정한 요청에서만 나오는 노트: 수리 기준 노트 = 이름 조각 + 성씨 조각 + '획수는 유니코드 총획 기준이라 … 수리는 참고로 봐 주세요'
          │                               (`SuriBasisNoteForPicks`), 사용자가 비운 칸이 있으면 '한자를 두지 않아 기본값을 사용했습니다'·'한자를 두지 않은 음절이 있어 획수 기반
          │                               추정을 사용했습니다'·'한자를 두지 않은 음절이 있어 획수 조화를 낮춰 계산했습니다 (감산)'. 모두 지금 극성 키워드(참고·추정·기본값·감산)가
          │                               잡는다 — 프론트 tests/note-polarity.test.mjs 가 조각 단위로 대조하니 문구를 바꾸면 같이 고칠 것.
          │                               조화 성별 보정(글자마다 +5/−3)은 쓸 수 없는 글자(불용·뜻 없음 — `IsUsableNameHanja` 거짓)를 건너뛴다(미학 성별 보너스와 같은 규칙.
          │                               자동 배정은 그런 글자를 고르지 않아 자동 경로 결과는 그대로). 계약은 아래 'API 엔드포인트'의 한자 입력 계약 요약
          │     RankerEngine            → 최종 점수 = aesthetic * 0.7 + harmony * 0.3
          │                               순위 = `RankerEngine.RankOrder`(2026-12-01 K4): 앞 줄(`IsFrontTier` — 실명 = 출생 통계 10명 이상(`RealNameMinBirths`), 또는 사용자가 청한
          │                               갈래의 후보: 이중 이름 음역(`EnglishEquivalent`)·부모 기반(`NamingModel`) — 이 두 갈래는 결정표 K4 '실명 여부' 밖의 확장) 먼저, 그 안은
          │                               종합 → 미학 점수 → 들어온 순서. 거르지 않는다(앞 줄이 10개 미만이면 실명 아닌 이름도 상위 10), 카드 점수는 그대로라 뒤 줄 점수가 더 높을 수 있다.
          │                               상위 10 은 그 목록에 같은 끝 음절 2개까지(2026-12-11 사용자 결정 — `SpreadLastSyllable`, 공용 `Utils/SyllableSpread`)를 걸고 자른다: 셋째부터 뒤로 미룬다(순서만).
          │                               탭 1위가 될 이름과 목록 첫째는 먼저 세어 밀지 않고 새로 든 이름이 탭 1위를 가져가지도 않으며(`SpreadKeepingLead` — 그 이름은 11위로), 청한 후보(키워드 한자·음역·부모 기반 — `IsRequested`)는 세기만 하고 밀지 않으며(합치면 셋이 될 수 있다),
          │                               미룬 실명도 실명 아닌 지은 이름보다 앞이다(K4). 키워드 요청은 상위 10 안을 앞 줄 → 미루지 않은 이름 → 점수로 다시 세운다. POST /recommendations 도 받는다.
          │                               100날짜 격자(2019~2025 고른 100날짜 × 성 13 × 성별 3 × 톤 3 = 11,700호출)에서 셋 이상 5,015(42.9%) → 0, 상위 10 평균 85.30 → 85.22점
          │                               SmartRecommendationService 는 그 위에 반대 성별 노트(GenderNote) 있는 이름을 탭 아래로(안정 정렬), 1위 = Top Pick, 2~3위는 요청 성별 출생 100명 이상 먼저(아래 TopPick 절 —
          │                               /smart 만, POST /recommendations 직접 호출에는 걸지 않는다)
          │     ExplanationEngine       → 추천 이유 3줄 생성
          │     RarityScoringEngine     → 희귀도/독창성 점수
          │
          ├── 변형 엔진 (특수 작명)
          │     ParentBasedNamingEngine → 부모 이름 기반 (음운/의미 계승, 가족 서사) — 이름은 늘 2음절(2026-10-28 개편)
          │                               방식 = 중립 코드 + 사용자 라벨(`ParentNamingModels` — family-meaning 부모 이름 뜻 잇기·parent-initials·
          │                               parent-syllables·shared-syllable·mother-initial(어머니 이름 없으면 father-initial)·mother-surname·
          │                               mother-sound·keyword-meaning/keyword-sound·surname-meaning, 예비 경로 전용 father-/mother-syllable).
          │                               NameType = 방식의 계승 꼴(음운중심·의미중심·서사중심),
          │                               태그·칩은 라벨만 — 옛 값은 실존 인물로 보일 수 있는 사람 이름 꼴(…모델)이라 라벨에 실존 인물 이름을 쓰지 말 것.
          │                               DB Candidate.NamingModel 에 새 코드 저장, 옛 행은 GET 이 `ParentNamingModels.Normalize` 로 읽는다(옛 '신해솜모델'은
          │                               키워드·성씨 자동이 같은 값이라 코드·라벨 null)
          │                               '한 글자' = 실명 통계 짝 글자(`RealNamePartners` — NameCounts 20명 이상, 유행 이름 뒤·톤 맞는 짝 앞·빈도 구간
          │                               [100, 2500) 먼저, 짝 음절의 보이는 한자(Select 용신 없음) 성별·톤이 반대면 뺌). 옛 원천은 사전 삽입 순서 앞 5·10·15자.
          │                               공통 품질 거르기 `ParentBasedNamingEngine.QualityRejectReason`(2음절·첫 글자 ≠ 아이 성의 어느 음절(복성은 두 음절 —
          │                               제갈제윤·남궁남윤)·반복·부모 이름/전체 이름·공용 금칙 3종(성 경계 금칙 포함, 성 글자만의 금칙 제외)·AestheticEngine 부정 음절·
          │                               성+이름 부정 패턴(성 하나의 감점 초과분)·엔진 낱말 이름 표 `WordLikeRealNames`(10개 — 환희·우리·승리·하라·영광·영웅·은총·이환·동해·신비,
          │                               실명 350명 넘는 소망형·낱말 이름. 나머지 30개(서민·장군·천하 …)는 2026-12-01 공용 '낱말로 먼저 읽히는 말' 줄로 옮겼다)·
          │                               공용 생성 낱말 표(`NamingPrinciples.WordNameRejectReason` — 원형·두음 꼴)·성 경계·성명 전체 손 표(`SurnameWordRejectReason` — 김정은·노 + 예X)·
          │                               끝 음절 '자'(영자·경자·정자 — 옛 세대 '-자' 꼴)·HasUsableHanja) — RecommendationService 가 standard 랭킹에
          │                               합칠 때도 쓴다(웹 /search 는 합류를 끈 상태 — 알려진 이슈).
          │                               성별을 고른 요청에서 반대 성별로 기우는 실명(`NamingPrinciples.GenderLeanLabel` — standard 탭 GenderNote 와 같은 판정)은
          │                               본 목록에 넣지 않고 마지막 예비 목록으로만(설명 끝에 '· 주로 여자 이름'). 부모 이름 글자 조합(family-meaning·
          │                               parent-initials·parent-syllables)은 실명만. '첫 번째 후보' = 두 글자 모두 부모 이름에서 온 실명 중 유행 아닌·빈도 높은 것
          │                               (없으면 부모 글자 + 짝 글자). 목록 순서(안정 정렬): 유행 이름(IsTrendyName — 부모 첫 글자 잇기 '민서')은 뒤로, 아이 성 메아리
          │                               (끝 음절 = 외자 성 '유 + 진유', 첫 음절 = 성의 두음 꼴 '이 + 리윤'·'임 + 림X')는 맨 뒤로.
          │                               5개 미만이면 예비 경로 차례로: ① 부모 이름 모든 글자 + 짝 글자(앞·뒤) ② 비실명 부모 글자 조합(반대 성별로 읽히는 조각은 ④로)
          │                               ⑤ 키워드가 있으면 키워드 뜻 한자 음절 모두 + 키워드 어간 음절 소리에 짝 글자(자리마다 6개), 그래도 모자라면 같은 찾기를 성별 검사
          │                               없이(성별 안내) — 키워드와 무관한 성씨 뜻보다 먼저 ③ 성씨 뜻 잇기 ④ 반대 성별 실명(성별 검사만 완화).
          │                               어머니 성씨 방식은 어머니 성이 복성이거나 아이 성과 같으면 건너뜀.
          │                               성씨 자동(surname-meaning)은 부모 이름·키워드가 모두 없을 때(API 전용)와 예비 경로 ③.
          │                               키워드·성씨 뜻은 훈의 낱말 일치 + 뜻 갈래 표(`SenseHanja` 검수 글자만·`SenseExcluded` — '신의 손'의 履 '신 리'·賓 '손 빈',
          │                               '달'의 懸·注·甘, 石 '돌'의 廻 같은 동음이의 훈), 훈이 '… 이름'인 조각 제외, 인명 빈출·Core 글자만(낯선 글자로 메우지 않음).
          │                               짝 글자는 설명에 소리만 인용하고 짝 글자를 더한 후보의 Hanja 는 null. 키워드 뜻 한자의 약자(weak — 뜻 갈래 표 글자 밖)는 한자를 보이는 두 자 카드에 쓰지 않고 짝 글자 경로로만.
          │                               family-meaning 음절 한자 = 요청 출생일·시각·성별의 용신 배정(`HanjaSelector.Select` — /evaluate 의 AssignedHanja 와 같다,
          │                               생성자에 ISajuCalculationService·IYongshinCalculationService(선택 인자 — 2인자 생성은 용신 없이), 인터페이스에 `TimeSpan? birthTime`).
          │                               성 칸이 빈 전체 이름('김민수')을 나누는 것은
          │                               SmartRecommendationService(옛 /search 꼴 방어 — `Utils/ParentNameSplit`, 프런트 splitParentName 과 같은 규칙)뿐, 엔진은 나누지 않는다
          │                               (생성은 그대로 — 한울림 보호. 성 칸이 빈 3자 이상 이름은 나눈 이름 부분·성 + 이름을 거르기 목록에만 더해 '민수'·'박 + 지훈'을 막는다)
          │     TwinNameEngine          → 쌍둥이 (공유글자/공유의미/공유톤 세트) — 2026-12-01 이름 품질 묶음 K1~K3 로 다시 짬:
          │                               세트 이름 = 실명 짝(출생 통계 20명 이상 2음절, `RealNamePool` 6,314명) + 공용 관문(IsTrendyName + CompletedNameRejectReason, (성, 성별) 캐시).
          │                               배정 한자(`HanjaSelector.Select` — ScoringService 와 같은 용신 배정)가 없거나 쓸 수 없는 글자이거나 요청 성별과 반대인 음절이 든 이름은 뺀다 —
          │                               시각 없음 + 그날 하루 모든 시각(15분 간격)의 용신 조합 전부에서. 톤 요청은 이름을 빼지 않고 점수(배정 한자 개인화의 톤 몫)와
          │                               반대 톤 세트를 만들지 않는 데만 쓴다(옛 반대 톤 제외는 김·2025-03-02 남·부드러움 후보 4,205 → 1,498 — 도현·건희가 빠졌다).
          │                               이름 점수(0~1)의 36%가 성씨 쪽(EvalSurnameFlow·성 ↔ 첫 음절 음령오행·초성 겹침) — 성씨마다 다시 매기고 모든 정렬 끝이 Ordinal(결정적).
          │                               공유의미('자연'·'덕목')·공유톤('부드러운 톤'·'강한 톤')은 세트 모든 이름·음절의 **보이는 훈**(GlossForReading 에서 독음을 뗀 것 — 카드
          │                               이유 줄 '한자 뜻'과 같다)이 그 테마의 훈 표(`MeaningThemeHuns`·`ToneThemeHuns` — 이 작업에서 배정 훈 691가지·사전의 같은 훈 글자를 읽고 고른 표,
          │                               사람 검수 표 아님)에 그대로 있을 때만, 위의 모든 용신 조합에서 — 동형이의 훈(甘 '달'·旋 '돌'·可 '옳을')은 `ThemeHunOnly` 글자만.
          │                               사전 갈래 칸(Category·TonePref)은 분류기 값이라 보지 않는다('개념' 갈래는 표가 없어 세트 없음 — 12/01 덤프 357호출: 공유의미 550세트 · 공유톤 0).
          │                               공유글자 첫 4·끝 4·의미 5·톤마다 1 상한, 그래도 10세트가 안 차면 남은 공유글자로 채운다(FillSets), 한 이름 두 세트까지, 조화도 55 미만은 내지 않음
          │     DualNameEngine          → 영어+한자 이중 이름 (영한 음역 지도 data/english_korean_names.json → 음절마다 한자 배정)
          │                               ⚠️ 2026-10-28 안 1a: 대표 한자 = 같은 (이름, 출생일, 출생 시각, 성별)의 /evaluate 배정 — 요청마다 용신을 한 번 계산해
          │                               `HanjaSelector.Select`(1순위 용신·희신·기신, 사주 실패 시 용신 없이 — HarmonyEngine 과 같다). 뜻 = 음절마다 `GlossForReading`
          │                               ' + ' 연결. 생성자에 ISajuCalculationService·IYongshinCalculationService, 인터페이스에 `TimeSpan? birthTime`(세 호출부가 넘김)
          │                               2026-12-02 0개 까닭(사용자 결정): 영어 이름을 넣었는데 0개면 /dual-name 이 까닭을 사실대로 알린다 — 요청 `includeEmptyReason: true` 에만
          │                               응답이 `DualNameResponseDto`({candidates, emptyReason}), 칸이 없으면 옛 꼴(배열 — dump-gen·옛 화면 그대로, 새 화면은 배열을 받으면
          │                               예전 문장). 까닭 = `DualNameEngine.ExplainEmptyResult`(not-in-map 지도에 없는 이름 · no-usable-transliteration 한글 표기마다
          │                               `TransliterationRejectReason` — no-hanja 쓸 한자 없는 음절·too-short 한 음절·forbidden-word·not-hangul). 그 함수가 `CreateCandidate` 의
          │                               관문이라 지어낸 까닭이 없고, 성별·출생일과 무관하다(`DualNameEmptyReason1202Tests` — 지도 전수 × 성별 × 출생일·시각). 문장은 프런트
          │                               `lib/dual-name-empty.ts`(Daniel '‘다니엘’인데, ‘엘’ 음절에는 이름에 쓸 만한 인명용 한자가 없어 …', 모르는 까닭이면 예전 문장)
          │                               2026-12-14: 넣은 영어 이름은 앞뒤 공백을 떼고 공백뿐이면 넣지 않은 것(기본 목록)으로 본다 — `DualNameEngine.CleanEnglishName` 하나를 엔진·ExplainEmptyResult·
          │                               컨트롤러·RecommendationService(standard 랭킹에 합치는 곳)가 함께 쓴다(옛 코드는 ' Noah' 를 지도에서 못 찾아 0개, 공백뿐이면 기본 목록을 standard 에 합칠 뻔했다)
          │     RareSurnameEngine       → 희귀 성씨/복성 최적화
          │     RequiredCharEngine      → 필수 글자 포함
          │     PureKoreanNameEngine    → 순우리말 이름
          │     ThreeSyllableEngine     → 3글자 이름
          │     CreativeNamingEngine    → 창작/창의 작명 — 옛 세대 이름(`GenerationNameData.IsOldGenerationName` — 표의 유행 끝 1990 이하, 시대 무관 이름 제외:
          │                               영희·영수·상수·은주)은 거르지 않고 선별·표시 순서 맨 뒤로(2026-12-01 K6 — 12/01 덤프 창의 줄 421 → 0, 영희 최고 1위였다)
          │     NameReversalEngine      → 뒤집기/변형 이름
          │
          │  ※ 상호 엔진은 이 파이프라인에 들어오지 않는다 (아래 별도 항목)
          │
          └── 분석/평가 서비스
                NameAnalysisService     → 이름 평가 (한자/사주/음령오행)
                NameEvaluationService   → 상세 평가 (Aesthetic·Harmony Breakdown)
                SajuCalculationService  → 사주 4기둥 계산 (2026-11 계산 버그 B1~B5 수정 — '알려진 이슈'의 사주 계산 기록)
                SajuElementsService     → 부족한 오행 찾기(/ohaeng, 2026-11-25) — 원국·오행 개수·용신 + 오행별 이름 한자 예(`ElementHanjaPicker`, 오행마다 12자까지).
                                          원국·용신 → DTO 는 `SajuDtoMapper`(/name-analysis 와 같은 함수)
                YongshinCalculationService → 용신 분석 (억부법 + 조후법)
```

### 서버 묶음 BE-1~6 (2026-11-27 — 버그 목록 서버 32건 + 사용자 결정 8건 '추천대로')

목록은 저장소 밖 tmp/handoff-2026-11-26/research/버그목록-1127.md, 커밋 메시지에 항목 이름(slug)과 잰 값이 있다. 아래는 앞으로 지킬 계약만.

- **입력 검사(서버)**: 성·이름은 `Application/Engines/Utils/NameInput.cs`(프런트 `lib/name-input.ts` 와 같은 규칙·같은 문장 — NFC·앞뒤 공백·낱자모·가운데 공백·한글 음절·길이,
  /rare-surname·/parent-based 두 글자 성씨는 복성 목록). 다듬은 값을 request 에 다시 넣는다. /evaluate 는 한자를 정하지 않은 요청도 컨트롤러가 검사한다(code 없는 `{error}` 400 —
  한자를 정한 요청은 위 한자 입력 계약의 `name_not_hangul` 그대로). /smart 의 부모 칸은 /search 가 성 포함 한 칸이라 성 쪽 문제도 '아버지 이름은 …' 문장.
  생년월일·출생 시각은 `BirthInput`(엄격 yyyy-MM-dd·HH:mm[:ss] 00:00~23:59, 범위 1900-01-01 ~ 오늘(KST) + 1년 — /saju/elements 만 오늘까지). 형식이 틀리면 400(옛 '25:00' 무시·'5' = 5일 없음).
  서버 코드에 `DateTime/TimeSpan.TryParse·Parse` 가 다시 들어오면 `BirthInputTests.ServerCode_HasNoLooseDateOrTimeParse` 가 실패한다
- **오류 규칙**: `InputValidationException`(ArgumentException 파생 — 서비스가 직접 막는 입력 오류)만 400 + 문구, 그 밖의 예외는 500 고정 문구 + LogError(응답에 예외 문구 없음).
  사용량(`TrackAsync`)은 결과를 만든 요청만(Ok 바로 앞). /smart 엔진 한 갈래 실패는 부분 결과 + '스마트 추천 카테고리 실패' LogError(카테고리 이름) — 희귀 성씨 분석(rare-surname)도 2026-12-14 부터 같은 `RunSafeAsync` 안이다
  (옛 코드는 밖에서 불러 그 엔진 하나가 실패하면 /smart 전체가 500 — `Fix1214BackendTests.Smart_RareSurnameEngineFailure_OnlyThatTabMissing_Logged`)
- **API 표면**: 피드백 엔드포인트 셋은 내렸다(저장소·DTO 는 남김). Swagger 는 Development 에서만(운영 /swagger 404). 리미터 `expensive` = IP당 미끄럼 창 분 20회 + 동시 4(줄 4 — 넘으면 429),
  시간 창 없음(더할지는 운영자 결정). Permissions-Policy 에 폐지된 interest-cohort 없음
- **미학(AestheticEngine)**: 부정 연상 비교는 모두 Ordinal. 한 음절 목록(high·medium·조합·동음·형태소)은 이름 부분에만, 성 + 이름 경계는 실제 낱말(성+이름 낱말 표·부정 용언·구)일 때만
  (규칙이 지어 낸 형태소 꼴은 이름 안에서만 — 허은·허다·추인 감점 없음). 성 + 첫 글자 접두 표는 이름이 그 낱말을 실제로 이룰 때만(이상한·박하다·최하위 — 박하늘·이상현 감점 없음), 20점.
  부정 연상은 한 번에 모아 겹친 자리는 가장 큰 값 하나, 합계 상한 50, 센 항목마다 노트('부정 연상 감점 — …'). `scripts/negative_phonetic_patterns.json` v3.0 — 흔한 음절
  도·병·곤·약·살·탐·탈은 한 음절 목록에서 빼고 낱말(도둑·병자·곤란·살인)로만. 생활어 충돌 감점은 이름이 그 낱말과 같거나 두 글자 이상 낱말을 품을 때만.
  `SurnameBonus`(복성·희귀 성씨 리듬 보정 — 행 + 노트, 행 합 = 총점), `RhythmMax`(2음절 18·3음절 20·외자 12)·`MeaningMax`(중립 9·톤 10) — 결정 B: 점수는 그대로, 막대 눈금만
  (/evaluate·/name 카드, /name 데이터 sc 의 rm·mm). 세대 판정 `GenerationNameData.DataEndYear` 2025·`LateTolerance` 5 — 표를 새 통계로 고치면 DataEndYear 도 올린다
- **조화(HarmonyEngine)**: 수리 15 는 통용 원형이정 네 격 `HarmonyEngine.SuriSagyeok` — 원격 = 이름 글자 합, 형격 = 성 + 첫 글자, 이격 = 성 + 첫 글자 뒤의 글자(외자는 성만), 정격 = 성 + 이름 전체
  (81수리 길흉 표·배점은 그대로, /method·/evaluate 설명 글도 같은 정의 — `tests/fix1127-harmony.test.mjs`). 원국은 배정 단계의 것을 자원오행 보완에 그대로 쓰고, 없으면 기본값 15 + 노트
- **결과지 풀이(2026-12-08 — 인계 §3 5번, 11/26 PDF 진단 (2))**: /evaluate 응답 `aesthetic.explain`·`harmony.explain` 이 표의 행마다 '왜 이 점수인지' 한두 문장을 준다
  (`Application/Engines/Utils/ScoreExplain.cs` — 미학 발음·리듬·음절·세대 중립·의미·톤·감점, 조화 자원오행 보완·획수 조화·음양·발음오행·수리. 성별 보너스·성씨 리듬 보정은 노트가 같은 말).
  문장은 엔진이 점수를 매기며 본 값(받침·음절 경계 `KoreanUtils.RhythmBoundaries` — EvaluateRhythm 이 같은 목록을 더한다 · 흔한 이름 단계 · 오행 가감 · 획수 합 · 이음 점수 · 수리 분류 합)을 받아 쓰고
  점수를 다시 매기지 않는다 — **점수 산식은 바뀌지 않았다**(전체 테스트·HarmonyAutoPathPin·NameSeo 대조 통과). 숫자를 적는 문장은 그 행 점수와 같아야 한다 — `Tests/ScoreExplain1208Tests`
  가 이름 격자(외자~4음절·한자 없는 음절·유행·옛 세대·출생일 3·성별 3)에서 문장의 숫자를 배점표로 다시 셈해 대조한다. 산식을 바꾸면 ScoreExplain 문장도 함께 고칠 것.
  2026-12-14: 획수 조화 문장은 0.75 를 곱한 까닭의 자리를 가른다 — 합에 든 두 글자가 모두 획수를 알면 '셋째 글자 이후에 …'(옛 문장은 '획수를 모르는 글자가 있어'와 '셋째 글자부터는 세지 않아요'가 함께 나와 어긋났다),
  사용자가 비운 칸(한자 입력 '-')은 노트처럼 '한자를 두지 않은 음절이 있어'·''윤' 5획(한자를 두지 않아 5획으로 셈)'(HarmonyEngine 이 picks 로 칸마다 넘긴다 — 지정 없는 요청은 옛 문장 그대로).
  음양 문장의 조사는 `KoreanUtils.EuroRoAfterNumber`(陽 2로·陽 3으로 — 옛 '陽 2으로'). 회귀 `Tests/Fix1214BackendTests.cs`.
  출생일이 없으면 조화 문장도 없다(조화를 매기지 않는다). 화면은 막대 아래 줄 전체 폭(`ScoreBar` detail — 인쇄에도 찍힌다), 키 대조 `frontend/tests/score-explain-1208.test.mjs`.
  문구: 길흉 단정·사람 검수 주장 없음, 기준은 '이 사이트'의 것(81수리는 분류 이름 '길한 수·피하는 수'만)
- **설명(ExplanationEngine)**: 발음 줄은 미학 발음 항목 'p/30'(옛 '발음 N점' = 미학 총점), 음령오행 강점·참고는 성 + 이름 사슬의 정방향 상생·상극만(`KoreanUtils.GetEumryeongRelation` — 조화 점수와 공용),
  사슬의 시작은 `KoreanUtils.EumryeongChain(성, 이름)` 하나가 정한다 — 복성은 성씨 끝 글자 + 이름(2026-12-08 결정 10-2 — 성씨 두 글자 사이는 사용자가 바꿀 수 없다. 조화 발음오행 25점과 설명 줄·ScoreExplain 이 함께 쓴다.
  /evaluate 복성 종합 −2 ~ +3, 외자 성은 그대로),
  리듬 '(최적)'은 그 음절 수의 최고점일 때만, 희소성 '유니크 10점 — 아주 흔한 이름'.
  유니크 점수(`RarityScoringEngine`)는 손 목록 점수와 출생 통계 구간(`BirthBands` — 3,000명 이상 30 · 1,000명 이상 50 · 300명 이상 65) 가운데 **낮은 쪽**이다(2026-12-15 — 옛 점수는 1,000명 이상 이름 836개 중 273개를
  '흔치 않은 조합'이라 했다: 유주 9,897명 90점). 통계는 2019년까지라 올리는 데는 쓰지 않는다. 이 점수는 종합·순위에 들어가지 않는다.
  '성씨 연결' 문장은 `ExplanationEngine.JudgeSurnameLink`(소리가 바뀌는지는 희귀 성씨의 `JointRule` 표) — 이름 첫소리가 된소리로 바뀔 때만 '딱딱', 첫소리가 바뀌면 '자연'이라 하지 않고, 받침이 넘어갈 때만 '성씨 연음'.
  세대 중립 풀이의 음절 문장은 손 목록 기준이라고 말한다('실제 이름에 덜 쓰이는'·'보기 드문'을 쓰지 않는다 — 목록은 실명 통계가 아니다). /analysis 강점·약점은 '미학 점수가 …'(미학 총점을 '발음과 리듬' 평으로 쓰지 않는다), 대표 오행은 최댓값이 하나일 때만.
  /evaluate '참고할 점'(BuildCautions, 2026-12-01)은 미학 표와 같은 판정을 싣는다 — 부정 연상은 `AestheticEngine.EvaluateNegativePatterns` 가 센 항목의 노트를
  '부정 연상 감점 — ' → '부정 연상 — '로(김망호 '이름의 '망' 음절(… 연상)'·허해진 '성씨+이름이 '허해진'으로 읽힘'). 성 경계 항목은 위 줄(성+이름 낱말 표 — `MorphemeAnalyzer` 의 이상한·박하다)이
  같은 자리를 말한 것만 뺀다(그 표 밖의 부정 용언·구 — 허해진·추해진 — 는 싣는다). 생활어 충돌은 `AestheticEngine.CommonWordCollisionOf`(감점과 같은 목록) 낱말로('생활어 충돌 — 이름이 낱말 '사과'와 같음').
  같은 판정이라 미학 표의 거짓 양성도 옮는다 — 희망·소망(望)의 ''망' 음절(망하다 연상)'(성 김·실명 10명 이상 8,652명 중 이 둘, 미학 감점은 전부터 — 바꾸려면 미학 표를 고치고 /name 재생성).
  한자 뜻 줄(추천 근거 '한자 뜻 — …'·강점·MeaningNote)은 음절마다 '한자(독음, 그 독음의 훈)'만 — 옛 꼬리 '— 자연 + 덕목 카테고리 조합'은 자동 분류가 사실과 달라(津 '나루' = 덕목) 뺐다(2026-12-01).
- **생성 경로 공용 관문**(2026-11-27 BE-4, 2026-12-01 이름 품질 묶음 gate 갈래 — 쓰는 곳은 코드 호출부 그대로이니 호출부를 바꾸면 이 줄도 고칠 것):
  ① `NamingPrinciples.SurnameRejectReason` — 성과 같은 첫 글자(복성은 두 음절), 금칙어 이름 안 + 성·이름 경계 `ForbiddenWordData.ForbiddenAcrossSurname`(표기 + 받침 연음 소리 `KoreanUtils.Liaison` — 박애새 [바개새]·제갈애진 [제가래진]·
  김우식 [기무식], 2026-12-08 결정 9-3. 소리에서는 성 경계에 걸친 자리와 성 받침이 넘어가 이름 첫 음절에서 시작한 자리만 센다. 새로 막히는 실명 조합 61. 받아들인 대가: 우식(74명)이 ㅁ 받침 성 8개와 빠지고,
  필수 글자 제갈 + '애'(첫 글자)는 0개 — 격자 89성 × 독음 489 전수에서 새로 0개가 된 유일한 경우), 성 경계·성명 전체 손 표
  (`SurnameWordRejectReason` ← `Data/SurnameBoundaryData` — 성명 완전 일치·성명 전체 낱말·세 글자 이상 이름의 알려진 성명 앞부분·성 경계 쌍 순서). 쓰는 곳: 기본 추천(외자·3음절 경로)·순우리말 사전·3글자 큐레이션·창의(실명 풀·낱말 패턴), 그리고 ②·③ 안.
  ② `CommonRejectReason` = ① + 두음 자모 규칙 `ViolatesInitialDueum/ApplyInitialDueum`, 생활어 충돌, 낱말 이름 `WordNameRejectReason`(부정 동음 + 생성 전용 낱말 표, 원형과 두음 꼴 둘 다 —
  두음 꼴은 원형이 실명(출생 10명 이상 — `IsRealNameForDueumWordForm`)이 아닐 때만 본다: 로하 1,530·리하 1,165·리유 264·로원 134명은 노하·이하·이유·노원으로 읽지 않고 련민(0명) → 연민은 막는다.
  필수 글자에서 고른 첫 음절에도 같은 규칙이고, 필수 글자 엔진의 앞 거르기 `IsExcludedName` 도 같다 — 2026-12-01 반박 검토, 표 낱말의 두음 역꼴 실명은 `DueumReverseForms_OfTableWords_RealNamesPass` 가 지킨다),
  끝 '-자'·'-숙'(`HasOldGenerationLastSyllable` — '-철'·'-순'은 지금도 쓰여 거르지 않는다). 쓰는 곳: 기본 추천(NamePool — 성별을 넘기지 않는다)·3글자 조합 폴백.
  ③ `CompletedNameRejectReason` = ② + 어색한 짝 음절 + 요청 성별과 반대로 뚜렷이 기우는 이름 `GenderLeanLabel`. 쓰는 곳: 쌍둥이·필수 글자·희귀 성씨.
  ②·③ 밖에서 따로 거는 곳(사전·실명·음역에서 고르는 엔진 — ③을 통째로 걸면 두음 규칙이 ㄹ 첫소리 실명 라연·리윤을, 어색 음절·생활어 규칙이 낱말 패턴 하늘·한빛을 지운다):
  창의 = ① + `WordNameRejectReason`. 이중 이름 = 영어 이름을 넣지 않은 기본 목록만 `DualNameEngine.DefaultListRejectReason`(낱말 표·부정 동음은 원형만 — 음역은 두음이 없다(로사 ↛ 노사),
  '조지' 음역 예외, `ChosenNameSurnameRejectReason` = ① 에서 이름 안 한 글자 금칙어만 뺀 것(소피아·피터 — 성과 같은 첫 글자는 2026-12-11 부터 본다: 이 + 이안), 끝 '-자'(로자), 출생 통계 20명 이상 이름의 반대 성별(남아 해리)) —
  사용자가 넣은 영어 이름은 거르지 않는다(Mia → 미아 그대로, 주의 줄은 DTO·화면 칸이 없어 아직 없음). 부모 기반 = `QualityRejectReason` 이 `WordNameRejectReason`·`SurnameWordRejectReason`(요청 성별)을
  부르고 엔진 표 `WordLikeRealNames`(흔한 실명 10개)를 더 본다. 3글자 큐레이션 = ① + 낱말 표·부정 동음(`ThreeSyllableEngine.WordNameReason`, 원형·두음 꼴 — 지금 데이터로는 걸리는 것이 없다), 3글자 조합 폴백 = ② + `FallbackRejectReason`(두 음절 창 낱말·'-요' 끝·성 + 실명 꼴(2026-12-02)·반대 성별·보라빛 + 2026-12-14 넷째 판: 이름째 표 `FallbackExcludedNames`·순우리말 조각 + 용·호·형·중·실명 + 용·형·놀림 끝 '-충'·[똥]·[년] — 자세히는 3글자 절). 순우리말 = ① + 부정 동음·생성 전용 낱말 표(원형과 첫 음절 두음 꼴) + 출생 20명 이상 2음절 실명의 `LeansOppositeGender`, 그 앞에서 overrides exclude 런타임 제외(`PureKoreanNameEngine.RejectReason`).
  필수 글자에서 사용자가 고른 자리(fixedIndex)는 두음·'-자'/'-숙'·어색함·그 음절이 앞부분인 성 경계(이 + 별 '이별' — 이름 **첫** 음절을 고른 경우만)를 보지 않는다.
  끝 음절을 고르면 성 경계를 그대로 본다 — 앞부분이 두 음절인 쌍(황보 + 진우·진아·진영, 변·빈 + 솔이)에서 그 소리를 만드는 첫 음절은 엔진이 고른 글자다(2026-12-11 반박 검토 — 황보 + '우' 끝 자리의 진우가 무관 3위였다). 성명 전체 표는 그래도 막는다(이 + '호'를 골라도 이호선 하나만 빠진다).
  그 음절 하나가 한 글자 금칙어인 것은 **화·병이 든 실명(출생 10명 이상)일 때만** 보지 않는다(`NamingPrinciples.ForbiddenExemptIndex` — 규칙은 여기 한 곳, 필수 글자 엔진의 앞 거르기 `IsExcludedName` 도
  같은 함수. 2026-12-01 required.Q1). 면제 음절 = 공용 금칙어의 한 글자 낱말 가운데 첫·끝 어느 자리든 출생 300건 이상(`IsExemptForbiddenSyllable` — 지금 화·병뿐, 년·개·피·침·독은 아니다).
  결정표 문구('고른 자리 한 글자 매칭만 건너뛴다')보다 좁혔다 — 음절만으로 풀면 화 68·병 88개의 실명 아닌 조합(화재·노화·지병·병원·해병)이 나왔다. 그래서 병·炳 끝 자리 + 여아는 0개
  (끝 '병' 실명은 남자 이름 준병 하나)이고 年 끝 자리도 0개 그대로다(**사용자 확인 대기** — 결정표 검증 기준 '화·병·炳 결과 > 0'은 '화 0개 없음 · 병/炳 끝 + 여아 0개'로 읽는다)
  표: 생성 전용 낱말 `ForbiddenWordData.GeneratedEverydayNouns`(중립 — 실명 10명 미만만, `GeneratedEverydayNouns_AllUnderTenRealNames` 가 고정)·`GeneratedNegativeOrKinshipWords`(부정·놀림·친족 —
  실명 무관, 맨 끝 '낱말로 먼저 읽히는 말' 줄 = 실명 10~350명: 우선·인재·주선·원주 …, 부모 엔진에서 옮긴 서민·보석·성경 …, 필수 글자의 실명 먼저 순서·화·병 면제 뒤 1~10위에 새로 오른
  낱말 실명 — 부정 정부·병기·애미·산아 등 12, 낱말 먼저 영화·진화·누가·하다·문자·건강 등 84, required 반박 검토). 줄 주석이 한자·뜻(·실명 수)이다.
  여섯 갈래를 합친 뒤 dump-gen 전 격자를 엔진별로 다시 훑어(+ 항목별 반박) 중립 1,017(실명 0)·부정 131·낱말로 먼저 읽히는 말 175 를 더 넣었다(가결·가상·강의·이상·경우 —
  필수 글자 짝 음절이 만든 한자어가 대부분. 1단계에서 이름으로 남긴 강연·동기·미리·보정·수비·해일·형식·종형은 다시 넣지 않음). 새 낱말 이름이 보이면 같은 절차로 덤프를 다시 훑는다.
  2026-12-02 사용자 결정('추천대로')으로 부정 표에 유린(蹂躪 — 실명 408, 부정 낱말은 실명 수와 무관: 유아 398·영아 284 선례)을 더했다 — 12/01 덤프 145줄(창의 66·필수 글자 72·standard 5·희귀 성씨 2)과
  두음 꼴 류린(실명 10명 미만) 18줄이 0. 기본 추천 풀은 다양성 캡(첫·둘째 글자마다 3)이 한 칸씩 밀려 /smart standard 85호출의 상위 10 이 바뀐다(김·여·2026-01-20 풀: 유린 → 유지 진입 → 지 칸이 차서 원지 밖·원린 진입 — 원지 52·유정 28호출 빠짐).
  필수 글자 유·류·柳 첫·린 끝·any 66호출은 50개 미만 목록이라 한 줄씩 줄었다(빈 결과 150 그대로). 회귀 `Tests/NameQualityTables1202Tests.cs`.
  2026-12-08 덤프 재심사로 유린 줄 뒤에 애새('애새끼' 앞부분, 실명 10명 미만 — 덤프 24줄 → 0)를, 2026-12-11 음호(陰戶)·수마·우랑(출생 통계에 없음 — 필수 글자 72줄 → 0)을 더했다. 같은 재심사의 성 경계·성명·악명 인물 추가와 합쳐 대상 88줄(상위 10 54) → 0,
  바뀐 줄 1,239(상위 10 200 — 대부분 목록이 한 칸씩 당겨진 몫), 같은 성명의 점수 변화 0. 회귀 `Tests/NameQualityGate1201Tests.cs`(개수·손 사례 26)
  출생 10~19명 이름은 엔진이 짝을 고른 경우 이름 자체 통계로 성별을 본다(`LeansOppositeGender` — (f+2)/(n+4), 사용자가 끝 음절을 고르면 11/27 짝 음절 원칙 그대로).
  /evaluate '참고할 점'은 막지 않는 성 경계(`SurnameBoundaryCautions`)를 '성 경계 — 성씨와 이어 읽으면 'X'(으)로 들릴 수 있음' 한 줄로 싣는다(ExplanationEngine.BuildCautions).
  `SurnameBoundaryData`: 막는 (성, 이름 앞부분) 83쌍(노 + 예X '노예'·복성 가운데 경계 황보 + 지X '보지'·독고 + 인X '고인' — 탁 + 한X '탁한'은 있고 탁 + 하X 는 막지 않는다(2026-12-02 확인), 추 + 하X '추하'는 막는다(2026-12-08 결정 9-1 — 강도 차이).
  2026-12-08 덤프 재심사로 성 + 기·변 + 기·사 + 기·진 + 상·임 + 신·배 + 신 +6 — 표의 '2026-12-08 재심사' 묶음 · 결정 9-3 소리 항목 10: 함 + 아 [하마]·임/심 + 오·온 [이모/시모]·황보 + 진아·진우·진영 [보지]·변/빈 + 솔이 [변소/빈소] · 2026-12-14 사용자 결정 15(nq1214 가 남긴 목록 — 피 + 바다·바람·보라·방 + 광·지 + 하철·남 + 근·변 + 덕·구 + 충·소 + 인·오 + 덕·
  마 + 누리 [마누라와 한 소리 차이 — 이 쌍만, 9-3 소리 기준은 넓히지 않는다. 성명도 넓히지 않는다 — 이원용 [≈ 이완용]은 같은 날 둘째 결정에서 두지 않았다(9-4 — 그 인물과 같은 성명만)], 그리고 중립이지만 성 + 앞부분 전체가 한 낱말·활용형·구절인 도/사 + 라온 '돌아온·살아온'·안 + 아라·배 + 채운 — R5 의 예외, 3글자 넷째 판과 같은 기준.
  반박 검토로 노 + 인·성 + 형은 주의로 내리고(중립 낱말 × 흔한 첫 음절 — 인X 90·형X 73개 이름) 차 + 가온 [≈ 차가운]은 두지 않았다(놀림이 약하고 가온 9,207명)) · 같은 날 둘째 결정('추천대로') 노 + 안X '노안'(老顔·老眼 — 공용 부정·놀림 표에 이미 있는 낱말, 3글자 한자 노 + 안호규 28위 · 3글자 50개 요청 격자 10줄(30개 보기 안 3) → 0, 안X 실명 10 × 노 ≈ 몇 명) · 같은 날 셋째 결정(review1214 '추천대로') 노 + 한X '노한'(怒한 — 탁한·추하와 같은 꼴, dump-gen 16줄(상위 10 6)·3글자 50개 격자 52줄 → 0)·경 + 솔X '경솔'(輕率 — 13줄·30줄 → 0)·
  소리 제갈 + 봄이X [제갈보미 → 갈보](BySound — 연음형만, 제갈봄나래·남궁봄이슬 그대로 · 2줄·4줄 → 0) — 83쌍, BySound 11), 성명 전체 29(박아지 [바가지]·조용희 [조용히] 포함 — 이호선·이하선·이유식·최대한·여아 요청의 남성미,
  2026-12-02 정해진 — '정하다' 관형형, 해진 697명은 다른 성·정 + 해인은 그대로, 12/01 덤프 0줄이라 예방 · 2026-12-08 강아지·송아지 — 낱말 그대로, 덤프 0줄이라 예방 ·
  2026-12-14 이태리 — 나라 이름, nq1211 규칙 3 뒤 이 + 여아·강한 톤 Top Pick 3/900 · 태리(여 1,336명)는 다른 성에서 그대로 · 같은 날 이상형·이태원 — 필수 글자 이 + 상·형·태·원 24줄(각 12) · 태원 1,999명·상형 31명은 다른 성에서 그대로 · 같은 날 둘째 결정 소형선(小型船)·소원지(所願紙) — /smart 소 6줄(상위 10 6) · 형선 99명·원지 157명은 다른 성에서 그대로, 반박 검토의 같은 기준(성명 전체가 사전 낱말) 이용원(理容院 — 필수 글자 이 + 용·원 10줄, 용원 208명 × 이 ≈ 30명이 대가)·연수원·경유지·경주용(연·경은 아주 작은 성 — 4종 6줄). 두지 않은 것: 이원용 [≈ 이완용](모음 하나 차이를 받으면 이윤용·이환용·김정원 ≈ 김정은처럼 선이 서지 않는다)·한수원·장수원·감수원·옥상유),
  성명 완전 일치 26 = 현직·전직 대통령 14(2026-12-08 결정 9-4 — 권한대행·가족·다른 정치인은 막지 않는다. 대통령이 바뀌면 이 표와 `NameQualityGate1208Tests` 목록을 함께 고칠 것) + 악명 인물 12(김정은·김정일·김일성·이완용·고유정·이영학 + 2026-12-08 정유정·조주빈·이은해·최원종·최윤종 + 2026-12-14 정남규(nq1211 규칙 3 뒤 정 + 남아·부드러움 Top Pick 3/900 — 남규 남 287명은 다른 성에서 그대로) — 사건이 먼저 떠오르는 성명만, 흔한 성명(김태현)과 다른 유명인은 막지 않는다 —
  12/08 덤프 상위 10 41줄, 조주빈은 조 + 여아 + 강한 톤 Top Pick 이었다), 세 글자 이상만 막는 성명 `KnownFullNames` 3(박나래·김건희·이건희 — 2026-12-14 사용자 결정. 두 글자 성명은 9-4 그대로 막지 않는다:
  `StartsWithKnownFullName` — 이름이 세 글자 이상이고 성 + 앞 두 글자가 이 셋이거나 성명 완전 일치 표 26(대통령·악명 인물 — 같은 날 둘째 결정)이면 막는다, 관문 사유 full-name-prefix. 박 + 나래솔·나래윤 37줄 → 0,
  박 + 정희X 는 dump-gen 0줄·3글자 50개 요청 격자 3줄(정희강·정희동 33~46위) → 0. 같은 날 둘째 결정으로 성명 전체 표의 세 글자 꼴도 막는다: `StartsWithFullNameWord`(성별 한정 항목은 그 성별만, 관문 사유 full-name-word-prefix —
  성 경계 쌍 다음이라 지 + 하철X 는 그 쌍의 사유) — 이 + 태원X·이 + 태리X·소/유 + 원지세(25·27위 — 30개 보기 안)·이 + 상형은, dump-gen 0줄·50개 격자 6줄 → 0. 세 글자 실명 대가는 잴 수 없다(출생 통계는 두 음절 이름만 — 성명 + 한 글자로 먼저 읽힌다)),
  주의만 26(허 + 영X·강 + 도X·유 + 서X·염 + 라X '염라'·엄 + 이X [어미] — 큰 성 × 흔한 첫 음절 · 2026-12-14 주/함 + 정X '주정·함정'·노 + 인X '노인'·성 + 형X '성형' — 첫 음절 실명이 많아서. 관문은 보지 않고
  `BoundaryCautionFor` 로 찾기만 한다. 카드 '참고할 점'에 싣는 일은 뜻 갈래 몫). 이름 단위 낱말 표를 성 경계에 통째로 걸지 않는다(걸면 성명 474개·흔한 실명 49개가 빠졌다).
  소리 항목은 `BoundaryWord.BySound: true`·Reading = 들리는 말(화면이 그대로 싣는다) — 관문은 BySound 를 보지 않고 앞부분 일치로 막는다. 손 표 전체를 소리에 자동으로 대지 않는다(실명 336조합이 막힌다).
  받침 + 우린 [○구린]·ㅎ 약화형(변솔하늘)은 넣지 않는다. 회귀 `Tests/NameQualityGate1208Tests.cs`·`Tests/SurnameBoundary1214Tests.cs`(2026-12-14 목록 — 손 사례·3글자·순우리말 엔진)
  음역 지도 `data/english_korean_names.json` 에서 Daniel '단열'(斷熱)·Ethan '이단'(異端)을 지웠다 — Daniel 은 다니엘('엘' 한자 없음)뿐이라 0개, Ethan 은 이든('든' 한자 없음)뿐이라 0개
  (그래서 /search·홈 Hero 영어 이름 칸 예시와 입력 오류 문장 `lib/english-name.ts` 의 '예: Daniel'·'예: Ethan'을 Noah 로 바꿨다 — `tests/fix1127-dual.test.mjs` 가 네 곳의 예시마다 후보가 있는지 본다.
  Daniel 을 넣었을 때의 '엘 음절' 안내는 2026-12-02 결정으로 넣었다 — 위 DualNameEngine 줄). 회귀 `Tests/NameQualityGate1201Tests.cs`(엔진 9종 출력 ∩ 표 = ∅ — 사용자 입력 예외, 손 사례).
  ⚠️ 프런트 `tests/fix1127-dual.test.mjs` 의 `defaultDualList` 는 이중 이름 기본 목록을 서버 자료(지도·낱말 표·성 경계 표·출생 통계 — C# 소스를 읽는다)로 다시 세는
  시뮬레이션이다(`DefaultListRejectReason` 과 같은 순서). 관문 코드를 바꾸면 그 함수와 성 김 목록 두 벌(프런트 `SERVER_KIM_DEFAULT`·백엔드 `DualDefaultList_Kim_MatchesFrontendSimulation`)을 함께 고칠 것.
  시뮬레이션은 경계 금칙어의 소리 대조(`liaison`)도 따로 쓴다 — Liaison 규칙을 바꾸면 C#·`NameQualityGate1201Tests.TestLiaison`·이 파일 세 곳을 함께. 성 경계 표 항목의 꼴이 바뀌어 정규식이 못 읽으면 개수 단언이 실패한다.
  생성 쪽 생활어 판정 `IsCollisionWithCommonWord` 는 미학 감점과 같은 규칙이고, 대신 고른 자리 밖 음절이 한 글자 생활어
  (문·무·파·책·칼·옷 — `OneSyllableCollisionWords`)이면 실명(출생 10명 이상)일 때만 통과(`HasLooseOneSyllableCommonWord` — 추문·문구·항문 차단, 정문·재무·문수·무진 통과).
  낱말 표는 생성 결과 덤프를 사람이 보고 채운 것이다 — 새 낱말 이름은 덤프(`dotnet run -- dump-gen <출력폴더>` — names.json·fullnames.json)로 다시 볼 것
- **순우리말 추천(2026-12-01 이름 품질 묶음)**: 관문은 자기 것 `PureKoreanNameEngine.RejectReason` — ① `SurnameRejectReason` + 부정 동음·생성 전용 낱말 표
  (`IsNegativeHomophoneName`·`IsGeneratedWordName`, 원형과 첫 음절 두음 꼴) + 요청 성별과 반대로 70% 이상 기우는 실명(출생 20명 이상 2음절만 `LeansOppositeGender`)이고,
  그 앞에서 `data/pure-korean-name-overrides.json` 의 exclude 14 를 런타임 제외한다(`RuntimeExcludedNames` — 사전에서는 지우지 않는다, /name pk 판정의 출발점).
  `CommonRejectReason`·`CompletedNameRejectReason`(두음 자모·생활어·끝 '-자'·어색한 짝 음절)은 부르지 않는다 — 사전 이름은 사람이 고른 고유어. 거르기 순서는
  제외·사전 성별·관문 → 톤. 사전은 이름 하나에 한 줄(280개 — 합친 뒤 관형형·어간 조각 14 를, 2026-12-02 사용자 결정으로 '낫다' 활용형 나을(출생 24명 — 12/01 덤프 순우리말 탭 496줄·최고 2위)을 더 지움,
  추천에 나올 수 있는 이름 266 = 280 − exclude 14 — /pure-korean 메타 문구(`frontend/src/app/pure-korean/layout.tsx`)·README 가 이 수를 쓰고 프런트
  `tests/fix1127-specialty-pages.test.mjs` 가 엔진 소스·overrides 를 직접 센다). genderFit = 출생 통계(20명 이상) 여성 비 0.8 이상 female·0.2 이하 male·사이 neutral
  (`PureKoreanDictionaryQualityTests` 는 반대로 70% 이상 기울면 실패 — 푸름·푸른·밝음·버들처럼 male 인데 여성 비 0.5~0.7 인 이름은 남는다), 같은 이름 두 줄을 합칠 때 톤이 갈렸으면 neutral.
  사전 뜻(Meaning — 카드·/smart 순우리말 탭이 그대로 싣는다)은 이름을 꾸미는 관형형으로 맺는다('-다'·'…처럼'으로 끝나지 않는다 — 같은 테스트, 2026-12-08 19줄 고침).
  이든·으뜸·우리·열매·나루·다올·누리·나래·보람·우람·이랑·오름·하솔·여름·노을·나린·아리·이삭 18명은 /name 대표 뜻(name-seo mean)과 같은 문장이고 테스트가 대조한다 — 나머지 사전 뜻은 /name 뜻과 다를 수 있다
  (54명 — 2026-12-08 결정 11-2 로 같은 /smart 응답에서 갈리던 우람·이랑·오름·하솔을, 2026-12-11 쌍둥이 카드가 /name 뜻을 쓰면서 새로 갈린 여름·노을·나린·아리·이삭을 맞췄다. 윤슬·다온은 쌍둥이 카드(/twin-names)와 사전 뜻이 다르지만 한 응답에 함께 나온 적이 없어 두었다). 어원(Origin) 칸은 화면에 나오지 않는다(사실 오류 이든·미래·건·찬 — 11-10 대기)
- **순우리말 순서(2026-12-11 사용자 결정 5-3)**: 점수 순서에서 같은 첫 음절·같은 끝 음절을 각각 2개까지 먼저, 셋째부터 뒤로(거르지 않는다 — 개수·점수·1위 그대로). 2음절은 **열 칸마다 새로 센다**
  (`SyllableSpread.ByPage` — 기본 화면 개수 10). 목록 전체에서 한 번만 세면 이슬비·우람찬 등 35개가 50개 요청에도 나오지 않고 30개 요청에서 옹이·거울 같은 낱말 줄이 1,664 → 3,467 로 는다(열 칸마다 1,762).
  상위 10 에 셋 이상인 호출 661/801(89성 × 성별 3 × 톤 3) → 0. 미룬 이름이 다음 칸 앞에 와 11·21위가 앞 자리보다 점수가 높을 수 있다. 10개 요청 = 20개 요청의 앞 10개
- **성별 무관 상위 3(2026-12-08 결정 6-3)**: 순우리말과 3글자 순우리말 유형은 성별 무관 요청의 1~3위에 성별 태그(여·남·중립)마다 점수 순서의 첫 후보를 하나씩 둔다
  (`Application/Engines/Utils/NoneGenderTopMix.cs` — 같은 음절 2개까지보다 먼저 건다, 점수·태그·개수·1위 그대로, 3글자는 큐레이션 묶음만). 셋이 모두 같은 첫(끝) 음절일 때만 '2개 안' 이름으로 바꾼다
  (2026-12-11 — 2음절 162·3글자 5/267호출. 처음부터 2개 안에서만 찾으면 셋이 겹치지 않는 3글자 206호출의 1~3위까지 바뀌고 남자 태그 이름 점수가 최대 18.5점 떨어진다). 전후 태그 구성은 같다
- **'담고 싶은 의미'(결정 A)**: (2026-12-28 — 낱말 10개·낱말마다 30자까지, 넘으면 400 한국어 문장 `MeaningKeywordHanja.LengthProblem`. /search 도 같은 수로 먼저 막는다. 상한이 없어 긴 글 하나가 서버를 수십 초 붙잡았다) `MeaningKeywordHanja` — 키워드 → 훈이 맞는 한자(음절마다 한 자). 기본 풀이 그 음절을 넣고, `RecommendationService` 가 HanjaPicks 로 채점해 카드 한자·뜻 줄이 키워드 한자가 되며,
  `CandidateDto/SmartNameCandidateDto.EvaluateHanja`('海*')가 '상세 보기'·저장에 실린다. `RankerEngine` 은 상위 10 에 키워드 후보를 3개까지 올린다(점수 그대로, 10위 − 10점 하한 — 2026-12-01 부터 10위는 `RankOrder`(실명 앞 줄 먼저)의 열째 줄이라 점수 10위가 아닐 수 있고, 올릴 후보도 같은 차례로 고른다. 하한보다 낮은 키워드 후보뿐이면 0장).
  /smart 한자 이름 탭의 1~3위 문턱(요청 성별 출생 100명 이상 — 결정 2-1)에는 키워드 이름도 예외가 아니다: 허·무관·2025-03-02 '바다'의 해선(남 14·여 72)은 종합 1위지만 4위에 선다.
  2026-12-11 순서 규칙 둘(같은 끝 음절 미루기·1위에서 반대 성별이 더 많은 이름 빼기)에는 예외다: 김·남아·2025-03-22 '맑음'의 1위는 영주(남 443·여 687)다. 반대 성별 노트가 있으면 청한 이름도 아래다
- **필수 글자**: 순서의 첫 열쇠는 실명 여부(**요청 성별의** 출생 10명 이상 — 성별 없음은 남녀 합, `RequiredCharEngine.RealNameMinBirths`, 2026-12-01 required.Q2 · 2026-12-08 결정 1 안 A — 성별 요청 1위가 바뀐 호출 915/6,672(묶음 전체를 합친 덤프는 925). 회귀 `RequiredCharGenderReal1209Tests`), 그 안은 점수순(안정 정렬). 거르지 않고 순서만이라 빈 결과·50개 미만 호출 수는
  그대로다. any 모드 캡 없음(자리마다 35(실명 먼저) 뒤 실명 먼저·점수순 50). 짝 음절 풀(80칸)은 `RequiredCharEngine.RankByReading` — 음절은 쓸 수 있는 글자 전체(약자 포함) 최고점으로 줄 세우고 보이는 글자만 약자를 양보한다(2026-12-01 반박 검토 — 아래 weak 절. 2026-12-11 부터 카드에 보이는 짝 글자는 아래 /evaluate 배정이고, 이 대표 글자는 배정이 빌 때의 예비다). 고른 화·병·炳 은 위 공용 관문의 면제로 실명만 나온다(옛 결과는 모든 자리·성별 0개).
  0개일 때 아는 까닭(年·撚·碾·秊 끝 자리 — 본음 '년')은 화면이 문장으로 알린다(`frontend/src/app/required-char/empty-reason.ts` 표 — `RequiredCharQuality1201Tests.FrontendTailBlockedTable_MatchesEngine`
  가 사전 전체로 대조). 실명 먼저 순서가 1위로 올린 낱말 실명(정부·누가·하다)은 생성 낱말 표가 거른다 — 실명 문턱 10 은 결정표 값이다(20 으로 올리는 안은 사용자 결정). 항렬자 독음은 `ReadingFormsOf`(烈 첫 자리 열·끝 렬/열, 來 내/래, 樂 낙/락 — 글자 칸을 함께 넣으면 그 독음이 기준), 본음이 한 글자 금칙어인
  두음 꼴(年 + 연)은 끝 자리도 넣은 꼴(`RequiredHanjaForms.TailUsesLead`). 글자 칸이 그 한자의 독음이 아니면 한국어 400(/required-char·/smart — `RequiredReadingProblem`, 독음이 하나(民)면 "글자 칸을 비우거나 '민'을 넣어 주세요", 둘 이상일 때만 '가운데 하나'). 고른 음절이 끝 자리이고 실명이 아니면 짝 음절 통계로 성별.
  **칩·뜻 계약(2026-12-08)**: 카드 칩(`HanjaOptions`) = '字(`HanjaData.GlossForReading`(훈, 그 칩이 맡은 음절))' — 필수 칩은 필수 음절, 짝 칩은 짝 음절의 독음으로 훈 한 조각
  (옛 칩은 사전 훈 통째라 다른 독음의 훈 民 '잠잘 면'·嘯 '꾸짖을 질'과 무거운 부훈 創 '다칠 창'이 찍혔다 — 상위 10 24,066줄 → 0). 필수 칩 목록(글자 모드)은
  `OrderForDisplay` 순서에서 비약자가 있으면 약자를, 그다음 기본 영역 글자가 있으면 확장 영역을 뺀다(`HanjaSelector.Select` 와 같은 두 단계 — 새 [璽,愢] → [璽]·글 契 → 㔕 등
  사전 489음절 중 13음절이 한 칸이 된다). 그 뒤 꼴만 다른 같은 글자(자형 이체자 묶음 `HanjaData.GlyphVariantKey`)는 한 칸으로 접는다 — 대표는 /name 조합의
  `DistinctGlyphVariants` 와 같은 규칙(묶음에서 처음 나온 자리에 정자 `IsGlyphVariantStandard`, 빈 칸은 같은 후보 집합의 다음 글자)이라
  실 [實,実] → [實,室], 탱 [撐,撑] → [撑,牚], 즉 [卽,即] → [卽,喞](즉은 세 글자가 모두 약자라 喞 '두런거릴 즉'이 든다 — 약자는 대안이 없으면 보인다)(합친 diff 반박 검토 —
  름 凛·凜 은 weak 로 먼저 풀었다). 겹침이 보이지 않던 음절도 대표가 정자로 바뀐다 — 언 [嫣,彥] → [嫣,彦](/name 조합과 같은 꼴, dump-gen 칩 2,375줄). 항렬자(글자 칸을 넣은) 경로는 고른 글자 그대로다. 엔진 `Meaning` = 이름 순서로 음절마다 그 훈 한 조각을 ' + '로 잇는다
  (한자가 없는 음절(봄·빛)과 늘·별은 '{음절}(한글)') — 프런트 `requiredCharMeaning` 이 칩에서 짓는 뜻 줄과 같은 문자열이라 화면은 그대로이고 API·dump-gen 뜻 칸이 화면과 같아졌다.
  회귀 `Tests/RequiredCharGloss1208Tests.cs`(사전 전체 칩 양보 — 대표 + 다른 독음 489음절, 다른 독음으로만 닿는 '랍' 포함 · 두 칩이 같은 이체자 묶음이 아님).
  **첫 칩 = /evaluate 배정(2026-12-08 결정 3 안 S)**: 짝 음절 칩과 필수 음절의 첫 칩은 같은 이름·출생일·시각·성별의 `HanjaSelector.Select`(이중 이름 안 1a·부모 뜻 잇기와 같은 계약 — 생성자 선택 인자
  IYongshinCalculationService, birthTime 은 컨트롤러·SmartRecommendationService 가 넘긴다. 시각은 카드 한자에만 쓰고 풀·순서는 그대로 시각 없이). 둘째 칩은 위 목록에서 첫 칩과 같은 이체자 묶음을 뺀 다음 글자.
  이름·순서는 `RankByReading` 그대로. 위 예시 칩은 출생일·성별에 따라 바뀐다. 대가: 전에 카드 앞에 없던 배정 글자(禽 '새'·漹 '강 이름'·舅 '시아버지' 등)가 첫 칩에 온다 — 같은 이름을 /evaluate 로 열 때 전부터 배정되던 글자이고,
  바꾸려면 약자 표(/evaluate 점수도 움직인다)라 다음 심사 후보다. 회귀 `RequiredCharEvaluateParity1209Tests`.
  **늘·별은 한글로(결정 8-1)**: `RequiredCharEngine.HangulOnlySyllables` 와 프런트 `specialty-candidates.ts` HANGUL_ONLY_SYLLABLES 를 함께 고친다(`RequiredCharHangulOnly1209Tests` 가 사전 전체로 대조) —
  필수·짝 모두 한자 칩 없음, 순위 그대로, 항렬자로 고른 한자는 예외, 솔·새·름은 한자 칩 유지
- **희귀 성씨(결정: 출생일을 쓴다 · 2026-12-02 결정 1: 순서에 성씨 소리를 섞는다 · 2026-12-08 결정 10-3 정방향만·11-6 1~3위 실명 먼저)**: 발음 조화(성씨 끝소리 ↔ 이름 첫소리 규칙 표 `JointRule` — 이름 첫소리가 바뀌면 딱딱함, 성씨 받침만 바뀌면 부드러움 · 음령오행 · 성씨 ↔ 이름 첫 글자 모음 소리 ·
  초성 다양성 · 리듬 · 이름다움 · 받침)로 앞쪽 후보(요청 × 4, 최소 120)를 고른 뒤 `IScoringService`(/evaluate 와 같은 종합)로 매기고, 순서는 `RareSurnameEngine.RankKey` =
  종합 × 0.9 + `SurnameFitScore` × 0.1(발음 조화의 성씨 쪽 세 항목 — 첫소리 연결 20 · 성씨 → 이름 첫 글자 음령오행 8 · 모음 소리 6 — 을 100점 꼴로, 동점은 종합 → 발음 조화).
  섞는 것은 카드의 '성씨와의 발음 조화 N점'(HarmonyScore 전체)이 아니라 그 가운데 성씨 쪽 세 항목뿐이다 — 전체를 30% 섞으면 같은 소리 부류 성의 겹침이 거의 줄지 않았다(3날 8개 이상 쌍 99 → 90, 이 안은 71 — 2026-12-02 측정, 결정 10-3 전).
  종합 점수만으로 줄 세우면(11/27) 성씨 소리가 순서에 거의 들어가지 않아 소리 부류가 같은 성의 상위 10 이 거의 같았다. 응답 FinalScore·AestheticScore·BirthHarmonyScore·Hanja·
  `HanjaOptionsBySyllable`(첫 칸 = 배정 한자)는 /evaluate 값 그대로이고 순서만 열쇠를 따른다(응답에 열쇠는 싣지 않고 화면은 다시 줄 세우지 않는다) — 종합이 몇 점 낮은 카드가
  위에 올 수 있다(결정 11-6 뒤 덤프 상위 10 에서 최대 7점, 1위가 종합 최고점이 아닌 호출 45/174 — 12/02 값은 4점·26/174). 화면의 순서 문장 넷(입력 안내·고려사항·전략 설명·결과 머리말 `SmartResultRare`)이 그렇게 말한다 — `frontend/tests/rare-rank-1202.test.mjs`(문장의 숫자를 엔진 상수와 맞춘다 — 상수를 바꾸면 문장도).
  음령오행 항목(발음 조화 8점·`SurnameFitScore`·근거 줄)은 `KoreanUtils.GetEumryeongRelation` 정방향만 쓴다: 상생 1.0·같음 0.7·상극 0.15·그 밖(역방향 포함) 0.5(옛 역방향 0.85·0.2 — /search 두 탭에서 같은 성명이
  상생/상극으로 갈리던 28/163 → 0). 근거 줄의 '상생'·'상극'은 이름 두 글자 쪽도 정방향일 때만(그 항목의 값은 공용 산식 `EvalOhaengSynergy` 그대로).
  1~3위에는 출생 통계(남녀 합) 30명 이상인 후보를 앞쪽 후보 안에서 열쇠 순으로 먼저 앉힌다(`TopSlotMinBirths` 30·`TopSlotCount` 3·`PickTopSlots` — 첫 음절이 겹치지 않게, 거르지 않고, 모자라면 있는 만큼).
  4위부터는 나머지를 같은 열쇠·같은 다양성 규칙으로. 1~3위의 30명 미만 147/522 → 0, 1위 바뀜 73/174(/search 124/234).
  '발음 분석' 문장·카드 근거는 같은 표(`JointRule`·`SameVowelSound`)를 쓰고, 발음 조화와 순서 열쇠는 같은 값(`BoundaryTerms`)을 쓴다. '발음 분석' 문장은 이름 첫소리를
  `PhoneticSampleInitials` 순서로 훑고 끝에 '그 밖의 자음으로 시작하면 … 무난합니다'라 맺으니, 표가 따로 매기는 첫소리를 이 목록에서 빼면 그 문장이 거짓이 된다 —
  2026-12-08 ㄹ 을 넣었다(받침 ㄱ·ㄷ·ㅂ·ㅁ·ㅇ 성은 김라 → [김나] 문장, 29성 모두 문장이 바뀜 — 점수·순서 그대로. 엔진이 내지 않는 꼴도 말하는 성씨 설명이다). /search 는 희귀 성씨일 때만 엔진을 부른다. 편-범·용-옹 두 쌍은 성씨 쪽 세 항목까지 같아(`Rare_SameFitSurnamePairs_AreOnlyTwo`)
  8~10개 겹침이 남고, 빈-필은 이름 첫소리 ㄴ(필나 [필라])에서만 갈린다(모델 한계 — 아래 '알려진 이슈')
- **3글자(`ThreeSyllableEngine` — 2026-12-01 이름 품질 묶음)**: 큐레이션 먼저, 조합 폴백은 뒤. 같은 첫·끝 음절은 각각 2개까지 먼저(2026-12-11 사용자 결정 5-3 — 거르기가 아니라 순서):
  2개 안 큐레이션 → 미룬 큐레이션 → 2개 안 폴백 → 미룬 폴백, 셈은 목록 전체에서 하나(2음절 순우리말과 달리 열 칸마다 새로 세지 않는다). 폴백끼리는 첫 음절 셋째가 첫째·둘째를 앞서지 않는다(2026-11-27 캡).
  상위 10 에 셋 이상인 호출 1,837/2,403 → 345 — 남은 곳은 2개 안 큐레이션이 10개가 안 되는 순우리말 '-빛' 91·혼합 '-준'·'-윤' 254(거의 부드러움·강함 톤)라 폴백을 섞지 않고는 못 푼다. 1위·개수 그대로.
  큐레이션 `data/three-syllable-curated.json`(121개 — 순우리말 61·한자 40·혼합 20. 은하수(銀河水 — 한자어 낱말인데 순우리말 칩으로 순우리말 요청 1위에 올랐다)는 2026-12-08 뺐다 — 순우리말 사전의 소망·미래처럼,
  같은 그림은 미리내. 한자 절로 옮기면 낱말로 먼저 읽히는 한자어 이름이 남아 목록까지 들어 옮기지 않았다)은 손으로 고른 이름이다: '-이' 애칭형·구절·유명인·남의 전체 이름 없음, 한자 절은 첫 음절이
  dump-gen 격자 89성이면서 뒤 두 글자가 실명 100명 이상인 꼴(예 + 나연·은 + 채린)이 없다(`ThreeSyllableNameQualityTests` — 성씨 대표 한자 표의 희귀 성(해·태·시·승·수·온·담·아) + 실명 꼴 14개와 혼합 나래윤·도담윤·한이룸·순우리말 한가람·한슬기는
  2026-12-02 사용자 결정 '폴백만 막기'로 그대로 둔다 — 손으로 고른 이름),
  성별 태그 = 앞 두 글자·뒤 두 글자 출생 통계(20명 이상)가 같은 쪽으로 70% 이상이면 그 성별·갈리면 neutral, 뜻은 한 문장(꾸밈말 — 자기 이름을 되풀이하지 않고, 관형절 둘이
  꾸밈받을 말 없이 겹쳐 끝 훈만 남는 꼴('…하고 …한 준') 없음 — `ThreeSyllableNameQualityTests`, 2026-12-08 은하수·마루준·효준성 등 7줄), `hanja` 열 = 음절마다 한자 또는 '-'.
  조각(`BuildCuratedComponents`)은 한자 열로 만든다(해나은 → 海(해)·娜(나)·恩(은), 하늘빈 → 하늘 + 彬(빈)) — 한자 열 없이 mixed 로 남긴 옛 혼합 6개(별이슬·솔하늘·한이룸·솔이슬·새벽솔·도담해)만
  옛 규칙(앞 두 음절 + 끝 음절)이다(json schema 줄과 테스트가 이 여섯만 허용 — 순우리말로 옮기면 혼합 탭이 폴백으로 차서 새 혼합 이름을 쓸 때까지).
  관문은 경로마다 다르다: 큐레이션 = `SurnameRejectReason` + 이름 전체 낱말·부정 동음(`WordNameReason` — 원형·두음 꼴, 지금 표에는 3음절 낱말이 없어 걸리는 것이 없다) + 엔진 금칙어·생활어 + 음운 하드필터 + 성명 부정 연상.
  한자 조합 폴백 = `CommonRejectReason` + `FallbackRejectReason`(+ 같은 최종 거르기). 순우리말·혼합 폴백 = `FallbackRejectReason` + 큐레이션과 같은 최종 거르기(`CommonRejectReason` 아님 —
  두음·끝 '-자'·한 글자 생활어 규칙은 걸지 않는다). `FallbackRejectReason`: 두 음절 창이 낱말(공용 생성 전용 낱말 표·부정 동음·생활어 + 엔진 손 표 `FallbackWindowWords` 43개 — 태국·세태·수형·승하·루주 … · 2026-12-14 하중·태중·중수·명세·근태·중세·백원·인중·울울 · 같은 날 둘째 결정 소태(소태나무·'소태 같다' — 용소태·유소태·미소태·영소태)),
  말끝 '-요', 보라빛·바다빛(비표준 표기), **넷째 판(2026-12-14 사용자 결정 — 낱말처럼 먼저 읽히는 폴백 이름)**: 이름째 낱말·구절·말끝 31(`FallbackExcludedNames` — 바다리·하늘소·하루세·바람세·가을시·푸른소·보라지·
  원하건·유창혜·하늘울·건희샘·윤창중(실존 인물)·가을철(예방) · 같은 날 둘째 결정 수혜중·수복중('수혜 중'·'수복 중' — 구절, 창 '수혜'·'수복'은 실명이라 두지 않는다) · 같은 날 셋째 결정 누리시('누리시다' 높임 꼴 — dump-gen 6줄·50개 격자 98줄 → 0) · 같은 날 넷째 결정 누리지('누리지 못한' — 같은 '누리-' 활용형, 혼합만. dump-gen 3줄(30위, 독고·선우·황보 여) → 0 · 다른 탭 0 / 50개 격자 94줄(30개 보기 43 = 누리시를 막은 뒤 든 39 + 전부터 4 · 최고 27위) → 0 — 격자 바뀐 호출 96·30개 보기 바뀜 45·1위·10위 안 0·30개 못 채움 0. 30개 보기 빈자리는 누리유 42·다솜지 6·형희결 2·누리하 1(형희결은 누리지 없는 허·하 남아 부드러운 혼합 2호출 — 패턴 1이 하나 더 거르면 패턴 2 의 300개 한도 안에 하나 더 들어 18~21위가 바뀐다). 새로 오른 19개를 판정·반박 검토 — 다온지('다 온 지')·누리나('누리나?')가 후보였으나 반박(다온은 흔한 실명이고 '다 온 지'는 쪼개 읽어야, '누리나'는 굳은 말이 없고 '-나'는 흔한 이름 끝) — 더 막을 것 없음 …), 순우리말 두 음절 조각 뒤 끝 '용·호·형·중'(`TrailingAfterKoreanPrefix` — 누리용 '~용(用)'·새벽호 '~호(號)'·가온형·가온중),
  앞 두 글자가 실명(출생 10명 이상)일 때 끝 '용·형'(`TrailingAfterRealName` — 하리용·정희형), 끝 '충'(비하 접미사), 소리로 놀림말이 되는 끝(`EndsWithSlurSound` — 장애음 받침 뒤 '동' [똥]·
  받침 ㅁ·ㅇ·장애음 뒤 '련' [년], 순우리말 조각 뒤면 ㄴ 받침도(채운련 [채운년] — 표준 발음법 제20항 다만 생산량 꼴. 한자 세 음절 안은 [ㄹㄹ]이라 걸지 않는다)).
  넷째 판은 50개 요청 격자(89성 × 성별 3 × 톤 3 × 유형 3)의 폴백 이름 1,191개 정독·반박 → 빈자리에 올라온 118개 둘째 훑기 → 다시 잰 새 이름 2개(인희수·채운복 — 막지 않는 꼴)에서 멈췄다.
  격자에서 빠진 이름 176(규칙 135 + 밀려난 41) — 10개 보기 48줄(46호출 — 새벽호·마루호·다울호·하루세·미르호·나래호)·20개 854·30개 2,204·50개 6,494줄 → 0, 큐레이션 부분·1위·30개 채움·
  /smart 3글자 탭 그대로. 막지 않은 것: 끝 '시·세·소·지·건·리·울'은 적힌 이름만, '조·유·주·재·인·정·철·복·샘'·받침 없는 뒤 '동'은 이름 끝으로 흔해 그대로, 판정이 갈린 것 가운데 상형·세련 창은 그대로(수혜중·소태 창은 같은 날 둘째 결정으로 막았다 — 3글자 50개 요청 격자 용소태 88·유소태 56·수복중 28·수혜중 14·미소태 1줄 → 0, 30개 보기 안은 유소태 56(25~28위)뿐, 빈자리는 유하태 53·유련태 2 등 · 1위·30개 채움 그대로),
  성씨가 붙어야 생기는 것(피 + 바다 '피바다'·도 + 라온 '돌아온'·김/이 + 건희X)은 성 경계 몫 — 2026-12-14 sb1214 로 넣었다(위 `SurnameBoundaryData` 줄, 회귀 `SurnameBoundary1214Tests`). 회귀 `ThreeSyllableNameQualityTests`(손 표 — 엔진 표를 읽지 않는다)·`NameQuality1214Tests`(89성 격자), 성 + 실명 꼴(2026-12-02 사용자 결정 — `ReadsAsSurnamePlusRealName`: 첫 음절이 `SurnameLikeFirstSyllables` = dump-gen 격자 외자 성 82(흔한 65 + 희귀 17,
  큐레이션 한자 절 검사와 같은 목록 — 엔진은 덤프 도구를 참조하지 않아 목록을 따로 적고 `NameQualityTables1202Tests` 가 dump-gen 과 같은지 고정)이고 뒤 두 글자가 출생 100명 이상 —
  원태호·안태호(태호 3,313)·유소혜·유승혜·채운호(혼합)·유건태·원태미·용규태: 12/01 덤프 폴백 307줄(한자 277·혼합 30) → 0, 801호출 30개 그대로, 50개 요청 2,403호출의 개수 변화 0.
  성씨 대표 한자 표(외자 151)를 쓰면 아·미·인·호처럼 이름 첫 음절로 더 흔한 드문 성까지 넣어 아라혜·미나혜·인태호(순우리말 조각이 앞인 이름)도 잡는다(726줄) — 결정 문구가 '흔한 성'이라
  덤프가 도는 격자 82(흔한 65 + 격자 희귀 17)에서 멈췄다. 빈자리는 유창혜(2026-12-14 넷째 판 이름째 표로 막음)·태호규·유강태 등이 채우는데, 그 가운데 첫 음절이 격자 밖(호·태 = 대표 한자 표의 드문 성, 영·규 = 표에도 없음)인
  '첫 음절 + 실명' 꼴 51줄 — 영소혜 28(소혜 303 — 빠진 유소혜 자리)·호승태 10(승태 233)·태용규 7(용규 135)·호원태 4(원태 177)·규태호 2(태호 3,313), 빠진 307줄의 약 17% — 은 남는다
  (결정 범위 밖 — 더 막을지는 다음 덤프 심사 때 정한다)),
  앞뒤 두 글자가 모두 요청과 반대 성별로 기우는 조합(인태하 여아). 폴백 재료: 약자 양보(`YieldWeakToAlternatives` — 嬪·主·虎), 접두 '온누'·접미 '님' 없음,
  혼합에서 2음절 순우리말 + '아' 없음, 뜻은 그 독음의 훈 하나(`GlossOf` = `HanjaData.GlossForReading`, '(고어)' 주석 없음). 음운 노트(`KoreanUtils.DescribePhonology`)는 2026-12-08 결정 10-1 부터
  standard(/smart 한자 이름 탭)·순우리말·창의·필수 글자·3글자 후보가 성 + 이름 전체로, 희귀 성씨만 이름 안(`DescribeNamePhonology` — 성씨 경계는 그 엔진의 발음 분석이 이미 말한다)으로 싣는다(쌍둥이·부모·이중 이름은 없음.
  안내만 — 점수·순서 그대로, 같은 특성은 처음 경계 하나만, 응답 변환은 `PhonologyNoteDto.FromNotes` 한 곳, 회귀 `PhonoNotes1209Tests`). 노트는
  칭찬이 아니라 참고 문장이다(`data/phonology-joint.json`·`phonology-vowel-harmony.json` explanationHint — 받침 뒤 'ㄹ' = [ㄴ] 소리(받침 대표음 ㄱ·ㄷ·ㅂ·ㅁ·ㅇ — 표준 발음법 제19항,
  ㅁ 은 2026-12-08 에 더함: 김라온하 [김나온하]. 유음화 둘 liquid_after_n(건리 [걸리])·liquid_n_after_l(설나 [설라])은 결정 10-1 로 더함 — 제20항), 같은 모음 세 번. 옛 'ㅣ 모음 연속 — 부드럽고 차분한 인상' 노트는 칭찬이고
  같은 모음 노트와 늘 함께 붙어 2026-12-08 지웠다 — 코드의 neutral_streak 트리거 종류만 남음). 30개(화면 최대)는 늘 채우지만
  API 최대 50개 요청은 모자랄 수 있다 — 순우리말 남아·부드러움은 89성 모두 31~43개(최대 19개 모자람 — 추 31), 여아·강함 9성에서 43~49개(추 43·탁 46·하 47·곽·국·박·백·석·옥 49 — 2026-12-14 넷째 판 뒤 잼,
  그 전 남아 31~44·여아 추 44·하·탁 48)('-이' 큐레이션·접미 '님'·접두 '온누'를 빼서 —
  2026-12-01 넓은 격자 89성 × 성별 3 × 톤 3 × 유형 3 × 50개, 2026-12-02 다시 잼(91호출 — 성 + 실명 규칙·유린을 끈 상태(= bb1787c)와 켠 상태가 같다. 12/01 기록의 '한 성에서 49개'와는 다르다). 화면은 30개·/smart 는 15개라 영향 없음)
- **그 밖의 엔진**: 창의 = 성씨와 이어 읽으면 낱말이 되는 검수 표 `VerifiedSurnameWords`(47개)에 3자리 먼저.
  2026-12-08 결정 6-4: 낱말마다 성별 결 `VerifiedSurnameWordGenders`(여 17·남 10·중성 20 — 출생 20명 이상이면 한쪽 70%(`GenderLeanLabel` 과 같은 문턱), 꽃·장식 낱말은 여, 통계 없는 박달만 남)이고 요청 성별과 반대면 먼저 주는 자리를 받지 않는다 —
  낱말을 더하면 성별 칸도 적을 것(`Creative1209Tests` 가 원자료로 다시 센다). 결정 5-2: 같은 끝 음절도 첫 음절처럼 2개까지(`MaxPerSyllable`).
  부모 기반 키워드 두 자·관용구 카드는 첫 한자마다 한 장씩 돌려 담는다(결정 5-1 `AddByLeadRoundRobin` — 차례 안은 빈도 구간 순, 한 장 고르기는 빈도 구간 → 덜 쓴 둘째 한자 → 만든 순서. '빛' 상위 10 의 明 8~9장 → 1~2장). 애실 관용구는 '사랑의 결실'(11-4).
  쌍둥이의 순우리말 이름(`PureKoreanNameEngine.IsPureKoreanSeoName` — /name pk 와 같은 판정)은 '한자 뜻' 줄 대신 '순우리말 — {/name 대표 뜻}' + '한자로 쓴다면(참고) — …' 두 줄이고 공유의미·공유톤 세트에는 넣지 않는다(결정 8-2).
  이중 이름 기본 목록(영어 이름을 비움)은 관문을 지난 후보 전부에서 출생 수(남녀 합, 20명 미만 0) 내림차순 → 지도 순서 20개(결정 11-1 — 옛 '지도 앞 20개' 폐기)이고, 성과 같은 첫 글자(이이안·유유나)도 2026-12-11 부터 거른다(출생 수 순서가 1위로 올렸다 — 이·조 남아 17개·가장 짧은 목록은 16개 그대로).
  상호 = 어미 없는 3음절 키워드는 통째로, 4음절 이상은 '길어서 넣지 못했어요', 뗀 키워드 안내는 뗀 까닭대로(꾸미는 말·명사형·조사). 2026-12-01: 추천 이유의 '표기(뜻)'은 뜻이 표기와 같으면 괄호 없이(옛 '길(길)'·'빛(빛)'). 부모 기반 키워드는 쉼표·가운뎃점·빗금으로 나눠 낱말마다 번갈아,
  뜻으로 담지 못한 낱말은 첫 키워드 카드 설명 끝에 알린다(정식 안내 칸은 없음). 쌍둥이 = 같은 세트 하나·한 이름 두 세트까지. /search 3글자 탭은 유형마다 7개(`ThreeSyllablePerType`)를 받아
  유형마다 엔진 1~3위 먼저 + 같은 첫·끝 음절 2개까지로 15장(`ThreeSyllableTabSize`)을 고른 뒤 점수 순(2026-12-11 — 병렬 완료 순서와 무관, 유형 하나가 실패해도 점수 순). 15장에 셋 이상 768/801 → 0,
  유형 평균 5·5·5 → 순우리말 5.8·한자 6.5·혼합 2.7장(0장인 유형 없음). 1~3위를 먼저 싣는 까닭: 점수로만 고르면 남자 태그 순우리말이 든 무관 탭이 178 → 95/267 로 준다(지금 178)

### 상호 작명 엔진 (2026-08-28 추가) — 인명과 분리된 벌티컬

```
요청 → CompanyNamingEngine (단독, SmartRecommendationService를 거치지 않음)
          ├── 한자 조합    검수된 한자쌍 120개에서 선택 (조합 생성 안 함)
          ├── 순우리말     축 어근(앞) + 검수 어미 15개(뒤) 합성
          └── 영문 조어    라틴 어근 + 접미 → RomanizationUtils로 한글 음차
```

**인명 엔진을 재사용하지 않는 이유** — 성씨가 없어 `AestheticEngine`의 성+이름 연음
평가(30점)가 성립하지 않고, 글자 풀에 인명용 한자 제약이 없으며, 평가축이 다르다.

- **점수 100 = 기억성 30 + 발음 25 + 식별력 25 + 업종적합 20**
  식별력이 상호만의 축이다 (상표법상 기술적 표장 회피 + 검색 매몰 회피)
- **의미 축 12개 × 업종 18개 × 톤 5개** — 업종은 축을 고르기만 하므로 업종 추가 시 새 어휘 불필요
- ⚠️ **한자 축은 큐레이션이 계약이다.** 자유 순열은 기존 한자어와 동음 충돌을 피할 수 없다
  (실측: 도달 가능 1,797개에 久續=구속·工匠=공장·安靜=안정 혼입). 쌍을 추가할 때는
  한글 표기가 기존 한국어 단어·유명 고유명사와 겹치지 않는지 반드시 확인할 것
- ⚠️ **받침 + ㄹ초성 금지** — 유음화·비음화로 표기와 발음이 갈라진다
  (溫林"온림"→[올림], 旭林"욱림"→[웅님]). 상호는 듣고 받아적는 이름이라 치명적이다.
  `CompanyNamingEngineTests.HanjaPairs_NoLiquidNasalShift`가 기계적으로 막는다
  **순우리말 결합도 같은 규칙(2026-10-21)** — 어근+어미 경계의 비음화(볕누리→[변누리])·유음화(결누리→[결루리])·
  겹받침(앎채→[암채])·대표음 연음(ㅅㅆㅈㅊㅋㅌㅍㅎㄲ+ㅇ, 볕우리→[벼두리])·ㄴ첨가(받침+이·야·여·요·유)를
  `ShiftsAtRootTailJoin`이 거른다(어근+어미 경계 전용 — 이름 전체를 훑는 `HasSoundShift`에 넣으면 맺음[매즘] 같은
  어근 안 연음까지 오탐). 기대값은 조항별 사례표 `SoundChangeCases`(독립 기준), `KoreanCompounds_NoNasalLiquidShift`가 전수 검사
- ⚠️ **한자쌍 제외 이력** — 2026-10-21 서림(책방)·서각(공예)·청실·승원(사찰)·서흥(상장사)·각원(各員)을 사전어·기존 상호
  동음으로 제외(126→120). 제외 쌍은 `HanjaPairs_RemovedPairsStayRemoved`에 등록해 되살아나지 않게 한다
- **완전일치 차단 목록 `CompanyNamingData.BlockedNames`** — 상장사·대형 브랜드(노타·프리마·서흥)와 업종에 정면으로
  어긋나는 연상(카론=저승 뱃사공·준타=군사정권·카렌·리비아·새우리), 한국어 활용형·사전어로 읽히는 영문 음차
  (온다·온도·마라·솔로·멘토·메시아·메세나·리본)와 테라. 하나를 막으면 같은 부류 다음 순번이 올라오니(두더지) 덤프로 부류째 본다.
  생성 가능한 후보 전체는
  `dotnet test --filter Dump_AllCoinagesForReview`로 뽑아 사람이 검수해 채운다(자동 판정 아님)
- ⚠️ **`WeakGivenNameHanjaSet`을 적용하지 않는다** (`ForbiddenNameHanjaSet`만 적용).
  그 세트는 인명 기준이라 味·香·器 같은 상호 적격 글자를 잘못 배제한다
- 후보별 `Cautions`는 실사용에서 뜨지 않는다(감점이 커서 상위 진입 불가). 대신
  응답의 `KeywordNotices`가 "넣은 업종어를 왜 안 썼는지"를 결과 위에서 알려준다
- 키워드가 공용 금칙어(한 음절 '화·피·개' 포함, 부분일치)에 걸리면 **생성 전에 거절하고 이유를 안내**한다
  (`ForbiddenPartOf` — 공용 `ForbiddenWordData`는 읽기만, 인명 엔진과 공유라 수정 금지). 한자 키워드(淸·林)는 **그 글자
  자체로만** 축과 검수쌍에 맞춘다 — 독음은 거절 판정과 조사에만 쓰고 순우리말 재료로 넣지 않는다(林→두음 '임'이 稔 동음으로
  HARVEST 축을 끌어오고 '임'이 순우리말로 표시되던 것). 라틴 뜻풀이는 **완전일치**만 본다(부분일치였을 때 mente '마음'이 WISDOM
  축을 뒤집었고, 통째로 끄면 꽃·바다가 축을 못 움직였다 — mente 뜻풀이는 '생각하는 힘').
  키워드는 cleanKeywords 단계에서 NFC 정규화 한 번(IME가 만든 호환 한자 林 U+F9F4 대응). 축 씨앗(HanjaIndex) 한자(和·開)는
  독음 금칙어(화·개) 판정을 건너뛴다. 한자·한글이 섞인 키워드('淸빛')는 조각으로 나눠 각각 처리한다. '푸는 법' 안내는
  실제로 막은 조건(결·글자 수)만 말한다
- **2026-12-28 상호 묶음(co1228, 테스트 `Tests/Company1228Tests.cs`·`frontend/tests/fix1228-company.test.mjs`)에서 정한 것**:
  - **업종 일반어 거절**(`GenericWordIn`)은 그 업종의 `RefusedKeywordWords`(GenericWords + 업종 이름을 '·' 로 나눈 것 + 접미사 + `KeywordGenericWords`)로 본다 — 두 글자 이상 업종어는 키워드가 같거나 품을 때, 한 글자는 키워드가 그 글자일 때
    (펫·샵·팜·홈·랩·빵·떡은 낱말 처음·끝에 와도 — `OneSyllableAtStart`·`OneSyllableAtEnd`, 몰·룩은 세 글자부터 끝에서만 — `OneSyllableAtEndOfLong`: 키즈몰 ○ 일몰 ✕). 업종어를 글자로만 품은 낱말(자수정 ⊃ 자수·
    은행잎·스타일 ⊃ 타일)은 `NotIndustryWords` 에 적으면 그 자리를 빼고 본다(그 업종의 업종어면 빼지 않는다 — 패션의 '스타일'). 거꾸로(낱말이 키워드를 품을 때 — '빈티지'·'집'·'산')는 막지 않는다. 업종을 더하면 `KeywordGenericWords` 도
  - **이름을 채점할 때도 같은 규칙**(`GenericPartOf` — 식별력 −12 와 카드 주의 문장이 함께 쓴다). 키워드 판정만 고쳤더니 받아 준 '빈티지'의 카드가 "'빈'은 일반어예요"라며 깎였다 — 셋을 따로 고치지 말 것
  - **넣은 한 글자 + 어미가 사전에 있는 말이 되는 것**(해 + 결 '해결'·부 + 채 '부채')은 `BareCommonNouns` 로 식별력을 낮추고, 불쾌한 말(자결·사채·흉터·험담)은 `BlockedNames` 로 막는다. 어미마다 부류째 넣는다(몇 개만 넣으면 다음 순번이 1위로 온다)
  - **한 글자 키워드의 축**은 손 표 `OneSyllableKeywordAxes` 먼저, 표에 없으면 뜻풀이에서 띄어 쓴 낱말 전체가 그 글자일 때만(부분일치는 '달' → '깨달음' WISDOM 이었다). 두 글자부터는 예전처럼 부분일치
  - 키워드로 만든 카드의 이름표는 **'넣은 말 + 우리말'**(Style 값은 `pure-korean` 그대로 — 필터·쿼터), 영문 조어의 어근 칸은 읽기를 비우고 '라틴어 계열 어근'이라 한다(dolce·lago 는 이탈리아어)
  - 로마자는 받침을 다음 모음으로 이어 적는다(`RomanizationUtils` — 이삭온 Isagon). 완전일치 차단에 담터·그라티스·노비스·루멘·루몬(루멘을 막자 같은 1위 자리를 물려받아 함께)
  - **활용한 꼴은 이름에 넣지 않는다**(같은 날 사용자 결정 — '맛있는담'·'좋은채', 테스트도 같은 파일): 꾸미는 꼴(맛있는·맑은·고운·예쁜)과 문장 꼴(맛있다·맛있게·좋아요)은 `Application/Engines/Utils/InflectedKeyword.cs` 가 가르고,
    엔진은 `KeywordRoot.Usable` 하나로만 이름을 만든다. 까닭을 안내로 말하고, 뜻이 닿는 결은 움직인다. 소리가 같은 한자는 찾지 않는다.
    끝 글자만으로는 명사와 갈리지 않아(고운 ↔ 행운, 작은 ↔ 보은, 착한 ↔ 무한, 맑게 ↔ 집게) 명사에 오지 않는 끝만 규칙이고 나머지는 손 표다 — **표에 없으면 예전처럼 쓴다**(그래서 FAQ 는 '되도록 넣지 않으니'). 새 꼴이 보이면
    표에 더하고 같은 끝의 명사를 테스트에 함께 적는다. 이름·명사로도 흔한 꼴(지은·채운·세운·세찬·어진·연한)은 넣지 않는다 — 출생 통계(`data/name-gender-stats.json`)로 먼저 볼 것.
    결은 명사형(`NounForm` 맑은 → 淸 '맑음'·배우는 → '배움')이나 손 표(`InflectedKeywordAxes` 깊은·너른)로만 고른다 — 넣은 꼴을 뜻풀이에 그대로 대면 '빠른'이 여울 '물살이 빠른 얕은 곳'에 닿아 물 결의 뜻이라고 말했다.
    명사형은 낱말의 첫머리에서만 맞춘다(울리는 → '울림'이 和 '어울림'에 닿지 않게).
    어미를 떼는 꼴(따뜻한 → 따뜻)은 글자는 그대로 쓰고 결만 명사형으로 본다(함께하는 → '함께함' → 연결 결). 한 글자를 얹은 '더착한'·'참귀한'은 떼지 않고 활용한 꼴로 둔다. 명사 + 은/는(우리는·꽃은)은 까닭을 '조사가 붙은 말'이라고 한다(`NounsBeforeTopicParticle`). '푸른솔'·'맑은샘'처럼 자연스러운 것도 함께 빠진다(낱말마다 어울리는 어미를 고르는 표가 없다)
- `/company` 화면의 정적 안내(`frontend/src/app/company/CompanyGuide.tsx`)가 점수 만점·한자쌍 규칙·감점 예시를 글로 설명한다
  — 엔진 계약을 바꾸면 이 파일도 같이 고칠 것. 업종을 더하면 `company/options.ts`도

**톤이 결과를 바꾸는 방식 (2026-08-28 개편)** — 원래 톤은 업종이 고른 4개 축 안에서만
가점해서, 두 톤의 교집합이 같으면 점수 함수가 완전히 같아졌다
(실측: 6개 업종에서 modern과 playful이 12개 결과 100% 동일). 자유도 3개를 줬다:
1. **서명 축 주입** (`ToneProfile.SignatureAxes`) — 업종이 안 고른 축을 0.55 가중치로
   재료 풀에 들여온다. ⚠️ 18업종에서 5톤의 주입 축이 모두 달라야 하며
   `ToneSignatureAxes_DistinctPerIndustry` 테스트가 이를 지킨다
2. **결 쿼터** (`ToneProfile.StyleQuota`) — 12칸의 한자/우리말/영문 구성비를 톤이 정한다
   (클래식 7/4/1, 따뜻함 2/8/2 등)
3. **소리결** (`ToneProfile.Shape`) — 같은 재료에서 다른 표기를 고르게 한다.
   Memorability 30 중 6점. 연속 경음 감점(6)·식별력 감점(12)을 못 이기도록 일부러 작다
- ⚠️ `axisWeights` 정렬에 `ThenBy(Ordinal)` 필수 — 주입값(0.55)과 업종 4순위(0.6)가
  근접해 Dictionary 열거 순서에 노출된다. 빼면 같은 입력에 다른 결과가 나온다

**키워드 3갈래** — 1~2음절 한글만 재료가 되던 것을 넓혔다.
어미 절단(정성스러운→정성) / 한자 음절 매칭(지혜→智·惠 든 검수쌍 가점) / 활용한 꼴은 넣지 않고 결만(맑은) /
반영 못 하면 안내. `SelectDiverse`가 키워드 적중 후보에 한 자리를 예약한다.
- ⚠️ 한자 음절 매칭은 **소리 매칭**이다 — `KeywordHanjaChars`는 키워드 음절과 독음이 같은 한자를 고를 뿐 뜻은 보지 않는다
  (惠는 '은혜 혜'라 '지혜'와 뜻이 다르고, 慧는 검수쌍 120개에 없어 나오지 않는다). 안내 문구·FAQ에 '같은 뜻의 한자'라고 쓰지 말 것
- ⚠️ **키워드 안내(`BuildKeywordNotices`)는 반드시 최종 목록을 보고 발화한다** —
  결=한자·글자 수=2에서는 어근이 들어갈 경로가 없어, 선택 결과를 안 보고 안내하면
  "'정성'만 따서 썼어요"라고 말하고 목록에 0개인 거짓 약속이 된다(2026-08-30 점검에서
  실재 재현→수정). 들어갔으면 절단 안내 / 한자로 담겼으면 그 사실 / 조건 탓이면 푸는 법 안내

### 최종 점수 공식
`FinalScore = AestheticScore * 0.7 + HarmonyScore * 0.3`

### DI 수명: 모든 서비스/엔진/저장소 = **Scoped**

### 카테고리 정렬 우선순위 (탭 UX)
`standard` → `pure-korean` → `three-syllable` → `creative` → `parent-based` → `required-char` → `dual-name` → `twin` → `rare-surname`

### TopPick (2026-04-21 추가, 2026-12-01 실명 우선, 2026-12-08 요청 성별 100명 이상 우선, 2026-12-11 반대 성별이 더 많은 이름은 1위에서 뺌)
`SmartRecommendationService.BuildTopPick` 이 `SmartRecommendationResponseDto.TopPick` 하나를 고른다 — 사용자가 전체 탭을 돌지 않아도 핵심 추천을 즉시 파악 가능.
**standard(한자 이름) 탭 1위 = Top Pick** — 둘 다 `PickLead`(판정 `LeadStep`) 하나가 고르고, 같은 끝 음절 규칙이 지킬 1위(RecommendationService)도 같은 판정이다. 셋이 갈라지지 않게 할 것. 차례:
**성별 노트(`GenderNote` — 반대 성별로 70% 이상 기우는 이름, 출생 20명 미만이면 끝 음절 통계로 본다) 없는 이름 → 1위 자격 + 요청 성별 출생 100명 이상(남아 → 남, 여아 → 여, 무관 → 합 — 결정 2-1, `TopTierMinBirthsForRequestedGender`)
→ 1위 자격 + 요청 성별 출생 10명 이상 → 옛 차례(100명 이상 → 실명(`RankerEngine.RealNameMinBirths`) → 점수)**, 같은 차례 안은 점수순.
1위 자격 = 출생 통계에서 반대 성별이 더 많지 않거나(`OppositeGenderLeads` — 같은 수·통계에 없는 이름·무관 요청은 해당 없음) 직접 청한 이름(키워드 한자로 채점한 후보·넣은 영어 이름의 음역 —
`SmartNameCandidateDto.IsRequested`, `[JsonIgnore]` 라 응답에 없다). 청한 이름도 노트·출생 수 조건은 그대로 받는다.
**1위 자리만이다** — 빠진 이름은 2위부터 제 차례이고 2~3위는 100명 이상 먼저(`QualifiesForTopTier`)다. 탭 순서 손질 `PromoteRequestedGenderTopTier` 는 거르지 않는다(4위 아래 점수가 1~3위보다 높을 수 있다).
까닭: 100명 문턱은 요청 성별 쪽 수만 봐서 남아 1위가 하주(남 111·여 161)·영주(남 443·여 687)로 갔다. 그런 1위가 100날짜 격자에서 남아 525/3,900·여아 265/3,900 → 0(무관 1위는 그대로), 덤프 남아 90/218 → 0.
덤프는 날짜가 둘뿐이라 여아 몫이 보이지 않는다 — 순서 규칙은 여러 날짜로 잴 것.
standard 가 비면 다른 탭(카테고리 정렬 순)의 최고점(카테고리마다 점수 척도가 달라 통합 최고점이 아니다). 노트가 실명보다 먼저다(의도): 노트 없는 실명이 없고 노트 없는 실명 아닌 이름이 있으면 그 이름이 1위다(12/01 덤프 654회에서 0번).
화면은 응답 순서를 다시 세우지 않고, 위 카드보다 점수가 높은 카드가 아래에 있을 때만 카테고리 띠에 안내 한 줄을 적는다(`frontend/src/lib/order-note.ts` — 한자 이름·순우리말·3글자 탭).
**엔진의 순서 규칙을 바꾸면 그 문장도 고칠 것** — `frontend/tests/order-rules-1211.test.mjs` 가 차례를 정하는 C# 줄을 본다. 서버 회귀 `OrderRules1211StdTests`·`OrderRules1211SpecTests`.

## API 엔드포인트

### 추천/생성 계열
| 메서드 | 경로 | 설명 |
|--------|------|------|
| POST | `/api/v1/recommendations` | 이름 추천 생성 (전통 RecommendationService) |
| POST | `/api/v1/recommendations/smart` | 스마트 통합 추천 (카테고리 탭 결과) |
| POST | `/api/v1/recommendations/pure-korean` | 순우리말 이름 |
| POST | `/api/v1/recommendations/creative` | 창의적 작명 |
| POST | `/api/v1/recommendations/three-syllable` | 3글자 이름 |
| POST | `/api/v1/recommendations/required-char` | 필수 글자 포함 |
| POST | `/api/v1/recommendations/parent-based` | 부모 이름 기반 |
| POST | `/api/v1/recommendations/dual-name` | 영어+한자 이중 이름 — 후보 배열, `includeEmptyReason: true` 면 `{candidates, emptyReason}`(2026-12-02) |
| POST | `/api/v1/recommendations/rare-surname` | 희귀 성씨 |
| POST | `/api/v1/twin-names` | 쌍둥이 이름 (공유글자/공유의미/공유톤 세트) |

### 분석/평가
| 메서드 | 경로 | 설명 |
|--------|------|------|
| POST | `/api/v1/name-analysis` | 이름 분석 (한자/사주/음령오행) |
| POST | `/api/v1/recommendations/evaluate` | 이름 상세 평가 (Aesthetic·Harmony Breakdown). 2026-11-25 한자 입력: 선택 요청 필드 `nameHanja`·`lastNameHanja`, 응답 `hanjaSummary`·`hanjaCandidates[].candidates[].fact` — 아래 계약 요약. 2026-12-16: 응답 `nameMeaning{phrase,source}`(null 가능)·`hanjaSummary.syllables[].note`, 추천 응답의 후보마다 `meaningPhrase` |
| POST | `/api/v1/recommendations/compare` | 후보 이름 비교(2026-12-16 — /compare) — 성·조건 하나에 `names[]{name, nameHanja?}` 2~5개. 응답 `{items:[{evaluation, births}]}`(넣은 차례) — evaluation 은 /evaluate 와 같은 평가(`hanjaCandidates` 는 빈 배열), `births{male,female,total}`(출생 통계, 10명 미만·없음은 null). 개수가 틀리면 400 `{error:'이름은 2~5개를 넣어 주세요.'}`, 이름 하나의 문제는 /evaluate 와 같은 400. 리미터 `expensive`(한 번에 1회), 사용 통계 키 `compare`, 로그는 개수만 |
| POST | `/api/v1/saju/elements` | 부족한 오행 찾기(/ohaeng, 2026-11-25) — `birthDate`(필수, 1900-01-01~오늘 KST)·`birthTime`(선택 HH:mm)·`birthplaceCode`(선택, 17개 시·도)로 사주 원국·오행 개수·용신과 오행별 이름 한자 예. 이름·성별은 받지 않고, 입력값을 DB·서버 로그에 남기지 않는다(로그는 '오행 찾기 요청' 한 줄, 사용 통계는 키 `ohaeng` 만 — `SajuControllerLoggingTests`). 리미터 `expensive`(분 20회 — /evaluate·/search 와 한 버킷) |
| POST | `/api/v1/hanja/resolve` | 한자 한 글자 판정(2026-11-25) — `text`·`syllable`(선택)·`target`(선택 `"surname"`). 그 음절 칸에 넣을 수 있는지(`ok`·`reading_mismatch`·`not_in_dictionary`·`not_hanja` — 모두 200). 전역 리미터만 받고 값은 로그·통계에 남기지 않는다 |

### 조회/메타
| 메서드 | 경로 | 설명 |
|--------|------|------|
| GET | `/api/v1/recommendations/{id}` | 추천 결과 조회 |
| GET | `/api/v1/recommendations/hanja-stats` | 한자 데이터 통계 |

### 상호 (회사명 · 가게명 · 브랜드명)
| 메서드 | 경로 | 설명 |
|--------|------|------|
| POST | `/api/v1/company-names` | 상호 후보 생성 (업종·톤·생성축·음절·키워드) |
| GET | `/api/v1/company-names/options` | 입력 옵션 목록 (업종 18 · 톤 5 · 생성축 4) |

### 피드백
화면이 쓰지 않는 피드백 쓰기·읽기 엔드포인트 셋은 2026-11-27 내렸다(저장소·DTO 는 남김 — 서버 묶음 BE-1~6).

### 사용량
| 메서드 | 경로 | 설명 |
|--------|------|------|
| POST | `/api/v1/usage/event` | 프론트 사용 이벤트 수신 — 종류 `tab_view`(결과 탭 클릭 — 탭 키 9개)·`interest`(리포트 견본 화면 — 키 12개 `UsageController.AllowedInterestKeys`, `ops-check` 는 배포 확인 curl 전용)만, 종류마다 제 키만 받고 나머지는 400 `{error}`(빈 키·빠진 칸·null 도 — 요청 레코드가 널 허용 꼴이라 암묵적 [Required] 의 영문 꼴이 나가지 않는다. 빈 본문·깨진 JSON·형이 틀린 칸은 바인딩에서 막혀 지금도 ASP.NET 기본 꼴). 저장은 종류·키·시각뿐(IP 없음). 프런트는 fetch keepalive(sendBeacon 금지 — api.ts 주석) |
| GET | `/api/v1/usage/summary` | 기간별 사용량 집계 조회 (`days` 기본 30, 최대 365) |

### 한자 입력 계약 요약 (2026-11, 2026-11-26 배포 — /evaluate 음절별 한자 고르기)

설계·법규 사실 확인·구현 기록은 `docs/plan-hanja-input-2026-11.md`(§4 API 계약 · §5 검증 규칙 · §20 법규 사실 · §21~§27 구현 기록 — 앞 절과 어긋나면 §20 이후가 이긴다).
사용자 결정(§15)은 권고안으로 구현해 두었다 — 다르게 정하면 그 절의 표대로 되돌린다.

- **요청** `nameHanja`·`lastNameHanja`(둘 다 선택, 문자열): 자리마다 한자 한 글자 / `*` 자동 / `-` 한자 없이 한글로(성씨는 `-` 를 받지 않는다). 한자는 Rune 으로,
  이름·성씨는 한글 음절 수로 센다. 두 필드가 정리 뒤 모두 비면 **옛 코드 경로 그대로**(picks = null — 응답에 `hanjaSummary`·`fact` 만 더 붙는다).
  한자 필드를 지정하면 이름·성씨(Trim)가 한글 음절(가~힣)만이어야 한다. 전부 `*`, (대표 한자 표에 있는 성씨에서) 표의 글자와 같은 성씨 한자,
  자동 배정이 null 인 음절(봄·빛·몰)의 `-` 는 검사를 지난 뒤 '지정 없음'으로 접는다. 호환 한자·이체 선택자·강희 부수 코드는 받아서 통합 한자로 싣는다(`HanjaInput`)
- **독음 판정**(`HanjaInput.ReadsAs`): 사전 독음 + 하드코딩 글자의 사전 파일 독음 보충 표(均 연·林 임·流 유) + 그 두음 꼴(한쪽 방향, 이름 글자의 자리 무관 — 규칙 별표 1 '주' 1·
  선례 제200909-2호). 불용 글자·뜻 없는 글자는 **막지 않고 계산한다**(`HanjaFact.forbidden`·`hasMeaning` 으로 알림). 고른 불용 글자는 후보 표·강점 줄에 넣지 않는다
- **응답** `hanjaSummary`(한자를 지정하지 않은 요청에도 싣는다 — `userHanja: false`): `nameHanja`·`lastNameHanja` 정규 꼴(그대로 다시 보내면 직렬화까지 같은 응답 — 한 번에 수렴),
  `surname{hangul, source: default|user|estimated, strokes, chars[]}`, `syllables[]{syllable, source: user|auto|none|unavailable, fills[], hanja}`,
  `elementFit{yongshin, heeshin, gishin, lacking, excessive, counts}`(출생일이 있을 때만). **이름·성씨가 한글 음절만이 아니면 `null`**(프런트는 블록 없이 예전 화면).
  성씨 글자의 `forbidden`·`common` 은 늘 false(성씨는 인명용 한자 제한을 받지 않는다 — 성씨 칸에는 훈·'이름에 피하는 글자' 표시를 그리지 않는다).
  `hanjaCandidates[].candidates[].fact` = 그 글자를 그 음절 칸에 넣었을 때의 글자 사실(후보 표의 '이 글자로'가 응답을 기다리지 않고 그릴 값)
- **400** `{error, code, target: name|surname, slot}` — 첫 문제 하나만, 예외를 던지지 않고 바로 BadRequest(넣은 글자가 예외 문구로 로그에 남지 않게).
  code 7종 `name_not_hangul`·`name_hanja_count`·`surname_hanja_count`·`surname_none`·`not_hanja`·`not_in_dictionary`·`reading_mismatch`.
  **`slot: -1` = 칸 하나의 문제가 아니다**(앞의 셋 — 화면은 칸을 열지 않고 문장만 띄운다). 성씨 칸의 문장은 성씨용이다('인명용 독음'·'인명용 한자 조회'를 말하지 않는다).
  성씨 칸 문장의 맺음(2026-11-25 — `HanjaInput.SurnameLeaveEmptyTail`): 대표 한자 표에 있는 성씨 '비워 두면 기본으로 두는 성씨 한자로 계산해요.' · 표 밖 성씨 '… 이 사이트가 추정한 성씨 한자로 …'(프런트 `lib/hanja-pick-text.ts` 와 같은 말) ·
  성씨를 모르는 판정 API '… 이 사이트가 성씨 한자를 정해 …'
  깨진 문자열(홀로 남은 서로게이트)은 여기까지 오지 못하고 프레임워크의 영문 400 이 나간다 — 프런트 `cleanHanjaText` 가 보내기 전에 지운다
- **`POST /api/v1/hanja/resolve`** `{text(8자 이하), syllable?(한글 음절 한 글자), target?("surname")}` → 200 `{status, character, hanja, acceptedSyllables, message, suggestion}`.
  `HanjaController` 는 전역 리미터(분 60회)만 받는다 — `RecommendationsController`(expensive 분 20회)에 두면 글자를 확인할 때마다 평가 한도를 깎는다.
  `target: "surname"` 이면 문장이 성씨용이고 `forbidden`·`common` 이 false. 프런트는 붙여 넣은 원문이 아니라 뽑은 한자 한 코드포인트만 보낸다(`firstHanCodePoint`)
- **정적 후보 파일** `frontend/public/data/hanja-pick/v1/{음절 코드포인트 16진 소문자}.json` 489개 + `index.json`(`counts`·`syllables{all, usable, autoEmpty}`·`surnames`) —
  `dotnet run -- dump-hanja-pick`(한 줄 JSON·줄바꿈 없음 — core.autocrlf 저장소라 바이트가 흔들리지 않게, 두 번 돌려 차이 0). 기본값(false·빈 목록)인 필드는 생략한다
  (`common`·`forbidden`·`hasMeaning`·`basic`·`vReasons`) — **`hasMeaning` 이 없는 글자 = 뜻 풀이 없는 글자**. 묶음 순서 = 먼저 보여 드리는 글자 → 그 밖의 글자 → 이름에 피하는 글자·뜻 풀이 없는 글자.
  **화면에 쓰는 숫자의 기준은 커밋된 `index.json`** 이다(2026-11-25 불용 12차 뒤 값 — 글자 9,105 · 음절 489 · (글자, 음절) 10,027쌍 · 이름에 피하는 글자 1,188(12차 전 991) ·
  먼저 보여 드리는 글자 264(2026-12-02 遊 weak 뒤 — 2026-12-01 weak 빈출 6자 由·津·硏·童·微·器 뒤 265, 그 전 271) · 쓸 수 있는 글자 8,547쌍 · 가장 많은 음절 '유' 138자 · 자동 배정이 비는 음절 15개). 설명 글(`EvaluateHanjaGuide`)도 빌드 때 이 파일을 읽는다.
  백엔드 `HanjaPickStaticFilesTests`(파싱한 값 대조)와 프런트 `tests/hanja-pick.test.mjs`(hanja-seo.json 과 전수 대조)가 낡음을 막는다. robots 가 `/data/` 수집을 막는다(예의 바른 봇만)
- **글자 사실을 만드는 곳은 하나** — `Application/Services/HanjaFactMapper.cs`(`hanjaSummary`·판정 API·정적 파일·후보 표의 `fact` 가 같은 함수). `hasMeaning` = 뜻에 한글 훈이 있음(`HanjaInput.HasKoreanGloss`)
- **사용 통계 키**: 한자를 지정한 평가 = `evaluate-hanja`(지정 없음은 `evaluate` 그대로), 판정 API 는 기록 없음. 한자는 어떤 로그 템플릿에도 넣지 않는다(백엔드 테스트가 수집 로거로 확인)
- **프런트**: 순수 모듈 `lib/hanja-pick.ts`(정리·한자 판정·칸 파생 `deriveSlots`·주소 꼴·해시)·`lib/ohaeng-relation.ts`(관계·역할 — `lib/hanja-seo`·`lib/name-seo` 가 다시 내보낸다)·
  `lib/hanja-pick-store.ts`(음절 파일은 설계 §8-6 의 다섯 때에만 받는다 — ⓐ 칸을 열 때 ⓑ 링크(#pick)로 들고 온 글자가 들어갈 음절이 이름에 있을 때 ⓒ 주소로 한자가 온 칸
  ⓓ #pick 도착 때 그 독음 ⓔ 붙여 넣은 글자를 나눠 넣을 자리. 이름을 칠 때마다 음절별로 받지 않는다)·`lib/hanja-pick-text.ts`·`lib/hanja-summary-text.ts`(화면 문장)·`lib/hanja-recalc.ts`,
  컴포넌트 `HanjaSlots`·`HanjaPickerPanel`(성씨는 글자 격자)·`HanjaSummaryBlock`·`OhaengRelationChip`, 설명 글 `app/evaluate/EvaluateHanjaGuide.tsx`(서버 컴포넌트 — page.tsx 가 그려 넘긴다).
  주소 `?hanja=瑞&lastHanja=劉`(끝의 `*` 생략·서명에 포함·평가 뒤 응답의 정규 꼴로 다시 쓴다), 글자 하나를 들고 오는 진입은 해시 `/evaluate#pick=글자&as=독음`(서버로 가지 않고, 읽은 뒤 주소에서 지운다).
  결과 화면의 한자 바꾸기는 제자리 재계산(0.4초 묶기·응답 캐시 8·실패하면 마지막으로 계산된 조합으로 복귀 — 흐림(opacity) 대신 글 배지). 즐겨찾기 키에 한자(2026-12-14 부터 키는 `이름|생년월일|시각|성별|톤|이름 한자|성씨 한자` — 위 12/14 저녁 버그 묶음 줄),
  공유 링크는 생년월일을 빼고 화면에 보인 글자를 모두 싣는다(순우리말 뜻으로 푼 이름은 넣은 그대로 — 2026-12-16 `shareHanja` 셋째 인자). 클라이언트 컴포넌트는 큰 JSON 을 읽는 서버 전용 모듈(`lib/hanja-seo`·`lib/name-seo`)을 import 하지 않는다
- **들어오는 길**: `/ohaeng` 한자 예 칸의 '맞춰 보기'(해시 링크·새 창 — 생년월일은 넘기지 않는다). `/name` 조합 카드의 '이 한자로 평가 →'(`/evaluate?name=…&hanja=…` — 성·성별 없음,
  `rel="nofollow"`, 순우리말 pk 의 참고 조합에는 없다 — 관계 칩은 공용 `OhaengRelationChip`), `/hanja` 글자 상세 배너의 첫째 버튼 '‘瑞’ 글자로 이름 맞춰 보기 →'(`/evaluate#pick=…&as=독음 전부`,
  피하는 글자는 배너 없음, BMP 밖 글자는 이 버튼만), 독음 쪽(배너와 같은 조건)·인덱스의 한 줄 `HanjaEvaluateLine`(쿼리·해시 없는 `/evaluate`, nofollow 없음) — 2026-11-23 세 커밋(설계 §26).
  `/hanja`·`/name` 의 title·description·h1 과 기존 본문은 건드리지 않고 링크 줄만 더한다(검색 유입 보호 — 사용자 결정. `tests/evaluate-hanja-pages.test.mjs` 가 그 틀을 원문으로 고정한다).
  2026-12-28 사용자 결정으로 본문에 더한 것은 위 '한자·이름 화면(improve1228)' 줄의 셋뿐이다(title·description·h1 은 그대로).
  제목은 같은 날 다음 결정으로 글자 상세 40쪽만 훈을 넣었다('抒(풀 서) — 뜻·획수·오행') — `lib/hanja-title.ts` `GLOSS_TITLE_CHARS`. 까닭은 뜻으로 글자를 찾는 검색('풀 서'·'복 지 한자').
  나머지 8,976쪽은 옛 제목 그대로이고 `tests/hanja-title-1228.test.mjs` 가 전수로 본다. 넓힐지는 네이버 검색어 표를 보고 사용자가 정한다(그 전에는 목록을 늘리지 않는다). /sitemap-hanja.xml 은 이 40쪽에만 lastmod 를 적는다
- **한자로 넣은 이름**(2026-12-03 K1 — 설계 §28. 넣기 전에 알리는 말은 2026-12-28 — 소개 문장·이름 칸 예시 '예: 서윤·瑞潤'·칸 아래 `SLOTS_EMPTY_GUIDE`·설명 글 '이름을 한자로 넣어도 되나요?'·홈 '이름 평가' 탭, `tests/fix1228-hanja-entry.test.mjs`): 이름 칸에 한자(金瑞潤)를 넣으면 화면이 한글 소리(김서윤)로 읽어 `nameHanja`(·표 밖 성씨는 `lastNameHanja`)로
  함께 보낸다 — 서버는 바꾸지 않았다(한글 아닌 이름은 BE-3 이 400). 규칙은 순수 함수 `convertNameEntry` 하나(주소 도착·폼·결과의 소리 바꾸기가 함께):
  두 칸에 한자가 없으면 늘 plain(지금 경로), 성씨는 대표 한자 표를 뒤집은 것으로(金 → 김·표의 한자는 lastHanja 에 싣지 않는다), 표 밖 성씨는 두음 꼴,
  이름 첫 글자 두음 꼴·둘째부터 본음(본음이 련렬례률륜륭이면 두음 — `LATER_DUEUM_DEFAULT`), KS X 1001 호환 코드(U+F900~FA0B)는 친 소리, 서로 다른 독음 244자는
  정하지 않고 고르게 한다(choice), 사전에 없는 글자는 막는다. **NFC 는 한자를 뺀 글 조각에만** — 호환 한자 힌트가 사라지지 않게 폼은 칸 state·Hero 는
  splitFullName 원문·주소는 inputFromParams 의 trim 값을 넘긴다. 자료는 고정 주소 정적 파일 `public/data/hanja-reading/v1/readings.json`
  (`npm run data:hanja-reading` — 음절 파일 489개·index.json surnames·Unihan kHangul, 요청에 이름이 없어 방침 변경 없음 · `lib/hanja-reading-store.ts` 가 한 곳에서 받는다).
  홈 Hero 는 받지도 변환하지도 않는다(검사·한 줄 안내만 — `lib/hanja-name-script.ts` 만 import, 홈 청크에 표·규칙 없음). 폼은 한자로 친 칸만 칸 줄을 숨기고
  안내 묶음 `HanjaNameNotice`(알림 영역은 자료 상태만, 읽은 결과·소리 단추는 칸의 aria-describedby), 결과 화면은 h1 아래 '넣은 ‘金瑞潤’ 이름을 한글 ‘김서윤’
  소리로 읽어 살펴봤어요.'(인쇄) + 소리 단추(data-hide-print — 제자리 재계산 길). 문장은 `lib/hanja-name-text.ts`. 화면에 대리 지표 숫자·길흉·검수 주장을 쓰지 않는다.
  주소 도착 뒤 자료를 받는 동안 폼의 어느 칸이든 고치면(`onEdit` — 이름·생년월일·시각·성별·톤·한자 칸) 도착 처리가 폼을 다시 띄우지 않고, 화면을 떠나면(`mountedRef`) 평가를 시작하지 않는다(반박 검토 0f804f5)
- **문구 규칙**(tests/evaluate-hanja-pages.test.mjs 가 새 파일에 건다): 사전에 없는 글자를 '출생신고에 쓸 수 없는 글자'·'대법원 목록에 없는 글자'라고 쓰지 않는다 — 이 사전(9,105자)은
  대법원 인명용 한자 9,389자(2024-06-11 추가분까지 — 설계 §20-4)를 다 싣지 못한다. '인명용 한자 전부'라고 쓰지 않는다. 대법원 인명용 한자 조회는 이름만 적고 링크하지 않는다
  (그 사이트의 링크 유의사항 — 조회는 한글 음 한 글자로만 된다). 한글·한자를 섞은 이름은 현행 가족관계등록예규 제638호 5.가 '수리할 수 있다'고 정한다 — 화면 문구(`MIXED_SCRIPT_NOTICE`·설명 글)에
  예규 번호가 들어 있으니 **개정되면 함께 고칠 것**(확인 시점 2026년 11월, 원문 인용 `docs/plan-hanja-input-facts-2026-11.json`). '이름에 많이 쓰는 순'·'자주 쓰는 글자' 같은 빈도 주장을 쓰지 않는다
  (빈출 322자는 손으로 모은 가점 목록이지 통계가 아니다 — 화면 이름은 '먼저 보여 드리는 글자'). 약자(wk) 표시는 화면에 내지 않는다. 길흉 단정·사람 검수 문장 금지는 사이트 공통.
  자원오행 관계 칩은 /evaluate 에서 이름만 적는다('金剋木 · 상극' — /name 의 '상극(기운이 부딪침)'은 그대로)
- **이번 범위 밖**: `/analysis` 한자 입력, 원획 병기, 두 조합 전용 비교 화면, 일본·중국 꼴 → 한국 정자 대응표 전체(지금은 손 목록 3자만 `suggestion`), 다른 화면의 /evaluate 링크에 한자 싣기, 다른 도구(/analysis·쌍둥이·이중 이름·부모·희귀 성씨·필수 글자·순우리말·창의·3글자)의 한자 이름 변환, 괄호 독음(金瑞潤(김서윤)) 읽기

## 한자 데이터 구조

### HanjaInfo 필드
- 기본: Character, Reading, Meaning, Unicode, Consonant
- 오행: FiveElement (木/火/土/金/水 — **부수 기준 자원오행**, `data/hanja_resource_element.json` 의 e 하나만 쓴다, 2026-10-22 S4),
  ResourceGrade (R 확정/V 이견 있음/X 예외 적용/U 미상), RadicalNumber·RadicalChar·AltRadicalElements·AltCharElements, Rationale(부수 근거 한 줄 = 결과 파일 note),
  YinYang (陽/陰 — StrokeCount 홀짝, 홀수 陽, 2026-10-22 S5c-1), StrokeCount (Unicode 18.0 kTotalStrokes — `data/hanja_strokes.json`, /hanja 와 같은 파일, S5c-2·3),
  KangxiStrokes(Core 강희 원획 — 보존·표시만, 원획법 수리·음양은 D10 별도 결정)
  ⚠️ Core `kangxi_strokes` 는 약자 부수(氵忄艹阝礻…)를 원획·필획 섞어 셌다(2026-12-17 실측 — 氵 원획 75·필획 43자, 艹 37·12자).
  같은 날 이체자·일본 자형 획수가 들어간 13자(緖 14→15·諸·卽·强·昻·槪·霽·墻·婷·瘦·贈·却·覇)만 고쳤다. 원획법에 달린 나머지 의심 글자
  (社·祥·芽·薰·蕊·蕾·阿·懶·饉·初, 자형 갈림 熙·晩·御·紫·誕·嘯·衛)는 그 커밋 메시지에 근거와 함께 있다 — D10 때 함께 정한다
- 옛 뜻 기반 오행(D4 — 보존만, 화면·점수에 안 씀): MeaningElement·MeaningRationale(core_v1 → radical_map, 옛 획수 대체값 D 는 없음),
  ConfidenceGrade(옛 S/C/D — FiveElement 와 무관). 옛 S 에 기대던 가중치(관련도 +100)는 `IsCoreData`(Source == Core_v1, 옛 S 와 같은 집합)로 옮겼다.
  옛 '획수 조화 감산(Core 아니면 ×0.85)'은 2026-10-26 폐기(B3) — `IsCoreData` 를 획수 신뢰도 신호로 쓰지 말 것(Core 2,054자 중 391자는 점수 획수 ≠ Core 강희 획수 — 2026-12-17 緖 등 13자 정정 전 404자)
- 카테고리: Category (자연/덕목/개념), CategoryMajor/Minor, Tags, Evidence, Confidence
- 선호: GenderPref (Neutral/Male/Female), TonePref (Neutral/Soft/Strong)

### 데이터 소스
- **하드코딩 상세 데이터**: 35자 (뜻 기반 오행·음양·획수 — 획수·음양은 S5c 부터 data/hanja_strokes.json 획수와 그 홀짝이 덮는다). ⚠️ 키는 한자만 — 초기 커밋의 한글 음절 키
  10건(우·진·서·하·윤·민·지·현·연·채, 뜻 "하=아래" 등 오류)은 2026-09-08 제거, 가드 테스트
  `GetAllHanja_ContainsNoNonHanCodePoints`가 비한자 키를 막는다
- **data/hanja_resource_element.json**: 부수 기준 자원오행 결과 파일(S1 `scripts/build_resource_element.py` — 대상 = 사전 파일 등재 한자 키,
  `scripts/hanja_target_set.py`). 백엔드 `HanjaData.ApplyResourceElements`(호환 한자 병합 뒤 통합 키에만 — 호환 키 compat_of 는 적용 안 함)와
  `build_hanja_seo_data.py`(복사만, 계산 안 함)가 같은 파일을 읽는다. 대조: `dotnet run -- dump-hanja-elements OUT` →
  `python -I scripts/audit_hanja_elements.py --dump OUT`(백엔드 ↔ 결과 파일 ↔ hanja-seo 불일치 0, 전환 전 1,151자)
- **data/hanja_strokes.json**: 9,190 키 총획수 = Unicode 18.0 kTotalStrokes(`scripts/build_hanja_strokes.py`, `--check` 로 대조 — 입력 tmp/unihan-18.0).
  백엔드 `HanjaData.ApplyStrokeCounts`(StrokeCount 의 유일한 기록자 — 호환 병합 뒤 통합 키, 없으면 호환 키 값)·`ApplyYinYangFromStrokes`(YinYang = 획수 홀짝)와
  `build_hanja_seo_data.py`(/hanja s·y)가 같은 파일·같은 규칙이다(2026-10-22 S5c — 계획 §5 '획수 출처 통일 · 음양 홀짝 통일', D9 '프론트 kTotalStrokes 로 통일').
  S5c 전 백엔드는 hanja_unihan.json(kRSAdobe_Japan1_6 자형 획수, 음양은 수집 스크립트가 짝수를 陽 으로 거꾸로)·Core 원획 홀짝·하드코딩 수동 값이 섞여
  /hanja 와 획수 832·음양 6,821자 달랐다.
  S5c-3 전 파일은 18.0 이전 kTotalStrokes 첫 값(중국 대륙 자형 — 修 9·成 6·道 12·福 13, 성씨 鄭 14)이라 296키를 18.0 값(修 10·成 7·道 13·福 14·鄭 15)으로
  바꿨다(/hanja 표시는 S6 재생성 때). ⚠️ 18.0 도 한국 자전과 다 같지는 않다 — 왼쪽 阝 2획(院 9·陳 10·陸 10), 艹 3획이 남은 글자(權 21·蘇 19),
  그 밖 延 8·甄 13·郝 9(한국 자전 10·11·11, 22·20, 7·14·10). 성씨 수리에도 그대로 들어간다(진·육·권·소·연·견·학). 성씨만 따로 보정하는 표는
  두지 않는다(획수 출처가 다시 둘이 된다) — 자형·원획법은 D10. 강희 원획 대조 근거는 스크립트 머리말
- **hanja_dictionary_final.json**: 9,595자 (마스터 통합 사전). ⚠️ 이 중 405자는 대법원 목록의
  유니코드 미등재 글자가 법원 자체 코드(a01b1 등)로 변환된 가짜 코드포인트(U+A0xxx·U+F0xxx) —
  백엔드 로더(`HanjaData.IsHanCodePoint`)와 `build_hanja_seo_data.py`가 같은 영역 규칙으로 걸러낸다.
  ⚠️ 원본은 gov CSV 의 쉼표 독음 칸(`"금,김"`)을 한 덩어리로, 빈 초성을 'nan' 으로 실은 864항목이 깨져 있었다 —
  2026-10-22 `scripts/repair_hanja_dictionary.py`(멱등, `--check`)로 수리. 호환 한자 85자(金 U+F90A 등)는 파일에 남아 있고
  로더·빌드가 NFKC 로 통합 한자에 병합한다(뜻이 호환 쪽에만 있던 金·蘭·朗·廊·剆 은 수리 때 통합 쪽에도 넣음)
- **data-gov.csv / data-naver.csv**: 대법원/네이버 인명용 한자. ⚠️ CSV 는 Web SDK 의 Content 가 아니라서
  `NameForm.csproj`의 `None Update="data\**\*.csv"`로 산출물에 넣는다(2026-10-22 전까지 publish 에 빠져 운영 `IsGovernmentListed` 전부 false)
  ⚠️ `IsGovernmentListed` = 두 CSV 어느 쪽에든 실린 글자(`HanjaData.GovernmentListCsvFiles`, 2026-10-26 B1). data-gov.csv 만 보면 50자가 빠진다 —
  ㄴ 구획이 '냉'(1636행) 뒤 바로 '다'라 ㄴ 으로만 읽는 努·能·農·腦·訥 등 32자가 0행, 姬(→ 姫 U+59EB)·港·珊·慜·冕 등 18자는 법원 자체 코드
  (U+A0xxx·U+F0xxx)로만 실림. 50자 모두 data-naver.csv 근거, 두 CSV 어디에도 없는 적재 글자 0(적재 9,105자 전부 등재 — `OpsVerificationRegressionTests`).
  CSV 에 행을 지어 넣지 않는다. 자체 코드 ↔ 실제 글자, 姬 ↔ 姫 는 Unihan 변형 근거가 없어 잇지 않는다.
  /hanja 의 `gov`(hanja-seo)도 같은 규칙 — `build_hanja_seo_data.py` 가 사전 sources 'gov' 또는 'naver' 면 gov 1(2026-10-26 B1 재생성, 9,105자 전부 —
  상세 50쪽의 '인명용 목록 외'·메타 설명이 바뀜). ⚠️ gov 가 전 글자 1이라 `build_hanja_variants.py` 의 정렬 기준 ③(gov_list)은 더 갈라 주지 않는다
  (그 스크립트를 다시 돌리면 이체자 대표가 바뀔 수 있으니 결과를 대조할 것). +500 으로 오른 글자의 두더지 검수 기록은 HanjaData.cs 불용 7차·weak 2026-10-26 블록
- **Unihan_*.txt**: Unicode 표준 발음/획수/부수 데이터
- **data/hanja-gloss-overrides.json**: 대표 훈 오버라이드 108자 (2026-12-08 결정 4: 鎭 '진정할 진'·壽 '오래 살 수'·羅 '벌일 라(나)'·雄 '웅장할 웅'을 앞에 두고 옛 첫 훈은 둘째로 — 옛 결의 조합 뜻 16쌍·대표 뜻 3명을 손으로 고침. 然 불탈→그럴 연, 潤 불을→윤택할 윤·荷 멜→연꽃 하(2026-10-22)·蘇 차조기→되살아날 소(2026-10-26, 신규 훈 앞에 삽입)·尙 오히려→숭상할 상(2026-10-27, 같은 방식)·允 맏→진실로 윤·兌 바꿀→기쁠 태·原 언덕→근원 원(2026-12-01 이름 품질 묶음, 사전에 있는 훈을 앞으로 — 옛 훈으로 쓴 조합 뜻 312쌍·대표 뜻 33명·서사 33명을 손으로 고쳤다, 允 '맏이·으뜸·앞장'·兌 '바꾸는·변화·새롭게·교류'·原 '언덕·대지·들판' 계열. 高原(고원)은 낱말 뜻 그대로 둠) 등,
  로드 시 Meaning 재배열 — 원 훈 보존·멱등, 소비처는 첫 훈만 취하므로 무수정 전파).
  2026-12-02 至 이를→**지극할 지**·始 비로소→**처음 시**(사용자 결정 '추천대로' — 12/01 결정 대기. 둘 다 사전에 없는 훈이라 蘇·尙 처럼 앞에 삽입, 옛 첫 훈은 둘째로 남는다).
  옛 첫 훈 결로 쓴 문장을 손으로 고쳤다 — 조합 뜻 124쌍(/name 에 보이는 101쌍 + 지금 안 보이는 23쌍, 至 '이르·닿·다다르·미치' → '지극·더없이', 始 '비로소·비롯' → '처음'),
  1순위 조합이 至·始 인 이름의 대표 뜻 41명(창의 뜻 json 28명 + 조합 뜻 폴백 13명)·서사 18명 — 至 몫이 옛 훈이거나 智 의 훈을 빌린 '슬기·지혜'(지민 '슬기롭고 민첩한'·지은·지혁·지웅 등)이던 것.
  '처음'이 始 의 명사 훈이 되자 빌드가 시원(時元 — 始 없음) 창의 뜻 '처음부터 으뜸이 되는'을 모순으로 잡아 '때를 알아 으뜸이 되는'·서사도 '때를 읽어…'로 고쳤다.
  2~4순위에만 始 가 있는 시연·시온·시안·시유·시하·시향·시화(뜻)·시목·시양·시호(서사)의 '처음' 문장은 모순이 아니라(top1) 그대로 둠.
  /name: 바뀐 이름 91명(공개 68 — 뜻·서사·조합 뜻), 조합 카드에 至·始 훈이 보이는 이름 138명(공개 108, 1순위 82·공개 65), 조합·점수·pa 0명. 리포트 표 지민·지율·시원 뜻 칸은 audit_insights_tables --fix.
  dump-gen: '이를 지' 790 → 196줄(남은 것은 희귀 성씨 후보 표의 훈 전체 '지극할 지, 이를 지, …'), 부모 뜻 잇기 설명 216줄(지민 至民·지수 至修·수지 修至 — '지'를 '지극할 지'로 풀어), 이름·한자·점수 바뀐 줄 0.
  검토 지적 뒤(같은 날) — 처음 손질 목록이 '이르·닿·다다르·미치'뿐이라 '향해·나아가·찾아오·멀리까지·끝까지'와 至 몫을 '뜻을 이루다'로 읽은 문장이 남았다: 조합 뜻 14쌍 더
  (보이는 8 — 효지 1순위 曉至·경지 慶至·지철 至鐵(毅志 문장)·홍지 弘至·지환 至環·민지 民至·지산 至山·성지 成至, 안 보이는 6 — 至緖·至葉·帥至·至建·至郁·蓮至)·대표 뜻 지효 '새벽을 향해 한결같이 나아가는'
  → '새벽을 맞는 마음이 한결같이 지극한'(경지·지철·홍지는 조합 뜻 폴백이라 따라옴). /name 바뀐 이름 9명(공개 6)·뜻 4명, 조합·점수·pa 0명, 새 OG 글리프 0.
  회귀 `HanjaGlossOverrideTests.ComboMeanings_ZhiShi_NoOldGlossWording`(넓힌 목록 — 成 이 든 쌍의 '이루'는 그 글자 훈이라 뺀다)·`NameSeo_ZhiShiTop1_MeanAndStory_NoOldGlossWording`
  (1순위 至·始 이름의 name-seo mean·story 와 원천 creative-name-meanings·name-stories 를 함께 — 원천 json 을 다시 지으면 옛 문장이 돌아오는 것을 잡는다. 서사는 '나아가는 사람'이 흔한 맺음이라 '이르러·닿·향해·찾아오' 꼴만).
  회귀 `HanjaGlossOverrideTests.Override_RepresentativeGloss_2026_12_02_NewGloss`·`ComboMeanings_ZhiShi_NoOldGlossWording`(combo-meanings.json 전체에서 옛 결 0)·`TwinQuality1201Tests` 至 보이는 훈.
  ⚠️ 재배열이라 옛 첫 훈도 남는다 — `mean_combo_check`는 그 조각(潤 '불을 윤'의 어간 '불')을 계속 그 글자의 키워드로 봐서
  옛 훈으로 윤문된 문장(潤 1순위 이름의 '불꽃처럼…')을 모순으로 잡지 못한다. 대표 훈을 바꾼 글자는 뜻·서사를 손으로 대조할 것
  — 潤·荷는 `scripts/audit_gloss_override_text.py --json OUT`이 고칠 문장 목록(파일·키·현재 문장)을 뽑는다(/name 재생성 직후)
- **성별 선호(GenderPref) 계약 (2026-10-27 성별 표 전면 적용 — 사용자 결정)**: 판정 규칙은 **오프라인 분류기 `scripts/classify_gender_tone.py` 하나**다(→ data/hanja_unihan.json
  genderPref, 돌릴 때마다 전부 다시 계산 — tonePref 는 그대로 두고 빈 칸만 `--fill-tone` 으로 채운다). 규칙: 한글 키워드는 낱말 경계(한국어 어미 허용) — 겹낱말은 X꽃(불꽃 제외)·
  옥X/X옥(감옥 제외)·X임금·X아버지/X어머니/X누이·X아비(허수아비 제외)만, 동음 가드 옥(獄·감옥)·창(window)·제비(제비뽑기 lot)·장군(jar). 훈 끝의 독음 낱말은 빼고 대표 독음의 훈만 센다
  (창성할 창·저울대 형 → 독음 '창'·'형'으로 세지 않음, 다른 독음 훈 72건 제외 — 緣·由·百·斗). 영문은 낱말 경계(복수형 허용) + 언급 가드(소유격·of 구·하이픈·like/similar to).
  (c) 형용사 기준 = 같은 성별 출생 비 0.80 이상·이름 20명 이상·지지 음절 2개 이상(음절마다 3명·0.60 이상, 순서 무관 판정) — 통과는 굳셀·strong·robust(M)·beautiful(F) 넷뿐
  (健·剛·強·鐵 M, 佳·麗 F 유지), 나머지는 M 쪽 삭제·F 쪽은 女부 글자에만 센다(빛날·밝을·맑을·어질·아름다울 …, 勝 '이길' N). 삭제 키워드 장부·왕·웅·학·emperor·jade,
  C# 에만 있던 왕비·사내·산호 등은 파이썬으로 옮김. 규칙 요약은 스크립트 머리말, 근거·영향은 '알려진 이슈'의 성별 규칙 감사 기록.
  **D2**: `HanjaData.UnihanGenderDecided`(genderPref 칸이 있는 글자, Neutral 포함)는 런타임 `GenderToneClassifier` 가 다시 매기지 않는다 — 런타임 분류기는 unihan 기록이 없는 글자
  (genderPref 칸 없는 89자 — 레코드는 있어도 한글·영문 뜻이 없어 파이썬이 건너뛴 48자 포함, 지금 모두 Neutral)만 맡는다. 옛 동작은 C# 부분 일치가 Neutral 칸을 다시 채워 파이썬만 고치면
  260자가 되살아났다. 런타임 `ClassifyGender` 는 파이썬 한글 유지 목록과 같은 낱말 경계·독음 낱말·대표 독음(info.Reading)·겹낱말 규칙을 쓰고 영문·女부 규칙은 없다(재료가 없음) —
  `GenderToneClassifierTests.Keywords_SameAsOfflineClassifier` 가 두 목록을 대조한다. 기록자 순서: 하드코딩 → unihan → 런타임 분류기(기록 없는 글자만) → 호환 병합 → 오버라이드(맨 마지막).
- **data/hanja-gender-overrides.json**: 20자(2026-12-08 결정 6-1: 婉 U+5A49 Female — 남아 쌍둥이 카드에서 빠지고 남·土 '완' 배정은 岏(산 뾰족할)이 받는다. 岏 은 대안 阮(나라 이름)·垸(바를)이 낫지 않아 약자로 넣지 않음. 키 코드포인트 순·CRLF·통합 한자, note 칸 없음 — 로더·테스트가 한자 키만 받는다, 사유는 테스트 주석). 옛 14자 Neutral(赫·焃·焱·秀 2026-10-22,
  燦·輝·彬·斌·耀·均·學·鶴·乼·茁 2026-10-26)은 D2 기준 중복이지만 안전망으로 둔다. 2026-10-27 +5: 亨 U+4EA8 Male·衡 U+8861 Male(형 음절 출생 남 93% — 10/26 결정 유지),
  慧 U+6167 Female(惠·慧·蕙 한 성별 — `Hye_CommonHanja_ShareOneGender`), 纖 U+7E96 Female(10/26 유지 결정), 子 U+5B50 Neutral(자 음절 여 77%·22명 — 쓰임과 반대인 관례 값).
  고친 규칙이 넷을 Neutral 로 바꿔도 결정을 지키려고 여기 둔다(`HyeongCommonHanja_StayMale_ViaOverrideFile`·`PriorDecisionOrUsage_ViaOverrideFile`). 珊·瑚 F(10/26 사용자 결정)·菊·瑛 F(관례)는 규칙 값 그대로.
  결과 표: F 838→439·M 621→164·N 7,646→8,502(877자 — F→N 404·M→N 461·N→F 6·N→M 3·M→F 1(妃)·F→M 2(郞·萼)). 같은 줄 빈출 글자는 묶음으로 본다(學·鶴 / 彬·斌 / 亨·衡 / 惠·慧·蕙)
- **data/hanja-name-phrases.json**: 이름 뜻을 잇는 글자 조각 5,200자·5,318개(2026-12-16, 서브에이전트가 쓰고 다른 서브에이전트가 전부 읽어 고침). `글자 → 훈 → {a: '윤택하고', b: '윤택한', n?: '옥', d: 글자 풀이}`.
  **열쇠에 훈이 들어 있다** — 대표 훈을 바꾸면(오버라이드·사전 정정) 옛 조각은 쓰이지 않고 `CharPhrases_WellFormed_AndKeyedByCurrentGloss` 가 실패한다. 그때는 줄을 지우기만 하지 말고 새 훈으로 a·b·d 를 다시 쓴다
  (지우기만 하면 그 글자가 든 이름의 뜻 줄이 사라진다 — 이름 사전 조합에서 30개를 넘으면 `NamePageCombos_AlmostAllHavePhrase` 가 잡는다). 이름에 피하는 글자는 넣지 않는다
- **data/name-pair-phrases.json**: 이름 사전(/name)의 조합 문장 가운데 결과 화면에 올릴 것 4,685이름·10,932쌍(2026-12-30) — 손으로 고치지 않고 `python -X utf8 scripts/build_name_pair_phrases.py` 로 만든다(`--check` 로 대조).
  빼는 것은 세 가지: '이름'을 꾸미는 꼴이 아닌 문장, 부풀린 말, `scripts/name-pair-exclusions.txt`(읽고 고른 774쌍 — /name 문장을 고치면 그 줄을 지운다. 두음만 다른 두 이름은 함께 뺀다)
- **data/combo-meanings.json**: 한자쌍 자연어 뜻 32,708쌍 (LLM 배치 윤문 + 소량 인라인, 런타임 비용 0. 2026-12-30 乺(솔 솔) 51쌍 중 48쌍을 다시 씀 — 이 글자의 솔은 쓸어 내는 솔이지 소나무가 아니다(유니코드 풀이 '칠하는 도구·땅 이름'). 말끔함·정갈함 결로만 쓰고 소나무·푸름은 우리말 이름(한솔·해솔)의 대표 뜻에만 — `ComboMeanings_Sol_NoPineWording`. 2026-12-11 nq1209 재생성의 새 쌍 54개·문장 교체는 손으로 — 조합이 바뀌면 새 쌍만이 아니라 1순위로 올라온 기존 문장과, 같은 쪽 네 칸 + 대표 뜻 사이의 비유 낱말(N처럼·N 같은)·머리 어절도 기점과 대조할 것(이주·리주 '구슬처럼' 등 12쪽을 이렇게 잡았다 — `ChangedPages_1211_NoRepeatedSimileOrHead`). 2026-12-08 weak 17자 재생성의 새 쌍 30개와 문장 교체 6쌍(俊霽·齊娥·齊馜·制彬 — 같은 페이지 머리·끝 겹침,
  輝昷 '얼굴' — 받치는 훈 없음, 制銀 — 같은 페이지 '은빛처럼' 겹침)과 반박 검토 뒤 은제·제은 세 쌍(銀齊·銀制·制銀 — 은제 네 칸 중 셋이 은 비유·'맑'이었고
  制銀 은 말 순서만 바꿔 霽銀 의 맑은 은빛을 되풀이했다 → 銀齊 '귀한 바탕을 가지런히 갖춘'·銀制 '스스로를 절제하며 값지게 다듬어 가는'·制銀 '절도 있는 몸가짐으로 귀하게 쓰이는')은 손으로 썼다. 같은 페이지 겹침은 머리·끝 네 글자만이 아니라 비유 명사(은빛·옥처럼)도 손으로 볼 것. 2026-12-01 이름 품질 묶음의 새 쌍 367개와 대표 훈을 바꾼 允·兌·原 쌍 312개는 손으로 썼다. 2026-10-27 성별 표 전면 적용 재생성의 새 쌍 3,507개는
  API 없이 서브에이전트가 손으로 썼고(샤드 6개, 같은 페이지 문장 중복 검사), 11쌍은 같은 독음·훈 쌍의 기존 문장을 재사용, 有率 1건 문장 교체. 같은 날 후속 검증(문장 정독)으로 기존·새 쌍 문장 손질 — 1순위로 올라 페이지 맨 위 뜻이 된
  사물형 문장(柱露·基旭·世明·璱敏·旭眞·鐵環·柱湛·晶帝·亞暹), 같은 페이지 같은 문장(有鍾=有鐘·鍾銘=鐘銘 — 같은 훈 쌍), 같은 머리·끝 겹침(寅星·炫圭·圭東 등), 받치는 훈 없는
  낱말(敏尙 슬기·至曉·曉至 지혜·李仰 매화), 새 쌍 0. 2026-10-22 자원오행 전환 재생성 때 Sonnet 5.5 배치로 5,009쌍,
  두더지 검수 뒤 211쌍은 손으로 씀 — API 크레딧 소진. 2026-10-26 B1 재생성 새 쌍 42개(努 19·珊 23)는 `build_combo_meanings.py --resume --model claude-sonnet-5-5
  --thinking between_tools` 배치 — 입력 26,571·출력 774 토큰, 약 $0.03. 같은 날 보완 단계 두더지 재생성의 새 쌍 17개(沕結·紏燦·瀣朗·裕土 등)도
  같은 설정 배치 — 입력 10,785·출력 291 토큰, 약 $0.01. 같은 날 부정 훈 정리 재생성의 새 쌍 4개(文岒·柱驛·羅黚·馭玲)도 같은 설정 배치 —
  입력 2,545·출력 72 토큰, 약 $0.003. 이어진 보완(검증 지적) 재생성의 새 쌍 4개(㦐羅·羅㦐·多濔·待濔)는 손으로 썼고, 공개 휘겸 4순위 輝嗛 문장이
  1순위 輝謙·대표 뜻과 같은 문장이라 손으로 바꿨다(嗛 '겸손할' 유지 — 같은 페이지 조합 뜻 중복 쪽수 52→51). 같은 날 '남긴 칸' 처리 재생성의 새 쌍 12개
  (敔玲·殷璽·璽馧·璽昷·璽殷·娜璱·娜瑟·率斌·乺斌·璱斌·璱賓·馜娜 — 확장 영역 쌍이 빠진 칸)도 손으로 썼고(배치 비용 0 — 재생성에서 새로 보인 13쌍 중 璽蘗(새벽 4순위)은 옛 배치 뜻이 이미 있었다), 羅黚(라겸 3순위)·文黚(문겸 3순위) 배치 뜻이 黚 '검누를' 훈을
  반영하지 않아 '그윽한 검누른 빛을 널리 펼친'·'검누른 빛처럼 그윽한 글의 품격을 지닌'으로 고쳤다. 같은 날 성별 오분류 정리 재생성의 새 쌍 26개(남자 빈 이름 3~4순위의
  彬·斌 쌍 — 佑斌·宇斌·規斌·亨斌·岔彬·槎彬 등, 瑤恩 은 옛 뜻이 있었다)도 손으로 썼다(배치 비용 0 — 斌 쌍은 '안팎·겉과 속·고루' 결로 같은 쪽 彬 문장과 겹치지 않게,
  炯彬 은 亨·衡 를 되돌린 뒤 화면에 안 나오지만 남겨 둠). 찬빈 1·2순위 燦彬·燦斌 이 같은 문장('눈부시게 빛나는 찬란한 존재')이라 燦斌 을 '겉과 속이 함께 찬란히
  빛나는'으로 바꿨다(같은 페이지 조합 뜻 중복 쪽수 51→50 — 남은 예 태빈 太彬=泰彬 '크고 찬란하게 빛나는'). ⚠️ `python -I` 는 PYTHONIOENCODING 을 무시해 Windows 콘솔(cp949)에서 끝 샘플 출력이
  UnicodeEncodeError 로 죽는다 — 파일은 그 전에 저장되니 결과 수(완료/오류/만료)만 확인하고 다시 돌리지 말 것. `python -I -X utf8` 로 돌리면
  콘솔 출력도 UTF-8 이라 죽지 않는다. 키가 사용자 환경변수에만 있으면 PowerShell 에서 프로세스 환경으로 옮겨 돌린다 — 키 값을 출력하지 말 것).
  ⚠️ `data/creative-name-meanings.json`(대표 뜻 원천)에는 손질 항목이 많다(외래 이름 어원 71·순우리말 16+72·潤·朗·蘭·西 손질 82, 2026-10-22) —
  `build_creative_meanings.py`를 다시 돌리면 덮어써지므로 돌리기 전에 손질분을 따로 보존할 것.
  2026-12-01 부터 이 파일의 뜻은 /name 빌드 확정 뜻(name-seo `mean`)과 같다 — 빌드가 모순으로 바꾼 220명을 빌드 뜻으로 되써 창의 탭(런타임 `CreativeMeaningData`)과 /name 이 같은 문장을 낸다
  (덤프 창의 탭에서 /name 뜻과 다른 이름 61 → 2명 — 일부러 비운 노아·순우리말 가람). 재생성 뒤 다시 갈라지면 같은 방법으로 되쓴다(빌드 뜻을 json 에 넣고 재생성해 name-seo 바이트 그대로인지 확인).
  2026-12-08 결정 11-3: 상위 10 에 보이던 25명의 과장('세상을 다스리는'·'하늘 아래 으뜸'·'영웅')을 1순위 조합의 훈을 살린 담백한 문장으로 바꿨다(理 는 '이치'로 풀지 않는다 — `CreativeMeanings_Decision11_3_NoExaggeration`).
  2026-12-14: /name 은 대표 뜻 뒤에 '이름'을 붙이고 검색 설명은 "'{뜻}' 뜻으로 풀이합니다"로 실어, 뜻이 '-처럼'·'-게'·'-의'·'-로'로 끝나면 문장이 깨졌다 — 80명(공개 32)을 관형형('… 같은'·'…을 지닌')으로 고쳤다
  (창의 뜻 18명·조합 뜻 62쌍, 창의 뜻이 대표인 이름의 1순위 카드 8쌍도 대표 뜻과 같은 문장으로). 빌드 결과를 `frontend/tests/name-mean-ending-1214.test.mjs` 가 본다 — 새 뜻도 관형형으로 맺을 것
  `NameSeoFlagTests.CreativeMeanings_SameAsNameSeoMean` 이 json 의 이름 전부(name-seo 에 있는 이름)를 name-seo mean 과 대조한다 — 일부러 다르게 둘 이름은 그 테스트의 허용 목록에 까닭과 함께(지금 0명).
  외래 이름 뜻은 **어원 문장**만 쓴다 — '{언어}로 {뜻}{이라는|라는|다는}'(히브리어로 신이 더하신다는·아일랜드어로 곱게 태어났다는). 이름 사전·성경 본문에
  실린 표준 풀이만, 갈리거나 불확실하면 비운다(S7 — 하엘 '하늘처럼 넓고 포근한'·다엘 '차처럼…'·요셉 '세상을 환히 밝히는' 같은 한자 풀이식 뜻 23명을 비우고
  14명을 어원으로 바꿈, 뜻이 없던 29명에 어원). 이름 사전이 '전해지는 풀이'로만 적는 어원은 '…라는 풀이가 전해지는/있는'(라이언·에스더).
  `NameSeoFlagTests`가 어원 문장이 외래 목록 밖 이름에 붙는 것을 막는다.
  순우리말(pk) 이름 뜻은 **한글 이름의 뜻**만 쓴다(S7 — 구름 '차갑게 빛나는 옥빛 기품'(玖凛)·노을 '옥빛처럼'(璐)·해솔 '바다처럼'(海)처럼 한자 조합 훈에서
  온 뜻 72명을 PureKoreanNameEngine 사전 풀이 기준으로 바꿈. 발행 블로그가 인용한 다온·한결은 그대로). build 는 pk 이름을 조합 뜻으로 모순 교체·빈 뜻
  폴백하지 않고, pk 뜻이 자기 조합 뜻과 같으면 실패한다
- **data/foreign-given-names.json**: 조합 없는 /name 이름 중 외래 이름 125명(이름 → 갈래 성경·서양·일본·조어·갈래 여럿, 사람 검토 목록).
  조어 = '-엘'처럼 외래 요소로 한국에서 지은 이름(하엘·라엘 — 원어 이름 없음, 블로그 12편 '한국 조어계'). 3음절은 `build_insight_three_syllable.py`의
  '외래' 58명과 같다. `dump-name-flags`만 읽는다(런타임 미사용). 이레·그린·드림·나나·이든(순우리말 사전) 같은 이름은 넣지 않는다(고유어·기원 갈림)
- **data/pure-korean-name-overrides.json**: /name `pk` 판정의 가감 목록(사람 검토, 2026-10-22 S7). exclude 14 = 순우리말 사전에 있지만 한자어 낱말
  (소망·미래·다정·미소·수련·진솔·강해)이거나 한자 이름으로 흔한 이름(예린·하린·예나·한나·보미·가야·마리), include 15 = 사전에 없지만 '별'이 고유어라
  한자 조합이 소리만 맞춘 이름(한별·은별·예별… — 別·莂·潎·炦에 별(星) 뜻이 없다). exclude 는 `dump-name-flags` 와 런타임 순우리말 추천
  (`PureKoreanNameEngine.RuntimeExcludedNames` — 2026-12-01, 추천에서만 뺀다)이 함께 읽고, include 는 `dump-name-flags` 만(/name 전용 — 사전에 없는 이름이라 추천에 넣지 않는다)
- **/hanja·/name 정적 데이터의 플래그 필드 (2026-10-22 S7)** — 값은 모두 1, 아니면 키 생략:
  - hanja-seo.json `nf` = ForbiddenNameHanjaSet(불용 — 이름 생성·추천·/evaluate 배정에서 빠지는 글자, 1,188자 — 2026-11-25 불용 12차 +197), `wk` = WeakGivenNameHanjaSet(뜻이 약해
    동음 대안이 있으면 양보 — 배제 아님, 933자(2026-12-08 결정 7 +4, 2026-12-08 덤프 재심사 +17, 2026-12-02 遊 +1, 2026-12-01 이름 품질 묶음 +30 — 그 전 881 = 2026-11-25 불용 12차로 4자를 옮긴 뒤), nf 글자에는 안 붙음). `dotnet run -- dump-hanja-quality`(루트 hanja-quality.json) → `build_hanja_seo_data.py`
    (덤프 없으면 실패). 화면에서 '이름에 피하는 글자'는 nf 만 — wk 를 피하는 글자로 쓰지 말 것. 글자 단위 판정이라 독음마다 다른 훈(烋 휴·효)은 구분하지 않는다
  - name-seo.json `pk` = 한글 이름으로 쓰는 순우리말 이름(120명, 조합 유무 무관 — ND-3 '한자로 쓴다면(참고)', '추천 1순위' 없음) =
    PureKoreanNameEngine 내장 사전 − exclude + include(`data/pure-korean-name-overrides.json`, `PureKoreanNameEngine.IsPureKoreanSeoName`).
    `fx` = 한자 조합이 없고 외래 목록에 있는 이름(125명 — 뜻 있는 71명은 어원 문장, 54명은 뜻 없음 — 화면은 '어원이 분명하지 않아 뜻풀이는 적지 않았습니다',
    fx 서사(story)는 한자 훈으로 지은 문장이라 /name 이 내지 않는다). pk 와 fx 는 겹치지 않는다. `dotnet run -- dump-name-flags`(루트 name-flags.json — 갈래·영한 이름 지도 교차 확인 en 포함) →
    `build_name_seo_data.py`(덤프 없는데 기존 출력에 플래그가 있으면 실패, fx 인데 조합이 있으면 실패)

### 글자 품질 세트 (HanjaData.cs 인라인, 2026-07-02 기준)
- **ForbiddenNameHanjaSet 1,190자**(적재 9,105자 중 1,188자 — 2026-11-25 불용 12차 +197, 그 전 991) — 명백 부정 훈 하드 배제. 생성·추천 경로, /evaluate 배정(HanjaSelector)·후보 표, /name-analysis 후보 카드
  (`HanjaSelector.OrderForDisplay` 상위 10 — 2026-10-26 B8, 옛 '평가/분석은 통과'는 S4-2 전 문구)에서 모두 빠진다. /hanja 사전에는 남아 '이름에 피하는 글자'로 표시 —
  雌(암컷 자)는 2026-10-22 S3 weak 로는 박영자(여)=映雌 배정이 남아(weak 는 양보) S4 에 여기로 옮겼다(대체 배정 慈 — 姿→紫 는 S4 자원오행 전환 효과).
  호환 코드포인트는 NFKC 정규형 조회로 자동 차단 (리터럴 등재 금지 — NFC 정규화 회귀 전력). `IsWeakGivenNameHanja`도 같은 폴백.
  2026-10-26 부정 훈 정리부터 두 세트의 새 글자는 `"\u6841"` 같은 C# 유니코드 이스케이프로 적는다(주석에 글자·훈·선례) — 감사 스크립트가 세트를 읽는
  `scan_weak_name_candidates.extract_charset_from_cs` 는 이스케이프를 글자로 푼다(전에는 리터럴만 읽어 이스케이프 글자를 감사 B·D·E 가 못 봤다)
- **WeakGivenNameHanjaSet 933자**(세트 = hanja-seo wk — 2026-12-08 결정 7 五·冶 + 두더지 爺·弙 +4(/name 조합 51명·1순위 9명(리오·마야·사야·다야·루야·비야·시야·유야·종오), 멈춘 글자 琊·吳 — 땅·나라 이름 훈), 그 전 929 = 2026-12-08 덤프 재심사 +17, 그 전 912 = 2026-12-02 遊 +1, 그 전 911 = 2026-12-01 이름 품질 묶음 +30, 그 전 881 = 2026-11-25 불용 12차로 4자를 옮긴 뒤. 2026-10-27 두더지 +44 — 産 은 이미 있던 글자, 같은 날 후속 夛 +1) — 부정은 아니지만 이름 뜻으로 약한 글자(사물·허사·신체·친족 훈)
  감점. 배제가 아니라 동음 대안 있을 때만 양보 → combos 소실 없음.
  2026-12-08 **덤프 재심사 weak +17**(dc9f437 dump-gen 심사 — 쌍둥이 카드 나율 娜嵂·아름 娥凛·윤채 允婇·윤제 允際·주훈 勲, 희귀 성씨 칩 나 柰·안 案, 필수 글자 름 칩 凛·凜 이체 중복,
  standard 온주 熅周): 嵂 矞(가파를·송곳질할) · 勲 塤 壎 獯(勲 은 勳 의 일본 신자체) · 凛(凜 의 이체) · 婇 埰 · 妘 鄆 鄖 · 際(이음새) · 柰 来(어찌·간체) · 案(책상) · 熅(숯불).
  넣지 않은 글자: 彗(대체가 낫지 않음)·萊(2026-07-02 경계 글자)·五·冶·圪·妃 등(저장소 밖 결정-1208.md 7번 — 五·冶 는 2026-12-11 넣음(위 +4), 圪·妃 는 넣지 않기로 정함). 배정 격자(음절 489 × 성별 3 × (생년월일 없음 + 용신 5)) 8,802칸 중 66칸
  (름·늠 凜 36·율·률 律·溧·훈 勳·채 彩·采·운 惲·雲·제 齊·온 昷·내 木 萊 3칸 — 경계 글자라 멈춤), 두더지 1라운드 수렴. hanja-pick 음절 파일 12개(index.json 그대로 — 먼저 보여 드리는 글자 264),
  /name 조합이 바뀐 이름 41명(공개 33)·1순위는 은제(恩際 → 恩齊) 하나·점수·서사 0명, 새 쌍 45개 중 뜻 없던 30쌍 손으로(comboMeans 19,417 → 19,419).
  ⚠️ /evaluate 점수도 움직인다(산식 그대로, 배정 글자가 바뀐 몫): 66칸 중 자원오행이 바뀐 칸 19·획수가 바뀐 칸 25 — /name 2음절 이름 중 이 음절이 든 450명 × 성별 3 × 2019~2024 용신 갈래마다 12날(성 김·시각 없음)에서
  종합이 바뀐 행이 날짜 분포로 가중 8.5%, 폭 −15 ~ +10(운서(여·土) 妘書 84 → 惲書 69). 생년월일 없는 평가는 1,350행 중 1행. dump-gen(이 갈래만): 쌍둥이 1,977줄(1번 세트 이름이 바뀐 호출 101/357), 필수 글자 름 칩 2,362줄, 희귀 성씨 칩 308줄(柰 → 梛·案 → 雁), standard 상위 10 40줄·6호출(온주 熅周 → 昷周), Top Pick 0.
  회귀 `WeakGivenNameHanjaTests.Review20261208_*`·`RequiredCharGloss1208Tests` 름 칩.
  2026-12-02 **遊(놀 유 — 빈출) weak**(사용자 결정 '추천대로' — 12/01 결정 대기, 玩·翫 '희롱할' 선례): 由 를 뺀 '유' 줄 土 빈출이 遊 하나라 용신 土 배정이 遊 로 갔다(Top Pick 유주 遊珠·태유 兌遊).
  土 날의 그 자리는 같은 줄 빈출 有(있을 유 — 水, 줄에 土 빈출이 더 없다). 재생성: /name·comboMeans 바이트 그대로(조합에 없던 글자), hanja-seo wk +1, hanja-pick index
  먼저 보여 드리는 글자 265 → 264, 감사 A~F PASS(E·E2 0). dump-gen(기점 bb1787c 같은 격자): 遊 657줄(+ 쌍둥이 '한자 뜻' 844줄) → 0, 有 212 → 918줄, Top Pick 유주 遊珠 62 → 0·
  유주 有珠 0 → 97·태유 兌有 0 → 26회, smart 1,699줄(이름 1,564)·희귀 성씨 1,130줄·이중 이름 10줄 바뀜, 쌍둥이 호출 273/357 의 세트 구성이 바뀜(土 날 遊 대신 有 라 '유' 이름 점수가 올라
  유주 12 → 178·유진 16 → 113줄), 새로 오른 글자 0(두더지 1라운드 수렴 — 필수 글자 짝 '유'·/name 은 그대로). 희귀 성씨 같은 소리 부류 12성 상위 10 겹침
  (`Rare_SameSoundClassSurnames_NoLongerIdentical` 격자 — 기준은 건드리지 않음): 봉-반 최대 6 → 7(남·strong, 기준 8), 8개 이상 쌍 none 2 → 1·여 soft 3 → 2·남 strong 3 → 5(그때 테스트 기준 6·12).
  有 는 遊 자리를 1:1 로 물려받지 않는다 — 획수(6획)가 적어 조화가 올라(최 + 여아 2025-03-02 강한 톤 유주 遊珠 76 → 有珠 82) Top Pick 에서 有 가 든 호출이 654 중 63(遊珠 62·兌遊 1) → 123(有珠 97·兌有 26, 19%)이고
  하주 夏珠 30 → 2·원선 36 → 24·영지 映至 5 → 0 자리까지 가져갔다. standard 상위 10 은 兌遊 154 → 兌有 253줄·峻有 0 → 47·有修 0 → 73·仙遊 119 → 仙有 57. 실명(10명 이상) 비중은 20,104 → 20,099/27,330 그대로 —
  결정 범위(넣으면 有 로) 안이라 고치지 않았고, 인계 결정 13(Top Pick 쏠림 보류)을 다시 잴 때 함께 볼 것.
  회귀 `WeakGivenNameHanjaTests.Decision20261202_*`.
  2026-12-01 **이름 품질 묶음 weak +30**(생성 결과 덤프 `dump-gen` 심사 결정표의 후보 16자를 하나씩 재생성 → 감사 → 덤프 음절 통계로 시험, 두더지 4라운드 수렴): 후보 15자 由·津·硏·童·微·器(빈출)·
  涯·避·寺·姉·婽·磨·蹕·乼·嵃, 두더지 15자 震·齧·唫·睚·射·姊·郾 / 獅·姒·鄢·噤·渫·磑 / 麝·漄. 遊 는 결정 대기였다가 2026-12-02 넣었다(위). 李(오얏 — 이름 자리)는 넣지 않았다 — /name 1순위 91명이 바뀌고 利 '날카로울 리'가 75→265쌍(사전에
  '이로울' 훈 없음). 재생성: /name 1순위 156명(공개 89)·칸 하나라도 365명, 새 쌍 367개(손으로 — 같은 페이지 문장 중복 검사), 1순위가 바뀐 이름의 뜻·서사 손질(津 '나루·건너·물길'·器 '그릇·담아' 결 69명 등),
  hanja-pick index 먼저 보여 드리는 글자 271 → 265. 반박 검토 뒤 1순위 변경 여부와 무관하게 빠진 글자가 기점 조합 어디든 있던 364명(공개 263)을 다시 읽어 津 '건너·이어주·다리·물길'·
  器 '담아·크게 쓰일' 결이 남은 뜻 17명·서사 24명을 더 고쳤다(우진·현진·진호·진혁·진웅·명진·은진·휘진·진온 등 — 리포트 표 boy-names-top50 우진·unisex-names 현진은 audit_insights_tables --fix).
  ⚠️ **필수 글자 짝 음절 풀**: 처음 구현은 양보한 대표 글자의 점수로 음절을 줄 세워, 津·涯·童·微 가 용신 오행(+350)을 주던 날짜에 진·애·동·미가 풀 80칸에서 통째로 빠졌다
  (김 + 서 첫 자리 2025-03-02 진 15위 → 190위. 기점 8b8449c 대비 격자 김·음절 159·first/last·성별 3·출생일 14 = 13,356호출에서 결과 줄 544,129 → 540,521, 출생 1,000명 이상 이름
  696번 빠지고 128번 듦 — 서진·우진·유진·예진·진우·하진·동현). 지금은 `RequiredCharEngine.RankByReading` — 음절 점수 = 약자 포함 최고점, 보이는 글자만 양보. 같은 격자 결과 줄 551,628,
  실명(10명 이상) 211,655 → 215,818, 출생 1,000명 이상 30,239 → 31,006, 상위 10 의 실명 비 0.518 → 0.521(기점 대비). 그 전부터 있던 약자도 같은 규칙이라 雨·友(우)·商(상)·願(원)·命(명)처럼
  약자가 최고점인 음절이 앞으로 와 지우·연우·현우·서우·우진이 늘고(우 짝 +3,735줄) 범·단·효·청 짝이 줄었다(13,077호출의 구성이 바뀜). 덤프 필수 글자 줄 414,132 → 428,414,
  짝 '진' 9,234 → 9,046·'애' 7,223 → 6,738(처음 구현은 0·0). 회귀 `NameQualityMeaning1201Tests.RequiredChar_*`·`RankByReading_*`·`ToolAccuracyRegressionTests` 의 김·여 행 하한 5.
  ⚠️ **기본 추천 풀(NamePoolEngine)**(2026-12-02 사용자 결정 2 '추천대로' — 필수 글자처럼 음절을 약자 포함 최고점으로): 대표(보이는 글자의 근사)는 그대로 약자 −3000 으로 양보하고,
  음절 점수는 `NamePoolEngine.SyllableScore` — 그 독음 후보 글자 전체(약자 포함)의 관련도 + 제 가산 최고점(필수 글자 짝 음절 풀 `RequiredCharEngine.RankByReading` 과 같은 값 — 회귀가 사전 전체로 대조).
  대표가 약자로 남는 음절(토·녀·북 — 대안이 없거나 약자 감점 3000 을 넘게 낮음)만 감점을 진 옛 점수. 키워드 음절(`ApplyKeywordHanja`)도 같은 값이라 키워드 한자로 바꿔 보인다고 뒤로 밀리지 않는다(옛 코드는 키워드 한자 자신의 점수).
  대가(결정 2 가 받아들임): 음절 점수에 약자 자신의 Core(+2100)·오행·성별·톤 가산이 든다 — 革/爀 결정(2026-07-15 — 풀 점수의 가산은 배정 글자를 따른다)과 부딪힌다. 카드의 약자는 0 그대로.
  부족(3개 이하)·과다 오행 조합 × 성별 × 톤 2,088가지를 훑으면 옛 규칙의 풀 상위 45 밖이던 54음절이 들 때가 있고(미 769가지·이 687·동 488·나 459·빈 437·우 402 …), 592가지에서는
  1,000점 넘게 오른 음절이 든다(빈·나·림·와·왕·물·손·별 — 대표보다 높은 약자 글자의 관련도(Core +2100 등) 몫. 감점 강도 계약은 이제 보이는 글자 고르기에만 걸린다).
  태연 0줄의 원인: 硏 weak 뒤 부족 오행 金·水 날(dump-gen 2026-01-20)에 '연' 대표가 硏(金 +350·빈출) → 沿(水 +350·빈출 아님, 관련도 −295)으로 바뀌어 풀 45칸 밖(중립 톤 66~68위)으로 밀렸다.
  측정(기점 bb1787c, standard 상위 10 — 측정 메모는 스크래치 q1202/pool): ① dump-gen 두 날짜 654호출: 1위 바뀐 호출 405·상위 10 순서 645, 태연 0 → 86줄(여·2026-01-20·중립 89성 중 86성 상위 10, 그중 74성 1위·Top Pick, 카드 泰蓮),
  출생 1,000명 이상 줄 3,336 → 3,382, Top Pick 의 출생 1,000명 이상 157 → 405, 실명(10명 이상) 6,540 그대로, 성별 노트 줄 289 → 326, smart 밖 엔진 8종 바이트 그대로.
  ② RecommendationService 직접(성 김·이 × 성별 3 × 톤 3): 균등 100날짜 1,800호출 — 출생 1,000명 이상 줄 7,216 → 7,641, 1위가 1,000명 이상 519 → 638, 서로 다른 이름 419 → 412, 1위 바뀐 호출 760.
  오행 프로필 95개 1,710호출 — 6,594 → 6,794, 1위 507 → 575. ③ 키워드 격자(성 5 × 날짜 2 × 성별 3 × 키워드 26묶음 = 780호출): 키워드 이름 줄 1,879 → 1,908, 출생 1,000명 이상 줄 3,563 → 3,566, 1위가 1,000명 이상 212 → 458.
  같은 날 먼저 넣은 안(2dc9040 — 약자 가산이 대표 이상일 때만 약자의 글자 품질을 빌림)은 ①의 두 날짜에서만 나아 보였고(1위 변동 99) ②에서 7,134·6,395 로 기점보다 줄었다(반박 검토 — 결정 원문대로 되돌림).
  /name 재생성 체인(dump-name-combos·scores·flags)은 NamePool 을 부르지 않는다. 회귀 `NamePoolWeakYield1202Tests`.
  근거는 HanjaData.cs 같은 날 블록,
  회귀 `WeakGivenNameHanjaTests.NameQuality20261201_*`.
  2026-10-26 B1 재생성 두더지 검수(인명용 목록에 data-naver.csv 를 더해 +500 을 받은 50자 중 조합·1순위에 오른 글자, 3라운드 수렴):
  불용 妮(계집종 — 婢 선례), weak 弩(쇠뇌)·穏(穩의 일본 신자체 — 稳 선례)·腦(골)·醲(진한 술)·矑(눈동자)·笯(새장) — 근거는 HanjaData.cs 주석,
  회귀는 `WeakGivenNameHanjaTests.MoleAudit20261026_*`. /name 조합에서 늘어난 글자는 努(힘쓸 — 0→19쌍) — 珊(산호 — 17→40쌍, 강산=江珊·태산=泰珊·
  산하=珊河로 江山·泰山·山河 탈락, 산호·호산·윤산 1순위 珊)은 같은 날 보완 단계에서 珊·瑚 를 Female 로 고쳐(아래 '산호' 키워드) HEAD 와 같은 17쌍으로 되돌림.
  2026-10-26 B6 보완 두더지 검수(배포 검증 vb — 惓·斯): 약자 양보(B6)·인명용 목록 보강(B1) 뒤 /evaluate 1순위가 바뀐 칸을 **희신·기신까지 넣은 격자**
  (독음 × 성별 3 × 생년월일 없음·용신 5 — /evaluate 와 같은 인자, 옛 regen 격자는 용신만 넣어 청(남·金)=婧 을 蜻 으로 적는 등 실제와 달랐다)로 HEAD 와
  대조해 4라운드 수렴 + /name 재생성 E 목록 2라운드: weak 33자(惓 삼갈/싫증날·斯 이 사/천할 사·呝·喞·諠·褪·枙·泐·挒·厓·崕·羔·鷿·兎·兔·兜·鑞·勿·肋·颲·僻·
  刪·萵·荄·剷·酸·廨·釵·姟·杜·枓·侅·孩), 불용 3자(戹 좁을/재앙 액·訛 그릇될·痘 역질). 근거는 HanjaData.cs 블록 주석, 회귀는 `MoleAudit20261026B6_*`·
  `OpsVerificationRegressionTests.Select_MoleRound_*`·`Evaluate_MoleRound_ReportedCases`(김권우 남·土=淃, 박사랑 여·金=砂). 멈춘 칸: 모(여·土)=旄(깃대 장식 —
  뒤 후보 姆 유모·嫫 추녀 — 嫫 는 아래 부정 훈 정리에서 불용), 액=扼(누를 — 후보가 겨드랑이·조를뿐인 이름 0개 음절), 두(木)=紏(고할/노랑실)
  2026-10-26 **운영 검증 부정 훈 정리**(최항준(남, 생년월일 없음)=桁 '차꼬'·/analysis 후보 犴 '들개/감옥'·蠢 '꿈틀거릴'·旱 '가물'·嗽 '기침할', 인명용 합집합으로
  새로 인명용이 된 睾 '불알'): 전 독음(483) 덤프 — /evaluate 배정 격자(독음 × 성별 3 × 생년월일 없음·용신 5, 희신·기신 포함)와 /name-analysis 표시 상위 10
  (`OrderForDisplay`, 독음 × 글자 3,851쌍)을 눈으로 전수 대조하고 부정 낱말로 한 번 더 훑었다. 불용 9차 113자·weak 54자(3라운드 수렴 + /name E 1라운드) —
  불용은 형구·감옥(桁·梏·桎·釱·轞·圉·懲)·병(疥·癨·疸·瘰·癧·痳·癕·癰·癈·癥·症·瘋·瘀·疙·癃)·죽음·장례·제사(殑·椁·槨·窀·邙·窆·翣·縗·髽·殉·殲·殍·祊·膰·餽)·
  더러움(溏·濘·霉·粕·衊·黷)·천함·나약·가난(儓·懦·孱·窄·貶·趜)·도둑·거짓·비방(虜·刦·刧·剽·拐·俘·賂·詑·詃·諜·謞·訐·捓·揶)·잘못·다툼(忒·逆·悖·很·迫·爭·戰·傝)·
  재앙·훼손·슬픔(旱·晘·鴆·蠱·毀·毁·弊·塌·跌·儜·憯·慟·恫·欸·咻·妒)·신체 부정(睾·脧·膣·矇·眇·瞎·瞽·禿·矮·咼·嫫·牸 — 牡 는 보완에서 weak)·해충·불쾌 짐승(犴·蠢·蛣·蠹·虻·蟊·蝥·鵂·豖)·
  어리석음(駑·儢)·문란·교만(嬲·媟), weak 는 嗽·欬(咳 선례)·呶(喧)·啂(乳)·尻(臀)·便(변 자리 '똥오줌' — 편 자리 '편할', 降 선례)·忓(간 자리 '방해할' — 한 자리
  '아름다울')·瀆·淪·捏·埋·堋·煤·焚·燔·爇·刮·獗·慊·趌·俖·弗·祓·訟·譫·翫·戎·柙·壅·邕·嘖·呫·喋·偢·勡·吠·黠·盻·迷·惑·釁·蝕·媪·惘·齪·齷·剃·髰·鰾·矰·轢·咢·酗·鼸.
  선례·노출 위치는 HanjaData.cs 불용 9차·weak 같은 날 블록, 회귀는 `WeakGivenNameHanjaTests.NegGloss20261026_*`·`OpsVerificationRegressionTests.*_NegGlossCleanup_*`.
  같은 날 **보완**(검증 지적 — 정리 뒤 격자·표시 상위 10 을 다시 보니 같은 훈 글자가 남음, 2라운드 수렴): 불용 +6 — '벗을' 부류가 두 세트에 한 글자도 없어
  김단우(남, 생년월일 없음)=胆 '옷 벗을 단'(Male +40 이 旦 을 이김 — 단우 남아 2,914명)·나/라 줄 臝·倮 가 보였다(胆·臝·倮·裸), 侵 '침노할'(침 1순위 6칸 — 迫·掠 선례),
  癩 '나병'(2라운드 잠재); −1 — 牡 '수컷' 은 雄 '수컷 웅'이 인명 빈출이라 weak 로 옮김. weak +23 — 이번에 넣은 글자와 훈이 같은데 빠진 偓(악착할)·燒·爚(불사를)·
  呢·聶·咠·噥(소곤거릴 — 呢 는 /name 니나·다니·대니·라니·루니)·洩·漏·橽(샐)·眄(곁눈질할)·焮·煇(태울 — 煇 는 훈 자리, 휘 자리 '빛날' 이라 불용 아님), 첫 훈은 괜찮고
  부훈이 '음탕할'인 嫖(瀆 선례 — 표 줄 9위는 殍·剽·勡 이 빠진 뒤 새로 듦, 표(土) 1순위는 HEAD 부터), 사물·시설 훈 貥(큰 자개 — 貝 선례)·珬(자개)·櫜(활집 — 弩 선례)·驛(역 — 校 선례), 牡,
  2라운드 鉥(돗바늘 — 針)·鶸(댓닭 — 鷄)·儺(푸닥거리 — 祓)·哪(역귀 쫓는 소리/어찌). 회귀는 `NegGloss20261026Fix_*`·`*_NegGlossCleanup_*` 추가 행.
  바뀐 배정 예: 항(남·생년월일 없음) 桁→貥→恒(貥 '큰 자개'는 항 줄 Male 글자라 +40 으로 恒 을 이겼다 — 보완 weak), 단(남) 胆→旦·湍, 침 侵→寢·駸, 훈(여) 煇→薰·勳, 고(여) 蠱→暠, 겁 刦→迲, 짐 鴆→斟, 특 忒→特, 할 瞎→轄, 폄 窆→砭, 풍(土) 瘋→風,
  망(土) 邙→惘→輞, 체(金) 釱→剃→諟, 독(水) 瀆→黷→讀, 옹(土) 壅→邕→雍. /name 은 HEAD 대비 10명 조합이 바뀜(1순위 0, 바뀐 칸 2~4순위 — 文慊·羅慊·勢慊·輝慊·圉玲(어령은 2순위가 빠져 飫玲·唹玲 이 올라옴) 칸 + 보완의 呢 칸 5명.
  10/26 기준 공개는 라겸·휘겸·다니·루니(pa 없음 또는 지남), 나머지는 개방 대기. 1차의 周亦→柱驛 은 보완에서 驛 weak 로 HEAD 와 같은 周亦 으로 돌아옴, 文鼸 은 1라운드 뒤 weak).
  (이 단계가 '남긴 칸'으로 적었던 눌·핍·괵·뉵·녈·몰·닉·녁·훙·퍅·혹, '부정 훈이 아니어서 둔 칸'의 飫·顳·闥·嗛, 잠재 肛 은 같은 날 아래 '남긴 칸 처리'에서 정리)
  2026-10-26 **'남긴 칸' 처리**(사용자 '남겨 둔 것 다 처리' — 위 정리·보완이 대안 없음·부정 훈 아님·잠재로 둔 글자): 원칙 = 명백 부정(형벌·죽음·병·악덕과 그 선례
  부류)은 그 음절 후보가 0이 돼도 불용, 약한 훈은 weak(대안 없는 음절에서는 남음). 불용 10차 18자 — 吶·訥·吃(말 더듬을 — 啞·聾 선례, 訥言敏行 은 용례일 뿐)·
  偪·逼(핍박할 — 迫)·馘(귀 벨)·衄(코피)·涅(개흙 — 泥·淖, 涅槃 은 입적도 이름)·沒(歿 '죽을 몰' 통용)·薨(훙서할)·殤·殀·夭(일찍 죽을 — 잠재)·匿(慝 과 같은 두 훈
  '숨길·사악할')·惄(허출할 — 飢)·愎(강퍅할 — 很·戾)·肛(항문 — 잠재, 명백 부정 잠재 글자는 넣는다)·笘(회초리 — 鞭·箠, 2라운드), weak 10자 — 飫(물릴 — 惓 선례, 어령 2순위
  飫玲 → 4순위 敔玲)·或(혹 — 허사)·痕(흔적 — 瘢 '흉터'는 불용)·顳(관자놀이 — 額·頰)·肭(살찔 — 肥 선례, 膃 '살질'은 2차 불용 — 눌 줄 유일 글자라 눌=肭 배정은 남음)·
  墊(빠질 — 淪)·諱(숨길 — 秘)·杙(말뚝 — 臬)·弋(주살 — 矰, 2라운드)·肉(고기 — 膚·肥·乳 선례, 재생성 두더지 — 衄 불용으로 다시 본 육 줄 1위·배정 9칸,
  育 '기를'과 관련도 동점이라 코드포인트 순서로 앞섰다 — HEAD 부터). 약자급 같은 훈 잠재 글자(猒 물릴·湎 빠질·肪·腴·駜 살찔)는 넣지 않았다.
  판단만 기록하고 둔 글자: 嗛(겸손할 겸 — 첫 훈 기준①, 부훈 '흉년 들'·'원한 품을 함'은 歉·銜 통가. 嫖 weak 와 달리 첫 훈이 이름 뜻으로 강하고 통용이 부정 쪽이 아니며,
  빼면 겸 줄 대체가 岒·嵰(산 모양)·黚(색)라 더 약해진다 — 라겸·문겸 2순위 등 12명 그대로)·闥(문 — 門 '문 문' 비약자 선례, 달(木) 1순위)·
  黚(검누를 — 색 이름 단독은 약자 선례 없음(黔·黝·緇·玄 비약자) — 라겸 3순위 羅黚·문겸 3순위 文黚 조합 뜻 문장만 '검누른 빛'으로 고침)·겁=迲(자래).
  후보 0 이 된 음절은 괵·녈·몰·닉·녁·훙·퍅·핍(뜻 없는 畐 만)·뉵(뜻 없는 沑 만) — 옛 에·죄·틈·픽·혐·히 와 같은 경로: `HanjaSelector.Select` null(뜻 있는 글자가 모두
  불용이면 뜻 없는 글자로 메우지 않는다 — 사전에 뜻 있는 글자가 처음부터 없는 음절만 옛 폴백), 조화는 'anyFallback' 획수 추정, /evaluate 후보 표·/name-analysis
  후보 카드 0개 + 응답 `noHanjaNote`(`HanjaSelector.NoHanjaNoteFor` — 글자가 모두 불용 '이 음절은 이름에 쓸 만한 인명용 한자가 없어 한글로 두기를 권해요',
  사전 독음 없음(봄·빛) '이 음절은 인명용 한자 독음이 아니어서 한글로만 써요'), 이름 전체가 그렇다면 의미 메모 `ExplanationEngine.NoUsableHanjaMeaningNote`
  ('이름에 쓸 만한 인명용 한자 없음 — 한글로 두기를 권해요' — 순우리말만이면 옛 '한자 매칭 없음 — 순우리말 또는 미등록 발음'), /name-analysis 의 '한자 의미를 부여할
  수 있는 이름' 판정도 후보 카드 기준(몰닉 → 약점 '한자 매핑이 어려운 이름입니다'). 프론트는 `noHanjaNote` 를 그리지 않고 빈 묶음(빈 배열)으로 알아
  "‘몰’ 음절은 이름에 쓸 만한 인명용 한자가 없어 한글로 두기를 권해요." 한 줄을 그린다(`frontend/src/lib/no-hanja.ts` — 두 경우 모두 참인 문장, 같은 안내가 두 번 나오지
  않게). 그래서 백엔드는 후보 0 음절의 묶음을 빼지 말고 빈 배열로 계속 보낸다(필드는 API 소비자용). 같은 날 보완: 후보 0 음절의 불용 글자가
  미학 성별 보너스·의미 카테고리에 들어가 한 응답 안에서 어긋났다(김퍅쁨 남 +3 '한자 성별 선호도가 남자 이름과 잘 맞음' — 愎 Male, 김몰쁨 의미 9 — 沒 카테고리 +20,
  김쁨쁨 7) → `AestheticEngine` 의 두 곳(EvaluateGenderBonus·GetHanjaInfo)이 `HanjaSelector.HasUsableHanja`(= NoHanjaNoteFor null) 가 거짓인 음절을 건너뛴다
  (같은 날 점수 정책으로 후보가 있는 음절의 불용 글자도 제외 — 아래 '주요 유틸리티' HanjaSelector). /name 은 '에'(恚·曀 — 둘 다 불용) + 한자 없는 음절인 외래 이름 5명의 의미 9→7·총점 −2
  (에덴·에릭·에셀·에스더 공개, 에바 2027-03-21 개방) — 에녹·에단·에린·히나 등은 다른 음절 카테고리로 그대로. 회귀 `Aesthetic_NoUsableHanjaSyllable_*`.
  /hanja 독음 페이지도 같은 판정(`frontend/src/lib/no-hanja.ts` isNameUsableRecord — 불용 아님 + 뜻 있음)으로 추천 버튼을 단다: 뜻 없는 글자만 남은
  핍(畐)·뉵(沑)은 버튼 없이 "남은 1자는 사전에 뜻 풀이가 없는 글자라…" + 한글로 두기 안내(옛 조건 '불용 아닌 글자 1개 이상'이라 버튼이 나왔다). 바뀐 배정: 어(水) 飫→唹, 혹 或→熇, 흔(水) 痕→昕, 점(여·土/金) 墊→岾, 익(木) 杙→益,
  익(金) 弋→謚, 육 肉→育(9칸) — 격자(독음 × 성별 3 × 생년월일 없음·용신 5) 214칸, 표시 상위 10 새 글자는 簟 대자리·釴 솥귀·鷁 익조(사물·새 이름 비약자 — 둠)와
  weak 涉·挒·煇·焮·榏 뿐(재생성 두더지 1라운드 뒤 새 글자 0으로 수렴). 재생성(/hanja → /name, 결정성 2회 바이트 동일): /hanja nf +18·wk +10(nf 990·wk 840),
  /name 은 1순위 0, 32명 2~4순위(HEAD name-seo 대비 — 31명은 아래 확장 영역 규칙(새벽은 4순위에 璽蘗), 어령은 飫 weak 로 飫玲 → 敔玲), 대표 뜻·서사·플래그 0명 변경(점수는 위 보완의 '에' 외래 이름 5명만),
  comboMeans 19,575 → 19,541쌍(확장 영역 쌍 등 47쌍 빠짐·13쌍 추가·黚 2쌍 문장 교체), 감사 A~F PASS(E 蘗·敔 — 부정 훈 아님), mean 모순 새로 0.
  공개 이름 중 조합이 바뀐 곳: 나슬·라울·새나·새라·새론·새린·새미·새벽·새별·새빈·새아·새온·새은·솔빈·솔찬·슬빈·슬찬·은새·찬별·찬솔·찬슬·찬울(+ 라겸 3순위 문장).
  회귀는 `WeakGivenNameHanjaTests.LeftCells20261026_*`·`ExtensionArea20261026_*`·`OpsVerificationRegressionTests.Evaluate_NoUsableHanjaSyllable` 등
  `HanjaSelector.Select`(/evaluate·추천·조화 배정)는 감점이 아니라 **비약자 대안이 하나라도 있으면 후보에서 뺀다** — 성별 +40·용신 +100 과 무관
  — 그다음 **CJK 기본 영역(U+4E00~9FFF) 글자가 남아 있으면 확장 영역 글자도 뺀다**(2026-10-26 보완, OrderForDisplay 2순위와 같은 규칙 — 용신 +100 이
  관련도 차이를 이겨 별(여·金)=䭱·새(남)=㘔·니(土)=㦐·슬(火·木)=𩇣·솔(土·金)=䢦 이 의미 메모 맨 앞에 나왔다. 기본 영역이 모두 약자인 글 줄만 확장 㔕).
  (2026-10-26 B6: 옛 −30 감점이 져서 생년월일 없는 남자 지훈·성훈=葷(훈채)·채민=寨·한솔=帥). 대안 없는 음절(녀·댁·몌·북, 보완 두더지 뒤 늑·즉·토 — 늑·즉은 /name 이름 0개, 토는 2개)만 약자 배정.
  /name-analysis·'한자 예' 폴백은 `OrderForDisplay`(약자 뒤로), /evaluate 후보 표는 `UsableByReading`(관련도 순)을 약자 뒤로 — 둘 다 관련도 '성별 값 있음 +5' 포함
  `SelectCombos`(/name 조합)는 약자 없는 조합이 하나라도 있으면 약자 쌍을 **빈칸 채우기로도 쓰지 않는다**
  — 4칸을 채우려 李眼·胎輝·鰓羅가 97명에 노출되던 것(2026-10-07). 전원 약자일 때만 약자 쌍 유지.
  그다음 **두 글자 모두 CJK 기본 영역인 쌍이 하나라도 있으면 확장 영역 글자가 든 쌍도 빈칸 채우기로 쓰지 않는다**(조합 4개 미만 허용 — 새라 → 璽羅 하나,
  2026-10-26 '남긴 칸' 처리). 근거: 사이트 한자 폰트(layout.tsx next/font Noto Serif KR — Google 조각 373개, 2026-10-26 빌드 CSS 실측)의 unicode-range 에
  확장 A 0/6,592·확장 B 0 코드포인트라 㦐·㘔·䭱·𩇣 는 기기 폰트로만 그려진다(OG 카드는 한자를 그리지 않는다). 옛 결과 50쌍(새=㘔 23 등)이 빠지고
  기본 영역 비약자가 약자뿐인 한글(翰㔕 — 글 줄 契 weak·㔕 확장)만 3쌍 남는다(약자 양보가 먼저 — Select 와 같은 순서). ⚠️ 같은 폰트는 기본 영역도
  4,620/20,992자만 담는다 — 조합 글자 798자 중 112자(璱·嗛·黚·馜·唹 등, 897쌍)는 기본 영역이라도 기기 폰트로 그려진다(프론트 몫 — 폰트 교체 검토)
- ⚠️ **weak·불용은 글자 단위인데 훈은 독음마다 다르다** — 烋는 휴 자리 '아름다울'이지만 효 자리
  '거들먹거릴', 乻는 얼 자리 '땅 이름'이지만 늘 자리 '음차'. 다중 독음 글자를 검수할 땐 그 글자가
  실제로 쓰이는 독음의 훈으로 판단할 것. /name 조합 카드(`glossForReading`)와 `dump-combo-glosses`는
  이름 음절의 독음에 맞는 훈을 고른다(첫 훈 고정 시 하늘=乻 "땅 이름 얼" 노출). /evaluate 의미 메모·강점 줄(ExplanationEngine)도
  같은 공용 헬퍼 `HanjaData.GlossForReading`(정규식 = 프론트 glossForReading 글자 그대로 — 테스트가 대조)을 쓰고 괄호 독음도 그 음절이다
  (2026-10-26 B7 — 옛 첫 훈·대표 독음이라 지훈(여)=煇 '煇(훈, 빛날 휘)'). RecommendationService 의 옛 추천 카드 뜻 줄(`BuildCardMeaning`)도 같은 날
  '남긴 칸' 처리에서 같은 헬퍼로 바꿨다(옛 첫 훈: 하늘=乻 '땅 이름 얼'). 창의 실명 기계 뜻(`CreativeNamingEngine.BuildMechanicalMeaning` 의 BestGloss —
  dump-creative-glosses·dump-name-glosses 입력이자 다듬은 뜻이 없는 창의 후보의 런타임 폴백)도 같은 날 같은 헬퍼로 바꿨다(옛 첫 훈: 조=昭 '밝을 소'·탁=度 '법도 도'·
  락=樂 '노래 악'·늘=乻 '땅 이름 얼' — 덤프 기준 창의 글로스 13·이름 글로스 51개가 바뀜. 이미 만든 creative-name-meanings.json·name-stories.json 은 그대로).
  이제 첫 훈을 그대로 쓰는 이름 뜻 소비처는 없다. 필수 글자 카드 칩·엔진 뜻도 2026-12-08 부터 같은 헬퍼다(옛 칩은 사전 훈 문자열 통째 — 다른 독음의 훈이 찍혔다.
  화면 뜻 줄은 프런트 requiredCharMeaning 이 전부터 음절마다 한 조각으로 지었다 — '추천 엔진'의 필수 글자 칩·뜻 계약)
- **CommonNameHanja 322자** — 인명 빈출 가점(+300). 한 독음에 빈출 글자가 하나라도 있으면 /name 조합·라이브 선택 풀이 그 글자들로
  게이트된다 — 혁 줄은 2026-10-22 赫 하나를 넣어 侐(고요할)·焱·焃 동점 경쟁을 끝냈다. 랑 줄은 S4 에 朗(밝을) 하나 — 廊(사랑채)·浪(물결)이
  1순위를 나눠 갖던 것. 浪을 같이 넣으면 Core 가점(+2100)으로 浪이 다시 1순위가 된다(朗은 Core 아님)
- ⚠️ **감점 강도 계약**: 조합/글로스/풀 경로의 weak 감점은 **-3000** — Core_v1 검수 가점(+2000)을
  지배해야 함 (코어셋은 옛 뜻풀이 데이터 커버리지라 약자도 포함, 코어 가점이 품질 경쟁을 이기면 안 됨)
  단 기본 추천 풀·필수 글자 짝 음절 풀의 **음절 점수**는 이 감점 없이 약자 글자의 관련도(Core 포함)와 가산을 그대로 센다 — 감점은 보이는 글자(대표) 고르기에만
  (2026-12-01 필수 글자·2026-12-02 기본 풀 사용자 결정 2, 기본 풀은 대표가 약자로 남는 음절만 감점을 진 점수. weak 절 '필수 글자 짝 음절 풀'·'기본 추천 풀')

### 데이터 로딩
- `HanjaData.cs`: static Dictionary + lock 기반 스레드 안전 싱글톤
- `Program.cs`에서 `LoadExternalData()` 호출로 시작 시 로드
- 대표 훈 오버라이드는 모든 Meaning 기록자 이후(호환 병합·획수(`ApplyStrokeCounts`)·음양·자원오행 적용 직후) 적용 —
  `hanja_meanings.json`이 Meaning을 무조건 덮어쓰기 때문

## 주요 유틸리티

- **KoreanUtils**: 한글 자모 분해, 발음 분석, 리듬 평가, 음절 길이 판정
- **FortuneUtils**: 사주 오행 계산, 획수 기반 자원오행, 음양 판정
- **MorphemeAnalyzer**: 형태소 분석
- **NegativePatternLoader**: 부정적 발음 패턴 로딩 (JSON)
- **HanjaSelector**: 이름 음절별 한자 배정의 단일 진실의 원천 (불용 배제·weak 양보(대안 있으면 제외)·확장 영역 회피(기본 영역 대안 있으면 제외)·빈출 우선·용신 가산).
  쓸 글자가 없는 음절은 `Select` null + `NoHanjaNoteFor` 안내(응답 `noHanjaNote`, 판정 `HasUsableHanja`),
  `SelectCombos` 는 약자 쌍·확장 영역 쌍을 빈칸 채우기로 쓰지 않는다(2026-10-26). 2026-10-27 O3: 조합에서도 대안이 있으면 반대 성별 글자를 빼고(`ExcludeOppositeGender`,
  빈칸은 다시 채우지 않음)·자형 이체자를 한 칸으로 접고(`DistinctGlyphVariants`), 출생일 없는 기본 배정은 `DefaultAssignment`(2음절 = /name 1순위 조합) — '알려진 이슈' 해소 기록
  `IsUsableNameHanja`(불용 아님 + 뜻 있음 — 약자·확장 영역 포함) = '이름에 쓸 수 있는 글자' 단일 정의 — `OrderForDisplay`·`HasUsableHanja`·`TopComboCandidates`·
  `UsableByReading`(FindByReading 을 이 술어로 거른 관련도 순 목록 — 프론트 `no-hanja.ts` isNameUsableRecord 와 같은 술어)이 함께 쓴다
  - ⚠️ **2026-10-26 점수 정책(사용자 승인)**: 사전 글자 전부(FindByReading)를 보던 점수·표시 경로가 `UsableByReading` 만 본다 — **불용 글자는 어디서도 세지 않고,
    약자(weak)는 그대로 센다**(양보는 배정 단계의 일). AestheticEngine 성별 보너스·의미 카테고리·톤 가점(후보 0 음절은 목록이 비어 건너뜀), RankerEngine 자원오행 +8
    (옛 슬=膝·虱·蝨 水 — 성별 보너스·+8 은 같은 날 결정 ③으로 '보이는 한자 한 글자' 판정으로 다시 바뀌었다, '알려진 이슈'), DualNameEngine 대표 한자·뜻(2026-10-28 부터는 UsableByReading 이 아니라 /evaluate 와 같은 용신 배정 `Select` — '알려진 이슈'의 이중 이름 기록), FamilyNarrativeExtractor 부모 이름 뜻(2026-10-28 부터는 음절마다 `Select` 한 자 + 그 독음의 `GlossForReading` — 부모 엔진은 요청 출생일·시각의 용신을 넘겨
    /evaluate 배정과 같은 글자(같은 날 2차 검증 뒤, 용신 인자가 없으면 용신 없음), 옛 UsableByReading 전체는 한 음절의 여러 뜻이 서사에 섞였다), RecommendationService `DetermineNameType`(이름 전체를 독음 하나로 찾는 옛 버릇 그대로 — 실제 영향은 1음절 이름뿐.
    ParentBasedNamingEngine 의 같은 함수는 2026-10-28 에 지웠다 — 부모 후보 NameType 은 방식에서 정한다). 옛 규칙에서 성별 일치를 만든 불용 글자(/name 이름 수): 지=躓 '넘어질'(여 73)·
    겸=歉·鉗(43)·권=勌(40)·라=瘰 '연주창'(16)·나=瘰(11)·회=獪(8)·검=劍·劒(4)·복=蝮 '살무사'(3)·옹=翁·癕·癰(1)·역=癧 '연주창'(1) — 懦 '나약할'은 톤 Strong 쪽.
    ① 단계 /name 재생성(체인 3회 바이트 동일 — 지금 데이터는 ③ 기준): sc 200명(공개 136·개방 대기 64 — 11/01부터 20개 코호트) 변경, 총점 −4 156·−5 35·−2 8·−3 1, 성별 보너스
    +5→+1 155·+1→−4 29·+5→+3 8·+3→−2 6·+3→−1 1·+1→−2 1, 노트 문구 192명(공개 133). 의미 점수(m)·p·r·s·n·pn·조합·대표 뜻·서사·pk/fx·pa·comboMeans·hanja-seo 무변.
    /name 에는 총점 등급·점수 순위가 없어(막대 색은 p·r·s·n·m 기준) 표시 등급이 바뀐 이름은 0 — 메타 설명 '발음·미학 점수 N점'만 200쪽(공개 136) 바뀐다.
    '잘 맞음'·'맞지 않음' 노트가 함께 붙는 이름 1,035→1,161명(공개 735→823), g 음수 136→173명(공개 89→114). 이중 이름은 Emily·Amy(에 = 曀·恚 모두 불용)가
    후보 0이 되고(/dual-name 은 0건 안내 문구를 그린다 — 옛 화면은 말없이 폼만 다시 보였다), 9개 매핑의 대표 한자가 바뀐다(婢 '계집종'→備 Vivian·Olivia·Ivy·Ruby,
    疲 '피곤할'→彼 Peter·Sophia, 媚 '아첨할'→薇 Naomi·Mia, 吐 '토할'→土 Anthony — 이 대표 한자 기록은 2026-10-28 안 1a 로 낡았다: 지금은 출생일·시각·성별마다 /evaluate 와
    같은 용신 배정이라 2025-01-01·시각 없음·영어 이름의 성별 기준 Vivian 飛飛安·Olivia 兀李飛雅·Ivy 雅李飛·Ruby 慺飛·Peter 髲攄·Sophia 昭髲雅·Naomi 羅悟微·Mia 微雅·Anthony 安兎柅). 회귀 `OpsVerificationRegressionTests.Aesthetic_ForbiddenHanja*`·
    `Ranker_HanjaElementBonus_IgnoresForbiddenHanja`·`UsableByReading_*`·`DualName_*`·`FamilyNarrative_MeaningFusion_IgnoresForbiddenHanja`(기대값은 테스트 안에서
    FindByReading + 불용·뜻 필터로 따로 셈 — 검사 대상 술어를 쓰지 않는다). 남은 결정('하나라도 있으면' 규칙·지(여) 노트)은 같은 날 결정 ③으로 정했다
    ('알려진 이슈'의 결정 ③ 기록)
- **NameSeoHanja** (2026-10-26 결정 ③): /name 정적 데이터 한 이름의 성별(`Gender` 60/40 — 프론트 genderSplit 과 경계 10명이 다르다, '알려진 이슈')·조합
  (`Combos` = SelectCombos 상위 4, 2음절·비반복만)·보이는 한자(`DisplayedHanja` = 1순위 조합, 조합 없으면 전부 null)를 정하는 단일 경로 —
  dump-name-combos·dump-name-flags·dump-name-scores 와 `NameSeo_AestheticScores_MatchEngine` 이 함께 부른다

### 품질 감사 스크립트 (scripts/)
- `scan_weak_name_candidates.py` — 사전 훈 전수 스캔 (다중 훈 검수 + 약한 훈 후보)
- `audit_syllable_occupancy.py` — combos 음절 점유 감사 (어색 훈 글자가 음절 상위 점유 탐지)
- `audit_company_variation.py` — **상호 조건 변별력 감사**: 90조합(업종 18 × 톤 5)을 돌려
  톤 쌍 겹침 / 이름 편중 / 업종 겹침 / 개수·중복을 재고 FAIL 시 exit 1.
  ⚠️ 백엔드 리미터가 IP당 분당 60회라 `REQUEST_INTERVAL=1.1`로 페이스를 맞춰 뒀다
- `audit_combo_regressions.py` — **재생성 후 원커맨드 회귀 감사** (`--base REF`, 기본 HEAD):
  A combos 소실 / B 불용 잔존 / C comboMeans 커버리지(코드포인트 단위) /
  D 빈출셋 유일-약자 붕괴(HanjaSelector 풀 게이팅 재현) → FAIL 시 exit 1,
  E 신규 승격 글자 목록(두더지 검수 대상, 훈·weak 표시·샘플 포함), E2 점유 급증 글자(base 에도 있던 글자가 쌍을 크게 늘림 — 늘어난 쌍 ≥ 10·2배,
  `--surge-min`·`--surge-ratio`. E 는 0쌍에서 오른 글자만 보여 珊 17→40쌍을 놓쳤다 — 2026-10-26 보완)
- `audit_mean_combo_mismatch.py` — **대표 뜻·서사 ↔ 조합 모순 감사** (판정은 `mean_combo_check.py`,
  빌드와 공용): 문장에 나온 구체 명사 훈(연꽃·비·별·으뜸·아이)이 페이지 어느 조합에도 없는 한자의 것이면
  모순. `--fail`은 mean 모순 1건 이상이면 exit 1. 형용사(맑·밝·빛나)는 동음 한자가 공유해 참고 수치만.
  형용사 꼴(`adj_forms`, 2026-10-27): 'ㅂ 불규칙'(아름다우 → 아름다운·아름답게 — 嫣 언 26명을 못 잡던 것), ㄹ 어간(어지 → 어진·어질, 가느 → 가는 — 2음절 어간의 ㄴ·ㄹ 꼴은
  낱말 첫머리에서만), 하 어간(형통하 → 형통한·형통히)을 더했다 — 仁 이 빠진 여자 인 17명 '어진', 亨 이 빠진 형 페이지 '형통한'을 놓쳤다. 한 위치에 다른 표시 글자의 형용사가
  걸리면 빠진 글자의 키워드가 가려진다(가형 '형통하게 빛나는'의 빛나 = 炯) — 조합이 바뀌면 빠진 글자의 훈을 손으로도 찾을 것(python -I scripts/mean_combo_check.py 는 자체 시험).
  ⚠️ 남은 사각지대(2026-10-27 후속 검증 — 손으로 고침, 검사기는 그대로): 동사 훈의 어 축약 꼴을 만들지 않는다(勝 '이길' → 이겨내는·이겨나가는 — 승유·승범·유승·대승),
  명사 훈의 뜻말(해오라기 → 백로(서로)·재주 → 재능(재욱)·선비 → 학문(사야)·큰기러기 → 하늘·날아오르(홍석)·나루 → 물살(진용)·영화 → 영광·재물 → 풍요)을 모른다.
  넓히면 build 의 모순 자동 교체 범위도 함께 바뀌니 측정과 함께 할 것. 같은 페이지 겹침 검사도 ratio 0.8 미만의 같은 머리 겹침(0.6~0.7)은 손으로 볼 것
- `audit_gloss_override_text.py` — **대표 훈을 바꾼 글자의 옛 훈 문장 목록** (2026-10-22 潤 '불을'·荷 '멜'):
  `mean_combo_check`가 옛 첫 훈 조각을 자기 키워드로 봐서 통과시키는 문장(潤 '불꽃·타오르', 荷 '짊어지·무게·나르·사명')을
  섹션별로 뽑는다. 읽기만 하고 exit 0 — `--json`으로 받은 목록을 손으로 고친다. 미러 검사는 `--name-seo`·`--hanja-seo`·`--today`
- weak 추가 시 절차: 재생성 → `audit_combo_regressions.py`로 A~D 통과 확인 →
  E 목록 두더지 검수(2~4라운드 수렴, 필요시 점유 감사 TSV 병행) →
  신규 쌍 윤문(소량 인라인 / 대량 `build_combo_meanings.py` Batch) → 재실행으로 C 100% 확인

### /name 데이터 재생성 순서
`dotnet run -- dump-name-combos` → `dotnet run -- dump-name-scores` → `dotnet run -- dump-name-flags`(pk·fx, S7) →
`python scripts/build_name_seo_data.py`(combos·scores·stories·flags 병합) → `dotnet run -- dump-combo-glosses`
(글로스가 name-seo.json을 읽음 — 중간 누락 시 stale). 수록 이름 목록 자체가 변하면 build 2회.
그 뒤 `python -X utf8 scripts/build_name_pair_phrases.py`(평가·추천 결과의 이름 뜻이 쓰는 조합 문장, 2026-12-16 — 안 돌리면 `dotnet test` 의 `PairPhrases_AreInSyncWithNamePageData` 가 실패한다).
/hanja 는 `dotnet run -- dump-hanja-quality`(nf·wk, S7) → `python scripts/build_hanja_seo_data.py` (이 순서가 /name 체인보다 먼저 — name 빌드가 hanja-seo 를 읽는다).
그 뒤 `dotnet run -- dump-hanja-pick`(2026-11 — /evaluate 한자 고르기의 음절별 후보 파일 `frontend/public/data/hanja-pick/v1/`, /hanja 체인 뒤에 돌린다).
⚠️ **한자 데이터(불용·약자 세트·자원오행·획수·성씨 대표 한자 표·뜻·빈출 목록)를 바꾸면 다시 덤프한다** — 안 하면 `dotnet test` 의 `HanjaPickStaticFilesTests` 가 실패하고,
/hanja 체인만 돌리고 이 덤프를 빠뜨리면 프런트 `tests/hanja-pick.test.mjs`(음절 파일 ↔ hanja-seo.json 뜻 유무·불용 표시·획수·자원오행 전수 대조)가 실패한다.
두 번 돌려 `git diff --stat -- frontend/public/data/hanja-pick` 차이 0 을 확인할 것. /evaluate 설명 글의 숫자는 `index.json` 을 따라간다(손으로 고칠 곳 없음).
그 뒤 `cd frontend && npm run data:hanja-reading -- --check`(한자 이름 입력의 독음 역색인 — 음절 파일의 (글자, 음절) **쌍 집합이 바뀐 때만** 파일이 바뀐다.
weak·대표 훈처럼 순서만 바뀌면 그대로). 다르면 `npm run data:hanja-reading` 로 다시 만든다 — 안 하면 `tests/hanja-reading-data.test.mjs` 가 실패한다.
감사: `audit_combo_regressions.py`(A~F) + `audit_mean_combo_mismatch.py --fail` +
`audit_insights_tables.py`(데이터 리포트 표의 대표 한자·뜻 칸 대조 — 뜻 칸은 json 을 자동으로 따라가지 않는다.
불일치면 `--fix`로 뜻 칸만 교체, 대표 한자가 바뀌면 본문 서술을 손으로 다시 읽을 것. `--fix`도 고치지 않은 불일치가 남으면 exit 1).
⚠️ 1순위 조합이 바뀌면 `/guide/resource-element-radicals` 의 '이름에 쓰는 글자로 좁히면' 수치·표와 '이 사이트가 바꾼 것' 둘째 문단도
`python -I -X utf8 scripts/build_insight_resource_element.py`(INSIGHT_FACTS_OUT 으로 출력 위치 지정)로 다시 세어 옮길 것 — 이 표는 /name 링크가 없어
`audit_insights_tables.py` 가 보지 않는다(2026-10-27 배포 뒤 검증에서 425→412자·1,762→1,569명 낡은 채로 발견).
`dotnet test` 의 `OpsVerificationRegressionTests.NameSeo_AestheticScores_MatchEngine` 이 name-seo.json `sc`(5,340명)를 지금 미학 엔진 출력과 전수 대조한다
(성별 60/40 분기·노트 치환·성별 판정 한자 = `NameSeoHanja.DisplayedHanja` 1순위 조합은 dump-name-scores 와 같고, 판정 한자가 json combos[0] 과 같은지도 대조한다)
— 미학 엔진을 고치고 이 체인을 빠뜨리면 테스트가 실패한다(2026-10-26 — 점수 정책 직후 HEAD 데이터 200명, 결정 ③ 구현 직후 4,371명 불일치를 잡았다).
dump-name-combos·dump-name-flags·dump-name-scores 는 공용 함수 `Application/Engines/Utils/NameSeoHanja.cs` 를 쓴다 — dump-name-scores 는 name-combos.json 을
읽지 않고 같은 함수로 1순위 조합을 다시 구하므로 체인 순서와 무관하게 갈라지지 않는다(위 순서는 그대로 유효 — 2026-10-26 ③ 재생성도 이 순서).
⚠️ **대표 뜻(mean) 계약 (2026-10-07~)**: creative-name-meanings는 6월 윤문 당시 첫 훈 기준이라
combos가 바뀌면 낡는다(연우 "연꽃처럼…" 아래 然佑, 우정 "비 온 뒤…" 아래 佑晶, 예서 "아이처럼"=兒의
'아' 소리 훈). build가 모순 뜻을 **1순위 조합 뜻으로 자동 교체**하므로 weak 추가 뒤 재생성만 하면
따라온다(2026-10-07 기준 187명). 교체된 이름의 서사가 같은 모순 키워드를 되풀이하면
`data/name-stories.json`을 직접 고칠 것(서사는 자동 교체 경로 없음).
⚠️ **모순 판정의 사각지대 — 합성어 '옥빛'**: `mean_combo_check`는 1음절 명사 훈을 낱말 경계(뒤 글자가 조사 첫 글자)로만 잡고 2음절 훈(옥돌·서옥)은
통째로만 본다. 그래서 '옥빛처럼'(璐 '아름다운 옥'·玖 '옥돌')은 표시 조합에 옥 훈 글자가 없어도 걸리지 않는다. 2026-10-26 보완에서 이 경우인 공개 노아(努亞 —
'맑고 아름다운 옥빛 같은')·로한(鷺翰)·진구(津謳)의 creative 뜻을 지워 1순위 조합 뜻으로 폴백하고, 로한 서사의 '옥처럼'을 뺐다(규담·규이의 '옥처럼'은 표시 조합의
圭 '홀'(서옥) 이라 둠). 판정 규칙은 넓히지 않았다('빛'을 조사 머리에 넣으면 별빛·눈빛도 걸려 교체 범위가 커진다) — 조합이 바뀌면 '옥'을 손으로도 찾을 것
⚠️ **pk 서사 점검 (2026-10-26 B2)**: build 는 pk(순우리말) 이름 서사에 1순위 조합 글자의 '그 독음의 훈' 어간이 나오면 실패한다
(stderr '[오류] pk(순우리말) 이름 서사가 1순위 조합 글자의 훈을 되풀이…' — `pk_story_echoes`). 조합이 바뀌어 걸리면 그 서사를 한글 이름 뜻 기준으로
고친다. 훈 글자 그대로만 보므로 뜻말 되풀이(한솔 '넓은 강처럼' — 漢 한수)는 못 잡는다
이름/뜻/OG 카피 변경 시 `python scripts/build_og_font.py`로 OG 폰트 서브셋 재생성
(satori는 woff2 불가 → base64 TS 모듈, OG_LABELS 동기화 주의).

⚠️ **주간 드립(pa) 안전 규칙 (2026-09-03~)**: name-seo.json의 publishAt(pa)은
build_name_seo_data.py가 **기존 출력에서 자동 이월**한다 — 무인자 재실행이 안전하고
(min_total도 기존 meta에서 승계), --baseline은 최초 부트스트랩에만 쓴 옵션이니 다시 주지
말 것. 스크립트가 pa 전멸·수록 소실 시 하드 에러로 중단하며, `audit_combo_regressions.py`의
F 검사도 같은 회귀를 잡는다. 코호트 개방은 `.github/workflows/weekly-drip.yml`(일 05:23 KST
스탬프 커밋 → Vercel 재빌드)이 담당 — 게이트는 `scripts/drip-gate.mjs`(2026-11-27): 직전 스탬프(KST 날짜) 초과 ~ 오늘 이하에
새로 열리는 pa 가 있을 때만 스탬프(스탬프를 못 읽으면 14일 창), 수동 실행 force, 커밋 메시지 [skip render]. 옛 게이트('마지막 pa 경과' 하나)는
드립 정지 기간에도 매주 빈 스탬프로 전량 재빌드·Render 재배포를 냈다(11/01~11/22). 회귀 `tests/fix1127-infra.test.mjs`.
⚠️ **2026-10-28 드립 일시 정지(사용자 결정)**: 애드센스 재심사(11/6 이후 신청) 동안 같은 틀의 /name 페이지가 늘지 않게, 남은 22개 코호트(1,475명)의
pa 를 크기·순서 그대로 +8주 옮겼다(11/01~2027-03-28 → 12/27~2027-05-23). 워크플로를 끄는 것만으로는 멈추지 않는다 — pa 가 지난 이름은
다른 커밋의 빌드에서도 열린다. 재개·앞당기기도 같은 방식(name-seo.json 의 미래 pa 만 일괄 이동, 이미 공개된 pa 는 건드리지 않음 —
build 가 이월하므로 재생성해도 유지, audit F 통과 확인). 재심사 결과가 나오면 다시 정할 것.
⚠️ **2026-12-14 드립 재개 결정(사용자 '다시 시작해')**: 11/23 의 '12/27 드립 재개는 재요청 결과까지 미룸'을 바꿔 **pa 그대로 2026-12-27(일)부터 다시 연다** —
일요일마다 70명(22개 코호트 1,475명, 마지막 2027-05-23 은 5명), 공개 3,865 → 12/27 3,935 → 2027-05-23 5,340. pa·워크플로·게이트는 고치지 않았다
(마지막 스탬프 2026-11-22 뒤 첫 개방일이 12/27 — `frontend/tests/drip-resume-1214.test.mjs` 가 실제 name-seo.json 으로 22개 코호트가 한 주에 하나씩 열리는지 본다).
재개 때 함께 고친 것: sitemap 의 /name 인덱스 lastmod = 가장 최근에 열린 코호트의 개방일(옛 공통 2026-09-03 — 코호트마다 바뀌는 쪽이었다), next.config.ts 기준일 고정(아래).
- 코호트마다 정적 쪽이 70 × 3(이름 쪽·OG·트위터 카드) = 210 쪽, sitemap 주소가 70 늘고, '다른 이름' 목록이 든 기존 /name 쪽(2026-12-28 새 목록으로 12/28 → 1/3 에 417쪽 — 옛 목록은 12/26 → 12/27 에 55쪽)·/name 인덱스 '새로 실린 이름'이 바뀐다
- **전후 빌드를 비교할 때 일요일을 걸치면** 위 차이가 고친 것과 섞인다 — 두 빌드에 같은 날짜를 준다: `NEXT_BUILD_DATE_KST=2026-12-27 npx next build --webpack`(로컬만.
  Vercel 빌드(VERCEL 환경변수)는 값이 있어도 늘 오늘, 달력에 없는 값이면 빌드가 멈춘다. 옛 next.config 는 셸 값을 덮어써 이 방법이 듣지 않았다)
- **일요일 이후 push 전에는 `git pull --rebase`** — drip-bot 이 코호트 일요일마다 origin/main 에 스탬프 커밋(frontend/drip-stamp.txt, Vercel 빌드 · Render 는 skip 표시로 건너뜀)을 올린다
- **코호트 일요일 저녁 확인**: `gh run list --workflow weekly-drip.yml --limit 1`(실행은 정시 05:23 KST 보다 4~12시간 늦다 — 00:29Z~08:45Z)·그 주 첫 이름 /name/{이름} 200·sitemap 주소 수.
  실행이 빠지면 Actions 에서 workflow_dispatch(그날 안이면 force 없이 그 코호트를 연다). 그냥 두면 다음 주 실행이 두 코호트를 함께 열어(게이트가 스스로 메움)
  /name 인덱스 '새로 실린 이름'에는 뒤 코호트만 보인다. 스탬프 뒤 Vercel 빌드가 실패하면 고쳐서 다시 배포한다(다른 커밋의 빌드도 pa 가 지난 이름을 연다)
- 날짜에 묶인 문장: 리포트 resource-element-radicals '이름 뜻 사전에 아직 공개하지 않은 이름도 포함합니다'는 2027-05-23 마지막 코호트 뒤 거짓이 된다 — 그 주에 고칠 것

### 서사(story) 파이프라인 — 의미 코이닝 (2026-07-22 Phase A)
사람 서사형 한 문장("어디에 있어도 은은하게 제 빛을 내는 사람")을 mean과 별개 레이어로 제공.
`dotnet run -- dump-story-inputs` → `python scripts/build_name_stories.py`(Batch, 사람 서사형
프롬프트+종결 힌트 로테이션) → `data/name-stories.json` → 창의 엔진(NameStoryData→Story)과
`build_name_seo_data.py`(rec.story) 양쪽이 소비. 파일 부재 시 서사 전면 숨김(순수 additive).
pk(순우리말) 이름 서사는 음절별 한자 훈 글로스로 지어 한글 이름 뜻과 따로 놀았다 — 2026-10-26 B2 에 120명 전수 대조로 59명을 한글 뜻 기준 한 문장으로
고쳤다(발행 블로그 인용 다온·한결은 고정). build 의 pk 서사 점검이 같은 회귀를 막는다(위 '/name 데이터 재생성 순서')

## 코드 규칙

- Clean Architecture 의존성 방향 준수: Api → Application → Domain ← Infrastructure
- 모든 엔진/서비스/저장소는 인터페이스 기반 DI
- 비동기: 모든 서비스/엔진 메서드는 `async Task<T>`
- 입력 검증: 컨트롤러에서 화이트리스트 기반 검증
- 에러 처리: `InputValidationException`(서비스가 직접 막는 입력 오류) → 400 + 문구, 기타 → 500 고정 문구 + LogError(응답에 예외 문구 없음 — 2026-11-27)
- 입력: 성·이름은 `NameInput`, 생년월일·시각은 `BirthInput`(엄격 파서 — 느슨한 TryParse 금지, 테스트가 막는다)
- 금칙어/유행어: HashSet으로 O(1) 조회

## 이름 추천 철학

- 유행 이름 ❌ (감점 처리)
- 소망형 이름 ❌
- 세대 중립 (어떤 시대에도 어색하지 않은 이름)
- 발음 리듬 중시 (성씨와의 발음 조합)
- 미학 우선, 사주 보조 (7:3 비율)

## 디자인 시스템 (이름의 결 / Naming.kyeol)

### 브랜드 톤
- **전문성 70% + 친절함 20% + 감성 10%**
- 유행 배제 / 세대 중립 / 사전 충실형 한자 의미

### 컬러 토큰 (3색 + 골드 강조)
- **bg paper**: `#FAF7F2`
- **차콜**: `#2B2B2B` (text-1, Primary CTA, 강조)
  - 토큰명은 `--color-navy*` 유지 (호환성), **값은 차콜 계열**
  - hover: `#111111` (navy-600), light tint: `#E5E3DF` (navy-100), lightest: `#F0EDE7` (navy-50)
  - 옛 네이비(`#1E3A5F`)는 제거 — 베이지+그린+검정 3색 미니멀 팔레트
- **teal**: `#2E7D7A` (Secondary, 브랜드 chip, score-high 85+)
- **gold-beige**: `#C9A96E` (TopPick border, RARITY — 결과 페이지 한정)
- **score 분기**: 85+ teal / 70+ navy(=차콜) / 55+ gold / <55 neutral
- **amber-warm**: 경고/에러 (red 회피) — 테두리·바탕·아이콘. `#b5874c` 는 흰 카드 위 3.2:1 이라 작은 글씨 색으로 쓰지 않는다
  - **amber-warm-700**: `#7A5B22` (`--color-amber-warm-700(-token)`, 2026-10-26 F3) — 작은 글씨 전용(감점 숫자·경고 문장·'이견 있음'·'자료 적음'·'추정' 배지·
    /method V 칩·입력 화면 오류 상자·role=alert 오류 문장·/evaluate FieldHint warn). 종이 6.00·흰 6.27·gold-50 5.48:1 — `frontend/tests/amber-contrast.test.mjs` 가 실제 색 값으로 4.5:1 이상을 확인
  - `text-destructive` 는 `--destructive: #b5874c`(amber-warm 과 같은 값)라 작은 글씨에 쓰지 않는다 — 오류 문장은 `text-amber-warm-700`(2026-10-26 보완: /search·/required-char
    오류 3곳, shadcn badge·button destructive 변형 글자), 테두리·링(`border-destructive`·`ring-destructive`)은 그대로. 같은 테스트가 text-destructive 글자색 재유입을 막는다
    (같은 값인 `var(--color-score-low)` 글자색도 — 삼항식으로 고르는 24px 이상 점수 숫자는 큰 글씨 3:1 이라 둔다)
- **글자 전용 짙은 토큰(2026-10-26 팔레트 #2 — 사용자 승인: 색상은 지키고 글자·아이콘만 짙게)**: 바탕·테두리·막대·선은 원래 색, 작은 글씨(18px 미만)만 짙은 토큰.
  amber-warm-600 `#975918`(오행 火 글자 — amber-50 5.39·火 14% 틴트 4.67:1), gold-800 `#5f4e22`(土 글자·골드 강조 작은 글씨·희귀도 별·쌍둥이 55~69 칩·/method 조화
  배점 — 흰 8.08·gold-50 7.06·surface-2 7.21:1), score-high-700 `#417250`(FIVE_EL 木·ScoreTile high 라벨·강점 제목), score-mid-700 `#4a6f99`(/hanja 水 배지·
  ScoreTile mid 라벨), teal-800 `#1f716e`(FIVE_EL 金·쌍둥이 85+ 칩 — Tailwind 기본 teal-800 을 덮어씀, 쓰던 곳 없음). gold-700 `#9a7d44` 는 비텍스트 3:1 자리
  (♥ ⚠ ★ 장식·인용 부호·18px 이상 굵은 점수·V 배지 외곽선)에만, gold-600 `#b49258` 은 테두리·바탕·막대·선에만 — `tests/palette-contrast.test.mjs` 허용 목록
  (줄 + 위 6줄 문맥 정규식)이 새 글자색을 막는다
- **text-3(淡)**: `#6e6961`(2026-10-26 — 옛 `#8a857c` 는 흰 3.67·종이 3.51:1). 흰 5.45·종이 5.21·surface-2 4.86·navy-50 4.65·teal-50 4.66·gold-50 4.76:1,
  위계 text-1 18.70 > text-2 9.37 > text-3 5.45. 옛 값은 `--color-ink-dan` 에 남아 비텍스트 선(/method '미상' 점선·SmartResultRare 1px 선)에만 쓴다
- **글자색과 표지색을 나누는 자리**: FIVE_EL `color`(막대·왼쪽 테두리, 옛 값) / `text`(글자 — 글자 자리에 `.color` 를 쓰면 테스트 실패), ScoreTile `color`(32~44px 숫자) /
  `label`(11px), 쌍둥이 CoherenceHero `color`(30px 점수·원 그래프) / `chipText`, /method ScoreBlock `accent`(막대) / `textAccent`(배점 숫자), SmartResultParent
  bridge `color`(강조 글자) / `lineColor`(연결선·주석 알약 테두리 — gold-600 그대로). 카드 전체 `opacity` 로 상태를 알리지 않는다(/hanja 흐린 카드는 큰 글리프만
  — 반투명이 작은 글씨를 AA 아래로 끌어내린다). 오행 火·土 글자는 /hanja 배지와 FIVE_EL 칩이 같은 토큰, CIEDE2000 ΔE 15.9(옛 7.2·8.1)

### 타이포 (한국어 특화 3종)
- **Pretendard** — 한글 본문/제목
- **Noto Serif KR** — 한자 (의미 한 줄과 가운뎃점으로 분리)
- **Inter (tabular)** — 점수·라틴/숫자

### 자원오행 등급 4축 뱃지 (옛 Confidence Grade — 2026-10-22 S7 교체)
부수 기준 자원오행 판정의 확실성(R/V/X/U — `data/hanja_resource_element.json` g, hanja-seo `g`)을 Fill / Border / Color / Icon 4축으로 차별화
(계획 `docs/plan-radical-ohaeng-2026-10.md` §2-4 — 옛 4축 스타일 재사용):
- **R** (확정) — solid teal + ✓ icon — 합의 부수이고 글자 단위 이견(문헌·실무 자료 2곳 이상)이 없다
- **V** (이견 있음) — outline gold 1.5px solid border — 이견·단일 출처·자의 추정 부수, 숫자 한자, 글자 단위 이견. 다른 값(alt_radical·alt_char)을 함께 적는다.
  값은 늘 부수표 값. 이유가 단일 출처 하나뿐이면 '자료 적음', 자의 추정 하나뿐이면 '추정' 라벨(같은 gold 테두리 — `hanja-element-text.ts` gradeBadgeKey,
  대체값이 없는데 '이견'이라 쓰지 않는다)
- **X** (예외 적용) — outline teal 1.5px solid border — 간지 22·문헌 예시·작명 실무 자료 다수 예외(`data/resource_element_exceptions.json`)
- **U** (미상) — outline neutral 1.5px dashed border (반투명 fill) — 부수 자료 없음(2026-10-22 0자), 엔진은 오행 없음
- ⚠️ 옛 S(검수완료)·A(규칙기반)·B(수동입력)·C·D(획수자동) 라벨과 '작명가 검수 완료' 문구는 쓰지 않는다 — 옛 S 는 뜻풀이 기준이라 작명가 검수가
  아니었다. 화면 문구는 '작명소 기준과 같다'가 아니라 '작명 실무에서 가장 많이 쓰는 값'. `/method#resource-element`가 판정 순서·등급·학계 '불명'을 설명하고,
  수치는 데이터 리포트 `/guide/resource-element-radicals`(`scripts/build_insight_resource_element.py` 가 data/*.json 에서 산출 — 손 계산 금지)

### 디자인 캔버스 산출물
14개 화면 디자인 완료 (Detail / Evaluate / Smart Result + 일반/Parent variant/Rare variant /
Twin Result / Dual Result / Specialty Input 4종 / Evaluate Input / Coming Soon / 시스템 상태 4종 /
Home v2 / Badges / Spacing & Typography). `docs/claude-design-brief.md` 참조.

## 라우트 (정적 21,136쪽, 2026-11-25 next build --webpack 기준 — 10-26 대비 +2 는 /ohaeng·/guide/pure-korean-names)

```
/                  홈 (Hero + Categories + ProPaths + 데이터 리포트 카드 + WhyKyeol — 서버 컴포넌트)
/hanja             인명용 한자 사전 인덱스 (독음 489개, 초성 ㄱ~ㅎ 탐색)
/hanja/[독음|글자]  인명용 한자 사전 SEO (9,105자 수록 — 호환 한자 85자는 통합 한자에 병합·상세 9,016자, 2026-10-22 S6 데이터.
                   /sitemap.xml 에는 독음 489쪽만 — 글자 상세는 googleBot 전용 noindex(robots index 유지)라 네이버 전용 /sitemap-hanja.xml)
/name              이름 뜻 사전 인덱스 (인기 이름 상위 1,000개 노출 — sitemap 등재 범위와 일치)
/name/[이름]       이름 뜻 SEO (공개 3,865쪽 — 2026-10-26 빌드 기준, 주간 드립으로 증가 — 10/28 정지 뒤 2026-12-27 부터 일요일마다 70명씩 다시. 전체 수록 5,340명 중
                   1,475명은 개방 대기 · 통계·미학 점수·한자 조합 + 이름별 OG/트위터 공유 카드도 공개 수만큼 정적 생성)
/search            이름 추천 (구 /baby — 301 리다이렉트 구성됨)
/evaluate          이름 평가 (2026-11-25: 음절별 한자 칸 — 한자를 직접 고르고 결과에서 바꿔 다시 계산. 메타 제목 '이름 평가 · 아기 이름 한자 정하기',
                   정적 본문에 설명 글 '아기 이름 한자 정하기'(EvaluateHanjaGuide — 숫자는 index.json). `/evaluate?…` 쿼리 변형은 robots 가 막는다)
/analysis          이름 분석
/ohaeng            부족한 오행 찾기 (2026-11-25 — 생년월일·시각·출생지로 원국 오행 개수·용신·오행별 이름 한자 예, 정적 설명 글 + POST /saju/elements.
                   입력값은 주소·저장소에 남기지 않는다. 설계·검증 기록 docs/plan-ohaeng-2026-11.md)
/report-sample     리포트 견본 (2026-12-28 ~ 2027-01-17 — 일반 noindex·사이트맵 없음·광고 밖, 들어오는 길은 /evaluate·/compare 결과의 새 창 링크뿐)
/compare           후보 이름 비교 (2026-12-16 — 후보 2~5개의 뜻·한자·점수·같은 이름 아기 수·부르는 소리·사주 오행을 나란히, POST /recommendations/compare. `/compare?…` 는 robots 가 막는다)
/twin              쌍둥이
/dual-name         한·영 이중 이름
/parent-based      부모 이름 기반
/rare-surname      희귀 성씨
/required-char     필수 글자 포함
/pure-korean       순우리말
/creative          창의적 작명
/company           회사·가게 이름 (상호 작명)
/three-syllable    3글자
/guide             작명 가이드 (7 챕터, 사용자 교육 + 상단 '데이터로 읽는 이름' 리포트 목록)
/guide/[slug]      데이터 리포트 8편 (content/insights/*.md — 2026-10-22 '자원오행은 어떻게 정하나', 2026-11-25 '순우리말 아기 이름'(scripts/build_insight_pure_korean.py) 추가. 표 수치는 scripts/build_insight_*.py·
                   name-seo.json 에서 산출, 손 계산 금지)
/method            작명 원리 (알고리즘 설명, 자원오행 기준 #resource-element — 판정 순서·등급 4종·학계 '불명', "리포트 방식" 포함)
/favorites         저장한 이름 (localStorage 즐겨찾기)
/about             소개
/contact           문의 (contact@namingkyeol.com)
/robots.txt        robots.ts 자동 생성 (AI 봇 18종 차단)
/sitemap.xml       sitemap.ts 자동 생성
/sitemap-hanja.xml 한자 글자 상세 전용 사이트맵 (네이버 서치어드바이저에만 제출, robots.txt Sitemap 줄에는 넣지 않음)
/_not-found        404
```

## 현재 한계 / 알려진 이슈

### 백엔드
- **API Key 인증**: 현재 단순 키 검증 — 본격 인증/인가 시스템 필요 (OAuth, JWT 등). 운영은 `Authentication__Enabled=false` 상태
- **EF Core warning**: `Candidate.Reasons` 컬렉션에 ValueComparer 미설정 (동작엔 문제 없지만 경고 발생)
- **희귀 성씨 성씨별 다양성(2026-12-02 결정 1 '섞기' 반영 뒤)**: 순서에 성씨 맞닿음 점수를 10% 섞어(위 '희귀 성씨' 절 — `RankKey`) 소리 부류가 같은 12개 성(봉·편·빈·반·범·필·용·왕·옹·김·금·감)
  66쌍 × 성별·톤 9 × 출생일 6(2025-03-02·2020-08-20·2023-11-20·2019-05-15·2022-01-07·2024-12-31)에서 상위 10 이 8개 이상 겹치는 쌍이 196 → 144(같은 소리 세 쌍 밖 100 → 66)로 줄었다.
  같은 덤프 격자(29성 × 성별 3 × 시각 2)의 상위 10 은 실명 92.3% 그대로·평균 종합 86.31 → 86.10·첫소리가 바뀌거나 딱딱한 연결 126 → 68개·성씨와 같은 모음 소리 226 → 150개.
  잃는 쪽: 실명 비율은 그대로지만 덜 흔한 이름으로 조금 옮겨 간다 — 상위 10 에서 바뀐 이름 251개의 출생 수 중앙값이 빠진 쪽 512 → 들어온 쪽 346(상위 20 은 906 → 290),
  100명 미만 31.2 → 31.8%, 1위가 바뀐 호출 37/174(그중 1위 종합이 3~4점 낮아진 것 4). /search 특이 성씨 탭 상위 5 는 100명 미만 30.7 → 32.9%·1위 바뀜 57/234이고,
  성씨 음절을 이름에서 되풀이하는 꼴이 3 → 5(선아선·선원선이 새로 듦 — 이어 읽혀 연결 만점을 받는다. 결정 13 보류 묶음의 후보 — 막을지 정하지 않았다).
  남은 것: 편-범·용-옹 두 쌍은 성씨 쪽 항목까지 같아 섞어도 갈리지 않는다(빈-필은 첫소리 ㄴ 에서만 갈린다) — 같은 10개가 54조합 중 9번(용-옹 8·편-범 1, 섞기 전 8번 — 용-옹 7·빈-필 1).
  가르려면 지금 채점에 없는 소리 차이를 새로 둬야 한다(사용자 결정). 12/01 에 적은 '남아·강함 8개 이상 쌍 12 · 용-왕 9'는 합친 직후(694a161) 측정이고, 2c8017b(출생 10~19명 성별)·9e2836c(낱말 표 +1,323)를 거친
  bb1787c 에서는 3 · 5 였다 — `Rare_SameSoundClassSurnames_NoLongerIdentical` 는 11/27 기준(8개 이상 쌍 6 이하 · 반-필·김-금·봉-반·용-왕 8 이하 · 같은 10개 없음)으로 되돌리고,
  섞기 전에는 넘던 세 조합(2025-03-02 여·강함 9쌍(빈-필 같은 10개) · 2023-11-20 남·강함 11 · 여·강함 9 → 섞은 뒤 6 · 0 · 4)을 더했다.
  2026-12-08 결정 10-3·11-6 뒤 같은 54조합의 8개 이상 쌍은 153 → 159(편-범·용-옹 밖 81 → 105 — 역방향 상극이 낮추던 ㅇ 첫소리 이름이 水 성 여섯의 상위 10 에 함께 든다), 같은 10개 8 → 8. 무게를 다시 재도 0.1 이 가장 적다(0.15 187·0.2 212).
  그 테스트는 이제 편-범·용-옹을 세지 않고 나머지 64쌍에서 같은 10개 금지·8개 이상 쌍 5 이하로 본다(옛 66쌍 6 이하)
- **[결정 대기] 2026-12-11 이름 품질 묶음(nq1209 — 12/08 결정 11묶음 반영)과 추천 순서 세 규칙(nq1211)에서 남긴 것**(nq1209 의 근거·잰 값은 저장소 밖 `tmp/handoff-2026-11-26/research/nq1209/`):
  - ~~재기만 한 둘 2-2·5-3, 2-1 의 대가(남아 1위가 여자가 더 많은 하주·영주)~~ — 2026-12-11 사용자 결정으로 넣었다(nq1211 — 위 RankerEngine 줄·순우리말 순서·3글자·TopPick 절)
  - nq1211 에서 정할 것(지금 동작 그대로 둠): ① 1위에서 빠진 이름이 같은 끝 음절의 셋째면 2위가 아니라 상위 10 밖이다(11,700호출에 7회)
    ② 키워드·음역으로 청한 이름도 요청 성별 100명 문턱에 걸리면 4위 아래로 밀린다 ③ 3글자 안내 문장이 같은 글자 미루기만으로 뜬 목록에도 '미리 모아 둔 이름을 먼저'라고 한다(가르려면 응답에 큐레이션 여부 칸)
  - 다음 덤프 심사 때 볼 것: 자리가 당겨지며 는 낱말 이름 수원(덤프 standard 13 → 28줄)·호수(39 → 50), 성명이 낱말인 한수원·장수원·감수원·옥상유(연수원·이용원·경유지·경주용은 2026-12-14 둘째 결정으로 막았다 — 빈자리의 경주규·연수환·소형지처럼 앞 두 글자가 낱말인 꼴은 그대로), 3글자 30개 요청(89성 × 성별 3 × 톤 3 × 유형 3)의 11~30위에 새로 보이는 이름 211개(조합 210·큐레이션 별빛꽃 — 심사 전).
    혼합 큐레이션이 20개뿐이라 혼합 20·30개 요청은 여전히 같은 음절 셋 이상이다(801 중 790·801)
  - 2026-12-14 sb1214 둘째 결정에서 남긴 것 — 같은 날 사용자 결정 '그대로 두자'(막지 않는다, 이원용도 두지 않은 판단 그대로): 빈 + 유X [빈유 — 신체 비속어](9b1d1dc 덤프 앞서 16개 이름 36줄 — 1위 3: 빈유정 쌍둥이·빈유인 희귀 성씨·빈유슬 창의, 이 판에서 3글자 빈유하태 30위 1줄이 새로 듦) —
    노 + 안처럼 막는 안은 두지 않았다. 빈자리에 오른 앞 두 글자 낱말 꼴(경주규 4위·경유주 2위·연수환·소형지 — 성명 전체가 낱말은 아니다)과 '-중' 끝 폴백(용규중 88·윤혜중 58줄 — 30개 보기 밖, 수창중 30개 보기 안 1)은 그대로 둠
  - 결정 3 뒤 첫 칩에 오는 배정 글자의 훈(禽 '새'·漹 '강 이름'·熛·嘸·咐·汝·吽, 드문 날 친족 훈 嫗·舅·婦·媳·妗) — 약자로 넣을지는 다음 덤프 심사에서(/evaluate 점수가 함께 움직인다)
  - 낱말 이름 후보 우승(佑昇 — 100날짜 격자에서 Top Pick 10.8%), 황보 + '진' 첫 글자를 사용자가 고르면 진우·진아는 그대로 나온다(고른 음절 원칙), 제갈 + '애' 첫 글자 0개의 까닭을 화면이 따로 말하지 않음
  - 첫 칩 후보에 더할 글자: 嬙 '궁녀'·孃 '아가씨'·獵 '사냥'·阤·陗 '비탈'(필수 글자 장·양·엽·치·초)
  - 성명으로 읽히는 낱말 — 희귀 성씨 1~3위를 실명 먼저로 바꾸며 올라온 사태지·사인하·제명주, 이중 이름의 한나라·송나라(중립 낱말 — 성명 전체 표에 넣을지), 창의 3위의 황우석(실존 인물 — 완전 일치 표에 넣을지)
  - ~~'성씨 연음 … 부드러운 연결'·'성씨 연결 자연' 강점이 첫소리가 바뀌는 성명(김라온 [김나온]·설노을)에도 붙는다~~ (2026-12-15 해결 — `JudgeSurnameLink`)
  - 3글자 큐레이션 새벽솔의 뜻이 사전('새벽의 푸른 소나무')과 큐레이션('새벽에도 푸른 소나무')에서 다르다
  - 되돌려도 실패하는 테스트가 없는 예방 규칙 둘: `TwinNameEngine.ShowsHanjaMeaning`·`RareSurnameEngine` 4위 아래의 둘째 음절 세기(지금 데이터에서는 결과 차이 0)
- **2026-12-08 이름 품질 묶음(nq1208 — dc9f437 덤프 재심사)에서 남긴 것**: 정할 것 11묶음은 2026-12-08 '추천대로' 결정 → 2026-12-11 nq1209 로 넣었다(저장소 밖 `tmp/handoff-2026-11-26/research/결정-1208.md` — 2-2·5-3 은 같은 날 nq1211 로). 고친 것은 이 파일 각 절(놀림 표·음운 노트·순우리말·3글자 뜻·필수 글자 칩·weak +17). 고치지 않고 적어 둔 것:
  ~~필수 글자 '늘' 칩 乻~~(2026-12-11 결정 8-1 로 한글), 항렬자(글자 칸)로 뜻 풀이 없는 글자를 넣으면 칩은 글자만이고 엔진 뜻은 그 조각이 빈다(가장자리 — 고치지 않음), 내(木 날) 배정이 萊 로 가 획수 9 → 11(경계 글자 — 결정 7),
  한주 서사의 '지혜'·은제 서사의 '트인 하늘'(받치는 훈 없음 — 서사는 자동 교체 경로가 없다), 제은 대표 뜻 '높고…'(전부터), 권 + 태 '권태'(상위 10 26줄)·아새(다음 덤프 심사 후보)
- **[결정 대기] 2026-12-01 이름 품질 묶음(뜻 갈래)에서 남긴 것**:
  - ~~기본 추천 풀(`NamePoolEngine`)은 약자 −3000 을 점수에 넣어 음절을 줄 세운다 — 硏 weak 뒤 standard 탭 태연 泰硏(출생 5,702명) 100줄(최고 1위)이 0.~~
    (2026-12-02 사용자 결정 2 '추천대로' — 필수 글자처럼 음절 점수를 약자 포함 최고점으로, 위 weak 절 '기본 추천 풀'. 태연 86줄·최고 1위.
    남은 것: 음절 점수에 약자 자신의 Core·오행·성별 가산이 든다(革/爀 결정과 부딪힘 — 결정 2 가 받아들인 대가). 풀의 대표는 부족 오행 가산으로 고르고 카드는 용신 배정이라 둘이 다를 수 있다(2025-03-02 우 = 풀 대표 右 水 · 카드 佑) — 옛날부터의 근사)
  - 상호 '따뜻빛'·'보관함빛'(혼자 쓰지 않는 어간·물건 낱말을 키워드 앞머리로 잇기 — 이름품질-1127.md D)은 결정표 밖이라 고치지 않았다(첫 구현은 11/27 계약 '보관함 등 3음절 명사 통째로'·
    '따뜻·즐거·새로·반짝을 잇는다'를 뒤집고 시원담·고소담·외담은 통과시켜 판정이 갈렸다 — 되돌림)
  - ~~遊(놀 유 — 빈출) weak~~ (2026-12-02 사용자 결정 '추천대로'로 넣음 — 잰 값은 '글자 품질 세트'의 WeakGivenNameHanjaSet 2026-12-02 단락). 희귀 성씨 겹침은 12/01 합칠 때 봉-반 기준이
    이미 8 이었고 넣은 뒤 최대 7(남·strong)이라 기준은 그대로 둠(그 재정렬은 희귀 성씨 갈래 몫)
  - 이중 이름 대체 글자: 필립(남, 덤프 2025-03-02) 蹕 → 妼 '엄전할 필'(女부, 土 — 蹕 과 같은 土 라 용신 배정이 이어받음. 결정표 대안 弼 '도울 필'은 木 이라 밀림)·피터·소피아 陂 '방죽 피'·
    사라 娑 '춤출 사' — 용신 배정 설계(이중 이름 = /evaluate 배정) 그대로 둠. 바꾸려면 妼 를 weak 로(필 土 다음 칸 확인) 또는 이중 이름에 성별 글자 제외를 더할지 정할 것
  - 결정표 meaning 가운데 이 갈래에서 하지 않은 것: ~~성 경계 주의 한 줄~~(2026-12-01 합친 뒤 2c8017b 에서 BuildCautions 에 넣음 — '성 경계 — 성씨와 이어 읽으면 …')·
    부모 키워드 M2(슬기·향기를 '바랄 기(冀)'로 설명 — ParentBasedNamingEngine 은 gate 갈래가 M1 로 고치는 파일이라 합칠 때 함께). 창의 외자 뜻(조율·박달·은빛)은 다듬었다
- **한자 입력(2026-11, 2026-11-26 배포)의 알려진 이슈 · 사용자 결정 대기** — 근거와 재현은 `docs/plan-hanja-input-2026-11.md` §21-3:
  - **후보 목록에 보이는 부정 훈 글자(U6-2)**: `docs/hanja-pick-negative-gloss-2026-11.md`(·`.json`) 의 세 갈래 가운데 **A 명백 부정 197자는 2026-11-25 불용 12차로 넣었다**
    (커밋 '불용 12차' — 불용 991 → 1,188, 약자였던 娭·咢·媢·螞 는 약자에서 옮김, /name 데이터 바이트 동일). 영향 실측(배포 전 검토): /evaluate 자동 배정은 '병' 음절 + 용신 土 한 칸만
    迸 → 甁(병 병)으로 바뀌고(이름 96,120회 중 102 — 병X 34명 × 성별 3, 종합 −5~+6), 출생일 없는 /evaluate·/search·/name 은 점수 변화 0. 후보 표(상위 5)는 7음절, 고르기 패널의 보이는 창은 38음절,
    /analysis 상위 10 은 16음절에서 한 칸씩 바뀐다. **B 약함 416자·C 판단 필요 132자는 사용자 결정 대기** — 이번에 처음 12자 창에 새로 든 B 글자 黲(참)·炱(태), /analysis 10번째 칸에 든 綻(터질 탄, B)·
    후보 표에 든 閽(문지기 혼)을 그 결정 때 함께 볼 것. 甁 의 보이는 훈 '병 병'이 病(불용)과 같은 글이라 '병(그릇)'으로 풀지도 그때 함께. 화면은 묶음 설명으로 '이 묶음 밖 글자의 뜻이 모두 이름에 어울린다는 말은 아니니 훈을 함께 보세요'라고 알린다
  - **영문 뜻 글자 U+39B3(재)**: 사전 로더가 한글 뜻이 없는 글자에 Unihan 영문 뜻('to cultivate, …')을 채워 엔진은 이 글자를 쓸 수 있는 글자로 본다. 화면(후보 목록·글자 사실)에는 '뜻 풀이 없는 글자'로 싣게 했지만,
    이 글자를 골라 평가하면 의미 메모·후보 표에는 영문 뜻이 그대로 나온다(자동 배정은 고르지 않는다 — 확장 영역이고 '재'에 기본 영역 글자가 있다). 고치려면 뜻 자료에 한글 훈을 넣거나 로더가 한글 없는 뜻을 버린다 —
    어느 쪽이든 `IsUsableNameHanja` 가 바뀌어 자동 배정·점수 대조와 `dump-hanja-pick` 이 따른다
  - **훈 자리에 훈이 아닌 글이 든 6자**(愞 '미상 난'·乻 '음차 늘'·乧 '음역자 둘'·乶 '음역자 볼'·乷 '음역자 살'·U+4117 '연')와 **칸의 음절과 훈 끝 독음이 다른 17쌍**(晷/귀 '그림자 구'·陌/맥 '일백 백' 등 — 목록은 설계서 §21-3):
    사전 원자료의 표기다. 화면에서 특별 처리하지 않고 그대로 그린다. 乻 은 '늘' 음절의 자동 배정 글자라 뜻 유무를 바꾸면 기존 결과가 달라진다
  - **빈출 목록의 U+614E 는 사전에 없는 글자**다(사전에 실린 꼴은 U+613C '삼갈 신'). 그래서 빈출 322자 가운데 사전에 있는 것은 321자, 그중 약자가 아닌 264자가 '먼저 보여 드리는 글자'다(2026-12-02 遊 weak 뒤 — 2026-12-01 이름 품질 묶음 weak 빈출 6자 뒤 265, 그 전 271).
    사전 꼴로 바꾸면 '신' 음절의 자동 배정·표시 순서와 /name 조합이 달라질 수 있다(재생성 체인) — 사용자 결정
  - **공유 static 사전을 고치는 테스트는 `HanjaDictionaryMutationCollection` 에 둔다**(`CategoryClassificationTests`·`CategoryMappingTests`·`HanjaPickStaticFilesTests` 가 한 묶음 — 사전 항목을 잠깐 고치는 테스트가
    정적 파일 대조와 동시에 돌면 대조가 흔들린다). 사전 항목을 고치는 테스트를 새로 쓰면 끝에 되돌리고 이 묶음에 넣을 것
  - **깨진 문자열**(홀로 남은 서로게이트)이 든 본문은 프레임워크의 영문 400(ProblemDetails)이 나간다 — 기존 필드(`name`)도 같다. 화면이 보내기 전에 지운다
  - **운영 이미지(Docker aspnet:10.0)에서 NFKC 정규화가 로컬과 같은지 확인하지 못했다** — 배포 뒤 `/hanja/resolve` 에 U+2FA6(강희 부수 金)·U+F9E1(호환 李)·U+FA6E(배정되지 않은 코드 → `not_hanja`)를 넣어 본다
  - `/analysis`(이름 분석)는 한자를 받지 않는다(`NameAnalysisService` 는 picks 없이 채점 — 지금 결과 그대로). 미학 '의미' 10점은 음절 기준이라 고른 한자의 뜻을 반영하지 않는다(화면에 그렇게 적는다)
  - 평가 요청 로그의 이름 평문은 기존 문제 그대로다(500 응답의 예외 문구는 2026-11-27 서버 묶음에서 고정 문구로 — 로그에 성씨 대신 성 길이만 남길지는 운영자 결정)
  - ~~백엔드 성씨 문장의 끝이 늘 '기본 한자'~~ (2026-11-25 해결 — 커밋 '성씨 칸 맺음 문장', 위 계약 요약). 남은 가장자리: 사전에 그 소리로 읽는 한자가 하나도 없는 표 밖 성씨(궉)는
    추정할 글자가 없는데도 '한자 없음'·사전에 없는 글자 문장이 '추정한 성씨 한자로'로 맺는다(프런트는 그 칸에 '-'를 보내지 않아 손으로 만든 주소·API 직접 호출에서만 닿는다 — 독음 불일치 문장은 이미 따로 다룬다)
- ~~xUnit1026 경고~~ (2026-06-13 1건 + 잔여 1건 2026-07-30 수정 완료)
- ~~미학 성별 보너스가 불용 글자의 GenderPref 도 센다~~ (2026-10-26 점수 정책으로 해결 — 불용 글자는 성별·의미·톤·자원오행 가점 어디서도 세지 않고 약자는 그대로 센다.
  기록·수치는 '주요 유틸리티' HanjaSelector)
- ~~**성별 판정 '하나라도 있으면' 규칙**~~ (2026-10-26 결정 ③ — 사용자 승인으로 해결): 옛 미학 성별 보너스는 음절의 쓸 수 있는 글자 중 그 성별 글자가
  **하나라도** 있으면 일치로 셌다 — 불용을 빼자 지(여)는 화면의 智·志·至(Neutral)와 무관한 馶 '굳셀'·吱 '가는 소리'(Male) 때문에 /name 지 여자 이름 73명
  (공개 58 — 지우·지민·지원 …)에 '일부 한자의 성별 선호도가 여자 이름과 맞지 않음'이 붙었고(옛 '잘 맞음'은 불용 躓 '넘어질' 덕), 같은 규칙의 RankerEngine
  자원오행 +8 도 (음절, 용신) 308쌍에서 배정 한자가 아닌 글자 때문에 붙었다(음절 단위 재집계 313쌍). **지금 규칙: 미학 성별 보너스·노트와 RankerEngine 자원오행 +8 은
  음절마다 화면에 보이는 한자 한 글자로만 판정**한다(`AestheticEngine.EvaluateGenderBonus`·`RankerEngine.AssignedHanjaHasElement`). 보이는 한자가 없는 음절과 쓸 수 없는
  글자(`HanjaSelector.IsUsableNameHanja` 거짓 — 불용·뜻 없음)는 0, 배정 한자가 없으면 +8 도 없다. 점수 척도(+3/−2·±5, +8)·노트 문구는 그대로. 의미 카테고리·톤 가점은
  아직 음절의 쓸 수 있는 글자 전부(`UsableByReading` — 아래 후속 선택지).
  '보이는 한자'는 표면마다 — /evaluate·추천 카드(standard 탭, 부모·이중 이름 후보 포함)·쌍둥이 카드: `ScoringService` 가 한 번 정하는 `CanonicalNameScore.AssignedHanja`
  (출생일이 있으면 조화의 용신 배정 `SelectedHanja`, 없으면 `HanjaSelector.Select` 용신 없음 — 조화를 미학보다 먼저 계산한다). /evaluate 의미 메모·후보 표 첫 칸, 카드 `Hanja`·
  `MeaningText`·`Candidate.SyllableHanja`([NotMapped] — 랭커 판정용), 쌍둥이 이유의 '한자 뜻' 줄(옛 '한자 예' 음절별 1순위)이 이 목록을 그대로 쓴다.
  /dual-name 카드·/search 이중 이름 탭(카드 `Hanja` — 2026-10-28 전에는 비어 세리프 자리에 한글 이름이 나왔다)·POST /recommendations 후보 `HanjaMeaning`: `DualNameEngine` 이
  같은 인자(출생일·출생 시각·정규화 성별 — 'none' 그대로)로 `HanjaSelector.Select` 용신 배정을 직접 불러 AssignedHanja 와 같은 글자다(ScoringService 를 부르지 않는다 — 고칠 때 둘을
  함께 볼 것, `DualNameEngineTests.DualName_Hanja_SameAsEvaluateAssignedHanja_AllMappings` 가 지도 전수 × 성별 3 × 출생일 4 × 시각 2 를 대조한다. 부모 엔진 family-meaning 도
  같은 방식 — 아래).
  /parent-based 카드·/search 부모 탭(카드 `Hanja` — 2026-10-28): 설명이 두 글자를 모두 풀이한 후보만 — family-meaning(부모 이름 음절마다 `HanjaSelector.Select`
  요청 출생일·시각의 용신·요청 성별 — 컨트롤러·SmartRecommendationService·RecommendationService 가 출생 시각을 넘긴다)과 키워드 뜻 한자 두 자·관용구(훈 낱말 일치 +
  뜻 갈래 표). 뜻 한자 한 자 + 실명 짝 글자(keyword-meaning·surname-meaning 의 짝 후보)와
  나머지 방식은 null(한글 이름) — 짝 글자는 실명에서 고른 소리라 설명에 소리만 인용하고 한자를 보이지 않는다(검증 뒤 같은 날 고침 — 옛 설명은 짝 글자 훈
  '여러 루(누)'·'거느릴 솔'·'바꿀 태'를 뜻처럼 인용했고 격자 출력의 59.7%, 그 훈은 출생일 넣은 /evaluate 배정의 훈과 55% 달랐다). family-meaning 은 같은 날 2차 검증 뒤
  /evaluate(링크 — 같은 생년월일·시각·성별) 배정과 같다: 격자 상위 10의 family-meaning Hanja 카드가 다른 것 780/1,002 → 0/1,998(출생일 2024-03-15 — 스크래치 `pbfix3`
  probe hanjacmp, 카드 수가 는 것은 배정 글자의 카테고리가 바뀌어 뜻 잇기 조합이 늘어서). 설명은 '부모 이름 음절을 그 음절 한자의 훈으로 풀었다'는 구조라 배정 한자의
  훈(GlossForReading)으로 다시 써도 참이다 — 대신 배정 글자의 훈이 약할 때가 있다(연 → 然 '그럴 연'). ⚠️ keyword-meaning 두 자(관용구 포함)는 키워드 뜻으로 고른 글자라
  /evaluate 배정과 다를 수 있다(124/130장) — 용신으로 바꾸면 '키워드의 뜻을 담은' 설명이 틀어진다(화면 안내 없음). /parent-based 의미 계승형 배너 주석
  ('민(敏) + 서(書) · 의미축 잇기')이 이 글자를 쓰고, 음절을 준 부모는 설명 문장에서 읽는다(lib/parent-naming.ts familyMeaningRoles — 두 부모 이름에 다 있는 음절).
  /name-analysis: 출생일이 있으면 음절별 큰 카드(첫 후보)를 그 배정 한자로 앞세우고(`NameAnalysisService.AnalyzeHanja` — /evaluate 후보 표와 같은 방식, 화면은 '한자 뜻' 줄을
  여전히 숨긴다) '이 이름은 용신에 부합합니다' 배지도 큰 카드로 판정한다(+8 과 같은 정의 — 옛 배지는 후보 10개 중 하나라도라 인기 100명 × 3성별 × 생일 3개 900행이 모두 참).
  출생일이 없으면 미학을 성별 없이 채점해 해당 없음. /name: `NameSeoHanja.DisplayedHanja`(1순위 조합 combos[0]) — 조합 없는 이름(3음절·첩음·외래 fx)은 보이는 한자가
  없어 0, 순우리말(pk)은 '한자로 쓴다면(참고)' 조합의 1순위로 판정(아래 결정 대기). `IAestheticEngine` 6인자 오버로드(displayedHanja)에 null 을 주면 Select(용신 없음).
  영향 — **배포될 상태(① 점수 정책 + ③ + 같은 날 성별 오분류 정리 10자, 아래 해소 기록) vs 운영 HEAD**(/name 재생성 체인 2회 바이트 동일·감사 5종 통과):
  sc 4,417명(공개 3,203·개방 대기 1,214) 변경, 바뀐 sc 필드는 g·t·no 뿐(Δt = Δg). 그 밖에는 오분류 정리로 23쪽의 2~4순위 조합만 바뀐다(1순위·대표 뜻·서사·플래그·
  hanja-seo 무변, comboMeans 는 19,541쌍 그대로 27쌍 교체 + 燦斌 문장 1건). 총점 −7 3·−5 1,356·−4 5·−3 294·−2 1,624·−1 662·+1 1·+2 384·+4 88(공개 −7 2·−5 974·−4 3·
  −3 182·−2 1,238·−1 474·+2 276·+4 54), 5점 이상 하락 1,359명(공개 976) — 전부 하락, 인기 100위 안 37·500위 안 148(지우 77→72·지민 80→75·서윤 71→66·지원 79→74),
  −7 은 나형 羅衡(84→77 — 衡 Male 유지)·아섬·유섬(纖)뿐(③ 만이면 −9·−7 110명). 평균은 바뀐 이름만 남 −2.23·여 −2.69(전체 이름 평균 남 −2.05·여 −2.17), 성별 none 325명
  무변. g 분포 {+5 3,492·+3 339·+1 1,031·0 342·−1 1·−2 42·−4 93} → {+5 504·+3 2,029·+1 14·0 2,762·−2 31} — 옛 규칙은 거의 모든 음절에 그 성별 글자가 '하나는' 있어
  +5 가 사실상 기본값이었고 보이는 한자는 대부분 Neutral 이다. '잘 맞음'+'맞지 않음' 동시 1,035→14명(공개 735→6 — 가형 佳亨·소형 昭亨·승언 勝嫣·준언 俊嫣·혜준 蕙俊·
  호령 豪玲, 성별 글자가 실제로 섞인 조합), '맞지 않음' 1,170→45명(공개 824→27, 새로 붙은 이름 8·공개 5 — 원인 글자는 아래 해소 기록), g 음수 136→31명(공개 89→21),
  노트 문구 2,788명(공개 1,962), 메타 설명 '발음·미학 점수 N점' 4,417쪽(OG·트위터 이미지는 sc 를 안 씀). 지(여) 73명은 '맞지 않음' 0(g 0 40명 — 智宇·至敏·智元,
  +3 33명 — 智柔·智娥·至炫)이지만 HEAD 가 +5(67명)라 운영 대비로는 대부분 −5. (③ 만의 수치였던 sc 4,374명·'맞지 않음' 342명은 오분류 정리 전 — 정리분은 해소 기록)
  /evaluate(① → ③, 인기 100명 × 남녀 × 출생일 유무 400행): 종합 색 구간(85+/70+/55+)이 바뀐 행 77(70+→55+ 71)·미학 타일 71행, /name-analysis 강점 문구(미학 80·60 경계)도
  함께 움직인다. 미학이 출생일(용신 배정 한자)에 따라 갈리는 경우가 늘었다 — 200쌍(이름, 성별) 중 성별 보너스가 갈리는 쌍 0→57, 미학 총점이 갈리는 쌍 104(세대 적합)→134
  (지우(여) 출생일 없음 智瑀 +3 · 2024-03-15 智佑 0). 7:3 가중은 그대로다. 추천(김·이·박 × 3성별 × 생일 4 × 선호 오행 없음/5개 = 216요청): 선호 오행 없음 36요청에서
  top10 순서 24·top3 20·1위 5(미학 성별만의 효과), 있음 180요청에서 순서 157·구성 153·top3 141·1위 66(랭커 규칙만 분리하면 118·116·93·46 — (후보, 오행) 7,620쌍 중
  옛 규칙만 +8 인 쌍 5,276). 같은 이름의 카드 한자 변경 0. 웹 /smart 는 `PreferredFiveElement` 를 standard 요청에 넘기지 않아(아래) +8 의 웹 영향은 0.
  /name-analysis(인기 100명 × 3성별 × 생일 3개 900행): 큰 카드 708행이 배정 한자로 바뀜(성별 값까지 386), 옛 큰 카드로 센 성별이 점수와 다르던 600행 중 295행 → 0,
  배지 참 900→848행(火 34·木 18 — 은찬 恩燦 火火·용신 木, 주원 柱元 木木·용신 火), 점수는 900행 모두 ScoringService 와 같다(동등성 유지).
  위 /evaluate·추천·/name-analysis 수치는 ① → ③ 이다. 오분류 정리분(③ → 배포 상태, 스크래치 하네스 — 저장소 빌드 복사본 + 오버라이드 파일): /evaluate(인기 300명 × 남녀 ×
  출생일 없음·2024-03-15·2021-07-08·2023-11-20 = 2,400행, 성씨 김) 이름 성별과 같은 1,124행의 '맞지 않음' 16→0(유찬·은찬·민찬·예찬), 교차 1,124행 36→36(惠 15·建 8·健 8·
  蕙 5 — 동시 13 그대로), 성별 none 152행 0. 배정이 바뀐 행 36(모두 빈 이름 — 賓→彬 27·賓→斌 9), 성별 보너스 변경 68행(여 +3→0 31·+5→+3 21, 남 −2→0 16), 종합 점수 변경
  92행(−8~+7 — 출생일 있는 빈 이름은 배정 글자가 바뀌어 조화도 움직인다, 규빈(남) 2024-03-15 77→69·유빈(남) 2024-03-15 67→73), 종합 색 구간 변경 28행(55+↔70+, 위 400행
  틀로는 3행). 추천 216요청: 빈 결과 0·2회 결정적, top10 순서 43(남 16·여 27)·구성 43·top3 34·1위 6(선호 오행 없음 36요청은 순서 8·1위 0), 같은 이름의 카드 한자 변경 0
  (빠진 이름 휘인 17·소빈 15, 든 이름 소아 12·하인 10 — 생성 풀이 Female 글자를 남자 풀에서 빼던 동작이 10자는 풀림). /name-analysis 큰 카드는 /evaluate 배정과 같은 값이라
  같은 빈 이름 행만 바뀐다(따로 재지 않음). 쌍둥이·3음절·희귀 성씨·필수 글자 생성 풀은 재지 않았다.
  회귀: `OpsVerificationRegressionTests` 의 `Gender_*`·`Aesthetic_ExplicitShownHanja_*`·`Scoring_GenderBonus_UsesAssignedHanja_*`·`NameSeoHanja_DisplayedHanja_IsFirstCombo`·
  `Ranker_HanjaElementBonus_FollowsAssignedHanja`·`Recommendation_ElementBonus_FollowsCardHanja`·`Twin_Reasons_HanjaLine_IsAssignedHanja`·
  `Analysis_WithBirthDate_BigCardIsScoredHanja`·`Analysis_NameFitsYongshin_FollowsBigCard`·`NameSeo_AestheticScores_MatchEngine`(판정 한자 = json combos[0] 도 대조),
  `ToolAccuracyRegressionTests.Analysis_WithBirthDate_OverallReasonMatchesFinalScore`(출생일 있는 분석은 '한자 뜻' = 큰 카드). 기대값은 응답에 보이는 한자로 테스트 안에서
  따로 센다(`ShownHanja`·`ExpectedGenderBonus`). 판정 로직만 옛 규칙으로 되돌리면 결정 ③ 테스트가 실패하는 것을 확인했다.
  오분류 정리 회귀: `Gender_OverriddenHanja_PopularNames_NoMismatch`(유찬·우빈·예찬·규빈·요한·휘찬·동균·학준 남 + 줄리 여 — /name 1순위 조합·발행 sc.no·/evaluate 출생일 없음
  세 곳에 '맞지 않음' 없음), `HanjaGenderOverrideTests.KeywordMisclassified_IsNeutral_ViaOverrideFile`(10자, 정수 코드포인트)·`SameLineCommonPair_ShareOneGender`·
  `HyeongCommonHanja_StayMale_ViaOverrideFile`(옛 이름 _NotOverridden)·키 코드포인트 순 단언. `Gender_ShownOppositeHanja_IsMismatch` 의 /evaluate 사례는 유찬 燦(이제 裕燦 0)에서 혜성(남) 惠星(惠 하드코딩 Female)으로 바꿨다.
  배포 주의(오분류 정리 뒤 최종 수치 — 정리 전과 같다): 블로그 하엘 편 교체 캡처(옛 `docs/naver-blog/images/mean03-hael-page-2026-10.png` — 10/29 정리로 저장소에서 지움, 지금 수정본은 `D:\MyDev\namingkyeol-blog\수정-하엘.txt`·사진 폴더)(81점·+3·'잘 맞음')는 배포 뒤 78점·노트 없음으로
  낡는다(수정 메모의 '(81점)'도). 발행 이름 편에 /name 캡처를 실었다면 점수 카드가 달라진다(희재 81→85·노트 사라짐, 한결 72→71·노트 둘 사라짐 — 본문은 점수를 인용하지 않음).
  재원(미발행 — 73→72·노트 둘 사라짐) 캡처는 배포 뒤에 뜰 것. 로아 86(+5 '잘 맞음') 캡처는 그대로, 하온 83 캡처는 값은 같고 점수 카드 빈 구분선(10/27 수정 전 화면)이 찍혀 있어 되살릴 때 다시 찍는다. 블로그 밖에서 점수를 인용했다면 운영 대비 요한 84→79·우빈 80→75·
  수빈 80→75·서빈 84→79·찬빈 80→75·유찬 75→70(형준·준형 80 그대로)
- ~~**한자 성별 분류 오분류가 화면에 드러남(결정 ③ 뒤)**~~ (2026-10-26 해소 — 사용자 결정: 오분류를 고친 뒤 배포, ③ 의 전반적 점수 하락은 받아들인다):
  문제: 보이는 한자로 판정하자 키워드 분류로 성별이 붙은 글자가 인기 이름 1순위 조합에 올라 '맞지 않음'(−2)을 냈다 — ③ /name '맞지 않음' 342명(남 335) 중 1순위 조합 글자
  燦 135(공개 105)·輝 67(40)·彬 43(37)·均 27(17)·嫣 26·學 16·鶴 9·耀 6, 여자 亨 3·衡 2·乼 1(유찬 裕燦 75→68·우빈 宇彬 80→73·요한 耀翰 84→77·찬빈 燦彬 80→71). 찬 줄의
  쓸 수 있는 글자는 燦·璨·澯·瓚 Female 과 爨 '부뚜막' Male 뿐이라 HEAD 의 +5 '잘 맞음'도 爨 덕이었다.
  원인: 값은 오프라인 분류기 `scripts/classify_gender_tone.py`(→ data/hanja_unihan.json genderPref)의 부분 일치다(C# `GenderToneClassifier` 는 乼 만 같은 값) — 성별 없는
  형용사 키워드(빛날·밝을·맑을·어질·착할 → F, 큰·이길 → M), 독음이 섞인 한글 키워드(학·형·용·창·왕·옥), 영문 부분 일치('male'⊂'female'·'hero'⊂'heron'·'gentle'⊂'gentleman'·
  'fair'). 분류기는 고치지 않았다(전면 재분류는 별도 과제 — 키워드 적중 F 옥 167·M 창 91·F 밝을 79·M 용 70·M 큰 52·F 빛날 46·M 형 35·F 학 30).
  **고친 것 — `data/hanja-gender-overrides.json` +10자 → Neutral**: 燦 U+71E6 '빛날 찬'·輝 U+8F1D '빛날 휘'·彬 U+5F6C '빛날 빈, 밝을 반'·斌 U+658C '빛날 빈'·耀 U+8000 '빛날 요'(F '빛날'·
  '밝을'), 均 U+5747 '고를 균'(F 영문 'fair' = 공정), 學 U+5B78 '배울 학'(F '학' 독음 일치), 鶴 U+9DB4 '학 학'(키워드 '학'이 봉황·나비·제비와 함께 노린 글자지만 두루미는
  장수·선비 상징이라 판단으로 Neutral), 乼 U+4E7C '줄칼 줄'(M '칼' — 줄 음절 이름은 출생 통계상 모두 여자)·茁 U+8301 '싹 줄'(M 'vigor'). 기준 = 뜻에 성별이 없고 값이 그 음절의
  쓰임과 반대인 글자만 고치고 반대 성별로 뒤집지 않는다(찬 음절의 남자 쏠림 98% 는 인구 분포다). 같은 줄 빈출 글자는 묶음(彬 만이면 /evaluate 여자 빈 21행이 彬→斌,
  學·鶴 하나만이면 1순위 9~16명 이동, 乼 만이면 새 쌍 乼利 — 惠 효과).
  **두거나 유지한 글자**: 亨·衡 Male 유지 — '형' 독음 일치(兄 을 노린 키워드)로 붙은 값이지만 형 음절의 쓰임(출생 남자 93%)과 같은 쪽이고(建 Male·惠 Female 관례와 같은 판단),
  이 항목이 '분류가 맞다'고 적어 결정 범위 밖이다. Neutral 로 시험하면 여자 형 5명(가형 佳亨·나형 羅衡·다형·소형·아형)이 풀리는 대신 남자 형 이름 73명(공개 48)이 −2·−3
  (형준·준형 80→78·규형 82→79)이라 순손실 — 여자 형 5명의 '맞지 않음'은 선택기 몫(아래). 惠·慧·蕙 Female 유지 — 셋 모두 Neutral 이면 '맞지 않음' 6명(공개 혜성 蕙星·혜준·혜찬)이
  풀리고 여자 혜 이름 75명(공개 64)이 −2·−3(지혜 81→78·혜원 77→74), 惠 만이면 여자 혜 1순위가 慧 로 넘어가고, 慧 만이면 1순위 이동은 없지만 2~4순위 77쪽(공개 64)이 바뀌고
  여자 50쪽에서 慧 가 빠진다(새 쌍 68 중 뜻 없는 48, `Hye_CommonHanja_ShareOneGender` 실패). 嫣 '아리따울'(女부 — 진짜 여성 글자, 남자 언 이름 26명(공개 18 — 규언 規嫣·도언·
  동언)은 선택기 몫, 彦 을 Neutral 로 해도 Core +2000 으로 嫣 이 이긴다). 玲 '옥 소리'(옥 부류 — 호령 豪玲 공개·건령 대기, 2~4순위에도 대안 없음). 璽 '옥새'(경계 판단 — 값은 '옥새'의
  '옥' 부분 일치에서 왔지만 C# 분류기도 Female 이고 '옥·구슬 = Female' 관례에 든다. 珩 '노리개'는 '형' 독음 일치로 Male 이라 옥 기물 선례로 들지 않는다. Neutral 이면 대기
  남자 3명(새찬·새한·한새)이 풀리고 여자 새 이름 17명(공개 14)이 −2·−3). 纖 '가늘 섬'(纖纖 — 여성 묘사 관용, Neutral 이면 /evaluate 여자 섬이 贍→摻 으로 줄줄이 넘어간다 —
  아섬 亞纖(공개)·유섬(대기)은 선택기 몫). 健·建·乾 Male(힘 부류·하드코딩 관례·陽 — /evaluate 교차 행(여자로 본 건우·건희·민건) 16행, /name 미건 美健(대기) 1명).
  '빛날' 계열 나머지(曜·璨·澯·瓚·熙 등 — 빈출 게이트 때문에 지금 화면·점수 영향 0, 43자 전부 Neutral 시험은 1순위 101명(공개 79 — 여자 희 이름 熙→喜·希·曦)·새 쌍 376개).
  **남은 같은 종류 오분류(별도 재분류 과제 — 2026-10-27 성별 표 전면 적용으로 해소, 아래 성별 규칙 감사 기록)** — 가짜 '잘 맞음'만 만들고 '맞지 않음'은 없어 이번 범위 밖(바꾸면 1순위 대량 이동): 弦 '활시위'(키워드 '활' — 남자 현 1순위 109명)·
  熙 '빛날'·榮·炫·善·柔·圭·明·晶·澐·麟('male'⊂'female')·勢('형')·尙·賢·鴻·昭·靜·仁·郁·創·昌·蒼·鷺('hero'⊂'heron')·仲·容·大·旼(/evaluate 여자 민 144행)·璋(Female 이지만 弄璋 = 아들),
  彥·彦('elegant' Female — 지금 표시 0). /evaluate 기본 배정 쪽 잔여(覠·斅·燏·倂·雚·簅·莞)는 아래 선택기 항목.
  증거 방법: 스크래치 하네스(저장소 빌드 NameForm.dll 복사본 + 데이터 복사본 — 저장소 무변)가 ③ name-seo 의 combos·sc 를 5,340명 차이 0으로 재현한 뒤 글자별·묶음별로 값을
  바꿔 /name 전수(1순위·4칸·g·노트)·/evaluate 2,400행·Select 전 독음(478 × 성별 3 × 용신 6)·추천 216요청을 대조(후보 162자 = 파이썬 분류기 키워드 적중 목록). 데이터·일관성
  두 검토가 별도 프로브(실행 폴더 오버라이드 파일)와 실제 HTTP /evaluate 84행으로 다시 셌고, 재생성은 실제 체인(/hanja → /name, 2회 바이트 동일)·감사 5종 통과.
  **영향(③ → 배포 상태)**: /name sc 346명(공개 245·대기 101) — Δt −3 27·−2 20·+2 294·+4 5(공개 −3 22·−2 16·+2 204·+4 3), 남 298명 평균 +2.03·여 48명 −2.48, 5점 이상 하락 0,
  인기 100·300·500위 안 3·13·28명, 노트 문구 324명(공개 228). '맞지 않음' 342→45명(공개 233→27 — 남은 원인 嫣 26(공개 18)·亨 3·衡 2·璽 3·惠 3·蕙 3(공개 3)·玲 2·纖 2·健 1,
  인기 300위 안 0 — ③ 은 유찬·은찬·민찬·우빈·예찬·성빈·규빈·승빈 8명), 동시 96→14, g 음수 246→31. 사례(HEAD → ③ → 배포): 유찬 75→68→70·우빈·규빈·예찬 80→73→75·
  요한 84→77→79·찬빈 80→71→75·휘찬 82→77→81·동균 80→73→75·학준 76→76→78·줄리(대기) 79→76→78, 대가로 '잘 맞음'을 잃은 여자 빈 이름 수빈 80→78→75·서빈 84→82→79·
  예빈 80→78→75. 1순위 조합·대표 뜻·서사 0명, 2~4순위 23쪽(공개 17 — 남자 빈 22쪽은 3~4순위 賓 쌍 27개가 빠지고 彬·斌 쌍(웅빈·찬빈·혁빈은 순서만), 요은 4순위 瑤恩),
  새 쌍 27(瑤恩 외 26개 손으로 — 위 combo-meanings), mean 모순 새로 0, hanja-seo·hanja-quality·name-flags 바이트 그대로. 운영 HEAD 대비 전체 수치는 위 ③ 기록의 '영향'.
  두더지 검수: audit E 새 글자 岔 '갈림길'·槎 '나무 벨'(공개 차빈 3,388위 3·4순위 岔彬·槎彬 — 옛 嵯賓·茶賓). weak 로 막아도 且彬·奲彬 → 奲彬·挓彬 으로 차 줄 희귀 글자가 이어
  올라와 수렴하지 않아 weak 는 더하지 않았다(彬 관련도 4015 > 賓 1880 — 선택기 몫). E2 0. 배포 전 우빈·규빈·차빈 페이지를 눈으로 볼 것(남자 빈 페이지 다양성 — 아래).
  '惠식 부작용'(오버라이드가 1순위를 다른 성별 글자로 넘김): /name 1순위 이동 0. /evaluate 출생일 없음 배정 이동은 賓→彬 43명(남자 빈 — /name 과 같아짐)·耀→瑤 4명(여자 요 —
  소요·요원·요은·지요, 瑤 '아름다운 옥' Female 이라 +3 유지, /name 耀 와 새로 갈림)뿐
- ~~**[결정 대기] 조합·배정 선택기의 성별 처리가 서로 다르고 판정과 어긋남**~~ · ~~남은 같은 종류 오분류(별도 재분류 과제)~~ (2026-10-27 해소 — **성별 규칙 감사 기록**,
  사용자 결정: 고친 성별 표(k) + D2 + 선택기 O3 + 생성 풀 불용 필터를 한 번에, 출생일 없는 /evaluate 점수 하락은 받아들임). 규칙·오버라이드 계약은 '데이터 소스'의 성별 선호 계약.
  **선택기 O3** = O1 + O2(`Application/Engines/Utils/HanjaSelector.cs`):
  O1 — `TopComboCandidates` 가 빈출 게이트 안에서 `ExcludeOppositeGender` 를 부른다(대안은 Select 와 같은 순서로 비약자·기본 영역이 있으면 그 안에서, 가중치 +40/−400 그대로).
  보완 ① 이체자 접기 `DistinctGlyphVariants`(`HanjaData.GlyphVariantKey`·`IsGlyphVariantStandard` ← data/hanja_variants.json 의 자형 쌍 — kZ·kTraditional/kSimplified·kJapaneseOld/New
  가운데 하나 + K2 + 같은 부수 + 신뢰도 high/medium, 99쌍. 대표는 묶음 표준(彦·凜·實·豐), 표준 조합이 풀에 없으면 순위가 높은 쪽, 빈칸은 같은 게이트 다음 후보). 뜻 이체(彬斌·德悳·佑祐·
  圭珪·傑杰)는 HEAD 가 함께 보이던 것이라 접지 않는다. 岩·巖·鍾·鐘도 접지 않는다(자형이 눈에 다르고 HEAD 부터). 夛(多 이체 — 자형 쌍 목록에 없음)는 접지 않고 같은 날 후속으로 weak(曅 선례 — 다형·다안·다올·다찬·다혁·다휘·다령
  3·4순위가 빠져 조합 3개, 새 쌍 0). 같은 줄 奲 '풍부할 다'는 둔다. 보완 ② 반대 성별을 빼 빈 칸은 약자·확장 영역으로 다시 채우지 않는다(조합 수 감소 48쪽·공개 28, 소실 0, 1개짜리 22쪽 — 산아·산휘·나형 등).
  O2 — `HanjaSelector.DefaultAssignment`(2음절 = `NameSeoHanja.Combos[0]`, 조합 없으면 Select 용신 없음)를 ScoringService 출생일 없음 분기와 AestheticEngine displayedHanja=null 폴백이 쓴다 —
  /name 과 /evaluate(출생일 없음, 같은 성별)의 한자·성별 보너스·노트가 4,806명 100% 같다(`NameSeo_EvaluateNoBirthDate_SameHanjaAndGenderAsNamePage`). 출생일이 있으면 용신 배정 그대로
  (코드 효과 0 — 바뀐 행은 모두 데이터 효과). **/name-analysis 출생일 없는 큰 카드는 O2 를 적용하지 않았다**(성별 채점 없는 경로 — 따로 결정, 아래).
  결과(HEAD 9a6f510 대비): /name 1순위 1,326명(공개 962·인기 300 안 56)·칸 하나라도 2,578명(공개 1,876 — 후속 夛 weak 7쪽 포함), 새 쌍 3,771(뜻 0 누락 — 3,507쌍 손으로·11쌍 같은 훈 재사용), sc 1,079명
  (공개 772 — Δt −5 62·−3 737·−2 247·−1 3·+2 30), '맞지 않음' 45→12(공개 27→4 — 건령·미건·새찬·새한·한새·혜건·혜상·혜석·혜성·혜준·혜찬·호령, 빈출 게이트 안 대안 없음),
  동시 노트 14→5. /evaluate 출생일 없음(인기 300 × 남녀 600행): 배정 412·종합 248행 변경(−5 30·−3 179·−2 39 — 지우(여) 智瑀 75→智宇 72·지민(여) 78→75·지후 81→78).
  대표 뜻 686명(공개 324)·서사 124명(공개 94) 변경(최종 — 오전 629·72명에 후속 정독 손질 뜻 112·서사 54명) — 빠진 글자의 훈을 말하던 문장(언 26명 嫣, 형 亨, 섬 纖,
  인 仁 '어질' 17명, 후속의 勝 '이길'·鷺·鴻·才·士·榮 '영광'·慶·懿·種 등)은 손으로 고쳤다. comboMeans 19,541→19,464쌍.
  두더지 검수 4라운드: weak +44(884 — 후속 夛 +1 로 885), 불용 11차 疝 1(991), 대표 훈 尙 '숭상할 상'(99) — 근거는 HanjaData.cs 2026-10-27 블록, 회귀 `WeakGivenNameHanjaTests.MoleAudit20261027_*`.
  **생성 풀 불용 필터**: ThreeSyllableEngine·TwinNameEngine·ParentBasedNamingEngine.GetFilteredHanja·FamilyNarrativeExtractor 가 `HanjaSelector.IsUsableNameHanja` 로 거른다
  (`Tests/GenerationPoolForbiddenTests.cs` — 생성 결과 문자열에 불용·뜻 없는 글자 0). 2026-10-28 부모 엔진 개편 뒤 GetFilteredHanja 는 키워드·성씨 뜻 한자를 찾는
  범위로만 쓰고(앞부분을 잘라 '한 글자'로 쓰지 않는다), FamilyNarrativeExtractor 세대 조합은 공통 글자 + 실명 짝 글자(RealNamePartners — 짝 음절의 보이는 한자가
  쓸 수 있는 글자일 때만)라 같은 테스트의 세대 조합 단언을 다시 썼다.
  ⚠️ **성별 값 → 관련도 +5 부작용**: `CalculateRelevanceScore` 는 GenderPref 가 Neutral 이 아니면 +5 라, 성별 값을 바꾸면 성별 없는 표시(`OrderForDisplay` — /name-analysis 큰 카드·
  필수 글자 뜻 줄·희귀 성씨 HanjaOptions·'한자 예' 폴백)와 성별 none 이름 조합(SelectCombos·Select 'none' — /evaluate 성별 미선택)·/evaluate 후보 표 순서(UsableByReading =
  FindByReading 관련도 순)도 움직인다. 이번 표 적용으로 /name-analysis 출생일 없음 큰 카드 첫 글자가 1,227명(인기 300 안 51) 바뀌었다 — 모두 옛 카드 글자가 성별을
  잃은 경우(F→N 908·M→N 375, 점수 무변: 아인 娥仁→娥璘·다인 茶仁→茶璘·한결 漢潔→漢決·도윤 都潤→導潤). 대량 재분류 때는 이 효과를 따로 셀 것.
  같은 날 후속에서 성별 없는 표시 정렬만 +5 를 빼 보았다가(노 1순위 努 복구 — 10/23 김노아) **되돌렸다**: 관련도 동점이 많아 +5 가 꽃·옥처럼 성별 결이 뚜렷한 훈을 앞세우는
  동점 깨기 노릇을 하고 있어, 빼면 코드포인트 순으로 연 蓮→然 '그럴'·하 荷→夏·영 榮→映·화 花→和·보 寶→保·중 仲→中·향 香→向(1순위가 HEAD 와 다른 음절 33 → 39)이 되고
  비 상위 10에 剕 '발 벨'·匪 '비적'·仳·匕 이 올라왔다. 큰 카드 첫 글자 HEAD 대비 1,227 → 1,352명(인기 300 안 51 → 73), 큰 카드 = /name 1순위 조합인 여자 이름 824 → 489명
  (서연 /name 書蓮 ↔ 카드 書然). 그래서 **+5 는 모든 경로(조합·배정·표시 정렬)에 그대로**다(`HanjaData.GenderLabelRelevanceBonus` — 상수만 이름을 붙임).
  최종: 큰 카드 첫 글자 HEAD 대비 1,227명(공개 890·인기 300 안 51 — 공개 = pa 없음·지남), 출생일 없는 미학 점수 0명 변경, 큰 카드 = /name 1순위 조합 여 752→824·남 884→1,286·
  none 152→153명(HEAD → 지금). 노는 성별 없는 경로 모두 璐(아름다운 옥) — /name-analysis 출생일 없는 큰 카드·/evaluate 성별 미선택(노아 璐娥)·/name 노을(none 3순위 璐乙),
  남자 노아는 /name 努亞·/evaluate(남) 努亞. 회귀 `GovernmentListed_NoLongerHandicapsNo`(璐·努 순서와 차이 = +5 하나)·`OrderForDisplay_GenderLabelBonus_KeepsNameFriendlyFirst`.
  옛 큰 카드 1순위가 바뀐 음절 33개(인 仁→璘·호 晧→豪·세 勢→世·희 熙→喜 등 — 모두 이름 글자)와 표시 상위 10 새 글자 83자(譫 '헛소리'·哮 '으르렁거릴'·弄 '희롱할' 등 —
  두더지 미검수)는 아래 큰 카드 결정 때 함께 볼 것
- **[결정 대기] /name-analysis 출생일 없는 큰 카드**: O2 를 적용하면 인기 100 × 3성별 × 생일 3 기준 900행 중 약 560행이 바뀐다. 성별을 받아 DefaultAssignment 로 앞세우면
  남자 노아 = 努 가 된다(김노아). 성별 없는 표시의 관련도 +5 를 빼는 안은 시험 뒤 되돌렸다(위 부작용 기록) — 큰 카드 첫 글자 HEAD 대비 1,227명, 표시 상위 10 새 글자 두더지 검수가 함께 남았다
- **/name → /evaluate 링크가 성별을 넘기지 않는다**: `frontend/src/app/name/[slug]/page.tsx`(456·532) 의 `/evaluate?name=…` 에 gender 가 없어 기본 흐름(성별 미선택)은 /name 1순위와 다른
  한자를 보일 수 있다(성별 있는 4,806명 중 841명·공개 600 — HEAD 3,060, 가령(여) 佳玲 ↔ 可玲). 넘기려면 아래 성별 반올림 차이를 먼저 정할 것(경계 10명)
- **차빈 3·4순위 岔彬·槎彬·남자 빈 페이지 다양성**: 성별이 아니라 관련도 구조(彬 4015 > 賓 1880) 탓이라 O3 로 풀리지 않는다(2026-10-26 기록 그대로)
- **[결정 대기] 순우리말(pk) 이름의 성별 판정 한자**: /name pk 는 '한자로 쓴다면(참고)' 조합의 1순위로 성별 보너스·'한자 성별 선호도' 노트를 받는다 — pk 120명 중 31명
  (공개 29 — 하늘 荷乻 +3·윤슬 潤璱 +3·아라 雅羅 +3·소담 素湛 +5·세찬 勢燦 +3), '맞지 않음' 0명(2026-10-26 오분류 정리 전 ③ 은 36명·공개 33, '맞지 않음' 6명 — 늘찬·다찬·세찬·
  솔찬·찬별·해찬 燦). 페이지(ND-3)는 그 조합을 추천이 아닌 참고로 보이고 featured 를 끈다(HEAD 는 옛 규칙으로 94명 — 회귀는 아님). fx 처럼 '보이는 한자 없음'으로 볼지
  (NameSeoHanja.DisplayedHanja 가 pk 에 null — dump-name-scores 에 pk 플래그 입력이 필요, 31명 재생성) 정할 것
- **[후속 선택지] 의미 카테고리·톤 가점도 보이는 한자로**: 지금은 음절의 쓸 수 있는 글자 전부(`UsableByReading`)를 본다. 바꾸면 /name 224명(공개 128) m 9→7(총점 −2) —
  218명이 조합 없는 이름(fx·3음절 등)이고 6명은 1순위 조합 글자에 카테고리(자연·덕목·개념)가 없다. ⚠️ 비대칭: 보이는 한자가 없으면 성별은 0(중립)인데 의미는 카테고리
  +20 을 잃어 감점이 되므로 조합 없는 이름만 깎인다(/name 톤은 neutral 이라 톤 경로 영향 없음). /evaluate(인기 100명 × 남녀 × 톤 3 = 600행)에서 의미 −1 인 행: 출생일 없음
  174(strong 10→9 100·soft 10→9 69·8→7 5)·2024-03-15 228·2021-07-08 251 — 모두 soft·strong 톤 가점 경로(neutral 톤 0). 재계산식은 덤프 m 5,340명·/evaluate 1,800행과 일치
- **/name 성별 반올림이 프론트와 다르다**: `NameSeoHanja.Gender`(조합·점수)는 남녀 비율을 각각 버림하고, 프론트 `genderSplit`(배지·남녀 막대·메타 설명)은 남자 % 를 반올림해
  여자 = 100 − 남자로 정한다 — 경계 10명(서우 54위 남 40.29% → 페이지 '여자 60%'·여자 이름, 지빈·희율·명빈·기은·민효·가엘·정유 공개, 영연·로다 개방 대기)은 페이지가
  남/여 이름인데 조합·점수는 none 이다(옛 Program.cs 부터). 2026-10-26 에 백엔드를 반올림으로 맞춰 시험하니 1순위 조합이 명빈 明彬→銘彬·정유 晶柔→情裕(조합 4개 모두 교체 —
  creative 뜻 '맑고 부드러운 결을 지닌'이 晶·柔를 잃는다)·영연 榮然→榮蓮·로다 露茶→璐多로 바뀌고, 새 조합쌍 10개(情裕·敏曉·榮緣·榮蓮·精有·精裕·英緣·英蓮·貞有·銘賓)에
  조합 뜻이 없어 audit C 가 실패했다(점수: 지빈 75→78·명빈 75→73(彬 −2)·영연 80→85·로다 82→85, 나머지 6명 무변). 조합 뜻 윤문·뜻 점검이 필요해 되돌리고 미뤘다
- **/name-analysis 출생일 없는 경로는 성별을 보지 않는다**: 미학을 성별 없는 3인자 호출로 채점해, 출생일 없이 성별을 골라도 성별 보너스 0(출생일이 있으면 ScoringService
  경로라 성별 반영 — 기존 동작)
- **/smart 가 선호 오행을 넘기지 않는다**: `SmartRecommendationService` 가 `PreferredFiveElement` 를 standard 요청에 넘기지 않아 /search 의 선호 오행이 버려진다 —
  랭커 자원오행 +8·음령 +5 는 POST /api/v1/recommendations 를 직접 부를 때만 작동한다(넘길지 별도 결정). 2026-12-14 부터 /search 는 `?preferredElement=` 를 읽지 않고
  `preferredFiveElement` 도 보내지 않는다(결과가 달라지지 않는데 뜨던 '용신 적용 중' 배너 삭제 — `frontend/tests/fix1214-search-preferred.test.mjs`). 서버에서 넘기기로 하면 /search 의 요청 필드와 배너도 함께 되살릴 것
- ~~**쌍둥이 '공유의미' 세트 설명**~~ (2026-12-01 이름 품질 묶음 K3 해결): 옛 테마 설명은 영문 카테고리 코드("'NATURE' 의미를 공유하는 이름 세트")였고 엔진 내부 글자 기준이라
  카드 한자(佑正·允珠)와 맞지 않았다. 지금은 한글 문장이고 카드에 보이는 훈이 테마 훈 표에 있을 때만 만든다(아래 '추천 엔진 파이프라인'의 TwinNameEngine 줄).
  사전의 갈래 칸(`HanjaInfo.Category`·`TonePref`)은 근거 문장의 부분 문자열로 매긴 분류기 값이라(周 '두루'·民 '백성' → 자연, 麟 '기린' → 덕목, 叡 '밝을' → Strong)
  테마 판정에 쓰지 않는다 — 다른 화면에서 이 칸을 '뜻'으로 말할 때도 같은 함정이다. 프런트 `lib/twin-sets.ts` 의 영문 코드 대체 분기는 이제 닿지 않는다(남겨 둠)
- ~~**이중 이름 대표 한자가 /evaluate·standard 탭과 다르다**~~ (2026-10-28 안 1a — 사용자 승인으로 해결): 옛 `DualNameEngine` 은 `UsableByReading` 을 Category 점수
  (덕목 3 > 자연 2 > 개념 1)로 다시 정렬해 첫 글자를 골라 weak 양보·빈출·성별·용신을 보지 않았다 — 카드 한자가 '이 이름 평가하기' 링크의 /evaluate(출생일·시각·성별을 싣는다)와
  달랐고(필립 筆岦 ↔ 남 駜粒·여 熚粒), 대안이 있는데 weak 글자(단=壇·비=備·사=赦·피=彼·하=何 등 14음절), 남·여 요청에 반대 성별 글자(노아(남)=璐娥·루나(여)=壘羅),
  `HanjaMeaning` 에 Meaning 전체(이삭 削 '깎을 삭, 채지 소, 칼집 초')가 실렸다. /search 이중 이름 탭은 카드 `Hanja` 가 비어(세리프 자리에 한글 이름) 한자가 태그 칩으로만
  보였고, 지도에 같은 영어 이름이 두 번(12개 — 뒤쪽 블록) 있어 Sophia·Olivia·Hannah 카드가 두 장씩 나왔다. 고친 것: 대표 한자 = `HanjaSelector.Select`(요청의 용신 —
  HarmonyEngine 과 같은 계산), 뜻 = 음절마다 `GlossForReading`(' + ' — 프런트 parseHanjaMeaning 이 /[+·]/ 로 자른다), 컨트롤러·SmartRecommendationService·RecommendationService 가
  출생 시각을 넘김, /search 탭 카드 `Hanja` = 엔진 글자·태그는 EN 하나, `english_korean_names.json` 겹친 12개를 첫 항목 자리에 합침(Benjamin·Thomas 는 한글 목록 합집합 —
  122→110항목, 한글 쌍 147→135, 기본 목록 6개(김·남궁 × 성별 3) 이름 그대로), /dual-name '카드의 한자와 다를 수 있어요' 안내를 '같은 조건으로 같은 한자' 안내로.
  잰 값(스크래치 하네스 — 저장소 빌드 복사본 전후, 영어 이름 110 × 성별 3 × 출생일 4 × 시각 없음·09:30): /evaluate AssignedHanja 일치 62/1,272 → 1,200/1,200행(행 수 차이는 겹친 카드),
  weak 칸 744(대안 있음 720) → 24(대안 없음 — 토 兎 뿐), 남·여 요청의 반대 성별 글자 216/848 → 0/800행(영어 이름 성별과 같은 요청 72/424 → 0/400), 뜻 조각 = GlossForReading
  768 → 1,200/1,200(다중 훈 조각 504 → 0), 겹친 카드 요청 72/2,640 → 0, 같은 (성별·출생일·시각) 안에서 같은 음절이 이름마다 다른 글자 0 → 0. /search(이중 이름 후보가 있는 영어 이름 45 ×
  성별 3 × 출생일 2 × 시각 2 = 540요청): 이중 이름 카드 Hanja 0/636 → 600/600, 같은 응답 standard 탭에도 든 127번 중 같은 한자 4 → 127, POST /recommendations 후보의
  HanjaMeaning = 카드 Hanja 의 훈 0/127 → 127/127. 회귀 `DualNameEngineTests.DualName_*`·`Smart_DualNameTab_CardHanjaFilled_SameAsStandardTab`·
  `Recommendation_DualCandidate_HanjaMeaning_IsGlossOfCardHanja`(기대값은 ScoringService·사전 FindByReading + 불용·뜻·weak 판정으로 테스트 안에서 따로 셈).
  **남은 것**: ① 성별 '무관'(/dual-name 기본값 — 링크의 /evaluate 도 성별을 빼서 none 그대로 넘긴다, 화면 일치 우선 결정)에서 남자 영어 이름이 Female 글자를 받는다 —
  184행 중 42행(노아 鷺雅·아론 雅惀·아담 雅倓·아이작 雅李作·안토니 安兎馜·요한·요나단 瑤(출생일에 따라)·리암 馣(2021-07-08), 옛 엔진 40행). 매핑 성별을 쓰면 글자는 맞지만
  /evaluate(none)와 다시 갈라진다(링크에 성별을 실으면 점수의 성별 보너스도 바뀐다). ② 용신 배정이 obscure 글자를 앞세운다 — 피 髲 '다리'(피터·소피아)·암 頷 '끄덕일'(리암)·
  루 慺·니 柅(남)·필립(남) 駜 '살찔'·립 粒 '낟알'. 피는 어느 경로든 皮 '가죽'/髲/被 '입을'(彼 '저'는 weak). ③ 토는 土·兎·兔 모두 weak 라 안토니 = 兎 '토끼'(대안 없음).
  ④ 같은 영어 이름도 출생일·출생 시각에 따라 한자가 바뀐다(사이트 설계와 같음 — 시각 09:30 을 넣으면 1,320요청 중 121요청이 바뀜). ⑤ 영어 이름 없이 성별 '무관'으로 받는
  기본 목록은 출생 수 순이라 성 김 남자 10·여자 10 이다(2026-12-11 결정 11-1 — 옛 지도 순서 앞 20개는 14·6, 지도에 gender 'none' 항목 0)(2026-11-27 부터 무관이면 머리는 '한·영 이중 이름 N가지'만 쓰고
  '성별에 맞춘'은 성별을 골랐을 때만 — 0개 안내의 '칸을 비워 두면 성별에 맞는 이중 이름을 추천해 드려요'는 남아 있다). ⑥ 데이터 한계 — 한글 음역 음절 123개 중
  57개는 쓸 글자가 없어(레·클·스·트·엘·에 등) 영어 이름 110개 중 67개가 후보 0(2026-12-01 단열·이단을 지운 Daniel·Ethan 포함 — 옛 65), 존(John)은 1음절이라 길이 검사로 빠진다
  (2026-12-02 부터 /dual-name 이 그 까닭을 알린다 — 67개 모두 구체 문장, 위 '추천 엔진 파이프라인'의 DualNameEngine 줄)
- ~~**부모 이름 엔진 성씨 뜻**~~ (2026-10-28 부모 엔진 개편으로 해소 — 성씨 한자는 `SurnameData.RepresentativeHanja`, 뜻 매칭은 훈의 낱말 일치):
  옛 엔진은 성씨 독음의 사전 글자 Take(2)(璞·博·最·催)를 적었고, 같은 개편에서 고친 것 — 어머니 성 + 어머니 이름(어머니 전체 이름)이 어머니 성·이름을 준 실행의
  첫 후보 100%, 문소리·복합(b)이 이름 칸에 아버지 성을 넣어 3~4음절('김김춘리'), 두 부모 이름을 이어 뒤집은 4음절('김연서수민')·부모 이름 그대로·반복, '한 글자' =
  사전 삽입 순서 앞 5·10·15자(춘·추·천·해·운), 부분 일치 뜻 매칭('사랑' 첫 카드 '폐총'·김 '금' ⊂ 임금), 의미융합의 본음 음절(민련·아녀), 세대연결의 사전 앞 10자·
  '현대/전통적' 문구, 음운유전(0건), 성씨 자동이 부모 이름·키워드가 있어도 섞임, 사람 이름 꼴 방식 값, 공용 금칙어 미적용. 조사 하네스 입력 격자 1,386실행 전후
  (스크래치 `pbfix/compare.py`): 3음절 이상 35.7% → 0, 첫 글자 = 아이 성 5.7% → 0, 부모 이름 그대로 2.3% → 0(이 값은 엔진이 성 칸 빈 전체 이름을 나누던 1차 —
  나누기를 SmartRecommendationService 로 옮긴 1차 검증 뒤로는 나눠 보낸 실제 /search 흐름 0, 전체 이름을 이름 칸에 넣은 엔진 직접 호출(POST /recommendations/parent-based·
  POST /recommendations, /parent-based 폼에서 성 칸을 비우고 '김민수'를 넣은 경우 — 격자 검색 구성 252실행) 174건(0.7%)·아이 전체 이름 = 부모 전체 이름 30건·첫 카드가
  부모 이름인 실행 63(S03 '지훈' 42·S01 '민수' 21)·부모 이름 후보가 든 실행 150/252 — 2차 검증 뒤 0, 아래), 반복 3.2% → 0, 공용 금칙 4.0% → 0,
  부정 음절·성+이름 부정 패턴 8.9%·10.4% → 0, 실명(20명 이상) 21.7% → 100%, 첫 후보 = 어머니 전체 이름 756/756 → 0, 첫 후보 실명 18.8% → 100%,
  5개 미만 실행 36 → 0(후보 0 은 전후 0), 실행당 평균 38.1 → 19.6, 유행 이름 1.2% → 1.7%(1차 값 — 1차 검증 뒤 같은 격자를 다시 재면 1.3%, 상위 10은 2.3%·민서 253건,
  2차 검증 뒤 아래). POST /recommendations 상위 10(성·키워드를 준 162요청):
  부모 후보 카드의 한 글자 금칙 57·첫 글자 = 아이 성 37·반복 3 → 0, 1위가 부모 후보인 요청 16('이화'·'해지'·'아아') → 44(모두 실명).
  ⚠️ 위 '첫 후보 = 어머니 전체 이름 756/756'은 조사 원본(cands/runs)을 다시 세면 819/819(어머니 성·이름을 준 13구성 × 63)이고, '후보 0 은 전후 0'은 격자에서만
  맞았다(아래 1차 검증).
  **1차 검증 뒤 고친 것(같은 날, 스크래치 `pbfix2` — 저장소 빌드 복사본 전후 하네스 `compare.py`, 입력은 조사 격자 + 현실·키워드·한쪽 부모·엣지·/search 꼴)**:
  (1) 성별 — 배너·부모 글자 조합·키워드 이름이 성별을 보지 않아 격자 성별 지정 924실행의 배너 399(43%, 남아 315/462 — 남아 + 박지훈/최지은 → 은지 남 2·여 5,545,
  김민수/이서연 → 수민), 현실 입력 배너 656/1,736·상위 10의 21.6% 가 반대 성별이었다 → 반대 성별로 기우는 실명(`NamingPrinciples.GenderLeanLabel`)은 본 목록에서 빼
  예비 ④로만: 격자 배너 0/924·상위 10 0/8,816, 현실 배너 0/1,736·상위 10 0/17,022. (2) 후보 0개 — 격자 밖 흔한 입력: 키워드 30종 × 성 16 × 성별 3 1,440실행 중
  272 → 22(남은 것 제갈 16·선우 남아 6 — 봄·꽃과 한글 없는 tree·Love·ㅋㅋ·123. 봄·꽃을 '뜻 없는 키워드'로 적었던 것은 틀렸다 — 아래 2차 검증 ⑤), 키워드 62종 × 성 5 × 3 930실행 55 → 0(5개 미만 214 → 23), 한쪽 부모만 180실행
  18 → 0(5개 미만 38 → 0 — 김 병철·철·식·숙…), 현실 입력 5개 미만 6 → 0. 예비 경로 ①~④(엔진 목록). 숲·햇님·행복·기쁨·평화·평안 뜻 표, 두음 꼴 글자의 둘째 자리
  본음(林 → 우림·예림 — 옛 검사는 두음 꼴만 봐 林이 한 번도 맞지 않았다), 명사형 기본형(따뜻함 → 따뜻하다·밝음 → 밝다·건강하게), 복성 성씨 뜻(남궁 '집'·황보 '클'·
  선우 '곱다'), 박(朴) '나무'. (3) 동음 훈 거짓 설명 — '신의 손' 첫 카드 63/63 이빈 履賓('신 리'=신발·'손 빈'=손님), '겸손'(뜻 표 키 부분 일치) 手賓, '달' 주현 注懸·
  甘, '하늘' 倡 '광대 창', '비' 彗, 성씨 석 廻 '돌 회' → 뜻 갈래 표·키 낱말 일치·'… 이름' 훈 제외: 격자 P14 履·賓 678/899 → 0/693(첫 카드 수안 — 手 '손 수';
  神 '귀신 신'은 불용), 키워드 실행 '달' 注懸甘 640/720 → 0, '겸손' 手賓 145/205 → 0. 성씨 뜻 낱말은 그 성씨 독음 조각의 한 낱말 훈 + 사전 낱말만(張 '배 부를'을
  배·부를로 쪼개지 않는다)·마(馬) '말'·국(鞠) '공'·채(蔡) '풀'·함(咸) '다'·석(石) '섬' 같은 동음도 표로 막고 閔 '근심할'·杜 '막을'·孔 '구멍' 같은 훈은 쓰지 않는다.
  (4) /search 합류 — 프런트가 부모 성을 나눠 보내자 standard 탭·TopPick 에 부모 후보가 섞였다(검증 72요청: 상위 10의 33%, 1위·TopPick 46%) →
  SmartRecommendationService 가 standard 요청에 부모 성·이름·키워드를 넘기지 않는다: 부모 입력 9종 × 성별 3 의 옛 꼴/새 꼴 비교에서 standard 상위 10이 다른 입력
  21/27 → 0, 1위 16 → 0, TopPick 16 → 0, 새 꼴 standard 상위 10의 부모 라벨 카드 76(최대 7) → 0. (5) 짝 글자 훈 인용 59.7% → 0(위 '보이는 한자'). (6) 키워드 소리
  그대로 첫 카드 423/1,168(36%) → 96/1,418(6.8% — 뜻 한자가 없는 키워드만: 김미래·김다정), 명사형 어미 소리(예음·다함·여름) 키워드 30종 실행 144·62종 실행 257 → 0('음악'의 '음'은 첫 음절이라 그대로), 낯선 글자 폴백(튼튼 獜駉) 215 → 0,
  낱말 이름(서민 378·승리 168·우리 140) 741 → 0, 아이 성 메아리 배너 42 → 2(전체 0.5% 는 뒤로만). (7) 성 칸이 빈 전체 이름 나누기를 엔진에서 SmartRecommendationService
  로 옮기고 프런트 규칙과 맞춤(남궁민 → 남궁 + 민·제갈량 → 제갈 + 량 — 옛 백엔드는 남 + 궁민·제 + 갈량으로 나눠 '어머니 성씨 '제'를 첫 글자로…' 거짓 설명), /parent-based 폼은 '이름 칸에는 성을 뺀 이름' 안내·
  한글 없는 키워드 제출 전 안내(lib/parent-naming.ts keywordHasHangul), 카드 '이름의 결' 펼침의 설명 중복 제거, 옛 '신해솜모델' 라벨 null.
  격자 실행당 평균 19.6 → 17.6(반대 성별·낱말 이름이 빠짐), 현실 24.0 → 21.8. POST /recommendations 직접 호출(162요청)은 합류 그대로 — 1위가 부모 후보 44 → 43.
  **2차 검증 뒤 고친 것(같은 날, 스크래치 `pbfix3` — 저장소 빌드 복사본 전후 하네스 `compare.py`·`cmp_svc.py`·probe hanjacmp, 입력은 조사 격자 1,386 + /search 꼴 252 +
  키워드 40종 × 성 17 × 성별 3 2,040 + 현실 2,604 + 한쪽 부모 180 + 엣지 81 + 키워드 30종 1,440·성씨만 483 + /search 54·POST /recommendations 162요청)**:
  (1) 성 칸 없이 전체 이름(엔진 직접 호출) — 엔진은 그대로 나누지 않고(한울림 보호) 성 칸이 빈 3자 이상 이름의 나눈 이름 부분·성 + 이름을 거르기 목록(Ctx ParentGivens·
  ParentFulls)에만 더한다: 격자 검색 구성 252실행의 부모 이름과 같은 후보 174 → 0, 아이 전체 이름 = 부모 전체 이름 30 → 0, 첫 카드가 부모 이름 63 → 0, 부모 이름 후보가
  든 실행 150 → 0(나눠 보낸 실제 /search 흐름은 전후 0). (2) 키워드만 — 뜻 표에 이름 훈 낱말(봄 → 따뜻할·싹, 꽃 → 꽃부리, 꿈 → 바랄, 축복 → 복, 예술 '아름답다' → 재주 —
  `茗 '차 싹'`은 SenseExcluded)과 예비 ⑤(엔진 목록): 2,040실행의 0개 8 → 0, 5개 미만 51 → 0(흔한 성 10개 1,200실행 25 → 0), 첫 카드 = 성씨 뜻 잇기 94 → 0(봄 47·꿈 16·
  축복 16·꽃 15 — 김 + 봄 → 철민 '쇠'), 반대 성별 이름(성별 안내 붙음) 상위 10에 0 → 53(같은 성별로 5개가 안 되는 실행만 — 강 아이 + '강' + 딸의 예강·태강); 키워드 30종
  1,440실행 0개 22 → 16(남은 것은 모두 한글 없는 tree·Love·ㅋㅋ·123 + 제갈·선우 — 폼이 제출 전에 막는다), 5개 미만 70 → 48. 반대 성별 예비 단계(⑤의 성별 완화·④)는
  5개를 채울 만큼만 붙인다(한쪽 부모 180실행 상위 10의 반대 성별 101 → 53). (3) family-meaning 카드 한자 = /evaluate 배정(위 '보이는 한자') — 격자 상위 10 780/1,002 → 0/1,998,
  현실 입력 상위 10 2,341/3,618 → 0/5,247(다른 장 수). (4) 키워드 두 자 카드의 약자(weak) 한자 — 키워드 40종 68장·30종 64장 → 0(약자는 한자를 보이지 않는 짝 글자 경로로만).
  (5) 비실명 부모 글자 조합의 반대 성별(김 + 광식 + 딸 → 첫 카드 '식광') → 예비 ④: 한쪽 부모 첫 카드 반대 성별 1 → 0. (6) 낱말 이름 표 18 → 40개(이환·이산·이완·진리·경리·
  현직·시월·성경·경성·찬양·동해·서해·대양·소중·희소·천하·해지·은총·환희·신비·영광·영웅 — 격자·키워드·현실 출력 덤프를 사람이 검수)와 끝 음절 '자'(영자·경자·순자·명자·정자 —
  '사랑'의 慈 짝): 새 낱말 이름 격자 521·키워드 40종 551·현실 261 → 0, '-자' 이름 56·170·216 → 0. (7) 메아리 — 복성 첫 음절 = 이름 첫 글자(제갈제윤)는 공통 거르기에서 뺌
  (격자 20·현실 5·키워드 3 → 0), 성의 두음 꼴 = 이름 첫 글자(이 + 리윤)는 뒤로(격자 상위 10 6 → 2, 현실 20 → 0). (8) 유행 이름은 목록에서도 뒤로(부모 첫 글자 잇기 '민서'):
  격자 상위 10 2.25% → 0.04%(민서 253 → 6), 현실 0.87% → 0(전체 비율 1.29% → 1.27% 그대로). (9) 배너 주석 — 두 부모 이름에 다 있는 음절은 설명이 말한 부모로(위 '보이는 한자').
  (10) 쓰지 않는 SpecialtyPage·SpecialtyBlocks 의 '작명 모델 8종 중 선택' 문구와 '작명 모델' 라디오를 지움(엔진이 하지 않는 선택). 실행당 평균 격자 17.60 → 17.51·현실
  21.80 → 21.68·키워드 40종 10.83 → 11.34. POST /recommendations 162요청 1위가 부모 후보 43 → 43, /search 54요청 standard 상위 10 변경 0.
  **남은 것**: ① standard 합류 — 웹 /search 는 끈 채, 켤지는 사용자 결정(켜면 위 33%·46% 규모). 직접 API 는 합류한다. ② 키워드 뜻 한자 두 자 카드는 /evaluate 배정과
  다를 수 있다(격자 상위 10 124/130장 — 화면 안내 없음, 뜻으로 고른 글자라 용신으로 바꾸면 설명이 틀어진다). family-meaning 은 배정 글자의 훈을 그대로 인용해 약한 훈이 설명에
  나올 수 있다(연 → 然 '그럴 연', 남아 요청의 '미' → 微 '작을 미'). ③ 낱말 이름 표 40개는 출력 덤프를 손으로 고른 것(하루·누리·아름·하늘·사랑처럼 이름으로 흔한 순우리말
  낱말은 두지 않음) — 새 낱말 이름은 덤프로 다시 볼 것. ④ 부모 성 글자가 짝 글자로 우연히 들어가는 경우(0.7%)는 막지 않았다. ⑤ 0개 — 1차 기록의 '뜻 한자가 없는 키워드
  (봄·꽃)'은 틀렸다: 꽃(榮·花·英)·꿈(夢)·봄(春)은 뜻 한자가 있었고, 0개는 반대 성별 제외(榮·花 Female 이라 남아 풀에서 빠짐)와 짝 실명 부족(夢 → 주몽·지몽이 남자 이름이라
  제갈 여아 0, 春 → 춘X 실명 적음, 제갈 아이는 '갈'로 시작하는 이름을 못 씀)에서 나왔다(위 2차 (2)로 0). 남은 0개는 한글 없는 키워드 + 제갈·선우(폼이 막는 입력)와 성씨만 준
  API 입력(성씨 뜻을 못 찾는 성이 97개 — 483실행 중 0개 271, 옛 211, 늘어난 60은 동음 훈을 막은 몫: 마 斗詞·빈 手·민 '근심할'·두 '막을' …). ⑥ 예비 ④·⑤의 반대 성별 이름은
  '· 주로 남자 이름' 안내와 함께 5개를 채울 만큼만 낸다(김 철 + 딸 → 부용 다음 철민·민철 …). ⑦ 뜻 한자가 없는 키워드(미래·다정·우주·초록·태양)는 키워드 소리 그대로가 첫 카드다.
  훈이 키워드 낱말과 다른 글자(山 '메 산')는 뜻 한자로 잡히지 않아 '산'은 소리 + 짝으로 채운다. ⑧ 뜻 갈래 표는 키워드 90여 종·관용구 24개·성씨 대표 한자 표 160여 항목의 매칭을
  덤프해 손으로 고른 것 — 새 키워드·뜻 낱말을 더하면 같은 덤프(probe kwmatch·surn)로 동음 훈을 다시 볼 것(2차의 봄·꽃·꿈·축복·예술: 暖·溫·芽·春 / 英·榮·花 / 夢·希·望·冀 /
  福·祉·祥·祚·禧 / 藝·才·技·術). ⑨ 성 칸 없이 전체 이름을 넣은 엔진 직접 호출은 거르기만 한다 — 생성은 '김민수'를 그대로 이름으로 써 성 글자가 재료가 되고 설명이 성 글자를
  이름 글자로 인용한다(격자 검색 구성 888/3,738장 — "어머니 이름 첫 글자 '이'"). /parent-based 폼 안내와 /search 나누기가 막는 입력이다. ⑩ 어머니 성씨 소리 잇기는 같은
  어머니 성이면 아이 성과 무관하게 같은 짝 목록이다(이 → 혜리·누리·태리·두리 — 격자 상위 10의 791장). 결정: 순서는 그대로 둔다 — 같은 입력에 같은 목록(결정성)이고,
  쓸 수 있는 성 + 이름 소리 기준(NamingPrinciples.EvalSurnameFlow)은 받침 뒤 초성을 거칠게 봐(김 + 두리를 경음화 0.50) 다시 정렬하면 새 어색함이 생긴다.
  회귀 `ParentBasedRealisticInputTests`(아이 성 = 아버지 성·패턴 DB 성·키워드만·본음·/search 꼴·공통 거르기 손 사례·ParentNameSplit 표·standard·TopPick 같음)·
  `ParentBasedVerificationFixTests`(성별·예비 경로·동음 훈·짝 글자·키워드 순서·어미·낯선 글자·메아리 — 기대값은 NameCounts 원자료·손 표·사전 원문으로 따로 셈)·
  `ParentBasedSecondReviewFixTests`(2차 — 성 칸 없는 전체 이름·키워드 5개 이상과 첫 카드·family-meaning 한자 = ScoringService.AssignedHanja·키워드 카드 약자·비실명 반대 성별·
  낱말/'-자' 이름·복성 메아리·유행/두음 순서 — 기대값은 손으로 나눈 부모 이름·평가 경로·데이터 목록·손 표)·
  `ParentBasedNamingEngineTests`·프런트 `tests/parent-naming.test.mjs`(코드 표·keywordHasHangul·familyMeaningRoles)·`tests/name-split.test.mjs`(splitParentName — 남궁민·제갈량·황보라)
- ~~**사주 계산 버그 B1~B5**~~ (2026-11-24 배포 — 설계·검증 기록은 브랜치 `feat/ohaeng-1119` 의 docs/plan-ohaeng-2026-11.md §1 · §17): 시각 없는 입력의 일주가 전날 것(B1), 10/8 무렵~12/31 월지가 늘 酉(B2), 절입일 경계(B3), 같은 간지 기둥의 강약 가중치(B4), 보정한 시각 23시대의 시주 천간(B5).
  영향(수정 전후 서버 대조, 2026-11-19): 시각 없이 넣은 /evaluate 는 종합 점수 36.8%가 바뀜(달력 고른 표본 10,000쌍 — 바뀐 것 평균 ±3.2점 · 최대 11점(이름 200개 격자에서는 13점), 배정 한자 28.1%), 시각을 넣으면 8.9%(거의 10~12월생).
  2000~2024년 모든 날 기준 용신이 바뀌는 출생 입력은 시각 없음 30.0% · 시각 있음 6.6%(B2 4.9% · B4 1.1% · B5 0.2% · 겹침과 B3 0.4%). /search 한자 이름 top10 은 요청의 70~74%에서 달라지고 추천 1위는 55~60%에서 바뀐다(`NamePoolEngine` 이 시각 없이 원국을 구한다).
  /name 정적 데이터는 무영향(`NameSeo_AestheticScores_MatchEngine` 통과 — 재생성 불필요). 블로그 · 캡처에 출생일을 넣은 /evaluate · /search 화면이 있으면 값이 달라진다.
  고친 것(커밋 46a4875 — `SajuCalculationService`·`SolarTermCalculator`·`YongshinCalculationService`·`SajuChart`): 시각이 없으면 진태양시 보정 없이 넣은 날짜로 일주를 세우고 연·월주는 그날 낮 12시(KST) 기준,
  절기는 전년·그 해 12절을 함께 넣어 순간(UTC)으로 비교, 연주는 입춘 순간과 비교(서버 시간대 의존 제거), 강약 가중치는 기둥의 자리로(월지 3·일지 2), 보정한 시각 23시대의 시주 천간은 다음 날 일간 기준
  (야자시 — 일주는 그날 그대로). 시각이 없으면 응답의 `correctionMinutes` 가 0(옛 −32) — /analysis 사주 카드는 '진태양시 보정 0분'으로 보인다. 응답 필드 `correctionApplied`·`termOnBirthDay` 와
  '보정하지 않았어요'·절기 안내 줄은 /ohaeng 과 함께 2026-11-25 배포(/name-analysis 응답에 `correctionApplied`·`termOnBirthDay`·기둥 `branchFiveElement` 가 새로 실린다 — 기존 필드 값은 그대로). 회귀 `Tests/SajuCalculationP0Tests.cs`·`SolarTermCalculatorTests.cs`.
  위 수치는 모두 **달력에서 고르게 뽑은 표본** 값이다(지정 격자 값은 버그별 구분용이라 옮기지 않았다). B4 는 시각 있는 입력의 6.3%가 강약 점수가, 1.1%가 용신이 바뀐다.
  검산: 독립 재구현(고정밀 황경식 — 계산 코드를 보지 않고 작성)과 256,290줄 대조에서 규칙 불일치 0, 한국천문연구원·일본 국립천문대 12절 612건·일진 2,326일 대조.
- **[별도 결정] /search 후보 풀은 출생 시각을 쓰지 않는다**: `NamePoolEngine`(· `RequiredCharEngine` · `TwinNameEngine`)이 `CalculateChart(birthDate)` 를 시각 없이 불러 풀의 '없는 오행 · 2개 이상인 오행'을 정한다.
  그래서 사주 계산 수정의 영향은 **시각을 넣은 요청에도** 미친다 — 시각 있는 요청의 70.0%에서 한자 이름 top10 이 바뀌고(/evaluate 로는 '바뀐 것 없음'인 입력도 65.1%), 사용자에게 '시각을 넣었으면 안 바뀐다'고 말할 수 없다.
  수정 뒤 풀은 '넣은 날짜의 일주', 조화 점수(`HarmonyEngine`)는 '보정한 시각의 일주'를 써서 0시대(서울 시계 00:00~00:32) 출생은 두 원국의 일주가 하루 다르다(수정 전에는 풀이 늘 전날 일주). 풀 엔진에 시각을 넘길지는 따로 정한다.
  (2026-12-11 `RequiredCharEngine` 은 시각을 카드 한자(용신 배정)에만 쓴다 — 풀·이름·순서는 그대로 시각 없이.)
  (2026-12-01 `TwinNameEngine`: 개인화 점수의 부족·과다 오행은 여전히 시각 없는 원국이지만, 배정 한자·테마 확인은 시각 없음 + 그날 하루 모든 시각(15분 간격)의 용신 조합을 모두 본다 —
  요청에 시각이 있든 없든 카드 한자로 참인 테마만 낸다. 2015~2026년 모든 날 분 단위 대조에서 15분 격자 밖 조합 0)
- ~~**옛 엔드포인트의 출생 시각 · 날짜 파싱이 느슨하다**~~ (2026-11-27 해결 — 공용 엄격 파서 `BirthInput`, 형식·범위가 틀리면 400, TwinNameService 의 DateTime.Now 대체값 제거, 위 '서버 묶음 BE-1~6'. 아래는 옛 기록): `TimeSpan.TryParse` 가 '5'를 5일 · '1.02:00'을 1일 2시간 · '-01:00'을 전날 23시로 받아 `CalculateChart` 가 다른 날짜의 원국을 내고, '24:00' · '25:00'은 조용히 버려 시각 없음(보정 없음 · 낮 12시 기준)으로 계산한다
  (`NameAnalysisService` · `RecommendationService` · `SmartRecommendationService` · `TwinNameService` · `RecommendationsController`). /dual-name · /parent-based · /rare-surname 의 `BirthDate` 는 길이 제한 없이 `DateTime.TryParse` 라 '…Z' · '+09:00' 이 붙으면
  서버 지역 시간으로 바뀐 날짜를 쓴다(개발 PC = 한국 시간, 운영 = UTC 에서 날짜가 갈릴 수 있다 — 남아 있는 서버 시간대 의존). 화면(type=date · type=time)에서는 닿지 않고 API 직접 호출이나 손으로 만든 주소에서만 난다.
  고칠 때: 엄격 파서(yyyy-MM-dd InvariantCulture · HH:mm/HH:mm:ss 00:00~23:59)를 공용 헬퍼로 두고 형식이 틀리면 400(옛 엔드포인트의 검증 동작이 바뀐다 — 별도 커밋). 그 헬퍼 파일은 `SajuCalculationP0Tests.P0_B3_NoServerTimeZoneInYearPillar` 의 검사 목록에 넣는다.
- **절기 계산기 정밀도(알려진 한계)**: `SolarTermCalculator` 는 저정밀 황경 식 + 분 버림이라 절입 시각이 참값보다 13분 이르게 ~ 9분 늦게 나온다(1900~2099년 2,400건 — 평균 2분 이름). 그 사이 몇 분에 태어난 시각 있는 입력은 월주(입춘이면 연주도)가 옆 달 것으로 나온다
  (200년 합계 8,955분 = 전체의 0.0085%, 약 11,700건에 1건. 가까운 해에서 큰 것: 2026년 입하 05-05 20:36~20:49 · 청명 04-05 03:28~03:40 · 망종 06-06 00:37~00:48). 시각 없는 입력은 낮 12시 기준이라 절입이 정오에서 몇 분 안인 닷새
  (1918-01-06 · 1988-01-06 · 2020-03-05 · 2080-07-06 · 2086-03-05)의 월주가 발표값 기준과 한 달 다르다. 목록은 `SajuCalculationP0Tests` '알려진 정밀도 한계' 절. 고치려면 ΔT + 고정밀 황경식 또는 절입 시각 표(별도 작업).
- ~~**3음절 큐레이션 로더 첫 로드 경쟁**~~ (2026-11-24 배포, 커밋 d174454): `ThreeSyllableCuratedLoader.LoadEntries` 가 빈 목록을 먼저 공유 필드에 넣고 파일을 읽어, 시작 직후(운영 콜드 스타트 포함) 동시에 온 요청이 빈 큐레이션 목록을 받았다
  (3음절 탭 앞 이름이 형태소 조합으로 바뀜, 전체 `dotnet test` 가 드물게 한 건 실패). `_entries` 를 `volatile` 로 두고 다 읽은 목록만 잠금 안에서 한 번 넣는다(`PhonologyVowelLoader` 와 같은 방식), `ResetCache()` 추가,
  회귀 `ThreeSyllableEngineTests.CuratedLoader_ConcurrentLoadAfterReset_NeverYieldsEmptyList`.
  같은 경쟁이 `EnglishKoreanNameMap`(24스레드 첫 호출에서 1~2개만 110개를 받고 나머지는 0개)과 부모 키워드의 `IdiomKeywordLoader` 에도 있었다 — 2026-12-11 같은 방식(다 읽은 목록만 한 번 넣기)으로 고침,
  회귀 `DualNameEngineTests.EnglishNameMap_ConcurrentLoadAfterReset_NeverYieldsEmptyList`·`IdiomKeywordLoaderRace1211Tests`. 첫 읽기를 잠그지 않는 정적 로더를 새로 만들지 말 것
- **개발 환경 함정**: `nameform.db` 가 없는 새 폴더(새 worktree)에서 처음 띄우면 `CanConnect()` 가 false 라 `EnsureCreated` 를 건너뛰고 `UsageEvents` 만 생긴 뒤, 다음 부팅의 강제 생성 스크립트가
  'UsageEvents already exists'에서 멈춰 `Candidates` · `UserFeedbacks` 가 끝내 안 생긴다 — /smart 응답에서 standard(한자 이름) 탭이 말없이 빠진다. **띄우기 전에 0바이트 `nameform.db` 를 만들어 둘 것**(운영 PostgreSQL 은 무관).

### 프론트엔드
- **2026-11-27 프런트 수정에서 남긴 것**: ① 글꼴 preload — 모든 쪽이 2.0MB Pretendard Variable 전체를 preload 한다(캐시 없는 홈 첫 방문의 40%). preload 를 끄면 첫 화면이
  대체 글꼴로 먼저 보여 사용자 결정 대기(근본은 dynamic-subset·KS X 1001 서브셋 자체 호스팅). ② 애드센스 CSP 는 손으로 적은 허용 목록에 위반 보고가 없다 — 재검토(2027-01) 전에
  Report-Only + report-to 로 막히는 호스트를 모은 뒤 보강(지금은 Permissions-Policy 의 폐지된 interest-cohort 만 지웠다). ③ /evaluate 인쇄 머리글·바닥글(브라우저가 찍는 주소)에
  생년월일이 든 주소가 찍힌다 — 2026-12-08 해결(주소는 그대로 두고 인쇄물에서만 뺀다 — 위 '인쇄' 약속의 @page 여백 상자 + `lib/print-url.ts`). ④ '상세 보기'(useCandidateDetail)는 같은 탭 이동이라
  /creative·/required-char·/pure-korean·/three-syllable 에서 뒤로 가면 결과가 사라진다(/search 는 세션 복원이 있다 — 카드마다 상세 보기가 생겨 더 자주 겪는다).
  ⑤ 추천 카드 2위 이하에는 저장 단추가 없다(상세 → /evaluate 에서 저장). ⑥ /favorites 첫 그림(정적 HTML·하이드레이션)이 저장한 것이 있어도 '아직 저장한 이름이 없어요'를 잠깐 보인다.
  ⑦ Hero WebP 는 기본 캐시(max-age=0 — 매번 재검증). ⑧ Render Build Filter(Api/·Application/·Domain/·Infrastructure/·data/·Program.cs·NameForm.csproj·Dockerfile)는 대시보드
  작업이라 남았다 — 그 전까지 push 맨 위 커밋의 [skip render] 가 그 밑 백엔드 커밋까지 가린다(Vercel 쪽은 아래 인프라 항목대로 고침)
  ⚠️ Render 는 맨 위 커밋 메시지 **어디에든**(제목뿐 아니라 본문 설명에도) 그 표시 글자가 있으면 건너뛴다 — 2026-12-01 이름 품질 묶음 push 의 맨 위 문서 커밋 본문에
  '그 표시를 붙이지 않는다'는 설명을 대괄호 글자 그대로 적어 백엔드 45커밋이 배포되지 않았다(Vercel 만 배포). 설명할 때는 대괄호 없이 'skip 표시'라고 쓴다
- **광고 경계 이동의 남은 것 (2026-11-27)**: 광고 ID 를 켠 운영에서는 홈·/guide·/name·/hanja 인덱스 ↔ 다른 화면 이동이 모두 새 문서라 클라이언트 이동보다 느리다(정적 쪽이라
  체감은 작다고 봄 — 재지 않았다). 운영 확인은 배포 뒤(가짜 값으로): 도구 화면 HTML 에 로더 없음, /guide → '이름 평가' 가 새 문서, 응답 헤더 Referrer-Policy strict-origin,
  광고 요청 url·ref 에 쿼리 없음. 광고 화면의 스크립트가 Navigation API(`navigation.entries()`)로 같은 사이트 이전 기록 주소를 읽는 것은 막지 못한다(브라우저 기능 — 애드센스가
  그렇게 한다는 근거는 없다). ~~순우리말 엔진 사전의 genderFit 이 출생 통계와 어긋나는 이름이 있어(이삭 female — /name/이삭 남 823·여 27, 도담·빛가람) 화면 칩에서는 뺐지만
  성별 거르기에는 그대로 쓰인다~~(2026-12-01 이름 품질 묶음에서 해소 — 출생 통계 구간으로 맞추고 실명 2음절 성별 관문을 더함, 빛가람은 출생 통계에 없어 사전 값 그대로. 화면 칩에서 성별을 빼는 것은 그대로). 3글자 큐레이션은 2026-12-01 한자 열이 생겨 한자·혼합 60개 중 54개가 평가 링크에 한자를 싣는다 — 한자 열 없이
  mixed 로 남긴 옛 혼합 6개(별이슬·솔하늘·한이룸·솔이슬·새벽솔·도담해)는 '혼합' 칩이 붙지만 한자 자리·평가 링크 한자가 없다(새 혼합 이름을 쓰거나 순우리말로 옮길 때까지)
- ~~**한자 목록 동점 정렬이 빌드 로캘을 따른다**~~ (2026-11-26 해결 — `lib/hanja-seo.ts` `compareByCoreGradeStrokes` 의 마지막 기준을 `new Intl.Collator("en")` 으로 고정, 운영 출력 무변):
  옛 로캘 없는 `a.localeCompare(b)`(2026-06-13 aa6a183 부터)는 이 PC 의 Node(기본 ko-KR — 한자를 독음 순)와 Vercel(en 순)이 같은 순위 글자를 다르게 놓아, 로컬 빌드와 운영이
  독음 쪽 카드 순서 261/489·ItemList 256(15쪽은 구성까지 — 수 臹/須)·글자 상세 '함께 쓰기 좋은 오행' 대표 글자와 같은 음 상위 12(8,404/9,016쪽)에서 달랐다(3파 운영 검증).
  고친 뒤 이 PC 의 lib 출력 = 운영: 독음 489쪽 전부(카드·ItemList)·상세 1,300쪽 표본(시드 20261126)·독립 재대조 상세 400·독음 60(시드 777, 구획 제목 기준 추출) 불일치 0.
  'en' 을 고른 이유: 지금 운영 순서다. 'und' 는 이 PC 에서 ko-KR 로 풀리고, 코드포인트 비교는 확장 A 자리 때문에 독음 67쪽이 바뀐다.
  ⚠️ 'en' 은 로캘 덧칠만 막는다 — 한자 순서 자체는 ICU 데이터(공식 Node full-icu 의 CLDR 루트, 부수·획 순)가 정한다. ICU 72.1(Windows icu.dll)·78.2(Node 24)는 9,105자 전부 같지만,
  Chromium 계열 데이터(implicithan — 기본 영역 먼저, 예: VS Code Electron 을 node 로)면 ItemList 62쪽이 달라진다. Vercel 빌드의 Node 판은 저장소에 고정돼 있지 않다(engines·.nvmrc 없음 —
  대시보드 설정). 회귀는 `tests/hanja-sort-locale.test.mjs` — 같은 순위 이웃이 'en' 순인지(전 독음), 운영에서 확인한 손 사례(가·수 = 'ko' 와 갈림, 온·은·산·이 = 확장 A 동점 —
  implicithan·코드포인트 비교와 갈림, Electron ICU 로 돌리면 이 테스트가 실패하는 것을 확인), 대표 글자, 로캘 없는 localeCompare 재유입
- **한자 서체 범위**: 사이트 한자 폰트(layout.tsx next/font Noto Serif KR — Google 조각 373개)는 기본 영역 4,620/20,992자·확장 A/B 0자만 담는다
  (2026-10-26 빌드 CSS 실측). /name 조합 글자 798자 중 112자(璱·嗛·黚·馜·唹 등, 897쌍)와 /hanja 확장 영역 글자는 기기 폰트로 그려진다 —
  한 서체로 맞추려면 폰트 교체나 서브셋 자체 호스팅이 필요(폰트 파일 반입·디자인 결정). /name 조합은 확장 영역 쌍을 빈칸 채우기로 쓰지 않는다(HanjaSelector)
- **정의되지 않은 paper 클래스**: `bg-paper-card`·`border-paper-line`·`bg-paper-tint`·`text-paper-line` 은 globals.css 에 토큰이 없다(초기 커밋부터 —
  /hanja·/guide·/name·/creative). 그래서 카드 바탕이 투명(종이 위)이고, /name 점수 카드는 cn(tailwind-merge)이 Card 의 bg-card 를 지워 투명이다.
  토큰을 정의하면 이 화면들 모양이 바뀌니 디자인 결정으로 함께 정할 것(감점 숫자 대비는 종이 기준 6.00:1)
- (2026-11-27) CompanyResult 결 라벨 칩은 배경이 무효 CSS(`${tint}1a` — 변수 문자열 뒤 1a)라 그려지지 않았다 → color-mix 10% 틴트, 글자는 표지색과 나눠
  금 gold-800 7.51·청록 teal-800 5.07·영문 navy-500 8.00:1(흰 카드 위 틴트, `tests/fix1127-company.test.mjs` 가 잰다)
- **대비 미달로 남은 색(팔레트·디자인 결정 필요)**: 2026-10-26 팔레트 #2(위 '컬러 토큰')로 오행 배지·FIVE_EL 칩·부족 오행 칩·/name 상극 칩·gold-600 강조 글자·
  /method '미상' 칩·XCircle·배점 숫자·text-3, 같은 날 보완으로 쌍둥이 'SET COHERENCE' 칩·/hanja 흐린 카드(전체 opacity → 글리프만)·ScoreTile 라벨(high)·
  강점/약점 제목·희귀 성씨 카드 희귀도 별·홈 준비 중 카드·푸터 '준비 중' 배지를 고쳤다. 남은 것:
  ScoreTile mid 라벨(조화·유니크 11px) score-mid-700 종이 위 10% 틴트 4.47:1(흰 위 4.65 — 더 짙은 score-mid 글자 토큰이 필요), teal #2e7d7a/teal-50 4.15:1
  (SmartResultParent 팔레트 칩 등), 입력 화면 오류 상자 #C45A4C/8% 틴트 3.87:1(/analysis·/dual-name·/twin
  — red 색이라 amber-warm-700 규칙 밖), text-3 은 navy-100 4.24·gold-100 4.28:1(지금 그 바탕에 올린 곳 없음 — 쓰게 되면 surface-2 등으로).
  디자인 결정: 오행 글자색이 화면마다 다르다 — /hanja 배지 木 Tailwind teal-700 과 /evaluate 칩 金 teal-800 이 ΔE00 3.9 로 같은 청록(팔레트 #2 전에도 4.4),
  배지 金 은 정의되지 않은 `text-navy-700`(부모 글자색 상속 #14120f)·칩 金 teal-800, 水 배지 #4a6f99·칩 #1E3A5F — 다섯 원소를 한 글자 토큰으로 맞추면 /hanja 배지
  색상이 바뀐다(火·土 만 같은 토큰). FIVE_EL 칩 木·金 ΔE 13.0(원래 13.1 — 벌리려면 金 색상 이동). 갈색 의미 채널이 가깝다 — 土 글자 gold-800 ↔ 경고·'이견 있음'
  amber-warm-700 ΔE 7.6(옛 13.1)·火 amber-warm-600 ↔ 경고 9.4, 디자이너 리터럴 #6F5421(RarityChip 등 13곳) ↔ gold-800 4.7(한 토큰으로 합칠지). Top Pick 머리말의
  gold-800(짙은 올리브 — 옛 밝은 골드 인상과 다름)은 디자인 확인 대상. 수치는 `tests/palette-contrast.test.mjs` 진단 줄
- **반려동물 작명 없음**: 2026-11-03 애드센스 재검토 전 점검에서 홈 Categories 넷째 칸 '반려동물 이름 · Coming · 알림 받기'를
  이름 뜻 사전(/name, 큰 한자 意)으로 바꾸고, 이메일을 받는 척만 하던(저장·발송 없음) ComingSoonModal 을 지웠다. /guide 7장은 반려동물 이름
  요령만 적고 기능 안내('준비 중')는 하지 않는다. '준비 중'·'알림 받기'처럼 없는 기능을 약속하는 화면을 다시 두지 말 것
- **업종 쌍 결과 겹침 최대 71%**: 의미 축 12개로 업종 18개를 표현하면 한 축을 평균 6개
  업종이 공유한다. `food/agri`·`fashion/culture`처럼 인접 업종은 축 재배치만으로 더
  갈라지지 않는다. 근본 해결은 축을 늘리거나 업종별 고유 어휘를 두는 것
- **상호 v1은 외부 조회 없음**: 도메인 가용성·상표 간이 확인(KIPRIS)·상호 등기 중복은 미구현.
  대신 결과 전에도 보이는 정적 확인 안내 + 목록 위 한 줄 요약 + 카드별 키프리스·네이버 새 창 검색 링크(자동 조회 아님, 2026-10-21).
  기능 투자(도메인 RDAP·KIPRIS 조회)는 실사용 월 100회 이상이 확인될 때까지 보류(30일 15회 — 2026-10-21 감사)

### 인프라/운영
- **Vercel ignoreCommand = 마지막 성공 배포부터 (2026-11-27)**: `frontend/vercel.json` 이
  `P=$VERCEL_GIT_PREVIOUS_SHA; [ -n "$P" ] && [ "$P" != "$VERCEL_GIT_COMMIT_SHA" ] && git cat-file -e "$P^{commit}" 2>/dev/null && git diff --quiet "$P" HEAD -- . && exit 0; exit 1`.
  옛 `HEAD^ HEAD`(맨 위 커밋 하나)는 프런트 커밋 위에 docs 커밋을 얹어 push 하면 빌드를 건너뛰었다(9/24 실사고).
  ⚠️ **종료 코드는 0(생략)·1(빌드) 둘뿐이어야 한다** — 첫 꼴(`${PREV:-HEAD^}` 로 바로 git diff)은 앞 배포 SHA 가 Vercel 의 깊이 10 clone 밖이면 128 로 끝났고,
  Vercel 은 그것을 빌드가 아니라 **배포 실패**로 처리했다(2026-11-27 운영 — 30커밋 push 의 배포 dpl_jtmgt621… 가 3초 만에 failure, KB 의 '1 이상이면 빌드'는 틀림).
  지금 꼴은 이전 SHA 가 없거나·같거나(Redeploy)·clone 에 없거나·비교가 실패하면 모두 1(빌드), frontend 변경이 없을 때만 0. 회귀 `tests/fix1127-infra.test.mjs`.
  첫 성공 배포가 확인되면 SESSION_HANDOFF 의 'push 직전 HEAD 가 frontend 를 건드려야' 순서 제약을 걷는다
- **Render Free cold start**: 15분 idle 후 첫 요청 30초+ — `.github/workflows/keepalive.yml`이 10분 간격 ping으로 회피 (실측: GitHub cron 스로틀링으로 약 1시간 간격까지 밀림 — cold start 완전 회피는 못 함). 같은 워크플로가 프론트(namingkyeol.com)도 확인해 3회 연속 비200이면 run 실패 → GitHub 실패 알림 메일이 다운 감지 채널 (2026-07-30 Vercel 정지 402 사후 대책). 저장소 60일 무커밋 시 GitHub이 스케줄 자동 비활성화하므로 알림 메일 주의
- **api.namingkyeol.com 커스텀 도메인**: Render 검증 미완 — 완료 시 Vercel `NEXT_PUBLIC_API_URL` 교체 필요
- **리미터 버킷의 IP = 방문자 주소 (2026-11-19)**: 운영 경로는 방문자 → Cloudflare → Render 프록시 → Kestrel 이라 `RemoteIpAddress` 를 그대로 쓰면
  프록시 주소 하나(전 방문자 공용 버킷)다. `app.UseClientIpForwarding()`(`Api/Middleware/ClientIpForwarding.cs` — 파이프라인 맨 앞, `UseRateLimiter` 보다 먼저)가
  직전 홉이 사설망·루프백일 때만 `CF-Connecting-IP` 값 하나를 읽어 되찾는다. `X-Forwarded-For` 는 읽지 않는다(Cloudflare·Render 가 덧붙이기만 해 왼쪽 값은
  방문자가 지어낼 수 있고 오른쪽 끝은 Cloudflare 엣지 주소). 헤더가 없거나 직전 홉이 신뢰 대역 밖이면 예전처럼 직전 홉 주소로 집계. 버킷 키는
  `RateLimitPartitionKey`(IPv6 는 /64). 환경변수로 덮을 수 있다 — `ForwardedHeaders__ClientIpHeader`, `ForwardedHeaders__TrustedNetworks__0..N`(CIDR, 주면 기본 목록 대체).
  Render 에 `ASPNETCORE_FORWARDEDHEADERS_ENABLED` 는 넣을 필요 없다(프레임워크가 같은 미들웨어를 하나 더 거는 스위치 — 임시 시험에서는 넣어도 버킷 규칙이 같았다).
  배포 뒤 확인: 로그의 '클라이언트 IP 전달 확인' 줄(경우마다 한 번 — 방문자 IP 는 적지 않는다)에 '방문자별 버킷'이 보이면 정상, '신뢰 대역 밖' 경고면 대역 설정을 볼 것.
  회귀 `RateLimitClientIpIntegrationTests`(Program.cs 를 그대로 띄움 — 미들웨어 순서 포함)·`ClientIpForwardingTests`
- **2파 배포 (2026-11-25 — /saju/elements·/ohaeng·순우리말 리포트)**: 1파(11/23)의 방문자별 버킷은 11/25 Render Logs 로 확인(11/24~25 줄 모두
  '직전 홉 ::1 신뢰, CF-Connecting-IP 헤더 있음 → 리미터가 방문자별 버킷으로 동작' — Render 는 루프백 ::1 로 넘겨준다, 경고 없음). 배포 순서: 백엔드 커밋만 먼저 push
  (Vercel 은 프런트 무변경이라 건너뜀) → Render Live·운영 curl 200 확인 → 나머지 push(맨 위 커밋이 frontend 를 바꾸고 [skip render] 없음). 로컬 확인: dotnet test 2,705 · npm test 289 ·
  next build --webpack 21,136쪽(/ohaeng ○) · 리포트 표 재계산 대조·audit_insights_tables 불일치 0 · 로컬 /ohaeng 2000-01-01 00:20 부산 = 己卯 丙子 丁巳 壬子(−24분)·1985-06-05 일주 乙亥.
  배포 전 4관점 검토(백엔드·프런트·리포트·운영 + 반박 검증) 반영: 리포트에 사랑·하나·하루(사전 밖이라 세지 않음) 한 문장, sitemap /pure-korean lastmod.
  남은 것: 백엔드 테스트가 /saju/elements 의 HTTP 계약(라우트·camelCase 키·리미터 속성)을 통합 테스트로 보지 않는다(컨트롤러 직접 호출만 — `RateLimitAppFactory` 로 하나 더할 것),
  레거시 POST /api/v1/recommendations 로그 템플릿에서 생년월일을 뺐다(설계 D4 — 처리방침과 맞춤, 프런트 ohaeng-privacy 테스트가 모든 컨트롤러 템플릿을 본다)
- **3파 배포 (2026-11-26 — /evaluate 한자 입력·불용 12차·성씨 맺음)**: 2파 다음 날로 당겨 배포(사용자 — 11-25 준비, push 는 11-26 0시 넘어). 처리방침 시행일·sitemap evaluate·ohaeng·privacy·hanja lastmod = 2026-11-26. feat/ohaeng-1119 의 한자 입력 커밋을 main 위로 cherry-pick(문서 커밋 0ff2744 는 빼고 이 문서에 새로 적음,
  처리방침 주석 충돌은 두 주석을 합침) + 불용 12차 + 성씨 맺음 + 프런트 테스트 기준. 확인: dotnet test 2,925 · npm test 490 · tsc · lint · 재생성 두 번째 덤프 바뀜 0 · 감사 5종 통과.
  배포 순서: 성씨 맺음 커밋(백엔드만 — Vercel 건너뜀)까지 먼저 push → Render Live·`/hanja/resolve` 200·한자를 실은 평가의 `hanjaSummary.userHanja` 확인 → 나머지 push(먼저 프런트가 뜨면 고른 한자가
  옛 백엔드에서 조용히 무시되고 판정 API 가 404 — 배포 전 검토 INT-1). 배포 뒤 확인: /evaluate 정적 HTML 의 설명 글 숫자(1,188·9,105·489), /hanja/원 피하는 글자 4자, `/hanja/resolve` NFKC(U+2FA6·U+F9E1·U+FA6E), robots `/data/`.
  **진입 링크를 빼고 내보내려면**(검색 유입이 가장 많은 /name·/hanja 템플릿 — 설계서 §26·§27-4, main 의 SHA): ②/name 링크만 빼기 = `git revert d271f57`, ③/hanja 링크만 빼기 = `60dc577` → `8a1b5f9` 차례로 revert,
  모두 빼기 = `60dc577` → `8a1b5f9` → `d271f57` → `bfde5d8`(①칩 — ②를 두고 혼자 되돌릴 수 없다) 차례로. 그 뒤 검증 지적 반영 커밋(65fa479)이 같은 파일을 만지니 충돌은 손으로
- **dev 환경 확인**: `Properties/launchSettings.json`으로 `dotnet run`만 쳐도 Development 모드 자동 적용됨
