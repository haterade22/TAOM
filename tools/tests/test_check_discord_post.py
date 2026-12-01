#!/usr/bin/env python
"""Unit tests for the Discord player post gate (tools/check_discord_post.py).

Run:  python tools/tests/test_check_discord_post.py
  or:  python -m unittest discover -s tools/tests -t .

Pure stdlib. Each rule is shown firing on a fixture and staying quiet on its allowed form.
"""
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import check_discord_post as cdp  # noqa: E402

TOOL = Path(__file__).resolve().parent.parent / "check_discord_post.py"
EM = "\u2014"

GOOD = """# TAOM progress report

Ten days of work.

**The short version**
\U0001F3F0 Out now: defend Minas Tirith
\U0001F9CC Next build: trolls fight like trolls
\U0001F40F Out now: war chariots for Erebor

## Out now in v2.0.43
- Minas Tirith is the second fortress.

======== MESSAGE 2 of 2 ========

## Coming in the next build
- Hill trolls have their own animations.

**Your turn**
Which feature do you want to try first?

## Sources (not for Discord)

git log v2.0.43..HEAD, 119 commits (#1649). MCM names came from the commit bodies.
"""


def rules(text, **kwargs):
    return [rule for _, _, rule, _ in cdp.check_post(text, **kwargs)]


class SplitTests(unittest.TestCase):
    def test_separator_lines_split_the_post_and_are_not_counted(self):
        messages = cdp.split_messages(GOOD)
        self.assertEqual(len(messages), 2)
        self.assertTrue(messages[0].text.startswith("# TAOM progress report"))
        self.assertNotIn("MESSAGE", messages[0].text + messages[1].text)

    def test_the_sources_section_is_not_part_of_the_post(self):
        self.assertNotIn("git log", cdp.split_messages(GOOD)[1].text)

    def test_an_end_line_and_a_backlinks_block_end_the_post(self):
        for tail in ("======== END ========\nnotes #123\n", "<!-- backlinks-start x -->\n#123\n"):
            text = GOOD.split("## Sources")[0] + tail
            self.assertNotIn("#123", cdp.split_messages(text)[-1].text)

    def test_a_leading_message_1_separator_gives_no_empty_message(self):
        text = "notes for the poster\n\n======== MESSAGE 1 of 2 ========\n" + GOOD
        self.assertEqual(len(cdp.split_messages(text)), 2)

    def test_length_is_counted_in_utf16_units(self):
        self.assertEqual(cdp.discord_length("a\U0001F3F0"), 3)


class CleanPostTests(unittest.TestCase):
    def test_the_good_post_has_no_finding(self):
        self.assertEqual(rules(GOOD), [])


