using System;
using System.Collections.Generic;
using System.Linq;
using TAOM.Adapters;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles;

/// <summary>What one troop shows in battle (#1722): his role, with its picture and its words, and the marks of what his hits leave.</summary>
public sealed class TroopMarkCard
{
    internal TroopMarkCard(TroopRoleFunction function, string roleName, IReadOnlyList<EffectMark> marks)
    {
        Function = function;
        RoleIcon = TroopMarkLook.IconOf(function);
        RoleName = roleName;
        Marks = marks;
    }

    public TroopRoleFunction Function { get; }

    /// <summary>The white picture of the role: "role_pike".</summary>
    public string RoleIcon { get; }

    /// <summary>"Heavy Shock Infantry", in the player's language.</summary>
    public string RoleName { get; }

    /// <summary>In the order of <see cref="EffectMark"/>; empty for a troop whose hits leave nothing.</summary>
    public IReadOnlyList<EffectMark> Marks { get; }
}

/// <summary>
/// The card of each troop that a battle has shown (#1722), built at the first question and kept for that battle, so a surface that asks each frame pays one dictionary read. Main thread only. The start and the end
/// of a battle empty it, because a hero changes his weapons between two battles and the engine gives his id to another hero in the next campaign; a change of the language or of one of the two options does too.
/// The words and the marks are the describer's, so a battle never says another thing than the troop page. Where the roles do not act (a town, the arena, a tournament) a card names the role and shows no mark: a mark
/// means that this man's hits leave it.
/// </summary>
public sealed class TroopMarkBook
{
    private readonly Dictionary<(string Id, bool IsCommander), TroopMarkCard?> _cards = new Dictionary<(string Id, bool IsCommander), TroopMarkCard?>();
    private readonly TroopRoleDescriber _describer;
    private readonly TroopRoleSettingsProvider _settings;
    private readonly TroopRoleRuntime _runtime;
    private string? _language;
    private int _epoch;
    private bool _roles;
    private bool _effects;

    public TroopMarkBook(TroopRoleDescriber describer, TroopRoleSettingsProvider settings, TroopRoleRuntime runtime)
    {
        _describer = describer;
        _settings = settings;
        _runtime = runtime;
    }

    /// <summary>The troop's card; null for no character, a troop with no role and with the troop roles off.</summary>
    public TroopMarkCard? Of(BasicCharacterObject? character) =>
        character == null ? null : Of(character.StringId, character);

    private TroopMarkCard? Of(string id, BasicCharacterObject character)
    {
        Refresh();
        var commander = character.IsHero && _runtime.IsGeneral(character);
        if (_cards.TryGetValue((id, commander), out var card))
            return card;
        card = Build(new TroopRoleSubject(id, CharacterCulture.IdOf(character), character.Race, character.IsHero, CharacterWeaponClasses.MaskOf(character), commander));
        _cards.Add((id, commander), card);
        return card;
    }

    internal TroopMarkCard? Build(TroopRoleSubject troop)
    {
        var function = _describer.FunctionOf(troop);
        var name = _describer.RoleName(troop);
        if (function == null || name == null)
            return null;
        var marks = _runtime.Live ? _describer.Marks(troop).Select(m => m.Key).Where(m => m == EffectMark.Poison || _runtime.EffectsLive).ToArray() : Array.Empty<EffectMark>();
        return new TroopMarkCard(function.Value, name.ToString(), marks);
    }

    /// <summary>The effects of this battle: its start reads the option, so an option switched on later shows no mark that acts on nobody. The poison is not one of them.</summary>
    private bool EffectsAct => _settings.RoleEffectsEnabled && _runtime.EffectsLive;

    private void Refresh()
    {
        var language = MBTextManager.ActiveTextLanguage;
        if (_epoch == _runtime.Epoch && _language == language && _roles == _settings.Enabled && _effects == EffectsAct)
            return;
        _cards.Clear();
        _epoch = _runtime.Epoch;
        _language = language;
        _roles = _settings.Enabled;
        _effects = EffectsAct;
    }
}
