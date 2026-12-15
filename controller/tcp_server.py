import json
import selectors
import socket
import threading
import time

from buttons import DebouncedButton
from gpio_output import OutputManager, Outputs
from joystick import Joystick
from throttle import ThrottleCalibration


class ControllerServer:
    """Single-owner hardware loop. 200Hz input/output is independent of 30Hz transmit."""
    def __init__(self, config, hardware, calibration, throttle_calibration=None):
        self.config = config
        self.hardware = hardware
        self.joystick = Joystick(config, *calibration)
        self.missile = DebouncedButton(config.debounce_seconds)
        self.camera = DebouncedButton(config.debounce_seconds)
        self.gear = DebouncedButton(config.debounce_seconds)
        self.output = OutputManager(config.state_timeout)
        self.stop_event = threading.Event()
        self.ready = threading.Event()
        self.bound_port = None
        self.error = None
        self.client = None
        self.selector = None
        self.rx = bytearray()
        self.tx = bytearray()
        self.connected_at = 0.0
        self.tx_started_at = 0.0
        self.seq = 0
        self.axes = (0.0, 0.0)
        self.throttle_calibration = throttle_calibration or ThrottleCalibration()
        self.throttle = .5

    def disconnect(self):
        if self.client is not None:
            self.selector.unregister(self.client)
            self.client.close()
        self.client = None
        self.rx.clear()
        self.tx.clear()
        self.output.reset()
        self.hardware.write(Outputs())

    def receive(self, data, now):
        self.rx.extend(data)
        if len(self.rx) > 8192:
            raise ValueError("State receive buffer too large")
        while b"\n" in self.rx:
            line, _, remaining = self.rx.partition(b"\n")
            self.rx[:] = remaining
            if not line:
                continue
            state = json.loads(line.decode("utf-8"))
            self.output.accept(state, now)

    def run(self):
        listener = None
        try:
            self.selector = selectors.DefaultSelector()
            listener = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            listener.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            listener.bind((self.config.host, self.config.port))
            listener.listen(1)
            listener.setblocking(False)
            self.bound_port = listener.getsockname()[1]
            self.selector.register(listener, selectors.EVENT_READ)
            self.ready.set()
            print(f"CONTROLLER listening on {self.config.host}:{self.bound_port}", flush=True)
            next_sample = last_sample = time.monotonic()
            next_send = next_sample
            while not self.stop_event.is_set():
                now = time.monotonic()
                if now >= next_sample:
                    x, y, missile, camera = self.hardware.read()
                    self.axes = self.joystick.sample(x, y, now - last_sample)
                    desired = self.throttle_calibration.normalize(self.hardware.read_throttle()) if self.config.throttle_enabled else .5
                    alpha = 1 - __import__('math').exp(-max(0, now-last_sample) / .05)
                    self.throttle += alpha * (desired-self.throttle)
                    self.missile.sample(missile, now)
                    self.camera.sample(camera, now)
                    self.gear.sample(self.hardware.read_gear(), now)
                    self.hardware.write(self.output.value(now))
                    last_sample = now
                    next_sample = now + 1 / self.config.sample_hz
                for key, _ in self.selector.select(max(0, min(0.005, next_sample - time.monotonic()))):
                    if key.fileobj is listener:
                        incoming, address = listener.accept()
                        if self.client is not None:
                            incoming.close()
                            continue
                        self.client = incoming
                        self.client.setblocking(False)
                        self.client.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
                        self.selector.register(self.client, selectors.EVENT_READ)
                        self.connected_at = time.monotonic()
                        self.seq = 0
                        next_send = 0.0
                        self.output.reset()
                        print(f"PC connected: {address[0]}", flush=True)
                    else:
                        try:
                            data = self.client.recv(4096)
                            if not data:
                                self.disconnect()
                                continue
                            self.receive(data, time.monotonic())
                        except (OSError, ValueError, UnicodeError):
                            self.disconnect()
                now = time.monotonic()
                if self.client is None:
                    continue
                # A stale but open PC socket must not monopolize the controller.
                last_state = max(self.connected_at, self.output.last_at)
                if now - last_state > self.config.state_timeout:
                    self.disconnect()
                    continue
                if not self.tx and now >= next_send:
                    packet = dict(type="input", seq=self.seq, x=self.axes[0], y=self.axes[1],
                                  missile_event=self.missile.events, camera_event=self.camera.events, gear_event=self.gear.events, throttle=round(self.throttle, 4))
                    self.tx.extend((json.dumps(packet, separators=(",", ":"), allow_nan=False) + "\n").encode("utf-8"))
                    self.seq += 1
                    self.tx_started_at = now
                    next_send = now + 1 / self.config.send_hz
                if self.tx:
                    if now - self.tx_started_at > self.config.state_timeout:
                        self.disconnect()
                        continue
                    try:
                        sent = self.client.send(self.tx)
                        if sent == 0:
                            self.disconnect()
                        else:
                            del self.tx[:sent]
                    except BlockingIOError:
                        pass
                    except OSError:
                        self.disconnect()
        except KeyboardInterrupt:
            pass
        except BaseException as error:
            self.error = error
            raise
        finally:
            self.ready.set()
            try:
                if self.selector is not None:
                    self.disconnect()
            finally:
                if listener is not None:
                    listener.close()
                if self.selector is not None:
                    self.selector.close()
                self.hardware.close()

