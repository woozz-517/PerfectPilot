"""Infer axis mapping from deliberate physical movements, without guessing orientation."""
from dataclasses import asdict
import json
import statistics
import time


def infer_directions(config, center, right, back):
    dx = [right[i] - center[i] for i in range(2)]
    dy = [back[i] - center[i] for i in range(2)]
    x_index = max(range(2), key=lambda i: abs(dx[i]))
    y_index = max(range(2), key=lambda i: abs(dy[i]))
    if x_index == y_index or abs(dx[x_index]) < 150 or abs(dy[y_index]) < 150:
        raise ValueError("Move RIGHT and PULL BACK separately to their full extremes; settings unchanged.")
    if abs(dx[1-x_index]) > abs(dx[x_index]) * 0.6 or abs(dy[1-y_index]) > abs(dy[y_index]) * 0.6:
        raise ValueError("Diagonal movement detected; use only one direction per step; settings unchanged.")
    channels = [config.joystick_x_channel, config.joystick_y_channel]
    config.joystick_x_channel, config.joystick_y_channel = channels[x_index], channels[y_index]
    config.invert_x, config.invert_y = dx[x_index] < 0, dy[y_index] < 0
    config.validate()


def configure(config, hardware, path):
    def capture(prompt):
        input(prompt)
        rows = []
        for _ in range(40):
            rows.append(hardware.read()[:2])
            time.sleep(0.005)
        return [statistics.median(row[i] for row in rows) for i in range(2)]
    center = capture("Release joystick to CENTER, then Enter: ")
    right = capture("Hold joystick fully RIGHT (right bank/turn), then Enter; keep holding: ")
    back = capture("Hold joystick fully BACK toward you (nose UP), then Enter; keep holding: ")
    infer_directions(config, center, right, back)
    backup = path.with_name(path.name + ".before-directions")
    backup.write_bytes(path.read_bytes())
    temporary = path.with_suffix(".tmp")
    temporary.write_text(json.dumps(asdict(config), indent=2) + "\n", encoding="utf-8")
    temporary.replace(path)
    print("Directions saved: RIGHT -> right bank; PULL BACK -> nose UP.")
    print("IMPORTANT: now run --calibrate again, then --diagnose before flight.")
