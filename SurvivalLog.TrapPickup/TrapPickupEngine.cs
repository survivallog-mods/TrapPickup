using System.Collections.Generic;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;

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
        var heroId = world._AgentManager.GetLeadingRole().InstanceId;

        var todo = new List<PlacedTrap>();
        foreach (var kv in tm._placedTraps)
        {
            var t = kv.Value;
            var status = TrapManager.GetTrapHudStatus(t);
            if (status != 1 && status != 3) continue;
            if (act.HasActionInQueue(heroId, PickupActionId, t.InstanceId)) continue;
            todo.Add(t);
        }

        foreach (var t in todo)
        {
            if (t.HasPrey) tm.OnStartPickupTrapPrey(t.InstanceId);
            else tm.OnStartTakeStoredPrey(t.InstanceId, TakeAllRequest);
            if (TrapPickupPlugin.Verbose.Value)
                TrapPickupPlugin.Log.LogInfo("[TrapPickup] 派发 id=" + t.InstanceId + " 槽位=" + t.SlotNodeName + " 请求=" + (t.HasPrey ? "拾取" : "取货"));
        }
    }
}
