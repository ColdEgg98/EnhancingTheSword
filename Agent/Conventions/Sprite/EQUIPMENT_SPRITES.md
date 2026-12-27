# 장비 아이콘 제작 기준

[HTML 갤러리 열기](EQUIPMENT_SPRITES.html) · [스프라이트 제작 지침](SPRITE_CONVENTION.md) · [장비 카탈로그](../../../Assets/Resources/Data/EquipmentCatalog.json)

**A안의 고밀도 클린 픽셀을 기본으로 하고, 상위 등급으로 갈수록 C안의 장식과 빛을 더한다.** 실루엣으로 부위를, 소재와 문양으로 시리즈를, 장식 밀도와 광택으로 등급을 구분한다.

## 원본 참고 이미지

초기 스타일 비교에 직접 사용한 네 자료다. 이미지 이름을 누르면 프로젝트 원본이 열린다.

| 참고 이미지 | 적용 기준 |
|---|---|
| <img src="../../../Assets/05.%20Image/Sword/Wooden%20Sword.png" width="180" alt="목검"> | [목검](../../../Assets/05.%20Image/Sword/Wooden%20Sword.png) · 나뭇결을 따라 명암을 묶고 짙은 선으로 날과 손잡이를 구분한다. |
| <img src="../../../Assets/05.%20Image/UI/Button/Inventory.png" width="180" alt="인벤토리 가방"> | [인벤토리 가방](../../../Assets/05.%20Image/UI/Button/Inventory.png) · 가죽은 넓은 갈색 면으로 잡고 버클과 봉제선에만 밝은 점을 찍는다. |
| <img src="../../../Assets/05.%20Image/UI/Back%20UI/Inventory%20UI.png" width="180" alt="인벤토리 패널"> | [인벤토리 패널](../../../Assets/05.%20Image/UI/Back%20UI/Inventory%20UI.png) · 갈색 가죽 위에서도 윤곽이 보이게 한다. 테두리와 리벳은 UI에 둔다. |
| <img src="../../../Assets/05.%20Image/UI/BackGround/MainSceneBack.png" width="180" alt="메인씬 대장간"> | [메인씬 대장간](../../../Assets/05.%20Image/UI/BackGround/MainSceneBack.png) · 따뜻한 황동과 차가운 수정의 대비를 보석과 마력 표현에 활용한다. |

## 머리 장비 등급 시안

왼쪽부터 면 모자·세계수 투구·에버라이트 크라운. 커먼은 공용이며 유니크부터 시리즈가 구분된다.

![머리 장비 등급 시안](Equipment/Headgear.png)

## 최종 대표작

| 계열 | 예시 | 소재와 문양의 변화 |
|---|---|---|
| 공용 | <img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment110.png" width="110" alt="면 모자"><img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment322.png" width="110" alt="강철 갑옷"> | 면과 천 → 가죽과 경화 가죽 → 철과 강철. 봉제선, 겹판, 반사광으로 재질 차이를 보인다. |
| 용사 | <img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment410.png" width="110" alt="세계수 투구"><img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment710.png" width="110" alt="에버라이트 크라운"> | 세계수의 잎과 녹색 보석 → 홀리 가디언의 푸른 별 → 라이트 브링어의 태양 → 에버라이트의 왕관과 백익. |
| 예술가 | <img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment422.png" width="110" alt="화약 묻은 작업복"><img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment722.png" width="110" alt="종극의 연미복"> | 그을린 황동과 화약병 → 붉은 도화선 → 거장의 시계와 루비 → 종극의 불꽃 보석과 연미복. |
| 검수 | <img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment431.png" width="110" alt="검수의 장갑"><img src="../../../Assets/Resources/Sprite/01.%20Equipment/Equipment731.png" width="110" alt="천뢰수갑"> | 남색 매듭과 파도 → 검성의 백색 비단과 붉은 끈 → 풍뢰의 청록 구름 → 천뢰의 금룡과 보랏빛 번개. |

## 제작 및 검수

- **구도** · 머리 장비와 신발은 왼쪽을 향한 사선, 상의는 정면, 장갑은 손등이 보이고 손끝이 왼쪽 아래를 향하게 그린다. 한 칸에는 장비 한 개만 배치한다.
- **채색** · 왼쪽 위에서 빛이 들어오도록 하고 짙은 외곽선과 계단형 하이라이트를 쓴다. 천은 넓은 명암, 금속은 선명한 반사광으로 구분한다. 빛이 실루엣을 가리지 않게 한다.
- **장갑** · 손가락 네 개와 엄지 한 개를 따로 세어 확인한다. 반장갑의 노출된 손끝과 옆에 달린 술을 구분한다. 네 손가락 또는 여섯 손가락으로 나온 중간 시안은 제외한다.
- **출력** · 한 장비당 256×256 RGBA PNG. 본체의 긴 변은 약 220px로 맞추고 가운데 정렬한다. 배경·슬롯·글자는 제외한다. 끝 장식 잘림과 주변 잔상을 밝고 어두운 바탕에서 확인한다.
- **Unity** · Sprite (2D and UI), Single, Point, Mip Maps 끔, Alpha Is Transparency 켬, Max Size 256, Compression None. 교체 시 기존 파일명과 메타 파일의 GUID를 보존한다.
- **파일명** · `Equipment{ID}.png`를 사용한다. 예를 들어 `Equipment631.png`는 신화 검수 장갑인 풍뢰수갑이다. 원본은 [장비 폴더](../../../Assets/Resources/Sprite/01.%20Equipment/)에서 관리한다.

