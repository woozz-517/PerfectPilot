class DebouncedButton:
    """Stable 20ms rising edge; held-at-start buttons seed state without firing."""
    def __init__(self, debounce_seconds=0.02):
        self.debounce_seconds = debounce_seconds
        self.stable = None
        self.candidate = None
        self.changed_at = 0.0
        self.events = 0

    def sample(self, pressed: bool, now: float):
        if self.stable is None:
            self.stable = self.candidate = pressed
            self.changed_at = now
            return False
        if pressed != self.candidate:
            self.candidate = pressed
            self.changed_at = now
        if self.candidate != self.stable and now - self.changed_at >= self.debounce_seconds:
            self.stable = self.candidate
            if self.stable:
                self.events += 1
                return True
        return False

