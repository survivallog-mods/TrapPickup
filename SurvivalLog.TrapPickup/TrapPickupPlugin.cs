using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using SurvivalLog.ModShared;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SurvivalLog.TrapPickup;

[BepInPlugin(Guid, Name, Version)]
public sealed class TrapPickupPlugin : BasePlugin
{
    public const string Guid = "com.local.survivallog.trappickup";
    public const string Name = "TrapPickup";
    public const string Version = "1.0.1";
    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<bool> Verbose;

    public override void Load()
    {
        Log = base.Log;
        Enabled = Config.Bind("General", "Enabled", true, "陷阱一键拾取总开关（关闭=不注入不派发；重启生效）。");
        Verbose = Config.Bind("Debug", "Verbose", false, "派发明细日志。");

        if (Enabled.Value)
        {
            if (!ClassInjector.IsTypeRegisteredInIl2Cpp<TpTicker>())
                ClassInjector.RegisterTypeInIl2Cpp<TpTicker>();
            var go = new GameObject("TrapPickup.Ticker");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<TpTicker>();
        }
        Log.LogInfo("[TrapPickup] loaded（Enabled=" + Enabled.Value + "）");
        WelcomeTip.Install(Log);
    }
}

internal sealed class TpTicker : MonoBehaviour
{
    public TpTicker(IntPtr ptr) : base(ptr) { }
    public TpTicker() { }
    private float _check;
    private void Update()
    {
        TrapPickupEngine.Pump();
        _check += Time.unscaledDeltaTime; if (_check < 2f) return; _check = 0f;
        Injector.Tick();
    }
}
