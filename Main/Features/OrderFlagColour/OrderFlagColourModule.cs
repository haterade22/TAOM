using System.Collections.Generic;
using TAOM.Composition;

namespace TAOM.Features.OrderFlagColour;

/// <summary>
/// Order flag colour (docs/features/order-flag-colour.md): Patch181 turns the base game's order flags into neon green arrowheads in every
/// single-player battle, so the markers of a move, a drag or a formation preview show on sand and grass. No services, no settings. The patched method
/// reaches no type initializer that needs a mission, so the category applies at the first game initialization.
/// </summary>
internal sealed class OrderFlagColourModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch181_OrderFlagColour";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    public override string Id => "OrderFlagColour";

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
