using System;
using System.Reflection;

namespace SurvivalLog.TrapPickup;

internal static class Injector
{
    private const string ResourceName = "SurvivalLog.TrapPickup.page.js";

    private static string _pageJsJson;
    private static bool _pageJsWarned;
    private static bool _warnInstall;

    internal static void Tick()
    {
        if (!TrapPickupPlugin.Enabled.Value) return;
        var web = GetWebView();
        if (web == null) return;
        TrapBridge.Install(web);
        if (_pageJsJson == null && !LoadPageJs()) return;

        var install =
            "(function(){var f=document.getElementById('CoreUI1');" +
            "if(!f||!f.contentWindow)return;" +
            "f.contentWindow.eval(" + _pageJsJson + ");})()";
        try
        {
            web.ExecuteJavaScript(install, null);
        }
        catch (Exception e) { WarnOnce(ref _warnInstall, "注入异常", e); }
    }

    private static bool LoadPageJs()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
            if (stream == null)
            {
                if (!_pageJsWarned)
                {
                    _pageJsWarned = true;
                    TrapPickupPlugin.Log.LogWarning("[TrapPickup] 内嵌资源 " + ResourceName + " 缺失；实际资源: " +
                        string.Join(", ", Assembly.GetExecutingAssembly().GetManifestResourceNames()));
                }
                return false;
            }
            using var reader = new System.IO.StreamReader(stream, System.Text.Encoding.UTF8);
            _pageJsJson = "\"" + JsEscape(reader.ReadToEnd()) + "\"";
            return true;
        }
        catch (Exception e)
        {
            if (!_pageJsWarned) { _pageJsWarned = true; TrapPickupPlugin.Log.LogWarning("[TrapPickup] 读取 page.js 失败: " + e.Message); }
            return false;
        }
    }

    private static string JsEscape(string s)
    {
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
    }

    private static void WarnOnce(ref bool flag, string what, Exception e)
    {
        if (flag) return;
        flag = true;
        TrapPickupPlugin.Log.LogWarning("[TrapPickup] " + what + (e != null ? ": " + e.Message : ""));
    }

    internal static Vuplex.WebView.IWebView GetWebView()
    {
        try
        {
            if (!GameCore.HotUpdate.BaseSingleton<GameCore.HotUpdate.ReduxUI.ReduxUISystem>.IsInstanceCreated) return null;
            var rus = GameCore.HotUpdate.BaseSingleton<GameCore.HotUpdate.ReduxUI.ReduxUISystem>.Instance;
            return rus?.GetWebUILayer()?.canvasWebViewPrefab?.WebView;
        }
        catch { return null; }
    }
}
