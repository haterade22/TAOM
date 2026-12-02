using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Adapters;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.SiegeGateLink;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace TAOM.Tests.Features.SiegeGateLink;

[TestClass]
[TestCategory("RequiresGame")]
public class SiegeGateLinkAdapterTests
{
    private const BindingFlags DeclaredMethods = BindingFlags.Public | BindingFlags.NonPublic |
                                                BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private const string AgentSource = "Main/Adapters/SiegeGateLinkAgentAdapter.cs";

    [ClassInitialize]
    public static void Initialize(TestContext _) => GameAssemblies.EnsureLoaded();

    [TestMethod]
    public void TryAssignSlot_BindsScriptedPositionAndGateTarget()
    {
        var calls = Calls(typeof(SiegeGateLinkAgentAdapter), nameof(SiegeGateLinkAgentAdapter.TryAssignSlot));
        var position = calls.Single(c => IsCall(c, typeof(Agent), nameof(Agent.SetScriptedPositionAndDirection)));
        CollectionAssert.AreEqual(new[]
        {
            typeof(WorldPosition).MakeByRefType(), typeof(float), typeof(bool), typeof(Agent.AIScriptedFrameFlags)
        }, position.GetParameters().Select(p => p.ParameterType).ToArray());

        var target = Calls(typeof(SiegeGateLinkAgentAdapter), "AimAt").Single(c => IsCall(c, typeof(Agent), nameof(Agent.SetScriptedTargetEntity)));
        CollectionAssert.AreEqual(new[]
        {
            typeof(WeakGameEntity), typeof(Agent.AISpecialCombatModeFlags), typeof(bool)
        }, target.GetParameters().Select(p => p.ParameterType).ToArray());

        var source = RepoPaths.ReadSource(AgentSource, stripComments: true);
        Assert.IsTrue(Regex.IsMatch(source,
            @"if\s*\(slot\.IsFront\)\s*_agent\.SetScriptedTargetEntity\(\s*_inner\.GameEntity\s*,\s*Agent\.AISpecialCombatModeFlags\.None\s*,\s*ignoreIfAlreadyAttacking:\s*true\s*\)"));
        StringAssert.Contains(source, "Agent.AIScriptedFrameFlags.ConsiderRotation");
    }

    [TestMethod]
    public void TryAssignSlot_ValidatesNavmeshAndPathBeforeEitherOrder()
    {
        var calls = Calls(typeof(SiegeGateLinkAgentAdapter), nameof(SiegeGateLinkAgentAdapter.TryAssignSlot));
        var navmesh = IndexOf(calls, typeof(WorldPosition), nameof(WorldPosition.GetNavMesh));
        var path = IndexOf(calls, typeof(Scene), nameof(Scene.DoesPathExistBetweenPositions));
        var position = IndexOf(calls, typeof(Agent), nameof(Agent.SetScriptedPositionAndDirection));
        Assert.IsTrue(navmesh < path && path < position);
        Assert.AreEqual(0, calls.Count(c => IsCall(c, typeof(Agent), nameof(Agent.SetScriptedTargetEntity))));

        var body = SourceBody(nameof(SiegeGateLinkAgentAdapter.TryAssignSlot));
        Assert.IsTrue(Regex.IsMatch(body,
            @"if\s*\(worldPosition\.GetNavMesh\(\)\s*==\s*UIntPtr\.Zero\s*\|\|\s*!_mission\.Scene\.DoesPathExistBetweenPositions\(_agent\.GetWorldPosition\(\),\s*worldPosition\)\)\s*return false;"));
        Assert.IsTrue(body.IndexOf("SetScriptedPositionAndDirection", StringComparison.Ordinal) <
                      body.LastIndexOf("AimAt(slot)", StringComparison.Ordinal));
        Assert.AreEqual(2, Regex.Matches(body, @"AimAt\(slot\)").Count);
    }

