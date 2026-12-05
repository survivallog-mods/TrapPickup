using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using UnityEngine;

namespace SurvivalLog.TrapPickup;

internal static class TrapPickupEngine
{
    private const int PickupActionId = 1802;
    private const int TakeAllRequest = -1;
    private static bool _pending;

    internal static void Enqueue()
    {
        _pending = true;
    }

    internal static void Pump()
    {
        if (!_pending) return;
        _pending = false;
        Run();
    }

    private static void Run()
    {
        var world = BaseSingleton<BattleLogicWorld>.Instance;
        var tm = world._TrapManager;
        var act = world._ActionManager;
        var am = world._AgentManager;
        var hero = am.GetLeadingRole();
        var heroId = hero.InstanceId;
        var cfg = BaseSingleton<ConfigManager>.Instance;

        var todo = new List<(PlacedTrap Trap, int Floor, Vector3 Pos)>();
        foreach (var kv in tm._placedTraps)
        {
            var t = kv.Value;
            var status = TrapManager.GetTrapHudStatus(t);
            if (status != 1 && status != 3) continue;
            if (act.HasActionInQueue(heroId, PickupActionId, t.InstanceId)) continue;
            todo.Add((t, cfg.GetTrapSlotFloorByName(t.SlotNodeName), cfg.GetBuildingPositionAndRotation(t.SlotNodeName).Item1));
        }

        foreach (var t in OrderByRoute(am.GetAgentFloor(heroId), AgentTools.GetAgentComponent<TransformComponent>(hero).Position, todo))
        {
            var pickup = t.HasPrey && cfg.Get_Config_Trap(t.TrapConfigId).Prey_Capacity <= 0;
            if (pickup) tm.OnStartPickupTrapPrey(t.InstanceId);
            else tm.OnStartTakeStoredPrey(t.InstanceId, TakeAllRequest);
            if (TrapPickupPlugin.Verbose.Value)
                TrapPickupPlugin.Log.LogInfo("[TrapPickup] 派发 id=" + t.InstanceId + " 槽位=" + t.SlotNodeName + " 请求=" + (pickup ? "拾取" : "取货"));
        }
    }

    private static List<PlacedTrap> OrderByRoute(int heroFloor, Vector3 heroPos, List<(PlacedTrap Trap, int Floor, Vector3 Pos)> pending)
    {
        var floors = new List<int>();
        foreach (var c in pending) if (!floors.Contains(c.Floor)) floors.Add(c.Floor);
        floors.Sort((a, b) =>
        {
            var r = FloorCost(heroFloor, a).CompareTo(FloorCost(heroFloor, b));
            return r != 0 ? r : a.CompareTo(b);
        });

        var ordered = new List<PlacedTrap>();
        var cur = heroPos;
        foreach (var floor in floors)
        {
            while (true)
            {
                int best = -1;
                var bestSqr = float.MaxValue;
                for (int i = 0; i < pending.Count; i++)
                {
                    var c = pending[i];
                    if (c.Floor != floor) continue;
                    var dx = c.Pos.x - cur.x;
                    var dz = c.Pos.z - cur.z;
                    var sqr = dx * dx + dz * dz;
                    if (sqr < bestSqr) { bestSqr = sqr; best = i; }
                }
                if (best < 0) break;
                ordered.Add(pending[best].Trap);
                cur = pending[best].Pos;
                pending.RemoveAt(best);
            }
        }
        return ordered;
    }

    private static int FloorCost(int from, int to)
    {
        if (from == to || from <= 0 || to <= 0) return 0;
        var route = FloorRouteHelper.GetRoute(from, to);
        return route == null || route.Count == 0 ? 99 : route.Count;
    }
}
