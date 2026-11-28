# 陷阱一键拾取 TrapPickup 实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**执行方式（作者指定）：** Native——由主会话自己逐任务实现（`superpowers:executing-plans`）。每个任务末尾都有「复核」一步，不得跳过。

**Goal:** 新建独立 mod `TrapPickup`：在「家中陷阱」栏加图标按钮「一键拾取」，点一下角色自动走遍各楼层有猎物的陷阱并收取；栏体与「家中植物」栏等宽。

**Architecture:** 注入 CoreUI1 的 page.js 提供按钮、悬停提示、置灰与栏宽同步，点击发一条消息；Harmony prefix 挂 `WebUIVm.HandleCallback` 置标志，MonoBehaviour 主循环下一帧筛选有猎物的陷阱并逐个发原版收取请求（`OnStartPickupTrapPrey` / `OnStartTakeStoredPrey`），走路与换层全由游戏动作队列完成；点击时把请求发出去就结束；没有兜底、异常处理或状态记录（作者定）。

**Tech Stack:** C#（net6.0）+ BepInEx（IL2CPP）+ HarmonyLib + Il2CppInterop；原生 JS（ES5 风格，同底本 page.js）；PowerShell 5.1（发版脚本）。

**Spec:** `docs/superpowers/specs/2026-11-28-trap-pickup-design.md`（v1.2；下文 § 均指该文档）

## Global Constraints

