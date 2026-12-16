"""Run against the installed wheel with python -I -m unittest discover -s tools/web/tests."""
from pathlib import Path
import unittest

from site_fixes_check import chapter_errors, preset_errors

WEB = Path(__file__).resolve().parents[1]
SOURCE = (WEB / "webgl_living.html").read_text(encoding="utf-8")
QUALITY = "[-1, 0, 1, 2, 3], opt.quality"


class MenuContract(unittest.TestCase):
    def test_real_menu(self):
        self.assertEqual(chapter_errors(SOURCE), [])
        self.assertEqual(preset_errors(SOURCE), [])

    def test_wrong_order_or_duplicate_fails(self):
        for bad in ("[-1, 1, 0, 2, 3]", "[-1, 0, 1, 1, 2, 3]"):
            with self.subTest(order=bad):
                self.assertTrue(preset_errors(SOURCE.replace(QUALITY, bad + ", opt.quality")))

    def test_cooling_depends_on_actual_tier(self):
        self.assertTrue(preset_errors(SOURCE.replace("T.coolLaptopLabel(opt, detected().tier)", "true")))

    def test_formatting_only_changes_do_not_break_the_gate(self):
        self.assertEqual(preset_errors(SOURCE.replace(QUALITY, "[-1,0, 1,\n 2,3], opt.quality")), [])
        changed = SOURCE.replace('id="chapter"', "id='chapter'").replace(
            'class="soon" aria-hidden="true"', 'aria-hidden="true" class="soon"')
        self.assertEqual(chapter_errors(changed), [])

    def test_loss_of_guidance_or_keyboard_access_fails(self):
        for before, after in [
            ('id="chapter"', 'id="chapter" disabled'),
            ('id="chapter"', 'id="chapter" tabindex="-1"'),
            ('id="chapter"', 'id="other"'),
            ('aria-label="Story Chapters, in production"', 'aria-label="Story"'),
            ('data-note="Explore Wander now."', 'data-note=""'),
            (">In production</span>", ">Soon</span>"),
            ('class="soon" aria-hidden="true"', 'class="soon" hidden'),
            ('aria-disabled="true"', 'aria-disabled="false"'),
            ('>Story Chapters</span>', '>Chapter</span>'),
        ]:
            with self.subTest(change=after):
                self.assertIn(before, SOURCE)
                self.assertTrue(chapter_errors(SOURCE.replace(before, after)))

    def test_no_comment_overrides(self):
        import tokenize

        for file in WEB.rglob("*.py"):
            if "node_modules" in file.parts or not file.is_file():
                continue
            with file.open("rb") as lines:
                for token in tokenize.tokenize(lines.readline):
                    if token.type == tokenize.COMMENT:
                        self.assertNotRegex(
                            token.string.lower(), r"\b(noqa|nosec|ruff:|pylint:\s*disable|type:\s*ignore)\b",
                            f"{file.name} line {token.start[0]}")
