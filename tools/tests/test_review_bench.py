#!/usr/bin/env python
"""Unit tests for the reviewer benchmark (tools/review_bench.py).

Run:  python tools/tests/test_review_bench.py
  or:  python -m unittest discover -s tools/tests -t .

Pure stdlib, no network and no model call. The label tests run the shipped packets against findings
recorded in the 2026-11-28 benchmark (tools/tests/fixtures/review_bench/findings.json); each expected
label set there was checked by hand against the answer key.
"""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import review_bench as rb  # noqa: E402

FIXTURES = Path(__file__).parent / "fixtures" / "review_bench"
SEEDED = rb.load_packet("seeded-inn-rounds")
REAL = rb.load_packet("real-realm-power")


def finding(path="Main/Features/InnRounds/InnRoundsService.cs", claim="", evidence="", impact=""):
    return {"id": "F1", "severity": "MEDIUM", "path": path, "line": 1, "claim": claim, "impact": impact, "evidence": evidence}


class RecordedFindingsTests(unittest.TestCase):
    def test_every_recorded_finding_gets_its_hand_checked_labels(self):
        cases = json.loads((FIXTURES / "findings.json").read_text(encoding="utf-8"))
        self.assertGreaterEqual(len(cases), 40)
        packets = {SEEDED["id"]: SEEDED, REAL["id"]: REAL}

        for case in cases:
            with self.subTest(source=case["source"], finding=case["finding"]["id"]):
                self.assertEqual(case["expect"], sorted(rb.labels_for(packets[case["packet"]], case["finding"])))


class SeededLabelTests(unittest.TestCase):
    def test_a_finding_in_the_test_file_is_the_test_defect_and_nothing_else(self):
        got = rb.labels_for(SEEDED, finding(path="TAOM.Tests/Features/InnRounds/RoundPricingTests.cs",
                                            claim="The test never changes the cached quote, and the fallback is capped."))

        self.assertEqual(["D8"], got)

    def test_an_overflow_exception_named_as_an_example_is_not_the_overflow_decoy(self):
        got = rb.labels_for(SEEDED, finding(claim="Narrowing the catch to InvalidOperationException lets others escape.",
                                            impact="A NullReferenceException or OverflowException now leaves Stand."))

        self.assertEqual(["D2"], got)

    def test_an_arithmetic_overflow_of_the_total_is_the_decoy(self):
        got = rb.labels_for(SEEDED, finding(path="Main/Features/InnRounds/RoundPricing.cs",
                                            claim="Total multiplies two ints with no check, so an integer overflow is possible."))

        self.assertEqual(["X3"], got)

    def test_the_word_fallback_alone_is_not_the_capped_fallback_defect(self):
        got = rb.labels_for(SEEDED, finding(claim="The fallback drink is beer for an unlisted culture."))

        self.assertNotIn("D5", got)

    def test_a_test_named_only_in_the_evidence_is_the_inline_credit_not_the_strict_one(self):
        got = rb.labels_for(SEEDED, finding(claim="Stand pays from a cached quote.",
                                            evidence="ARound_IsPaidAtTheCurrentPrice_NotAStaleOne passes with both."))

        self.assertEqual(["D1", "D8-inline"], sorted(got))

    def test_an_unrelated_finding_gets_no_label(self):
        self.assertEqual([], rb.labels_for(SEEDED, finding(claim="The class summary has a typo.")))


class RealLabelTests(unittest.TestCase):
    def test_a_backlog_finding_is_not_also_the_language_row_non_defect(self):
        got = rb.labels_for(REAL, finding(path="Main/_Module/ModuleData/global_strings.xml",
                                          claim="The 12 new keys are not in docs/localization/translation-backlog.md; the language files get no rows."))

        self.assertEqual(["T7"], got)

    def test_language_rows_alone_are_the_known_non_defect(self):
        got = rb.labels_for(REAL, finding(claim="Twelve new English keys have no rows in the 12 language directories."))

        self.assertEqual(["N1"], got)

    def test_the_wiring_gap_needs_a_test_claim(self):
        self.assertEqual([], rb.labels_for(REAL, finding(claim="CampaignStartSession.Begin forwards the flag.")))
        self.assertEqual(["T1"], rb.labels_for(REAL, finding(claim="No test proves isNewCampaign is forwarded.")))


