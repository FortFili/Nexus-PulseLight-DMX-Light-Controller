"""Physical-output reconciliation for the musical director (v3.4).

The score keeps the measured music timestamps. This limiter protects the
mechanical relay contacts from sub-cycle flicker, but it is now *profile based*
instead of a fixed 2.05 s cycle (3.3.0 blocked ~90% of the beats).

Profiles (seconds, same-channel minimum ON / OFF before re-energising):
  Prudente   0.45 / 1.60  legacy 3.3.0 limits, for heavy/inductive loads.
  Bilanciato 0.08 / 0.12  default. ~5 cycles/s, matches the 100 ms contact
                          recovery already enforced by the ESP firmware.
  Veloce     0.06 / 0.10  fastest the firmware allows (100 ms re-energise).

The ESP firmware keeps its own 100 ms hold-off and unconditional release, so a
profile can never be faster than the hardware protection. The 4-lamp mobile
group (higher load) uses limits 1.25x longer (except Prudente). CH7 fog and CH8 extra never pass
through this class. Always check the relay/lamp datasheet for the real load.
"""

PROFILES = {
    "Prudente": (.45, 1.60),
    "Bilanciato": (.08, .12),
    "Veloce": (.06, .10),
}
DEFAULT_PROFILE = "Bilanciato"
MOBILE_SCALE = 1.25


class RelayStageGuard:
    CHANNELS = 7                 # six cucina lamps + one mobile group
    MAX_PENDING = .0            # no delayed catch-up impulses / phantom drops

    def __init__(self, profile=DEFAULT_PROFILE):
        self.profile = DEFAULT_PROFILE
        self.MIN_ON, self.MIN_OFF = PROFILES[DEFAULT_PROFILE]
        self.set_profile(profile)
        self.mask = 0
        self.on_at = [-1e9] * self.CHANNELS
        self.off_at = [-1e9] * self.CHANNELS
        self.last_time = None
        self.blocked = 0
        self.last_requested = 0
        self.changed_at = -1e9

    def set_profile(self, name):
        """Switch limits at runtime; unknown names fall back to the default."""
        if name not in PROFILES:
            name = DEFAULT_PROFILE
        self.profile = name
        self.MIN_ON, self.MIN_OFF = PROFILES[name]

    def limits(self, channel):
        # Prudente is already the conservative legacy profile: no extra scale.
        scale = MOBILE_SCALE if channel == 6 and self.profile != "Prudente" else 1.
        return self.MIN_ON * scale, self.MIN_OFF * scale

    def reset(self, now=None):
        """Stop immediately; don't discard contact recovery if still running."""
        if now is not None:
            for i in range(self.CHANNELS):
                if self.mask & (1 << i):
                    self.off_at[i] = now
        if self.mask:
            self.changed_at = now
        self.mask = 0
        self.last_requested = 0
        self.last_time = now

    def update(self, now, lamps, mobile=False, emergency=False, preserve_build=False):
        now = float(now)
        lamps = int(lamps) & 63
        desired = lamps | (64 if mobile else 0)
        if self.last_time is not None and now < self.last_time:
            # Monotonic reinitialization in tests or after a clock reset.
            self.__init__(self.profile)
        self.last_time = now
        if emergency:
            self.reset(now)
            return 0, False
        # A known upcoming drop is played like a prepared stage reveal:
        # fixtures already lit in the final buildup remain lit through the
        # drop, so a between-cue blank cannot extinguish them before the accent.
        if preserve_build:
            desired |= self.mask & 63
        self.last_requested = desired
        previous_mask = self.mask
        for i in range(self.CHANNELS):
            bit = 1 << i
            wants_on = bool(desired & bit)
            is_on = bool(self.mask & bit)
            min_on, min_off = self.limits(i)
            if is_on and not wants_on:
                if now - self.on_at[i] >= min_on:
                    self.mask &= ~bit
                    self.off_at[i] = now
            elif wants_on and not is_on:
                if now - self.off_at[i] >= min_off:
                    self.mask |= bit
                    self.on_at[i] = now
                else:
                    # No queue/replay: the score must still request it when
                    # the relay recovers. Never create a late flash after a cue.
                    self.blocked += 1
        if self.mask != previous_mask:
            self.changed_at = now
        return self.mask & 63, bool(self.mask & 64)

    @property
    def pending(self):
        return self.last_requested & ~self.mask
