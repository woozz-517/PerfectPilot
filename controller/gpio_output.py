from dataclasses import dataclass
import math


@dataclass(frozen=True)
class Outputs:
    red: bool = False
    green: bool = False
    buzzer: bool = False
    buzzer_hz: int = 0


class OutputManager:
    """No sleeps: evaluate warning pattern from monotonic time on every I/O tick."""
    def __init__(self, timeout=0.5):
        self.timeout = timeout
        self.last_at = -math.inf
        self.last_seq = -1
        self.warning = False
        self.locked = False
        self.playing = False
        self.warning_started = 0.0
        self.progress = 0.0
        self.beep_phase = 0.0
        self.beep_at = None
        self.player_event = self.enemy_event = None
        self.hit_kind = None
        self.hit_started = 0.0
        self.game_state = "MENU"

    def reset(self):
        self.last_at = -math.inf
        self.last_seq = -1
        self.warning = self.locked = self.playing = False
        self.progress = self.beep_phase = 0.0
        self.beep_at = None
        self.player_event = self.enemy_event = None
        self.hit_kind = None
        self.game_state = "MENU"

    def accept(self, state, now):
        if not isinstance(state, dict) or state.get("type") != "state":
            return False
        seq = state.get("seq")
        if type(seq) is not int or not 0 <= seq <= 2147483647 or seq <= self.last_seq:
            return False
        if state.get("game_state") not in ("PLAYING", "PAUSED", "VICTORY", "FAILED", "WAITING", "MENU", "CRASHING"):
            return False
        if type(state.get("warning")) is not bool or type(state.get("target_locked")) is not bool:
            return False
        progress = state.get("lock_progress", 0.0)
        if type(progress) not in (int, float) or not math.isfinite(progress) or not 0 <= progress <= 1:
            return False
        player_event = state.get('player_hit_event', self.player_event or 0)
        enemy_event = state.get('enemy_hit_event', self.enemy_event or 0)
        for value, previous in ((player_event, self.player_event), (enemy_event, self.enemy_event)):
            if type(value) is not int or not 0 <= value <= 2147483647 or (previous is not None and value < previous):
                return False
        new_player = self.player_event is not None and player_event > self.player_event
        new_enemy = self.enemy_event is not None and enemy_event > self.enemy_event
        self.player_event, self.enemy_event = player_event, enemy_event
        self.game_state = state['game_state']
        playing = state["game_state"] == "PLAYING"
        warning = playing and state["warning"]
        if warning or self.game_state not in ('PLAYING', 'VICTORY', 'CRASHING'):
            self.hit_kind = None
        elif new_player and self.game_state in ('PLAYING', 'CRASHING'):
            self.hit_kind, self.hit_started = 'player', now
        elif new_enemy and self.game_state in ('PLAYING', 'VICTORY') and not (self.hit_kind == 'player' and now-self.hit_started < .30):
            self.hit_kind, self.hit_started = 'enemy', now
        if warning and not self.warning:
            self.warning_started = now
        self.warning = warning
        self.playing = playing
        self.locked = playing and state["target_locked"]
        if not playing or warning or self.locked or progress <= 0:
            self.beep_phase = 0.0
            self.beep_at = None
        elif self.progress <= 0 or progress < self.progress or self.beep_at is None:
            self.beep_phase = 0.0
            self.beep_at = now
        self.progress = progress if playing else 0.0
        self.last_seq = seq
        self.last_at = now
        return True

    def value(self, now):
        if now - self.last_at > self.timeout:
            self.hit_kind = None
            self.beep_at = None
            self.beep_phase = 0.0
            return Outputs()
        if not self.playing:
            if not ((self.game_state == 'VICTORY' and self.hit_kind == 'enemy') or (self.game_state == 'CRASHING' and self.hit_kind == 'player')):
                self.hit_kind = None
            tone = self.hit_tone(now)
            return Outputs(buzzer=tone > 0, buzzer_hz=max(0,tone)) if tone else Outputs()
        if self.warning:
            elapsed = max(0, now - self.warning_started)
            phase = elapsed % 0.8
            return Outputs(red=elapsed % 0.5 < 0.25, buzzer=phase < 0.12 or 0.22 <= phase < 0.34)
        if self.locked:
            baseline = Outputs(green=True, buzzer=True)
            tone = self.hit_tone(now)
            return Outputs(green=True, buzzer=tone > 0, buzzer_hz=max(0,tone)) if tone else baseline
        if self.progress > 0:
            # 2 Hz -> 10 Hz; integrate phase so rate changes do not restart the beep.
            if self.beep_at is not None:
                self.beep_phase = (self.beep_phase + max(0, now - self.beep_at) * (2 + 8 * self.progress)) % 1.0
            self.beep_at = now
            pulse = self.beep_phase < 0.45
            tone = self.hit_tone(now)
            return Outputs(green=pulse, buzzer=tone > 0, buzzer_hz=max(0,tone)) if tone else Outputs(green=pulse, buzzer=pulse)
        tone = self.hit_tone(now)
        return Outputs(buzzer=tone > 0, buzzer_hz=max(0,tone)) if tone else Outputs()

    def hit_tone(self, now):
        elapsed = max(0, now-self.hit_started)
        if self.hit_kind == 'player':
            if elapsed < .12:
                return 330
            if elapsed < .30:
                return 220
        elif self.hit_kind == 'enemy':
            if elapsed < .10:
                return 440
            if .16 <= elapsed < .26:
                return 550
            if elapsed < .26:
                return -1
        self.hit_kind = None
        return 0

