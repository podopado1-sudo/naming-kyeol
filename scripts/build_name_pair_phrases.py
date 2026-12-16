#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
평가·추천 결과의 '이름 뜻'이 쓰는 조합 뜻 표를 만든다.

입력: frontend/src/data/name-seo.json (names[].combos · comboMeans — /name 페이지가 보여 주는 조합과 그 뜻)
출력: data/name-pair-phrases.json { "서윤": { "瑞潤": "상서롭고 윤택한" } }  (이름 순, 한 줄에 이름 하나)

/name 과 같은 문장을 쓰되, 결과 화면은 뒤에 '이름'을 붙여 읽으므로("… 이름") 다음은 싣지 않는다 — 그 조합은 런타임이
data/hanja-name-phrases.json 의 글자 조각을 이어 쓴다(Application/Engines/Utils/NameMeaningPhrase.cs):
  - '이름'을 꾸미는 꼴이 아닌 문장(강인한 생명력 · 피어난 연꽃처럼 · 큰 그릇의)
  - 앞날을 장담하거나 부풀린 문장(세상을 이끄는 · 영웅의 기상 · 복을 부르는)
  - scripts/name-pair-exclusions.txt 에 적은 조합(전부 읽고 고른 비문·뜻 어긋남·부풀림·어색함)
/name 문장은 여기서 고치지 않는다.

언제 돌리나: /name 데이터를 다시 만든 뒤(build_name_seo_data.py 다음). 안 돌리면 Tests/NameMeaningPhrase1216Tests 가 실패한다.
사용법: python -X utf8 scripts/build_name_pair_phrases.py [--check]
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "frontend", "src", "data", "name-seo.json")
OUT = os.path.join(ROOT, "data", "name-pair-phrases.json")
EXCLUDED = os.path.join(ROOT, "scripts", "name-pair-exclusions.txt")

# 부풀림·장담 — 결과 화면에 올리지 않는 말
EXAGGERATED = re.compile(
    r"세상|다스리|다스린|영웅|(?<!실)천하|만백성|뭇사람|제왕|왕도|왕비|임금|행운|성공|부귀|최고|완벽"
    r"|하늘이 (내|낸|돕)|(복|경사)을?를? ?(부르|불러)|기상|기운|존재|이끄|이끌|인물|호걸|길하|길한|흉")

# '이름'을 바로 꾸미는 끝 낱말 — 끝소리 ㄴ·ㄹ 만으로는 이름씨(동산·햇살·준걸)와 갈리지 않아 끝 글자로 고르고, 겹치는 이름씨는 뺀다
ADNOMINAL_TAIL = "는은닌한운춘된른긴든쁜센큰찬룬랜띤친란힌핀킨"
NOUNS_WITH_THAT_TAIL = {"은", "본은"}


def is_adnominal(text):
    last = text.split()[-1]
    return last[-1] in ADNOMINAL_TAIL and last not in NOUNS_WITH_THAT_TAIL


def excluded():
    with open(EXCLUDED, encoding="utf-8") as f:
        return {tuple(line.split()[:2]) for line in f if line.strip() and not line.startswith("#")}


def build():
    skip = excluded()
    with open(SRC, encoding="utf-8") as f:
        seo = json.load(f)
    means = seo["comboMeans"]
    result, dropped = {}, {"꾸미는 꼴 아님": 0, "부풀림": 0, "읽고 뺌": 0}
    for name in sorted(seo["names"]):
        row = {}
        for combo in seo["names"][name].get("combos") or []:
            pair = "".join(combo)
            text = means.get(pair)
            if not text:
                continue
            if "이름" in text:  # '이름을 떨치는 이름' — 뒤에 붙는 '이름'과 겹친다
                dropped["꾸미는 꼴 아님"] += 1
            elif EXAGGERATED.search(text):
                dropped["부풀림"] += 1
            elif not is_adnominal(text):
                dropped["꾸미는 꼴 아님"] += 1
            elif (name, pair) in skip:
                dropped["읽고 뺌"] += 1
            else:
                row[pair] = text
        if row:
            result[name] = row
    return result, dropped


def render(result):
    lines = [f"{json.dumps(n, ensure_ascii=False)}: {json.dumps(row, ensure_ascii=False)}" for n, row in result.items()]
    return "{\n" + ",\n".join(lines) + "\n}\n"


def main():
    result, dropped = build()
    text = render(result)
    print(f"이름 {len(result)} · 조합 {sum(len(r) for r in result.values())} · 뺀 것 {dropped}")
    if "--check" in sys.argv:
        with open(OUT, encoding="utf-8", newline="") as f:
            same = f.read().replace("\r\n", "\n") == text
        print("같음" if same else "다름 — 다시 만들 것")
        sys.exit(0 if same else 1)
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


if __name__ == "__main__":
    main()
