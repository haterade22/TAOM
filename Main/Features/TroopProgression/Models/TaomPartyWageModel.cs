using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TAOM.Features.CareerSystem;
using TAOM.Features.CareerSystem.Domain;
using TAOM.Features.AiPartySize;
using TAOM.Features.CulturalFeats;

namespace TAOM.Features.TroopProgression.Models;

public class TaomPartyWageModel : DefaultPartyWageModel
{
    private static TextObject? _cultureText;
    private static TextObject CultureText => _cultureText ??= GameTexts.FindText("str_culture");

    private readonly ITroopCostService _costService;
    private readonly ICareerPassiveService _careerPassives;
    private readonly IWageModifierService _wageModifiers;
    private readonly IAiPartySizeService _aiPartySize;

    public TaomPartyWageModel(
        ITroopCostService costService,
        ICareerPassiveService careerPassives,
        IWageModifierService wageModifiers,
        IAiPartySizeService aiPartySize)
    {
        _costService = costService;
        _careerPassives = careerPassives;
        _wageModifiers = wageModifiers;
        _aiPartySize = aiPartySize;
    }

    public override int MaxWagePaymentLimit => 20000;

    public override int GetCharacterWage(CharacterObject character)
    {
        int tier = character.Tier;
        bool isMounted = character.IsMounted;
        bool isMercenary = IsMercenaryWageOccupation(character.Occupation);

        return _costService.GetCharacterWage(tier, isMounted, isMercenary);
    }

    public override ExplainedNumber GetTotalWage(MobileParty mobileParty, TroopRoster troopRoster, bool includeDescriptions = false)
    {
        var result = base.GetTotalWage(mobileParty, troopRoster, includeDescriptions);

        var garrisonInputs = ResolveGarrisonInputs(mobileParty);
        // Party wage feats key off the party's OWN culture — resolve via the shared
        // CultureFeatAdapter.ResolvePartyCulture chokepoint (vanilla PartyBaseHelper.HasFeat
        // precedence: LeaderHero-first, MapFaction-aware, null-safe), not the prior Owner-only
        // inline. Behavior shift: a Rohan hero leading a Gundabad-owned party now pays Rohan wage
        // rates, matching how every other party-culture feat resolves. Garrison wage (below) stays
        // separate — it is settlement-owner-scoped, not party-scoped.
        var partyCulture = CultureFeatAdapter.ResolvePartyCulture(mobileParty.Party);
        var partyInputs = ResolvePartyInputs(partyCulture);
        float rohanMountedWageBonus = ResolveRohanMountedWageBonus(partyCulture);
        float mountedWageShare = ComputeMountedWageShare(rohanMountedWageBonus, result.BaseNumber, troopRoster);
        _wageModifiers.ApplyWageModifiers(
            ref result, garrisonInputs, partyInputs, rohanMountedWageBonus, mountedWageShare, CultureText);

        _careerPassives.ApplyFactor(mobileParty.LeaderHero?.StringId, ref result, PassiveEffectType.TroopWages);
        // AI wage relief (#461). MakeClanFinancialEvaluation sets an AI clan's PaymentLimit from its
        // leader's gold (200-600 in the bottom bracket), which a large party blows past immediately;
        // HasUnpaidWages then pins to 1.0, worth a flat -20 morale, and vanilla's morale desertion
        // starts eating the party regardless of its size limit. Deliberately applied here and not in
        // GetCharacterWage, so Campaign.AverageWage — which the garrison-donation math divides by —
        // keeps reading true per-head cost.
        _aiPartySize.ApplyAiWageRelief(mobileParty, ref result);
        TAOM.Features.FactionPower.Hooks.FactionPowerWageLine.Apply(mobileParty, ref result);
        return TAOM.Features.BattleBalance.Hooks.FreeGarrisonUpkeepLine.Wage(mobileParty, TAOM.Features.GarrisonStrength.Hooks.GarrisonLines.Wage(mobileParty, result), CultureText);
    }