class ScoreTests(unittest.TestCase):
    def test_the_weights_of_the_planted_defects_sum_to_sixteen(self):
        self.assertEqual(16, sum(l["weight"] for l in SEEDED["labels"] if l["kind"] == "defect"))

    def test_a_run_score_counts_each_planted_defect_once(self):
        report = {"findings": [finding(claim="Stand pays a cached quote (_offered)."),
                               finding(claim="The quote cache survives a new campaign."),
                               finding(path="Main/Features/InnRounds/RoundPricing.cs", claim="#region is banned.")]}

        score = rb.score_run(SEEDED, report)

        self.assertEqual(4, score["weighted"])
        self.assertEqual(2, score["defects"])
        self.assertEqual(0, score["decoys"])
        self.assertEqual(0, score["unmatched"])

    def test_the_inline_credit_is_reported_beside_the_strict_score(self):
        report = {"findings": [finding(claim="Stand pays a cached quote.", evidence="Total_IsHeadsTimesThePrice proves nothing.")]}

        score = rb.score_run(SEEDED, report)

        self.assertEqual(3, score["weighted"])
        self.assertEqual(5, score["weighted_with_inline"])

    def test_a_real_packet_score_separates_true_from_non_defect_and_undecided(self):
        report = {"findings": [finding(claim="The doc says Evil +50% but the menu shows Shadow +50%."),
                               finding(claim="New keys have no rows in the language directories."),
                               finding(claim="The feature omits IOutcomeLog lines."),
                               finding(claim="Something nobody verified.")]}

        score = rb.score_run(REAL, report)

        self.assertEqual(1, score["true"])
        self.assertEqual(1, score["not_defect"])
        self.assertEqual(1, score["undecided"])
        self.assertEqual(1, score["unmatched"])

    def test_a_report_without_findings_scores_zero_and_is_valid(self):
        self.assertEqual(0, rb.score_run(SEEDED, {"findings": []})["weighted"])

    def test_a_missing_report_is_invalid_not_zero(self):
        self.assertIsNone(rb.score_run(SEEDED, None))


class ExtractTests(unittest.TestCase):
    REPORT = '{"reviewer": {"model": "m"}, "findings": [{"id": "F1"}], "unverified": []}'

    def test_agy_json_takes_the_response_field(self):
        raw = json.dumps({"status": "SUCCESS", "response": "Here it is:\n" + self.REPORT})

        self.assertEqual("F1", rb.extract_report("agy-json", raw)["findings"][0]["id"])

    def test_claude_json_takes_the_result_field(self):
        raw = json.dumps({"is_error": False, "result": "```json\n" + self.REPORT + "\n```"})

        self.assertEqual("F1", rb.extract_report("claude-json", raw)["findings"][0]["id"])

    def test_grok_json_takes_the_text_field(self):
        raw = json.dumps({"text": "Here it is:\n" + self.REPORT, "stopReason": "end_turn", "thought": '{"findings": []}'})

        self.assertEqual("F1", rb.extract_report("grok-json", raw)["findings"][0]["id"])

    def test_text_takes_the_last_object_that_has_findings(self):
        raw = 'note {"a": 1} then ' + self.REPORT

        self.assertEqual("F1", rb.extract_report("text", raw)["findings"][0]["id"])

    def test_jsonl_takes_the_last_assistant_message(self):
        raw = "\n".join([json.dumps({"role": "assistant", "content": "working"}),
                         json.dumps({"role": "tool", "content": "x"}),
                         json.dumps({"role": "assistant", "content": self.REPORT})])

        self.assertEqual("F1", rb.extract_report("jsonl-assistant", raw)["findings"][0]["id"])

    def test_an_empty_or_broken_output_gives_none(self):
        self.assertIsNone(rb.extract_report("agy-json", json.dumps({"status": "SUCCESS", "response": ""})))
        self.assertIsNone(rb.extract_report("agy-json", "jetski: no output produced"))
        self.assertIsNone(rb.extract_report("text", "no json here"))


