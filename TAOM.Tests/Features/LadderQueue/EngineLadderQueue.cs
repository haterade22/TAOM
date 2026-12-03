using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using HarmonyLib;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Tests.Features.LadderQueue;

/// <summary>
/// The engine's own <c>LadderQueueManager</c>, built without a scene, with the slots a test asks for. Only the slot search
/// runs on it: that part of the class is managed arithmetic on private fields.
/// </summary>
internal sealed class EngineLadderQueue
{
    internal readonly struct Shape
    {
        public Shape(string name, float arc, float begin, float row, float spacing)
        {
            Name = name;
            Arc = arc;
            Begin = begin;
            Row = row;
            Spacing = spacing;
        }

        public string Name { get; }
        public float Arc { get; }
        public float Begin { get; }
        public float Row { get; }
        public float Spacing { get; }
    }

    // The numbers SiegeTower.cs:701, SiegeLadder.cs:372 and CastleGate.cs:233 pass to Initialize (v1.5.7).
    internal static readonly Shape Tower = new("tower", (float)Math.PI / 4f, 2f, 1f, 0.8f);
    internal static readonly Shape Ladder = new("ladder", (float)Math.PI * 3f / 4f, 2f, 0.8f, 0.8f);
    internal static readonly Shape Gate = new("gate", (float)Math.PI / 5f, 3f, 2.2f, 1f);

    internal static readonly MethodInfo Score = AccessTools.Method(typeof(LadderQueueManager), "GetScoreForAddingAgentToQueueIndex");
    internal static readonly MethodInfo Add = AccessTools.Method(typeof(LadderQueueManager), "AddAgentToQueue");
    private static readonly MethodInfo Coordinates = AccessTools.Method(typeof(LadderQueueManager), "GetCoordinatesForQueueIndex");
    private static readonly MethodInfo IndexFor = AccessTools.Method(typeof(LadderQueueManager), "GetQueueIndexForCoordinates");
    private static readonly MethodInfo Parents = AccessTools.Method(typeof(LadderQueueManager), "GetParentIndicesForQueueIndex");
    private static readonly MethodInfo RowSize = AccessTools.Method(typeof(LadderQueueManager), "GetRowSize");

    internal EngineLadderQueue(Shape shape, int slots, Func<int, bool> filled)
    {
        Manager = Uninitialized(typeof(LadderQueueManager));
        Set("_arcAngle", shape.Arc);
        Set("_queueBeginDistance", shape.Begin);
        Set("_queueRowSize", shape.Row);
        Set("_agentSpacing", shape.Spacing);
        Set("_managedGlobalFrame", MatrixFrame.Identity);

        var field = AccessTools.Field(typeof(LadderQueueManager), "_queuedAgents");
        var list = (IList)Activator.CreateInstance(field.FieldType);
        object agent = Uninitialized(typeof(Agent));
        for (int i = 0; i < slots; i++)
            list.Add(i == slots - 1 || filled(i) ? agent : null);
        field.SetValue(Manager, list);
        Slots = slots;
    }

    internal object Manager { get; }

    private int Slots { get; }

    /// <summary>The loop of <c>AddAgentToQueue</c>: scores the last row's slots and returns the chosen slot and its score.</summary>
    internal (int slot, float score) Search(Vec3 position)
    {
        var last = (Vec2i)Coordinates.Invoke(Manager, new object[] { Slots });
        int rowSize = (int)RowSize.Invoke(Manager, new object[] { last.Y });
        int slot = -1;
        float best = float.MinValue;
        for (int i = 0; i < rowSize; i++)
        {
            object index = IndexFor.Invoke(Manager, new object[] { new Vec2i(i, last.Y) });
            var args = new object[] { position, index, 0 };
            float score = (float)Score.Invoke(Manager, args);
            if (score > best)
            {
                best = score;
                slot = (int)args[2];
            }
        }

        return (slot, best);
    }

    /// <summary>
    /// The scoring calls the engine makes for one search, counted from its own parent links: one for the slot, and the
    /// calls of each parent slot that is empty. <paramref name="distinct"/> is the number of different slots it reaches.
    /// </summary>
    internal double CountEngineCalls(out int distinct)
    {
        var last = (Vec2i)Coordinates.Invoke(Manager, new object[] { Slots });
        int rowSize = (int)RowSize.Invoke(Manager, new object[] { last.Y });
        int first = (int)IndexFor.Invoke(Manager, new object[] { new Vec2i(0, last.Y) });
        var queue = (IList)AccessTools.Field(typeof(LadderQueueManager), "_queuedAgents").GetValue(Manager);
        var calls = new double[first + rowSize];
        var parents = new List<int>[calls.Length];
        double total = 0d;
        for (int slot = 0; slot < calls.Length; slot++)
        {
            calls[slot] = 1d;
            parents[slot] = new List<int>();
            if (slot >= queue.Count || queue[slot] == null)
            {
                var args = new object[] { slot, 0, 0 };
                Parents.Invoke(Manager, args);
                foreach (int parent in new[] { (int)args[1], (int)args[2] })
                {
                    if (parent < 0 || queue[parent] != null)
                        continue;
                    calls[slot] += calls[parent];
                    parents[slot].Add(parent);
                }
            }

            if (slot >= first)
                total += calls[slot];
        }

        var reached = new HashSet<int>(Enumerable.Range(first, rowSize));
        for (int slot = calls.Length - 1; slot >= 0; slot--)
        {
            if (reached.Contains(slot))
                reached.UnionWith(parents[slot]);
        }

        distinct = reached.Count;
        return total;
    }

    /// <summary>Calls the engine's <c>AddAgentToQueue</c> with no agent, which throws at its first read of the agent.</summary>
    internal void AddNobody()
    {
        try
        {
            Add.Invoke(Manager, new object?[] { null });
        }
        catch (TargetInvocationException ex)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException!).Throw();
        }
    }

    private void Set(string field, object value) => AccessTools.Field(typeof(LadderQueueManager), field).SetValue(Manager, value);

    private static object Uninitialized(Type type)
    {
        PrepareScriptComponents();
        object instance = FormatterServices.GetUninitializedObject(type);
        GC.SuppressFinalize(instance);
        return instance;
    }

    // ScriptComponentBehavior's type initializer walks Managed.ModuleTypes, which the engine fills at start.
    private static void PrepareScriptComponents()
    {
        var field = AccessTools.Field(typeof(TaleWorlds.DotNet.Managed), "_moduleTypes");
        if (field.GetValue(null) == null)
            field.SetValue(null, Activator.CreateInstance(field.FieldType));
    }
}
