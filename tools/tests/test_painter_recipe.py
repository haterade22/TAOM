"""Tests for the pure parts of tools/painter/painter_recipe.py: the name and parameter maps between an older
project's resources and the stock shelf, the reasons a layer is skipped, and the calibration."""
import os
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "painter"))
import painter_recipe as pr  # noqa: E402

SHELF = ["noise_grunge_map_004/grunge_map_004", "blur/blur", "noise_clouds_3/clouds_3", "mg_mask_editor/mg_mask_editor",
         "grunge_dust_spread/grunge_dust_spread", "grunge_scratches_rough/grunge_scratches_rough",
         "noise_cells_1/cells_1", "mg_dripping_rust/mg_dripping_rust"]


class StockNameTests(unittest.TestCase):
    def test_an_exact_name_is_kept(self):
        self.assertEqual(pr.stock_name("blur/blur", SHELF), "blur/blur")

    def test_a_ratio_variant_finds_the_plain_stock_resource(self):
        self.assertEqual(pr.stock_name("grunge_scratches_rough/ratio_grunge_scratches_rough", SHELF),
                         "grunge_scratches_rough/grunge_scratches_rough")

    def test_an_old_grunge_map_finds_its_noise_name(self):
        self.assertEqual(pr.stock_name("grunge_map_004/ratio_grunge_map_004", SHELF),
                         "noise_grunge_map_004/grunge_map_004")

    def test_an_old_noise_without_prefix_finds_its_noise_name(self):
        self.assertEqual(pr.stock_name("clouds_3/ratio_clouds_3", SHELF), "noise_clouds_3/clouds_3")

    def test_the_old_blur_filter_name_is_an_alias(self):
        self.assertEqual(pr.stock_name("fx_blur/blur", SHELF), "blur/blur")

    def test_a_resource_the_shelf_lacks_gives_none(self):
        self.assertIsNone(pr.stock_name("c233", SHELF))
        self.assertIsNone(pr.stock_name("mg_edge_wear/mg_edge_wear", SHELF))

    def test_a_name_that_only_starts_alike_does_not_match(self):
        self.assertIsNone(pr.stock_name("grunge_dust/grunge_dust", SHELF))

    def test_the_same_last_part_under_another_family_does_not_match(self):
        self.assertIsNone(pr.stock_name("mg_other/clouds_3", SHELF))
        self.assertIsNone(pr.stock_name("my_pack/blur", SHELF))


class MapParamsTests(unittest.TestCase):
    def test_letter_case_of_an_older_resource_is_mapped(self):
        keep, lost = pr.map_params({"balance": 0.5, "CONTRAST": 0.2}, {"Balance", "Contrast"})
        self.assertEqual(keep, {"Balance": 0.5, "Contrast": 0.2})
        self.assertEqual(lost, [])

    def test_a_parameter_the_stock_resource_lacks_is_reported_and_seeds_are_not(self):
        keep, lost = pr.map_params({"Balance": 0.5, "tile_ratio": 0, "$randomseed": 3}, {"Balance"})
        self.assertEqual(keep, {"Balance": 0.5})
        self.assertEqual(lost, ["tile_ratio"])

    def test_a_seed_the_stock_resource_has_is_kept(self):
        keep, _ = pr.map_params({"$randomseed": 3}, {"$randomseed"})
        self.assertEqual(keep, {"$randomseed": 3})

    def test_old_mask_editor_names_map_to_the_stock_mask_editor(self):
        have = {"texutre_invert", "curvature_opacity", "curvature_soft", "ao_invert", "ws_direction_topbottom_opacity",
                "texture_opacity", "position_opacity"}
        old = {"curv": 0.76, "Curvature_Soft": 0.83, "invert_ao": 1, "Object_Space_Direction_Top_To_Bottom": 1.0,
               "tex": 0.72, "Position_Gradient": 0.0, "t1_ratio": 1}
        keep, lost = pr.map_params(old, have)
        self.assertEqual(keep, {"curvature_opacity": 0.76, "curvature_soft": 0.83, "ao_invert": 1,
                                "ws_direction_topbottom_opacity": 1.0, "texture_opacity": 0.72, "position_opacity": 0.0})
        self.assertEqual(lost, ["t1_ratio"])

    def test_the_editor_map_is_not_applied_to_another_resource(self):
        keep, lost = pr.map_params({"tex": 0.5}, {"texture_opacity"})
        self.assertEqual(keep, {})
        self.assertEqual(lost, ["tex"])

    def test_a_colour_value_is_kept_and_text_is_dropped(self):
        keep, lost = pr.map_params({"color1": {"Color": [0.1, 0.2, 0.3]}, "label": "x"}, {"color1", "label"})
        self.assertEqual(keep, {"color1": {"Color": [0.1, 0.2, 0.3]}})
        self.assertEqual(lost, [])


def layer(**over):
    base = {"name": "wear", "visible": True, "channels": {"BaseColor": {"colour": [0.1, 0.1, 0.1]}},
            "mask": {"background": "Black", "effects": [{"kind": "generator", "resource": "mg_dripping_rust/mg_dripping_rust"}]},
            "content": []}
    base.update(over)
    return base


