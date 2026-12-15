import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from throttle import calibrate_throttle, load_throttle


class CaptureTests(unittest.TestCase):
    def test_stable_reversed_endpoints_save(self):
        hardware = unittest.mock.Mock()
        hardware.read_throttle.side_effect = [690]*60 + [200]*60
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder)/'throttle.json'
            with patch('builtins.input', return_value=''), patch('throttle.time.sleep'):
                calibrate_throttle(hardware, path)
            calibration = load_throttle(path)
            self.assertEqual(calibration.normalize(690), 0)
            self.assertEqual(calibration.normalize(200), 1)
            self.assertEqual(calibration.normalize(445), .5)

    def test_unstable_endpoint_preserves_previous_file(self):
        hardware = unittest.mock.Mock()
        hardware.read_throttle.side_effect = [0, 300]*30
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder)/'throttle.json'
            original = '{"idle":200,"full":690}'
            path.write_text(original)
            with patch('builtins.input', return_value=''), patch('throttle.time.sleep'):
                with self.assertRaisesRegex(ValueError, 'Unstable'):
                    calibrate_throttle(hardware, path)
            self.assertEqual(path.read_text(), original)
