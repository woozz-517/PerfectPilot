"""Real GPIO/SPI backend, imported only when a real Pi run is requested."""
from gpio_output import Outputs


class PiHardware:
    def __init__(self, config):
        self.devices = []
        self.spi = None
        self.last_outputs = None
        try:
            import spidev
            from gpiozero import Button, LED, PWMOutputDevice
            self.red = LED(config.red_led_bcm, initial_value=False)
            self.devices.append(self.red)
            self.green = LED(config.green_led_bcm, initial_value=False)
            self.devices.append(self.green)
            self.buzzer = PWMOutputDevice(config.buzzer_bcm, active_high=config.buzzer_active_high,
                                          initial_value=0, frequency=config.buzzer_frequency_hz)
            # Drive level, not a calibrated acoustic loudness percentage.
            self.buzzer_on_value = (0.5 if config.buzzer_mode == "passive" else 1.0) * config.buzzer_volume
            self.buzzer_frequency_hz = config.buzzer_frequency_hz
            self.devices.append(self.buzzer)
            self.missile = Button(config.missile_button_bcm, pull_up=True, bounce_time=None)
            self.devices.append(self.missile)
            self.camera = Button(config.camera_button_bcm, pull_up=True, bounce_time=None)
            self.devices.append(self.camera)
            self.gear = Button(config.gear_button_bcm, pull_up=True, bounce_time=None)
            self.devices.append(self.gear)
            self.spi = spidev.SpiDev()
            self.spi.open(config.spi_bus, config.spi_device)
            self.spi.max_speed_hz = config.spi_speed_hz
            self.spi.mode = 0
            self.x_channel, self.y_channel = config.joystick_x_channel, config.joystick_y_channel
            self.throttle_channel = config.throttle_channel
        except BaseException:
            self.close()
            raise

    def adc(self, channel):
        # MCP3008: start bit, single-ended channel selector, 10-bit result.
        result = self.spi.xfer2([1, (8 + channel) << 4, 0])
        if len(result) != 3:
            raise OSError("Incomplete MCP3008 transfer")
        return ((result[1] & 3) << 8) | result[2]

    def read(self):
        return self.adc(self.x_channel), self.adc(self.y_channel), self.missile.is_pressed, self.camera.is_pressed

    def read_throttle(self):
        return self.adc(self.throttle_channel)

    def read_gear(self):
        return self.gear.is_pressed

    def write(self, outputs):
        if outputs == self.last_outputs:
            return
        self.red.value = int(outputs.red)
        self.green.value = int(outputs.green)
        frequency = outputs.buzzer_hz or self.buzzer_frequency_hz
        if self.buzzer.frequency != frequency:
            self.buzzer.value = 0
            self.buzzer.frequency = frequency
        self.buzzer.value = self.buzzer_on_value if outputs.buzzer else 0
        self.last_outputs = outputs

    def close(self):
        # Attempt every resource even if one device failed during I/O.
        for device in reversed(self.devices):
            try:
                if hasattr(device, "off"):
                    device.off()
                device.close()
            except Exception:
                pass
        self.devices.clear()
        if self.spi is not None:
            try:
                self.spi.close()
            finally:
                self.spi = None


class SimulatedHardware:
    """Drives the production sampling/network/output code without GPIO libraries."""
    def __init__(self, config, console=False):
        self.config = config
        self.x = self.y = 511.5
        self.throttle = 511.5
        self.missile_until = self.camera_until = 0.0
        self.gear_until = 0.0
        self.last_outputs = Outputs()
        self.closed = False
        self.console = console
        if console:
            import queue
            import threading
            self.commands = queue.Queue()
            def reader():
                while True:
                    try:
                        self.commands.put(input().strip())
                    except EOFError:
                        return
            threading.Thread(target=reader, daemon=True).start()
            print("SIM commands: m | c | g (gear click) | x y (-1..1 game axes) | t 0..1 (throttle) | neutral | quit", flush=True)

    def read(self):
        import time
        now = time.monotonic()
        if self.console:
            while not self.commands.empty():
                command = self.commands.get_nowait()
                if command == "quit":
                    raise KeyboardInterrupt
                if command == "m":
                    self.missile_until = now + 0.08
                elif command == "c":
                    self.camera_until = now + 0.08
                elif command == "neutral":
                    self.x = self.y = 511.5
                elif command == 'g':
                    self.gear_until = now + .08
                elif command.startswith('t '):
                    try:
                        value = float(command[2:])
                        if not __import__('math').isfinite(value):
                            raise ValueError
                        self.throttle = max(0, min(1, value)) * 1023
                    except ValueError:
                        print('Use t 0..1 for throttle', flush=True)
                else:
                    try:
                        import math
                        x, y = map(float, command.split())
                        if not math.isfinite(x) or not math.isfinite(y):
                            raise ValueError
                        # Invert the normalizer so console values are already game axes.
                        values = [max(-1, min(1, value)) for value in (x, y)]
                        raw = [0.0 if value == 0 else math.copysign(self.config.dead_zone + abs(value) * (1 - self.config.dead_zone), value) for value in values]
                        self.x = 511.5 + raw[0] * 511.5 * (-1 if self.config.invert_x else 1)
                        self.y = 511.5 + raw[1] * 511.5 * (-1 if self.config.invert_y else 1)
                    except ValueError:
                        print("Use m, c, x y, neutral, quit", flush=True)
        return self.x, self.y, now < self.missile_until, now < self.camera_until

    def read_throttle(self):
        return self.throttle

    def read_gear(self):
        return __import__('time').monotonic() < self.gear_until

    def write(self, outputs):
        if outputs != self.last_outputs and self.console:
            print("GPIO red=%s green=%s buzzer=%s hz=%s" % (outputs.red, outputs.green, outputs.buzzer, outputs.buzzer_hz), flush=True)
        self.last_outputs = outputs

    def close(self):
        self.write(Outputs())
        self.closed = True

