"""Static contracts for the arrival stinger and the lazy opening film."""
from pathlib import Path
import unittest

WEB = Path(__file__).resolve().parents[1]
SOURCE = (WEB / "webgl_living.html").read_text(encoding="utf-8")
FILM = (WEB / "film.js").read_text(encoding="utf-8")
SITE = (WEB / "webgl_site.py").read_text(encoding="utf-8")


class IntroContract(unittest.TestCase):
    def test_arrival_policy_is_typed_and_cooldown_driven(self):
        self.assertIn("// @ts-check", FILM)
        self.assertIn('ochrebound_teaser_last_seen_v1', FILM)
        self.assertIn("COOLDOWN_MS = 14 * 24 * 60 * 60 * 1000", FILM)
        self.assertIn("force", FILM)

    def test_shell_separates_stinger_from_lazy_film(self):
        self.assertIn("/*STINGER*/null", SOURCE)
        self.assertIn("/*FILM_JS*/", SOURCE)
        self.assertIn('id="film-close"', SOURCE)
        self.assertIn('id="stinger"', SOURCE)
        self.assertIn('id="vid" playsinline preload="none"', SOURCE)
        self.assertIn("INTRO.shouldPlayArrival({ available: !!STINGER", SOURCE)
        self.assertIn("stingerMuted", SOURCE)
        self.assertIn("filmAwaitingSound", SOURCE)
        self.assertIn('id="film-sound"', SOURCE)
        self.assertIn("await-sound", SOURCE)
        self.assertIn("Sound On", SOURCE)
        self.assertNotIn("function teaser()", SOURCE)
        self.assertNotIn("presenting()", SOURCE)
        self.assertIn("Play the opening film over the title when it opens.", SOURCE)

    def test_arrival_record_is_written_on_finish_or_skip(self):
        start = SOURCE.index("function finishStinger(")
        end = SOURCE.index("function startArrivalStinger(", start)
        self.assertIn("INTRO.markSeen()", SOURCE[start:end])

    def test_packager_carries_the_stinger_under_its_budget(self):
        self.assertIn('"--teaser"', SITE)
        self.assertIn("stinger_meta(out, Path(a.teaser))", SITE)
        self.assertIn("over its 5 MB budget", SITE)
        self.assertIn('tpl.replace("/*FILM_JS*/"', SITE)
        self.assertIn('replace("/*STINGER*/null"', SITE)