    // FULL REPLACEMENT of DefaultPartyWageModel.GetTroopRecruitmentCost (v1.5.5): the cost is rebuilt from an int
    // by WageModifierService.CalculateRecruitmentCost, which ends in LimitMin(1). Career RecruitCost (#769 E11) is
    // therefore one more buyer term handed INTO that call, summed with the perk discounts before the floor; a factor
    // applied here to the rebuilt number would sit outside it. The callers, by the buyer they pass (the player, an AI
    // leader, the fief owner, or null): the RecruitCost row of the consumer table in docs/features/career-system.md.
    public override ExplainedNumber GetTroopRecruitmentCost(
        CharacterObject troop, Hero buyerHero, bool withoutItemCost = false)
    {
        var feats = ResolveMountedCostFeats(buyerHero?.Culture, troop.IsMounted);
        var buyerPerks = ResolveBuyerRecruitmentPerks(buyerHero, troop, _careerPassives.GetPassiveMagnitude(buyerHero?.StringId, PassiveEffectType.RecruitCost));
        int cost = _wageModifiers.CalculateRecruitmentCost(
            troop.Level,
            troop.IsMounted,
            IsMercenaryOccupation(troop.Occupation),
            withoutItemCost,
            feats,
            CultureText,
            buyerPerks);
        return new ExplainedNumber(cost, includeDescriptions: false);
    }

