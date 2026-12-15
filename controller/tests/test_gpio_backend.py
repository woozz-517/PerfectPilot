"""Uses actual gpiozero MockFactory. Only the SPI peripheral is simulated."""
from pathlib import Path
import sys
import types
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
test_dependencies = Path(__file__).resolve().parents[2] / "tools/python-deps"
if test_dependencies.is_dir():
    sys.path.insert(0, str(test_dependencies))
from config import Config
from gpio_output import Outputs
from hardware import PiHardware

try:
    from gpiozero import Device
    from gpiozero.pins.mock import MockFactory, MockPWMPin
except ImportError:
    Device = None


class FakeSPI:
    def __init__(self):
        self.opened = self.closed = False
        self.commands = []

    def open(self, bus, device):
        self.location = (bus, device)
        self.opened = True

    def xfer2(self, command):
        self.commands.append(command)
        value = 700 if command[1] == 128 else 300
        return [0, value >> 8, value & 255]

    def close(self):
        self.closed = True


@unittest.skipIf(Device is None, "gpiozero not installed: install it to run GPIO API checks")
class GPIOBackendTests(unittest.TestCase):
    def test_gear_switch_uses_bcm24_internal_pullup(self):
        self.hardware = PiHardware(Config())
        self.assertFalse(self.hardware.read_gear())
        self.factory.pin(24).drive_low()
        self.assertTrue(self.hardware.read_gear())
        self.factory.pin(24).drive_high()
        self.assertFalse(self.hardware.read_gear())

    def setUp(self):
        self.factory = MockFactory(pin_class=MockPWMPin)
        self.previous_factory = Device.pin_factory
        Device.pin_factory = self.factory
        self.spi = FakeSPI()
        self.patch = patch.dict(sys.modules, {"spidev": types.SimpleNamespace(SpiDev=lambda: self.spi)})
        self.patch.start()
        self.hardware = None

    def tearDown(self):
        if self.hardware:
            self.hardware.close()
        self.patch.stop()
        self.factory.close()
        Device.pin_factory = self.previous_factory

    def test_real_gpiozero_buttons_adc_and_outputs(self):
        self.hardware = PiHardware(Config(buzzer_volume=1))
        self.assertEqual(self.spi.location, (0, 0))
        self.assertEqual(self.hardware.read(), (700, 300, False, False))
        self.assertEqual(self.spi.commands, [[1, 128, 0], [1, 144, 0]])
        self.assertEqual(self.hardware.read_throttle(), 300)
        self.assertEqual(self.spi.commands[-1], [1, 160, 0])
        self.factory.pin(17).drive_low()
        self.factory.pin(27).drive_low()
        self.assertEqual(self.hardware.read()[2:], (True, True))
        self.hardware.write(Outputs(red=True, buzzer=True))
        self.assertTrue(self.factory.pin(22).state)
        self.assertFalse(self.factory.pin(23).state)
        self.assertTrue(self.factory.pin(18).state)
        self.hardware.close()
        self.assertTrue(self.spi.closed)
        self.assertEqual(self.hardware.devices, [])

    def test_active_low_buzzer_starts_and_ends_inactive(self):
        self.hardware = PiHardware(Config(buzzer_active_high=False, buzzer_volume=1))
        self.assertTrue(self.factory.pin(18).state)
        self.hardware.write(Outputs(buzzer=True))
        self.assertFalse(self.factory.pin(18).state)
        self.hardware.write(Outputs())
        self.assertTrue(self.factory.pin(18).state)

    def test_passive_module_pwm(self):
        self.hardware = PiHardware(Config(buzzer_mode="passive"))
        self.hardware.write(Outputs(buzzer=True))
        self.assertEqual(self.factory.pin(18).frequency, 2000)
        self.assertAlmostEqual(self.factory.pin(18).state, 0.0105)
        self.hardware.close()
        self.assertTrue(self.spi.closed)

    def test_hit_pitch_switch_and_restore_preserves_volume(self):
        self.hardware = PiHardware(Config(buzzer_mode="passive"))
        for frequency in (330,220,440,550):
            self.hardware.write(Outputs(buzzer=True,buzzer_hz=frequency))
            self.assertEqual(self.factory.pin(18).frequency, frequency)
            self.assertAlmostEqual(self.factory.pin(18).state, .0105)
        self.hardware.write(Outputs(green=True,buzzer=True))
        self.assertEqual(self.factory.pin(18).frequency, 2000)
        self.hardware.write(Outputs())
        self.assertEqual(self.factory.pin(18).state, 0)

    def test_failed_spi_open_releases_gpio(self):
        def fail(*_args):
            raise OSError("SPI disabled")
        self.spi.open = fail
        with self.assertRaises(OSError):
            PiHardware(Config())
        self.assertTrue(self.spi.closed)
        self.assertFalse(self.factory.pin(22).state)
        self.assertFalse(self.factory.pin(23).state)
        self.assertFalse(self.factory.pin(18).state)

