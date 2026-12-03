"""check_particle_budget.py: the live particles of each scene."""
import contextlib
import io
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

import check_particle_budget as cpb  # noqa: E402


def effect(*emitters, tag="effect"):
    """One component. An emitter is (rate, life), and None is a value that the file does not set."""
    inner = "".join("<emitter guid=\"{X}\"><parameters>" + "".join(f'<parameter name="{n}" base="{v}" bias="3"/>' for n, v in zip(("emission_rate", "particle_life"), e) if v is not None)
                    + '<parameter name="emit_box_size" value="1, 2, 3"/></parameters></emitter>' for e in emitters)
    return f'<particle_system_instanced_component><{tag} base_effect="{{A}}"><emitter_overrides>{inner}</emitter_overrides></{tag}></particle_system_instanced_component>'


def entity(*components, name="x", attrs="", children=""):
    return f'<game_entity name="{name}" {attrs}><components>{"".join(components)}</components><children>{children}</children></game_entity>'


def place(prefab):
    return f'<game_entity name="p" prefab="{prefab}"/>'


def run(scenes, prefabs="", base_game="", args=(), folder="TAOM_Map"):
    """Build a small install, run the gate on it and give the exit code and the text."""
    with tempfile.TemporaryDirectory() as d:
        m = Path(d) / "Modules"
        for module, text in ((folder, prefabs), ("Native", base_game)):
            (m / module / "Prefabs").mkdir(parents=True)
            (m / module / "Prefabs/p.xml").write_text(f"<prefabs>{text}</prefabs>", encoding="utf-8")
        for name, text in scenes.items():
            (m / folder / "SceneObj" / name).mkdir(parents=True)
            (m / folder / "SceneObj" / name / "scene.xscene").write_text(f"<scene><entities>{text}</entities></scene>", encoding="utf-8")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = cpb.main(["--game-dir", d, *args])
    return code, out.getvalue()


class Budget(unittest.TestCase):
    def particles(self, scene, **kw):
        code, text = run({"s": scene}, **kw)
        self.assertEqual(0, code, text)
        return float(next(x for x in text.splitlines() if x.endswith("TAOM_Map/s")).split()[0].replace(",", ""))

    def test_rate_times_life_over_all_emitters_of_an_entity_and_its_children(self):
        self.assertEqual(530, self.particles(entity(effect((100, 5), (10, 2)), children=entity(effect((10, 1), tag="effect_ref")))))

    def test_two_effects_of_one_entity_both_count(self):
        self.assertEqual(30, self.particles(entity(effect((10, 1)), effect((10, 2)))))

    def test_a_comment_does_not_count(self):
        self.assertEqual(0, self.particles(f"<!--{entity(effect((100, 5)))}-->"))

    def test_an_emitter_without_a_number_of_its_own_is_named_and_not_counted(self):
        code, text = run({"s": entity(effect((100, None), (None, 5), (10, 1)))})
        self.assertEqual(0, code)
        self.assertIn("       10  TAOM_Map/s", text)
        self.assertIn("2 emitters in them take their rate or life from a package", text)

    def test_a_prefab_counts_for_each_place_and_in_any_case(self):
        self.assertEqual(1000, self.particles(place("Ash") + place("ash"), prefabs=entity(effect((100, 5)), name="aSh")))

    def test_an_opened_prefab_counts_only_what_it_holds(self):
        self.assertEqual(10, self.particles(entity(effect((10, 1)), attrs='old_prefab_name="ash"'), prefabs=entity(effect((100, 5)), name="ash")))

    def test_a_prefab_inside_a_prefab_counts_and_a_ring_ends(self):
        self.assertEqual(502, self.particles(place("sky"), prefabs=entity(effect((100, 5)), name="ash", children=place("sky")) + entity(effect((1, 2)), name="sky", children=place("ash"))))

    def test_the_base_game_s_prefabs_count_and_ours_win(self):
        torch = entity(effect((10, 1)), name="torch")
        self.assertEqual(10, self.particles(place("torch"), base_game=torch))
        self.assertEqual(20, self.particles(place("torch"), base_game=torch, prefabs=entity(effect((10, 2)), name="torch")))

    def test_the_limit_itself_passes_and_one_more_fails(self):
        self.assertEqual(0, run({"s": entity(effect((cpb.BUDGET, 1)))})[0])
        self.assertEqual(1, run({"s": entity(effect((cpb.BUDGET + 1, 1)))})[0])

    def test_the_old_ash_fails_and_the_new_one_passes(self):
        for life, code in ((100, 1), (30, 0)):
            self.assertEqual(code, run({"black_gates": place("lotr_falling_ashes")}, prefabs=entity(effect((1000, life)), name="lotr_falling_ashes"))[0])

    def test_every_scene_over_the_budget_is_named(self):
        big = entity(effect((cpb.BUDGET, 2)))
        code, text = run({"one": big, "two": big, "three": ""}, args=("--top", "1"))
        self.assertEqual(1, code)
        self.assertEqual(2, text.count("FAULT TAOM_Map/"))
        self.assertIn("3 scenes read, 2 over the budget", text)

    def test_what_cannot_be_read_is_not_a_pass(self):
        self.assertEqual(2, run({})[0])
        self.assertEqual(2, run({"s": ""}, folder="TAOM")[0])
        self.assertEqual(2, run({"s": "<broken"})[0])
        self.assertEqual(2, run({"s": ""}, prefabs="<broken")[0])
        self.assertEqual(2, run({"s": entity(effect(("many", 1)))})[0])


if __name__ == "__main__":
    unittest.main()
