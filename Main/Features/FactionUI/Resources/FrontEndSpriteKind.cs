namespace TAOM.Features.FactionUI.Resources;

/// <summary>How long a front-end image stays in memory (#704, Mike's load-on-demand decision).</summary>
public enum FrontEndSpriteKind
{
    /// <summary>The frames and small pieces of every themed screen but the main menu and the battle HUD. Each screen family
    /// has its own list (<see cref="FrontEndSpriteCatalog.SpritesForGroup"/>), and an image can be in several (#1093).</summary>
    Chrome,

    /// <summary>The main menu's images (<c>mm_*</c>). The escape menu and Custom Battle draw some of them and list those themselves.</summary>
    MenuChrome,

    /// <summary>Large faction art (portraits, reveals, emblems, territories, backgrounds): loaded one
    /// image at a time as the faction screen shows it.</summary>
    Art,

    /// <summary>The loading-screen frame: the loading window lives for the whole process.</summary>
    Resident,

    /// <summary>Kysaro's replacements for vanilla's skill icons, registered under the vanilla names for
    /// the session.</summary>
    SkillIcon,

    /// <summary>The battle HUD's small icons and rim (<c>bh_*</c>, #1095): loaded with the mission HUD,
    /// released after it closes.</summary>
    BattleHud,
}