- 仓根 `E:\Game\Mod\survivallog-mods\TrapPickup\`，工程目录 `SurvivalLog.TrapPickup\`，命名空间 `SurvivalLog.TrapPickup`，日志前缀 `[TrapPickup]`。仓根已有 `docs/`（spec 与本计划），不动。
- 标识：`Guid = com.local.survivallog.trappickup`、`Name = TrapPickup`、中文名「陷阱一键拾取」、`Version = 0.1.0`（**占位**：版本号由作者定义，不得自增；作者给定后 csproj `<Version>` 与 Plugin 的 `Version` 常量同字面一起改）。
- 越简单越好（作者定）：只调用官方函数；不写存档 / 配置表；不新增依赖；不做任何「主角在哪」的判断；不做提示条；不做跨楼层补丁（换层由原版出队校正完成，spec §3.2 / §4.2）；不做自动诱捕笼补取；不做 try/catch 兜底、判空和状态记录；不排访问顺序。
- 按作者约定：不写注释、不写测试夹具。每个任务以「构建通过」收口，运行期行为靠 Task 5 的实机核对。
- 按作者 Git 约定：不 commit、不建远程仓、不发版。各任务末尾的「提交点」只是给作者的提交建议，格式 `<type>：<描述>`。
- 不使用 worktree，直接在仓根工作。游戏运行时不碰 `<游戏>\BepInEx\plugins\`（单实例红线）。
- 单个 `.cs` / `.js` 文件 ≤ 500 行，辅助文件 ≤ 300 行。
- **每个任务完成后复核**（作者要求）：对照该任务「复核」步列出的 spec 小节逐条自查 + 标准构建通过；执行时另请一位独立审阅者只读过一遍该任务的改动。
- **标准构建**（下文各任务引用）：
  ```bash
  "E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe" build "E:/Game/Mod/survivallog-mods/TrapPickup/SurvivalLog.TrapPickup" -c Release > "$TEMP/tp_build.log" 2>&1; echo $?
  ```
  通过 = 退出码 `0`。失败时 `grep -n "error" "$TEMP/tp_build.log" | head`。日志一律落 `$TEMP`，不落仓内。
- 悬停提示文字原文：「一键拾取」。
- page.js 动笔前先调用 `ui-ux-pro-max` skill（作者全局约定）；按钮必须用官方类 `mature-patrol-btn has-entry-tip`，提示必须用官方类 `entry-tip tip-below`。
- `modcenter.json`：UTF-8 无 BOM、mcSpec 2、`"groups": []`。
- 底本：`E:\Game\Mod\survivallog-mods\PreDisasterLoot\`（仓骨架、注入骨架、桥、ticker）；页面参照：本机 `StreamingAssets\WebUI\UI\CoreUI1\CoreUI1.html`（行号见 spec §3.5）。
- 游戏类型所在命名空间：`TrapManager` / `PlacedTrap` / `BattleLogicWorld` / `AgentManager` / `ActionManager` / `LeadingRole` 在 `GameCore.HotUpdate.Battle.Logic`；`ConfigManager` / `Config_Trap` 在 `GameCore.HotUpdate`；`WebUIVm` 在 `GameCore.HotUpdate.ReduxUI`。

## 文件结构

| 文件 | 职责 | 任务 |
|---|---|---|
| `SurvivalLog.TrapPickup/TrapPickupPlugin.cs` | 插件入口、cfg、`PatchAll`、主循环 `TpTicker` | 1、2、3 |
| `…/TrapBridge.cs` | `HandleCallback` prefix，置标志 | 2 |
| `…/TrapPickupEngine.cs` | 筛选与派发 | 2 |
| `…/Injector.cs` | 取 WebView、安装 page.js | 3 |
| `…/page.js` | 按钮 / 悬停提示 / 置灰 / 栏宽同步 / 重挂 | 3 |
| `…/VERIFY.md` | 装机核对清单（逐任务追加） | 2–4 |
| `…/DESIGN.md`、`CHANGELOG.md`、`modcenter.json`；仓根 `README.md`、`ReleaseREADME.md`、`release.ps1`、`LICENSE`、`.gitignore`、`ModShared/WelcomeTip.cs` | 套件惯例件 | 1、4 |

## Review Focus

spec 隐含、但没有自动化测试覆盖、最可能伤到使用者的五种情况。每条在所属任务里落为 `VERIFY.md` 核对项：

1. 多层批次——主角在一楼，地下室和二楼都有陷阱：第二个跨层请求出队时应由原版经一楼中转上二楼。（Task 2；校准点 C2）
2. 收取途中连点——已在队列的陷阱不重复派发，新出现的猎物追加到队尾。（Task 2）
3. 页面重建——读档、陷阱栏隐藏再出现、角标从无到有：按钮回来、顺序仍是「角标 → 按钮 → 箭头」、可点击。（Task 3）
4. 切图或读档瞬间点击（世界未就绪）——静默，无异常。（Task 2）
5. 「已停工」的自动诱捕笼——到访后恢复布防，猎物留在笼子的储存格里（原版行为）。（Task 2）

---

### Task 1: 仓骨架与可加载的空插件

**Files:**
- Create: `.gitignore`、`LICENSE`（照抄 `PreDisasterLoot/` 同名文件）
- Create: `ModShared/WelcomeTip.cs`（镜像 `suite/ModShared/WelcomeTip.cs`）
- Create: `SurvivalLog.TrapPickup/SurvivalLog.TrapPickup.csproj`
- Create: `SurvivalLog.TrapPickup/TrapPickupPlugin.cs`
- Create: `SurvivalLog.TrapPickup/modcenter.json`

**Interfaces:**
- Produces：`TrapPickupPlugin.Log`（`ManualLogSource`）、`TrapPickupPlugin.Enabled` / `.Verbose`（`ConfigEntry<bool>`）；`TpTicker.Update()` 是后续任务接线的位置。

- [ ] **Step 1: 仓根 `git init`（仅本地初始化，不提交）**

Run:
```bash
git -C "E:/Game/Mod/survivallog-mods/TrapPickup" init -b main
git -C "E:/Game/Mod/survivallog-mods/TrapPickup" rev-parse --is-inside-work-tree
```
Expected: 第二条输出 `true`（若本机 git 不支持 `init -b`，改用 `git init` 后 `git symbolic-ref HEAD refs/heads/main`）

- [ ] **Step 2: 复制底本文件**

`.gitignore`、`LICENSE` 从 `E:/Game/Mod/survivallog-mods/PreDisasterLoot/` 复制；`E:/Game/Mod/survivallog-mods/suite/ModShared/WelcomeTip.cs` 复制到 `ModShared/`。
Run: 对三个文件各做一次 `cmp` 与各自的源文件比对。
Expected: 无输出（逐字节一致）

- [ ] **Step 3: 写 csproj**

以 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/SurvivalLog.PreDisasterLoot.csproj` 为底，只改两处：`AssemblyName` / `RootNamespace` → `SurvivalLog.TrapPickup`；`<Version>` → `0.1.0`。`<Compile Include="../ModShared/WelcomeTip.cs" />`、`<Reference>` 列表、`modcenter.json` 的内嵌行原样保留；`page.js` 的内嵌行本任务删掉（Task 3 再加回）。

