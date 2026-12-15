# Controller (Raspberry Pi)

MCP3008과 GPIO로 조이스틱·스로틀·버튼을 읽어 PC 게임에 보내고, 게임 상태를 받아 LED·부저를 제어하는 Python 서버입니다.

| 파일 | 역할 |
| --- | --- |
| `main.py` | 실행 시작점. 서버 실행, 보정·진단·출력 시험 모드 |
| `hardware.py` | MCP3008(SPI)·GPIO 읽기, 하드웨어 없이 돌리는 시뮬레이션 입력 |
| `joystick.py` | 조이스틱 보정값 적용, 데드존, 입력 필터 |
| `throttle.py` | 가변저항 스로틀 보정과 0~100% 변환 |
| `buttons.py` | 버튼 디바운스와 누름 횟수 카운터 |
| `gpio_output.py` | 게임 상태에 따른 LED·부저 출력 |
| `tcp_server.py` | TCP 서버, JSON Lines 송수신, 상태 타임아웃 |
| `directions.py` | 조이스틱 축 방향 학습 |
| `config.py`, `config.json` | 핀 번호·채널·주기 설정 |
| `mock_server.py` | 실물 없이 PC 게임을 시험하는 모의 서버 |

## 설치

Raspberry Pi OS, Python 3.10 이상에서 실행합니다.

```bash
sudo apt update
sudo apt install -y python3-gpiozero python3-spidev python3-lgpio
sudo raspi-config   # Interface Options → SPI 활성화 후 재부팅
```

## 실행

```bash
python3 main.py --calibrate            # 조이스틱 중앙·끝점 보정
python3 main.py --calibrate-throttle   # 스로틀 최소·최대 보정
python3 main.py --diagnose             # 입력값 확인
python3 main.py --output-test          # LED·부저 확인
python3 main.py                        # 서버 실행 (TCP 8765)
```

하드웨어 없이 실행하려면 `python3 main.py --simulate --host 127.0.0.1`을 사용합니다. 콘솔에서 `m`(미사일), `c`(카메라), `g`(랜딩기어), `x y`(축 값), `t 0..1`(스로틀), `neutral`, `quit` 명령으로 입력을 흉내 냅니다.

## 주요 설정 (`config.json`)

| 항목 | 값 |
| --- | --- |
| 입력 읽기 / 전송 주기 | 200Hz / 30Hz |
| 버튼 디바운스 | 20ms |
| 상태 타임아웃 | 0.5초 (넘으면 출력 OFF) |
| 조이스틱 채널 | X = CH1, Y = CH0 |
| 스로틀 채널 | CH2 |
| 버튼 / LED / 부저 | BCM17·27 / BCM22·23 / BCM18 |

보정 결과는 `calibration.json`, `throttle_calibration.json`에 저장되며 저장소에는 포함하지 않습니다.

## 테스트

```bash
python3 -m pytest tests
```
