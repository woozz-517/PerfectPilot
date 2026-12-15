# PERFECT PILOT

[프로젝트 목록](https://github.com/woozz-517)

**Raspberry Pi 조종기 연동 3D 비행 게임**

라즈베리파이로 만든 물리 조종기(조이스틱·가변저항 스로틀·버튼)와 C#·Godot .NET으로 구현한 Windows 3D 비행 게임을 TCP로 연결했습니다. 게임 상태에 따라 조종기의 LED와 부저가 경고·락온·피격을 알려 줍니다.

| 항목 | 내용 |
| --- | --- |
| 기간 | 2026.10.14 ~ 2026.10.15 |
| 인원 | 개인 프로젝트 |
| 언어 | Python (Raspberry Pi), C# (Godot .NET) |
| 하드웨어 | Raspberry Pi 4, MCP3008(SPI ADC), HW-504 조이스틱, B10K 가변저항, 택트 스위치, LED, 부저 |
| 통신 | TCP 소켓, JSON Lines |

![시연](docs/images/demo.gif)

| 조종기 | 브레드보드 배선 |
| --- | --- |
| ![조종기](docs/images/controller.jpg) | ![브레드보드](docs/images/breadboard.jpg) |

## 시스템 구성

```text
조이스틱·스로틀·버튼
    │ SPI (MCP3008) / GPIO
    ▼
controller/  Raspberry Pi · Python TCP 서버 ──── input JSON (30Hz) ───▶  game/  PC · Godot .NET (C#)
             LED·부저 출력             ◀─── state JSON (10Hz) ────  비행·전투·HUD
```

## 주요 기능

### 가변저항 스로틀 보정
- B10K 가변저항의 전압을 MCP3008로 0~1023 값으로 읽어 스로틀 입력으로 사용합니다.
- 레버를 최소·최대 위치에 두고 각각 60회 측정한 중앙값을 기준점으로 저장합니다. 현재 값은 두 기준점 사이의 비율(0~100%)로 바꿉니다. 레버가 저항의 일부 구간만 움직여도 출력은 0~100% 전 구간을 씁니다.
- 측정값이 흔들리거나(편차 25 초과) 레버 이동 폭이 작으면(80 미만) 보정을 거부하고 이전 설정을 유지합니다.

### 조종기 입력·출력
- 조이스틱 X/Y축 아날로그 입력, 버튼 디바운스(20ms), 랜딩기어 스위치 토글
- 게임 상태에 따른 LED·부저 출력: 비상 경고, 락온 진행·완료, 피격, 명중을 서로 다른 점멸·음으로 구분

### TCP 양방향 통신
- 줄바꿈으로 구분한 JSON 메시지로 조종 입력과 게임 상태를 주고받습니다. 패킷이 나뉘거나 합쳐져 도착해도 줄 단위로 복원합니다.
- 버튼은 누를 때마다 증가하는 카운터로 보내서 클릭이 중복되거나 빠지지 않게 했습니다.
- 입력이 0.5초 이상 끊기면 게임은 비행을 멈추고(`WAITING`), Pi는 LED·부저를 끕니다. 양쪽 모두 타임아웃을 둡니다.
- 자세한 규격: [docs/PROTOCOL.md](docs/PROTOCOL.md)

### 비행 게임
- 훈련 10단계(이착륙, 링 통과, 슬라럼 등)와 전투 10단계(미사일 회피, 기지 방어, 호위, 지상 목표 공격 등)
- 계기판 HUD, 레이더 2종, 미사일 락온, 피격 화면 흔들림

| 훈련 (조종석 시점) | 전투 |
| --- | --- |
| ![조종석](docs/images/cockpit.jpg) | ![전투](docs/images/combat.jpg) |

## 검증

- .NET 빌드 경고 0, 오류 0
- 게임 자동 검사 141개 항목 통과 (`--self-test`). 통신·키보드 입력은 `--network-test`, `--keyboard-test`로 따로 검사합니다.
- Python 테스트 46개 통과 (`controller/tests`)
- 실제 Raspberry Pi와 TCP 연동 확인

## 폴더 구조

```text
PerfectPilot/
├── controller/          # Raspberry Pi Python 서버 (입력 읽기, 보정, LED·부저, TCP)
│   └── tests/
├── game/                # Godot .NET 프로젝트
│   ├── project.godot
│   ├── scenes/MainCSharp.tscn
│   └── CSharp/
│       ├── Core/        # 게임 상태 전이, 미션 수명주기
│       ├── Networking/  # TCP 클라이언트, 패킷 검증·복원
│       ├── Flight/      # 기체 조종, 스로틀, 카메라
│       ├── Combat/      # 적기, 미사일, 락온
│       ├── Missions/    # 훈련·전투 단계, 기록
│       ├── UI/          # 메뉴, HUD, 레이더, 경고
│       ├── Visuals/ World/
│       └── Tests/       # 자동 검사
└── docs/                # 통신 규격, 배선, 이미지
```

## 실행 방법

### 1. Raspberry Pi
배선은 [docs/WIRING.md](docs/WIRING.md), 설치와 보정은 [controller/README.md](controller/README.md)를 참고합니다.

```bash
cd controller
python3 main.py
```

### 2. PC 게임
- Godot 4.7 .NET 버전과 .NET 10 SDK가 필요합니다.
- Godot에서 `game/project.godot`를 열고 빌드한 뒤 실행합니다.
- 조종기에 연결하려면 실행 인자로 Pi 주소를 넘깁니다. 에디터에서는 Project Settings → Editor → Run → Main Run Args에 `--pi-host <Pi IP>`를 넣습니다. 명령줄에서는 다음과 같이 실행합니다.

```bash
godot --path game -- --pi-host 192.0.2.10
```

Pi 없이 키보드로도 플레이할 수 있습니다. `F2`로 입력 방식을 바꿉니다.

| 키 | 동작 |
| --- | --- |
| `E` / `Q` | 스로틀 증가 / 감소 |
| `W` `S` `A` `D` 또는 방향키 | 피치·롤 |
| `G` | 랜딩기어 |
| `C` | 시점 전환 |
| `Space` | 미사일 |
| `Esc` / `R` | 일시정지 / 재시작 |

## 사용 기술 메모

- Godot 엔진은 MIT 라이선스입니다. 기체·활주로·지형·HUD·폭발 효과는 모두 코드로 생성했고 외부 모델·이미지·음원을 쓰지 않았습니다.
- 한글 표시는 PC에 설치된 시스템 글꼴을 사용합니다.