class RuleTests(unittest.TestCase):
    def test_a_file_with_no_message_text_is_a_finding_not_a_pass(self):
        for text in ("", "\n\n", "## Sources (not for Discord)\nnotes\n"):
            with self.subTest(text=text):
                self.assertEqual(rules(text), ["empty"])

    def test_a_message_over_the_limit_is_flagged(self):
        self.assertEqual(rules(GOOD, limit=200).count("length"), 1)

    def test_too_many_messages_are_flagged(self):
        self.assertIn("message-count", rules(GOOD, max_messages=1))

    def test_a_missing_short_version_block_is_flagged(self):
        self.assertIn("short-version", rules(GOOD.replace("**The short version**", "**Highlights**")))

    def test_a_short_version_after_the_first_section_is_flagged(self):
        moved = GOOD.replace("**The short version**\n", "").replace(
            "- Minas Tirith is the second fortress.", "**The short version**\n- Minas Tirith.")
        self.assertIn("short-version", rules(moved))

    def test_a_short_version_with_under_three_or_over_six_lines_is_flagged(self):
        last = "\U0001F40F Out now: war chariots for Erebor\n"
        extra = "Out now: a\nOut now: b\nOut now: c\n"
        self.assertIn("short-version", rules(GOOD.replace(last, "")))
        self.assertIn("short-version", rules(GOOD.replace(last, extra + "Out now: d\nOut now: e\n")))
        self.assertEqual(rules(GOOD.replace(last, extra + last)), [], "six lines pass")

    def test_a_heading_ends_the_short_version_block(self):
        glued = GOOD.replace("\U0001F40F Out now: war chariots for Erebor\n\n## Out now", "## Out now")
        self.assertIn("short-version", rules(glued))

    def test_a_post_with_a_coming_part_marks_each_short_version_line(self):
        unmarked = GOOD.replace("Next build: trolls fight", "Trolls fight")
        self.assertIn("short-version-part", rules(unmarked))

    def test_a_post_with_no_coming_part_needs_no_marks(self):
        release = GOOD.replace("## Coming in the next build", "## Fixed").replace(
            "Next build: trolls", "Trolls").replace("Out now: ", "")
        self.assertEqual(rules(release), [])

    def test_a_question_in_an_earlier_paragraph_does_not_close_the_post(self):
        for gap in ("\n\n", "\n \n"):
            with self.subTest(gap=gap):
                text = GOOD.replace("try first?\n", "try first?" + gap + "Thanks for reading.\n")
                findings = [f for f in cdp.check_post(text) if f[2] == "closing-ask"]
                self.assertEqual(len(findings), 1)
                self.assertIn("Thanks for reading.", text.splitlines()[findings[0][1] - 1])

    def test_a_question_on_an_earlier_line_of_the_last_paragraph_closes_the_post(self):
        text = GOOD.replace("try first?\n", "try first?\nPost bugs in the bug channel.\n")
        self.assertEqual(rules(text), [])

    def test_a_question_mark_in_a_link_or_a_spoiler_does_not_close_the_post(self):
        for ending in ("Download: https://example.com/mods/1?tab=files", "Tell us below. ||Was it Minas Tirith?||"):
            with self.subTest(ending=ending):
                text = GOOD.replace("Which feature do you want to try first?", ending)
                self.assertIn("closing-ask", rules(text))

    def test_a_message_at_the_limit_passes_and_one_over_fails(self):
        size = max(cdp.discord_length(m.text) for m in cdp.split_messages(GOOD))
        self.assertEqual(rules(GOOD, limit=size), [])
        self.assertEqual(rules(GOOD, limit=size - 1), ["length"])

    def test_a_spotlight_heading_ends_the_short_version_block(self):
        glued = GOOD.replace("\U0001F40F Out now: war chariots for Erebor\n\n## Out now", "### Spotlight\n\n## Out now")
        self.assertIn("short-version", rules(glued))

    def test_a_hash_keycap_line_is_not_a_heading(self):
        keycap = GOOD.replace("\U0001F40F Out now: war", "#\ufe0f\u20e3 Out now: war")
        self.assertEqual(rules(keycap), [])

    def test_the_next_build_heading_alone_asks_for_marks_in_a_one_message_post(self):
        one = GOOD.replace("======== MESSAGE 2 of 2 ========\n", "").replace(
            "## Coming in the next build", "## Next build").replace("Next build: trolls fight", "Trolls fight")
        self.assertIn("short-version-part", rules(one))

    def test_a_heading_about_a_coming_that_is_no_part_asks_for_no_marks(self):
        release = GOOD.replace("## Coming in the next build", "## The coming of the Rohirrim").replace(
            "Next build: trolls", "Trolls").replace("Out now: ", "")
        self.assertEqual(rules(release), [])

    def test_the_message_count_finding_points_at_the_first_extra_message(self):
        (message, line, rule, _), = [f for f in cdp.check_post(GOOD, max_messages=1) if f[2] == "message-count"]
        self.assertEqual(message, 2)
        self.assertIn("## Coming", GOOD.splitlines()[line - 1])

    def test_an_emoji_counts_two_toward_the_limit(self):
        castle = "\U0001F3F0"
        text = GOOD.replace("Ten days of work.", castle * 2000)
        self.assertIn("length", rules(text, limit=3999 + cdp.discord_length(cdp.split_messages(GOOD)[0].text)
                                      - len("Ten days of work.")))

    def test_notes_and_sources_are_not_checked(self):
        text = f"note {EM} E:/repos #1234 MCM\n\n======== MESSAGE 1 of 2 ========\n" + GOOD + f"\n{EM} E:/x\n"
        self.assertEqual(rules(text), [])

    def test_a_post_that_does_not_end_on_a_question_is_flagged(self):
        self.assertIn("closing-ask", rules(GOOD.replace("try first?", "try first.")))

    def test_an_issue_number_is_flagged(self):
        self.assertIn("issue-number", rules(GOOD.replace("second fortress.", "second fortress. (#1079)")))
        self.assertIn("issue-number", rules(GOOD.replace("second fortress.", "second fortress. (#527)")))

    def test_a_version_or_a_rank_is_not_an_issue_number(self):
        self.assertEqual(rules(GOOD.replace("second fortress.", "second fortress, wave #1.")), [])

    def test_developer_words_are_flagged(self):
        for word in ("MCM", "the mcm menu", "vanilla", "the daily tick", "each tick", "2,040 agents", "the agent limit",
                     "486 commits", "a commit message", "a PR", "PRs", "a pull request", "shaders",
                     "the navmesh", "prefabs", "a Harmony patch", "a CTD", "a null culture", "the repo",
                     "the repository", "a changeset", "a refactor", "the XML", "a DLL", "DLLs"):
            with self.subTest(word=word):
                self.assertIn("dev-word", rules(GOOD.replace("second fortress.", f"second fortress, {word}.")))

    def test_player_prose_that_holds_a_developer_word_passes(self):
        for word in ("a ticket", "reagents", "committed to the war", "PRE-order", "repose", "nullify",
                     "Saruman's agents watch the Gap", "Gondor commits its knights",
                     "Harmony between elves and dwarves", "nobody has held the Hornburg this long",
                     "a people you have not played before", "tick the box to turn it on",
                     "morale ticks down when the general falls", "the 3 agents of Saruman hiding in Bree",
                     "a null result for the orcs", "no one has seen Gollum since the Dead Marshes",
                     "the orc advance wasn't checked until the Hornburg",
                     "the dwarves have not checked their march", "__bold__ and _slanted words_ here"):
            with self.subTest(word=word):
                self.assertEqual(rules(GOOD.replace("second fortress.", f"second fortress, {word}.")), [])

    def test_a_raw_id_is_flagged(self):
        self.assertIn("raw-id", rules(GOOD.replace("second fortress.", "second fortress, castle_K4.")))

    def test_module_folder_names_and_discord_markup_are_not_ids_or_issues(self):
        for text in ("TAOM_Map and LOTRLOME_Armory", ":crossed_swords:", "<#123456789012345678>",
                     "<:taom_ring:123456789012345678>", "the top #10 of the leaderboard"):
            with self.subTest(text=text):
                self.assertEqual(rules(GOOD.replace("second fortress.", f"second fortress, {text}.")), [])

    def test_an_issue_named_in_words_is_flagged(self):
        for text in ("(issue 1079)", "see https://github.com/x/TAOM/issues/1079", "https://github.com/x/y/pull/88",
                     "thanks for PR1325", "PR #1325", "issue #7"):
            with self.subTest(text=text):
                self.assertIn("issue-number", rules(GOOD.replace("second fortress.", f"second fortress, {text}.")))

    def test_a_commit_hash_is_a_raw_id(self):
        self.assertIn("raw-id", rules(GOOD.replace("second fortress.", "second fortress, fixed in 7842c14a6.")))
        self.assertEqual(rules(GOOD.replace("second fortress.", "second fortress, 1234567 gold and a facade.")), [])

    def test_tester_text_is_flagged(self):
        for phrase in ("Nobody has played this yet.", "No one has played this yet.", "Not tested in game.",
                       "Not yet checked in game.", "This has not been tested in game.", "Hasn't been tested.",
                       "Untested so far.", "We haven't played this in game yet.", "Not played in a campaign.",
                       "Not tried in game yet.", "We have not run it in game.", "UNVERIFIED in game.",
                       "In-game check owed.", "Still needs a play test."):
            with self.subTest(phrase=phrase):
                self.assertIn("tester-text", rules(GOOD.replace("second fortress.", phrase)))

    def test_public_text_rules_apply(self):
        self.assertIn("em-dash", rules(GOOD.replace("second fortress.", f"second {EM} fortress.")))
        self.assertIn("local-path", rules(GOOD.replace("second fortress.", "second fortress, E:/repos.")))

    def test_a_finding_names_its_message_and_file_line(self):
        text = GOOD.replace("own animations.", "own animations (#421).")
        (message, line, rule, _), = cdp.check_post(text)
        self.assertEqual((message, rule), (2, "issue-number"))
        self.assertIn("#421", text.splitlines()[line - 1])