class SkipReasonTests(unittest.TestCase):
    def test_a_layer_of_stock_resources_is_built(self):
        self.assertIsNone(pr.skip_reason(layer(), SHELF))

    def test_a_hidden_layer_is_skipped(self):
        self.assertIn("hidden", pr.skip_reason(layer(visible=False), SHELF))

    def test_a_colour_selection_mask_is_skipped(self):
        lay = layer(mask={"background": "Black", "effects": [{"kind": "colour_selection"}]})
        self.assertIn("colour selection", pr.skip_reason(lay, SHELF))

    def test_a_black_mask_with_paint_only_is_skipped_and_a_white_one_is_not(self):
        self.assertIn("paint", pr.skip_reason(layer(mask={"background": "Black", "effects": []}), SHELF))
        self.assertIsNone(pr.skip_reason(layer(mask={"background": "White", "effects": []}), SHELF))

    def test_a_layer_with_no_mask_is_built(self):
        self.assertIsNone(pr.skip_reason(layer(mask=None), SHELF))

    def test_a_mask_resource_the_shelf_lacks_is_named(self):
        lay = layer(mask={"background": "Black", "effects": [{"kind": "fill", "resource": "c237"}]})
        self.assertIn("c237", pr.skip_reason(lay, SHELF))

    def test_a_channel_resource_the_shelf_lacks_is_named(self):
        lay = layer(channels={"BaseColor": {"resource": "my_material/my_material"}})
        self.assertIn("my_material", pr.skip_reason(lay, SHELF))

    def test_a_fill_that_reads_an_anchor_of_another_layer_is_skipped(self):
        lay = layer(mask={"background": "Black", "effects": [{"kind": "fill", "anchor": "edge dust"}]})
        self.assertIn("anchor", pr.skip_reason(lay, SHELF))

    def test_a_content_filter_the_shelf_lacks_is_named(self):
        lay = layer(content=[{"kind": "filter", "resource": "my_filter/my_filter"}])
        self.assertIn("my_filter", pr.skip_reason(lay, SHELF))

    def test_a_fill_effect_on_the_content_does_not_skip_the_layer(self):
        self.assertIsNone(pr.skip_reason(layer(content=[{"kind": "content_fill"}]), SHELF))

    def test_a_hidden_effect_does_not_block_the_layer(self):
        lay = layer(mask={"background": "Black", "effects": [
            {"kind": "fill", "resource": "c237", "visible": False},
            {"kind": "generator", "resource": "mg_dripping_rust/mg_dripping_rust"}]})
        self.assertIsNone(pr.skip_reason(lay, SHELF))


class AnchorBelowTests(unittest.TestCase):
    """rows are the effects of one mask, top first, as Painter lists them."""

    def test_the_nearest_visible_anchor_below_is_taken(self):
        rows = [{"kind": "generator"}, {"kind": "anchor", "name": "near", "visible": False},
                {"kind": "anchor", "name": "mid"}, {"kind": "fill"}, {"kind": "anchor", "name": "far"}]
        self.assertEqual(pr.anchor_below(rows, 0), "mid")

    def test_an_anchor_above_the_effect_is_not_taken(self):
        rows = [{"kind": "anchor", "name": "above"}, {"kind": "generator"}]
        self.assertIsNone(pr.anchor_below(rows, 1))


class CalibrationTests(unittest.TestCase):
    CAL = {"*/grunge_dust_spread": {"Balance": ["x", 0.5]}, "grunge/noise_cells_1": {"scale": 20}}

    def test_a_scale_for_every_layer_multiplies_the_value(self):
        got = pr.calibrated({"Balance": 0.56, "Contrast": 0.54}, "Grim & Dust", "grunge_dust_spread/grunge_dust_spread", self.CAL)
        self.assertAlmostEqual(got["Balance"], 0.28)
        self.assertEqual(got["Contrast"], 0.54)

    def test_a_value_for_one_layer_replaces_the_value_there_only(self):
        self.assertEqual(pr.calibrated({"scale": 37}, "grunge", "noise_cells_1/cells_1", self.CAL), {"scale": 20})
        self.assertEqual(pr.calibrated({"scale": 37}, "other", "noise_cells_1/cells_1", self.CAL), {"scale": 37})

    def test_a_scale_of_a_missing_parameter_changes_nothing(self):
        self.assertEqual(pr.calibrated({"Contrast": 0.5}, "x", "grunge_dust_spread/grunge_dust_spread", self.CAL),
                         {"Contrast": 0.5})

    def test_the_layer_key_acts_after_the_key_for_every_layer(self):
        cal = {"*/grunge_dust_spread": {"Balance": ["x", 0.5]}, "grunge/grunge_dust_spread": {"Balance": 0.3}}
        self.assertEqual(pr.calibrated({"Balance": 0.56}, "grunge", "grunge_dust_spread/grunge_dust_spread", cal),
                         {"Balance": 0.3})

    def test_a_list_that_is_not_a_scale_is_refused(self):
        with self.assertRaises(ValueError):
            pr.calibrated({"Balance": 0.56}, "x", "a/a", {"*/a": {"Balance": ["plus", 0.5]}})

    def test_the_key_uses_the_name_the_recipe_holds(self):
        cal = {"*/clouds_3": {"scale": 2}}
        self.assertEqual(pr.calibrated({"scale": 1}, "x", "clouds_3/ratio_clouds_3", cal), {"scale": 2})

    def test_the_input_is_not_changed(self):
        params = {"Balance": 0.56}
        pr.calibrated(params, "x", "grunge_dust_spread/grunge_dust_spread", self.CAL)
        self.assertEqual(params, {"Balance": 0.56})


if __name__ == "__main__":
    unittest.main()