    private static WageFeatInputs ResolveGarrisonInputs(MobileParty mobileParty)
    {
        if (!mobileParty.IsGarrison || mobileParty.CurrentSettlement?.Town == null)
            return WageFeatInputs.None;

        // Settlement-scoped by design: garrison wage feats key off the FIEF OWNER's culture (who
        // pays the garrison), NOT the garrison party's own culture — so this deliberately does NOT
        // route through ResolvePartyCulture. See docs/features/cultural-feats.md.
        var garrisonCulture = mobileParty.CurrentSettlement.Owner?.Culture;
        if (garrisonCulture == null) return WageFeatInputs.None;

        return new WageFeatInputs(
            isApplicable: true,
            ereborGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.EreborGarrisonWageFeat),
            lothlorienGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.LothlorienGarrisonWageFeat),
            isengardGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.IsengardGarrisonWageFeat),
            gondorGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.GondorGarrisonWageFeat),
            costlyGarrisonBonus: BonusIfHas(garrisonCulture, TaomCulturalFeats.GarrisonCostlyFeat));
    }

    private static WageFeatInputs ResolvePartyInputs(CultureObject? partyCulture)
    {
        if (partyCulture == null)
            return WageFeatInputs.None;

        return new WageFeatInputs(
            isApplicable: true,
            gundabadWageBonus: BonusIfHas(partyCulture, TaomCulturalFeats.GundabadWageFeat),
            umbarWageBonus: BonusIfHas(partyCulture, TaomCulturalFeats.UmbarWageFeat),
            mordorWageBonus: BonusIfHas(partyCulture, TaomCulturalFeats.MordorWageFeat));
    }

    private static float ResolveRohanMountedWageBonus(CultureObject? partyCulture)
        => BonusIfHas(partyCulture, TaomCulturalFeats.RohanMountedWageFeat);

    private float ComputeMountedWageShare(float rohanMountedWageBonus, float baseWageTotal, TroopRoster troopRoster)
    {
        if (rohanMountedWageBonus == 0f || troopRoster == null || baseWageTotal <= 0f)
            return 0f;

        float mountedWageTotal = 0f;
        foreach (var element in troopRoster.GetTroopRoster())
        {
            if (element.Character?.IsMounted == true)
                mountedWageTotal += GetCharacterWage(element.Character) * element.Number;
        }
        return mountedWageTotal / baseWageTotal;
    }

    private static MountedCostFeatInputs ResolveMountedCostFeats(CultureObject? buyerCulture, bool isMounted)
    {
        if (!isMounted || buyerCulture == null)
            return MountedCostFeatInputs.None;

        return new MountedCostFeatInputs(
            isengardMountedCostBonus: BonusIfHas(buyerCulture, TaomCulturalFeats.IsengardCheaperRecruitsFeat),
            rohanMountedCostBonus: BonusIfHas(buyerCulture, TaomCulturalFeats.RohanMountedCostFeat));
    }

    // Vanilla DefaultPartyWageModel.GetTroopRecruitmentCost applies skill-perk recruitment discounts
    // (orthogonal to TAOM's extended cost table + cultural feats); the full-replacement override
    // dropped them, this restores them in the v1.5.2 shape. The seven secondary-role discounts go
    // through PerkHelper.AddPerkBonusForParty on the buyer's party, and every one of them has
    // SecondaryRole PartyLeader: they are the PARTY LEADER's perks, none for a buyer without a
    // party, no naval scaling (their secondary environment is All). The two mercenary trade perks
    // stay Personal on the buyer. KhuzaitRecruitUpgradeFeat is intentionally NOT resolved here:
    // TAOM replaces it with the Isengard/Rohan mounted-cost feats.
    private static RecruitmentPerkInputs ResolveBuyerRecruitmentPerks(Hero? buyerHero, CharacterObject troop, float careerRecruitCostFactor)
    {
        if (buyerHero == null)
            return RecruitmentPerkInputs.None;

        var leader = buyerHero.PartyBelongedTo?.LeaderHero;
        return new RecruitmentPerkInputs(
            hasBuyer: true,
            tierAtLeast2: troop.Tier >= 2,
            isInfantry: troop.IsInfantry,
            isRanged: troop.IsRanged,
            isMercenary: IsMercenaryOccupation(troop.Occupation),
            headHunterBonus: SecondaryPerkBonus(leader, DefaultPerks.Throwing.HeadHunter),
            chinkInTheArmorBonus: SecondaryPerkBonus(leader, DefaultPerks.OneHanded.ChinkInTheArmor),
            showOfStrengthBonus: SecondaryPerkBonus(leader, DefaultPerks.TwoHanded.ShowOfStrength),
            hardyFrontlineBonus: SecondaryPerkBonus(leader, DefaultPerks.Polearm.HardyFrontline),
            renownedArcherBonus: SecondaryPerkBonus(leader, DefaultPerks.Bow.RenownedArcher),
            piercerBonus: SecondaryPerkBonus(leader, DefaultPerks.Crossbow.Piercer),
            frugalBonus: SecondaryPerkBonus(leader, DefaultPerks.Steward.Frugal),
            swordForBarterBonus: PrimaryPerkBonus(buyerHero, DefaultPerks.Trade.SwordForBarter),
            slickNegotiatorBonus: PrimaryPerkBonus(buyerHero, DefaultPerks.Charm.SlickNegotiator),
            careerRecruitCostFactor: careerRecruitCostFactor);
    }

    private static float SecondaryPerkBonus(Hero? partyLeader, PerkObject perk)
        => partyLeader?.GetPerkValue(perk) == true ? perk.SecondaryBonus : 0f;

    private static float PrimaryPerkBonus(Hero hero, PerkObject perk)
        => hero.GetPerkValue(perk) ? perk.PrimaryBonus : 0f;

    private static float BonusIfHas(CultureObject? culture, FeatObject feat)
        => culture?.HasFeat(feat) == true ? feat.EffectBonus : 0f;

    private static bool IsMercenaryOccupation(Occupation occupation)
        => IsMercenaryWageOccupation(occupation) || occupation == Occupation.CaravanGuard;

    private static bool IsMercenaryWageOccupation(Occupation occupation)
        => occupation == Occupation.Mercenary || occupation == Occupation.Gangster;
}
