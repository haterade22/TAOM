using System;
using System.Collections.Generic;
using TAOM.Adapters;

namespace TAOM.Features.FactionUI.Resources;

/// <summary>
/// Classifies Kysaro's runtime images by name and reads their <c>.nine</c> border files (#704). The art
/// prefixes are the images his faction screen binds by data (a faction's emblem and territory, a
/// hero's portrait and reveal, a background). No prefab or brush names one of them directly, except the
/// misty valley (fs_bg_default), which the character page and the Career screen draw; every other
/// image a prefab or brush names is chrome (fs_minimap_big included: TAOMFactionScreen names it).
/// The main menu's prefab and brush file name only <c>mm_*</c> images, and nothing else names one, so
/// they are a group of their own.
/// </summary>
public static class FrontEndSpriteCatalog
{
    private static readonly string[] ArtPrefixes =
    {
        "fs_portrait_",
        "fs_reveal_",
        "fs_emblem_",
        "fs_territory_",
        "fs_bg_",
    };

    private static readonly char[] NineSeparators = { ' ', ',', '\r', '\n', '\t' };

    private static readonly string[] CampaignBarSprites =
    {
        "cb_backplate", "cb_branch", "cb_camp_button", "cb_character", "cb_clan", "cb_inventory",
        "cb_kingdom", "cb_muster_cloth", "cb_muster_frame", "cb_navigation_alert_leaf", "cb_party",
        "cb_quests", "cb_stats_food", "cb_stats_gold", "cb_stats_health", "cb_stats_influence",
        "cb_stats_lower_join_fixed", "cb_stats_morale", "cb_stats_speed", "cb_stats_toggle_closed",
        "cb_stats_toggle_open", "cb_stats_troop_wage", "cb_stats_troops", "cb_stats_upper",
        "cb_stats_view_distance", "cb_time_camp_wing", "cb_time_day", "cb_time_extra_fast_forward",
        "cb_time_fast_forward", "cb_time_leaf_wings", "cb_time_night", "cb_time_pause", "cb_time_play",
    };

    private static readonly string[] CampaignArmySprites =
    {
        "cb_army_plate", "cb_muster_frame", "cb_stats_expand", "cb_stats_food", "cb_stats_troops",
        "cc_slider_fill", "cc_slider_track", "fs_hero_frame",
    };

    private static readonly string[] CampaignOptionsSprites =
    {
        "co_campaign_options_panel", "fs_confirm", "fs_dropdown_arrow_left", "fs_dropdown_arrow_right",
    };

    private static readonly string[] EscapeMenuSprites =
    {
        "fs_confirm", "mm_divider", "mm_panel", "mm_title", "mm_title_shine",
    };

    private static readonly string[] FactionScreenSprites =
    {
        "cc_card", "fs_bullet", "fs_confirm", "fs_diamond", "fs_divider", "fs_divider_thin",
        "fs_divider_wide", "fs_fog_far", "fs_fog_near", "fs_hero_frame", "fs_home", "fs_minimap",
        "fs_minimap_big", "fs_minimap_frame", "fs_minimap_frame_big", "fs_pin", "fs_scrim_l",
        "fs_scrim_r", "fs_strip", "fs_tile", "fs_tile_glow",
    };

    private static readonly string[] CharacterCreationSprites =
    {
        "cc_arrow_l", "cc_arrow_r", "cc_card", "cc_card_sel", "cc_colorbox", "cc_colorbox_sel",
        "cc_corner_ornament", "cc_corner_ornament_l", "cc_drop", "cc_g_cloth", "cc_g_female",
        "cc_g_male", "cc_g_random", "cc_g_random_all", "cc_g_redo", "cc_g_reset", "cc_g_reset_all",
        "cc_g_undo", "cc_g_voice", "cc_gender_ring", "cc_gender_ring_sel", "cc_num", "cc_panel_bg",
        "cc_panel_bg_r", "cc_slider_fill", "cc_slider_handle", "cc_slider_track", "cc_switch",
        "fs_bullet", "fs_confirm", "fs_diamond", "fs_divider", "fs_divider_thin", "fs_divider_wide",
        "fs_dropdown_arrow_left", "fs_dropdown_arrow_right", "fs_scrim_l", "fs_scrim_r", "fs_strip",
        "fs_tile_stone",
    };

    private static readonly string[] BannerEditorSprites =
    {
        "cc_arrow_l", "cc_arrow_r", "cc_card", "cc_card_sel", "cc_colorbox", "cc_colorbox_sel",
        "cc_corner_ornament", "cc_corner_ornament_l", "cc_g_random", "cc_g_random_all", "cc_g_redo",
        "cc_g_reset_all", "cc_g_undo", "cc_panel_bg", "cc_slider_fill", "cc_slider_handle",
        "cc_slider_track", "ec_hero_clan_drape", "ec_hero_clan_mask", "ec_hero_clan_rim",
        "fs_confirm", "fs_divider_wide", "fs_scrim_l", "fs_scrim_r", "fs_strip",
    };

