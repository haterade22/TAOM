using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TAOM.Features.FactionMap;
using TAOM.Features.FactionMap.Widgets;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud.UI;

/// <summary>
/// Holds the pictures of every role and mark while the mission's HUD lives (#1722): a marker that changes its picture in a fight then finds it loaded and loads no file
/// (docs/features/gui-sprite-system.md, "Who shows a picture gives it back"). One file a frame, from the first company that shows something, so the load is no hitch.
/// </summary>
internal sealed class CompanyMarkPictures
{
    internal static readonly string[] Ids = Enum.GetValues(typeof(EffectMark)).Cast<EffectMark>().Select(TroopMarkLook.IconOf)
        .Concat(Enum.GetValues(typeof(TroopRoleFunction)).Cast<TroopRoleFunction>().Select(TroopMarkLook.IconOf)).ToArray();

    private readonly List<string> _held = new(Ids.Length);
    private int _next;

    internal void HoldNext()
    {
        if (_next >= Ids.Length || string.IsNullOrEmpty(FactionMapPaths.ModulePath))
            return;
        var file = Path.Combine(FactionMapPaths.ModulePath, "GUI", "SpriteData", "FactionMap", Ids[_next++] + ".png");
        if (File.Exists(file) && RuntimeSpriteFactory.Acquire(file) != null)
            _held.Add(file);
    }

    internal void Release()
    {
        _next = Ids.Length;
        foreach (var file in _held)
            RuntimeSpriteFactory.Release(file);
        _held.Clear();
    }
}
