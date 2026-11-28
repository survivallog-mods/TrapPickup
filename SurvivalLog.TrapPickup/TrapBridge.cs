using System;
using Vuplex.WebView;

namespace SurvivalLog.TrapPickup;

internal static class TrapBridge
{
    private const string MessageType = "TP_PICKUP";
    private static IntPtr _subscribed;

    internal static void Install(Vuplex.WebView.IWebView web)
    {
        if (web == null || web.Pointer == _subscribed) return;
        var handler = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<
            Il2CppSystem.EventHandler<Vuplex.WebView.EventArgs<string>>>(
            new Action<Il2CppSystem.Object, Vuplex.WebView.EventArgs<string>>((_, e) => OnMessage(e)));
        web.add_MessageEmitted(handler);
        _subscribed = web.Pointer;
    }

    private static void OnMessage(Vuplex.WebView.EventArgs<string> e)
    {
        var raw = e?.Value;
        if (raw == null) return;
        var parts = raw.Split('\u001E');
        if (parts.Length < 4 || parts[2] != MessageType) return;
        if (TrapPickupPlugin.Verbose.Value)
            TrapPickupPlugin.Log.LogInfo("[TrapPickup] 桥收到 " + raw.Replace("\u001E", "|"));
        TrapPickupEngine.Enqueue();
    }
}
