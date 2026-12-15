#!/usr/bin/env python3
"""Pi physical flight controller. Run --help for setup and diagnostic modes."""
import argparse
from pathlib import Path
import signal
import statistics
import sys
import time

from config import load_config
from hardware import PiHardware, SimulatedHardware
from joystick import AxisCalibration, Joystick, load_calibration, save_calibration
from gpio_output import Outputs
from tcp_server import ControllerServer
from directions import configure as configure_directions
from throttle import load_throttle, calibrate_throttle, ThrottleCalibration


def calibrate(hardware, path):
    input("Release joystick to CENTER, then press Enter: ")
    center_samples = [hardware.read()[:2] for _ in range(100)]
    centers = [statistics.median(row[index] for row in center_samples) for index in (0, 1)]
    input("Press Enter, then sweep BOTH axes to ALL extremes for 8 seconds: ")
    samples = []
    deadline = time.monotonic() + 8
    while time.monotonic() < deadline:
        samples.append(hardware.read()[:2])
        time.sleep(0.005)
    axes = [AxisCalibration(min(row[index] for row in samples), centers[index], max(row[index] for row in samples)) for index in (0, 1)]
    save_calibration(path, *axes)
    print(f"Calibration saved: {path}")
    print("Check --diagnose: right must produce x>0; pull back must produce y>0. Flip invert_x/y if needed.")


def diagnose(config, hardware, calibration, throttle_calibration):
    joystick = Joystick(config, *calibration)
    print(f'Throttle calibration: BACK ADC={throttle_calibration.idle:.1f}, FORWARD ADC={throttle_calibration.full:.1f}. Recalibrate after replacing the potentiometer.')
    print("Raw ADC + normalized axes + buttons. Ctrl+C to stop. Outputs remain OFF.")
    last = time.monotonic()
    while True:
        now = time.monotonic()
        raw_x, raw_y, missile, camera = hardware.read()
        x, y = joystick.sample(raw_x, raw_y, now - last)
        last = now
        raw_throttle = hardware.read_throttle()
        throttle = throttle_calibration.normalize(raw_throttle) if config.throttle_enabled else .5
        endpoints = (throttle_calibration.idle, throttle_calibration.full)
        warning = " [outside learned range: recalibrate throttle]" if config.throttle_enabled and not min(endpoints)-20 <= raw_throttle <= max(endpoints)+20 else ""
        print(f"ADC {raw_x:4.0f}/{raw_y:4.0f}  x={x:+.3f} y={y:+.3f}  THR_ADC={raw_throttle:4.0f} THR={throttle*100:5.1f}% missile={missile} camera={camera} gear={hardware.read_gear()}{warning}", flush=True)
        time.sleep(0.1)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--config", type=Path, default=Path(__file__).with_name("config.json"))
    parser.add_argument("--host", help="Override listen address (default 0.0.0.0)")
    parser.add_argument("--port", type=int)
    parser.add_argument("--simulate", action="store_true", help="Same production loop without GPIO/SPI; stdin commands")
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--calibrate", action="store_true")
    modes.add_argument("--calibrate-throttle", action="store_true", help="Learn lever minimum/maximum output")
    modes.add_argument("--configure-directions", action="store_true", help="Learn physical RIGHT and PULL BACK movements")
    modes.add_argument("--diagnose", action="store_true")
    modes.add_argument("--output-test", action="store_true", help="Red LED, green LED, then brief buzzer pulse")
    args = parser.parse_args()
    # SIGTERM (service stop) receives the same cleanup path as Ctrl+C.
    def stop(_signum, _frame):
        raise KeyboardInterrupt
    signal.signal(signal.SIGTERM, stop)
    hardware = None
    try:
        config = load_config(args.config)
        if args.host is not None:
            config.host = args.host
        if args.port is not None:
            config.port = args.port
        config.validate()
        hardware = SimulatedHardware(config, console=True) if args.simulate else PiHardware(config)
        calibration_path = args.config.resolve().parent / config.calibration_file
        throttle_path = args.config.resolve().parent / config.throttle_calibration_file
        if args.calibrate_throttle:
            calibrate_throttle(hardware, throttle_path)
        elif args.configure_directions:
            configure_directions(config, hardware, args.config.resolve())
        elif args.calibrate:
            calibrate(hardware, calibration_path)
        elif args.output_test:
            for outputs, seconds in [(Outputs(red=True), 1), (Outputs(green=True), 1), (Outputs(buzzer=True), 0.15), (Outputs(), 0.2)]:
                hardware.write(outputs)
                time.sleep(seconds)
            print("Output test finished; all outputs OFF")
        else:
            # Simulation always uses full-range nominal calibration.
            calibration = (AxisCalibration(), AxisCalibration()) if args.simulate else load_calibration(calibration_path)
            throttle_calibration = ThrottleCalibration() if args.simulate else load_throttle(throttle_path)
            if not args.simulate and config.throttle_enabled and not throttle_path.exists():
                print('NOTE: run --calibrate-throttle to match lever travel, or set throttle_enabled=false until connected.', flush=True)
            if not args.simulate and not calibration_path.exists():
                print("NOTE: default ADC center used; run --calibrate before flight.", flush=True)
            if args.diagnose:
                diagnose(config, hardware, calibration, throttle_calibration)
            else:
                ControllerServer(config, hardware, calibration, throttle_calibration).run()
        return 0
    except KeyboardInterrupt:
        return 0
    except Exception as error:
        print(f"Controller failed: {error}", file=sys.stderr)
        print("Check SPI enablement, gpiozero/spidev installation, GPIO permissions and config.json.", file=sys.stderr)
        return 1
    finally:
        if hardware is not None:
            hardware.close()


if __name__ == "__main__":
    sys.exit(main())