- [ ] **Step 4: 写 `TrapPickupPlugin.cs`**

签名与常量：

```csharp
[BepInPlugin(Guid, Name, Version)]
public sealed class TrapPickupPlugin : BasePlugin
{
    public const string Guid = "com.local.survivallog.trappickup";
    public const string Name = "TrapPickup";
    public const string Version = "0.1.0";
    internal static new ManualLogSource Log;
    internal static ConfigEntry<bool> Enabled;
    internal static ConfigEntry<bool> Verbose;
    public override void Load() { }
}

internal sealed class TpTicker : MonoBehaviour
{
    public TpTicker(IntPtr ptr) : base(ptr) { }
    public TpTicker() { }
    private void Update() { }
}
```

`Load()` 顺序（本任务）：绑两条 cfg → `Enabled.Value` 为真时注册并挂载 `TpTicker`（GameObject 名 `"TrapPickup.Ticker"`，写法照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/PreDisasterLootPlugin.cs:36-40`；为假时不挂）→ `Log.LogInfo("[TrapPickup] loaded（Enabled=" + Enabled.Value + "）")` → `WelcomeTip.Install(Log)`。

cfg 原文：
- `Config.Bind("General", "Enabled", true, "陷阱一键拾取总开关（关闭=不注入不派发；重启生效）。")`
- `Config.Bind("Debug", "Verbose", false, "派发明细日志。")`

- [ ] **Step 5: 写 `modcenter.json`（全文，UTF-8 无 BOM）**

```json
{
  "mcSpec": 2,
  "suite": true,
  "id": "com.local.survivallog.trappickup",
  "display": "陷阱一键拾取",
  "en": "TrapPickup",
  "summary": "「家中陷阱」栏加一个图标按钮，点一下角色自动走遍各楼层有猎物的陷阱并收取。",
  "usage": {
    "intro": "不用再逐个点陷阱、再点「拾取猎物」：点「家中陷阱」栏的爪印按钮，角色自己走过去收。",
    "sections": [
      {
        "heading": "怎么用",
        "bullets": [
          "「家中陷阱」栏内、箭头左侧的爪印按钮就是「一键拾取」，鼠标悬停有提示",
          "点击后角色依次走到每个有猎物的陷阱（带金点的「待收取」「已停工」）收取，一楼、地下室、二楼都会去",
          "每个陷阱发一次游戏原有的收取请求，之后的走路、换层、收取都由游戏自己完成"
        ]
      },
      {
        "heading": "提示",
        "bullets": [
          "没有可收的猎物时按钮置灰",
          "猎物进不了背包时留在陷阱里，游戏原有的提示照常出现",
          "只编排游戏自己的收取流程，不改存档；删除 dll 即还原"
        ]
      }
    ]
  },
  "groups": []
}
```

- [ ] **Step 6: 标准构建**

Expected: 退出码 `0`；`SurvivalLog.TrapPickup/bin/Release/SurvivalLog.TrapPickup.dll` 存在。

- [ ] **Step 7: 校验 `modcenter.json` 无 BOM、是合法 JSON、且已内嵌进 dll**

Run:
```bash
python -I -c "import json,sys; b=open(sys.argv[1],'rb').read(); assert not b.startswith(b'\xef\xbb\xbf'); json.loads(b.decode('utf-8')); d=open(sys.argv[2],'rb').read(); assert b'SurvivalLog.TrapPickup.modcenter.json' in d; print('ok')" "E:/Game/Mod/survivallog-mods/TrapPickup/SurvivalLog.TrapPickup/modcenter.json" "E:/Game/Mod/survivallog-mods/TrapPickup/SurvivalLog.TrapPickup/bin/Release/SurvivalLog.TrapPickup.dll"
```
Expected: `ok`

- [ ] **Step 8: 复核**

对照 Global Constraints：命名空间、Guid、Version 占位、无注释、文件行数、`ModShared/WelcomeTip.cs` 与 `suite/ModShared` 逐字节一致。

提交点：`.gitignore`、`LICENSE`、`ModShared/WelcomeTip.cs`、`SurvivalLog.TrapPickup/SurvivalLog.TrapPickup.csproj`、`TrapPickupPlugin.cs`、`modcenter.json` → `chore：搭建 TrapPickup 仓骨架与空插件`

---

### Task 2: 执行引擎与桥接

> v1.1（2026-11-28，作者要求精简）：原 Task 2 还包含「诱捕笼补取」补丁、标记集合、访问顺序排序和逐项 try/catch 兜底，已按作者要求全部删除；本节按最终实现重写。

**Files:**
- Create: `SurvivalLog.TrapPickup/TrapPickupEngine.cs`
- Create: `SurvivalLog.TrapPickup/TrapBridge.cs`
- Create: `SurvivalLog.TrapPickup/VERIFY.md`
- Modify: `SurvivalLog.TrapPickup/TrapPickupPlugin.cs`（`Load()` 挂补丁；`TpTicker.Update()` 接线）

**Interfaces:**
- Produces：

```csharp
internal static class TrapPickupEngine
{
    internal static void Enqueue();
    internal static void Pump();
}
```

- [ ] **Step 1: 写 `TrapPickupEngine`**

- `Enqueue()`：把待处理标志置真（最多积压 1 个）。
- `Pump()`：标志为假 → 返回；清标志后调 `Run()`。
- `Run()`（私有）：按 spec §5 伪代码。`world = BaseSingleton<BattleLogicWorld>.Instance`；`tm = world._TrapManager`、`act = world._ActionManager`、`heroId = world._AgentManager.GetLeadingRole().InstanceId`。遍历 `tm._placedTraps`（写法照 `CraftQueue/.../CraftGate.cs:169`），取 `TrapManager.GetTrapHudStatus(t)` 为 `1` 或 `3`、且 `!act.HasActionInQueue(heroId, 1802, t.InstanceId)` 的陷阱，按枚举顺序逐个发请求：`t.HasPrey` → `tm.OnStartPickupTrapPrey(t.InstanceId)`；否则 → `tm.OnStartTakeStoredPrey(t.InstanceId, -1)`。
- 没有 try/catch、没有判空、没有状态记录、没有排序（作者定）。`Verbose` 打开时每发一个请求打一行：`[TrapPickup] 派发 id={id} 槽位={SlotNodeName} 请求={拾取|取货}`。

- [ ] **Step 2: 写 `TrapBridge.cs`**

`[HarmonyPatch(typeof(GameCore.HotUpdate.ReduxUI.WebUIVm), "HandleCallback")]`，内含 `private static void Prefix(string messageType, string jsonData)`：`messageType == "TP_PICKUP"` → `TrapPickupEngine.Enqueue()`；其余直接返回。

- [ ] **Step 3: `Load()` 与 ticker 接线**

`Load()`：绑 cfg 之后、挂载 `TpTicker` 之前插入 `new HarmonyLib.Harmony(Guid).PatchAll();`（与底本一致，不包 try/catch）。
`TpTicker.Update()`：每帧 `TrapPickupEngine.Pump()`。

- [ ] **Step 4: 标准构建**

Expected: 退出码 `0`

- [ ] **Step 5: 新建 `VERIFY.md`**

首部两行照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/VERIFY.md:3-4`。小节：`## 收取`（单层 / 跨层 / 自动诱捕笼）、`## 交互`（连点 / 背包装满 / 打断 / 原版手动流程不变 / 主角睡觉 / 切图读档瞬间点击 / Verbose）、`## 开关`。核对项以仓内 `VERIFY.md` 现文为准。

