import sys
import unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from gpio_output import OutputManager, Outputs


def packet(seq, player=0, enemy=0, game='PLAYING', warning=False, locked=False):
    return dict(type='state', seq=seq, game_state=game, warning=warning,
                target_locked=locked, player_hit_event=player, enemy_hit_event=enemy)


class HitFeedbackTests(unittest.TestCase):
    def setUp(self):
        self.output = OutputManager(timeout=2)
        self.output.accept(packet(0), 0)

    def test_player_tone_and_expiry(self):
        self.output.accept(packet(1, player=1), .1)
        self.assertEqual(self.output.value(.1), Outputs(buzzer=True, buzzer_hz=330))
        self.assertEqual(self.output.value(.23), Outputs(buzzer=True, buzzer_hz=220))
        self.assertEqual(self.output.value(.41), Outputs())

    def test_enemy_double_tone_with_silent_gap(self):
        self.output.accept(packet(1, enemy=1, locked=True), .1)
        self.assertEqual(self.output.value(.1), Outputs(green=True, buzzer=True, buzzer_hz=440))
        self.assertEqual(self.output.value(.22), Outputs(green=True))
        self.assertEqual(self.output.value(.28), Outputs(green=True, buzzer=True, buzzer_hz=550))
        self.assertEqual(self.output.value(.38), Outputs(green=True, buzzer=True))

    def test_no_replay_from_repeated_counter_or_reconnect(self):
        self.output.accept(packet(1, enemy=1), .1)
        self.output.accept(packet(2, enemy=1), .4)
        self.assertEqual(self.output.value(.4), Outputs())
        self.output.reset()
        self.output.accept(packet(0, player=5, enemy=10), 1)
        self.assertEqual(self.output.value(1), Outputs())

    def test_warning_preempts_and_consumes_event(self):
        self.output.accept(packet(1, player=1, enemy=1, warning=True), .1)
        self.assertEqual(self.output.value(.1), Outputs(red=True, buzzer=True))
        self.output.accept(packet(2, player=1, enemy=1, locked=True), .2)
        self.assertEqual(self.output.value(.2), Outputs(green=True, buzzer=True))

    def test_player_preempts_enemy_and_menus_cancel(self):
        self.output.accept(packet(1, player=1), .1)
        self.output.accept(packet(2, player=1, enemy=1), .15)
        self.assertEqual(self.output.value(.15).buzzer_hz, 330)
        self.output.accept(packet(3, player=1, enemy=1, game='MENU'), .2)
        self.assertEqual(self.output.value(.2), Outputs())

    def test_last_target_and_fatal_damage_get_short_feedback(self):
        self.output.accept(packet(1, enemy=1, game='VICTORY'), .1)
        self.assertEqual(self.output.value(.1).buzzer_hz, 440)
        self.assertEqual(self.output.value(.4), Outputs())
        self.output.accept(packet(2, player=1, enemy=1, game='CRASHING'), .5)
        self.assertEqual(self.output.value(.5).buzzer_hz, 330)

    def test_invalid_events_cannot_refresh_liveness(self):
        for value in (-1, True, 1.5, '1', 2147483648):
            event = packet(1)
            event['player_hit_event'] = value
            self.assertFalse(self.output.accept(event, .1))
        self.output.accept(packet(1, enemy=2), .1)
        self.assertFalse(self.output.accept(packet(2, enemy=1), .2))
        self.assertEqual(self.output.last_seq, 1)

    def test_disconnect_timeout_cancels_hit(self):
        self.output.timeout = .05
        self.output.accept(packet(1, player=1), .1)
        self.assertEqual(self.output.value(.16), Outputs())