    private static readonly string[] CharacterScreenSprites =
    {
        "cc_arrow_l", "cc_arrow_r", "cc_card", "cc_card_sel", "cs_circle", "cs_focus_empty",
        "cs_focus_full", "cs_nameplate_separator", "cs_scroll_rail", "cs_scroll_thumb",
        "cs_skill_icon_rim", "cs_tab_diamond", "cs_xp_fill", "cs_xp_track", "ec_close", "ec_header",
        "ec_header_mask", "ec_list_tick", "ec_panel", "ec_panel_mask", "ec_portrait_mask",
        "ec_portrait_panel", "ec_stone", "ec_stone_landscape", "fs_bg_default", "fs_confirm", "fs_diamond",
        "fs_divider_thin", "fs_scrim_l", "fs_scrim_r",
    };

    private static readonly string[] EncyclopediaSprites =
    {
        "cc_g_reset", "cs_scroll_rail", "cs_scroll_thumb", "cs_tab_rail", "ec_close",
        "ec_fief_arch_mask", "ec_fief_arch_rim", "ec_gallery_arrow_l", "ec_gallery_arrow_r",
        "ec_header", "ec_header_mask", "ec_hero_clan_drape", "ec_hero_clan_mask", "ec_hero_clan_rim",
        "ec_hero_enemy_mask", "ec_hero_enemy_rim", "ec_hero_friend_mask", "ec_hero_friend_rim",
        "ec_hero_nameplate_rim", "ec_list_checkbox", "ec_list_collapse", "ec_list_expand",
        "ec_list_popup", "ec_list_scroll", "ec_list_sort", "ec_list_sort_order", "ec_list_tick",
        "ec_messenger_dispatch", "ec_next", "ec_panel", "ec_panel_mask", "ec_portrait_mask",
        "ec_portrait_panel", "ec_previous", "ec_search_box", "ec_search_icon", "ec_search_results",
        "ec_settlement_title_ornament", "ec_settlement_title_shadow", "ec_stone",
        "ec_stone_landscape", "ec_troop_card_background", "ec_troop_card_mask", "ec_troop_card_rim",
        "ec_window_clans", "ec_window_concepts", "ec_window_heroes", "ec_window_kingdoms",
        "ec_window_settlements", "ec_window_troops", "fs_divider_thin",
    };

    private static readonly string[] LongDefeatSprites =
    {
        "cb_stats_gold", "ec_close", "ec_list_scroll", "ec_panel", "ec_panel_mask", "ec_stone",
        "ec_stone_landscape", "fs_confirm",
    };

    private static readonly string[] BoardIsSetSprites =
    {
        "bd_action", "bd_band_break_hatch", "bd_band_edge", "bd_band_fill", "bd_band_glow", "bd_band_mid_edge",
        "bd_band_mid_plate", "bd_band_pip_hatch", "bd_band_plate", "bd_band_shoulder_hatch", "bd_call", "bd_stone",
        "bd_stone_left", "bd_stone_right", "bd_effect_bleed", "bd_effect_demoralize", "bd_effect_poison", "bd_effect_slow",
        "bd_effect_stun", "bd_effect_sunder", "bd_effect_suppress", "bd_plate_body", "bd_plate_border",
        "bd_plate_call_spent", "bd_plate_chosen_collar", "bd_plate_chosen_ring", "bd_plate_guard", "bd_plate_ready",
        "bd_plate_shaken", "bd_plate_shaken_edge", "bd_plate_shield_lost", "bd_plate_watch", "bd_role_beast",
        "bd_role_beast_rider", "bd_role_berserker", "bd_role_bowman", "bd_role_crossbowman",
        "bd_role_dual_wielder", "bd_role_horse_archer", "bd_role_hybrid_archer", "bd_role_line",
        "bd_role_longbowman", "bd_role_melee_cavalry", "bd_role_mounted_skirmisher",
        "bd_role_outrider", "bd_role_pike", "bd_role_shieldbearer", "bd_role_shock",
        "bd_role_shock_cavalry", "bd_role_skirmisher", "bd_role_spear", "bd_role_support", "ec_list_scroll",
        "ec_panel", "ec_panel_mask", "ec_stone", "ec_stone_landscape", "fs_confirm",
    };