    [TestMethod]
    public void ReadState_RecruitsOnlyAFreeManOnTheApproach()
    {
        StringAssert.Matches(SourceBody(nameof(SiegeGateLinkAgentAdapter.ReadState)), new Regex(
            @"CanTakeOrders:\s*_agent\.CanBeAssignedForScriptedMovement\(\)\s*&&\s*" +
            @"SiegeGateLinkRules\.IsOnApproach\(_agent\.GetCurrentNavigationFaceId\(\),\s*_outer\.NavigationMeshId\)"));
    }

    [TestMethod]
    public void AimAt_StagingMemberWithAGateTarget_LosesIt()
    {
        StringAssert.Matches(RepoPaths.ReadSource(AgentSource, stripComments: true), new Regex(
            @"else if \(\(_agent\.GetScriptedCombatFlags\(\) & Agent\.AISpecialCombatModeFlags\.AttackEntity\) != 0\)\s*_agent\.DisableScriptedCombatMovement\(\);"));
    }

    [TestMethod]
    public void IsAtSlot_ChecksTheHeldAgentFirst()
    {
        StringAssert.Contains(RepoPaths.ReadSource(AgentSource, stripComments: true),
            "IsAtSlot => _ordered.HasValue && AgentSlotIdentity.IsCurrentOccupant(_agent) && _agent.IsActive() &&");
    }

