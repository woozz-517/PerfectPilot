"""Hardware defaults transcribed from the user's BCM wiring table."""
from dataclasses import dataclass, fields
from pathlib import Path
import json
import math


@dataclass
class Config:
    host: str = "0.0.0.0"
    port: int = 8765
    sample_hz: int = 200
    send_hz: int = 30
    state_timeout: float = 0.5
    debounce_seconds: float = 0.02
    spi_bus: int = 0
    spi_device: int = 0
    spi_speed_hz: int = 1_000_000
    joystick_x_channel: int = 0
    joystick_y_channel: int = 1
    missile_button_bcm: int = 17
    camera_button_bcm: int = 27
    gear_button_bcm: int = 24
    red_led_bcm: int = 22
    green_led_bcm: int = 23
    buzzer_bcm: int = 18
    buzzer_active_high: bool = True
    buzzer_mode: str = "active"
    buzzer_frequency_hz: int = 2000
    buzzer_volume: float = 0.021
    throttle_enabled: bool = True
    throttle_channel: int = 2
    throttle_calibration_file: str = "throttle_calibration.json"
    invert_x: bool = False
    invert_y: bool = True
    dead_zone: float = 0.10
    smoothing_seconds: float = 0.025
    calibration_file: str = "calibration.json"

    def validate(self):
        if not isinstance(self.host, str) or not self.host:
            raise ValueError("host must be nonempty")
        for key in ["port", "sample_hz", "send_hz", "spi_bus", "spi_device", "spi_speed_hz", "joystick_x_channel", "joystick_y_channel", "buzzer_frequency_hz", "throttle_channel"]:
            if type(getattr(self, key)) is not int:
                raise ValueError(f"{key} must be an integer")
        for key in ["invert_x", "invert_y", "buzzer_active_high", "throttle_enabled"]:
            if type(getattr(self, key)) is not bool:
                raise ValueError(f"{key} must be boolean")
        for key in ["state_timeout", "debounce_seconds", "dead_zone", "smoothing_seconds", "buzzer_volume"]:
            value = getattr(self, key)
            if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value):
                raise ValueError(f"{key} must be finite")
        if not 1 <= self.port <= 65535 or not 60 <= self.sample_hz <= 500 or not 1 <= self.send_hz <= self.sample_hz:
            raise ValueError("Invalid port or polling rates")
        if not 0.1 <= self.state_timeout <= 3 or not 0.005 <= self.debounce_seconds <= 0.1:
            raise ValueError("Invalid timeout/debounce")
        if not 0 <= self.dead_zone < 0.5 or not 0 <= self.smoothing_seconds <= 0.5:
            raise ValueError("Invalid dead zone/smoothing")
        if self.spi_bus != 0 or self.spi_device != 0:
            raise ValueError("The supplied diagram requires SPI0 CE0 (bus 0, device 0)")
        if not 10000 <= self.spi_speed_hz <= 1_350_000:
            raise ValueError("Invalid 3.3V MCP3008 clock")
        if self.joystick_x_channel not in range(8) or self.joystick_y_channel not in range(8) or self.joystick_x_channel == self.joystick_y_channel:
            raise ValueError("ADC channels must be distinct in 0..7")
        if self.throttle_channel not in range(8) or self.throttle_channel in (self.joystick_x_channel, self.joystick_y_channel):
            raise ValueError("Throttle ADC channel must be distinct in 0..7")
        if not isinstance(self.throttle_calibration_file, str) or not self.throttle_calibration_file:
            raise ValueError("throttle_calibration_file must be a path")
        pins = [self.missile_button_bcm, self.camera_button_bcm, self.gear_button_bcm, self.red_led_bcm, self.green_led_bcm, self.buzzer_bcm]
        if any(type(pin) is not int or pin not in range(2, 28) or pin in (8, 9, 10, 11) for pin in pins) or len(set(pins)) != len(pins):
            raise ValueError("GPIO pins must be unique and not overlap SPI0")
        if self.buzzer_mode not in ("active", "passive") or not 100 <= self.buzzer_frequency_hz <= 10000:
            raise ValueError("Invalid buzzer configuration")
        if not 0 <= self.buzzer_volume <= 1:
            raise ValueError("buzzer_volume must be in 0..1")
        if not isinstance(self.calibration_file, str) or not self.calibration_file:
            raise ValueError("calibration_file must be a path")


def load_config(path: Path) -> Config:
    data = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(data, dict) or set(data) - {field.name for field in fields(Config)}:
        raise ValueError("Unknown config keys or invalid JSON object")
    config = Config(**data)
    config.validate()
    return config

