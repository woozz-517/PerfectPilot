from dataclasses import dataclass, asdict
from pathlib import Path
import json
import math


@dataclass
class AxisCalibration:
    minimum: float = 0
    center: float = 511.5
    maximum: float = 1023

    def validate(self):
        if not all(type(value) in (int, float) and math.isfinite(value) for value in (self.minimum, self.center, self.maximum)):
            raise ValueError("Calibration must be finite numbers")
        if not 0 <= self.minimum < self.center < self.maximum <= 1023:
            raise ValueError("Calibration requires 0 <= min < center < max <= 1023")
        if min(self.center - self.minimum, self.maximum - self.center) < 100:
            raise ValueError("Calibration range too small: check wiring and sweep both directions")

    def normalize(self, raw, dead_zone=0.1, inverted=False):
        span = self.maximum - self.center if raw >= self.center else self.center - self.minimum
        value = max(-1.0, min(1.0, (raw - self.center) / span))
        if abs(value) <= dead_zone:
            return 0.0
        value = math.copysign((abs(value) - dead_zone) / (1 - dead_zone), value)
        return -value if inverted else value


def load_calibration(path: Path):
    if not path.exists():
        return AxisCalibration(), AxisCalibration()
    data = json.loads(path.read_text(encoding="utf-8"))
    x, y = AxisCalibration(**data["x"]), AxisCalibration(**data["y"])
    x.validate()
    y.validate()
    return x, y


def save_calibration(path: Path, x: AxisCalibration, y: AxisCalibration):
    x.validate()
    y.validate()
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(".tmp")
    temporary.write_text(json.dumps({"x": asdict(x), "y": asdict(y)}, indent=2) + "\n", encoding="utf-8")
    temporary.replace(path)


class Joystick:
    def __init__(self, config, x_calibration, y_calibration):
        self.config = config
        self.calibration = (x_calibration, y_calibration)
        self.filtered = None

    def sample(self, raw_x, raw_y, delta):
        values = [self.calibration[0].normalize(raw_x, self.config.dead_zone, self.config.invert_x),
                  self.calibration[1].normalize(raw_y, self.config.dead_zone, self.config.invert_y)]
        if self.filtered is None or self.config.smoothing_seconds == 0:
            self.filtered = values
        else:
            alpha = 1 - math.exp(-max(0, delta) / self.config.smoothing_seconds)
            self.filtered = [previous + alpha * (value - previous) for previous, value in zip(self.filtered, values)]
        # Return exact neutral at rest, without a residual smoothing tail.
        self.filtered = [0.0 if value == 0.0 and abs(previous) < 0.02 else previous for value, previous in zip(values, self.filtered)]
        return tuple(round(value, 5) for value in self.filtered)