- [ ] **Step 6: 复核**

对照 spec §5、§7（桥只置标志）、§8。

提交点：`TrapPickupEngine.cs`、`TrapBridge.cs`、`TrapPickupPlugin.cs`、`VERIFY.md` → `feat：一键拾取执行引擎与桥接`

---

### Task 3: 页面脚本与注入器

**Files:**
- Create: `SurvivalLog.TrapPickup/page.js`
- Create: `SurvivalLog.TrapPickup/Injector.cs`
- Modify: `SurvivalLog.TrapPickup/SurvivalLog.TrapPickup.csproj`（加 `<EmbeddedResource Include="page.js" />`）
- Modify: `SurvivalLog.TrapPickup/TrapPickupPlugin.cs`（`TpTicker.Update()` 每 2 秒调 `Injector.Tick()`）
- Modify: `SurvivalLog.TrapPickup/VERIFY.md`

**Interfaces:**
- Produces：

```csharp
internal static class Injector
{
    internal static void Tick();
}
```

- [ ] **Step 1: 调用 `ui-ux-pro-max` skill**

意图：游戏内 HUD 的行内图标按钮。约束：深色 HUD；按钮必须复用官方 `mature-patrol-btn`（琥珀胶囊、11px 图标）；提示复用官方 `entry-tip`；不新增动画。只取关于图标按钮可访问名称与置灰态表达的结论，用于 Step 3。

