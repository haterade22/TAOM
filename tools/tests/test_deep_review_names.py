"""The names of the /deep-review lenses, in every place that holds them.

SKILL.md "Which lenses run" is the source. The lens files, the /improve review workflow and the yield report repeat the
names, and the scheduled refresh may edit only the first two.
"""
import re
import unittest
from pathlib import Path

from tools import analyze_reviews

ROOT = Path(__file__).resolve().parents[2]
REVIEW = ROOT / ".claude" / "skills" / "deep-review"


def table():
    """[(number or None, name, lens file)] of the table."""
    text = (REVIEW / "SKILL.md").read_text(encoding="utf-8")
    rows = re.findall(r"^\| (?:(\d) )?([^|`]+?) \| `lenses/([\w-]+\.md)` \|", text, re.M)
    return [(number or None, name, file) for number, name, file in rows]


class LensNameTests(unittest.TestCase):
    def test_the_table_names_every_lens_file(self):
        files = {p.name for p in (REVIEW / "lenses").glob("*.md")} - {"adversarial.md"}
        self.assertEqual({file for _, _, file in table()}, files)
        self.assertEqual(len(table()), 8)

    def test_the_lens_files_and_the_workflow_use_the_same_names(self):
        workflow = (ROOT / ".claude/skills/improve/workflows/review.js").read_text(encoding="utf-8")
        for number, name, file in table():
            with self.subTest(file=file):
                heading = (REVIEW / "lenses" / file).read_text(encoding="utf-8").splitlines()[0]
                label = f"Agent {number} {name}" if number else name
                self.assertIn(name.casefold().split(" & ")[0], heading.casefold())
                self.assertIn(f"['{label}', '{file}']", workflow)

    def test_the_yield_report_credits_every_name(self):
        credited = [tuple(analyze_reviews.clean_lenses(name)) for _, name, _ in table()]
        self.assertTrue(all(len(c) == 1 for c in credited), credited)
        self.assertEqual(len(set(credited)), len(credited), credited)


if __name__ == "__main__":
    unittest.main()
