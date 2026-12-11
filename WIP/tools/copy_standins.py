import os, shutil, sys, glob
dl = sys.argv[1]; dest = sys.argv[2]
I = dl + "/x_impact-sounds"; R = dl + "/x_rpg-audio"; U = dl + "/x_interface-sounds"
def f(root, pat):
    out = sorted(glob.glob(root + "/**/" + pat, recursive=True))
    assert out, (root, pat)
    return out
M = {
 "sfx_footstep_grass": f(I, "footstep_grass_*.ogg"),
 "sfx_footstep_stone": f(I, "footstep_concrete_*.ogg"),
 "sfx_footstep_wood": f(I, "footstep_wood_*.ogg"),
 "sfx_footstep_dirt": f(R, "footstep0*.ogg"),
 "sfx_footstep_sand": f(I, "footstep_snow_*.ogg"),
 "sfx_land": f(I, "impactSoft_medium_*.ogg"),
 "sfx_hit_flesh": f(I, "impactPunch_medium_*.ogg"),
 "sfx_hit_heavy": f(I, "impactPunch_heavy_*.ogg"),
 "sfx_block": f(I, "impactMetal_medium_*.ogg"),
 "sfx_parry": f(I, "impactPlate_heavy_*.ogg"),
 "sfx_kick": f(I, "impactSoft_heavy_*.ogg"),
 "sfx_weapon_draw": f(R, "drawKnife*.ogg"),
 "sfx_weapon_stow": f(R, "beltHandle*.ogg"),
 "sfx_bow_draw": f(R, "creak*.ogg"),
 "sfx_arrow_hit_flesh": f(I, "impactSoft_medium_*.ogg"),
 "sfx_arrow_hit_wood": f(I, "impactWood_light_*.ogg"),
 "sfx_arrow_hit_stone": f(I, "impactGeneric_light_*.ogg"),
 "sfx_axe_chop": f(R, "chop*.ogg") + f(I, "impactWood_heavy_*.ogg")[:2],
 "sfx_tree_fall": f(I, "impactWood_heavy_*.ogg"),
 "sfx_pickup": f(R, "handleSmallLeather*.ogg") + f(R, "dropLeather*.ogg"),
 "sfx_credits": f(R, "handleCoins*.ogg"),
 "sfx_equip_armor": f(R, "cloth*.ogg"),
 "sfx_chest_open": f(R, "doorOpen*.ogg"),
 "sfx_craft_start": f(R, "metalPot*.ogg"),
 "sfx_craft_done": f(R, "metalClick*.ogg") + f(R, "metalLatch*.ogg"),
 "sfx_merchant_trade": f(R, "handleCoins*.ogg"),
 "sfx_book_open": f(R, "bookOpen*.ogg") + f(R, "bookFlip*.ogg"),
 "sfx_book_close": f(R, "bookClose*.ogg"),
 "sfx_door": f(R, "doorClose*.ogg"),
 "sfx_ui_click": f(U, "click_*.ogg"),
 "sfx_ui_hover": f(U, "tick_*.ogg"),
 "sfx_ui_open": f(U, "open_*.ogg"),
 "sfx_ui_close": f(U, "close_*.ogg"),
 "sfx_ui_back": f(U, "back_*.ogg"),
 "sfx_ui_confirm": f(U, "confirmation_*.ogg"),
 "sfx_ui_error": f(U, "error_*.ogg"),
 "sfx_ui_toggle": f(U, "toggle_*.ogg"),
 "sfx_countdown_tick": f(U, "tick_*.ogg"),
 "sfx_spartoi_rattle": f(I, "impactPlank_medium_*.ogg"),
 "sfx_spartoi_hurt": f(I, "impactWood_medium_*.ogg"),
 "sfx_spartoi_death": f(I, "impactWood_heavy_*.ogg"),
 "sfx_hoplite_shield": f(I, "impactMetal_heavy_*.ogg"),
 "sfx_minotaur_slam": f(I, "impactPlate_heavy_*.ogg"),
}
if os.path.isdir(dest): shutil.rmtree(dest)
os.makedirs(dest + "/LICENSES")
n = 0
for sid, files in M.items():
    os.makedirs(dest + "/" + sid)
    for p in files:
        shutil.copy(p, dest + "/" + sid + "/" + os.path.basename(p)); n += 1
for name, root in (("Kenney_Impact_Sounds", I), ("Kenney_RPG_Audio", R), ("Kenney_Interface_Sounds", U)):
    shutil.copy(root + "/License.txt", dest + "/LICENSES/" + name + "_License.txt")
print(len(M), "ids", n, "files")
