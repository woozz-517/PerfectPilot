import json
from pathlib import Path
import socket
import sys
import tempfile
import threading
import time
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from buttons import DebouncedButton
from config import Config, load_config
from gpio_output import OutputManager, Outputs
from hardware import SimulatedHardware
from joystick import AxisCalibration, Joystick, load_calibration, save_calibration
from tcp_server import ControllerServer
from directions import infer_directions
from throttle import ThrottleCalibration


def state(seq=0, warning=False, locked=False, game="PLAYING"):
    return dict(type="state", seq=seq, warning=warning, target_locked=locked, game_state=game)


class InputTests(unittest.TestCase):
    def test_buzzer_power_uses_verified_working_setting(self):
        config = load_config(Path(__file__).resolve().parents[1] / "config.json")
        self.assertAlmostEqual(config.buzzer_volume, .021)
        self.assertAlmostEqual(Config().buzzer_volume, .021)

    def test_throttle_limited_and_reversed_travel(self):
        for calibration in (ThrottleCalibration(250, 750), ThrottleCalibration(750, 250)):
            calibration.validate()
            self.assertEqual(calibration.normalize(calibration.idle), 0)
            self.assertEqual(calibration.normalize(500), .5)
            self.assertEqual(calibration.normalize(calibration.full), 1)
        self.assertEqual(ThrottleCalibration(250, 750).normalize(1000), 1)
        for calibration in (ThrottleCalibration(500, 520), ThrottleCalibration(float('nan'), 1023)):
            with self.assertRaises(ValueError):
                calibration.validate()

    def test_direction_learning_and_swapped_channels(self):
        config = Config()
        infer_directions(config, (500, 500), (100, 500), (500, 900))
        self.assertTrue(config.invert_x)
        self.assertFalse(config.invert_y)
        config = Config()
        infer_directions(config, (500, 500), (500, 900), (100, 500))
        self.assertEqual((config.joystick_x_channel, config.joystick_y_channel), (1, 0))
        self.assertFalse(config.invert_x)
        self.assertTrue(config.invert_y)
        with self.assertRaises(ValueError):
            infer_directions(Config(), (500, 500), (502, 500), (500, 505))

    def test_diagram_configuration(self):
        config = load_config(Path(__file__).resolve().parents[1] / "config.json")
        self.assertEqual((config.missile_button_bcm, config.camera_button_bcm, config.red_led_bcm, config.green_led_bcm, config.buzzer_bcm), (17, 27, 22, 23, 18))
        self.assertEqual((config.spi_bus, config.spi_device, config.joystick_x_channel, config.joystick_y_channel), (0, 0, 1, 0))

    def test_pin_conflict_rejected(self):
        with self.assertRaises(ValueError):
            Config(throttle_channel=0).validate()
        with self.assertRaises(ValueError):
            Config(red_led_bcm=17).validate()
        with self.assertRaises(ValueError):
            Config(buzzer_bcm=8).validate()

    def test_invalid_config_rejected(self):
        for config in (Config(dead_zone=1), Config(state_timeout=float("nan")), Config(sample_hz=10), Config(invert_x=1), Config(buzzer_volume=1.1), Config(buzzer_volume=True)):
            with self.assertRaises(ValueError):
                config.validate()

    def test_asymmetric_axis_and_deadzone(self):
        axis = AxisCalibration(60, 490, 980)
        axis.validate()
        self.assertEqual(axis.normalize(490), 0)
        self.assertEqual(axis.normalize(510), 0)
        self.assertEqual(axis.normalize(60), -1)
        self.assertEqual(axis.normalize(980), 1)
        self.assertAlmostEqual(axis.normalize(735), (0.5 - 0.1) / 0.9)

    def test_inversion_and_saturation(self):
        axis = AxisCalibration()
        self.assertEqual(axis.normalize(-100), -1)
        self.assertEqual(axis.normalize(2000, inverted=True), -1)

    def test_bad_calibration_rejected(self):
        for axis in (AxisCalibration(0, 0, 1023), AxisCalibration(500, 511, 520), AxisCalibration(0, float("nan"), 1023)):
            with self.assertRaises(ValueError):
                axis.validate()

    def test_calibration_roundtrip(self):
        with tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent) as directory:
            path = Path(directory) / "calibration.json"
            axes = (AxisCalibration(10, 500, 1000), AxisCalibration(20, 510, 990))
            save_calibration(path, *axes)
            self.assertEqual(load_calibration(path), axes)

    def test_smoothing_converges(self):
        joystick = Joystick(Config(invert_y=False), AxisCalibration(), AxisCalibration())
        self.assertEqual(joystick.sample(511.5, 511.5, 0.005), (0, 0))
        value = joystick.sample(1023, 511.5, 0.005)[0]
        self.assertGreater(value, 0)
        self.assertLess(value, 1)
        for _ in range(100):
            joystick.sample(1023, 511.5, 0.005)
        self.assertAlmostEqual(joystick.filtered[0], 1, places=4)

    def test_bounce_and_hold_generate_one_event(self):
        button = DebouncedButton()
        button.sample(False, 0)
        button.sample(True, 0.01)
        button.sample(False, 0.015)
        button.sample(True, 0.02)
        self.assertFalse(button.sample(True, 0.03))
        self.assertTrue(button.sample(True, 0.05))
        self.assertFalse(button.sample(True, 10))
        self.assertEqual(button.events, 1)
        button.sample(False, 11)
        button.sample(False, 11.03)
        button.sample(True, 12)
        self.assertTrue(button.sample(True, 12.03))
        self.assertEqual(button.events, 2)

    def test_held_start_does_not_fire(self):
        button = DebouncedButton()
        self.assertFalse(button.sample(True, 0))
        self.assertFalse(button.sample(True, 1))
        self.assertEqual(button.events, 0)


