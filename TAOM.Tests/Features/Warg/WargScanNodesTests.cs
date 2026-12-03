using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using BehaviorTrees;
using BehaviorTreeWrapper.BlackBoardClasses;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.Warg;
using TAOM.Features.Warg.BehaviorTreeElements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Tests.Features.Warg;

/// <summary>
/// What the three warg scans decide (#1717), on bare agents whose position, state and flags are real blocks of unmanaged memory, as the engine's agents have them: the 60 m question of
/// <see cref="NoEnemyCloseDecorator"/> and the 10 m question of the two bite decorators, <see cref="WargBiteScan"/>. The grid is the real one, built from the agents; only the
/// adapters and the warg's forward speed are stand-ins, because the engine call for the speed needs the game.
/// </summary>
[TestCategory("RequiresGame")]
[TestClass]
public class WargScanNodesTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly List<IntPtr> _blocks = new();
    private readonly List<Agent> _agents = new();
    private readonly Dictionary<Agent, IAgentAdapter> _adapters = new();
    private readonly Dictionary<Agent, IntPtr> _positions = new();
    private readonly Dictionary<Agent, IntPtr> _states = new();
    private SpatialGrid? _previousGrid;
    private SpatialGrid _grid = null!;
    private IMissionAdapterFactory _factory = null!;
    private Team _wargTeam = null!;
    private Team _otherTeam = null!;

    [TestInitialize]
    public void Setup()
    {
        MissionThreadGuard.ResetForTests();
        MissionThreadGuard.MarkMainThread();
        _previousGrid = SpatialGrid.Instance;
        _grid = new SpatialGrid { InfoLog = _ => { } };
        SpatialGrid.Instance = _grid;
        _wargTeam = MakeTeam(BattleSideEnum.Attacker);
        _otherTeam = MakeTeam(BattleSideEnum.Defender);
        _factory = Substitute.For<IMissionAdapterFactory>();
        _factory.GetAgentAdapter(Arg.Any<Agent>()).Returns(call => _adapters[call.Arg<Agent>()]);
    }

    [TestCleanup]
    public void Cleanup()
    {
        SpatialGrid.Instance = _previousGrid!;
        MissionThreadGuard.ResetForTests();
        foreach (IntPtr block in _blocks)
            Marshal.FreeHGlobal(block);
    }

    // FieldInfo.SetValue runs the type's static constructor, and Agent's needs the native animation tables and throws outside the game (CreatureBanditWieldGuardTests). A plain stfld,
    // emitted here, writes the instance field without initialising the type.
    private static void SetField(Type owner, object target, string name, object? value)
    {
        FieldInfo field = owner.GetField(name, Fields) ?? throw new AssertFailedException($"{owner.Name}.{name} is gone; the bare-agent fixture no longer matches the engine.");
        var setter = new DynamicMethod("Set" + name, null, new[] { typeof(object), typeof(object) }, typeof(WargScanNodesTests).Module, skipVisibility: true);
        ILGenerator il = setter.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Castclass, owner);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(field.FieldType.IsValueType ? OpCodes.Unbox_Any : OpCodes.Castclass, field.FieldType);
        il.Emit(OpCodes.Stfld, field);
        il.Emit(OpCodes.Ret);
        ((Action<object, object?>)setter.CreateDelegate(typeof(Action<object, object?>)))(target, value);
    }

    private static Team MakeTeam(BattleSideEnum side)
    {
        var team = (Team)FormatterServices.GetUninitializedObject(typeof(Team));
        SetField(typeof(Team), team, "<Side>k__BackingField", side);
        return team;
    }

    private UIntPtr Block(int bytes)
    {
        IntPtr block = Marshal.AllocHGlobal(bytes);
        _blocks.Add(block);
        for (int i = 0; i < bytes; i += 4)
            Marshal.WriteInt32(block, i, 0);
        return new UIntPtr((ulong)block.ToInt64());
    }

    /// <summary>A bare agent at (x, 0, 0) whose team, state, flags and rider read as the arguments say.</summary>
    private Agent Make(float x, Team? team, bool active = true, bool mount = false, Agent? rider = null)
    {
        var agent = (Agent)FormatterServices.GetUninitializedObject(typeof(Agent));
        UIntPtr position = Block(32), state = Block(8), flags = Block(8);
        Marshal.WriteInt32(new IntPtr((long)position.ToUInt64()), 0, BitConverter.ToInt32(BitConverter.GetBytes(x), 0));
        Marshal.WriteInt32(new IntPtr((long)state.ToUInt64()), 0, active ? (int)AgentState.Active : (int)AgentState.Deleted);
        Marshal.WriteInt32(new IntPtr((long)flags.ToUInt64()), 0, mount ? unchecked((int)(uint)AgentFlag.Mountable) : 0);
        SetField(typeof(Agent), agent, "_positionPointer", position);
        SetField(typeof(Agent), agent, "_statePointer", state);
        SetField(typeof(Agent), agent, "_flagsPointer", flags);
        SetField(typeof(Agent), agent, "<Team>k__BackingField", team);
        SetField(typeof(Agent), agent, "_cachedRiderAgent", rider);
        _positions[agent] = new IntPtr((long)position.ToUInt64());
        _states[agent] = new IntPtr((long)state.ToUInt64());
        _agents.Add(agent);
        var adapter = Substitute.For<IAgentAdapter>();
        _adapters[agent] = adapter;
        return agent;
    }

    private void Build() => _grid.UpdateGrid(_agents);

    // ---- NoEnemyCloseDecorator: is nobody of another team within 60 m? ----

    private bool NoEnemyClose(Agent warg) => new NoEnemyCloseDecorator { Agent = new BTBlackboardValue<Agent>(warg) }.Evaluate();

    private Agent RiddenWarg(float x = 0f)
    {
        Agent rider = Make(x, _wargTeam);
        return Make(x, null, rider: rider);
    }

    [TestMethod]
    public void NoEnemyClose_NobodyAround_IsTrue()
    {
        Agent warg = RiddenWarg();
        Build();
        Assert.IsTrue(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_AnEnemyWithin60Metres_IsFalse()
    {
        Agent warg = RiddenWarg();
        Make(59f, _otherTeam);
        Build();
        Assert.IsFalse(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_AnEnemyBeyond60Metres_IsTrue()
    {
        Agent warg = RiddenWarg();
        Make(61f, _otherTeam);
        Build();
        Assert.IsTrue(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_AnEnemyInAnotherCellButInRange_IsFound()
    {
        Agent warg = RiddenWarg(19f);
        Make(41f, _otherTeam);
        Build();
        Assert.IsFalse(NoEnemyClose(warg), "22 m away, two cells over");
    }

    [TestMethod]
    public void NoEnemyClose_ASoldierOfTheRidersOwnTeam_IsTrue()
    {
        Agent warg = RiddenWarg();
        Make(5f, _wargTeam);
        Build();
        Assert.IsTrue(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_AnotherTeamOfTheSameSide_CountsAsAnEnemy()
    {
        // The rule is Team != the warg's team, not the side. An allied team has always counted, and a change is another decision.
        Agent warg = RiddenWarg();
        Make(5f, MakeTeam(BattleSideEnum.Attacker));
        Build();
        Assert.IsFalse(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_TheWargItselfAndItsRider_AreNeverTheEnemy()
    {
        // The mount has a team that is not its rider's, so only the exclusion by reference keeps the warg from being its own enemy.
        Agent rider = Make(0f, _wargTeam);
        Agent warg = Make(0f, _otherTeam, rider: rider);
        Build();
        Assert.IsTrue(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_AnEnemyThatIsNotActive_IsTrue()
    {
        Agent warg = RiddenWarg();
        Make(5f, _otherTeam, active: false);
        Build();
        Assert.IsTrue(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_AnEnemyThatDiedSinceTheBuild_IsTrue()
    {
        Agent warg = RiddenWarg();
        Agent enemy = Make(5f, _otherTeam);
        Build();
        Marshal.WriteInt32(_states[enemy], 0, (int)AgentState.Killed);
        Assert.IsTrue(NoEnemyClose(warg), "the cells are two seconds old and the state is read live");
    }

    [TestMethod]
    public void NoEnemyClose_AnAgentWithNoTeam_IsNoEnemy()
    {
        Agent warg = RiddenWarg();
        Make(5f, null);
        Build();
        Assert.IsTrue(NoEnemyClose(warg));
    }

    [TestMethod]
    public void NoEnemyClose_ARiderlessWargWithNoTeam_TakesEveryTeamForTheEnemy()
    {
        Agent warg = Make(0f, null);
        Make(5f, _wargTeam);
        Build();
        Assert.IsFalse(NoEnemyClose(warg), "a team other than none: the old rule, kept as it was");
    }

    [TestMethod]
    public void NoEnemyClose_AnEnemyThatMovedIntoRangeSinceTheBuild_IsJudgedOnItsLivePosition()
    {
        Agent warg = RiddenWarg();
        Agent enemy = Make(70f, _otherTeam);
        Build();
        Marshal.WriteInt32(_positions[enemy], 0, BitConverter.ToInt32(BitConverter.GetBytes(30f), 0));
        Assert.IsFalse(NoEnemyClose(warg), "the cell of 70 m is still in the 60 m box of the warg's cell, and the position is read live");
    }

    // ---- WargBiteScan: is an enemy on foot where a bite would likely land? ----

    private bool Bite(Agent warg, float speed = 0f, BattleSideEnum side = BattleSideEnum.Attacker) => WargBiteScan.AnyLikelyBiteFrom(warg, side, speed, _factory);

    private Agent Warg() => Make(0f, null, rider: Make(0f, _wargTeam));

    private IAgentAdapter Enemy(float x, bool likely, Team? team = null, bool mount = false, bool active = true)
    {
        Agent enemy = Make(x, team ?? _otherTeam, active, mount);
        _adapters[enemy].IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>()).Returns(likely);
        return _adapters[enemy];
    }

    [TestMethod]
    public void Bite_AnEnemyInReachThatIsLikelyToBeHit_IsTrue_AndIsAskedWithTheConeAndTheBiteRange()
    {
        Agent warg = Warg();
        IAgentAdapter enemy = Enemy(0.5f, likely: true);
        Build();

        Assert.IsTrue(Bite(warg));

        enemy.Received(1).IsAttackLikelyToHit(_adapters[warg], 30f, WargConfig.WargAttackRange);
    }

    [TestMethod]
    public void Bite_AnEnemyInReachThatIsNotLikelyToBeHit_IsFalse_ButWasAsked()
    {
        Agent warg = Warg();
        IAgentAdapter enemy = Enemy(0.5f, likely: false);
        Build();

        Assert.IsFalse(Bite(warg));

        enemy.Received(1).IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>());
    }

    [DataTestMethod]
    [DataRow(0f, 1.0f, true)]
    [DataRow(0f, 1.009f, true)]
    [DataRow(0f, 1.02f, false)]
    [DataRow(0f, 3f, false)]
    [DataRow(3f, 3.9f, true)]
    [DataRow(3f, 4.1f, false)]
    [DataRow(-4f, 1.009f, true)]
    [DataRow(-4f, 1.1f, false)]
    [DataRow(30f, 9.9f, true)]
    [DataRow(30f, 10.1f, false)]
    [DataRow(float.NaN, 8f, true)]
    [DataRow(float.NaN, 10.1f, false)]
    public void Bite_AnEnemyIsAskedOnlyWithinTheReachOfTheBite(float speed, float distance, bool asked)
    {
        // The reach is the attack range plus the forward speed, never below zero, with a margin of 0.01 m. A speed that is no number keeps the old 10 m.
        Agent warg = Warg();
        IAgentAdapter enemy = Enemy(distance, likely: true);
        Build();

        bool answer = Bite(warg, speed);

        Assert.AreEqual(asked, answer);
        enemy.Received(asked ? 1 : 0).IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>());
    }

    [TestMethod]
    public void Bite_SoldiersOfTheWargsOwnSide_AreNeverAsked()
    {
        Agent warg = Warg();
        IAgentAdapter ownTeam = Enemy(0.5f, likely: true, team: _wargTeam);
        IAgentAdapter ownSideOtherTeam = Enemy(0.5f, likely: true, team: MakeTeam(BattleSideEnum.Attacker));
        Build();

        Assert.IsFalse(Bite(warg));

        ownTeam.DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
        ownSideOtherTeam.DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
    }

    [TestMethod]
    public void Bite_AMountAnInactiveAgentTheWargAndItsRider_AreNeverAsked()
    {
        // The warg and its rider have no team here, which counts as another side, so only the exclusion by reference keeps them out.
        Agent rider = Make(0f, null);
        Agent warg = Make(0f, null, rider: rider);
        IAgentAdapter mount = Enemy(0.5f, likely: true, mount: true);
        IAgentAdapter dead = Enemy(0.5f, likely: true, active: false);
        _adapters[warg].IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>()).Returns(true);
        _adapters[rider].IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>()).Returns(true);
        Build();

        Assert.IsFalse(Bite(warg));

        mount.DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
        dead.DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
        _adapters[warg].DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
        _adapters[rider].DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
    }

    [TestMethod]
    public void Bite_AnAgentWithNoTeam_CountsAsAnotherSide_AsItDidBefore()
    {
        Agent warg = Warg();
        IAgentAdapter teamless = Enemy(0.5f, likely: true);
        Agent teamlessAgent = _agents[_agents.Count - 1];
        SetField(typeof(Agent), teamlessAgent, "<Team>k__BackingField", null);
        Build();

        Assert.IsTrue(Bite(warg));

        teamless.Received(1).IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>());
    }

    [TestMethod]
    public void Bite_StopsAtTheFirstLikelyBite()
    {
        Agent warg = Warg();
        IAgentAdapter first = Enemy(0.4f, likely: true);
        IAgentAdapter second = Enemy(0.6f, likely: true);
        Build();

        Assert.IsTrue(Bite(warg));

        first.Received(1).IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>());
        second.DidNotReceiveWithAnyArgs().IsAttackLikelyToHit(default!, default, default);
    }

    [TestMethod]
    public void Bite_AnEnemyThatIsNotLikelyToBeHit_DoesNotStopTheScan()
    {
        Agent warg = Warg();
        Enemy(0.4f, likely: false);
        Enemy(0.6f, likely: true);
        Build();

        Assert.IsTrue(Bite(warg));
    }

    [TestMethod]
    public void Bite_AnEnemyOutOfReachNeverCostsAnAdapterLookup()
    {
        Agent warg = Warg();
        Enemy(5f, likely: true);
        Enemy(7f, likely: true);
        Build();
        _factory.ClearReceivedCalls();

        Assert.IsFalse(Bite(warg));

        _factory.DidNotReceive().GetAgentAdapter(Arg.Is<Agent>(a => a != warg));
    }

    [TestMethod]
    public void Bite_AnEnemyThatMovedIntoReachSinceTheBuildInAnotherCell_IsStillFound()
    {
        // The reason the bite scan keeps the 10 m box of cells: the cells are two seconds old.
        Agent warg = Make(28f, null, rider: Make(28f, _wargTeam));
        Agent enemy = Make(5f, _otherTeam);
        _adapters[enemy].IsAttackLikelyToHit(Arg.Any<IAgentAdapter>(), Arg.Any<float>(), Arg.Any<float>()).Returns(true);
        Build();
        Marshal.WriteInt32(_positions[enemy], 0, BitConverter.ToInt32(BitConverter.GetBytes(28.5f), 0));

        Assert.IsTrue(Bite(warg), "bucketed at 5 m (cell 0), now 0.5 m from the warg at 28 m: the 10 m box covers cell 0, a reach box of 1 m (27 to 29 m) does not");
    }
}
