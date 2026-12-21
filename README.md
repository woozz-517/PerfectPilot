<h1 align="center">🕹️ PerfectPilot — Raspberry Pi 조종기와 TCP로 연동하는 3D 비행 게임</h1>

<p align="center"><strong>Raspberry Pi 조종기와 연동하는 3D 비행 게임</strong></p>

<p align="center"><img alt="C#" src="https://img.shields.io/badge/C%23-512BD4?style=flat&amp;logo=dotnet&amp;logoColor=white"> <img alt="Godot .NET" src="https://img.shields.io/badge/Godot%20.NET-385F83?style=flat&amp;logo=godotengine&amp;logoColor=white"> <img alt="Python" src="https://img.shields.io/badge/Python-326C99?style=flat&amp;logo=python&amp;logoColor=white"> <img alt="Raspberry Pi" src="https://img.shields.io/badge/Raspberry%20Pi-A22846?style=flat&amp;logo=raspberrypi&amp;logoColor=white"></p>

<p align="center">2026.10.14 – 10.15 · 개인 프로젝트 · 게임, 조종기 및 통신 구현</p>

<p align="center"><a href="https://github.com/woozz-517">프로젝트 목록</a> · <a href="#demo">시연</a> · <a href="#role">구현 범위</a> · <a href="#design">설계</a> · <a href="#checks">연동 시험</a> · <a href="#run">실행</a></p>

실물 조이스틱과 스로틀로 조종하는 3D 비행 게임입니다. 표적 조준이 끝나갈수록 조종기의 초록 LED가 더 자주 깜빡이고 부저음 간격도 짧아집니다. 위험 경고가 들어오면 빨간 LED가 깜빡이고 부저가 짧게 두 번씩 울립니다.

<a name="demo"></a>

## 🎬 시연

<p align="center">
  <a href="https://www.youtube.com/watch?v=7rziiV-6V5M"><strong>▶ YouTube에서 전체 시연 보기 · 05:36</strong></a>
</p>

![조종기를 움직여 기체를 조작하는 비행 시연](docs/images/demo.gif)

<table>
<tr>
<td width="50%" align="center"><a href="docs/images/controller.jpg"><img src="docs/images/controller.jpg" alt="조이스틱과 스로틀을 연결한 실물 조종기" width="100%"></a></td>
<td width="50%" align="center"><a href="docs/images/cockpit.jpg"><img src="docs/images/cockpit.jpg" alt="조종석 시점의 비행 정보와 HUD" width="100%"></a></td>
</tr>
<tr><td align="center">조이스틱과 스로틀을 연결한 실물 조종기</td><td align="center">조종석 시점의 비행 정보와 HUD</td></tr>
</table>

