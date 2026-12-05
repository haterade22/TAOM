# Translation backlog

Feature work registers English source strings and seeds an English row for each new key in the 12 language files with the `--seed-only` command (Mike, 2026-12-02). Translation, translation caches, overrides and translated rows belong to the project lead. See [the localization rule](../../.claude/skills/localize/SKILL.md).

Record each pending feature's module, source file, exact keys and English text, placeholders, UI context, target languages and status. Update existing entries instead of duplicating keys. The project lead marks entries complete after the translation pass.

## War Chronicle and coronation event window

- Status: pending project-lead translation pass.
- Source: [PR #1203](https://github.com/haterade22/TAOM/pull/1203).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_wotr_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Preserve `{DAYS}` exactly; translate only the surrounding text.
- The two note strings are retained in the formatter/model but hidden by the current prefab. They are listed for source completeness, not as currently visible UI.
- The earlier language-file and cache additions have been removed from this PR. The rows exist as English placeholders since 08d76099a; the project lead's pass replaces them.

| Key | English source | Context |
| --- | --- | --- |
| `taom_event_category_chronicle` | War Chronicle | Chronicle category heading |
| `taom_event_category_coronation` | Coronation | Coronation category heading |
| `taom_event_effects` | Effects | Effects section heading |
| `taom_event_effect_days` | For {DAYS} days | Effect duration; preserve {DAYS} |
| `taom_event_side_free` | Free Peoples | Free Peoples target group |
| `taom_event_side_evil` | The Shadow | Shadow target group |
| `taom_event_effect_volunteers` | Volunteer recruitment rate | Recruitment effect label |
| `taom_event_effect_escape` | Additional escape roll | Escape effect label |
| `taom_event_effect_momentum` | War of the Ring momentum | Momentum effect label |
| `taom_event_effect_note` | Values are this event's contributions before caps, and the caps apply even to a single effect. Your own clan's fiefs and lords are never affected. | Note retained in model; currently hidden |
| `taom_event_effect_escape_note` | The additional escape roll's chance is the shown percentage of a lord's usual escape chance. | Note retained in model; currently hidden |

## Realms title tree details panel

- Status: pending project-lead translation pass.
- Source: [issue #1255](https://github.com/haterade22/TAOM/issues/1255).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders. The Done button reuses the existing `taom_career_done` key.

| Key | English source | Context |
| --- | --- | --- |
| `taom_realms_tree_selected` | Selected title | Heading of the title tree popup's details panel, over the clicked title |
| `taom_realms_tree_holder` | Holder | Label over the name of the hero who holds the selected title |
| `taom_realms_tree_liege` | Liege | Heading over the title directly above the selected title |
| `taom_realms_tree_subordinates` | Subordinate titles | Heading over the list of titles directly below the selected title |

## Bandit foe lines no longer say enemy (#1281)

- Status: pending project-lead translation pass. Tracked in #1294.
- Source: PR #1281 (4548b0587).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_encounter_strings.xml`.
- Target languages: BR, DE, FR, IT, PL, SP, TR (63 rows). CNs, CNt, JP, KO and RU already hold the new English.
- The rows in those seven languages still hold the OLD English, so the translator never picks them up again (it picks a row only while it equals the current English). Reset each row to the new English first. No cache entry exists for these keys.
- The lines are gender-neutral and name nobody's people (the file header's rule); keep that in translation.

| Key | New English | Old English (still in the rows) |
| --- | --- | --- |
| `taom_enc_robbery_start_fight_rhun_raiders_foe_1` | Good. The Warlord pays well for heads, and asks no names. Surround them! | Good. The Warlord pays well for enemy heads. Surround them! |
| `taom_enc_robbery_pay_agreement_rhun_raiders_foe_2` | Then pay as the beaten pay: every coin, and quickly. | Then pay as an enemy pays: every coin, and quickly. |
| `taom_enc_robbery_threat_gondor_soldiers_foe_1` | You there, halt! We may have thrown off the Steward's colours, but we still know a fat purse when we see one. Hand it over, and quickly. | You there, halt! We may have thrown off the Steward's colours, but we still know an enemy when we see one. Your purse, and quickly. |
| `taom_enc_robbery_pay_agreement_gondor_soldiers_foe_1` | You would buy your way past us? Fine, a stranger's coin spends like any other. Make it a heavy offer. | You would buy your way past us? Fine, an enemy's coin spends like any other. Make it a heavy offer. |
| `taom_enc_robbery_start_fight_gondor_soldiers_foe_1` | Good. I have missed a fight with someone who stands their ground. At them! | Good. I have missed fighting an honest enemy. At them! |
| `taom_enc_robbery_threat_gondor_soldiers_foe_2` | Halt. Our banners are gone, but our swords still remember their work. Empty your saddlebags, or we empty them for you. | Halt. Our banners are gone, but our swords still remember the enemy. Empty your saddlebags, or we empty them for you. |
| `taom_enc_bandit_greet_gondor_soldiers_foe_1` | So now strangers come looking for us. We held against worse on the river, and we will hold here. | So the enemy comes looking for us now. We held against worse on the river, and we will hold here. |
| `taom_enc_hideout_boss_gondor_soldiers_foe` | You have come far into our camp, stranger. I will meet you alone, blade to blade, and show you what a captain of the Tower was worth. | You have come far into our camp, enemy. I will meet you alone, blade to blade, and show you what a captain of the Tower was worth. |
| `taom_enc_robbery_pay_agreement_erebor_warriors_foe_2` | Coin from an outsider is still coin. Set it on the rock where we can see it. | Coin from an enemy is still coin. Set it on the rock where we can see it. |

## Dale and Khand given names that matched lord names (#1281)

- Status: pending project-lead translation pass. Tracked in #1294.
- Source: PR #1281 (af1620ecd, for #1169).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_xslt_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR (84 rows). Every language row still holds the old name, so non-English campaigns still give new heroes a lord's first name. Reset each row to the new English first.
- These are personal names: transliterate, do not translate.

| Key | New English | Old English (still in the rows) |
| --- | --- | --- |
| `aom_dale_male_name_8` | Hrafnkel | Torvald |
| `aom_dale_female_name_1` | Hallveig | Astrid |
| `aom_dale_female_name_5` | Gunnvor | Freydis |
| `aom_dale_female_name_17` | Ingrun | Sigrun |
| `aom_dale_female_name_19` | Asgerd | Svala |
| `aom_khand_male_name_13` | Arslan | Nogai |
| `aom_khand_female_name_17` | Toregene | Qutlugh |

## Placeholder weapon names (#1253)

- Status: pending. The keys are not yet registered in an English master, so no gate or translator sees them. Register them, then translate. Tracked in #1294.
- Source: PR #1253.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/placeholder_weapons/ph_items.xml` and `ph_crafting_pieces.xml` (written by `tools/generate_placeholder_weapons.py`; `tools/_loc_sources.py` lists neither file).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.

| Key | English source |
| --- | --- |
| `taom_ph_isengard_1h_sword_t7_name` | [Isengard] Orthanc Sword |
| `taom_ph_erebor_spear_a_t4_name` | [Erebor] War Spear I |
| `taom_ph_erebor_spear_b_t4_name` | [Erebor] War Spear II |
| `taom_ph_erebor_spear_a_t8_name` | [Erebor] Royal War Spear I |
| `taom_ph_erebor_spear_b_t8_name` | [Erebor] Royal War Spear II |
| `taom_ph_gondor_spear_b_t5_name` | [Gondor] Heavy Spear, Tempered |
| `taom_ph_gondor_spear_b_gondor_t5_name` | [Gondor] Heavy Spear, Tempered - Gondor |
| `taom_ph_gondor_spear_b_pg_t5_name` | [Gondor] Heavy Spear, Tempered - Pinnath Gelin |
| `taom_ph_gondor_spear_b_swan_t5_name` | [Gondor] Heavy Spear, Tempered - Swan Knight |
| `taom_ph_gondor_spear_b_t8_name` | [Gondor] Guard Spear |
| `taom_ph_gondor_spear_b_gondor_t8_name` | [Gondor] Guard Spear - Gondor |
| `taom_ph_gondor_spear_b_pg_t8_name` | [Gondor] Guard Spear - Pinnath Gelin |
| `taom_ph_gondor_spear_b_swan_t8_name` | [Gondor] Guard Spear - Swan Knight |
| `taom_ph_gondor_spear_a_t8_name` | [Gondor] Fountain Guard Spear, Tempered |
| `taom_ph_mirkwood_sword_t8_name` | [Mirkwood] Guard Sword |
| `taom_ph_mirkwood_sword_t10_name` | [Mirkwood] Royal Sword |
| `taom_ph_gundabad_spear_a02_t4_name` | [Gundabad] War Spear (added by #1296) |
| `taom_ph_gundabad_spear_a03_t5_name` | [Gundabad] Blackshield Spear (added by #1296) |
| `taom_ph_gundabad_spear_a03_t8_name` | [Gundabad] Blackshield Spear, Tempered (added by #1296) |
| `taom_ph_dale_great_axe_a_t5_name` | [Dale] Dale Great Axe II (tier clone, #631) |
| `taom_ph_dale_poleaxe_a_t6_name` | [Dale] Dale Poleaxe II (tier clone, #631) |
| `taom_ph_dale_poleaxe_a_t7_name` | [Dale] Dale Poleaxe III (tier clone, #631) |
| `taom_ph_isengard_berserker_sword_2h_t5_name` | [Isengard] Berserker Sword 2H II (tier clone, #631) |
| `taom_ph_isengard_berserker_sword_2h_t6_name` | [Isengard] Berserker Sword 2H III (tier clone, #631) |
| `taom_ph_isengard_spear_b_t6_name` | [Isengard] Spear III (tier clone, #631) |
| `taom_ph_mirkwood_glaive_a01_t8_name` | [Mirkwood] Glaive II (tier clone, #631) |
| `taom_ph_mirkwood_spear_a01_t2_name` | [Mirkwood] Spear III (tier clone, #631) |
| `taom_ph_mirkwood_spear_a01_t8_name` | [Mirkwood] Spear V (tier clone, #631) |
| `taom_ph_mirkwood_spear_a02_t2_name` | [Mirkwood] Spear IV (tier clone, #631) |
| `taom_ph_mirkwood_spear_a02_t8_name` | [Mirkwood] Spear VI (tier clone, #631) |
| `taom_ph_numenorean_bastard_heavy_a_t4_name` | [Númenor] Bastard Sword Elite A II (tier clone, #631) |
| `taom_ph_numenorean_bastard_heavy_b_t4_name` | [Númenor] Bastard Sword Elite B II (tier clone, #631) |
| `taom_ph_numenorean_greatsword_heavy_a_t7_name` | [Númenor] Greatsword Elite A II (tier clone, #631) |
| `taom_ph_numenorean_greatsword_heavy_b_t6_name` | [Númenor] Greatsword Elite B II (tier clone, #631) |
| `taom_ph_numenorean_greatsword_heavy_b_t7_name` | [Númenor] Greatsword Elite B III (tier clone, #631) |
| `taom_ph_numenorean_greatsword_medium_a_t6_name` | [Númenor] Greatsword Heavy A II (tier clone, #631) |
| `taom_ph_numenorean_greatsword_medium_b_t6_name` | [Númenor] Greatsword Heavy B II (tier clone, #631) |
| `taom_ph_numenorean_poleaxe_heavy_t8_name` | [Númenor] Poleaxe Heavy II (tier clone, #631) |
| `taom_ph_sm_dg_khml_1h_mace_a_t9_name` | [Rhûn] Khamul Mace III (tier clone, #631) |
| `taom_ph_sm_dwarf_erebor_spear_a_t6_name` | [Erebor] Spear V (tier clone, #631) |
| `taom_ph_sm_dwarf_erebor_spear_b_t4_name` | [Erebor] Spear IV (tier clone, #631) |
| `taom_ph_sm_dwarf_erebor_spear_a_t2_name` | [Erebor] Spear III (tier clone, #631) |
| `taom_ph_sm_dwarf_iron_sword_a_t6_name` | [Iron Hills] Sword A II (tier clone, #631) |
| `taom_ph_sm_dwarf_iron_sword_b_t6_name` | [Iron Hills] Sword B II (tier clone, #631) |
| `taom_ph_sm_rh_drag_2h_mace_b_t9_name` | [Rhûn] Dragon Two-Handed Mace III (tier clone, #631) |
| `taom_ph_sm_uruk_halberd_b_t9_name` | [Mordor] Uruk Halberd XIV (tier clone, #631) |
| `taom_ph_sm_uruk_halberd_j_t7_name` | [Mordor] Uruk Halberd XIII (tier clone, #631) |
| `taom_ph_wm_dol_goldur_1h_mace_a02_t7_name` | [Dol Guldur] Dol Guldur Mace IV (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a01_t1_name` | [Dol Guldur] Dol Guldur Halberd VI (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a02_t1_name` | [Dol Guldur] Dol Guldur Halberd VII (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a03_t1_name` | [Dol Guldur] Dol Guldur Halberd IX (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a04_t1_name` | [Dol Guldur] Dol Guldur Halberd VIII (tier clone, #631) |
| `taom_ph_wm_gondor_lamedon_2h_sword_c_t6_name` | [Gondor] Lamedon Greatsword Elite A II (tier clone, #631) |
| `taom_ph_wm_gondor_lossarnach_1h_axe_black_ash_a_t6_name` | [Gondor] Lossarnach Axe Heavy II (tier clone, #631) |
| `taom_ph_wm_gondor_spear_b_t6_name` | [Gondor] Heavy Spear II (tier clone, #631) |
| `taom_ph_wm_gondor_spear_b_cardolan_t4_name` | [Gondor] Heavy Spear - Cardolan II (tier clone, #631) |
| `taom_ph_wm_gondor_sword_a03_t10_name` | [Gondor] Sword Elite A II (tier clone, #631) |
| `taom_ph_wm_gundabad_axe_a01_t7_name` | [Gundabad] Axe V (tier clone, #631) |
| `taom_ph_wm_gundabad_axe_a02_t6_name` | [Gundabad] Axe IV (tier clone, #631) |
| `taom_ph_wm_gundabad_axe_a03_t8_name` | [Gundabad] Axe VI (tier clone, #631) |
| `taom_ph_wm_gundabad_mace_a01_t7_name` | [Gundabad] Mace III (tier clone, #631) |
| `taom_ph_wm_gundabad_spear_a02_t3_name` | [Gundabad] Spear IV (tier clone, #631) |
| `taom_ph_wm_mordor_set1_polearm_a01_t4_name` | [Mordor] Orc Polearm V (tier clone, #631) |
| `taom_ph_wm_mordor_set1_polearm_a01_t6_name` | [Mordor] Orc Polearm VI (tier clone, #631) |
| `taom_ph_wm_rivendell_sword_a01_black_t10_name` | [Rivendell] Rivendell Sword I Black II (tier clone, #631) |
| `taom_ph_wm_rohan_spear_a_t7_name` | [Rohan] Spear XVI (tier clone, #631) |
| `taom_ph_wm_rohan_ws_axe_1h_a01_t5_name` | [Rohan] One-Handed Axe II (tier clone, #631) |
| `taom_ph_wm_rohan_ws_spear_a01_t5_name` | [Rohan] Spear XIII (tier clone, #631) |
| `taom_ph_wm_rohan_ws_spear_a02_t6_name` | [Rohan] Spear XV (tier clone, #631) |
| `taom_ph_wm_rohan_ws_spear_a03_t6_name` | [Rohan] Spear XIV (tier clone, #631) |
| `taom_ph_wm_rohan_ws_sword_a01_t5_name` | [Rohan] Sword IV (tier clone, #631) |
| `taom_ph_wm_rohan_ws_sword_a02_t6_name` | [Rohan] Sword VI (tier clone, #631) |
| `taom_ph_wm_rohan_ws_sword_a03_t6_name` | [Rohan] Sword V (tier clone, #631) |
| `taom_ph_wm_swan_knight_lance_a_t5_name` | [Gondor] Swan Knight Lance III (tier clone, #631) |
| `taom_ph_wm_swan_knight_lance_a_t6_name` | [Gondor] Swan Knight Lance IV (tier clone, #631) |
| `taom_ph_wm_swan_knight_sworda_t7_name` | [Gondor] Swan Knight Sword A II (tier clone, #631) |
| `taom_ph_wm_swan_knight_swordb_t9_name` | [Gondor] Swan Knight Sword B II (tier clone, #631) |
| `taom_ph_isengard_1h_sword_t7_blade_name` | Isengard Sword Blade A (placeholder) |
| `taom_ph_erebor_spear_a_t4_blade_name` | Erebor Spear Blade A (placeholder) |
| `taom_ph_erebor_spear_b_t4_blade_name` | Erebor Spear Blade B (placeholder) |
| `taom_ph_erebor_spear_a_t8_blade_name` | Erebor Spear Blade A (placeholder) |
| `taom_ph_erebor_spear_b_t8_blade_name` | Erebor Spear Blade B (placeholder) |
| `taom_ph_gondor_spear_b_t5_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_gondor_t5_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_pg_t5_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_swan_t5_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_t8_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_gondor_t8_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_pg_t8_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_b_swan_t8_blade_name` | Gondor Spear Head C (placeholder) |
| `taom_ph_gondor_spear_a_t8_blade_name` | Gondor Spear Head D (placeholder) |
| `taom_ph_mirkwood_sword_t8_blade_name` | [Mirkwood] Sword Blade (placeholder) |
| `taom_ph_mirkwood_sword_t10_blade_name` | [Mirkwood] Sword Blade (placeholder) |
| `taom_ph_gundabad_spear_a02_t4_blade_name` | Gundabad Orc Spear Blade II (placeholder) (added by #1296) |
| `taom_ph_gundabad_spear_a03_t5_blade_name` | Gundabad Orc Spear Blade III (placeholder) (added by #1296) |
| `taom_ph_gundabad_spear_a03_t8_blade_name` | Gundabad Orc Spear Blade III (placeholder) (added by #1296) |
| `taom_ph_dale_great_axe_a_t5_blade_name` | Dale Great Axe Head (placeholder) (tier clone, #631) |
| `taom_ph_dale_poleaxe_a_t6_blade_name` | Dale Poleaxe Head (placeholder) (tier clone, #631) |
| `taom_ph_dale_poleaxe_a_t7_blade_name` | Dale Poleaxe Head (placeholder) (tier clone, #631) |
| `taom_ph_isengard_berserker_sword_2h_t5_blade_name` | Isengard Berserker Blade A (placeholder) (tier clone, #631) |
| `taom_ph_isengard_berserker_sword_2h_t6_blade_name` | Isengard Berserker Blade A (placeholder) (tier clone, #631) |
| `taom_ph_isengard_spear_b_t6_blade_name` | Isengard Spear Blade B01 (placeholder) (tier clone, #631) |
| `taom_ph_mirkwood_glaive_a01_t8_blade_name` | [Mirkwood] Glaive Blade (placeholder) (tier clone, #631) |
| `taom_ph_mirkwood_spear_a01_t2_blade_name` | [Mirkwood] Spear Blade I (placeholder) (tier clone, #631) |
| `taom_ph_mirkwood_spear_a01_t8_blade_name` | [Mirkwood] Spear Blade I (placeholder) (tier clone, #631) |
| `taom_ph_mirkwood_spear_a02_t2_blade_name` | [Mirkwood] Spear Blade II (placeholder) (tier clone, #631) |
| `taom_ph_mirkwood_spear_a02_t8_blade_name` | [Mirkwood] Spear Blade II (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_bastard_heavy_a_t4_blade_name` | Numenorean Sword Blade D (Elite) (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_bastard_heavy_b_t4_blade_name` | Numenorean Sword Blade D (Elite) (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_greatsword_heavy_a_t7_blade_name` | Numenorean Sword Blade B (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_greatsword_heavy_b_t6_blade_name` | Numenorean Sword Blade B (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_greatsword_heavy_b_t7_blade_name` | Numenorean Sword Blade B (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_greatsword_medium_a_t6_blade_name` | Numenorean Sword Blade A (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_greatsword_medium_b_t6_blade_name` | Numenorean Sword Blade A (placeholder) (tier clone, #631) |
| `taom_ph_numenorean_poleaxe_heavy_t8_blade_name` | Arnor Poleaxe Blade (Heavy) (placeholder) (tier clone, #631) |
| `taom_ph_sm_dg_khml_1h_mace_a_t9_blade_name` | Khamul Mace 1H Head A (placeholder) (tier clone, #631) |
| `taom_ph_sm_dwarf_erebor_spear_a_t6_blade_name` | Erebor Spear Blade A (placeholder) (tier clone, #631) |
| `taom_ph_sm_dwarf_erebor_spear_b_t4_blade_name` | Erebor Spear Blade B (placeholder) (tier clone, #631) |
| `taom_ph_sm_dwarf_erebor_spear_a_t2_blade_name` | Erebor Spear Blade A (placeholder) (tier clone, #631) |
| `taom_ph_sm_dwarf_iron_sword_a_t6_blade_name` | Iron Hills Sword Blade A (placeholder) (tier clone, #631) |
| `taom_ph_sm_dwarf_iron_sword_b_t6_blade_name` | Iron Hills Sword Blade A (placeholder) (tier clone, #631) |
| `taom_ph_sm_rh_drag_2h_mace_b_t9_blade_name` | Dragon Mace 2H Head B (placeholder) (tier clone, #631) |
| `taom_ph_sm_uruk_halberd_b_t9_blade_name` | Uruk Halberd Blade A2 (placeholder) (tier clone, #631) |
| `taom_ph_sm_uruk_halberd_j_t7_blade_name` | Uruk Halberd Blade A3 (placeholder) (tier clone, #631) |
| `taom_ph_wm_dol_goldur_1h_mace_a02_t7_blade_name` | Dol Guldur Orc Mace 1H Head II (placeholder) (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a01_t1_blade_name` | Dol Guldur Orc Spear Blade I (placeholder) (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a02_t1_blade_name` | Dol Guldur Orc Spear Blade II (placeholder) (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a03_t1_blade_name` | Dol Guldur Orc Spear Blade III (placeholder) (tier clone, #631) |
| `taom_ph_wm_dol_goldur_halberd_a04_t1_blade_name` | Dol Guldur Orc Spear Blade IV (placeholder) (tier clone, #631) |
| `taom_ph_wm_gondor_lamedon_2h_sword_c_t6_blade_name` | Numenorean Sword Blade B (placeholder) (tier clone, #631) |
| `taom_ph_wm_gondor_lossarnach_1h_axe_black_ash_a_t6_blade_name` | Gondor Lossarnach 1H Black Ash Axe Blade A (placeholder) (tier clone, #631) |
| `taom_ph_wm_gondor_spear_b_t6_blade_name` | Gondor Spear Head C (placeholder) (tier clone, #631) |
| `taom_ph_wm_gondor_spear_b_cardolan_t4_blade_name` | Gondor Spear Head C (placeholder) (tier clone, #631) |
| `taom_ph_wm_gondor_sword_a03_t10_blade_name` | Gondor Sword Blade Elite A (placeholder) (tier clone, #631) |
| `taom_ph_wm_gundabad_axe_a01_t7_blade_name` | Gundabad Orc Axe 1H Blade I (placeholder) (tier clone, #631) |
| `taom_ph_wm_gundabad_axe_a02_t6_blade_name` | Gundabad Orc Axe 1H Blade II (placeholder) (tier clone, #631) |
| `taom_ph_wm_gundabad_axe_a03_t8_blade_name` | Gundabad Orc Axe 1H Blade III (placeholder) (tier clone, #631) |
| `taom_ph_wm_gundabad_mace_a01_t7_blade_name` | Gundabad Orc Axe 1H Head I (placeholder) (tier clone, #631) |
| `taom_ph_wm_gundabad_spear_a02_t3_blade_name` | Gundabad Orc Spear Blade II (placeholder) (tier clone, #631) |
| `taom_ph_wm_mordor_set1_polearm_a01_t4_blade_name` | Mordor Orc Polearm Blade A (placeholder) (tier clone, #631) |
| `taom_ph_wm_mordor_set1_polearm_a01_t6_blade_name` | Mordor Orc Polearm Blade A (placeholder) (tier clone, #631) |
| `taom_ph_wm_rivendell_sword_a01_black_t10_blade_name` | Rivendell Sword Blade Black (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_spear_a_t7_blade_name` | Rohan Spear Head A (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_axe_1h_a01_t5_blade_name` | Rohan 1H Axe Blade A (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_spear_a01_t5_blade_name` | Rohan Spear WS A Blade (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_spear_a02_t6_blade_name` | Rohan Spear WS B Blade (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_spear_a03_t6_blade_name` | Rohan Spear WS C Blade (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_sword_a01_t5_blade_name` | Rohan Sword A Blade (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_sword_a02_t6_blade_name` | Rohan Sword B Blade (placeholder) (tier clone, #631) |
| `taom_ph_wm_rohan_ws_sword_a03_t6_blade_name` | Rohan Sword C Blade (placeholder) (tier clone, #631) |
| `taom_ph_wm_swan_knight_lance_a_t5_blade_name` | [Gondor] Swan Knight Lance Head I (placeholder) (tier clone, #631) |
| `taom_ph_wm_swan_knight_lance_a_t6_blade_name` | [Gondor] Swan Knight Lance Head I (placeholder) (tier clone, #631) |
| `taom_ph_wm_swan_knight_sworda_t7_blade_name` | Swan Knight Sword Blade A (placeholder) (tier clone, #631) |
| `taom_ph_wm_swan_knight_swordb_t9_blade_name` | Swan Knight Sword Blade B (placeholder) (tier clone, #631) |

## Lord armour variant names (#1333)

- Status: pending. The keys are not yet registered in an English master, so no gate or translator sees them; the same state as the placeholder weapon names above. Register them, then translate. Tracked in #1129, the open backlog after #763 (both #763 and #1294 are closed). Until then the 20 names show in English in all 12 languages; the Mirkwood source pieces beside them show translated names (the Armory's `Languages/<lang>/loc_mirkwood.xml`), while the Armory ships no translation of the Harad source names.
- Source: issue #1333.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/lord_armour/lord_armour_variants.xml` (written by `tools/generate_lord_armour_variants.py`; `tools/_loc_sources.py` does not list it).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.

| Key | English source |
| --- | --- |
| `taom_lord_mkwd_inf3_chest_name` | [Mirkwood] Lord's Infantry Chestplate I |
| `taom_lord_mkwd_inf3_greaves_name` | [Mirkwood] Lord's Greaves I |
| `taom_lord_mkwd_inf3_chest_bronze_name` | [Mirkwood] Lord's Infantry Chestplate III |
| `taom_lord_mkwd_inf3_pauldrons_bronze_name` | [Mirkwood] Lord's Pauldrons III |
| `taom_lord_mkwd_inf3_greaves_bronze_name` | [Mirkwood] Lord's Greaves III |
| `taom_lord_mirkwood_body_name` | [Mirkwood] Lord's Palace Guard Body Armor |
| `taom_lord_mirkwood_boots_name` | [Mirkwood] Lord's Palace Guard Boots |
| `taom_lord_sk_hr_st_chest_inf_chest_light_a_name` | [Harwan] Lord's Infantry Chest A I |
| `taom_lord_sk_hr_st_chest_inf_chest_med_a_name` | [Harwan] Lord's Infantry Chest A II |
| `taom_lord_sk_hr_st_chest_inf_chest_med_b_name` | [Harwan] Lord's Infantry Chest B I |
| `taom_lord_sk_hr_st_chest_inf_chest_heavy_b_name` | [Harwan] Lord's Infantry Chest B II |
| `taom_lord_sk_hr_st_chest_cav_heavy_b_name` | [Harwan] Lord's Cavalry Chest B |
| `taom_lord_sk_hr_st_pauld_inf_med_a_name` | [Harwan] Lord's Infantry Pauldron A |
| `taom_lord_sk_hr_st_grvs_light_a_name` | [Harwan] Lord's Greaves A I |
| `taom_lord_sk_hr_st_grvs_med_a_name` | [Harwan] Lord's Greaves A II |
| `taom_lord_sk_hr_st_helmet_heavy_c_name` | [Harwan] Lord's Helmet C |
| `taom_lord_sk_hr_st_helmet_heavy_a_name` | [Harwan] Lord's Helmet A |
| `taom_lord_sk_hr_st_helmet_heavy_d_name` | [Harwan] Lord's Helmet D |
| `taom_lord_sk_hr_st_helmet_heavy_b_name` | [Harwan] Lord's Helmet B |
| `taom_lord_sk_sg_st_helmet_heavy_d_name` | [Shaghana] Lord's Helmet D |

## Momentum option hints (#1166)

- Status: pending. The two hints have no `{=KEY}` yet: add one, register it, then translate. Tracked in #1294.
- Source: PR #1166.
- Module: TAOM.
- English source: `Main/Features/TaomSettings.cs` (Momentum group).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.

| Proposed key | English source | Context |
| --- | --- | --- |
| `taom_momentum_mcm_enabled_hint` | Tracks Evil vs Good war progress from battles, sieges, raids, armies and relative strength. The war ends at the victory threshold only when Enable Victory (End the War) is on; that setting is off by default, so the war is endless. Default: on. | Hint of Enable Momentum Tracking |
| `taom_momentum_mcm_victory_hint` | When OFF (default) the War of the Ring is endless: momentum is tracked but no side ever wins. Turn ON to let a side win at the Victory Threshold (or by eliminating the other), which ends the war and makes peace. Default: off (endless). | Hint of Enable Victory (End the War) |

## Custom Battle muster screen (#1118)

- Status: pending. Every string is hard-coded English: wrap each as `{=taom_tcb_*}`, register it, then translate. Tracked in #1294.
- Source: PR #1118.
- Module: TAOM.Client.
- English source: `Client/Features/CustomBattles/Muster/TcbVM.cs` (screen titles, buttons, popups and Status lines) and `TcbFieldVM.cs` (the Battlefield dropdown labels and choices).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Placeholders: the Status and total lines build numbers into the text; keep each number a `{VALUE}` placeholder when wrapping.

## Cheat menu results that name what they gave (#1297, #1317)

- Status: pending project-lead translation pass. The English rows are registered in `taom_module_strings.xml`.
- Source: #1297 (gold, influence, renown, heal); #1317 (relation, teleport).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml` (used by `Main/Features/CheatMenu/CheatMenuTexts.cs`).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Placeholders: `{NUMBER}` is a formatted number (gold total, influence, renown, soldiers healed or lords changed).
  `{NAME}` is a kingdom's or a settlement's display name.

| Key | English source | Context |
| --- | --- | --- |
| `taom_cheat_done_gold` | Gold given. You now have {NUMBER} denars. | Result of the gold cheat; the number is the new total |
| `taom_cheat_done_influence` | Gained {NUMBER} influence. | Result of the influence cheat |
| `taom_cheat_done_renown` | Gained {NUMBER} renown. | Result of the renown cheat |
| `taom_cheat_done_heal` | Your party is healed. Soldiers healed: {NUMBER}. | Result of the heal cheat |
| `taom_cheat_done_relation` | Lords of {NAME} whose relation changed: {NUMBER}. | Result of the relation cheat; NAME is the kingdom |
| `taom_cheat_done_teleport` | You are at the gate of {NAME}. | Result of the teleport cheat; NAME is the town, castle or village |

## Realms options for realm names and banners (a4834c46c)

- Status: pending project-lead translation pass. The English rows are registered in `taom_module_strings.xml`; no language file has them yet (found by the #1297 review).
- Source: commit a4834c46c.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml` (MCM options read by the Realms settings).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Keys: `taom_realms_mcm_rename_own`, `taom_realms_mcm_rename_own_hint`, `taom_realms_mcm_rename_ai`, `taom_realms_mcm_rename_ai_hint`, `taom_realms_mcm_own_banner`, `taom_realms_mcm_own_banner_hint`, `taom_realms_mcm_ai_banners`, `taom_realms_mcm_ai_banners_hint`. Read the English in the source file; the hints are long.

## Faction power realm wage relief

- Status: pending project-lead translation pass.
- Source: [PR #1611](https://github.com/haterade22/TAOM/pull/1611).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_fp_realm_wage_relief` | Realm power wage relief | Wage explanation line |

## Encounter Lines notable introductions

- Status: pending project-lead translation pass.
- Source: [PR #1615](https://github.com/haterade22/TAOM/pull/1615).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_encounter_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Each row keeps the variables of the vanilla line it replaces.

| Key | English source | Context |
| --- | --- | --- |
| `taom_enc_notable_artisan_dwarf_1` | I am {CONVERSATION_HERO.FIRSTNAME}, a smith of the old guild. The stonecutters and metalworkers of {TOWN_NAME} bring their quarrels to my anvil, and I speak for them in the halls. | Notable introduction (artisan, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_dwarf_2` | {CONVERSATION_HERO.FIRSTNAME}, at your service. I work the forge, as my kin have done since the first halls were hewn. The craft guilds of {TOWN_NAME} trust me to speak for them. | Notable introduction (artisan, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_dwarf_3` | I am {CONVERSATION_HERO.FIRSTNAME}. Stone and steel are my trade. When the masons and jewellers of {TOWN_NAME} need a voice before the lords, it is mine they send. | Notable introduction (artisan, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_elf_1` | I am {CONVERSATION_HERO.FIRSTNAME}. I am a maker, as the Eldar reckon it: wood, thread and silver take shape under my hands. The makers of {TOWN_NAME} ask me to give their counsel a voice. | Notable introduction (artisan, elf); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_elf_2` | I am {CONVERSATION_HERO.FIRSTNAME}. For many long years I have shaped bows and fine things in {TOWN_NAME}, and the weavers and carvers here let me speak for them. | Notable introduction (artisan, elf); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_elf_3` | I am {CONVERSATION_HERO.FIRSTNAME}. Some of us keep the old crafts alive, so that they are not lost as the years pass. Those who work with skill in {TOWN_NAME} have chosen me to speak for them. | Notable introduction (artisan, elf); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_orc_1` | I'm {CONVERSATION_HERO.FIRSTNAME}. I run the forges in {TOWN_NAME}. Every smith and driver in the work pits answers to me, so if you want something made, you talk to me. | Notable introduction (artisan, orc); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_orc_2` | {CONVERSATION_HERO.FIRSTNAME}. I'm boss of the pits here in {TOWN_NAME}. The hammer gangs do what I say, and they speak when I let them. | Notable introduction (artisan, orc); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_artisan_orc_3` | I'm {CONVERSATION_HERO.FIRSTNAME}. Iron, rope, arrows, whatever the war needs, my gangs in {TOWN_NAME} make it, and they make it fast or they answer to me. | Notable introduction (artisan, orc); preserve {CONVERSATION_HERO.FIRSTNAME} and {TOWN_NAME} |
| `taom_enc_notable_headman_dwarf_1` | I'm {CONVERSATION_HERO.FIRSTNAME}. My kin have worked the mines and terraces of {VILLAGE_NAME} for more generations than the elders can count. The miners and herders here ask me to speak for them. | Notable introduction (headman, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_dwarf_2` | I'm {CONVERSATION_HERO.FIRSTNAME}. I keep the stores and the tally of {VILLAGE_NAME}, as my elders did before me. Every hearth here sends its word through me. | Notable introduction (headman, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_dwarf_3` | I'm {CONVERSATION_HERO.FIRSTNAME}. Ore and barley both come out of the ground at {VILLAGE_NAME}, and both need careful hands. The diggers and growers of this place, my kin among them, let me speak for them. | Notable introduction (headman, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_elf_1` | I am {CONVERSATION_HERO.FIRSTNAME}. I keep watch over the glades about {VILLAGE_NAME}, as my kindred have since the trees were young. Those who tend the woods here speak through me. | Notable introduction (headman, elf); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_elf_2` | I am {CONVERSATION_HERO.FIRSTNAME}, warden of {VILLAGE_NAME}. We take from the land only what it gives freely, and the growers and gatherers here trust me to keep it so. | Notable introduction (headman, elf); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_elf_3` | I am {CONVERSATION_HERO.FIRSTNAME}. Many seasons have I watched turn over {VILLAGE_NAME}. The gardeners and foresters of this place, my kindred among them, ask me to speak for them. | Notable introduction (headman, elf); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_orc_1` | I'm {CONVERSATION_HERO.FIRSTNAME}, taskmaster of {VILLAGE_NAME}. The thralls work the fields because I keep them at it. Anything this place says, it says through me. | Notable introduction (headman, orc); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_orc_2` | I'm {CONVERSATION_HERO.FIRSTNAME}. I keep the pens and the fields of {VILLAGE_NAME}, and the grubbers here do as I tell them, or they don't eat. | Notable introduction (headman, orc); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_headman_orc_3` | I'm {CONVERSATION_HERO.FIRSTNAME}. Somebody has to drive the thralls and fill the carts in {VILLAGE_NAME}. That somebody is me, so you talk to me. | Notable introduction (headman, orc); preserve {CONVERSATION_HERO.FIRSTNAME} and {VILLAGE_NAME} |
| `taom_enc_notable_rural_dwarf_1` | I am {CONVERSATION_HERO.FIRSTNAME}. I hold the claim to the seams and pastures hereabouts, and many in this village answer to my word. | Notable introduction (rural, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_dwarf_2` | I am {CONVERSATION_HERO.FIRSTNAME}. The quarry above this village is my family's by old right, and the workers here look to me. | Notable introduction (rural, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_dwarf_3` | I am {CONVERSATION_HERO.FIRSTNAME}. These lands were granted to my house when the halls were young. I speak for many who dwell in this village. | Notable introduction (rural, dwarf); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_elf_1` | I am {CONVERSATION_HERO.FIRSTNAME}. The groves around this village are in my keeping, and many here heed my counsel. | Notable introduction (rural, elf); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_elf_2` | I am {CONVERSATION_HERO.FIRSTNAME}. My kindred were given the care of these lands long ago, and I speak for many who dwell in this village. | Notable introduction (rural, elf); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_elf_3` | I am {CONVERSATION_HERO.FIRSTNAME}. I hold the woods and meadows hereabouts in trust, and this village looks to me when it must be heard. | Notable introduction (rural, elf); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_orc_1` | I am {CONVERSATION_HERO.FIRSTNAME}. This land is mine because I took it and I hold it. The village does what I say. | Notable introduction (rural, orc); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_orc_2` | I am {CONVERSATION_HERO.FIRSTNAME}. Every field and pen around here pays its share to me, and the whole lot of this village answers to my word. | Notable introduction (rural, orc); preserve {CONVERSATION_HERO.FIRSTNAME} |
| `taom_enc_notable_rural_orc_3` | I am {CONVERSATION_HERO.FIRSTNAME}. The big boss gave me these lands to squeeze. I speak for this village, whether it likes it or not. | Notable introduction (rural, orc); preserve {CONVERSATION_HERO.FIRSTNAME} |

## Wanderers Stay On Their Side setting

- Status: pending project-lead translation pass.
- Source: [PR #1616](https://github.com/haterade22/TAOM/pull/1616).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_EnableWandererSideTowns` | Wanderers Stay On Their Side | MCM setting name |
| `taom_mcm_EnableWandererSideTowns_hint` | When ON (default), a new, dismissed or relocated wanderer goes to a town whose owner is on their side when such a town has room: an orc to an Evil town, a Gondor ranger to a Free one. Neutral wanderers and Neutral towns mix with everyone. A wanderer already standing in a wrong-side town stays until vanilla's daily swap picks them. When OFF, vanilla picks any town. | MCM hint |

## Seat of Seeing edge scroll and pan speed settings

- Status: pending project-lead translation pass.
- Source: [PR #1617](https://github.com/haterade22/TAOM/pull/1617).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_seat_mcm_edge` | Edge scroll | MCM setting name |
| `taom_seat_mcm_edge_hint` | While you are in the Seat with the cursor shown, moving the pointer to the edge of the window flies the view that way, faster the nearer the edge. It stops while you hold the middle mouse button, and while a menu or a popup has the focus. Default: on. | MCM hint |
| `taom_seat_mcm_pan_speed` | Seat pan speed | MCM setting name |
| `taom_seat_mcm_pan_speed_hint` | Multiplies how fast the view flies with the movement keys and the edge scroll in the Seat. 1 is the usual speed. Between 0.25 and 4. Default: 1. | MCM hint |

## Seat of Seeing cursor hint, changed English

- Status: pending project-lead translation pass.
- Source: [PR #1614](https://github.com/haterade22/TAOM/pull/1614).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- The English changed: a click on a panel button now presses it. All 12 language rows still say it gives a Move order (`check_stale_loc_rows.py --staged`); redo the rows and their cache entries.

| Key | English source | Context |
| --- | --- | --- |
| `taom_seat_mcm_cursor_hint` | While you are in the Seat and the order panel is open, a cursor shows and orders land where it points. Hold the middle mouse button to look around with the cursor hidden. A click on one of the panel's buttons presses it, as its number key does. Default: on. | MCM hint |

## Incident Voices: the map incident texts

- Status: pending project-lead translation pass.
- Source: [PR #1618](https://github.com/haterade22/TAOM/pull/1618).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_encounter_strings.xml`, the generated block between `INCIDENT-VOICES-BEGIN` and `INCIDENT-VOICES-END`. Every row in it is pending; `grep -c 'str_taom_inc\.' Main/_Module/ModuleData/taom_encounter_strings.xml` prints the count (571 on 2026-11-27).
- Keys: `taom_inc_<incident>_<all|free|shadow>_<title|desc|optN>` for the popup texts, and `taom_inc_voc_<scope>_<word>` for the vocabulary words the texts insert by people.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Context: the title, description and option buttons of the vanilla map incident popup, a fixed-size window. Keep a translation close to the English length.
- Preserve every `{VARIABLE}` exactly. The vocabulary words (`{GODS}`, `{HOLY_PLACE}`, `{HOLY_PERSON}`, `{COIN}`) are filled from the `voc_` rows, so translate each `voc_` row to fit the sentences that use it: `{GODS}` follows a preposition, `{HOLY_PLACE}` and `{HOLY_PERSON}` carry their own article, `{COIN}` is a mass noun.

## Seat of Seeing command with the mouse setting

- Status: pending project-lead translation pass.
- Source: [PR #1622](https://github.com/haterade22/TAOM/pull/1622).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_seat_mcm_command_mouse` | Command with the mouse | MCM setting name |
| `taom_seat_mcm_command_mouse_hint` | While you are in the Seat in a battle where you give orders, the mouse commands your companies: a left click on a soldier selects that soldier's company (Shift adds or removes one; a click on nothing clears when the order panel is closed), a right click on the ground moves the selected companies there, dragging with the right button draws their line, and a right click on an enemy sends them to charge it. A left drag selects the companies inside its box, and Ctrl and a number moves the selected companies' soldiers into that company. The cursor shows all the time, and every other battle key works as before. Default: on. | MCM hint |

## Seat of Seeing Ctrl and number transfer messages

- Status: pending project-lead translation pass.
- Source: [PR #1624](https://github.com/haterade22/TAOM/pull/1624).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_seat_transfer_refused` | Select the companies to move first. Ctrl and a number moves them into that company, which cannot be one of them. | Message when Ctrl and a number is pressed with no usable selection |
| `taom_seat_transfer_unavailable` | Troops cannot be moved between companies now. | Message when the troop transfer cannot run now |

## Lore greetings (PR #1631)

- Status: pending project-lead translation pass.
- Source: [PR #1631](https://github.com/haterade22/TAOM/pull/1631).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`, the block between the `Lore greetings` sentinel comments, written from `lore_greetings/lore_greetings.json` by `tools/harvest_lore_greeting_strings.py`. Every row in it is pending; `grep -c taom_loregreet_ Main/_Module/ModuleData/taom_module_strings.xml` prints the count (464 on 2026-11-28).
- Keys: `taom_loregreet_<speaker>_<listener>`, plus `_hostile` (the two are at war or on opposed sides) and `_first` (the first meeting with the player).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Context: what the speaker says to the listener when a conversation opens. The speaker and listener are named characters of the books (Thranduil to Legolas, Elrond to Aragorn); keep the register and the forms of address (Estel, sister-son) they use there.
- No placeholders.

## Realm power on the new-campaign screen (PR #1632)

- Status: pending project-lead translation pass.
- Source: [PR #1632](https://github.com/haterade22/TAOM/pull/1632).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/global_strings.xml` (the Advanced Start Options rows, which the main menu reads from that file only), and `taom_module_strings.xml` for the slider tooltip.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders. The slider names are the realm names, already translated.

| Key | English source | Context |
| --- | --- | --- |
| `taom_aso_cat_realm_power` | Realm power | Category heading on the new-campaign options screen |
| `taom_aso_name_fp_preset` | Realm power | Name of the preset list |
| `taom_aso_desc_fp_preset` | How strong the realms are in this campaign. Standard changes nothing, the two side presets set that side's realms to 150 percent of their usual strength, and Custom shows one slider per realm. Your own clan is never changed. | Tooltip of the preset list |
| `taom_aso_item_fp_standard` | Standard | List item |
| `taom_aso_item_desc_fp_standard` | Every realm at its usual strength. | List item tooltip |
| `taom_aso_item_fp_evil50` | Shadow +50% | List item; Shadow is the evil side |
| `taom_aso_item_desc_fp_evil50` | Every realm of the Shadow at 150 percent of its usual strength. | List item tooltip |
| `taom_aso_item_fp_free50` | Free Peoples +50% | List item; the Free Peoples are the good side |
| `taom_aso_item_desc_fp_free50` | Every realm of the Free Peoples at 150 percent of its usual strength. | List item tooltip |
| `taom_aso_item_fp_custom` | Custom | List item |
| `taom_aso_item_desc_fp_custom` | Set each realm yourself with the sliders below, from 50 to 200 percent. | List item tooltip |
| `taom_fp_slider_desc` | How strong this realm is, in percent of its usual strength: party size of its lords, garrisons, militia, volunteers and auto-resolved fights. 100 changes nothing. Your own clan is never changed. | Tooltip of each realm slider (`taom_module_strings.xml`) |

## Horde Plunder (#1645)

- Status: pending project-lead translation pass.
- Source: [issue #1645](https://github.com/haterade22/TAOM/issues/1645).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`, the `HordePlunder` block.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Preserve `{GRAIN}` exactly. "Apply To Player" and "Apply To AI Lords" match the wording of the other MCM groups.

| Key | English source | Context |
| --- | --- | --- |
| `taom_horde_plunder_food` | Your horde carries off {GRAIN} grain from the burning village. | Message shown when the player's raid loots a village; preserve {GRAIN} |
| `taom_mcm_group_horde_plunder` | Horde Plunder | MCM group name under World |
| `taom_mcm_EnableHordePlunder` | Enable Horde Plunder | MCM switch |
| `taom_mcm_EnableHordePlunder_hint` | When ON (default), Gundabad, the Misty Mountain Orcs, the Goblins and Blue Craig take more from each raid (more gold and loot, extra grain, more of their special resource) and their lords raid villages more often. The amounts are in configs/horde_plunder.json. When OFF, raids pay as for every other realm. | MCM switch tooltip |
| `taom_mcm_HordePlunderApplyToPlayer` | Apply To Player | MCM switch |
| `taom_mcm_HordePlunderApplyToPlayer_hint` | When ON (default), your own raids get the bonus when your culture is one of these realms. When OFF, your raids pay as normal (AI lords still get it if 'Apply To AI Lords' is on). | MCM switch tooltip |
| `taom_mcm_HordePlunderApplyToAi` | Apply To AI Lords | MCM switch |
| `taom_mcm_HordePlunderApplyToAi_hint` | When ON (default), AI lords of these realms get the raid bonus and choose raids more often. When OFF, they raid and loot as normal (you still get it if 'Apply To Player' is on). | MCM switch tooltip |

## Weapon Choice (#1666)

- Status: pending project-lead translation pass.
- Source: [issue #1666](https://github.com/haterade22/TAOM/issues/1666).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`, the rows harvested from `TaomSettings.cs` on 2026-11-29.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- "Polearm" is the weapon class (spear, pike, glaive); "sidearm" is the sword, axe or mace carried beside it. Keep the numbers as written.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_group_weapon_choice` | Weapon Choice | MCM group name under Battle Tactics |
| `taom_mcm_WeaponFavorBySituation` | Weapon Favour by Situation | MCM switch |
| `taom_mcm_WeaponFavorBySituation_hint` | An AI foot soldier who carries both a polearm and a sword, axe or mace picks between them by the fight. In a siege or sally-out he prefers the sidearm, because a spear or pike is a poor weapon in the press on the walls. In a field battle he prefers the one he is more skilled with. Soldiers who carry a bow or crossbow, riders and soldiers with a single melee weapon are not affected. Applies to both sides, your own troops included. The preference is set when a soldier's stats are computed, mostly as he enters the battle, so a change made during a battle shows fully in the next one. Default: on. | MCM hint |
| `taom_mcm_PolearmsAgainstCavalry` | Polearms Against Cavalry | MCM switch |
| `taom_mcm_PolearmsAgainstCavalry_hint` | In a field battle, when enemy melee cavalry rides at a foot formation, its soldiers who carry a polearm but hold a sword, axe or mace draw the polearm, and keep preferring it until the horse ride clear. A soldier with a shield draws only a polearm he can use beside it. Soldiers who are fleeing, mid-swing, carrying a banner or working a siege engine are not ordered to draw, and soldiers who carry a bow or crossbow are left out. Applies to both sides, your own troops included; never to you. Not active in a co-op session. Default: on. | MCM hint |
| `taom_mcm_WeaponSkillFavor` | Skill Favour | MCM slider |
| `taom_mcm_WeaponSkillFavor_hint` | How strongly a soldier in a field battle prefers the weapon he is more skilled with, polearm or sidearm. 1.00 is no preference; higher values make the choice firmer. Needs Weapon Favour by Situation. Default: 1.30. | MCM hint |
| `taom_mcm_SiegePolearmFavor` | Siege Polearm Favour | MCM slider |
| `taom_mcm_SiegePolearmFavor_hint` | How much a foot soldier still likes his polearm in a siege or sally-out. 1.00 is the engine's own choice; lower values send him to his sidearm more often. Needs Weapon Favour by Situation. Default: 0.50. | MCM hint |
| `taom_mcm_ChargePolearmFavor` | Charge Polearm Favour | MCM slider |
| `taom_mcm_ChargePolearmFavor_hint` | How strongly a foot soldier prefers his polearm while enemy cavalry rides at his formation. 1.00 is the engine's own choice; higher values keep the polearm in his hands. Needs Polearms Against Cavalry. Default: 3.00. | MCM hint |

## Minimum war length before a War of the Ring victory (#1665)

- Status: pending project-lead translation pass.
- Source: [issue #1665](https://github.com/haterade22/TAOM/issues/1665).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`, the two `taom_mcm_MomentumMinWarDays` rows.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Keep the numbers 84 and 168. "Victory" and "War of the Ring" match the wording of the other Momentum settings.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_MomentumMinWarDays` | Minimum War Days Before Victory | MCM slider under War of the Ring/Momentum |
| `taom_mcm_MomentumMinWarDays_hint` | Days the full War of the Ring must last before either side can win, by the threshold or by destroying the other side. A year is 84 days. Default 168 (two years). | MCM slider tooltip |

## The archers' lines inside a spear ring (#1652)

- Status: pending project-lead translation pass.
- Source: [issue #1652](https://github.com/haterade22/TAOM/issues/1652).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`, the two `BehaviorShelterInRing` rows.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Preserve `{TROOP_NAMES_BEGIN}`, `{?IS_PLURAL}`, `{?}`, `{\?}` and `{TROOP_NAMES_END}` exactly in the second row, as in the `taom_behavior_f6.set_spears` row beside it.

| Key | English source | Context |
| --- | --- | --- |
| `taom_behavior.shelter_in_ring` | Shelter inside the ring of spears and keep shooting | The sergeant's order text for AI archers who stand inside their spearmen's ring |
| `taom_behavior_f6.shelter_in_ring` | {TROOP_NAMES_BEGIN}{?IS_PLURAL} and {?}{\?}{TROOP_NAMES_END} are sheltering inside the ring of spears. | The battle feed line after the player hands those archers to the AI (F6) |

## Chariot troop and chariot harness names (2026-11-30, no issue)

- Status: pending project-lead translation pass.
- Source: the chariot work; the maintainer waived the public issue.
- Module: TAOM for the troop names; LOTRLOME_Armory for the six item names.
- English source: `Main/_Module/ModuleData/taom_troop_name_strings.xml` (the troops); the Armory's `ModuleData/Languages/loc_LOTRAOM_horses.xml` (the items; the lord's car row is written by `tools/apply_dwarf_chariot_armory.py --apply`).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Keep the bracketed culture tag (`[Rhûn]`, `[Erebor]`, and `[Ironpass]` on the Ram Chariot name) as the other troop and item names keep it. Khamûl is a proper name.

| Key | English source | Context |
| --- | --- | --- |
| `aom_rhun_khamul_black_chariot_name` | [Rhûn] Khamûl's Black Chariot | A level 46 chariot troop sold by the Elite Emissary |
| `aom_wainrider_raider_chariot_name` | [Rhûn] Wainrider Raider-Chariot | A level 26 chariot troop, the first of the Wainrider chariot line |
| `aom_wainrider_war_chariot_name` | [Rhûn] Wainrider War-Chariot | A level 31 chariot troop |
| `aom_wainrider_sun_chariot_name` | [Rhûn] Wainrider Sun-Chariot | A level 36 chariot troop |
| `aom_ironpass_ram_chariot_name` | [Ironpass] Ram Chariot | A level 36 dwarven chariot troop drawn by war rams |
| `aom_wainrider_swift_chariot_name` | [Rhûn] Wainrider Swift-Chariot | Existing key: the English text lost a stray "A" (`[ARhûn]`); check the translation's tag only |
| `taom_chariot_armour_dwarf_d` | [Erebor] Lord's War Chariot Plating | The harness item of the dwarven lord's chariot (cart and ram barding) |
| `taom_chariot_armour_rhun_black` | [Rhûn] Black Easterling Chariot Barding | A chariot harness item (cart and horse armour) |
| `taom_chariot_armour_rhun_raider` | [Rhûn] Raider Chariot Barding | A chariot harness item |
| `taom_chariot_armour_rhun_sun` | [Rhûn] Sun Chariot Barding | A chariot harness item |
| `taom_chariot_armour_rhun_lacquer` | [Rhûn] Lacquer Chariot Barding | A chariot harness item |
| `taom_chariot_armour_rhun_horned` | [Rhûn] Horned Chariot Barding | A chariot harness item |

## Lighten the Host (no issue, 2026-11-29)

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`, the `LightenTheHost` block.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- The option names (Animation Sampling, Character Detail, Cloth Simulation, Number of Ragdolls, Particle Detail, Shadow Type) follow the game's own Options screen in each language.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_group_lighten_the_host` | Lighten the Host | MCM group name under Performance |
| `taom_mcm_EnableLightenTheHost` | Lighten the Host | MCM switch |
| `taom_mcm_EnableLightenTheHost_hint` | When a field battle grows to the host size below, lower six of your graphics options for that battle only: Animation Sampling, Character Detail, Cloth Simulation, Number of Ragdolls, Particle Detail and Shadow Type, each to the level chosen below. Your own values come back when the battle ends; if the game closes during the battle, they come back at the next start. An option already at or below its level is left alone, and a change you make in Options during the battle is kept. Field battles and Custom Battles only, never sieges. Default Off. | MCM hint |
| `taom_mcm_LightenTheHostAgentThreshold` | Host Size (agents) | MCM slider |
| `taom_mcm_LightenTheHostAgentThreshold_hint` | How many people and mounts must be on the field at once before the options are lowered. Checked once a second, so reinforcements that bring a battle to this size lighten it too. Default 1500. | MCM hint |
| `taom_mcm_LightenTheHostAnimationSampling` | Animation Sampling in Great Battles | MCM dropdown |
| `taom_mcm_LightenTheHostAnimationSampling_hint` | The Animation Sampling option used while a battle is lightened. 'Leave as is' keeps yours. Default Low. | MCM hint |
| `taom_mcm_LightenTheHostCharacterDetail` | Character Detail in Great Battles | MCM dropdown |
| `taom_mcm_LightenTheHostCharacterDetail_hint` | The Character Detail option used while a battle is lightened. 'Leave as is' keeps yours. Default Low. | MCM hint |
| `taom_mcm_LightenTheHostClothSimulation` | Cloth Simulation in Great Battles | MCM dropdown |
| `taom_mcm_LightenTheHostClothSimulation_hint` | The Cloth Simulation option used while a battle is lightened. 'Leave as is' keeps yours. Default Off. | MCM hint |
| `taom_mcm_LightenTheHostRagdolls` | Ragdolls in Great Battles | MCM dropdown |
| `taom_mcm_LightenTheHostRagdolls_hint` | The Number of Ragdolls option used while a battle is lightened: how many falling bodies use full physics at once. 'Leave as is' keeps yours. Default 3. | MCM hint |
| `taom_mcm_LightenTheHostParticleDetail` | Particle Detail in Great Battles | MCM dropdown |
| `taom_mcm_LightenTheHostParticleDetail_hint` | The Particle Detail option used while a battle is lightened. 'Leave as is' keeps yours. Default Low. | MCM hint |
| `taom_mcm_LightenTheHostShadowType` | Shadow Type in Great Battles | MCM dropdown |
| `taom_mcm_LightenTheHostShadowType_hint` | The Shadow Type option used while a battle is lightened. 'Static Only' keeps the shadows of buildings and trees and takes away the moving ones of soldiers; 'None' takes away all shadows. 'Leave as is' keeps yours. Default Leave as is. | MCM hint |

## Company cards and Large Battles MCM hints, changed English

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- The English changed: `taom_seat_mcm_company_cards_hint` now describes Shift-click range selection (instead of Ctrl or Shift toggling one card), and `taom_mcm_EnableLargeBattles_hint` clarifies that Custom Battle siege setups also get the raised army size limit with extra soldiers arriving as reinforcements.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_seat_mcm_company_cards_hint` | While you are in the Seat in a battle, a row of cards along the bottom of the screen shows each of your companies: its soldiers, how much of its strength is left, its morale, the ammunition of a ranged company, its role and tier, and a + while reinforcements have just joined it. Click a card to select that company, Ctrl-click to add or remove one, Shift-click to select a range from the last clicked card, and double-click to fly the view to it. While the cards show, the order panel hides its own company cards. Default: on. | MCM hint |
| `taom_mcm_EnableLargeBattles_hint` | Lets field battles and Custom Battle field battles start with more soldiers than the Battle Size option allows. The game holds a fixed number of units in a battle and a horse counts as a unit, so the limit is in slots: a foot soldier takes one, a rider two. Siege and sally-out battle sizes are unchanged, though Custom Battle siege setups also get the raised army size limit, with the extra soldiers arriving as reinforcements. Singleplayer only: in a co-op session the usual size applies. Heavy on the CPU and the memory of the PC. Default: off. | MCM hint |

## Troop Roles: the marksman lines, the beast role and its two weights (#1649, 2026-11-30)

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Placeholder: `{PERCENT}`, a whole number.

| Key | English source | Context |
| --- | --- | --- |
| `taom_troop_trait_marksman_reload` | Quick hands: reloads {PERCENT}% faster | A trait line under "Role" on a troop's encyclopedia page |
| `taom_troop_trait_marksman_reload_slow` | Slow hands: reloads {PERCENT}% slower | The same line for a negative value |
| `taom_troop_trait_marksman_accuracy` | Steady aim: {PERCENT}% less missile spread | A trait line under "Role" on a troop's encyclopedia page |
| `taom_troop_trait_marksman_accuracy_poor` | Unsteady aim: {PERCENT}% more missile spread | The same line for a negative value |
| `taom_troop_trait_marksman_range` | Long shot: shoots from up to {PERCENT}% farther away | A trait line under "Role" on a troop's encyclopedia page, for Marksmen (the function `longbowman`): under the computer's control they judge a target in range from up to that percent farther away than an archer with the same bow, and their arrows fly as before. "Up to" stays in the translation: a bow that is already at its limit gains less. New in #1680 |
| `taom_troop_weight_extraheavy` | Extra Heavy | A troop's weight in its role name, as in "Extra Heavy Beast" (a troll, a war elephant) |
| `taom_troop_weight_colossal` | Colossal | A troop's weight in its role name, as in "Colossal Beast" (a mumak) |
| `taom_troop_function_beast` | Beast | A troop's function in its role name |
| `taom_troop_trait_bonus_beast` | Against beasts: +{PERCENT}% damage | A trait line under "Role" on a troop's encyclopedia page |

## Troop Roles: culture specialties on the troop and kingdom pages (#1670, 2026-12-01)

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Placeholders: `{TIER}` is "Uncommon", "Rare", "Legendary" or "Unique" (the four tier keys below; #1671 replaced "Specialist" by the first two, and #1716 added "Unique"); `{ROLES}` is one role or a comma-joined list of roles (vanilla's comma, `kfdxjIad`); `{WEIGHT}` is a weight name such as "Heavy". Keep each exactly.
- Length: the marker row under "Role" is 290 px wide at 18 px; "Legendary role" is about 102 px in English.

| Key | English source | Context |
| --- | --- | --- |
| `taom_troop_tier_uncommon` | Uncommon | A tier name, the lowest of the four (#1671; shown in green) |
| `taom_troop_tier_rare` | Rare | A tier name, the second of four (#1671; it replaces `taom_troop_tier_specialist`, shown in purple) |
| `taom_troop_tier_legendary` | Legendary | A tier name, the third of four |
| `taom_troop_tier_unique` | Unique | A tier name, the highest (#1716); the row of a culture's unique troops reads "Unique: Beast, Assassin, <troop names>" |
| `taom_troop_tier_marker` | {TIER} role | The coloured row under "Role" on a troop's encyclopedia page, as in "Legendary role" |
| `taom_troop_tier_row` | {TIER}: {ROLES} | A hover line on a troop page and a row on a kingdom page, as in "Legendary: Melee Infantry, Shieldbearer" |
| `taom_troop_specialty_weight` | {WEIGHT} troops | A weight named as a role, as in "Rare: Heavy troops" |
| `taom_troop_specialties_title` | Specialist roles | The heading of the section on a kingdom's encyclopedia page |

## Troop Roles: the assassin mark on the troop and kingdom pages (#1670 slice 2, 2026-12-01)

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Length: the marker row under "Role" is 290 px wide at 18 px; "Assassin, Legendary role" is the longest English form.

| Key | English source | Context |
| --- | --- | --- |
| `taom_troop_assassin` | Assassin | A mark some troops carry beside their role, shown alone ("Assassin") or before the tier ("Assassin, Legendary role") on a troop page, and in a list of roles on a kingdom page ("Rare: Archer, Assassin") |

## Troop Roles: the war machine on the troop page (#1670 slice 3, 2026-12-01)

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Placeholders: `{PERCENT}` is a whole number. Keep it exactly, and keep the `%` after it.

| Key | English source | Context |
| --- | --- | --- |
| `taom_troop_function_machinery` | Machinery | A function name. It follows a weight in the role name under "Role" on a troop's encyclopedia page, as in "Heavy Machinery" (the crew of a war machine such as a ballista; no troop has it yet, and the chariots are Charioteers). The English was "War Machine" until #1671 and "Charioteer" from #1671 until slice 2 of #1671 split the role in two |
| `taom_troop_function_charioteer` | Charioteer | A function name, as in "Heavy Charioteer" (a chariot of Rhun or a ram chariot of the Iron Hills). New in #1671 slice 2 |
| `taom_troop_trait_ram` | Ram charge: +{PERCENT}% damage to whatever it runs down | A trait line under "Role" on a troop's encyclopedia page: the chariot's horses hit harder when they run into a man, a horse or a beast |
| `taom_troop_trait_mount_weak` | Its animals are weak to missiles: they take {PERCENT}% more damage | A trait line under "Role" on a troop's encyclopedia page: arrows and bolts hurt the chariot's horses more |
| `taom_troop_trait_shield_break` | Shield breaker: +{PERCENT}% damage to a shield that blocks its melee blow | A trait line under "Role" on a troop's encyclopedia page, for Shock Infantry and Berserkers: their melee blows wear a shield down faster. New in #1675 |

## Troop Roles: nine functions, role codes and the Troops section (#1671, 2026-12-01)

- Status: pending project-lead translation pass.
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Length: a role code sits at the top left of a troop tree card in two fixed-width holders (11 px a capital plus 2, an estimate), so a translated code should stay at one to three capitals.
- Changed English (the key exists, its default was edited in place, so its 12 translations are stale): `taom_troop_function_line` (Line Infantry to Melee Infantry), `taom_troop_function_bowman` (Bowman to Archer), `taom_troop_function_machinery` (War Machine to Charioteer, then Charioteer to Machinery in #1671 slice 2, in its row above; each language file holds only its English seed row, seeded 2026-12-01, so nothing is stale), and the hints `taom_troop_roles_mcm_enabled_hint` and `taom_troop_roles_mcm_player_formations_hint`, which name the functions.
- #1691 (2026-12-02) renamed three functions: Lancer is Shock Cavalry again, Cuirassier is Melee Cavalry again and Longbowman is Marksman. It removed Guard (now Shieldbearer) and Cataphract (now Shock Cavalry) with their codes. Every language file held only the English seed of these rows, so nothing was translated and nothing is stale.

| Key | English source | Context |
| --- | --- | --- |
| `taom_fui_troops` | Troops | The heading of a section on the kingdom selection screen, after the Difficulty line, over one row for each tier |
| `taom_troop_function_beast_rider` | Beast Rider | A function name, as in "Medium Beast Rider" under "Role" on a troop page |
| `taom_troop_function_outrider` | Outrider | A function name |
| `taom_troop_function_mounted_skirmisher` | Mounted Skirmisher | A function name |
| `taom_troop_function_pike` | Pike Infantry | A function name |
| `taom_troop_function_shieldbearer` | Shieldbearer | A function name |
| `taom_troop_function_dual_wielder` | Dual Wielder | A function name |
| `taom_troop_function_hybrid_archer` | Hybrid Archer | A function name |
| `taom_troop_function_longbowman` | Marksman | A function name: an archer with a long bow who shoots from farther away than other archers. The English was "Longbowman" until #1691 |
| `taom_troop_function_shock_cavalry` | Shock Cavalry | A function name: riders with a lance or a spear who hit hardest in the charge. The English was "Lancer" from #1671 to #1691 |
| `taom_troop_function_melee_cavalry` | Melee Cavalry | A function name: riders who stay in the fight with sword, axe or mace. The English was "Cuirassier" from #1671 to #1691 |
| `taom_troop_role_code_line` | MI | The role code of Melee Infantry, a short code on a troop tree card |
| `taom_troop_role_code_shock` | SI | The role code of Shock Infantry |
| `taom_troop_role_code_spear` | SP | The role code of Spear Infantry |
| `taom_troop_role_code_pike` | PK | The role code of Pike Infantry |
| `taom_troop_role_code_shieldbearer` | SB | The role code of a Shieldbearer |
| `taom_troop_role_code_berserker` | B | The role code of a Berserker |
| `taom_troop_role_code_dual_wielder` | DW | The role code of a Dual Wielder |
| `taom_troop_role_code_skirmisher` | SK | The role code of a Skirmisher |
| `taom_troop_role_code_bowman` | AR | The role code of an Archer |
| `taom_troop_role_code_longbowman` | MK | The role code of a Marksman |
| `taom_troop_role_code_crossbowman` | XB | The role code of a Crossbowman |
| `taom_troop_role_code_hybrid_archer` | HYA | The role code of a Hybrid Archer |
| `taom_troop_role_code_shock_cavalry` | SC | The role code of Shock Cavalry |
| `taom_troop_role_code_melee_cavalry` | MC | The role code of Melee Cavalry |
| `taom_troop_role_code_outrider` | OR | The role code of an Outrider |
| `taom_troop_role_code_horse_archer` | HA | The role code of a Horse Archer |
| `taom_troop_role_code_mounted_skirmisher` | MS | The role code of a Mounted Skirmisher |
| `taom_troop_role_code_beast_rider` | BR | The role code of a Beast Rider |
| `taom_troop_role_code_beast` | BE | The role code of a Beast |
| `taom_troop_role_code_machinery` | MA | The role code of Machinery (the crew of a war machine; no troop has it yet). It was CH until #1671 slice 2; each language file holds only its English seed row, seeded 2026-12-01 |
| `taom_troop_role_code_charioteer` | CH | The role code of a Charioteer (a chariot of Rhun or a ram chariot of the Iron Hills). New in #1671 slice 2 |
| `taom_troop_role_code_support` | SU | The role code of a Support troop |
| `taom_troop_role_code_commander` | CO | The role code of a general's commander role |
| `taom_troop_role_code_captain` | CP | The role code of a captain, shown for a hero |
| `taom_troop_role_code_assassin` | A | The second code beside a role code, for a troop with the assassin mark |

## Interface tour (#882)

- Status: pending project-lead translation pass.
- Source: [#882](https://github.com/haterade22/TAOM/issues/882), [first-use-hints.md](../features/first-use-hints.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Preserve `{TAOM_CAREER_ABILITY_KEY}` exactly: the game puts the name of the bound key there.
- The six `taom_str_campaign_tutorial_*` keys: in the English source the row id is `str_campaign_tutorial_title.<hint id>` or `str_campaign_tutorial_description.<hint id>` (the game finds the row by that id) and the key is inside the text. A language file row uses the key as its id with the translated text, as the `taom_str_faction_*` rows do.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_group_interface_tour` | Interface Tour | Mod options group name |
| `taom_mcm_InterfaceTourOffer` | Offer the Interface Tour | Mod options switch label |
| `taom_mcm_InterfaceTourOffer_hint` | When you load a campaign that has not taken or declined the tour, ask whether you want it. No thanks is kept for that campaign. The tour is a set of short hints that point out the screens and controls this mod adds, each shown once when you reach its screen. Off = never ask in any campaign; the button below still starts the tour. Applies immediately. Default: on. | Mod options switch tooltip |
| `taom_mcm_StartInterfaceTourAction` | Start the Interface Tour | Mod options button label |
| `taom_mcm_StartInterfaceTourAction_button` | Start | Text on the mod options button |
| `taom_mcm_StartInterfaceTourAction_hint` | Starts the interface tour in the loaded campaign from the first hint, also when you have already seen some or all of the hints. It also turns on Bannerlord's own tutorial hints option, which the tour needs. Requires a loaded campaign. | Mod options button tooltip |
| `taom_hints_offer_title` | A Tour of the Interface | Title of the tour offer popup |
| `taom_hints_offer_body` | Tales From the Age of Men adds screens and controls that Bannerlord does not have. Would you like short hints that point them out as you play? Each hint shows once, when you reach the screen it belongs to. If Bannerlord's tutorial hints are off in the game options, this turns them on. If you answer No thanks, this campaign does not ask again. You can start the tour at any time, or turn this offer off for every campaign, under Interface Tour in the mod options. | Body of the tour offer popup |
| `taom_hints_offer_accept` | Show me | First button of the offer popup: accepts the tour |
| `taom_hints_offer_decline` | No thanks | Second button of the offer popup, also run by Escape: this campaign does not ask again |
| `taom_hints_start_done` | The interface tour is on. A hint appears when you open a screen it covers. | Message after the mod options button started the tour |
| `taom_hints_start_no_campaign` | Load a campaign to start the interface tour. | Message when the button is pressed with no campaign loaded |
| `taom_hints_start_unavailable` | The interface tour is not available in this session. | Message when the button is pressed in a co-op session |
| `taom_hints_start_failed` | The interface tour could not start. The TAOM log has the reason. | Message when the tutorial system did not start |
| `taom_str_campaign_tutorial_title.TaomCareerButtonHint` | Your Career | Hint bubble title, character page |
| `taom_str_campaign_tutorial_description.TaomCareerButtonHint` | Your hero follows a career, with choices and a battle ability of its own. Click Career to open its page. | Hint bubble text, character page |
| `taom_str_campaign_tutorial_title.TaomCareerPageHint` | Career Choices | Hint bubble title, career page |
| `taom_str_campaign_tutorial_description.TaomCareerPageHint` | Each diamond is a choice. Click one to take it with a career point. Until you leave the page, a second click gives the point back. You earn career points as your hero gains levels. What you have taken is listed under Active Effects. Close the page when you are done. | Hint bubble text, career page |
| `taom_str_campaign_tutorial_title.TaomCareerAbilityHint` | Career Ability | Hint bubble title, in a battle |
| `taom_str_campaign_tutorial_description.TaomCareerAbilityHint` | Your career gives you an ability in battle. Press {TAOM_CAREER_ABILITY_KEY} to use it. It then needs a short while before it is ready again; the career disc on the battle display shows when. | Hint bubble text, in a battle; preserve {TAOM_CAREER_ABILITY_KEY} |

## Longer sieges and kingdom production (#1688, #1689)

- Status: pending project-lead translation pass. The 12 language files hold English seed rows.
- Source: [#1688](https://github.com/haterade22/TAOM/issues/1688), [#1689](https://github.com/haterade22/TAOM/issues/1689), [siege-clock.md](../features/siege-clock.md), [fort-production.md](../features/fort-production.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Changed English: `taom_mcm_ArmyDefenderPriority_hint` is new text since the target ladder ("How strongly AI kingdoms prefer to defend their own settlements over attacks abroad. ..."). CNs and CNt still hold the translation of the old text, in the row and in the cache; the other ten rows hold the new English. `taom_faction_dominion_of_mordor_desc` now says "the farmlands of Nurn" where it named the removed feat "Nurn Farmlands"; read the translated rows, most may already be right.
- Retired: `taom_feat_mor_gp`, `taom_feat_mor_gp_desc` and `taom_faction_dominion_of_mordor_bonus_2`, from the English file, the language files and the cache.

| Key | English source | Context |
| --- | --- | --- |
| `taom_faction_dominion_of_isengard_bonus_10` | +40% village war goods production: iron and wood (Forges of Isengard) | Faction card bonus line, Isengard |
| `taom_faction_dominion_of_mordor_bonus_11` | +15% village food and war goods production (Forges and Farmlands) | Faction card bonus line, Mordor |
| `taom_faction_kingdom_of_rohan_bonus_7` | +15% village horse and pack animal production (Horse Herds of the Mark) | Faction card bonus line, Rohan |
| `taom_faction_stewardship_of_gondor_bonus_7` | +15% village food production (Granaries of the South) | Faction card bonus line, Gondor |
| `taom_feat_mor_fwp` | Forges and Farmlands | Culture feat name, Mordor |
| `taom_feat_mor_fwp_desc` | Food and war goods (iron, wood) production increased by 15%. | Culture feat text, Mordor |
| `taom_feat_gon_fp` | Granaries of the South | Culture feat name, Gondor |
| `taom_feat_gon_fp_desc` | Food production increased by 15%. | Culture feat text, Gondor |
| `taom_feat_roh_hp` | Horse Herds of the Mark | Culture feat name, Rohan (the Mark is Rohan) |
| `taom_feat_roh_hp_desc` | Horse and pack animal production increased by 15%. | Culture feat text, Rohan |
| `taom_feat_ise_wp` | Forges of Isengard | Culture feat name, Isengard |
| `taom_feat_ise_wp_desc` | War goods (iron, wood) production increased by 40%. | Culture feat text, Isengard |
| `taom_siege_rations` | Siege rations | Line of the food change tooltip of a besieged town |
| `taom_siege_forage` | Siege foraging | Line of the food consumption tooltip of a besieging AI party |

## Troop Roles: the role effects (#1690, 2026-12-02)

- Status: pending project-lead translation pass. The English rows are seeded in all 12 languages.
- Source: [#1690](https://github.com/haterade22/TAOM/issues/1690), [role-effects.md](../features/role-effects.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- Placeholders: `{STEP}` and `{CAP}` are numbers with at most two decimals, written with a point; `{SECONDS}` and `{PERCENT}` are whole numbers. Keep each one exactly, and keep a `%` that follows it.

| Key | English source | Context |
| --- | --- | --- |
| `taom_troop_roles_mcm_effects` | Enable Role Effects | Mod options switch label, in the group Troop Roles |
| `taom_troop_roles_mcm_effects_hint` | Some troops leave an effect on the men they hit. Berserkers make them bleed, the points of spears, pikes, crossbow bolts and marksmen's arrows puncture them, and shock infantry and crossbowmen dent their armour for every attacker. The blades of Dol Guldur, the Snow Orcs and the spider riders, the bite of the great spiders, and the arrows of orcs, goblins, Dol Guldur and the Serpent archers poison the men they wound, without stacking and never taking the last point of health. Archers and crossbowmen drain the morale of the men they shoot, but not of men with shields in a shield wall, and orcs, goblins and Uruks drain it with their melee blows. Spearmen, pikemen and skirmishers slow the mount of a rider they hit. Each hit adds to the effect up to a limit, and it ends a few seconds after the last hit. Riders can unsteady a man on foot when they charge him or strike him from the saddle: for a few seconds he fears more and hits weaker. Shieldbearers in a shield wall or a square are not ridden down by the weight of a horse that meets them from the front. Beasts know no fear and may become reckless when they kill. A shock infantryman with a mace can also knock a man down. So can the wheels of a chariot at speed, and you are no exception on foot. Your career adds an effect to your own hits and a smaller one to those of your party's soldiers. Enemies do the same to you: you bleed, you are poisoned, your armour is dented, your mount is slowed and a charge leaves you unsteadied, and your screen shows each effect while it lasts. Only your morale is safe. Takes effect in the next battle. | The hint of that switch |
| `taom_troop_trait_poison_blade` | Poisoned strikes: {DPS} damage a second for {SECONDS} s | Trait line on a troop's page, beside "Poisoned missiles": his melee blows and a spider's bite. `{DPS}` has at most two decimals, `{SECONDS}` is whole |
| `taom_troop_trait_bleed` | Bleeding wounds: each melee hit costs the man {STEP} health a second for {SECONDS} s, and more hits raise it to {CAP} a second | A trait line under "Role" on a troop's encyclopedia page, for Berserkers. `{STEP}` and `{CAP}` are health a second, `{SECONDS}` is a time |
| `taom_troop_trait_sunder` | Dents armour: each melee or missile hit takes {STEP}% of the man's armour for {SECONDS} s, and more hits raise it to {CAP}%. Every attacker gains by it | A trait line as above, for Shock Infantry. `{STEP}` and `{CAP}` are percents of the armour |
| `taom_troop_trait_stun` | Stun: a {PERCENT}% chance that a hard hit with a mace or a hammer knocks a man down | A trait line as above, for Shock Infantry |
| `taom_troop_trait_suppress` | Suppressing fire: each missile that hits a man or his shield costs him up to {STEP} morale a second for {SECONDS} s, and more hits raise it to {CAP} a second. Seasoned men lose less. A shield wall shuts it out | A trait line as above, for the archer roles. `{STEP}` and `{CAP}` are morale a second; "seasoned" means men of a high tier |
| `taom_troop_trait_puncture` | Puncture: each wound by a point, a thrust, an arrow or a bolt, costs the man {STEP} health a second for {SECONDS} s, and more raise it to {CAP} a second | A trait line as above, for spears, pikes and crossbows (2026-12-03, [#1719](https://github.com/haterade22/TAOM/issues/1719)). "Punctures" is a deep thrust that bleeds a little |
| `taom_troop_trait_wheels` | Knockdown: wheels at speed have a {CHANCE}% chance to floor a man beside the cart | A trait line as above, for chariots (#1719). Knockdown is the effect's name on every screen, as Stun and Puncture are. |
| `taom_troop_trait_charge_defence` | Stands against horses: behind his shield in a Shield Wall or a Square, the weight of a horse alone does not floor him from the front | A trait line of Shieldbearers (#1720). Shield Wall and Square are the game's formation orders; use the game's own names. The force of the charge can still floor him. |
| `taom_troop_trait_fearless` | Fearless: nothing lowers his morale, and he never routs | A trait line of the beasts (#1719). To rout is to break and flee in fear; he still obeys a retreat order. |
| `taom_troop_trait_reckless` | Reckless: each kill gives him {MORALE} morale, and the bolder he is, the sooner it makes him reckless for {SECONDS} s: he obeys no order, hits {DAMAGE}% harder and swings {SWING}% faster, and each kill adds {MORE} s, up to {CAP} s in all | A trait line of the beasts (#1719). `{MORE}` and `{CAP}` are seconds. |
| `taom_effect_msg_reckless` | {TROOP} is reckless: he obeys no order until his rage ends | A battle message (#1719). `{TROOP}` is the troop's name. |
| `taom_troop_trait_terror` | Terror: a kill shakes the dead man's comrades {PERCENT}% more | A trait line of the beasts (#1720). It is about the morale of the men beside the dead man, not about the dead man. |
| `taom_troop_trait_thick_skin` | Thick skin: weapons and missiles do {PERCENT}% less damage | A trait line of a race that takes less damage from every blow (#1720): trolls, and where the race data says so also others. |
| `taom_troop_trait_woodland_forest` | Woodland cover: {PERCENT}% less damage from missiles in a forest | A trait line of archers and rangers (#1720). Forest is the ground of the battle. |
| `taom_troop_trait_woodland_forest_night` | Woodland cover: {PERCENT}% less damage from missiles in a forest or at night | The same line for goblin archers: the cover also holds in a night battle. |
| `taom_troop_trait_unsteady` | Unsteadies: {CHANCE}% of his charges and blows from the saddle shake a man on foot. He loses up to {MORALE} morale, and for {SECONDS} s he fears {FEAR}% more and his melee blows are {MELEE}% weaker | A trait line of the riders (#1719). Unsteadied is the effect's name on every screen. |
| `taom_troop_trait_demoralize` | Demoralises: each melee hit costs the man up to {STEP} morale a second for {SECONDS} s, and more hits raise it to {CAP} a second. Seasoned men lose less | A trait line as above, for orcs, goblins and Uruks |
| `taom_troop_trait_slow` | Slows mounts: each hit that wounds a rider or his mount takes {STEP}% of the mount's speed for {SECONDS} s, up to {CAP}% in all. It shows when riders pass through or ride away | A trait line as above, for spearmen, pikemen and skirmishers. 'Mount' is any animal that a man rides: a horse, a camel, a warg, a spider, a ram or an elk. The last sentence says where a player sees it: not in a closed formation of riders |
| `taom_troop_trait_shield_wall` | Shield wall: {PERCENT}% less damage from missiles while his formation is in the shield wall | A trait line as above, for Shieldbearers: it holds while the order Shield Wall stands. `{PERCENT}` is the share of a missile's damage that he does not take |
| `taom_career_battle_hero` | Your career adds to your own hits: | A heading on the career screen, in 'Active Effects'. The effect lines of the hero's own blows and missiles follow it (the `taom_troop_trait_*` lines) |
| `taom_career_battle_troops` | Your career adds to the hits of your party's soldiers: | The second heading there. The effects that the career adds to each soldier of the party, beside the ones of his own troop role |
| `taom_effect_bar_name_bleed` | Bleeding | The name of an effect on the player, in the effect bar of a battle. At most about 16 letters fit |
| `taom_effect_bar_name_poison` | Poisoned | The name of an effect on the player, in the effect bar of a battle. At most about 16 letters fit |
| `taom_effect_bar_name_sunder` | Armour dented | The name of an effect on the player, in the effect bar of a battle. At most about 16 letters fit |
| `taom_effect_bar_name_slow` | Mount slowed | The name of an effect on the player, in the effect bar of a battle. At most about 16 letters fit |
| `taom_effect_bar_name_unsteady` | Unsteadied | A row of the player's effect bar as the four beside it (#1719). The same word as in the trait line of the riders. At most about 16 letters fit. |
| `taom_effect_bar_strength_dps` | {VALUE} health a second | The second line of a row in the effect bar, small. `{VALUE}` is a number |
| `taom_effect_bar_strength_sunder` | {VALUE}% less armour | The second line of a row in the effect bar, small. `{VALUE}` is a number |
| `taom_effect_bar_strength_slow` | {VALUE}% slower | The second line of a row in the effect bar, small. `{VALUE}` is a number |
| `taom_effect_bar_strength_unsteady` | {VALUE}% weaker blows | How much weaker the player's own melee blows are. {VALUE} is a whole percent. |
| `taom_effect_bar_seconds` | {SECONDS} s | The time left of an effect in the effect bar. `{SECONDS}` is a whole number, `s` is seconds |
| `taom_effect_bar_msg_bleed` | You are bleeding | One line in the message log when the effect starts |
| `taom_effect_bar_msg_poison` | You are poisoned | One line in the message log when the effect starts |
| `taom_effect_bar_msg_sunder` | Your armour is dented | One line in the message log when the effect starts |
| `taom_effect_bar_msg_slow` | Your mount is slowed | One line in the message log when the effect starts |
| `taom_effect_bar_msg_unsteady` | You are unsteadied | The message when that row starts, as its four neighbours. |

## Garrisons: rank, quarters, levy and the seven garrison traits (#1688)

- Status: pending project-lead translation pass. The 12 language files hold English seed rows.
- Source: [#1688](https://github.com/haterade22/TAOM/issues/1688), [garrison-strength.md](../features/garrison-strength.md), [cultural-feats.md](../features/cultural-feats.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders. The seven trait names in brackets on the cards are the feat names: use the same word in both.

| Key | English source | Context |
| --- | --- | --- |
| `taom_faction_anduin_vale_bonus_2` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Anduin Vale |
| `taom_faction_clans_of_dunland_bonus_6` | -15% garrison size limit (Few Defenders) | Faction card bonus line, Clans of Dunland |
| `taom_faction_clans_of_dunland_bonus_7` | -20% garrison food use (Lean Rations) | Faction card bonus line, Clans of Dunland |
| `taom_faction_dominion_of_isengard_bonus_11` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Dominion of Isengard |
| `taom_faction_dominion_of_isengard_bonus_12` | +25% garrison food use (Hungry Garrisons) | Faction card bonus line, Dominion of Isengard |
| `taom_faction_dominion_of_isengard_bonus_13` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Dominion of Isengard |
| `taom_faction_dominion_of_mordor_bonus_12` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Dominion of Mordor |
| `taom_faction_dominion_of_mordor_bonus_13` | +25% garrison food use (Hungry Garrisons) | Faction card bonus line, Dominion of Mordor |
| `taom_faction_goblins_of_goblin_town_bonus_6` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Goblins of Goblin Town |
| `taom_faction_goblins_of_goblin_town_bonus_7` | +25% garrison food use (Hungry Garrisons) | Faction card bonus line, Goblins of Goblin Town |
| `taom_faction_goblins_of_goblin_town_bonus_8` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Goblins of Goblin Town |
| `taom_faction_goblins_of_blue_craig_bonus_6` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Goblins of Blue Craig |
| `taom_faction_golden_realm_of_rhun_bonus_7` | +15% garrison wages (Paid Guards) | Faction card bonus line, Golden-Realm of Rhun |
| `taom_faction_havens_of_umbar_bonus_7` | +15% garrison size limit (Strong Walls) | Faction card bonus line, Havens of Umbar |
| `taom_faction_havens_of_umbar_bonus_8` | +15% garrison wages (Paid Guards) | Faction card bonus line, Havens of Umbar |
| `taom_faction_high_kingdom_of_lindon_bonus_6` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, High Kingdom of Lindon |
| `taom_faction_high_kingdom_of_lindon_bonus_7` | -20% garrison food use (Lean Rations) | Faction card bonus line, High Kingdom of Lindon |
| `taom_faction_khudorom_of_khand_bonus_8` | -20% garrison food use (Lean Rations) | Faction card bonus line, Khudorom of Khand |
| `taom_faction_kingdom_of_angaladh_bonus_2` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Kingdom of Angáladh |
| `taom_faction_kingdom_of_arthedain_bonus_5` | -15% garrison size limit (Few Defenders) | Faction card bonus line, Kingdom of Arthedain |
| `taom_faction_kingdom_of_cardolan_bonus_5` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Kingdom of Cardolan |
| `taom_faction_kingdom_of_dale_bonus_7` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Kingdom of Dale |
| `taom_faction_kingdom_of_dorwinion_bonus_2` | +15% garrison wages (Paid Guards) | Faction card bonus line, Kingdom of Dorwinion |
| `taom_faction_kingdom_of_erebor_bonus_8` | +15% garrison size limit (Strong Walls) | Faction card bonus line, Kingdom of Erebor |
| `taom_faction_kingdom_of_ered_duin_bonus_6` | +15% garrison size limit (Strong Walls) | Faction card bonus line, Kingdom of Ered Luin |
| `taom_faction_kingdom_of_imladris_bonus_6` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Kingdom of Imladris |
| `taom_faction_kingdom_of_imladris_bonus_7` | -20% garrison food use (Lean Rations) | Faction card bonus line, Kingdom of Imladris |
| `taom_faction_kingdom_of_lasgalen_bonus_6` | -15% garrison size limit (Few Defenders) | Faction card bonus line, Kingdom of Lasgalen |
| `taom_faction_kingdom_of_lasgalen_bonus_7` | -20% garrison food use (Lean Rations) | Faction card bonus line, Kingdom of Lasgalen |
| `taom_faction_kingdom_of_lothlorien_bonus_7` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Kingdom of Lothlorien |
| `taom_faction_kingdom_of_moria_bonus_7` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Orcs of the Misty Mountains |
| `taom_faction_kingdom_of_moria_bonus_8` | +25% garrison food use (Hungry Garrisons) | Faction card bonus line, Orcs of the Misty Mountains |
| `taom_faction_kingdom_of_rhudaur_bonus_5` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Kingdom of Rhudaur |
| `taom_faction_kingdom_of_rohan_bonus_8` | -15% garrison size limit (Few Defenders) | Faction card bonus line, Kingdom of Rohan |
| `taom_faction_kingdom_of_rohan_bonus_9` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Kingdom of Rohan |
| `taom_faction_kingdom_of_south_rhovanion_bonus_4` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Kingdom of South Rhovanion |
| `taom_faction_overlordship_of_dol_guldur_bonus_8` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Overlordship of Dol Guldur |
| `taom_faction_overlordship_of_dol_guldur_bonus_9` | +25% garrison food use (Hungry Garrisons) | Faction card bonus line, Overlordship of Dol Guldur |
| `taom_faction_overlordship_of_dol_guldur_bonus_10` | +50% walls against AI armies, the people eat 50% less in a siege, homeland only (Last Stronghold) | Faction card bonus line, Overlordship of Dol Guldur |
| `taom_faction_overlordship_of_gundabad_bonus_10` | +25% garrison food use (Hungry Garrisons) | Faction card bonus line, Overlordship of Gundabad |
| `taom_faction_overlordship_of_gundabad_bonus_9` | +1 garrison recruit a day (Ready Muster) | Faction card bonus line, Overlordship of Gundabad |
| `taom_faction_stewardship_of_gondor_bonus_8` | +15% garrison size limit (Strong Walls) | Faction card bonus line, Stewardship of Gondor |
| `taom_faction_taskralan_of_harwan_bonus_10` | -20% garrison food use (Lean Rations) | Faction card bonus line, Taskralan of Harwan |
| `taom_faction_taskralan_of_harwan_bonus_9` | +15% garrison wages (Paid Guards) | Faction card bonus line, Taskralan of Harwan |
| `taom_feat_garr_sw` | Strong Walls | Culture feat name |
| `taom_feat_garr_sw_desc` | Garrison size limit increased by 15%. | Culture feat text |
| `taom_feat_garr_tr` | Few Defenders | Culture feat name |
| `taom_feat_garr_tr_desc` | Garrison size limit reduced by 15%. | Culture feat text |
| `taom_feat_garr_co` | Paid Guards | Culture feat name |
| `taom_feat_garr_co_desc` | Garrison wages increased by 15%. | Culture feat text |
| `taom_feat_garr_hu` | Hungry Garrisons | Culture feat name |
| `taom_feat_garr_hu_desc` | Garrisons eat 25% more food. | Culture feat text |
| `taom_feat_garr_fr` | Lean Rations | Culture feat name |
| `taom_feat_garr_fr_desc` | Garrisons eat 20% less food. | Culture feat text |
| `taom_feat_garr_mu` | Ready Muster | Culture feat name, also a line of the daily garrison change tooltip |
| `taom_feat_garr_mu_desc` | Undermanned garrisons gain 1 more recruit a day. | Culture feat text |
| `taom_feat_garr_ls` | Last Stronghold | Culture feat name |
| `taom_feat_garr_ls_desc` | Forts in the homeland gain 50% more from their walls in simulated assaults, and their people eat 50% less in a siege. | Culture feat text |
| `taom_garrison_rank_standard` | Fortress garrison | Line of the garrison size limit tooltip, a fort of no special rank |
| `taom_garrison_rank_key` | Key fortress | Line of the garrison size limit tooltip, a key fort of the realm |
| `taom_garrison_rank_crown` | Crown of the realm | Line of the garrison size limit tooltip, the realm's first fort |
| `taom_garrison_wage_relief` | Garrison quarters | Line of the garrison wage tooltip: free lodging lowers the pay |
| `taom_garrison_recruits` | Local levy | Line of the daily garrison change tooltip: local men who join |

## Rohan troop name, changed English (#1716, 2026-12-03)

- Status: pending project-lead translation pass.
- Source: [#1716](https://github.com/haterade22/TAOM/issues/1716), [troop-roles.md](../features/troop-roles.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/troops/troops_rohan.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- The English changed from `[Rohan] West Emnet Heavy Shock Cavalry` to `[Rohan] West Emnet Heavy Cavalry` (the troop is Melee Cavalry by its kit). The 12 language rows (`std_taom_troop_name_strings_*.xml`) and the 12 cache entries (`tools/translation_cache/*.json`) still hold the translation of the old name. Both belong to the project lead's pass: reset the rows to the new English and drop the cache entries in one commit.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `aom_rohan_westemnet_kings_own_rider_name` | [Rohan] West Emnet Heavy Cavalry | Troop name of `rohan_westemnet_kings_own_rider` (was `[Rohan] West Emnet Heavy Shock Cavalry`) |

## Warden of Lorien heal, changed English (#1747, 2026-12-04)

- Status: pending project-lead translation pass.
- Source: [#1747](https://github.com/haterade22/TAOM/issues/1747), [career-system.md](../features/career-system.md) "Self heal".
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_career_strings.xml` (the same text inline in `career_system/taom_career_choices.xml` and `career_system/taom_ability_templates.xml`).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- The English changed: Nimrodel's Blessing now heals the caster, and the Shieldwall keystone only lengthens it. The 12 language rows (`std_taom_career_strings_*.xml`) and the 12 cache entries (`tools/translation_cache/*.json`) of each key still hold the old text, which promised an unnamed heal and "additional defensive buffs". Reset the rows to the new English and drop the cache entries in one commit.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_warden_root_desc` | +5% resistance. When you invoke Nimrodel's Blessing, its waters heal you for 15% of your maximum health. | Career root passive, Warden of Lorien |
| `taom_wdn_t2_b_key` | Nimrodel's Blessing lasts 2 seconds longer. | Keystone choice, Warden of Lorien |
| `taom_ability_warden_tt` | Invoke the waters of Nimrodel: heal 15% of your maximum health, and you and allies within 50m gain +15% damage and +10% damage reduction for 8s. | Ability tooltip |

## Dynamic Shadow Motion Fix setting (#1707)

- Status: pending project-lead translation pass. The 12 language files hold English seed rows.
- Source: [#1707](https://github.com/haterade22/TAOM/issues/1707), [motion-matrix-fix.md](../features/motion-matrix-fix.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_crash_MotionMatrixFix` | Dynamic Shadow Motion Fix | MCM setting name, CrashReport page, group Master |
| `taom_mcm_crash_MotionMatrixFix_hint` | With dynamic shadows on (Shadow Type Static and Dynamic), soldiers can smear for a moment when they come back into the picture after leaving it: a shadow drawn while a soldier is outside the picture makes the engine trust an old position for one frame. When on, TAOM rewrites 39 bytes of the engine at launch so that only a view that also stores the position marks a soldier as drawn. It writes only where the exact engine bytes are found exactly once, and nothing where that code differs or another module already changed it. Takes effect at the next launch. Default OFF. | MCM hint for Dynamic Shadow Motion Fix |

## Host Size Limit (#1641)

- Status: pending project-lead translation pass.
- Source: [PR #1641](https://github.com/haterade22/TAOM/pull/1641).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR. The rows exist as English placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_mcm_group_battle_size` | Battle Size | Mod Options group heading |
| `taom_mcm_NativeAgentCapacity` | Host Size Limit | Setting name in that group |
| `taom_mcm_NativeAgentCapacity_hint` | The most people the game engine can hold in one battle. The game's own limit is 2,040. A higher value makes TAOM change that limit in the engine when the game starts, in single player only; it stays at 2,040 in multiplayer and when a co-op mod is enabled. On its own it adds no troops: the battle size option and reinforcements decide how many fight. Each battle needs more memory for the limit alone: about 17 MB more at 4,080, 34 MB at 6,120, 51 MB at 8,160, 85 MB at 12,240, 119 MB at 16,320 and 153 MB at 20,400, and every soldier in the battle needs more. A battle with many thousands of soldiers also needs much more processor time: it can run slowly or stutter, even on a fast computer. Keep the Skeleton Buffer Guard option on: without it, a few thousand soldiers in view can freeze the battle. If the game was updated and TAOM has no data for the new engine, the limit stays at 2,040 and the TAOM log says why. Takes effect at the next launch. Default Off. | Setting tooltip; keep the numbers |
| `taom_agentcap_breaker_title` | Host Size Limit | Title of the notice after a launch that did not finish the change |
| `taom_agentcap_breaker_text` | The change to the game engine did not finish last time, so Host Size Limit is off for this launch. The next launch tries again. Set it to Off in the TAOM settings to stop the tries. | Text of that notice; name the setting as translated above |
| `taom_agentcap_exit_title` | TAOM | Title of the box shown before the game closes |
| `taom_agentcap_exit_text` | TAOM could not finish a change to the game engine. The game must close now. Start it again; if this repeats, set Host Size Limit to Off and send the TAOM log. | Text of that box; name the setting as translated above |

## Battle Role Report (#1726)

- Status: pending project-lead translation pass. The 12 language files hold English seed rows.
- Source: [#1726](https://github.com/haterade22/TAOM/issues/1726), [battle-role-report.md](../features/battle-role-report.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders. The short names of the ten effects are not here: the report takes the text before the colon of each trait line (`taom_troop_trait_bleed` and its neighbours), so keep that colon in those rows (a full-width colon counts too). The poison takes `taom_effect_bar_name_poison` in place of a line.

| Key | English source | Context |
| --- | --- | --- |
| `taom_troop_role_report_roles` | Roles | Button on the battle board that opens the report. The button is 170 units wide: keep it short |
| `taom_troop_role_report_troops` | Troops | The same button while the report is open: back to the troop lists |
| `taom_troop_role_report_best_role` | Best role | Small heading of a card; the role's name stands under it |
| `taom_troop_role_report_best_weight` | Best weight | Small heading of a card; the weight's name (Light to Colossal) stands under it |
| `taom_troop_role_report_best_troop` | Best troop | Small heading of a card; the troop's name stands under it |
| `taom_troop_role_report_most_used` | Most used | Small heading of a card; the effect's name and its count stand under it |
| `taom_troop_role_report_weight` | Weight | Heading above the rows of the weights |
| `taom_troop_role_report_no_role` | No role | Row of the men whose troop has no role |
| `taom_troop_role_report_uses` | Uses | Column heading, narrow: how often an effect landed |
| `taom_troop_role_report_score` | Score | Column heading, narrow |
| `taom_troop_role_report_uses_hint` | How often the hits of these men left an effect. A hit that renews an effect counts too. | Hover text of the column Uses |
| `taom_troop_role_report_score_hint` | Kills, and a quarter for each man who still stands, for 100 men of the group. A small group is pulled toward the average of its side. | Hover text of the column Score |
| `taom_troop_role_report_coop_notice` | Counted on this machine only. | Line under the ten effects in a co-op session |

## Party Troop Search (#1731)

- Status: pending project-lead translation pass. The 12 language files hold English seed rows.
- Source: [#1731](https://github.com/haterade22/TAOM/issues/1731), [party-search.md](../features/party-search.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders.

| Key | English source | Context |
| --- | --- | --- |
| `taom_party_search_placeholder` | Search troops... | Grey text in the empty search box above each troop list of the party screen; it goes when the player types. The box is narrow: keep it short |

## The Board Is Set (#1721)

- Status: pending project-lead translation pass.
- Source: [#1721](https://github.com/haterade22/TAOM/issues/1721).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR. The rows exist as English placeholders (193 keys).
- Words in braces, such as `{ROUND}`, are filled in by the game: keep them as they are.

| Key | English source | Context |
| --- | --- | --- |
| `TAOM_BIS_Hud_Round` | Round {ROUND} of {LIMIT} | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Deploying` | Place your squads | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_YourTurn` | Your turn | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_EnemyTurn` | The enemy's turn | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Begin` | Begin the battle | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Guard` | Guard | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Next` | Next squad | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_EndTurn` | End turn | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Speed` | Speed {TIMES}x | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Details` | Details | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Log` | Log | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Again` | Another battle | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Faster` | Hold to go faster | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_Leave` | Leave the field | The battle panel: the round, whose turn, the buttons |
| `TAOM_BIS_Hud_ScoresFrom` | Scores Rd {ROUND} | The top band before scoring starts: the round the stones first score. Short: the box is narrow |
| `TAOM_BIS_Hud_FirstTo` | First to {POINTS} | The top band once scoring has begun: the points that win. Short: the box is narrow |
| `TAOM_BIS_Hud_FinalRound` | Final round | The top band: round clock, scoring rule, stones, army worth. Short: the box is narrow |
| `TAOM_BIS_Hud_Stones` | Stones | The top band: label over the standing stones in the middle. Short: the box is narrow |
| `TAOM_BIS_Hud_RoundShort` | (Rd {ROUND}) | The top band: under a side's gain before scoring starts, the round the stones first score. Very short |
| `TAOM_BIS_Hud_Army` | Army | The top band: label of a side's army worth bar. Very short |
| `TAOM_BIS_Hint_Rocks` | Rocks: nobody passes, and nobody shoots through. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Deploy` | Click a squad to exchange it or to move it. The green hexes are yours. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Choose` | Click one of your squads. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_RideOn` | They may leave now: click a coloured hex, or choose another squad. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Attack` | Click an enemy with a red rim to attack it, or a coloured hex to walk there. Blue hexes leave more time. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Walk` | Click a coloured hex to walk there. Blue hexes leave more time. | A help line at the foot of the panel |
| `TAOM_BIS_Call_Watch` | Stand and Watch | A role's call: its button, and the calls left |
| `TAOM_BIS_Call_Volley` | Pinning Volley | A role's call: its button, and the calls left |
| `TAOM_BIS_Call_Shove` | Drive Back | A role's call: its button, and the calls left |
| `TAOM_BIS_Call_Skirmish` | Ride On | A role's call: its button, and the calls left |
| `TAOM_BIS_Muster_Title` | In place of {NAME} | The muster: exchanging a squad, the army points |
| `TAOM_BIS_Muster_Points` | Army points {SPENT} of {BUDGET} | The muster: exchanging a squad, the army points |
| `TAOM_BIS_Muster_Role` | {ROLE}, tier {TIER}, soldiers: {COUNT} | The muster: exchanging a squad, the army points |
| `TAOM_BIS_Muster_Foot` | Foot | The muster: exchanging a squad, the army points |
| `TAOM_BIS_Muster_Shooters` | Shooters | The muster: exchanging a squad, the army points |
| `TAOM_BIS_Muster_Riders` | Riders and beasts | The muster: exchanging a squad, the army points |
| `TAOM_BIS_Card_Role` | {ROLE}, tier {TIER}, soldiers: {COUNT} of {FULL} | A squad's card on the panel |
| `TAOM_BIS_Card_Health` | Hit points {HP} of {MAX} | A squad's card on the panel |
| `TAOM_BIS_Card_Nerve` | Nerve {NERVE} of {MAX} | A squad's card on the panel |
| `TAOM_BIS_Card_Both` | Hand to hand {HAND}. Missiles {SHOT}, range {RANGE}. | A squad's card on the panel |
| `TAOM_BIS_Card_Hand` | Hand to hand {HAND}. | A squad's card on the panel |
| `TAOM_BIS_Stat_Attack` | Attack | A stat name on a squad's card |
| `TAOM_BIS_Stat_Defence` | Defence | A stat name on a squad's card |
| `TAOM_BIS_Stat_Armour` | Armour | A stat name on a squad's card |
| `TAOM_BIS_Stat_Move` | Move | A stat name on a squad's card |
| `TAOM_BIS_Stat_Actions` | Actions | A stat name on a squad's card |
| `TAOM_BIS_Stat_Answers` | Answers | A stat name on a squad's card |
| `TAOM_BIS_Card_Effect` | {EFFECT} {VALUE}, rounds left: {ROUNDS} | A squad's card on the panel |
| `TAOM_BIS_Card_Staggered` | Thrown to the ground: no answers, one action less | A squad's card on the panel |
| `TAOM_BIS_Odds_OwnHp` | of your {HP} hit points | The forecast of an attack: what it may cost each side |
| `TAOM_BIS_Odds_TheirHp` | of their {HP} hit points | The forecast of an attack: what it may cost each side |
| `TAOM_BIS_Odds_OwnMen` | of your {COUNT} fall | The forecast of an attack: what it may cost each side |
| `TAOM_BIS_Odds_TheirMen` | of their {COUNT} fall | The forecast of an attack: what it may cost each side |
| `TAOM_BIS_Odds_Dice` | {DICE} dice, {PERCENT}% each | The forecast of an attack: what it may cost each side |
| `TAOM_BIS_Why_Spears` | Their spears strike first | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_Charge` | A charge: no answer | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_Flank` | From behind: no answer | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_Answer` | They strike back | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_Kill` | The whole squad falls: {PERCENT}% | A reason line in the forecast of an attack |
| `TAOM_BIS_Strike_Needs` | A die needs {ROLL} or more | The dice line of an attack |
| `TAOM_BIS_Strike_Result` | Hits {HITS}, damage {DAMAGE}, fallen {FALL} | The dice line of an attack |
| `TAOM_BIS_Log_Strike` | {TITLE} [{ROLLS}]. {RESULT} | A line of the battle log |
| `TAOM_BIS_Log_Effect` | {NAME}: {EFFECT} {VALUE} | A line of the battle log |
| `TAOM_BIS_Log_Hurt` | {NAME}: {EFFECT} takes {DAMAGE} | A line of the battle log |
| `TAOM_BIS_Log_Staggered` | {NAME}: thrown to the ground | A line of the battle log |
| `TAOM_BIS_Log_Reared` | {NAME}: stopped by the spears | A line of the battle log |
| `TAOM_BIS_Log_Shields` | {NAME}: shields broken | A line of the battle log |
| `TAOM_BIS_Log_Call` | {NAME}: {CALL} | A line of the battle log |
| `TAOM_BIS_Log_Pinned` | {NAME}: guard broken by the volley | A line of the battle log |
| `TAOM_BIS_Log_Pushed` | {NAME}: driven back | A line of the battle log |
| `TAOM_BIS_Log_Guard` | {NAME}: on guard | A line of the battle log |
| `TAOM_BIS_Log_Fell` | {NAME}: the last one has fallen | A line of the battle log |
| `TAOM_BIS_Log_Broke` | {NAME}: in flight, lost to the battle | A line of the battle log |
| `TAOM_BIS_Log_Stones` | Stones held: {OWN} by you, {ENEMY} by the enemy | A line of the battle log |
| `TAOM_BIS_Result_Won` | Victory | The dialog at the end of a match |
| `TAOM_BIS_Result_Lost` | Defeat | The dialog at the end of a match |
| `TAOM_BIS_Result_Drawn` | Nobody holds the field | The dialog at the end of a match |
| `TAOM_BIS_Result_Field` | One army has left the field. | The dialog at the end of a match |
| `TAOM_BIS_Result_Broken` | One army had too little left and gave up the field. | The dialog at the end of a match |
| `TAOM_BIS_Result_Stones` | The standing stones decided the day. | The dialog at the end of a match |
| `TAOM_BIS_Result_Dusk` | Dusk fell, and the side that held more had the day. | The dialog at the end of a match |
| `TAOM_BIS_Result_Losses` | Fallen: {OWN} of yours, {ENEMY} of theirs | The dialog at the end of a match |
| `TAOM_BIS_Hint_Watch` | Click the side they shall watch. The first enemy that comes there is struck. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Volley` | Click an enemy: two wounds break his guard. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Shove` | Click an enemy: a wound drives him back a hex. | A help line at the foot of the panel |
| `TAOM_BIS_Hint_Skirmish` | Click an enemy: they strike, and then they may leave. | A help line at the foot of the panel |
| `TAOM_BIS_Why_Volley` | Two wounds break their guard | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_Shove` | A wound drives them back | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_Skirmish` | Then they may leave | A reason line in the forecast of an attack, for riders and foot skirmishers alike |
| `TAOM_BIS_Strike_Back` | {NAME}: strike-back at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Spear` | {NAME}: spears set against {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Watch` | {NAME}: on watch, strike at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Parting` | {NAME}: parting strike at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Shoot` | {NAME}: volley at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Charge` | {NAME}: charge at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Flank` | {NAME}: attack from behind at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Strike_Attack` | {NAME}: attack at {OTHER} | The dice line of an attack |
| `TAOM_BIS_Effect_Bleed` | Bleeding | An effect's name on a squad |
| `TAOM_BIS_Effect_Poison` | Poison | An effect's name on a squad |
| `TAOM_BIS_Effect_Sunder` | Dented armour | An effect's name on a squad |
| `TAOM_BIS_Effect_Suppress` | Under fire | An effect's name on a squad |
| `TAOM_BIS_Effect_Demoralize` | Dread | An effect's name on a squad |
| `TAOM_BIS_Effect_Slow` | Slowed | An effect's name on a squad |
| `TAOM_BIS_Choose` | Choose | Button of the questions before a match |
| `TAOM_BIS_Cancel` | Cancel | Button of the questions before a match |
| `TAOM_BIS_MenuOption` | The Board Is Set | Main menu entry |
| `TAOM_BIS_StartFailed` | The Board Is Set could not start. The log has the reason. | Message when the mode fails to start |
| `TAOM_BIS_MenuHint` | A battle in turns on a small board. Choose a kingdom, move your squads and let the dice decide each blow. | Hint of the main menu entry |
| `TAOM_BIS_NoClient` | The Board Is Set needs the game client and cannot start here. | Message on a machine without the game client |
| `TAOM_BIS_Ask_Own_Title` | Choose Your Kingdom | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Ask_Own_Desc` | Your squads are soldiers of this kingdom, with the roles they have in battle. | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Ask_Enemy_Title` | Choose Your Enemy | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Ask_Enemy_Desc` | The computer commands this kingdom against you. | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Ask_Level_Title` | Choose the Difficulty | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Ask_Level_Desc` | A captain weighs what can strike back at him. A squire does not. | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Level_Squire` | Squire | A level of the AI |
| `TAOM_BIS_Level_Captain` | Captain | A level of the AI |
| `TAOM_BIS_Ask_Map_Title` | Choose the Battlefield | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Ask_Map_Desc` | The board is laid on level ground of this field. | The questions before a match: kingdom, enemy, level, field |
| `TAOM_BIS_Map_Anorien` | Meadows of Anórien | A field's name |
| `TAOM_BIS_Map_Harondor` | Hills of Harondor | A field's name |
| `TAOM_BIS_Ground_Wood` | Woods | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Stony` | Stony ground | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Grass` | Grassland | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Marsh` | Marsh | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Barren` | Barren ground | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Rocks` | Rocks | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Open` | Field | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_For` | {GROUND}, for this squad: {EFFECTS} | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_WoodRule` | Woods: cover for foot against missiles. Slow, most of all for riders, and no charge. | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_StonyRule` | Stony ground: a battle line, spears and pikes hold it well. Slow, and no charge. | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_GrassRule` | Grassland: riders and all who charge strike better from it. | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_MarshRule` | Marsh: slow, and hard to defend hand to hand. Skirmishers and outriders do not mind it. | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_BarrenRule` | Barren ground: a clear shot for shooters, and no shelter for anyone. | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Likes` | Good ground: {GROUNDS} | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Why_GroundOwn` | Your ground: {POINTS} attack | A reason line in the forecast of an attack |
| `TAOM_BIS_Why_GroundTheirs` | Their ground: {POINTS} defence | A reason line in the forecast of an attack |
| `TAOM_BIS_Ground_Steps` | steps: {COUNT} | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_MeleeAttack` | {POINTS} attack hand to hand | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_MissileAttack` | {POINTS} attack with missiles | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_MeleeDefence` | {POINTS} defence hand to hand | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_MissileDefence` | {POINTS} defence against missiles | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_NoCharge` | no charge | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_Home` | home ground | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Why_NoCharge` | The ground stops the charge | A reason line in the forecast of an attack |
| `TAOM_BIS_Ground_FieldRule` | Field: open ground. One step for everyone, charges run freely, and no cover from missiles. | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Group_All` | Everyone | A group of squads that the ground popup names |
| `TAOM_BIS_Group_Foot` | Foot | A group of squads that the ground popup names |
| `TAOM_BIS_Group_BattleLine` | Lines, shields, spears, pikes | A group of squads that the ground popup names |
| `TAOM_BIS_Group_Shooters` | Shooters | A group of squads that the ground popup names |
| `TAOM_BIS_Group_Chargers` | Foot that charges | A group of squads that the ground popup names |
| `TAOM_BIS_Group_Skirmishers` | Skirmishers, outriders | A group of squads that the ground popup names |
| `TAOM_BIS_Group_Riders` | Riders | A group of squads that the ground popup names |
| `TAOM_BIS_Group_Beasts` | Beasts | A group of squads that the ground popup names |
| `TAOM_BIS_Ground_NoEffect` | no effect | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Group_Others` | Everyone else | A group of squads that the ground popup names |
| `TAOM_BIS_Ground_HomeLabel` | Home ground | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Ground_HomeRule` | +1 attack or defence, no penalty and no stop of the charge; the steps stay | A kind of ground or its rule, in the popup over a hex and at the muster |
| `TAOM_BIS_Folio_Bow` | Bow, {RANGE} hexes | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_CallSpent` | {CALL} spent | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Crossbow` | Crossbow, {RANGE} hexes | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Done` | Done | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_EffectRounds` | {STACKS}·{ROUNDS}r | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_GuardBonus` | Guard +{BONUS} | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_HandShield` | Blade and shield | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Holds` | Holds | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Hp` | HP | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Meta` | {ROLE} · T{TIER} · {COUNT}/{FULL} | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Missile` | Missiles, {RANGE} hexes | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Nerve` | Nerve | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_NoShield` | No shield | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_OneHanded` | One-handed | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Polearm` | Polearm | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_PolearmShield` | Spear and shield | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Shaken` | Shaken | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Steady` | Steady | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Steps` | {LEFT}/{MAX} st | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_StrikeBacks` | ×{COUNT} | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Stun` | Stun | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Thrown` | Thrown, {RANGE} hexes | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_TwoHanded` | Two-handed | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Unarmed` | Unarmed | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_Watch` | Watch | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Folio_WatchGuard` | Watch +{BONUS} | A squad card in a folio at the bottom of the board |
| `TAOM_BIS_Strip_AllActed` | All squads acted | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_Armed` | Armed | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_CallSpent` | {CALL} · spent | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_CallsLabel` | Calls | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_EnemyTurn` | Enemy's turn | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_NoRoleCall` | No role call | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_OrderPlaying` | Order playing | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_OrderPlayingOut` | Order playing out... | The strip at the bottom of the board: the orders, the calls, whose turn |
| `TAOM_BIS_Strip_ZeroLeft` | 0 left | The strip at the bottom of the board: the orders, the calls, whose turn |

## Career text that told players the wrong effect, changed English (#1750, 2026-12-04)

- Status: pending project-lead translation pass.
- Source: [#1750](https://github.com/haterade22/TAOM/issues/1750), [career-text-census-2026-12-04.md](../reviews/career-text-census-2026-12-04.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_career_strings.xml` and the generated `taom_career_data_strings.xml` (the same text inline in `career_system/taom_career_choices.xml` and `career_system/taom_ability_templates.xml`).
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- The English of 503 keys changed meaning: each now states the effect the game applies (keystones that only lengthen or widen an ability, roots and pips with their real number and scope, tooltips with their real values). The 12 language rows (the file named per key, `<file>_<lang>.xml`) and the 12 cache entries (`tools/translation_cache/*.json`) of each key still hold the old text, which was wrong before this change too. Reset the rows to the new English and drop the cache entries in one commit. The three Warden of Lorien keys are in the #1747 section above.
- No placeholders. The English of each key is its row in the English source.

| Key | Language file | Context |
| --- | --- | --- |
| `taom_ability_avanc_luth_raider_tt` | `std_taom_career_strings` | AbilityTemplate `avanc_luth_raider_ability` |
| `taom_ability_balchoth_kan_tt` | `std_taom_career_strings` | AbilityTemplate `balchoth_kan_ability` |
| `taom_ability_black_uruk_captain_tt` | `std_taom_career_strings` | AbilityTemplate `black_uruk_captain_ability` |
| `taom_ability_blade_dancer_tt` | `std_taom_career_strings` | AbilityTemplate `blade_dancer_ability` |
| `taom_ability_blademaster_of_ren_tt` | `std_taom_career_strings` | AbilityTemplate `blademaster_of_ren_ability` |
| `taom_ability_captain_of_osgiliath_tt` | `std_taom_career_strings` | AbilityTemplate `captain_of_osgiliath_ability` |
| `taom_ability_cave_troll_master_tt` | `std_taom_career_strings` | AbilityTemplate `cave_troll_master_ability` |
| `taom_ability_chariot_warlord_tt` | `std_taom_career_strings` | AbilityTemplate `chariot_warlord_ability` |
| `taom_ability_clanguard_rider_tt` | `std_taom_career_strings` | AbilityTemplate `clanguard_rider_ability` |
| `taom_ability_codyan_legionaire_tt` | `std_taom_career_strings` | AbilityTemplate `codyan_legionaire_ability` |
| `taom_ability_corsair_boarder_tt` | `std_taom_career_strings` | AbilityTemplate `corsair_boarder_ability` |
| `taom_ability_corsair_captain_tt` | `std_taom_career_strings` | AbilityTemplate `corsair_captain_ability` |
| `taom_ability_corsair_crossbow_tt` | `std_taom_career_strings` | AbilityTemplate `corsair_crossbow_ability` |
| `taom_ability_crossbow_master_tt` | `std_taom_career_strings` | AbilityTemplate `crossbow_master_ability` |
| `taom_ability_dale_guardsman_tt` | `std_taom_career_strings` | AbilityTemplate `dale_guardsman_ability` |
| `taom_ability_dale_marksman_tt` | `std_taom_career_strings` | AbilityTemplate `dale_marksman_ability` |
| `taom_ability_dale_outrider_tt` | `std_taom_career_strings` | AbilityTemplate `dale_outrider_ability` |
| `taom_ability_elk_rider_tt` | `std_taom_career_strings` | AbilityTemplate `elk_rider_ability` |
| `taom_ability_elven_archer_tt` | `std_taom_career_strings` | AbilityTemplate `elven_archer_ability` |
| `taom_ability_eotheod_windrider_tt` | `std_taom_career_strings` | AbilityTemplate `eotheod_windrider_ability` |
| `taom_ability_fell_rider_tt` | `std_taom_career_strings` | AbilityTemplate `fell_rider_ability` |
| `taom_ability_galadhrim_archer_tt` | `std_taom_career_strings` | AbilityTemplate `galadhrim_archer_ability` |
| `taom_ability_goblin_sniper_tt` | `std_taom_career_strings` | AbilityTemplate `goblin_sniper_ability` |
| `taom_ability_ironguard_tt` | `std_taom_career_strings` | AbilityTemplate `ironguard_ability` |
| `taom_ability_knight_of_belfalas_tt` | `std_taom_career_strings` | AbilityTemplate `knight_of_belfalas_ability` |
| `taom_ability_lokhas_drus_marksman_tt` | `std_taom_career_strings` | AbilityTemplate `lokhas_drus_marksman_ability` |
| `taom_ability_mahud_beast_rider_tt` | `std_taom_career_strings` | AbilityTemplate `mahud_beast_rider_ability` |
| `taom_ability_marksman_of_aldburg_tt` | `std_taom_career_strings` | AbilityTemplate `marksman_of_aldburg_ability` |
| `taom_ability_mulkerhili_cultist_tt` | `std_taom_career_strings` | AbilityTemplate `mulkerhili_cultist_ability` |
| `taom_ability_necromancer_acolyte_tt` | `std_taom_career_strings` | AbilityTemplate `necromancer_acolyte_ability` |
| `taom_ability_olog_hai_warchief_tt` | `std_taom_career_strings` | AbilityTemplate `olog_hai_warchief_ability` |
| `taom_ability_pezarsani_javelineer_tt` | `std_taom_career_strings` | AbilityTemplate `pezarsani_javelineer_ability` |
| `taom_ability_ram_rider_tt` | `std_taom_career_strings` | AbilityTemplate `ram_rider_ability` |
| `taom_ability_ranger_of_ithilien_tt` | `std_taom_career_strings` | AbilityTemplate `ranger_of_ithilien_ability` |
| `taom_ability_rivendell_knight_tt` | `std_taom_career_strings` | AbilityTemplate `rivendell_knight_ability` |
| `taom_ability_sentinel_tt` | `std_taom_career_strings` | AbilityTemplate `sentinel_ability` |
| `taom_ability_shadow_walker_tt` | `std_taom_career_strings` | AbilityTemplate `shadow_walker_ability` |
| `taom_ability_shadow_warrior_tt` | `std_taom_career_strings` | AbilityTemplate `shadow_warrior_ability` |
| `taom_ability_silvan_archer_tt` | `std_taom_career_strings` | AbilityTemplate `silvan_archer_ability` |
| `taom_ability_snaga_rider_tt` | `std_taom_career_strings` | AbilityTemplate `snaga_rider_ability` |
| `taom_ability_steppe_bowmaster_tt` | `std_taom_career_strings` | AbilityTemplate `steppe_bowmaster_ability` |
| `taom_ability_tribesman_of_jelut_tt` | `std_taom_career_strings` | AbilityTemplate `tribesman_of_jelut_ability` |
| `taom_ability_uruk_berserker_tt` | `std_taom_career_strings` | AbilityTemplate `uruk_berserker_ability` |
| `taom_ability_uruk_crossbow_tt` | `std_taom_career_strings` | AbilityTemplate `uruk_crossbow_ability` |
| `taom_ability_warg_pack_leader_tt` | `std_taom_career_strings` | AbilityTemplate `warg_pack_leader_ability` |
| `taom_ability_warg_scout_tt` | `std_taom_career_strings` | AbilityTemplate `warg_scout_ability` |
| `taom_ability_watchman_of_stangard_tt` | `std_taom_career_strings` | AbilityTemplate `watchman_of_stangard_ability` |
| `taom_ability_wolfskin_hunter_tt` | `std_taom_career_strings` | AbilityTemplate `wolfskin_hunter_ability` |
| `taom_alr_t1_a_key_desc` | `std_taom_career_strings` | Choice `avanc_luth_raider_t1_a_key` |
| `taom_alr_t1_b_key_desc` | `std_taom_career_strings` | Choice `avanc_luth_raider_t1_b_key` |
| `taom_alr_t2_a_key_desc` | `std_taom_career_strings` | Choice `avanc_luth_raider_t2_a_key` |
| `taom_alr_t2_b_key_desc` | `std_taom_career_strings` | Choice `avanc_luth_raider_t2_b_key` |
| `taom_alr_t3_a_key_desc` | `std_taom_career_strings` | Choice `avanc_luth_raider_t3_a_key` |
| `taom_alr_t3_b_key_desc` | `std_taom_career_strings` | Choice `avanc_luth_raider_t3_b_key` |
| `taom_bd_t2_a_key` | `std_taom_career_strings` | Choice `blade_dancer_t2_a_key` |
| `taom_bd_t2_b_key` | `std_taom_career_strings` | Choice `blade_dancer_t2_b_key` |
| `taom_bd_t3_b_key` | `std_taom_career_strings` | Choice `blade_dancer_t3_b_key` |
| `taom_bd_t3_b_p2` | `std_taom_career_strings` | Choice `blade_dancer_t3_b_p2` |
| `taom_bk_t2_a_key` | `std_taom_career_strings` | Choice `balchoth_kan_t2_a_key` |
| `taom_bk_t2_b_key` | `std_taom_career_strings` | Choice `balchoth_kan_t2_b_key` |
| `taom_bk_t3_b_key` | `std_taom_career_strings` | Choice `balchoth_kan_t3_b_key` |
| `taom_bor_t2a_key` | `std_taom_career_strings` | Choice `blademaster_of_ren_t2_a_key` |
| `taom_bor_t2b_key` | `std_taom_career_strings` | Choice `blademaster_of_ren_t2_b_key` |
| `taom_bor_t3b_key` | `std_taom_career_strings` | Choice `blademaster_of_ren_t3_b_key` |
| `taom_buc_root_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_root` |
| `taom_buc_t1_a_key_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_t1_a_key` |
| `taom_buc_t1_b_key_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_t1_b_key` |
| `taom_buc_t2_a_key_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_t2_a_key` |
| `taom_buc_t2_b_key_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_t2_b_key` |
| `taom_buc_t3_a_key_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_t3_a_key` |
| `taom_buc_t3_b_key_desc` | `std_taom_career_strings` | Choice `black_uruk_captain_t3_b_key` |
| `taom_cave_troll_master_root_desc` | `std_taom_career_strings` | Choice `cave_troll_master_root` |
| `taom_cbm_t2_a_key` | `std_taom_career_strings` | Choice `crossbow_master_t2_a_key` |
| `taom_cbm_t2_b_key` | `std_taom_career_strings` | Choice `crossbow_master_t2_b_key` |
| `taom_cbm_t3_b_key` | `std_taom_career_strings` | Choice `crossbow_master_t3_b_key` |
| `taom_chariot_warlord_root_desc` | `std_taom_career_strings` | Choice `chariot_warlord_root` |
| `taom_cl_t2_a_key` | `std_taom_career_strings` | Choice `codyan_legionaire_t2_a_key` |
| `taom_cl_t2_b_key` | `std_taom_career_strings` | Choice `codyan_legionaire_t2_b_key` |
| `taom_cl_t3_b_key` | `std_taom_career_strings` | Choice `codyan_legionaire_t3_b_key` |
| `taom_corsair_captain_root_desc` | `std_taom_career_strings` | Choice `corsair_captain_root` |
| `taom_cr_t1_a_key_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t1_a_key` |
| `taom_cr_t1_a_p3_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t1_a_p3` |
| `taom_cr_t1_b_key_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t1_b_key` |
| `taom_cr_t2_a_key_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t2_a_key` |
| `taom_cr_t2_b_key_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t2_b_key` |
| `taom_cr_t3_a_key_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t3_a_key` |
| `taom_cr_t3_b_key_desc` | `std_taom_career_strings` | Choice `clanguard_rider_t3_b_key` |
| `taom_crb_t2_a_key` | `std_taom_career_strings` | Choice `corsair_boarder_t2_a_key` |
| `taom_crb_t2_b_key` | `std_taom_career_strings` | Choice `corsair_boarder_t2_b_key` |
| `taom_crb_t3_b_key` | `std_taom_career_strings` | Choice `corsair_boarder_t3_b_key` |
| `taom_crb_t3_b_p2` | `std_taom_career_strings` | Choice `corsair_boarder_t3_b_p2` |
| `taom_crc_t2_a_key` | `std_taom_career_strings` | Choice `corsair_crossbow_t2_a_key` |
| `taom_crc_t2_b_key` | `std_taom_career_strings` | Choice `corsair_crossbow_t2_b_key` |
| `taom_crc_t3_b_key` | `std_taom_career_strings` | Choice `corsair_crossbow_t3_b_key` |
| `taom_crca_t2_a_key` | `std_taom_career_strings` | Choice `corsair_captain_t2_a_key` |
| `taom_crca_t2_b_key` | `std_taom_career_strings` | Choice `corsair_captain_t2_b_key` |
| `taom_crca_t3_b_key` | `std_taom_career_strings` | Choice `corsair_captain_t3_b_key` |
| `taom_ctm_t2_a_key` | `std_taom_career_strings` | Choice `cave_troll_master_t2_a_key` |
| `taom_ctm_t2_b_key` | `std_taom_career_strings` | Choice `cave_troll_master_t2_b_key` |
| `taom_ctm_t3_b_key` | `std_taom_career_strings` | Choice `cave_troll_master_t3_b_key` |
| `taom_ctm_t3_b_p2` | `std_taom_career_strings` | Choice `cave_troll_master_t3_b_p2` |
| `taom_cw_t2a_key` | `std_taom_career_strings` | Choice `chariot_warlord_t2_a_key` |
| `taom_cw_t2b_key` | `std_taom_career_strings` | Choice `chariot_warlord_t2_b_key` |
| `taom_cw_t3b_key` | `std_taom_career_strings` | Choice `chariot_warlord_t3_b_key` |
| `taom_dale_outrider_root_desc` | `std_taom_career_strings` | Choice `dale_outrider_root` |
| `taom_dg2_t2_a_key` | `std_taom_career_strings` | Choice `dale_guardsman_t2_a_key` |
| `taom_dg2_t2_b_key` | `std_taom_career_strings` | Choice `dale_guardsman_t2_b_key` |
| `taom_dg2_t3_b_key` | `std_taom_career_strings` | Choice `dale_guardsman_t3_b_key` |
| `taom_dg2_t3_b_p2` | `std_taom_career_strings` | Choice `dale_guardsman_t3_b_p2` |
| `taom_dm_t2_a_key` | `std_taom_career_strings` | Choice `dale_marksman_t2_a_key` |
| `taom_dm_t2_b_key` | `std_taom_career_strings` | Choice `dale_marksman_t2_b_key` |
| `taom_dm_t3_b_key` | `std_taom_career_strings` | Choice `dale_marksman_t3_b_key` |
| `taom_dor_t2_a_key` | `std_taom_career_strings` | Choice `dale_outrider_t2_a_key` |
| `taom_dor_t2_b_key` | `std_taom_career_strings` | Choice `dale_outrider_t2_b_key` |
| `taom_dor_t3_b_key` | `std_taom_career_strings` | Choice `dale_outrider_t3_b_key` |
| `taom_elar_t2_a_key` | `std_taom_career_strings` | Choice `elven_archer_t2_a_key` |
| `taom_elar_t2_b_key` | `std_taom_career_strings` | Choice `elven_archer_t2_b_key` |
| `taom_elar_t3_b_key` | `std_taom_career_strings` | Choice `elven_archer_t3_b_key` |
| `taom_elk_t2_a_key` | `std_taom_career_strings` | Choice `elk_rider_t2_a_key` |
| `taom_elk_t2_b_key` | `std_taom_career_strings` | Choice `elk_rider_t2_b_key` |
| `taom_elk_t3_b_key` | `std_taom_career_strings` | Choice `elk_rider_t3_b_key` |
| `taom_ew_t1_a_key_desc` | `std_taom_career_strings` | Choice `eotheod_windrider_t1_a_key` |
| `taom_ew_t1_b_key_desc` | `std_taom_career_strings` | Choice `eotheod_windrider_t1_b_key` |
| `taom_ew_t2_a_key_desc` | `std_taom_career_strings` | Choice `eotheod_windrider_t2_a_key` |
| `taom_ew_t2_b_key_desc` | `std_taom_career_strings` | Choice `eotheod_windrider_t2_b_key` |
| `taom_ew_t3_a_key_desc` | `std_taom_career_strings` | Choice `eotheod_windrider_t3_a_key` |
| `taom_ew_t3_b_key_desc` | `std_taom_career_strings` | Choice `eotheod_windrider_t3_b_key` |
| `taom_flr_t2_a_key` | `std_taom_career_strings` | Choice `fell_rider_t2_a_key` |
| `taom_flr_t2_b_key` | `std_taom_career_strings` | Choice `fell_rider_t2_b_key` |
| `taom_flr_t3_b_key` | `std_taom_career_strings` | Choice `fell_rider_t3_b_key` |
| `taom_gar_t2_a_key` | `std_taom_career_strings` | Choice `galadhrim_archer_t2_a_key` |
| `taom_gar_t2_b_key` | `std_taom_career_strings` | Choice `galadhrim_archer_t2_b_key` |
| `taom_gar_t3_b_key` | `std_taom_career_strings` | Choice `galadhrim_archer_t3_b_key` |
| `taom_gbs_t2_a_key` | `std_taom_career_strings` | Choice `goblin_sniper_t2_a_key` |
| `taom_gbs_t2_b_key` | `std_taom_career_strings` | Choice `goblin_sniper_t2_b_key` |
| `taom_gbs_t3_b_key` | `std_taom_career_strings` | Choice `goblin_sniper_t3_b_key` |
| `taom_goblin_sniper_root_desc` | `std_taom_career_strings` | Choice `goblin_sniper_root` |
| `taom_ig_t2_a_key` | `std_taom_career_strings` | Choice `ironguard_t2_a_key` |
| `taom_ig_t2_b_key` | `std_taom_career_strings` | Choice `ironguard_t2_b_key` |
| `taom_ig_t3_b_key` | `std_taom_career_strings` | Choice `ironguard_t3_b_key` |
| `taom_ig_t3_b_p2` | `std_taom_career_strings` | Choice `ironguard_t3_b_p2` |
| `taom_ldm_root_desc` | `std_taom_career_strings` | Choice `lokhas_drus_marksman_root` |
| `taom_ldm_t2_a_key` | `std_taom_career_strings` | Choice `lokhas_drus_marksman_t2_a_key` |
| `taom_ldm_t2_b_key` | `std_taom_career_strings` | Choice `lokhas_drus_marksman_t2_b_key` |
| `taom_ldm_t3_b_key` | `std_taom_career_strings` | Choice `lokhas_drus_marksman_t3_b_key` |
| `taom_mahud_beast_rider_root_desc` | `std_taom_career_strings` | Choice `mahud_beast_rider_root` |
| `taom_mbr_t1a_key` | `std_taom_career_strings` | Choice `mahud_beast_rider_t1_a_key` |
| `taom_mbr_t1b_key` | `std_taom_career_strings` | Choice `mahud_beast_rider_t1_b_key` |
| `taom_mbr_t2a_key` | `std_taom_career_strings` | Choice `mahud_beast_rider_t2_a_key` |
| `taom_mbr_t2b_key` | `std_taom_career_strings` | Choice `mahud_beast_rider_t2_b_key` |
| `taom_mbr_t3b_key` | `std_taom_career_strings` | Choice `mahud_beast_rider_t3_b_key` |
| `taom_mc_t1_a_key_desc` | `std_taom_career_strings` | Choice `mulkerhili_cultist_t1_a_key` |
| `taom_mc_t1_b_key_desc` | `std_taom_career_strings` | Choice `mulkerhili_cultist_t1_b_key` |
| `taom_mc_t2_a_key_desc` | `std_taom_career_strings` | Choice `mulkerhili_cultist_t2_a_key` |
| `taom_mc_t2_b_key_desc` | `std_taom_career_strings` | Choice `mulkerhili_cultist_t2_b_key` |
| `taom_mc_t3_a_key_desc` | `std_taom_career_strings` | Choice `mulkerhili_cultist_t3_a_key` |
| `taom_mc_t3_b_key_desc` | `std_taom_career_strings` | Choice `mulkerhili_cultist_t3_b_key` |
| `taom_moa_t1_a_key_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t1_a_key` |
| `taom_moa_t1_b_key_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t1_b_key` |
| `taom_moa_t1_b_p4_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t1_b_p4` |
| `taom_moa_t2_a_key_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t2_a_key` |
| `taom_moa_t2_b_key_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t2_b_key` |
| `taom_moa_t2_b_p1_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t2_b_p1` |
| `taom_moa_t2_b_p4_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t2_b_p4` |
| `taom_moa_t3_a_key_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t3_a_key` |
| `taom_moa_t3_b_key_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t3_b_key` |
| `taom_moa_t3_b_p1_desc` | `std_taom_career_strings` | Choice `marksman_of_aldburg_t3_b_p1` |
| `taom_nca_t2_a_key` | `std_taom_career_strings` | Choice `necromancer_acolyte_t2_a_key` |
| `taom_nca_t2_b_key` | `std_taom_career_strings` | Choice `necromancer_acolyte_t2_b_key` |
| `taom_nca_t3_b_key` | `std_taom_career_strings` | Choice `necromancer_acolyte_t3_b_key` |
| `taom_ohw_root_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_root` |
| `taom_ohw_t1_a_key_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_t1_a_key` |
| `taom_ohw_t1_b_key_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_t1_b_key` |
| `taom_ohw_t2_a_key_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_t2_a_key` |
| `taom_ohw_t2_b_key_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_t2_b_key` |
| `taom_ohw_t3_a_key_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_t3_a_key` |
| `taom_ohw_t3_b_key_desc` | `std_taom_career_strings` | Choice `olog_hai_warchief_t3_b_key` |
| `taom_pezarsani_javelineer_root_desc` | `std_taom_career_strings` | Choice `pezarsani_javelineer_root` |
| `taom_pj_t2a_key` | `std_taom_career_strings` | Choice `pezarsani_javelineer_t2_a_key` |
| `taom_pj_t2b_key` | `std_taom_career_strings` | Choice `pezarsani_javelineer_t2_b_key` |
| `taom_pj_t3b_key` | `std_taom_career_strings` | Choice `pezarsani_javelineer_t3_b_key` |
| `taom_rivendell_knight_root_desc` | `std_taom_career_strings` | Choice `rivendell_knight_root` |
| `taom_rr_t2_a_key` | `std_taom_career_strings` | Choice `ram_rider_t2_a_key` |
| `taom_rr_t2_b_key` | `std_taom_career_strings` | Choice `ram_rider_t2_b_key` |
| `taom_rr_t3_b_key` | `std_taom_career_strings` | Choice `ram_rider_t3_b_key` |
| `taom_rvk_t2_a_key` | `std_taom_career_strings` | Choice `rivendell_knight_t2_a_key` |
| `taom_rvk_t2_b_key` | `std_taom_career_strings` | Choice `rivendell_knight_t2_b_key` |
| `taom_rvk_t3_b_key` | `std_taom_career_strings` | Choice `rivendell_knight_t3_b_key` |
| `taom_sb_t2a_key` | `std_taom_career_strings` | Choice `steppe_bowmaster_t2_a_key` |
| `taom_sb_t2b_key` | `std_taom_career_strings` | Choice `steppe_bowmaster_t2_b_key` |
| `taom_sb_t3b_key` | `std_taom_career_strings` | Choice `steppe_bowmaster_t3_b_key` |
| `taom_shadow_walker_root_desc` | `std_taom_career_strings` | Choice `shadow_walker_root` |
| `taom_shadow_warrior_root_desc` | `std_taom_career_strings` | Choice `shadow_warrior_root` |
| `taom_shw_t2_a_key` | `std_taom_career_strings` | Choice `shadow_walker_t2_a_key` |
| `taom_shw_t2_b_key` | `std_taom_career_strings` | Choice `shadow_walker_t2_b_key` |
| `taom_shw_t3_b_key` | `std_taom_career_strings` | Choice `shadow_walker_t3_b_key` |
| `taom_shw_t3_b_p2` | `std_taom_career_strings` | Choice `shadow_walker_t3_b_p2` |
| `taom_snt_t2_a_key` | `std_taom_career_strings` | Choice `sentinel_t2_a_key` |
| `taom_snt_t2_b_key` | `std_taom_career_strings` | Choice `sentinel_t2_b_key` |
| `taom_snt_t3_b_key` | `std_taom_career_strings` | Choice `sentinel_t3_b_key` |
| `taom_sr_root_desc` | `std_taom_career_strings` | Choice `snaga_rider_root` |
| `taom_sr_t1_a_key_desc` | `std_taom_career_strings` | Choice `snaga_rider_t1_a_key` |
| `taom_sr_t1_b_key_desc` | `std_taom_career_strings` | Choice `snaga_rider_t1_b_key` |
| `taom_sr_t1_b_p3_desc` | `std_taom_career_strings` | Choice `snaga_rider_t1_b_p3` |
| `taom_sr_t2_a_key_desc` | `std_taom_career_strings` | Choice `snaga_rider_t2_a_key` |
| `taom_sr_t2_b_key_desc` | `std_taom_career_strings` | Choice `snaga_rider_t2_b_key` |
| `taom_sr_t3_a_key_desc` | `std_taom_career_strings` | Choice `snaga_rider_t3_a_key` |
| `taom_sr_t3_b_key_desc` | `std_taom_career_strings` | Choice `snaga_rider_t3_b_key` |
| `taom_sr_t3_b_p1_desc` | `std_taom_career_strings` | Choice `snaga_rider_t3_b_p1` |
| `taom_steppe_bowmaster_root_desc` | `std_taom_career_strings` | Choice `steppe_bowmaster_root` |
| `taom_sva_t2_a_key` | `std_taom_career_strings` | Choice `silvan_archer_t2_a_key` |
| `taom_sva_t2_b_key` | `std_taom_career_strings` | Choice `silvan_archer_t2_b_key` |
| `taom_sva_t3_b_key` | `std_taom_career_strings` | Choice `silvan_archer_t3_b_key` |
| `taom_swr_t2_a_key` | `std_taom_career_strings` | Choice `shadow_warrior_t2_a_key` |
| `taom_swr_t2_b_key` | `std_taom_career_strings` | Choice `shadow_warrior_t2_b_key` |
| `taom_swr_t3_b_key` | `std_taom_career_strings` | Choice `shadow_warrior_t3_b_key` |
| `taom_swr_t3_b_p2` | `std_taom_career_strings` | Choice `shadow_warrior_t3_b_p2` |
| `taom_toj_t1a_key` | `std_taom_career_strings` | Choice `tribesman_of_jelut_t1_a_key` |
| `taom_toj_t1b_key` | `std_taom_career_strings` | Choice `tribesman_of_jelut_t1_b_key` |
| `taom_toj_t2a_key` | `std_taom_career_strings` | Choice `tribesman_of_jelut_t2_a_key` |
| `taom_toj_t2b_key` | `std_taom_career_strings` | Choice `tribesman_of_jelut_t2_b_key` |
| `taom_toj_t3a_key` | `std_taom_career_strings` | Choice `tribesman_of_jelut_t3_a_key` |
| `taom_toj_t3b_key` | `std_taom_career_strings` | Choice `tribesman_of_jelut_t3_b_key` |
| `taom_tribesman_of_jelut_root_desc` | `std_taom_career_strings` | Choice `tribesman_of_jelut_root` |
| `taom_ub_t2_a_key` | `std_taom_career_strings` | Choice `uruk_berserker_t2_a_key` |
| `taom_ub_t2_b_key` | `std_taom_career_strings` | Choice `uruk_berserker_t2_b_key` |
| `taom_ub_t3_b_key` | `std_taom_career_strings` | Choice `uruk_berserker_t3_b_key` |
| `taom_ub_t3_b_p2` | `std_taom_career_strings` | Choice `uruk_berserker_t3_b_p2` |
| `taom_ucb_t2_a_key` | `std_taom_career_strings` | Choice `uruk_crossbow_t2_a_key` |
| `taom_ucb_t2_b_key` | `std_taom_career_strings` | Choice `uruk_crossbow_t2_b_key` |
| `taom_ucb_t3_b_key` | `std_taom_career_strings` | Choice `uruk_crossbow_t3_b_key` |
| `taom_warg_scout_root_desc` | `std_taom_career_strings` | Choice `warg_scout_root` |
| `taom_wdn_t2_a_key` | `std_taom_career_strings` | Choice `warden_t2_a_key` |
| `taom_wdn_t3_b_key` | `std_taom_career_strings` | Choice `warden_t3_b_key` |
| `taom_wdn_t3_b_p2` | `std_taom_career_strings` | Choice `warden_t3_b_p2` |
| `taom_wh_root_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_root` |
| `taom_wh_t1_a_key_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_t1_a_key` |
| `taom_wh_t1_b_key_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_t1_b_key` |
| `taom_wh_t2_a_key_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_t2_a_key` |
| `taom_wh_t2_b_key_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_t2_b_key` |
| `taom_wh_t3_a_key_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_t3_a_key` |
| `taom_wh_t3_b_key_desc` | `std_taom_career_strings` | Choice `wolfskin_hunter_t3_b_key` |
| `taom_wpl_t2_a_key` | `std_taom_career_strings` | Choice `warg_pack_leader_t2_a_key` |
| `taom_wpl_t2_b_key` | `std_taom_career_strings` | Choice `warg_pack_leader_t2_b_key` |
| `taom_wpl_t3_b_key` | `std_taom_career_strings` | Choice `warg_pack_leader_t3_b_key` |
| `taom_ws_root_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_root` |
| `taom_ws_t1_a_key_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t1_a_key` |
| `taom_ws_t1_b_key_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t1_b_key` |
| `taom_ws_t1_b_p4_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t1_b_p4` |
| `taom_ws_t2_a_key_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t2_a_key` |
| `taom_ws_t2_b_key_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t2_b_key` |
| `taom_ws_t3_a_key_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t3_a_key` |
| `taom_ws_t3_b_key_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t3_b_key` |
| `taom_ws_t3_b_p1_desc` | `std_taom_career_strings` | Choice `watchman_of_stangard_t3_b_p1` |
| `taom_wsc_t2_a_key` | `std_taom_career_strings` | Choice `warg_scout_t2_a_key` |
| `taom_wsc_t2_b_key` | `std_taom_career_strings` | Choice `warg_scout_t2_b_key` |
| `taom_wsc_t3_b_key` | `std_taom_career_strings` | Choice `warg_scout_t3_b_key` |
| `taom_abanissa_house_guard_root_desc` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_root` |
| `taom_abanissa_ivory_rider_root_desc` | `std_taom_career_data_strings` | Choice `abanissa_ivory_rider_root` |
| `taom_abanissa_jiret_javelineer_root_desc` | `std_taom_career_data_strings` | Choice `abanissa_jiret_javelineer_root` |
| `taom_ability_abanissa_house_guard_tt` | `std_taom_career_data_strings` | AbilityTemplate `abanissa_house_guard_ability` |
| `taom_ability_abanissa_ivory_rider_tt` | `std_taom_career_data_strings` | AbilityTemplate `abanissa_ivory_rider_ability` |
| `taom_ability_abanissa_jiret_javelineer_tt` | `std_taom_career_data_strings` | AbilityTemplate `abanissa_jiret_javelineer_ability` |
| `taom_ability_archer_of_eastbank_tt` | `std_taom_career_data_strings` | AbilityTemplate `archer_of_eastbank_ability` |
| `taom_ability_axe_warden_of_beorns_hall_tt` | `std_taom_career_data_strings` | AbilityTemplate `axe_warden_of_beorns_hall_ability` |
| `taom_ability_bowman_of_minhiriath_tt` | `std_taom_career_data_strings` | AbilityTemplate `bowman_of_minhiriath_ability` |
| `taom_ability_bowman_of_redwater_tt` | `std_taom_career_data_strings` | AbilityTemplate `bowman_of_redwater_ability` |
| `taom_ability_captain_of_cameth_brin_tt` | `std_taom_career_data_strings` | AbilityTemplate `captain_of_cameth_brin_ability` |
| `taom_ability_craig_crag_stalker_tt` | `std_taom_career_data_strings` | AbilityTemplate `craig_crag_stalker_ability` |
| `taom_ability_craig_pit_driver_tt` | `std_taom_career_data_strings` | AbilityTemplate `craig_pit_driver_ability` |
| `taom_ability_craig_warg_master_tt` | `std_taom_career_data_strings` | AbilityTemplate `craig_warg_master_ability` |
| `taom_ability_falathrim_blade_dancer_tt` | `std_taom_career_data_strings` | AbilityTemplate `falathrim_blade_dancer_ability` |
| `taom_ability_falathrim_mariner_tt` | `std_taom_career_data_strings` | AbilityTemplate `falathrim_mariner_ability` |
| `taom_ability_falathrim_sentinel_tt` | `std_taom_career_data_strings` | AbilityTemplate `falathrim_sentinel_ability` |
| `taom_ability_goblin_troll_driver_tt` | `std_taom_career_data_strings` | AbilityTemplate `goblin_troll_driver_ability` |
| `taom_ability_goblin_tunnel_stalker_tt` | `std_taom_career_data_strings` | AbilityTemplate `goblin_tunnel_stalker_ability` |
| `taom_ability_goblin_warg_master_tt` | `std_taom_career_data_strings` | AbilityTemplate `goblin_warg_master_ability` |
| `taom_ability_hewer_of_belegost_tt` | `std_taom_career_data_strings` | AbilityTemplate `hewer_of_belegost_ability` |
| `taom_ability_hewer_of_ironwood_hall_tt` | `std_taom_career_data_strings` | AbilityTemplate `hewer_of_ironwood_hall_ability` |
| `taom_ability_knight_of_arthedain_tt` | `std_taom_career_data_strings` | AbilityTemplate `knight_of_arthedain_ability` |
| `taom_ability_knight_of_cardolan_tt` | `std_taom_career_data_strings` | AbilityTemplate `knight_of_cardolan_ability` |
| `taom_ability_marksman_of_westmark_tt` | `std_taom_career_data_strings` | AbilityTemplate `marksman_of_westmark_ability` |
| `taom_ability_misty_deep_marksman_tt` | `std_taom_career_data_strings` | AbilityTemplate `misty_deep_marksman_ability` |
| `taom_ability_misty_troll_goad_tt` | `std_taom_career_data_strings` | AbilityTemplate `misty_troll_goad_ability` |
| `taom_ability_misty_warg_chieftain_tt` | `std_taom_career_data_strings` | AbilityTemplate `misty_warg_chieftain_ability` |
| `taom_ability_nogrod_arbalester_tt` | `std_taom_career_data_strings` | AbilityTemplate `nogrod_arbalester_ability` |
| `taom_ability_ranger_of_the_angle_tt` | `std_taom_career_data_strings` | AbilityTemplate `ranger_of_the_angle_ability` |
| `taom_ability_ranger_of_the_north_tt` | `std_taom_career_data_strings` | AbilityTemplate `ranger_of_the_north_ability` |
| `taom_ability_rider_of_the_fells_tt` | `std_taom_career_data_strings` | AbilityTemplate `rider_of_the_fells_ability` |
| `taom_ability_rider_of_the_vales_tt` | `std_taom_career_data_strings` | AbilityTemplate `rider_of_the_vales_ability` |
| `taom_ability_rider_of_vidugard_tt` | `std_taom_career_data_strings` | AbilityTemplate `rider_of_vidugard_ability` |
| `taom_ability_river_rider_of_seagate_tt` | `std_taom_career_data_strings` | AbilityTemplate `river_rider_of_seagate_ability` |
| `taom_ability_shaghana_beast_rider_tt` | `std_taom_career_data_strings` | AbilityTemplate `shaghana_beast_rider_ability` |
| `taom_ability_shaghana_chatak_javelineer_tt` | `std_taom_career_data_strings` | AbilityTemplate `shaghana_chatak_javelineer_ability` |
| `taom_ability_shaghana_zajana_tribesman_tt` | `std_taom_career_data_strings` | AbilityTemplate `shaghana_zajana_tribesman_ability` |
| `taom_ability_spear_warden_of_vinewatch_tt` | `std_taom_career_data_strings` | AbilityTemplate `spear_warden_of_vinewatch_ability` |
| `taom_ability_warden_of_fornost_tt` | `std_taom_career_data_strings` | AbilityTemplate `warden_of_fornost_ability` |
| `taom_ability_warden_of_the_forest_gate_tt` | `std_taom_career_data_strings` | AbilityTemplate `warden_of_the_forest_gate_ability` |
| `taom_ability_warden_of_thorins_halls_tt` | `std_taom_career_data_strings` | AbilityTemplate `warden_of_thorins_halls_ability` |
| `taom_ability_warden_of_tyrn_gorthad_tt` | `std_taom_career_data_strings` | AbilityTemplate `warden_of_tyrn_gorthad_ability` |
| `taom_ability_warden_of_wainwatch_tt` | `std_taom_career_data_strings` | AbilityTemplate `warden_of_wainwatch_ability` |
| `taom_ability_woodward_of_the_forest_road_tt` | `std_taom_career_data_strings` | AbilityTemplate `woodward_of_the_forest_road_ability` |
| `taom_ahg_t1a_key` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_t1_a_key` |
| `taom_ahg_t1b_key` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_t1_b_key` |
| `taom_ahg_t2a_key` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_t2_a_key` |
| `taom_ahg_t2b_key` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_t2_b_key` |
| `taom_ahg_t3a_key` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_t3_a_key` |
| `taom_ahg_t3b_key` | `std_taom_career_data_strings` | Choice `abanissa_house_guard_t3_b_key` |
| `taom_air_t1a_key` | `std_taom_career_data_strings` | Choice `abanissa_ivory_rider_t1_a_key` |
| `taom_air_t1b_key` | `std_taom_career_data_strings` | Choice `abanissa_ivory_rider_t1_b_key` |
| `taom_air_t2a_key` | `std_taom_career_data_strings` | Choice `abanissa_ivory_rider_t2_a_key` |
| `taom_air_t2b_key` | `std_taom_career_data_strings` | Choice `abanissa_ivory_rider_t2_b_key` |
| `taom_air_t3b_key` | `std_taom_career_data_strings` | Choice `abanissa_ivory_rider_t3_b_key` |
| `taom_ajj_t2a_key` | `std_taom_career_data_strings` | Choice `abanissa_jiret_javelineer_t2_a_key` |
| `taom_ajj_t2b_key` | `std_taom_career_data_strings` | Choice `abanissa_jiret_javelineer_t2_b_key` |
| `taom_ajj_t3b_key` | `std_taom_career_data_strings` | Choice `abanissa_jiret_javelineer_t3_b_key` |
| `taom_aoe_t2_a_key` | `std_taom_career_data_strings` | Choice `archer_of_eastbank_t2_a_key` |
| `taom_aoe_t2_b_key` | `std_taom_career_data_strings` | Choice `archer_of_eastbank_t2_b_key` |
| `taom_aoe_t3_b_key` | `std_taom_career_data_strings` | Choice `archer_of_eastbank_t3_b_key` |
| `taom_awbh_t2_a_key` | `std_taom_career_data_strings` | Choice `axe_warden_of_beorns_hall_t2_a_key` |
| `taom_awbh_t2_b_key` | `std_taom_career_data_strings` | Choice `axe_warden_of_beorns_hall_t2_b_key` |
| `taom_awbh_t3_b_key` | `std_taom_career_data_strings` | Choice `axe_warden_of_beorns_hall_t3_b_key` |
| `taom_awbh_t3_b_p2` | `std_taom_career_data_strings` | Choice `axe_warden_of_beorns_hall_t3_b_p2` |
| `taom_bom_t1a_key` | `std_taom_career_data_strings` | Choice `bowman_of_minhiriath_t1_a_key` |
| `taom_bom_t1b_key` | `std_taom_career_data_strings` | Choice `bowman_of_minhiriath_t1_b_key` |
| `taom_bom_t2a_key` | `std_taom_career_data_strings` | Choice `bowman_of_minhiriath_t2_a_key` |
| `taom_bom_t2b_key` | `std_taom_career_data_strings` | Choice `bowman_of_minhiriath_t2_b_key` |
| `taom_bom_t3b_key` | `std_taom_career_data_strings` | Choice `bowman_of_minhiriath_t3_b_key` |
| `taom_bowman_of_minhiriath_root_desc` | `std_taom_career_data_strings` | Choice `bowman_of_minhiriath_root` |
| `taom_bwr_t2_a_key` | `std_taom_career_data_strings` | Choice `bowman_of_redwater_t2_a_key` |
| `taom_bwr_t2_b_key` | `std_taom_career_data_strings` | Choice `bowman_of_redwater_t2_b_key` |
| `taom_bwr_t3_b_key` | `std_taom_career_data_strings` | Choice `bowman_of_redwater_t3_b_key` |
| `taom_ccs_t2_a_key` | `std_taom_career_data_strings` | Choice `craig_crag_stalker_t2_a_key` |
| `taom_ccs_t2_b_key` | `std_taom_career_data_strings` | Choice `craig_crag_stalker_t2_b_key` |
| `taom_ccs_t3_b_key` | `std_taom_career_data_strings` | Choice `craig_crag_stalker_t3_b_key` |
| `taom_cf_captain_of_osgiliath_f6_c` | `std_taom_career_data_strings` | Choice `captain_of_osgiliath_f6_c` |
| `taom_cf_knight_of_belfalas_f6_c` | `std_taom_career_data_strings` | Choice `knight_of_belfalas_f6_c` |
| `taom_cf_ranger_of_ithilien_f6_c` | `std_taom_career_data_strings` | Choice `ranger_of_ithilien_f6_c` |
| `taom_cocb_root_desc` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_root` |
| `taom_cocb_t1a_key` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_t1_a_key` |
| `taom_cocb_t1b_key` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_t1_b_key` |
| `taom_cocb_t2a_key` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_t2_a_key` |
| `taom_cocb_t2b_key` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_t2_b_key` |
| `taom_cocb_t3a_key` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_t3_a_key` |
| `taom_cocb_t3b_key` | `std_taom_career_data_strings` | Choice `captain_of_cameth_brin_t3_b_key` |
| `taom_cpd_t2_a_key` | `std_taom_career_data_strings` | Choice `craig_pit_driver_t2_a_key` |
| `taom_cpd_t2_b_key` | `std_taom_career_data_strings` | Choice `craig_pit_driver_t2_b_key` |
| `taom_cpd_t3_b_key` | `std_taom_career_data_strings` | Choice `craig_pit_driver_t3_b_key` |
| `taom_cpd_t3_b_p2` | `std_taom_career_data_strings` | Choice `craig_pit_driver_t3_b_p2` |
| `taom_craig_crag_stalker_root_desc` | `std_taom_career_data_strings` | Choice `craig_crag_stalker_root` |
| `taom_craig_pit_driver_root_desc` | `std_taom_career_data_strings` | Choice `craig_pit_driver_root` |
| `taom_cwm_t2_a_key` | `std_taom_career_data_strings` | Choice `craig_warg_master_t2_a_key` |
| `taom_cwm_t2_b_key` | `std_taom_career_data_strings` | Choice `craig_warg_master_t2_b_key` |
| `taom_cwm_t3_b_key` | `std_taom_career_data_strings` | Choice `craig_warg_master_t3_b_key` |
| `taom_falathrim_mariner_root_desc` | `std_taom_career_data_strings` | Choice `falathrim_mariner_root` |
| `taom_fbd_t2_a_key` | `std_taom_career_data_strings` | Choice `falathrim_blade_dancer_t2_a_key` |
| `taom_fbd_t2_b_key` | `std_taom_career_data_strings` | Choice `falathrim_blade_dancer_t2_b_key` |
| `taom_fbd_t3_b_key` | `std_taom_career_data_strings` | Choice `falathrim_blade_dancer_t3_b_key` |
| `taom_fbd_t3_b_p2` | `std_taom_career_data_strings` | Choice `falathrim_blade_dancer_t3_b_p2` |
| `taom_fmr_t2_a_key` | `std_taom_career_data_strings` | Choice `falathrim_mariner_t2_a_key` |
| `taom_fmr_t2_b_key` | `std_taom_career_data_strings` | Choice `falathrim_mariner_t2_b_key` |
| `taom_fmr_t3_b_key` | `std_taom_career_data_strings` | Choice `falathrim_mariner_t3_b_key` |
| `taom_fsn_t2_a_key` | `std_taom_career_data_strings` | Choice `falathrim_sentinel_t2_a_key` |
| `taom_fsn_t2_b_key` | `std_taom_career_data_strings` | Choice `falathrim_sentinel_t2_b_key` |
| `taom_fsn_t3_b_key` | `std_taom_career_data_strings` | Choice `falathrim_sentinel_t3_b_key` |
| `taom_goblin_troll_driver_root_desc` | `std_taom_career_data_strings` | Choice `goblin_troll_driver_root` |
| `taom_goblin_tunnel_stalker_root_desc` | `std_taom_career_data_strings` | Choice `goblin_tunnel_stalker_root` |
| `taom_gtd_t2_a_key` | `std_taom_career_data_strings` | Choice `goblin_troll_driver_t2_a_key` |
| `taom_gtd_t2_b_key` | `std_taom_career_data_strings` | Choice `goblin_troll_driver_t2_b_key` |
| `taom_gtd_t3_b_key` | `std_taom_career_data_strings` | Choice `goblin_troll_driver_t3_b_key` |
| `taom_gtd_t3_b_p2` | `std_taom_career_data_strings` | Choice `goblin_troll_driver_t3_b_p2` |
| `taom_gts_t2_a_key` | `std_taom_career_data_strings` | Choice `goblin_tunnel_stalker_t2_a_key` |
| `taom_gts_t2_b_key` | `std_taom_career_data_strings` | Choice `goblin_tunnel_stalker_t2_b_key` |
| `taom_gts_t3_b_key` | `std_taom_career_data_strings` | Choice `goblin_tunnel_stalker_t3_b_key` |
| `taom_gwm_t2_a_key` | `std_taom_career_data_strings` | Choice `goblin_warg_master_t2_a_key` |
| `taom_gwm_t2_b_key` | `std_taom_career_data_strings` | Choice `goblin_warg_master_t2_b_key` |
| `taom_gwm_t3_b_key` | `std_taom_career_data_strings` | Choice `goblin_warg_master_t3_b_key` |
| `taom_hiwh_t2_a_key` | `std_taom_career_data_strings` | Choice `hewer_of_ironwood_hall_t2_a_key` |
| `taom_hiwh_t2_b_key` | `std_taom_career_data_strings` | Choice `hewer_of_ironwood_hall_t2_b_key` |
| `taom_hiwh_t3_b_key` | `std_taom_career_data_strings` | Choice `hewer_of_ironwood_hall_t3_b_key` |
| `taom_hiwh_t3_b_p2` | `std_taom_career_data_strings` | Choice `hewer_of_ironwood_hall_t3_b_p2` |
| `taom_hob_t2_a_key` | `std_taom_career_data_strings` | Choice `hewer_of_belegost_t2_a_key` |
| `taom_hob_t2_b_key` | `std_taom_career_data_strings` | Choice `hewer_of_belegost_t2_b_key` |
| `taom_hob_t3_b_key` | `std_taom_career_data_strings` | Choice `hewer_of_belegost_t3_b_key` |
| `taom_hob_t3_b_p2` | `std_taom_career_data_strings` | Choice `hewer_of_belegost_t3_b_p2` |
| `taom_knight_of_arthedain_root_desc` | `std_taom_career_data_strings` | Choice `knight_of_arthedain_root` |
| `taom_knight_of_cardolan_root_desc` | `std_taom_career_data_strings` | Choice `knight_of_cardolan_root` |
| `taom_koa_t2a_key` | `std_taom_career_data_strings` | Choice `knight_of_arthedain_t2_a_key` |
| `taom_koa_t2b_key` | `std_taom_career_data_strings` | Choice `knight_of_arthedain_t2_b_key` |
| `taom_koa_t3a_key` | `std_taom_career_data_strings` | Choice `knight_of_arthedain_t3_a_key` |
| `taom_koc_t2a_key` | `std_taom_career_data_strings` | Choice `knight_of_cardolan_t2_a_key` |
| `taom_koc_t2b_key` | `std_taom_career_data_strings` | Choice `knight_of_cardolan_t2_b_key` |
| `taom_koc_t3a_key` | `std_taom_career_data_strings` | Choice `knight_of_cardolan_t3_a_key` |
| `taom_mdm_t2_a_key` | `std_taom_career_data_strings` | Choice `misty_deep_marksman_t2_a_key` |
| `taom_mdm_t2_b_key` | `std_taom_career_data_strings` | Choice `misty_deep_marksman_t2_b_key` |
| `taom_mdm_t3_b_key` | `std_taom_career_data_strings` | Choice `misty_deep_marksman_t3_b_key` |
| `taom_misty_deep_marksman_root_desc` | `std_taom_career_data_strings` | Choice `misty_deep_marksman_root` |
| `taom_misty_troll_goad_root_desc` | `std_taom_career_data_strings` | Choice `misty_troll_goad_root` |
| `taom_mow_t1_a_key_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t1_a_key` |
| `taom_mow_t1_b_key_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t1_b_key` |
| `taom_mow_t1_b_p4_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t1_b_p4` |
| `taom_mow_t2_a_key_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t2_a_key` |
| `taom_mow_t2_b_key_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t2_b_key` |
| `taom_mow_t2_b_p1_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t2_b_p1` |
| `taom_mow_t2_b_p4_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t2_b_p4` |
| `taom_mow_t3_a_key_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t3_a_key` |
| `taom_mow_t3_b_key_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t3_b_key` |
| `taom_mow_t3_b_p1_desc` | `std_taom_career_data_strings` | Choice `marksman_of_westmark_t3_b_p1` |
| `taom_mtg_t2_a_key` | `std_taom_career_data_strings` | Choice `misty_troll_goad_t2_a_key` |
| `taom_mtg_t2_b_key` | `std_taom_career_data_strings` | Choice `misty_troll_goad_t2_b_key` |
| `taom_mtg_t3_b_key` | `std_taom_career_data_strings` | Choice `misty_troll_goad_t3_b_key` |
| `taom_mtg_t3_b_p2` | `std_taom_career_data_strings` | Choice `misty_troll_goad_t3_b_p2` |
| `taom_mwc_t2_a_key` | `std_taom_career_data_strings` | Choice `misty_warg_chieftain_t2_a_key` |
| `taom_mwc_t2_b_key` | `std_taom_career_data_strings` | Choice `misty_warg_chieftain_t2_b_key` |
| `taom_mwc_t3_b_key` | `std_taom_career_data_strings` | Choice `misty_warg_chieftain_t3_b_key` |
| `taom_nga_t2_a_key` | `std_taom_career_data_strings` | Choice `nogrod_arbalester_t2_a_key` |
| `taom_nga_t2_b_key` | `std_taom_career_data_strings` | Choice `nogrod_arbalester_t2_b_key` |
| `taom_nga_t3_b_key` | `std_taom_career_data_strings` | Choice `nogrod_arbalester_t3_b_key` |
| `taom_ranger_of_the_angle_root_desc` | `std_taom_career_data_strings` | Choice `ranger_of_the_angle_root` |
| `taom_ranger_of_the_north_root_desc` | `std_taom_career_data_strings` | Choice `ranger_of_the_north_root` |
| `taom_rider_of_the_fells_root_desc` | `std_taom_career_data_strings` | Choice `rider_of_the_fells_root` |
| `taom_rider_of_the_vales_root_desc` | `std_taom_career_data_strings` | Choice `rider_of_the_vales_root` |
| `taom_river_rider_of_seagate_root_desc` | `std_taom_career_data_strings` | Choice `river_rider_of_seagate_root` |
| `taom_rota_t1a_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_angle_t1_a_key` |
| `taom_rota_t1b_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_angle_t1_b_key` |
| `taom_rota_t2a_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_angle_t2_a_key` |
| `taom_rota_t2b_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_angle_t2_b_key` |
| `taom_rota_t3b_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_angle_t3_b_key` |
| `taom_rotf_t2a_key` | `std_taom_career_data_strings` | Choice `rider_of_the_fells_t2_a_key` |
| `taom_rotf_t2b_key` | `std_taom_career_data_strings` | Choice `rider_of_the_fells_t2_b_key` |
| `taom_rotf_t3a_key` | `std_taom_career_data_strings` | Choice `rider_of_the_fells_t3_a_key` |
| `taom_rotn_t1a_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_north_t1_a_key` |
| `taom_rotn_t1b_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_north_t1_b_key` |
| `taom_rotn_t2a_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_north_t2_a_key` |
| `taom_rotn_t2b_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_north_t2_b_key` |
| `taom_rotn_t3b_key` | `std_taom_career_data_strings` | Choice `ranger_of_the_north_t3_b_key` |
| `taom_rotv_t2_a_key` | `std_taom_career_data_strings` | Choice `rider_of_the_vales_t2_a_key` |
| `taom_rotv_t2_b_key` | `std_taom_career_data_strings` | Choice `rider_of_the_vales_t2_b_key` |
| `taom_rotv_t3_b_key` | `std_taom_career_data_strings` | Choice `rider_of_the_vales_t3_b_key` |
| `taom_rov_t1_a_key_desc` | `std_taom_career_data_strings` | Choice `rider_of_vidugard_t1_a_key` |
| `taom_rov_t1_b_key_desc` | `std_taom_career_data_strings` | Choice `rider_of_vidugard_t1_b_key` |
| `taom_rov_t2_a_key_desc` | `std_taom_career_data_strings` | Choice `rider_of_vidugard_t2_a_key` |
| `taom_rov_t2_b_key_desc` | `std_taom_career_data_strings` | Choice `rider_of_vidugard_t2_b_key` |
| `taom_rov_t3_a_key_desc` | `std_taom_career_data_strings` | Choice `rider_of_vidugard_t3_a_key` |
| `taom_rov_t3_b_key_desc` | `std_taom_career_data_strings` | Choice `rider_of_vidugard_t3_b_key` |
| `taom_rros_t2_a_key` | `std_taom_career_data_strings` | Choice `river_rider_of_seagate_t2_a_key` |
| `taom_rros_t2_b_key` | `std_taom_career_data_strings` | Choice `river_rider_of_seagate_t2_b_key` |
| `taom_rros_t3_b_key` | `std_taom_career_data_strings` | Choice `river_rider_of_seagate_t3_b_key` |
| `taom_sbr_t1a_key` | `std_taom_career_data_strings` | Choice `shaghana_beast_rider_t1_a_key` |
| `taom_sbr_t1b_key` | `std_taom_career_data_strings` | Choice `shaghana_beast_rider_t1_b_key` |
| `taom_sbr_t2a_key` | `std_taom_career_data_strings` | Choice `shaghana_beast_rider_t2_a_key` |
| `taom_sbr_t2b_key` | `std_taom_career_data_strings` | Choice `shaghana_beast_rider_t2_b_key` |
| `taom_sbr_t3b_key` | `std_taom_career_data_strings` | Choice `shaghana_beast_rider_t3_b_key` |
| `taom_scj_t2a_key` | `std_taom_career_data_strings` | Choice `shaghana_chatak_javelineer_t2_a_key` |
| `taom_scj_t2b_key` | `std_taom_career_data_strings` | Choice `shaghana_chatak_javelineer_t2_b_key` |
| `taom_scj_t3b_key` | `std_taom_career_data_strings` | Choice `shaghana_chatak_javelineer_t3_b_key` |
| `taom_shaghana_beast_rider_root_desc` | `std_taom_career_data_strings` | Choice `shaghana_beast_rider_root` |
| `taom_shaghana_chatak_javelineer_root_desc` | `std_taom_career_data_strings` | Choice `shaghana_chatak_javelineer_root` |
| `taom_shaghana_zajana_tribesman_root_desc` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_root` |
| `taom_swov_t2_a_key` | `std_taom_career_data_strings` | Choice `spear_warden_of_vinewatch_t2_a_key` |
| `taom_swov_t2_b_key` | `std_taom_career_data_strings` | Choice `spear_warden_of_vinewatch_t2_b_key` |
| `taom_swov_t3_b_key` | `std_taom_career_data_strings` | Choice `spear_warden_of_vinewatch_t3_b_key` |
| `taom_swov_t3_b_p2` | `std_taom_career_data_strings` | Choice `spear_warden_of_vinewatch_t3_b_p2` |
| `taom_szt_t1a_key` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_t1_a_key` |
| `taom_szt_t1b_key` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_t1_b_key` |
| `taom_szt_t2a_key` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_t2_a_key` |
| `taom_szt_t2b_key` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_t2_b_key` |
| `taom_szt_t3a_key` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_t3_a_key` |
| `taom_szt_t3b_key` | `std_taom_career_data_strings` | Choice `shaghana_zajana_tribesman_t3_b_key` |
| `taom_wfg_t2_a_key` | `std_taom_career_data_strings` | Choice `warden_of_the_forest_gate_t2_a_key` |
| `taom_wfg_t2_b_key` | `std_taom_career_data_strings` | Choice `warden_of_the_forest_gate_t2_b_key` |
| `taom_wfg_t3_b_key` | `std_taom_career_data_strings` | Choice `warden_of_the_forest_gate_t3_b_key` |
| `taom_wfg_t3_b_p2` | `std_taom_career_data_strings` | Choice `warden_of_the_forest_gate_t3_b_p2` |
| `taom_wfr_t2_a_key` | `std_taom_career_data_strings` | Choice `woodward_of_the_forest_road_t2_a_key` |
| `taom_wfr_t2_b_key` | `std_taom_career_data_strings` | Choice `woodward_of_the_forest_road_t2_b_key` |
| `taom_wfr_t3_b_key` | `std_taom_career_data_strings` | Choice `woodward_of_the_forest_road_t3_b_key` |
| `taom_wof_root_desc` | `std_taom_career_data_strings` | Choice `warden_of_fornost_root` |
| `taom_wof_t1a_key` | `std_taom_career_data_strings` | Choice `warden_of_fornost_t1_a_key` |
| `taom_wof_t1b_key` | `std_taom_career_data_strings` | Choice `warden_of_fornost_t1_b_key` |
| `taom_wof_t2a_key` | `std_taom_career_data_strings` | Choice `warden_of_fornost_t2_a_key` |
| `taom_wof_t2b_key` | `std_taom_career_data_strings` | Choice `warden_of_fornost_t2_b_key` |
| `taom_wof_t3a_key` | `std_taom_career_data_strings` | Choice `warden_of_fornost_t3_a_key` |
| `taom_wof_t3b_key` | `std_taom_career_data_strings` | Choice `warden_of_fornost_t3_b_key` |
| `taom_wotg_root_desc` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_root` |
| `taom_wotg_t1a_key` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_t1_a_key` |
| `taom_wotg_t1b_key` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_t1_b_key` |
| `taom_wotg_t2a_key` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_t2_a_key` |
| `taom_wotg_t2b_key` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_t2_b_key` |
| `taom_wotg_t3a_key` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_t3_a_key` |
| `taom_wotg_t3b_key` | `std_taom_career_data_strings` | Choice `warden_of_tyrn_gorthad_t3_b_key` |
| `taom_woth_t2_a_key` | `std_taom_career_data_strings` | Choice `warden_of_thorins_halls_t2_a_key` |
| `taom_woth_t2_b_key` | `std_taom_career_data_strings` | Choice `warden_of_thorins_halls_t2_b_key` |
| `taom_woth_t3_b_key` | `std_taom_career_data_strings` | Choice `warden_of_thorins_halls_t3_b_key` |
| `taom_woth_t3_b_p2` | `std_taom_career_data_strings` | Choice `warden_of_thorins_halls_t3_b_p2` |
| `taom_wwk_root_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_root` |
| `taom_wwk_t1_a_key_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t1_a_key` |
| `taom_wwk_t1_b_key_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t1_b_key` |
| `taom_wwk_t1_b_p4_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t1_b_p4` |
| `taom_wwk_t2_a_key_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t2_a_key` |
| `taom_wwk_t2_b_key_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t2_b_key` |
| `taom_wwk_t3_a_key_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t3_a_key` |
| `taom_wwk_t3_b_key_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t3_b_key` |
| `taom_wwk_t3_b_p1_desc` | `std_taom_career_data_strings` | Choice `warden_of_wainwatch_t3_b_p1` |

## Battle HUD effect feed lines (#1746)

- Status: pending project-lead translation pass. The 12 language files hold English seed rows.
- Source: [#1746](https://github.com/haterade22/TAOM/issues/1746), [battle-hud.md](../features/battle-hud.md).
- Module: TAOM.
- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- No placeholders. Each line shows alone in the personal combat feed at the bottom centre of the battle screen, beside the
  player's own damage lines, when the player's hit starts a lasting effect on an enemy. Keep each one short.
- `taom_effect_feed_unsteady` has the same English as `taom_effect_bar_name_unsteady`; translate both the same way.

| Key | English source | Context |
| --- | --- | --- |
| `taom_effect_feed_bleed` | Bleed Delivered | The player's blade made the enemy bleed; it takes his health for a few seconds |
| `taom_effect_feed_puncture` | Puncture Delivered | The player's spear, pike, bolt or arrow opened a wound that takes the enemy's health for a few seconds |
| `taom_effect_feed_poison` | Poison Delivered | The player's hit poisoned the enemy |
| `taom_effect_feed_sunder` | Armour Dented | The player's hit dented the enemy's armour: it stops less for a few seconds |
| `taom_effect_feed_slow` | Mount Slowed | The player's hit slowed the enemy's horse or other mount |
| `taom_effect_feed_suppress` | Suppressed | The player's missile drains the enemy's morale for a few seconds |
| `taom_effect_feed_demoralize` | Demoralised | The player's melee blow drains the enemy's morale for a few seconds |
| `taom_effect_feed_unsteady` | Unsteadied | The player's charge or blow from the saddle shook a man on foot: for a few seconds he fears more and hits weaker |

## Hearten (#1760)

- English source: `Main/_Module/ModuleData/taom_module_strings.xml`.
- Target languages: BR, CNs, CNt, DE, FR, IT, JP, KO, PL, RU, SP, TR.
- `{SECONDS}` and `{CHANCE}` are whole numbers. Keep the name Hearten and the line Heartened as one word each.

| Key | English source | Context |
| --- | --- | --- |
| `taom_effect_feed_heartened` | Heartened | A line in the personal combat feed at the bottom centre of the battle screen: a leader on the player's side cleared bad effects from his men |
| `taom_troop_trait_hearten_side` | Hearten: every {SECONDS} s, a {CHANCE}% chance to clear bad effects from his side | A trait line under "Role" for a general: his whole side |
| `taom_troop_trait_hearten_formation` | Hearten: every {SECONDS} s, a {CHANCE}% chance to clear bad effects from his formation | A trait line under "Role" for a captain: the formation he is in |