    [TestMethod]
    public void Release_ManTakenByAMachineOrALadder_KeepsHisNewMovementOrder()
    {
        var body = SourceBody(nameof(SiegeGateLinkAgentAdapter.Release));
        var taken = body.IndexOf(
            "if (_agent.IsDetachedFromFormation || _agent.IsInLadderQueue || _agent.InteractingWithAnyGameObject()) return;",
            StringComparison.Ordinal);
        Assert.IsTrue(taken >= 0, "Release must leave the order of a man another system directs");
        Assert.IsTrue(body.IndexOf("DisableScriptedCombatMovement()", StringComparison.Ordinal) < taken);
        Assert.IsTrue(taken < body.IndexOf("DisableScriptedMovement()", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Release_ClearsBothScriptedFlags()
    {
        var calls = Calls(typeof(SiegeGateLinkAgentAdapter), nameof(SiegeGateLinkAgentAdapter.Release));
        Assert.AreEqual(1, calls.Count(c => IsCall(c, typeof(Agent), nameof(Agent.DisableScriptedMovement))));
        Assert.AreEqual(1, calls.Count(c => IsCall(c, typeof(Agent), nameof(Agent.DisableScriptedCombatMovement))));
    }

    [DataTestMethod]
    [DataRow(nameof(SiegeGateLinkAgentAdapter.ReadState), "default")]
    [DataRow(nameof(SiegeGateLinkAgentAdapter.TryAssignSlot), "false")]
    [DataRow(nameof(SiegeGateLinkAgentAdapter.Release), "")]
    public void HeldAgentOperations_RejectStaleSlotBeforeEngineAccess(string method, string returnValue)
    {
        var calls = Calls(typeof(SiegeGateLinkAgentAdapter), method);
        var guard = IndexOf(calls, typeof(AgentSlotIdentity), nameof(AgentSlotIdentity.IsCurrentOccupant));
        var firstEngineCall = Array.FindIndex(calls, c =>
            c.DeclaringType?.Namespace?.StartsWith("TaleWorlds.", StringComparison.Ordinal) == true);
        Assert.IsTrue(firstEngineCall > guard, method + " must check identity before any engine access");

        Assert.IsTrue(Regex.IsMatch(SourceBody(method),
            @"^\s*if\s*\(\s*!AgentSlotIdentity\.IsCurrentOccupant\(_agent\)[^&;]*\)\s*return\s*" + returnValue + @"\s*;",
            RegexOptions.Singleline), method + " must return when the held agent is no longer the current occupant");
    }

    [TestMethod]
    public void ReadAttackers_ChecksSlotIdentityBeforeActiveAndHumanReads()
    {
        var calls = Calls(typeof(SiegeGateLinkMissionAdapter), nameof(SiegeGateLinkMissionAdapter.ReadAttackers));
        var guard = IndexOf(calls, typeof(AgentSlotIdentity), nameof(AgentSlotIdentity.IsCurrentOccupant));
        Assert.IsTrue(guard < IndexOf(calls, typeof(Agent), nameof(Agent.IsActive)));
        Assert.IsTrue(guard < IndexOf(calls, typeof(Agent), "get_IsHuman"));
    }

    [TestMethod]
    public void Feature_ContainsNoAutomaticGateDamagePath()
    {
        var types = typeof(SiegeGateLinkService).Assembly.GetTypes().Where(t =>
            t.Namespace?.StartsWith("TAOM.Features.SiegeGateLink", StringComparison.Ordinal) == true ||
            t == typeof(SiegeGateLinkAgentAdapter) || t == typeof(SiegeGateLinkMissionAdapter) ||
            t == typeof(ISiegeGateLinkAgentAdapter) || t == typeof(ISiegeGateLinkMissionAdapter)).ToArray();
        Assert.IsTrue(types.Length >= 6, "The service, domain and adapter boundaries must be inspected");
        var methods = types.SelectMany(t => t.GetMethods(DeclaredMethods).Cast<MethodBase>()
            .Concat(t.GetConstructors(DeclaredMethods))).ToArray();
        Assert.IsFalse(methods.Any(m => m.Name == "BreakInnerGate"));

        var bannedNames = new[]
        {
            "BreakInnerGate", "TriggerOnHit", "OnHit", "OnDestroyed", "set_HitPoint", "SetHitPoint",
            "SetDestructionState", "SetDestructionLevel", "TriggerOnDestroy", "Destroy", "OpenDoor"
        };
        var inspected = 0;
        foreach (var method in methods)
        {
            var il = method.GetMethodBody()?.GetILAsByteArray();
            if (il == null) continue;
            inspected++;
            foreach (var member in IlCallScanner.ExtractReferencedMembers(method, il))
            {
                Assert.IsFalse(bannedNames.Contains(member.Name),
                    method.DeclaringType?.Name + "." + method.Name + " must not use " + member.Name);
                Assert.IsFalse(member is FieldInfo && member.DeclaringType == typeof(DestructableComponent),
                    "The squad may read HitPoint, but must not manipulate destructible fields");
            }
        }

        Assert.IsTrue(inspected >= 10, "A missing method corpus must not look like a clean damage scan");
    }

    private static MethodBase[] Calls(Type type, string name)
    {
        var method = type.GetMethod(name, DeclaredMethods);
        Assert.IsNotNull(method, type.Name + "." + name);
        var il = method!.GetMethodBody()?.GetILAsByteArray();
        Assert.IsNotNull(il, type.Name + "." + name + " has no inspectable body");
        return IlCallScanner.ExtractReferencedMembers(method, il!).OfType<MethodBase>().ToArray();
    }

    private static bool IsCall(MethodBase call, Type declaringType, string name) =>
        call.DeclaringType == declaringType && call.Name == name;

    private static int IndexOf(MethodBase[] calls, Type declaringType, string name)
    {
        var index = Array.FindIndex(calls, call => IsCall(call, declaringType, name));
        Assert.IsTrue(index >= 0, declaringType.Name + "." + name + " is not called");
        return index;
    }

    private static string SourceBody(string method)
    {
        var source = RepoPaths.ReadSource(AgentSource, stripComments: true);
        var signature = Regex.Match(source, @"public\s+\w+\s+" + method + @"\([^)]*\)\s*\{");
        Assert.IsTrue(signature.Success, "Missing body for " + method);
        var start = signature.Index + signature.Length;
        var depth = 1;
        for (var i = start; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            if (source[i] == '}' && --depth == 0) return source.Substring(start, i - start);
        }

        Assert.Fail("Unclosed body for " + method);
        return string.Empty;
    }
}
