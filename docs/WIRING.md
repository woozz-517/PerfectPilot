# 배선

코드에서는 BCM 번호를 사용합니다. 모든 부품은 3.3V와 공통 GND를 사용하며 5V는 쓰지 않습니다.

![조종기](images/controller.jpg)

## Raspberry Pi 4

| 기능 | BCM | 물리 핀 | 연결 |
| --- | ---: | ---: | --- |
| 3.3V | - | 1 | MCP3008 VDD/VREF, 조이스틱 VCC, 부저 모듈 + |
| GND | - | 6 | 모든 부품 공통 GND |
| 미사일 버튼 | 17 | 11 | 버튼 ↔ GND (내부 풀업) |
| 카메라 버튼 | 27 | 13 | 버튼 ↔ GND (내부 풀업) |
| 조이스틱 SW (랜딩기어) | 24 | 18 | SW ↔ GND (내부 풀업) |
| 빨간 LED | 22 | 15 | 220~330Ω 저항 → LED 애노드, 캐소드 → GND |
| 초록 LED | 23 | 16 | 220~330Ω 저항 → LED 애노드, 캐소드 → GND |
| 부저 신호 | 18 | 12 | 3핀 부저 모듈의 S |
| SPI CLK | 11 | 23 | MCP3008 13번 핀 |
| SPI MOSI | 10 | 19 | MCP3008 11번 핀 (DIN) |
| SPI MISO | 9 | 21 | MCP3008 12번 핀 (DOUT) |
| SPI CE0 | 8 | 24 | MCP3008 10번 핀 (CS/SHDN) |

## MCP3008 (10bit SPI ADC)

| 핀 | 기능 | 연결 |
| ---: | --- | --- |
| 1 | CH0 | 조이스틱 VRx |
| 2 | CH1 | 조이스틱 VRy |
| 3 | CH2 | B10K 가변저항 가운데 단자(와이퍼) |
| 9 | DGND | GND |
| 10 | CS/SHDN | BCM8 |
| 11 | DIN | BCM10 |
| 12 | DOUT | BCM9 |
| 13 | CLK | BCM11 |
| 14 | AGND | GND |
| 15 | VREF | 3.3V |
| 16 | VDD | 3.3V |

- 조이스틱(HW-504)의 아날로그 출력은 Raspberry Pi에 ADC가 없어서 MCP3008을 거쳐 읽습니다. 프로그램 설정은 X = CH1, Y = CH0입니다.
- 스로틀은 B10K 가변저항의 양 끝 단자를 3.3V와 GND에, 가운데 단자를 CH2에 연결합니다. 회전 방향이 반대여도 보정으로 맞춥니다.
- 버튼은 내부 풀업으로 읽으므로, GPIO가 버튼을 통해 GND에 연결되면 눌린 상태입니다.

## 조립 후 확인 순서

1. `python3 main.py --diagnose`: X/Y, 스로틀 0~100%, 버튼 2개와 SW 값 확인
2. `python3 main.py --calibrate`: 조이스틱 중앙과 끝점 보정
3. `python3 main.py --calibrate-throttle`: 스로틀 최소·최대 위치 보정
4. `python3 main.py --output-test`: 빨간 LED → 초록 LED → 부저 → OFF 순서 확인
5. PC 게임과 연결한 뒤 비행, 카메라 전환, 락온·미사일, 경고 출력 확인