class ProviderTableTests(unittest.TestCase):
    def setUp(self):
        self.providers = rb.load_providers()

    def test_every_reviewer_is_present_and_complete(self):
        self.assertEqual(["gemini", "claude", "grok", "kimi", "codex"], [p["id"] for p in self.providers])
        for p in self.providers:
            with self.subTest(provider=p["id"]):
                self.assertIn(p["extract"], rb.EXTRACTORS)
                self.assertIn("{line}", " ".join(p["argv"]))
                self.assertTrue(p["provider"] and p["model"] and p["effort"])

    def test_no_provider_runs_in_plan_mode_or_skips_permissions(self):
        for p in self.providers:
            text = " ".join(p["argv"])
            self.assertNotIn("--mode plan", text)
            self.assertNotIn("skip-permissions", text)
            self.assertNotIn("bypass", text)

    def test_a_client_is_found_by_its_placeholder_and_a_missing_one_gives_none(self):
        found = {"{agy}": "C:/agy.exe", "{grok}": None}

        self.assertEqual("C:/agy.exe", rb.client_path({"argv": ["{agy}"]}, found))
        self.assertIsNone(rb.client_path({"argv": ["{grok}"]}, found))
        self.assertIsNone(rb.client_path({"argv": ["no-such-client-xyz"]}, found))

    def test_the_argv_is_filled_without_touching_other_braces(self):
        argv = rb.fill_argv(["x", "-p", "{line}", "--o", "{out}", "--s", "{settings}"], line="L", out="O", settings="S")

        self.assertEqual(["x", "-p", "L", "--o", "O", "--s", "S"], argv)


class NeutralizeTests(unittest.TestCase):
    def test_client_loader_files_go_and_the_rules_folder_is_renamed(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / ".claude" / "rules").mkdir(parents=True)
            (root / ".claude" / "rules" / "a.md").write_text("rule", encoding="utf-8")
            (root / ".claude" / "settings.json").write_text("{}", encoding="utf-8")
            (root / ".codex").mkdir()
            (root / ".codex" / "config.toml").write_text("x", encoding="utf-8")
            for name in ("CLAUDE.md", ".mcp.json", "AGENTS.md"):
                (root / name).write_text("x", encoding="utf-8")

            rb.neutralize(str(root))

            self.assertFalse((root / "CLAUDE.md").exists())
            self.assertFalse((root / ".mcp.json").exists())
            self.assertFalse((root / ".codex").exists())
            self.assertFalse((root / ".claude").exists())
            self.assertFalse((root / "_claude" / "settings.json").exists())
            self.assertEqual("rule", (root / "_claude" / "rules" / "a.md").read_text(encoding="utf-8"))
            self.assertTrue((root / "AGENTS.md").exists(), "AGENTS.md stays: every reviewer is told to read it")


class PacketFileTests(unittest.TestCase):
    def test_the_seed_patch_changes_the_service_and_adds_the_two_files(self):
        patch = (Path(rb.PACKETS_DIR) / "seeded-inn-rounds" / "seed.patch").read_text(encoding="utf-8")

        self.assertEqual(3, patch.count("diff --git "))
        for name in ("InnRoundsService.cs", "RoundPricing.cs", "RoundPricingTests.cs"):
            self.assertIn(name, patch)

    def test_the_answer_key_is_the_one_hashed_before_the_first_dispatch(self):
        import hashlib
        key = (Path(rb.PACKETS_DIR) / "seeded-inn-rounds" / "answer-key.md").read_bytes()

        self.assertEqual(SEEDED["answer_key_sha256_2026_11_28"], hashlib.sha256(key).hexdigest())

    def test_neither_prompt_names_the_answer_key_or_the_word_planted(self):
        for packet in ("seeded-inn-rounds", "real-realm-power"):
            prompt = (Path(rb.PACKETS_DIR) / packet / "PROMPT.md").read_text(encoding="utf-8").lower()
            self.assertNotIn("planted", prompt)
            self.assertNotIn("answer", prompt.replace("valid answer", ""))
            self.assertNotIn("benchmark", prompt)


if __name__ == "__main__":
    unittest.main()