## 전체 72종

각 이름은 최종 PNG로 연결된다. HTML에는 문서 작성 시점의 이미지를 포함했으므로 장비 교체 시 함께 갱신한다.

| 계열 | 등급 | 머리 | 장갑 | 상의 | 신발 |
|---|---|---|---|---|---|
| 공용 1종 | 커먼 | [110 면 모자](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment110.png) | [111 목장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment111.png) | [112 면 셔츠](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment112.png) | [113 운동화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment113.png) |
| 공용 2종 | 커먼 | [120 천 두건](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment120.png) | [121 천 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment121.png) | [122 누비 조끼](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment122.png) | [123 장화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment123.png) |
| 공용 1종 | 언커먼 | [210 가죽 모자](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment210.png) | [211 가죽 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment211.png) | [212 가죽 갑옷](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment212.png) | [213 가죽 장화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment213.png) |
| 공용 2종 | 언커먼 | [220 경화 가죽 투구](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment220.png) | [221 경화 가죽 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment221.png) | [222 경화 가죽 갑옷](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment222.png) | [223 경화 가죽 장화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment223.png) |
| 공용 1종 | 레어 | [310 철제 투구](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment310.png) | [311 철제 건틀릿](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment311.png) | [312 철제 갑옷](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment312.png) | [313 철제 군화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment313.png) |
| 공용 2종 | 레어 | [320 강철 투구](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment320.png) | [321 강철 건틀릿](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment321.png) | [322 강철 갑옷](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment322.png) | [323 강철 군화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment323.png) |
| 용사 | 유니크 | [410 세계수 투구](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment410.png) | [411 세계수 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment411.png) | [412 세계수 갑옷](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment412.png) | [413 세계수 장화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment413.png) |
| 예술가 | 유니크 | [420 그을린 고글](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment420.png) | [421 화약 묻은 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment421.png) | [422 화약 묻은 작업복](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment422.png) | [423 그을린 장화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment423.png) |
| 검수 | 유니크 | [430 검수의 머리띠](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment430.png) | [431 검수의 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment431.png) | [432 검수의 무복](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment432.png) | [433 검수의 무화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment433.png) |
| 용사 | 크로니클 | [510 홀리 가디언 헬름](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment510.png) | [511 홀리 가디언 건틀릿](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment511.png) | [512 홀리 가디언 아머](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment512.png) | [513 홀리 가디언 부츠](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment513.png) |
| 예술가 | 크로니클 | [520 도화선의 고글](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment520.png) | [521 도화선의 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment521.png) | [522 도화선의 작업복](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment522.png) | [523 도화선의 장화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment523.png) |
| 검수 | 크로니클 | [530 검성의 머리띠](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment530.png) | [531 검성의 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment531.png) | [532 검성의 무복](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment532.png) | [533 검성의 무화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment533.png) |
| 용사 | 신화 | [610 라이트 브링어 헬름](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment610.png) | [611 라이트 브링어 건틀릿](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment611.png) | [612 라이트 브링어 아머](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment612.png) | [613 라이트 브링어 부츠](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment613.png) |
| 예술가 | 신화 | [620 거장의 고글](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment620.png) | [621 거장의 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment621.png) | [622 거장의 외투](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment622.png) | [623 거장의 구두](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment623.png) |
| 검수 | 신화 | [630 풍뢰관](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment630.png) | [631 풍뢰수갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment631.png) | [632 풍뢰신의](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment632.png) | [633 풍뢰비화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment633.png) |
| 용사 | 마스터 | [710 에버라이트 크라운](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment710.png) | [711 에버라이트 건틀릿](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment711.png) | [712 에버라이트 아머](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment712.png) | [713 에버라이트 그리브](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment713.png) |
| 예술가 | 마스터 | [720 종극의 고글](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment720.png) | [721 종극의 장갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment721.png) | [722 종극의 연미복](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment722.png) | [723 종극의 구두](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment723.png) |
| 검수 | 마스터 | [730 천뢰관](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment730.png) | [731 천뢰수갑](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment731.png) | [732 천뢰신의](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment732.png) | [733 천뢰비화](../../../Assets/Resources/Sprite/01.%20Equipment/Equipment733.png) |
