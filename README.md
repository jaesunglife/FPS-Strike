# FPS 스트라이크 (FPS Strike)

해 질 녘 사막의 버려진 정유 기지에서 붉은 전갈단의 공격을 웨이브마다 막아내는 1인칭 3D 슈팅 게임입니다.
이 저장소 **루트가 Unity 6 프로젝트(6000.0.32f1)** 이고, `web/` 폴더에 같은 규칙의 브라우저 시안이 있습니다.
맵, 총, 적, 효과음을 모두 **코드로 만들기** 때문에 외부 에셋을 받을 필요가 없습니다.

## Unity로 열기
1. Unity Hub에서 **Unity 6000.0.32f1** 을 설치합니다. (Windows나 웹으로 내보내려면 모듈에 *Windows Build Support (Mono)*, *WebGL Build Support* 를 함께 고르세요.)
2. Unity Hub → **Add → Add project from disk** → 이 저장소 폴더(최상위)를 고릅니다.
3. 처음 열면 Input System 패키지를 받고, `FPS Strike` 자동 설정이 한 번 실행됩니다.
   - `Assets/FpsStrike/Scenes/FpsStrike.unity` 씬과 기본 재질을 만들고 빌드 목록에 넣습니다.
   - "새 입력 시스템을 켤까요?" 창이 뜨면 **Yes** 를 누르세요(에디터가 다시 시작됩니다). 눌러지지 않아도 키보드와 마우스로는 바로 할 수 있습니다.
4. `FpsStrike` 씬에서 ▶ **플레이** 를 누르면 됩니다. (빈 씬에서 눌러도 게임이 스스로 만들어집니다.)

다시 설정하려면 메뉴 **FPS Strike → 프로젝트 자동 설정** 을 누르세요.

## 빌드
- **FPS Strike → Mac으로 빌드**: `Builds/Mac/FpsStrike.app`
- **FPS Strike → Windows로 빌드**: `Builds/Windows/FpsStrike.exe` (Mono 백엔드)
- **FPS Strike → WebGL로 빌드**: `Builds/WebGL`

## 조작
| 동작 | 키보드 · 마우스 | 게임패드 |
|---|---|---|
| 이동 / 달리기 | WASD 또는 방향키 / Shift | 왼쪽 스틱 / 왼쪽 스틱 누르기 |
| 시점 | 마우스 | 오른쪽 스틱 |
| 사격 / 정조준 | 왼쪽 클릭 / 오른쪽 클릭 | RT / LT |
| 점프 / 앉기 | Space / C (또는 왼쪽 Ctrl) | A / B |
| 재장전 | R | X |
| 무기 교체 | 1 2 3, 마우스 휠, Q | Y |
| 수류탄 | G | RB |
| 일시정지 | Esc 또는 P | Start |

메뉴에서 마우스 감도를 바꿀 수 있고, 최고 점수는 PlayerPrefs `fpsStrikeHi` 에 저장됩니다.

## 게임 내용
- **무기 3종**: K-7 돌격소총(연사), P-9 권총(탄약 무한), M-8 산탄총(9발 산탄). 머리를 맞히면 피해가 커집니다.
- **수류탄**: 튕기며 굴러가다 2초 뒤 폭발. 엄폐물 뒤에는 피해가 가지 않습니다.
- **적 4종 (붉은 전갈단)**: 돌격병(점사), 산탄병(근접 돌진), 저격수(붉은 조준선이 보이면 엄폐!), 중장갑병(체력이 많고 계속 난사).
  적은 시야가 트였을 때만 쏘고, 엄폐물을 돌아 다가오며, 플레이어가 달리거나 앉아 있으면 덜 맞힙니다.
- **웨이브**: 웨이브마다 적 수, 체력, 명중률이 오르고 새로운 적이 나옵니다. 웨이브를 깨면 보너스 점수와 보급품(체력, 탄약, 수류탄)이 떨어집니다.
- **맵 "붉은 정유소"**: 중앙 벙커, 2단 컨테이너, 나무 상자 발판, 모래주머니, 연료 탱크. 상자를 밟고 컨테이너 위로 올라갈 수 있습니다.

## 실제 3D 모델로 바꾸기

총과 적은 코드로 만든 모델이라 실사 사진 수준까지는 어렵습니다. 대신 아래 이름으로 프리팹을 넣으면 코드 모델 대신 그 모델이 쓰입니다. (Mixamo, Asset Store 등에서 받은 모델)

| 경로 | 용도 | 맞춰야 할 것 |
|---|---|---|
| `Assets/Resources/FpsStrike/Models/Rifle.prefab` | 소총 1인칭 모델 | 총구가 +Z, 손잡이가 원점 근처. 총구 위치에 `Muzzle`, 조준점(도트 중앙)에 `Sight` 빈 자식 |
| `.../Pistol.prefab`, `.../Shotgun.prefab` | 권총, 산탄총 | 위와 같음 |
| `.../Enemy.prefab` 또는 `.../Enemy_assault.prefab` (`shotgun`, `sniper`, `heavy`) | 적군 | 발이 원점, 앞이 +Z, 키 약 1.8 m. 헬멧이 날아가게 하려면 `Helmet` 자식 |

적 프리팹에 Animator가 있으면 `Speed`(float), `Crouch`(bool), `Die`(trigger) 파라미터가 있을 때만 값을 넣어 줍니다. 콜라이더는 자동으로 지워지고 판정은 게임 자체 판정을 씁니다.

## 구조
| 파일 | 내용 |
|---|---|
| `Assets/FpsStrike/Scripts/Game.cs` | 상태 흐름(메뉴, 플레이, 일시정지, 게임 오버), 카메라 두 대(월드 + 1인칭 총), 웨이브 |
| `Scripts/GameWorld.cs` | 맵, 하늘·안개·조명, 상자 충돌과 광선 판정 (물리 엔진을 쓰지 않음) |
| `Scripts/GamePlayer.cs` | 이동, 점프, 앉기, 시점, 피격 |
| `Scripts/GameWeapons.cs` | 무기 3종, 1인칭 총 모델, 사격·반동·탄 퍼짐·정조준, 수류탄 |
| `Scripts/GameEnemies.cs` | 적 4종의 모델, 시야, 엄폐물 회피, 사격 |
| `Scripts/GameFx.cs` | 불꽃·먼지 파티클, 총알 궤적, 폭발, 보급품 |
| `Scripts/GameHud.cs` | HUD(체력, 탄약, 레이더, 처치 기록, 피격 방향)와 메뉴 화면 |
| `Scripts/Gfx.cs` | 절차적 텍스처, 재질, 메시 |
| `Scripts/Sound.cs` | 효과음 합성 (WebGL에서도 동작) |
| `Scripts/Controls.cs` | 키보드·마우스, 게임패드 (새 Input System 또는 기존 입력) |
| `Editor/FpsStrikeSetup.cs` | 씬·재질 자동 생성과 빌드 메뉴 |
| `web/index.html` | 같은 규칙의 브라우저 시안 (three.js). 로컬 웹 서버로 열면 바로 플레이 |

## 글꼴과 라이선스
- `Resources/FpsStrike/Fonts/BlackHanSans-Regular.ttf` 는 SIL Open Font License 1.1 글꼴을 게임에 쓰는 글자만 남겨 줄인 것입니다. 전문은 `Assets/FpsStrike/ThirdParty/` 에 있습니다.
- `web/vendor/three.min.js` 는 three.js r128 (MIT, `web/vendor/three.LICENSE.txt`).
