<h1 align="center">🕹️ PerfectPilot</h1>

<p align="center"><strong>Raspberry Pi 조종기와 연동하는 3D 비행 게임</strong></p>

<p align="center"><img alt="C#" src="https://img.shields.io/badge/C%23-512BD4?style=flat&amp;logo=dotnet&amp;logoColor=white"> <img alt="Godot .NET" src="https://img.shields.io/badge/Godot%20.NET-385F83?style=flat&amp;logo=godotengine&amp;logoColor=white"> <img alt="Python" src="https://img.shields.io/badge/Python-326C99?style=flat&amp;logo=python&amp;logoColor=white"> <img alt="Raspberry Pi" src="https://img.shields.io/badge/Raspberry%20Pi-A22846?style=flat&amp;logo=raspberrypi&amp;logoColor=white"></p>

<p align="center">2026.10.14 – 10.15 · 개인 프로젝트 · 게임, 조종기 및 통신 구현</p>

<p align="center"><a href="https://github.com/woozz-517">프로젝트 목록</a> · <a href="#demo">시연</a> · <a href="#role">담당 업무</a> · <a href="#design">설계</a> · <a href="#checks">검증</a> · <a href="#run">실행</a></p>

실물 조이스틱과 스로틀로 기체를 조종하고, 게임 속 경고는 조종기의 LED와 부저로 받습니다. PC와 Raspberry Pi가 하나의 TCP 연결에서 입력과 상태를 양방향으로 주고받습니다.

<a name="demo"></a>

## 🎬 시연

![조종기를 움직여 기체를 조작하는 비행 시연](docs/images/demo.gif)

<table>
<tr>
<td width="50%" align="center"><a href="docs/images/controller.jpg"><img src="docs/images/controller.jpg" alt="조이스틱과 스로틀을 연결한 실물 조종기" width="100%"></a></td>
<td width="50%" align="center"><a href="docs/images/cockpit.jpg"><img src="docs/images/cockpit.jpg" alt="조종석 시점의 비행 정보와 HUD" width="100%"></a></td>
</tr>
<tr><td align="center">조이스틱과 스로틀을 연결한 실물 조종기</td><td align="center">조종석 시점의 비행 정보와 HUD</td></tr>
</table>

조종기 없이 실행할 때는 `F2`로 키보드 입력을 선택합니다. [키보드 조작 방법](#run) · [배선 사진](docs/images/breadboard.jpg)

<a name="role"></a>

## 👨‍💻 담당 업무

| 구성 | 구현 내용 | 코드 |
| --- | --- | --- |
| PC 게임 | C#과 Godot .NET으로 비행 조작, 조종석 HUD, 레이더, 훈련 단계 및 키보드 입력 구현 | [비행](game/CSharp/Flight/) · [화면](game/CSharp/UI/) |
| 조종기 | MCP3008로 아날로그 입력을 읽고 버튼 떨림 제거, 스로틀 보정, LED·부저 출력 처리 | [입력 처리](controller/hardware.py) · [보정](controller/throttle.py) |
| 통신 | Python 서버와 C# 클라이언트의 메시지 형식, 입력 순서 및 재접속 처리 구현 | [서버](controller/tcp_server.py) · [클라이언트](game/CSharp/Networking/PiControllerClient.cs) |

<a name="design"></a>

## ⚙️ 설계와 문제 해결

### 입력과 피드백의 흐름

```mermaid
flowchart LR
    A["조이스틱 · 스로틀 · 버튼"] -->|"200 Hz 읽기"| B["Pi · Python"]
    B -->|"입력 30 Hz"| C["PC · Godot .NET"]
    C -->|"게임 상태 10 Hz"| B
    B --> D["LED · 부저"]
```

**레버마다 달라지는 입력 범위**를 맞추기 위해 양 끝에서 각각 60회 측정한 중앙값을 0%와 100%로 사용합니다. 레버를 밀었을 때 센서 값이 작아지는 경우도 두 끝점의 방향에 맞춰 계산합니다. 편차가 크거나 이동 폭이 너무 작으면 기존 보정값을 유지합니다.

### 재접속 직후 이전 버튼 입력이 반복되는 문제

TCP에서는 한 번 읽은 데이터가 메시지 중간에서 끊기거나 여러 메시지를 포함할 수 있습니다. 줄바꿈 단위로 JSON을 복원하고, 버튼을 누른 횟수는 누적 카운터로 전송합니다. 새로 연결되면 첫 카운터를 기준으로 삼아 이전 클릭이 다시 실행되지 않게 했습니다. [메시지 규격](docs/PROTOCOL.md) · [수신 처리](game/CSharp/Networking/ControllerProtocol.cs)

입력이 0.5초 동안 끊기면 게임은 `WAITING` 상태로 전환합니다. Pi도 게임 상태가 제때 도착하지 않으면 LED와 부저를 끕니다.

<a name="checks"></a>

## 🧪 검증과 한계

| 시험 환경 | 확인한 결과 |
| --- | --- |
| [Python 조종기 단위 시험](controller/tests/) | 스로틀 방향 반전, 불안정한 보정값 거부, 모의 GPIO 입출력 등 **46건 통과** |
| [Godot .NET 자동 검사](game/CSharp/Tests/SelfTests.cs) | 메시지 분할·복원, 중복 순번 거부 등 **141개 검증 항목 통과** |
| [C# 클라이언트와 Python 서버 간 TCP 연동](game/CSharp/Tests/NetworkTests.cs) | 한 번의 실행에서 서버가 게임 상태 패킷 **60개**를 수신해 처리. 표적 잠금보다 경고 표시가 우선하고, 재접속 후 미사일 발사 입력이 반복되지 않는 것을 확인 |

Godot 자동 검사와 TCP 연동 결과는 v4.0 검증 기록을 기준으로 정리했습니다. TCP 시험은 같은 PC에서 서버를 중지했다가 다시 시작하는 방식으로 진행했습니다. 조이스틱·버튼 입력과 LED·부저 출력에는 모의 GPIO를 사용했습니다. 입력 30 Hz와 상태 10 Hz는 설정한 전송 주기이며, 실물 조종기의 입력이 화면에 반영되기까지 걸리는 시간은 측정하지 않았습니다.

<a name="run"></a>

## 🚀 실행 방법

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


### 3. 자동 검사

조종기 시험은 [controller](controller/)에서 `python -m unittest discover -s tests`로 실행합니다. GPIO 모의 시험을 포함하려면 `gpiozero`가 필요합니다. 게임 빌드 후에는 저장소 루트에서 아래 명령으로 검사 항목을 나눠 실행합니다.

```bash
godot --path game -- --self-test
godot --path game -- --network-test
godot --path game -- --keyboard-test
```