- [ ] **Step 2: 写 `Injector.cs`**

骨架照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/Injector.cs`：取 WebView（`:145-154`）、page.js 读成 JSON 字符串字面量（`:107-136`，资源名 `SurvivalLog.TrapPickup.page.js`）、安装脚本（每轮都对 `#CoreUI1` 的 `contentWindow` 执行 `eval(page.js)`，要不要装由 page.js 自己判断；回执传 `null`）。

`Tick()`：`Enabled` 关闭直接返回；WebView 取不到直接返回；`web.ExecuteJavaScript(install, null)`；异常只警告一次。不做状态推送，不做挂载探测。

- [ ] **Step 3: 写 `page.js`**

结构与风格照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/page.js`（IIFE、ES5 写法）。开头先判：`document.readyState === 'loading'`、`!document.body`、或 `document.getElementById('tpCss')` 已存在 → 直接返回（已安装的标记就是自己注入的样式节点，不用窗口上的属性）。

CSS（写进 `<style id="tpCss">`；除两条钩子规则外不新增任何样式，不覆盖官方类）：
- `.tp-btn.is-idle { opacity: 0.45; cursor: default; }`
- `.trap-toggle-row.is-expanded .tp-btn .entry-tip { display: none; }`

按钮 DOM（挂在 `.trap-toggle-row` 内、`.trap-toggle-chevron` 之前）：

```html
<span id="tpPickupBtn" class="tp-btn mature-patrol-btn has-entry-tip" data-interactive role="button" aria-label="一键拾取">
  <svg viewBox="0 0 16 16" fill="currentColor" aria-hidden="true">
    <ellipse cx="8" cy="10.6" rx="3.4" ry="2.9"></ellipse>
    <ellipse cx="3.2" cy="7.2" rx="1.5" ry="2" transform="rotate(-18 3.2 7.2)"></ellipse>
    <ellipse cx="6.3" cy="4.6" rx="1.5" ry="2.1"></ellipse>
    <ellipse cx="9.7" cy="4.6" rx="1.5" ry="2.1"></ellipse>
    <ellipse cx="12.8" cy="7.2" rx="1.5" ry="2" transform="rotate(18 12.8 7.2)"></ellipse>
  </svg>
  <div class="entry-tip tip-below"><div class="entry-tip-title">一键拾取</div></div>
