# 무기 상자 소환 이미지 에셋 계획

HTML 시안의 화면 배치와 `SUMMON_EFFECT_SPEC.md`의 타임라인을 기준으로 한다. 저장 위치는 기존 `Assets/05. Image/Summon`이다.

| 파일 | 규격 | 용도 |
| --- | --- | --- |
| T_Summon_StoneFloor.png | 1024×512, sRGB, Clamp | 하단 지면. 상단의 어두운 부분을 배경에 이어 붙이고 결과 화면에서도 딤 처리해 사용 |
| T_Summon_CircleOuterRunes.png | 1024×1024, 선형 흰색 알파, Clamp | 바깥 룬 띠와 방향 표식. 지면 평면 위에서 회전 |
| T_Summon_CircleInnerGeometry.png | 1024×1024, 선형 흰색 알파, Clamp | 안쪽 기하학 문양. 바깥 룬과 독립적으로 회전 및 점등 |
| T_Summon_CircleSwordSeal.png | 512×512, 선형 흰색 알파, Clamp | 중심 검 인장. 빛기둥과 타격 섬광의 위치 기준 |
| T_Summon_EnergyStreak.png | 128×256, 흰색 알파, Clamp | 0.25~0.80초에 마법진 중심으로 모이는 광선. 길이와 회전은 연출에서 조절 |
| T_Summon_Spark.png | 128×128, 흰색 알파, Clamp | 응축과 타격에 공용으로 쓰는 스파크. 타격 후 잔류 파티클에도 사용 |
| T_SummonBeam_CoreMask.png · T_SummonBeam_OuterMask.png | 각 512×1024, 선형 알파, Clamp | 제공된 빛기둥 마스크 원본 |
| T_SummonBeam_SoftCoreMask.png · T_SummonBeam_SoftOuterMask.png | 각 512×1024, 선형 알파, Clamp | 지면 접점에서 밝기와 폭이 부드럽게 감쇠하는 빔 코어와 외곽광 |
| T_SummonBeam_GroundGlow.png | 512×512, 선형 알파, Clamp | 지면 평면에 눕혀 접점을 중심으로 퍼지는 가산 발광. 지면 위와 마법진 아래에 배치 |
| T_Summon_Lightning.png | 256×512, 흰색 알파, Clamp | 1.20~1.35초의 수직 낙하를 강조하는 가지 번개. 실제 무기 스프라이트 윤곽 위에 합성 |
| T_Summon_ImpactFlash.png | 256×256, 흰색 알파, Clamp | 1.35초 타격 지점에서 짧게 번지는 중심 섬광 |
| T_Summon_Shockwave.png | 256×256, 흰색 알파, Clamp | 지면에 배치하는 팽창 링. 일반·특별 각각 1회 사용 |
| T_Summon_CardGlowNoise.png | 256×256, 선형 회색조, Repeat | 크로니클 이상 카드의 SDF 발광에 보조 샘플로 사용. R 채널 기준 |

## 재사용과 배치

- 0.00~0.25초에 지면과 새 마법진 3개 레이어가 나타난다. 세 텍스처는 중심 UV (0.5, 0.5)와 같은 정사각형 배치 영역을 공유한다. 레이어를 겹친 뒤 지면 원근을 한 번 적용하고 중심 인장은 고정한다. 마법진은 전 등급이 공용으로 사용한다. 광선, 스파크, 번개, 섬광, 링은 흰색이므로 머티리얼이나 파티클에서 틴트를 적용한다.
- 빛기둥은 0.80초부터 백색으로 발광하고 1.20초에 등급 색으로 전환한다. 새 코어와 외곽 마스크의 접점은 이미지 위에서 87.5% 지점(Unity UV y = 0.125)이다. 지면광 중심과 접점을 맞추고, 마스크 하단의 감쇠 여백을 잘라내지 않는다.
- 대표 무기 실루엣은 기존 무기 스프라이트의 알파를 사용한다. 결과 화면은 같은 지면과 마법진을 딤 처리하고 기존 무기 이미지, 등급 외곽선, UI 텍스트와 상세정보를 사용한다.
- 카드의 둥근 사각형 외곽선은 SDF에서 계산한다. 딤 배경, 카드 배지, 버튼 표면은 Unity UI 색과 형태를 활용한다.
- 텍스처 필터는 Bilinear를 사용한다. 화면 UI와 작은 VFX는 mipmap을 끄고, 부드러운 투명 에셋과 노이즈는 원본 형식을 유지한다. 지면에는 Unity 기본 압축을 사용한다.
- `Assets/06. Prefab/Weapon Box Summon Stage.prefab`에서 소환 텍스처를 참조한다. 빔은 `WeaponSummonBeam.shader`, 결과 카드 외곽선은 `WeaponBoxCardGlow.shader`를 사용한다.
- 박스 아이콘은 정의의 최대 획득 등급으로 선택한다. `Boxes`에 등록된 Addressable 주소는 `CommonBox`, `UncommonBox`, `RareBox`, `UniqueBox`, `ChronicleBox`, `MythBox`다. 마스터용 `MasterBox`는 등록할 원본이 남아 있다. 소환음은 `SoundLibrary`의 `WeaponSummon` 큐를 사용한다.

## 석재 지면 생성 프롬프트

내장 ImageGen에 아래 프롬프트를 사용하고 모바일 텍스처 크기로 축소한다.

> Create a 2:1 landscape game environment texture plate, close shallow perspective view of a dark ancient slate flagstone floor for a mobile fantasy sword summoning scene. The camera looks slightly downward across the floor, calm centered symmetrical framing, ground runs across the bottom full width and naturally fades into near black (#070b12) above the upper edge. Slate floor is made from large worn hand-cut rectangular stone slabs, shallow thin seams recede naturally into perspective, subtly chipped edges, small scale restrained slate texture, cool desaturated blue-charcoal gray only, dark and low contrast yet legible, faint broad neutral light in the center to support overlays and dark corners. Keep the center open and flat. High-end dark fantasy painterly realistic environment art, clean material definition, no specular highlights. This asset will carry a separate luminous magic circle and beam, so show only empty dark background and the dim flat stone pavement. No runes, polygons, circles, ornaments, pillars, walls, stairs, props, characters, fog clouds, colored light, particles, text, or interface. Floor should occupy about the lower two thirds and fade gradually at the back into the darkness.
