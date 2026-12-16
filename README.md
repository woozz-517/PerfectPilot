# PerfectPilot

**Raspberry Pi 조종기 연동 3D 비행 게임**

개인 프로젝트 · C# Godot .NET, Python, TCP/JSON, SPI·GPIO

[프로젝트 목록](https://github.com/woozz-517) · [내 담당](#내-담당) · [설계와 검증](#설계와-검증)

## 시연

![Raspberry Pi 조종기를 사용한 PerfectPilot 비행 시연](docs/images/demo.gif)

물리 조이스틱과 스로틀 입력으로 비행하고, 게임의 경고 상태는 조종기의 LED와 부저로 전달됩니다.

[조종석 화면](docs/images/cockpit.jpg) · [조종기 사진](docs/images/controller.jpg) · [배선](docs/WIRING.md)

## 내 담당

- **물리 조종기**의 아날로그 입력, 스로틀 보정, 버튼 디바운스와 LED·부저 출력을 구현했습니다. [Python 조종기 코드](controller/)
- **양방향 TCP 통신**에 조종기 입력과 게임 상태 메시지의 규격을 정의했습니다. [메시지 규격](docs/PROTOCOL.md) · [C# 클라이언트](game/CSharp/Networking/PiControllerClient.cs)
- **C#·Godot .NET 게임**에 비행 조작, 조종석 HUD, 훈련 단계, 키보드 입력 모드를 구현했습니다. [비행 코드](game/CSharp/Flight/)

## 설계와 검증

### 조종기 보정과 입력 전달

MCP3008에서 읽은 스로틀 ADC 값은 레버 양 끝에서 각각 60회 측정한 중앙값을 기준으로 0~100%에 대응시킵니다. 측정 편차가 크거나 레버 이동 폭이 작으면 기존 보정값을 유지합니다.

### 메시지 복원과 연결 끊김

조종기는 입력을 30Hz로 보내고, PC는 게임 상태를 10Hz로 전달합니다. TCP에서 나뉘거나 합쳐진 데이터는 줄바꿈으로 구분된 JSON 메시지로 조립합니다. 버튼 이벤트는 증가하는 카운터로 구분합니다. 입력이 0.5초 이상 끊기면 게임은 `WAITING` 상태로 들어가고, Pi에도 피드백 출력을 끄는 타임아웃을 둡니다. [메시지 처리 코드](game/CSharp/Networking/ControllerProtocol.cs)

### 검증

- 게임 자동 검사 141개 항목과 조종기 Python 테스트 46개가 통과했습니다. 게임의 통신과 키보드 입력은 각각 `--network-test`, `--keyboard-test`로 확인할 수 있습니다. [조종기 테스트](controller/tests/)
- 실제 Raspberry Pi와 TCP 연동을 확인했습니다.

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
