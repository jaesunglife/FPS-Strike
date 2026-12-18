# Outpost Strike (모바일 1인칭 FPS 프로토타입)

Unity로 만든 Android용 1인칭 FPS 프로토타입입니다. 외부 에셋 없이 C# 스크립트만으로 맵, 캐릭터, 무기, 사운드, UI를 런타임에 생성하므로 프로젝트를 열고 바로 실행할 수 있습니다.

> 오리지널 프로젝트입니다. 특정 상용 게임의 이름, 캐릭터, 맵, 아트를 사용하지 않습니다.

## 요구 사항

- Unity 6 LTS (6000.x) 권장, Unity 2022.3 LTS 이상에서도 동작하도록 작성
- Android 빌드 시: Unity Hub에서 **Android Build Support** 모듈(OpenJDK, SDK & NDK 포함) 설치
- 렌더 파이프라인: Built-in 또는 URP 모두 가능 (기본 프리미티브 머티리얼을 복제해서 사용)
- 입력: **Input Manager (Old)** 또는 **Both** (터치 처리에 기존 Input 클래스를 사용)

## 실행 방법

1. Unity Hub → **Add project from disk** → 이 폴더 선택 → 열기
2. 메뉴 **MobileFPS → Setup Project (Scene + Android Settings)** 실행
   - `Assets/Scenes/Main.unity` 생성 및 Build Settings 등록
   - 가로 화면, IL2CPP, ARM64, 패키지명 `com.jaesung.outpoststrike` 설정
   - Active Input Handling이 New 전용이면 Both로 바꾸고 에디터 재시작 안내
3. Play 버튼으로 에디터에서 테스트 (빈 씬에서도 자동으로 게임이 생성됩니다)

### 에디터 조작 (키보드/마우스)

| 키 | 동작 |
|---|---|
| WASD | 이동 |
| 마우스 (클릭으로 커서 잠금) | 조준 |
| 왼쪽 클릭 / 오른쪽 클릭 | 사격 / 조준경(ADS) 토글 |
| Shift / Space / C | 달리기 / 점프 / 앉기 |
| R / Q 또는 휠 | 재장전 / 무기 교체 |
| Esc | 일시정지 |
| F1 | 터치 UI 미리보기 토글 |

에디터의 **Device Simulator**(Window → General → Device Simulator)를 쓰면 터치 조작도 확인할 수 있습니다.

### 모바일 조작

- 왼쪽 화면: 플로팅 조이스틱 이동 (끝까지 위로 밀면 달리기)
- 오른쪽 화면 드래그: 조준 (FIRE 버튼을 누른 채 드래그해도 조준)
- 버튼: FIRE(좌/우), AIM, RELOAD, JUMP, CROUCH, SWAP, 일시정지(II)
- Android 뒤로 가기 버튼: 일시정지

## Android 빌드

1. File → Build Profiles(또는 Build Settings) → **Android** 선택 → Switch Platform
2. `Main` 씬이 목록에 있는지 확인
3. 기기를 USB 디버깅으로 연결 → **Build And Run**

## 구현된 기능

**1. 플레이어** (`Assets/Scripts/Player`)
- 1인칭 카메라, CharacterController 이동, 가상 조이스틱, 드래그 조준
- 점프, 앉기(천장 체크), 달리기, 낙하 시 리스폰
- 체력, 피격 시 붉은 화면 효과와 피격 방향 표시, 자동 회복, 사망

**2. 무기** (`Assets/Scripts/Combat`)
- 레이캐스트 사격, 탄창/예비 탄약, 재장전(자동 재장전 포함)
- 반동(일부 영구 + 회복), 탄 퍼짐(이동/점프/앉기/연사 반영), 거리별 데미지 감소, 헤드샷 배율
- 조준경(ADS) 확대와 감도 보정, 저격총 스코프 오버레이
- 4종 무기 교체: Carbine(자동소총), Sidearm(권총), Scattergun(산탄총), Marksman(저격총)
- 총구 화염과 조명, 예광탄, 탄흔, 절차적 생성 사운드

**3. 적 AI** (`Assets/Scripts/AI`)
- 런타임 NavMesh 베이크 (AI Navigation 패키지 불필요)
- 탐색 → 발견(시야각, 거리, 가림 체크) → 추적 → 공격, 피격 시 즉시 반응
- 3종: Grunt(측면 이동 점사), Rusher(빠른 근접 돌격), Heavy(고체력 연사)
- 사망 시 쓰러짐, 탄약/메디킷 드롭

**4. 게임 진행** (`Assets/Scripts/Game`)
- 5 웨이브 모드, 웨이브마다 적 수와 체력 증가, 웨이브 클리어 보너스와 탄약 보급
- 점수, 킬 수, 플레이 시간, 최고 점수 저장
- 승리(모든 웨이브 클리어) / 패배(사망)

**5. UI** (`Assets/Scripts/UI`)
- 조준점(탄 퍼짐에 따라 크기 변화, 적 조준 시 빨간색), 히트마커, 킬 피드
- 체력 바, 탄약, 무기 이름, 웨이브 정보, 미니맵(적/아이템 표시)
- 터치 버튼, 메인 메뉴, 일시정지, 설정(감도, 음량, Y축 반전), 결과 화면

## 폴더 구조

```
Assets/
  Editor/MobileFPSSetup.cs      # 메뉴: 씬 생성, Android 설정
  Scripts/
    Core/    GameBootstrap, WorldFactory, NavMeshBaker, Settings, UiLayout
    Level/   LevelBuilder (맵 생성)
    Player/  PlayerController, PlayerHealth, MobileInput
    Combat/  WeaponManager, WeaponData, Health, HitBox, Combat(레이캐스트, 이펙트)
    AI/      EnemyAI
    Game/    GameManager, WaveManager, Pickup
    UI/      HUD, UiDraw
    Audio/   SoundFx
```

## 다음 단계 (출시 준비)

- 프리미티브를 실제 3D 모델, 애니메이션, 텍스처, 사운드로 교체
- IMGUI를 UGUI(Canvas) 또는 UI Toolkit으로 교체해 성능과 디자인 개선
- 재화, 무기 구매/업그레이드, 저장 데이터
- 모바일 최적화(LOD, 오클루전 컬링, 오브젝트 풀링), 광고/인앱결제
