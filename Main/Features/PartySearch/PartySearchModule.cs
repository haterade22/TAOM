using System.Collections.Generic;
using TAOM.Composition;

namespace TAOM.Features.PartySearch;

/// <summary>
/// Party screen troop search (#1731, docs/features/party-search.md). The search boxes and the row filter are
/// UIExtenderEx mixins in TAOM.Client; this module declares the one patch category, Patch192, whose prefix in
/// TAOM.Client holds the party screen's hotkeys while the player types in a search box. No service, model, behaviour,
/// setting or save data.
/// </summary>
internal sealed class PartySearchModule : TaomFeatureModule
{
    internal const string PatchCategory = "Patch192_PartySearchKeys";

    private static readonly PatchCategoryDecl[] Categories =
    {
        new(PatchCategory, ApplyPhase.GameInit),
    };

    public override string Id => "PartySearch";

    public override IReadOnlyList<PatchCategoryDecl> PatchCategories => Categories;
}
