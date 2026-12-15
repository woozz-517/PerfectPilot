"""Two-endpoint calibration works with a lever using only part of a pot's travel."""
from dataclasses import dataclass, asdict
from pathlib import Path
import json
import math
import statistics
import time


@dataclass
class ThrottleCalibration:
    idle: float = 0.0
    full: float = 1023.0

    def validate(self):
        if not all(type(v) in (int, float) and math.isfinite(v) and 0 <= v <= 1023 for v in (self.idle, self.full)):
            raise ValueError("Throttle endpoints must be finite ADC values in 0..1023")
        if abs(self.full - self.idle) < 80:
            raise ValueError("Throttle travel too small; check wiring and lever movement")

    def normalize(self, raw):
        return round(max(0.0, min(1.0, (raw - self.idle) / (self.full - self.idle))), 4)


def load_throttle(path):
    result = ThrottleCalibration(**json.loads(Path(path).read_text(encoding='utf-8'))) if Path(path).exists() else ThrottleCalibration()
    result.validate()
    return result


def calibrate_throttle(hardware, path):
    def capture(prompt):
        input(prompt)
        time.sleep(.3)
        values = []
        for _ in range(60):
            values.append(hardware.read_throttle())
            time.sleep(.005)
        result = statistics.median(values)
        print(f'Endpoint ADC: {result:.1f} (range {min(values):.0f}..{max(values):.0f})')
        if max(values) - min(values) > 25:
            raise ValueError('Unstable throttle endpoint. Hold the lever still and check contacts. Previous calibration kept.')
        return result
    result = ThrottleCalibration(
        capture('Hold lever fully BACK / minimum output, then Enter; keep holding: '),
        capture('Hold lever fully FORWARD / maximum output, then Enter; keep holding: '))
    result.validate()
    path = Path(path)
    temporary = path.with_suffix('.tmp')
    temporary.write_text(json.dumps(asdict(result), indent=2) + '\n', encoding='utf-8')
    temporary.replace(path)
    print(f'Throttle calibration saved: {path}. BACK ADC={result.idle:.1f} -> 0%, FORWARD ADC={result.full:.1f} -> 100%.')