Pi 주소를 지정하지 않으면 키보드로 바로 플레이할 수 있습니다. [키보드 조작 방법](#run) · [배선 사진](docs/images/breadboard.jpg)

<a name="role"></a>

## 👨‍💻 구현 범위

PC에서는 C#과 Godot .NET으로 [비행 조작](game/CSharp/Flight/)과 [조종석 HUD·레이더](game/CSharp/UI/)를 만들었습니다. Raspberry Pi에서는 MCP3008로 조이스틱과 스로틀 값을 읽고, 버튼을 누르면 미사일 발사·시점 전환·랜딩기어 조작을 게임에 전달하도록 구현했습니다.

Raspberry Pi의 [Python 서버](controller/tcp_server.py)와 PC의 [C# 클라이언트](game/CSharp/Networking/PiControllerClient.cs)는 하나의 TCP 연결로 조종 입력과 게임 상태를 주고받습니다.

![Raspberry Pi와 PC 사이의 조종 입력 및 게임 상태 전송 주기와 연결 중단 후 재접속 순서](docs/images/controller-sequence.png)

<a name="design"></a>

## ⚙️ 설계와 문제 해결

### 스로틀을 밀었는데 출력이 줄어들 때

가변저항의 연결 방향에 따라 레버를 앞으로 밀수록 [센서 값](controller/hardware.py)이 작아지기도 합니다. 그래서 [스로틀을 보정할 때](controller/throttle.py) 레버를 끝까지 당긴 상태에서 읽은 값들의 중앙값을 0%로, 끝까지 민 상태의 중앙값을 100%로 잡았습니다. 센서 값이 작아지는 방향으로 레버를 밀어도 출력은 커집니다.

### 조준과 경고가 동시에 들어올 때

조준이 끝나면 초록 LED가 계속 켜지고 부저가 길게 울립니다. 이때 위험 경고가 들어오면 [출력 제어 코드](controller/gpio_output.py#L87-L113)가 경고를 먼저 처리해 초록 LED를 끄고 빨간 LED와 경고음으로 전환합니다.

### 연결이 끊겼다가 돌아올 때

조종기로 비행하는 동안 정상 입력이 0.5초 넘게 들어오지 않으면 게임은 대기 상태(`WAITING`)로 전환해 비행과 미션 시간을 멈춥니다. Raspberry Pi는 연결이 끊기거나 0.5초 넘게 게임 상태를 받지 못하면 LED와 부저를 끕니다. PC는 연결이 끊기면 2초 후에 재접속을 시도합니다.

미사일 버튼을 누른 직후 연결이 끊기면, 다시 연결됐을 때 같은 입력을 한 번 더 처리할 수 있습니다. 버튼을 누를 때마다 조종기에서 횟수를 늘려 보내고, PC에서는 재접속 후 처음 받은 횟수를 기준으로 삼았습니다. 그 뒤에 값이 증가할 때만 새 입력으로 처리합니다. [메시지 규격](docs/PROTOCOL.md) · [수신 처리](game/CSharp/Networking/ControllerProtocol.cs)

<a name="checks"></a>

## 🧪 연동 시험

- [Python 조종기 시험](controller/tests/test_controller.py)에서는 센서 값이 반대 방향으로 변해도 스로틀을 밀면 출력이 커지는지, 조준과 위험 경고가 겹칠 때 LED와 부저가 경고를 우선하는지 확인했습니다.
- [C# TCP 연동 시험](game/CSharp/Tests/NetworkTests.cs)에서는 게임이 조이스틱·스로틀·버튼 입력을 받는지 확인했습니다. 서버를 재시작한 뒤에는 자동으로 재접속하는지, 이전 미사일 발사 입력이 반복되지 않는지도 확인했습니다.

시연에는 실물 조종기를 사용했습니다. 재접속 시험은 같은 PC에서 Python 서버와 게임을 실행하고 GPIO 입출력을 모의로 처리했습니다.

<a name="run"></a>

## 🚀 실행 방법

### 1. PC에서 키보드로 실행

**실행 환경** · Godot 4.7.2 .NET, .NET 10 SDK

Raspberry Pi 없이 키보드로 바로 플레이할 수 있습니다. Godot .NET 에디터에서 `game/project.godot`을 열고 빌드한 뒤 실행합니다.

명령줄을 사용한다면 저장소 루트에서 다음 두 명령을 실행합니다. `godot`이 PATH에 없으면 Godot .NET 실행 파일 경로를 사용합니다.

```bash
dotnet build game/PerfectPilot.csproj
godot --path game
```

| 키 | 동작 |
| --- | --- |
| `E` / `Q` | 스로틀 증가 / 감소 |
| `W` `S` `A` `D` 또는 방향키 | 피치·롤 |
| `G` | 랜딩기어 |
| `C` | 시점 전환 |
| `Space` | 미사일 |
| `Esc` / `R` | 일시정지 / 재시작 |

### 2. Raspberry Pi 조종기 연결 (선택)

Raspberry Pi에서 [배선](docs/WIRING.md)과 [설치·보정](controller/README.md)을 마친 뒤 저장소 루트에서 조종기 프로그램을 실행합니다.

```bash
cd controller
python3 main.py
```

PC에서 저장소 루트로 이동한 뒤 `192.0.2.10`을 실제 Pi 주소로 바꿔 실행합니다.

```bash
godot --path game -- --pi-host 192.0.2.10
```

에디터에서는 **Project Settings → Editor → Run → Main Run Args**에 `-- --pi-host <Pi IP>`를 입력합니다. 게임 실행 중 `F2`로 키보드와 조종기 입력을 전환할 수 있습니다.

### 3. 자동 검사

[controller](controller/) 폴더에서 `python -m unittest discover -s tests`로 조종기 시험을 실행합니다. GPIO 모의 시험에는 `gpiozero`가 필요합니다. 게임을 빌드한 뒤 저장소 루트에서 [게임 자체 검사](game/CSharp/Tests/SelfTests.cs)와 키보드 입력 시험을 실행할 수 있습니다.

```bash
godot --path game -- --self-test
godot --path game -- --keyboard-test
```

`--network-test`는 시험 도중 조종 입력을 보내고 서버를 재시작하는 별도 테스트 환경이 필요합니다.