    private static readonly string[] CustomBattleSprites =
    {
        "cc_arrow_l", "cc_arrow_r", "cc_card", "cc_card_sel", "cc_colorbox", "ec_close",
        "ec_gallery_arrow_l", "ec_gallery_arrow_r", "ec_header", "ec_header_mask",
        "ec_hero_clan_drape", "ec_hero_clan_mask", "ec_hero_clan_rim", "ec_list_checkbox",
        "ec_list_collapse", "ec_list_expand", "ec_list_scroll", "ec_list_tick", "ec_panel",
        "ec_panel_mask", "ec_search_box", "ec_search_icon", "ec_stone", "ec_stone_landscape",
        "ec_troop_card_background", "ec_troop_card_mask", "ec_troop_card_rim", "fs_bullet",
        "fs_confirm", "fs_diamond", "fs_divider", "fs_divider_thin", "fs_hero_frame", "mm_glow",
    };

    private static readonly string[] EventWindowSprites =
    {
        "cs_tab_rail", "ec_close", "ec_hero_clan_drape", "ec_hero_clan_mask", "ec_hero_clan_rim",
        "ec_panel", "ec_panel_mask", "ec_stone", "ec_stone_landscape", "fs_diamond",
    };

    private static readonly string[] RealmsPopupsSprites =
    {
        "ec_close", "ec_header", "ec_header_mask", "ec_hero_clan_drape", "ec_hero_clan_mask",
        "ec_hero_clan_rim", "ec_hero_friend_mask", "ec_hero_friend_rim", "ec_panel", "ec_panel_mask",
        "ec_stone", "ec_stone_landscape", "fs_confirm", "fs_diamond", "fs_divider_thin",
    };

    /// <summary>Base sprite names (without <c>.png</c> or <c>_9</c>) belonging to each split chrome group (#1093).
    /// Prefix-matched groups (<see cref="FrontEndImageGroups.MainMenu"/>, <see cref="FrontEndImageGroups.BattleHud"/>)
    /// and on-demand <see cref="FrontEndImageGroups.FactionArt"/> return empty.</summary>
    public static IReadOnlyCollection<string> SpritesForGroup(FrontEndImageGroups group) => group switch
    {
        FrontEndImageGroups.CampaignBar => CampaignBarSprites,
        FrontEndImageGroups.CampaignArmy => CampaignArmySprites,
        FrontEndImageGroups.CampaignOptions => CampaignOptionsSprites,
        FrontEndImageGroups.EscapeMenu => EscapeMenuSprites,
        FrontEndImageGroups.FactionScreen => FactionScreenSprites,
        FrontEndImageGroups.CharacterCreation => CharacterCreationSprites,
        FrontEndImageGroups.BannerEditor => BannerEditorSprites,
        FrontEndImageGroups.CharacterScreen => CharacterScreenSprites,
        FrontEndImageGroups.Encyclopedia => EncyclopediaSprites,
        FrontEndImageGroups.LongDefeat => LongDefeatSprites,
        FrontEndImageGroups.CustomBattle => CustomBattleSprites,
        FrontEndImageGroups.EventWindow => EventWindowSprites,
        FrontEndImageGroups.RealmsPopups => RealmsPopupsSprites,
        FrontEndImageGroups.BoardIsSet => BoardIsSetSprites,
        _ => Array.Empty<string>(),
    };

    public static FrontEndSpriteKind Classify(string spriteName)
    {
        if (spriteName.StartsWith("ld_", StringComparison.Ordinal))
            return FrontEndSpriteKind.Resident;
        if (spriteName.StartsWith("gui_skills_icon_", StringComparison.Ordinal))
            return FrontEndSpriteKind.SkillIcon;
        if (spriteName.StartsWith("mm_", StringComparison.Ordinal))
            return FrontEndSpriteKind.MenuChrome;
        if (spriteName.StartsWith("bh_", StringComparison.Ordinal))
            return FrontEndSpriteKind.BattleHud;
        foreach (var prefix in ArtPrefixes)
        {
            if (spriteName.StartsWith(prefix, StringComparison.Ordinal))
                return FrontEndSpriteKind.Art;
        }
        return FrontEndSpriteKind.Chrome;
    }

    /// <summary>Exactly four non-negative integers, in the engine's left, right, top, bottom order.</summary>
    public static bool TryParseNinePatch(string? text, out NinePatch ninePatch)
    {
        ninePatch = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text!.Split(NineSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4)
            return false;

        var values = new int[4];
        for (var i = 0; i < 4; i++)
        {
            if (!int.TryParse(parts[i], out values[i]) || values[i] < 0)
                return false;
        }

        ninePatch = new NinePatch(values[0], values[1], values[2], values[3]);
        return true;
    }
}