</span>
```

写死的行为——只有一个 `sync()`，每次 DOM 变化后调用：
- `row = document.querySelector('.trap-toggle-row')`，找不到直接返回。
- `btn = document.getElementById('tpPickupBtn')`；`btn` 不存在或不在 `row` 里 → 新建并挂上点击监听。点击监听：`ev.stopPropagation()` 后 `window.parent.postMessage({ type: 'TP_PICKUP', data: {}, sourcePageId: 'CoreUI1' }, '*')`（置灰时照常发）。
- `chev = row.querySelector('.trap-toggle-chevron')` 存在且 `btn.nextElementSibling !== chev` → `row.insertBefore(btn, chev)`；发生移位时调 `syncClickThrough()`。
- 置灰：`idle = !row.querySelector('.trap-toggle-badge')`；`btn.classList.toggle('is-idle', idle)`。
- 栏宽：`plant = document.querySelector('.mature-toggle-row')`；不存在 → 写 `''`；存在且 `plant.offsetWidth > 0` → 写 `plant.offsetWidth` 减去 `row` 自身的左右内边距与边框（两栏都是内容盒模型）；存在但宽度为 0（页面被隐藏）→ 不写。与 `row.style.minWidth` 不同才写。
- `syncClickThrough()`：`typeof core !== 'undefined' && core.clickThrough && core.clickThrough.syncNowAfterReflow && core.clickThrough.syncNowAfterReflow()`。

监听：`new MutationObserver(sync)` 观察 `document.body`（`childList: true, subtree: true`；不观察属性，避免自己改 `style` 触发循环）；`window.addEventListener('resize', sync)`；启动时 `sync()` 一次。不接收任何 C# → JS 消息，没有 toast。

- [ ] **Step 4: csproj 加 `page.js` 内嵌行，标准构建；`node --check page.js`**

Run:
```bash
node --check "E:/Game/Mod/survivallog-mods/TrapPickup/SurvivalLog.TrapPickup/page.js"; echo $?
```
Expected: 标准构建与 `node --check` 退出码均为 `0`

- [ ] **Step 5: `TpTicker.Update()` 接线**

每 2 秒调一次 `Injector.Tick()`（写法照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/PreDisasterLootPlugin.cs:47-50`）。

- [ ] **Step 6: 标准构建**

Expected: 退出码 `0`

- [ ] **Step 7: `VERIFY.md` 追加 `## 栏外观`、`## 生命周期`**

`## 栏外观`：
- 陷阱栏与植物栏等宽；按钮在角标与箭头之间，外观同喷水壶；悬停出「一键拾取」；展开陷阱列表时提示不出现。
- 没有待收猎物（栏上无红色角标）时按钮置灰；有猎物时恢复。

`## 生命周期`：
- 陷阱栏隐藏再出现：按钮回来，约 1 秒内可点击。
- 存档 → 读档（页面重建）：约 2–4 秒内按钮重新出现，置灰状态正确。
- 角标从无到有之后：按钮仍在角标右侧、箭头左侧。
- 植物栏出现 / 巡园解锁（植物栏变宽）后：陷阱栏宽度跟随，两栏右缘对齐。

- [ ] **Step 8: 复核**

对照 spec §6（按钮 / 提示 / 点击 / 置灰 / 栏宽）、§7（只有一种 JS → C# 消息；重挂与顺序）。开发机上可用 DevTools（9222）量一次 `.trap-toggle-row` 与 `.mature-toggle-row` 的 `offsetWidth`，应相等。

提交点：`page.js`、`Injector.cs`、csproj、`TrapPickupPlugin.cs`、`VERIFY.md` → `feat：CoreUI1 一键拾取按钮与栏宽同步`

---

### Task 4: 文档与发版脚手架

**Files:**
- Create: `SurvivalLog.TrapPickup/DESIGN.md`、`SurvivalLog.TrapPickup/CHANGELOG.md`
- Create: `README.md`、`ReleaseREADME.md`、`release.ps1`（仓根）
- Modify: `SurvivalLog.TrapPickup/VERIFY.md`

- [ ] **Step 1: 写 `CHANGELOG.md`**

首部两行引用照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/CHANGELOG.md`。唯一版本节（版本号与日期由作者发版时填）：

```markdown
## v<版本号>（<发版日期>，新 MOD：陷阱一键拾取）

- **新增**：「家中陷阱」栏加图标按钮「一键拾取」，点一下角色自动走遍各楼层有猎物的陷阱并收取。
- **优化**：「家中陷阱」栏与上方「家中植物」栏等宽。
```

- [ ] **Step 2: 写 `DESIGN.md`**

小节顺序照 `PreDisasterLoot/SurvivalLog.PreDisasterLoot/DESIGN.md`：机制、实现（部件 / 文件 / 职责表）、契约（spec §7）、依赖（spec §12 全文）、已知边界（spec §10 校准点与 §11 降级）、迭代维护清单。开头一行指向 spec 作为决策与实证的唯一来源。

- [ ] **Step 3: 写两份 README**

`README.md`（仓根）小节照 `PreDisasterLoot/README.md`：这是干什么的、功能清单、安全与还原、安装与卸载、配置说明、English。`ReleaseREADME.md` 小节照 `PreDisasterLoot/ReleaseREADME.md`：功能、安装、配置、怎么知道生效了、注意事项、卸载。内容只取 spec §1、§2、§5、§6；配置只有总开关与 `Debug.Verbose`。

- [ ] **Step 4: 复制 `release.ps1`**

从 `E:/Game/Mod/survivallog-mods/PreDisasterLoot/release.ps1` 原样复制到仓根，不修改。
Run: `cmp` 两文件。Expected: 无输出。

- [ ] **Step 5: `VERIFY.md` 追加 `## 共存与开关`**