class OutputTests(unittest.TestCase):
    def test_acquisition_accelerates_then_continuous_and_reset(self):
        for progress, period in ((0.1, 1/2.8), (0.9, 1/9.2)):
            output = OutputManager(timeout=2)
            packet = state(0)
            packet['lock_progress'] = progress
            self.assertTrue(output.accept(packet, 0))
            self.assertTrue(output.value(0).buzzer)
            self.assertTrue(output.value(0).green)
            self.assertFalse(output.value(period * 0.6).buzzer)
            self.assertFalse(output.value(period * 0.6).green)
            self.assertTrue(output.value(period * 1.05).buzzer)
            output.accept(state(1, locked=True), period * 1.1)
            self.assertEqual(output.value(period * 1.2), Outputs(green=True, buzzer=True))
            output.accept(state(2), period * 1.3)
            self.assertEqual(output.value(period * 1.3), Outputs())

    def test_invalid_progress_does_not_refresh_and_warning_preempts(self):
        output = OutputManager()
        for value in (float('nan'), -1, 2, True, '0.5'):
            packet = state(0)
            packet['lock_progress'] = value
            self.assertFalse(output.accept(packet, 0))
        packet = state(0, warning=True, locked=True)
        packet['lock_progress'] = 1
        output.accept(packet, 0)
        self.assertFalse(output.value(0.16).buzzer)
        self.assertFalse(output.value(0.16).green)

    def test_disconnected_default_is_off(self):
        self.assertEqual(OutputManager().value(0), Outputs())

    def test_lock_and_warning_priority(self):
        output = OutputManager()
        output.accept(state(0, locked=True), 1)
        self.assertEqual(output.value(1), Outputs(green=True, buzzer=True))
        output.accept(state(1, warning=True, locked=True), 1.1)
        self.assertEqual(output.value(1.1), Outputs(red=True, buzzer=True))
        self.assertFalse(output.value(1.4).green)

    def test_nonblocking_pattern(self):
        output = OutputManager(timeout=2)
        output.accept(state(0, warning=True), 10)
        self.assertTrue(output.value(10.01).buzzer)
        self.assertFalse(output.value(10.16).buzzer)
        self.assertTrue(output.value(10.24).buzzer)
        self.assertFalse(output.value(10.40).red)

    def test_warning_release_immediately_restores_lock(self):
        output = OutputManager()
        output.accept(state(0, warning=True), 0)
        output.accept(state(1, locked=True), 0.1)
        self.assertEqual(output.value(0.1), Outputs(green=True, buzzer=True))

    def test_paused_waiting_and_finished_are_off(self):
        for game in ("PAUSED", "WAITING", "VICTORY", "FAILED", "MENU", "CRASHING"):
            output = OutputManager()
            output.accept(state(0, True, True, game), 1)
            self.assertEqual(output.value(1), Outputs())

    def test_timeout_and_reset(self):
        output = OutputManager()
        output.accept(state(0, warning=True), 1)
        self.assertEqual(output.value(1.51), Outputs())
        output.reset()
        self.assertTrue(output.accept(state(0, locked=True), 2))

    def test_duplicate_cannot_extend_lifetime(self):
        output = OutputManager()
        output.accept(state(1, locked=True), 1)
        self.assertFalse(output.accept(state(1, warning=True), 1.4))
        self.assertEqual(output.value(1.51), Outputs())

    def test_invalid_state_cannot_activate_output(self):
        output = OutputManager()
        for value in ([], {"type": "state"}, state(seq=0.5), state(warning="true"), state(game="BAD")):
            self.assertFalse(output.accept(value, 1))
        self.assertEqual(output.value(1), Outputs())


