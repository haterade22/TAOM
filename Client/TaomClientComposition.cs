using DryIoc;
using TAOM.Adapters;
using TAOM.Client.Features.Autorun;
using TAOM.Client.Adapters;
using TAOM.Client.Features.BattleHud;
using TAOM.Client.Features.CustomBattles;
using TAOM.Client.Features.EventWindow;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Client.Features.FiefManagement;
using TAOM.Client.Features.HallOfFire;
using TAOM.Client.Features.HostReview;
using TAOM.Client.Features.LongDefeat;
using TAOM.Client.Features.MapTour;
using TAOM.Client.Features.MapWarmup;
using TAOM.Client.Features.MarshalsWord;
using TAOM.Client.Features.Realms;
using TAOM.Client.Features.ShaderCompileNotice;
using TAOM.Client.Features.ShaderPrecompilation;
using TAOM.Composition;
using TAOM.Features.Autorun.Scenario;
using TAOM.Features.BattleHud;
using TAOM.Features.CustomBattles;
using TAOM.Features.LinesOfDescent.UI;
using TAOM.Features.FieldCamp;
using TAOM.Features.FordsOfWar;
using TAOM.Features.FordsOfWar.Autorun;
using TAOM.Features.FiefManagement;
using TAOM.Features.HallOfFire;
using TAOM.Features.HostReview;
using TAOM.Features.LongDefeat;
using TAOM.Features.LongDefeat.Autorun;
using TAOM.Features.MarshalsWord;
using TAOM.Features.Realms;
using TAOM.Features.Refuge;
using TAOM.Features.Refuge.Visuals;
using TAOM.Features.ShaderCompileNotice;
using TAOM.Features.ShaderPrecompilation;
using TAOM.Features.SupplyLines;
using TAOM.Features.WarOfTheRingMomentum.UI;

namespace TAOM.Client;

/// <summary>
/// The client's registrations in core's container (ADR-013), applied by IoC.Configure after every core
/// registration with replace as the default. Each row replaces a core null adapter with the client
/// implementation; the type moves of the later batches (B4b to B5) add theirs here.
/// </summary>
internal sealed class TaomClientComposition : IClientComposition
{
    public void RegisterServices(IRegistrator registrator)
    {
        registrator.Register<IFactionMapWidgetAdapter, FactionMapWidgetAdapter>(Reuse.Singleton);
        registrator.Register<IFrontEndSpriteTableAdapter, FrontEndSpriteTableAdapter>(Reuse.Singleton);
        registrator.Register<ISpriteSheetAdapter, SpriteSheetAdapter>(Reuse.Singleton);
        registrator.Register<IThumbnailCacheAdapter, ThumbnailCacheAdapter>(Reuse.Singleton);
        registrator.Register<ICustomBattleFactionSelectionFactory, TaomFactionSelectionFactory>(Reuse.Singleton);
        registrator.Register<IMomentumUIService, MomentumUIService>(Reuse.Singleton);
        registrator.Register<IRealmBordersMapViewAdapter, RealmBordersMapViewAdapter>(Reuse.Singleton);
        registrator.Register<IFieldCampOverlayAdapter, FieldCampOverlayAdapter>(Reuse.Singleton);
        registrator.Register<IFiefsNavigationElementFactory, TaomFiefsNavigationElementFactory>(Reuse.Singleton);
        registrator.Register<TAOM.Features.CheatMenu.ICheatMenuNavigationElementFactory, TAOM.Client.Features.CheatMenu.TaomCheatsNavigationElementFactory>(Reuse.Singleton);
        registrator.Register<ICheatMenuMapViewAdapter, CheatMenuMapViewAdapter>(Reuse.Singleton);
        registrator.Register<IMapConversationProviderWrapper, HallOfFireConversationWrapper>(Reuse.Singleton);
        registrator.Register<IHostReviewOrderProviderRegistrar, HostReviewOrderProviderRegistrar>(Reuse.Singleton);
        registrator.Register<IMarshalOrderProviderRegistrar, MarshalOrderProviderRegistrar>(Reuse.Singleton);
        registrator.Register<IShaderPrecompileGameManagerFactory, ShaderPrecompileGameManagerFactory>(Reuse.Singleton);
        registrator.Register<IShaderCompileNoticeWindowHost, ShaderCompileNoticeWindowHost>(Reuse.Singleton);
        registrator.Register<IFordsOfWarGameManagerFactory, FordsOfWarGameManagerFactory>(Reuse.Singleton);
        registrator.Register<IFordsAutorunHost, FordsAutorunHost>(Reuse.Singleton);
        registrator.Register<ILongDefeatGameManagerFactory, LongDefeatGameManagerFactory>(Reuse.Singleton);
        registrator.Register<ILongDefeatAutorunHost, LongDefeatAutorunHost>(Reuse.Singleton);
        registrator.Register<MapTourControl>(Reuse.Singleton);
        registrator.Register<TAOM.Features.BoardIsSet.IBoardGameManagerFactory, TAOM.Client.Features.BoardIsSet.BoardGameManagerFactory>(Reuse.Singleton);
        registrator.Register<TAOM.Features.BoardIsSet.Autorun.IBoardAutorunHost, TAOM.Client.Features.BoardIsSet.BoardAutorunHost>(Reuse.Singleton);
        registrator.Register<ICampaignAutorunHost, CampaignAutorunHost>(Reuse.Singleton);
        registrator.Register<ICampVisualService, CampVisualService>(Reuse.Singleton);
        registrator.Register<IRefugeVisualService, RefugeVisualService>(Reuse.Singleton);
        registrator.Register<ISupplyRouteVisualService, SupplyRouteVisualService>(Reuse.Singleton);
        registrator.Register<FamilyTreePopup>(Reuse.Singleton);
        registrator.Register<IQuestJournalAdapter, QuestJournalAdapter>(Reuse.Singleton);
        registrator.Register<ICampaignPresentationAdapter, CampaignPresentationAdapter>(Reuse.Singleton);
        registrator.Register<IRealmsPopupAdapter, RealmsPopupAdapter>(Reuse.Singleton);
        registrator.Register<IEventWindowAdapter, EventWindowAdapter>(Reuse.Singleton);
        registrator.Register<TAOM.Features.ImeGuard.IImeWindowAdapter, TAOM.Client.Features.ImeGuard.ImeWindowAdapter>(Reuse.Singleton);
        registrator.Register<ITutorialSystemAdapter, TAOM.Client.Features.FirstUseHints.TutorialSystemAdapter>(Reuse.Singleton);
        registrator.Register<IMapWarmupHost, MapWarmupHost>(Reuse.Singleton);
        registrator.Register<MapWarmupService>(Reuse.Singleton);
        registrator.Register<IEffectFeedAdapter, EffectFeedAdapter>(Reuse.Singleton);
    }
}
