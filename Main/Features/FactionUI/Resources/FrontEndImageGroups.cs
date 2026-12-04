using System;

namespace TAOM.Features.FactionUI.Resources;

/// <summary>
/// The image groups a themed screen holds while it is open (#704, #1093). A group is released
/// <see cref="FrontEndSpriteService.GroupReleaseDelaySeconds"/> seconds after the last screen holding it is gone, the faction
/// art after <see cref="FrontEndSpriteService.ArtReleaseDelaySeconds"/>.
/// </summary>
[Flags]
public enum FrontEndImageGroups
{
    None = 0,

    /// <summary>The main menu's images (<see cref="FrontEndSpriteKind.MenuChrome"/>).</summary>
    MainMenu = 1,

    /// <summary>The character-creation stages' frame (face generator, backstory, review, clan naming, options).</summary>
    CharacterCreation = 2,

    /// <summary>The faction art (<see cref="FrontEndSpriteKind.Art"/>), loaded one image at a time as shown.</summary>
    FactionArt = 4,

    /// <summary>The circular battle HUD's icons (<see cref="FrontEndSpriteKind.BattleHud"/>, #1095), held
    /// by the native MainAgentHUD movie while a mission shows it.</summary>
    BattleHud = 8,

    /// <summary>The campaign map bar and its field-camp icon (TAOMMapBar, TAOMFieldCampOverlay).</summary>
    CampaignBar = 16,

    /// <summary>The campaign army panel (TAOMArmyOverlay).</summary>
    CampaignArmy = 32,

    /// <summary>The campaign options screen (TAOMCampaignOptions).</summary>
    CampaignOptions = 64,

    /// <summary>The escape menu (TAOMEscapeMenu): its plate and the four <c>mm_*</c> images it draws.</summary>
    EscapeMenu = 128,

    /// <summary>The faction picker screen's frame, fog and minimap (TAOMFactionScreen).</summary>
    FactionScreen = 256,

    /// <summary>The layered banner editor (TAOMBannerEditor).</summary>
    BannerEditor = 512,

    /// <summary>The character developer and career screens (TAOMCharacterDeveloper, CareerScreen), with the valley behind them.</summary>
    CharacterScreen = 1024,

    /// <summary>The themed encyclopedia bar, home, list and detail pages.</summary>
    Encyclopedia = 2048,

    /// <summary>The Long Defeat mission HUD and shop/boon/end panel.</summary>
    LongDefeat = 4096,

    /// <summary>TAOM's Custom Battle screen (TaomCustomBattle), with the <c>mm_glow</c> it draws.</summary>
    CustomBattle = 8192,

    /// <summary>Story event windows (TaomEventWindow).</summary>
    EventWindow = 16384,

    /// <summary>Realms title tree and claimants popups.</summary>
    RealmsPopups = 32768,

    /// <summary>The panel of The Board Is Set (BoardHud): the role and effect marks and the stone it draws on.</summary>
    BoardIsSet = 65536,
}
