using System.IO;
using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.TwoDimension;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.FactionMap;
using TAOM.Features.FactionMap.Widgets;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Features.BattleHud.Widgets;

/// <summary>
/// The white picture of one role (#1722), tinted by <c>Color</c> in the markup. It takes a hold on the pictures of all roles when it joins the screen and gives them
/// back when it leaves, so a change of the role changes one reference and reads no disk. <c>FactionImageWidget</c> cannot do that: a new <c>ImageId</c> asks the
/// disk for the file again. The pictures are 64 by 64, about 0.4 MB of video memory for all of them.
/// </summary>
public class TaomTroopRoleWidget : Widget
{
    private readonly Sprite?[] _pictures = new Sprite?[CrosshairRoleLine.Roles];
    private readonly string?[] _files = new string?[CrosshairRoleLine.Roles];
    private int _role;

    public TaomTroopRoleWidget(UIContext context) : base(context)
    {
    }

    /// <summary>A <see cref="TroopRoleFunction"/> as a number.</summary>
    [Editor(false)]
    public int Role
    {
        get => _role;
        set
        {
            if (_role == value)
                return;
            _role = value;
            ShowPicture();
            OnPropertyChanged(value, nameof(Role));
        }
    }

    protected override void OnConnectedToRoot()
    {
        base.OnConnectedToRoot();
        Hold();
        ShowPicture();
    }

    protected override void OnDisconnectedFromRoot()
    {
        Sprite = null;
        for (var i = 0; i < _files.Length; i++)
        {
            var file = _files[i];
            _files[i] = null;
            _pictures[i] = null;
            RuntimeSpriteFactory.Release(file);
        }

        base.OnDisconnectedFromRoot();
    }

    private void Hold()
    {
        if (string.IsNullOrEmpty(FactionMapPaths.ModulePath))
            return;

        var folder = Path.Combine(FactionMapPaths.ModulePath, "GUI", "SpriteData", "FactionMap");
        for (var i = 0; i < _files.Length; i++)
        {
            if (_files[i] != null)
                continue;
            var file = Path.Combine(folder, TroopMarkLook.IconOf((TroopRoleFunction)i) + ".png");
            _pictures[i] = File.Exists(file) ? RuntimeSpriteFactory.Acquire(file) : null;
            if (_pictures[i] != null)
                _files[i] = file;
            else
                FactionMapPaths.LogError($"[TroopRoleIcon] No picture from {file}");
        }
    }

    private void ShowPicture() => Sprite = _role >= 0 && _role < _pictures.Length ? _pictures[_role] : null;
}