class ServerTests(unittest.TestCase):
    def test_held_gear_press_produces_one_network_event(self):
        self.send(state(0))
        with self.client.makefile("rb") as stream:
            self.assertEqual(json.loads(stream.readline())["gear_event"], 0)
            self.hardware.gear_until = time.monotonic() + .3
            counts = []
            for i in range(12):
                self.send(state(i+1))
                counts.append(json.loads(stream.readline())["gear_event"])
            self.assertIn(1, counts)
            self.assertEqual(max(counts), 1)

    def setUp(self):
        self.config = Config(host="127.0.0.1", port=0)
        self.hardware = SimulatedHardware(self.config)
        self.server = ControllerServer(self.config, self.hardware, (AxisCalibration(), AxisCalibration()))
        self.thread = threading.Thread(target=self.server.run, daemon=True)
        self.thread.start()
        self.assertTrue(self.server.ready.wait(2))
        self.assertIsNone(self.server.error)
        self.client = socket.create_connection(("127.0.0.1", self.server.bound_port), timeout=2)
        self.client.settimeout(1)

    def tearDown(self):
        self.client.close()
        self.server.stop_event.set()
        self.thread.join(2)
        self.assertFalse(self.thread.is_alive())
        self.assertTrue(self.hardware.closed)
        self.assertEqual(self.hardware.last_outputs, Outputs())

    def send(self, value):
        self.client.sendall((json.dumps(value) + "\n").encode())

    def wait_output(self, output, timeout=0.2):
        end = time.monotonic() + timeout
        while time.monotonic() < end:
            if self.hardware.last_outputs == output:
                return True
            time.sleep(0.005)
        return False

    def test_real_tcp_packets_and_fragmented_feedback(self):
        packet = json.loads(self.client.makefile("rb").readline())
        self.assertEqual(packet["type"], "input")
        self.assertEqual((packet["x"], packet["y"], packet["missile_event"]), (0, 0, 0))
        self.assertAlmostEqual(packet['throttle'], .5)
        wire = (json.dumps(state(0, locked=True)) + "\n").encode()
        self.client.sendall(wire[:12])
        time.sleep(0.02)
        self.assertEqual(self.hardware.last_outputs, Outputs())
        self.client.sendall(wire[12:])
        self.assertTrue(self.wait_output(Outputs(green=True, buzzer=True)))

    def test_hit_feedback_over_real_tcp(self):
        initial = state(0)
        initial.update(player_hit_event=0, enemy_hit_event=0)
        self.send(initial)
        time.sleep(.03)
        hit = state(1)
        hit.update(player_hit_event=1, enemy_hit_event=0)
        self.send(hit)
        self.assertTrue(self.wait_output(Outputs(buzzer=True,buzzer_hz=330)))
        time.sleep(.32)
        self.assertEqual(self.hardware.last_outputs, Outputs())

    def test_socket_disconnect_resets_outputs(self):
        self.send(state(0, locked=True))
        self.assertTrue(self.wait_output(Outputs(green=True, buzzer=True)))
        self.client.shutdown(socket.SHUT_RDWR)
        self.assertTrue(self.wait_output(Outputs()))

    def test_stale_open_socket_resets_outputs(self):
        self.send(state(0, locked=True))
        self.assertTrue(self.wait_output(Outputs(green=True, buzzer=True)))
        self.assertTrue(self.wait_output(Outputs(), timeout=0.8))
        self.assertIsNone(self.server.client)

    def test_bad_json_disconnects_safely(self):
        self.send(state(0, locked=True))
        self.assertTrue(self.wait_output(Outputs(green=True, buzzer=True)))
        self.client.sendall(b"broken json\n")
        self.assertTrue(self.wait_output(Outputs()))

    def test_reconnect_accepts_new_state_sequence(self):
        self.send(state(99, locked=True))
        self.assertTrue(self.wait_output(Outputs(green=True, buzzer=True)))
        self.client.shutdown(socket.SHUT_RDWR)
        self.assertTrue(self.wait_output(Outputs()))
        self.client.close()
        self.client = socket.create_connection(("127.0.0.1", self.server.bound_port), timeout=1)
        self.send(state(0, locked=True))
        self.assertTrue(self.wait_output(Outputs(green=True, buzzer=True)))


if __name__ == "__main__":
    unittest.main(verbosity=2)