- 与 CabinetEverywhere、PreDisasterSpeed、PreDisasterLoot、BackpackExpand 同装：各自功能正常。

- [ ] **Step 6: 打包演练**

Run:
```bash
powershell -NoProfile -ExecutionPolicy Bypass -File "E:/Game/Mod/survivallog-mods/TrapPickup/release.ps1" -PackageOnly
```
Expected: 末行 `package-only done: …SurvivalLog.TrapPickup_v0.1.0.zip`；zip 内含 `BepInEx/plugins/SurvivalLog.TrapPickup.dll` 与 `README.md`，不含 cfg。该步骤不触网、不建 tag、不过 git 闸门。

- [ ] **Step 7: 复核**

文档里的界面名、开关名与源码逐字一致；DESIGN.md 的依赖清单与 spec §12 一致。

提交点：`DESIGN.md`、`CHANGELOG.md`、`README.md`、`ReleaseREADME.md`、`release.ps1`、`VERIFY.md` → `docs：TrapPickup 设计文档、更新日志与发版脚手架`

---

### Task 5: 装机验证与校准（作者执行）

**Files:**
- Modify（按核对结果）: `SurvivalLog.TrapPickup/VERIFY.md`；校准命中时改 `TrapPickupEngine.cs` / `page.js`

本任务无法自动化：需要作者进游戏操作。代理只负责部署与按反馈修正。

- [ ] **Step 1: 部署**

用 `tasklist` 原始输出确认 SurvivalLog.exe 未运行（GBK 控制台下不要用 `grep` 判断进程）；把 `bin/Release/SurvivalLog.TrapPickup.dll` 拷到 `E:\SteamLibrary\steamapps\common\Survival Log\BepInEx\plugins\`。游戏在运行则停在此处，交作者处理。

- [ ] **Step 2: 作者按 `VERIFY.md` 逐项核对**

启动方式：`powershell Start-Process 'steam://rungameid/4164790'`。记录每项通过 / 不通过，以及日志里的 `[TrapPickup] …` 行。

- [ ] **Step 3: 按 spec §10 校准点修正**

每个命中的校准点单独走一轮「改 → 标准构建 → 部署 → 复测 → 复核」：
- C1（连发的多个请求没有全部留在队列）：改为串行——给 `OnPickupTrapPrey` 的 postfix 加「完成一个再发下一个」。
- C2（多层批次换层走错）：上报作者，不自行加补丁。
- C3（主角睡觉时点击表现不可接受）：加守卫——`BattleLogicWorld.IsLeadingRoleSleeping()`（dump.cs:391562）为真时不派发。

---

## 追记（2026-11-28，v1.0.0）：桥改订阅 MessageEmitted，零 Harmony

本文 Task 1 的 `PatchAll()`、Task 2 的 `HandleCallback` prefix、Global Constraints 里的 Harmony 条目自 v1.0.0 起作废。

- **起因**：`WebUIVm.HandleCallback` 已被 PreDisasterSpeed 占用；在其上叠加第二层补丁后，运行时在首次加载 `WebUIVm` 派生类型时崩溃，谁先加载谁崩（CraftQueue、CabinetEverywhere 都中过；2026-11-28 实机 10 份转储）。
- **现状**：`TrapBridge` 订阅 WebView 的 `MessageEmitted`，`Injector.Tick` 取到 WebView 时挂载；`TrapBridge` 只置标志，执行仍在 `TpTicker.Update`。csproj 不再引用 `0Harmony`。
- **不变**：page.js 与消息 `TP_PICKUP`。
- **依据与取舍**：spec §4.4 / §7 / §12。
