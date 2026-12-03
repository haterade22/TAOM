using System.Collections.Generic;
using DryIoc;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Features.FactionUI.Hooks;
using TAOM.Features.FactionUI.Resources;

namespace TAOM.Features.FactionUI;

/// <summary>
/// Sprite sheets on demand (#1712, docs/features/gui-sprite-system.md "Sheets on demand"). Two categories, so that a
/// failure in one leaves the other half working. The loading pictures apply at ProcessLoad, because the engine builds its
/// loading window on the first application tick. The banner icons apply at GameInit, before character creation opens, with
/// Patch6 and Patch7 on the same screens: patching a screen's constructor compiles it, and its statics may need a game.
/// </summary>
internal sealed class SpriteSheetsModule : TaomFeatureModule
{
    internal const string LoadingPictures = "Patch189_LoadingPictures";
    internal const string BannerIcons = "Patch189_BannerIcons";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(LoadingPictures, ApplyPhase.ProcessLoad),
        new(BannerIcons, ApplyPhase.GameInit),
    };

    public override string Id => "SpriteSheets";

    public override void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<ISpriteSheetAdapter, NullSpriteSheetAdapter>(Reuse.Singleton);
        registrator.Register<SpriteSheetHolds>(Reuse.Singleton);
    }

    public override void InitializeStatics(IResolver resolver) =>
        SpriteSheetPatchContext.Initialize(resolver.Resolve<SpriteSheetHolds>());

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