class CliTests(unittest.TestCase):
    def run_tool(self, text, *args):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "post.md"
            path.write_text(text, encoding="utf-8")
            return subprocess.run([sys.executable, str(TOOL), str(path), *args],
                                  capture_output=True, text=True, encoding="utf-8")

    def test_a_clean_post_exits_0_and_prints_each_message_length(self):
        result = self.run_tool(GOOD)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("message 1 of 2:", result.stdout)
        self.assertIn("of 4000 characters", result.stdout)

    def test_a_finding_exits_1_with_file_line_rule(self):
        result = self.run_tool(GOOD.replace("second fortress.", "second fortress (MCM)."))
        self.assertEqual(result.returncode, 1)
        self.assertRegex(result.stdout, r"post\.md:\d+: dev-word: ")

    def test_the_limit_flag_sets_the_message_limit(self):
        self.assertEqual(self.run_tool(GOOD, "--limit", "200").returncode, 1)

    def test_a_file_with_a_bom_and_poster_notes_is_read(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "post.md"
            path.write_bytes(b"\xef\xbb\xbf" + ("notes MCM #1234\n======== MESSAGE 1 of 2 ========\n" + GOOD)
                             .replace("\n", "\r\n").encode("utf-8"))
            result = subprocess.run([sys.executable, str(TOOL), str(path)],
                                    capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("message 2 of 2:", result.stdout)

    def test_a_missing_file_exits_2(self):
        result = subprocess.run([sys.executable, str(TOOL), "no_such_post.md"],
                                capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(result.returncode, 2)


if __name__ == "__main__":
    unittest.main()
