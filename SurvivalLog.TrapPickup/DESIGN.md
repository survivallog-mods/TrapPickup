# SurvivalLog.TrapPickup 设计文档

> 陷阱一键拾取：「家中陷阱」栏加图标按钮，点一下角色自动走到每个有猎物的陷阱处收取，各楼层都去。
> 决策记录与全部实证依据见 `docs/superpowers/specs/2026-11-28-trap-pickup-design.md`（唯一来源，冲突以 spec 为准）。
> 本文档随源码存放；每次迭代改动必须同步更新。

## 1. 机制

- **只编排官方流程**：对每个有猎物的陷阱调用原版的收取请求——普通陷阱（无储存格）且手上有猎物的发 `TrapManager.OnStartPickupTrapPrey(trapId)`；其余（含所有自动诱捕笼）发 `TrapManager.OnStartTakeStoredPrey(trapId, -1)`，到位后原版先清空储存格，全部成功时再顺手把手上的猎物收进背包，一次到访取空。发完即结束，走路、换层、结算、被打断全是游戏动作队列的事。不写 `Data_Item` / 存档，删 dll 即还原。
- **跨楼层不靠本 mod**：原版 `ActionManager` 在每个动作出队前会按陷阱所在层自动补换层动作（`TryRecalibrateCrossFloorOnDequeue`）。本 mod 不做楼层可达性判断，只决定派发顺序。
- **派发顺序：换层代价 → 层内最近邻**（原版巡园 `PlantChoreBatchManager.OrderByRoute` 同算法）。请求按发送顺序入队、依次执行，所以顺序只影响走路长短，任何顺序都走得通。楼层按 `FloorRouteHelper.GetRoute(主角当前层, 陷阱层)` 的步数升序（同层 0、直达 1、经一楼 2、无路 99，平手按楼层 id）；每层内从主角当前位置起做最近邻（XZ 直线距离平方），选中一个后以它为下一起点。
- **「有猎物」= 陷阱栏上带金点的条目**（HUD 状态「待收取」「已停工」），与栏上红色角标同口径；不含状态 4「宠物收取中」（猎物被宠物认领，不挂金点）。
- **不走 Harmony**：桥订阅 WebView 的 `MessageEmitted`。`WebUIVm.HandleCallback` 已被 PreDisasterSpeed 占用，在其上叠加第二层补丁，运行时会在首次加载 `WebUIVm` 派生类型时崩溃——谁先加载谁崩，与受害者 mod 无关（2026-11-28 实机 10 份转储实证）。
- **不做**（作者定）：快捷键、自动补饵、提示条、「主角在哪」的判断、自动诱捕笼的两步补取（标记集合 + 补丁）、任何 try/catch 兜底、判空和状态记录。诱捕笼靠单个「全部取出」请求一次取空，不需要第二步。

## 2. 实现

| 部件 | 文件 | 职责 |
|---|---|---|
| 入口 | `TrapPickupPlugin.cs` | cfg + `TpTicker`（每帧 `TrapPickupEngine.Pump`，每 2 秒 `Injector.Tick`）+ WelcomeTip |
| 桥 | `TrapBridge.cs` | 订阅 WebView `MessageEmitted`，只认 `TP_PICKUP`，只置标志 |
| 引擎 | `TrapPickupEngine.cs` | 筛选有猎物且不在队列里的陷阱，按「换层代价 → 层内最近邻」排序后逐个发原版请求 |
| 注入 | `Injector.cs` | 取 WebView，挂桥，每 2 秒安装 `page.js` 进 `#CoreUI1` |
| UI | `page.js`（EmbeddedResource） | 按钮 / 悬停提示 / 置灰 / 栏宽同步 / 页面重建后重挂 |

### 执行（`TrapPickupEngine.Run`）

1. 取 `TrapManager._placedTraps` 里 HUD 状态为 1 或 3、且 `ActionManager.HasActionInQueue(主角, 1802, 陷阱 id)` 为假的陷阱，同时取每个陷阱的楼层（`ConfigManager.GetTrapSlotFloorByName(SlotNodeName)`）与位置（`ConfigManager.GetBuildingPositionAndRotation(SlotNodeName).Item1`，即原版 1802 的走路目标点）。
2. 排序（`OrderByRoute`）：楼层按换层步数升序，基准是主角当前层（`AgentManager.GetAgentFloor`）；层内最近邻，起点是主角位置（`TransformComponent.Position`）。
3. 逐个发请求：`HasPrey` 且 `Prey_Capacity <= 0`（普通陷阱）→ `OnStartPickupTrapPrey`；否则（含所有诱捕笼）→ `OnStartTakeStoredPrey(-1)`。

### cfg 配置表

| 键 | 默认 | 说明 |
|---|---|---|
| General.Enabled | true | 总开关（ModCenter 面板启停位）；关闭 = 不挂桥、不注入，重启级 |
| Debug.Verbose | false | 每发一个请求打一行日志 |

## 3. 契约（改前必读）

JS → C#：`window.parent.postMessage({ type, data: {}, sourcePageId: 'CoreUI1' }, '*')`

| type | 含义 |
|---|---|
| `TP_PICKUP` | 触发一次收取 |

C# → JS：没有。

- vuplex 协议：`3\x1EpageId\x1EeventType\x1Ejson`（Root.html 无条件中继任意 type；`data` 为 `undefined` 时被丢弃，必须带 `data`）。
- 桥订阅 WebView 的 `MessageEmitted`（游戏分发 `HandleCallback` 之前的原生入口），按 `\x1E` 切开协议串、只认第 3 段是 `TP_PICKUP`；不按 pageId 区分，type 必须全局唯一。事件处理器只置标志，执行在 `TpTicker.Update`（主线程、不在 WebView 回调栈内）。桥随 `Injector.Tick` 挂载，按 WebView 原生指针判重，WebView 重建后自动重订。
- page.js 以自己注入的样式节点 `#tpCss` 为「已安装」标记（绑在当前文档上，页面重建或原地重载后自然失效）；文档还在解析或 `<body>` 未出现时不装，由 2 秒巡检的下一轮补上。按钮插在 CoreUI1 的 `.trap-toggle-row` 内、`.trap-toggle-chevron` 之前；页面用 `MutationObserver`（body 子树 childList）在栏重建或角标出现后复位。
- 栏宽：`.trap-toggle-row` 的 `min-width` = `.mature-toggle-row` 的外宽度 − 陷阱栏自身左右内边距与边框（两栏都是内容盒模型）；页面被隐藏、宽度读到 0 时不改。
- 置灰：行内没有 `.trap-toggle-badge` 时加 `.is-idle`，纯视觉，点击照常发消息。

## 4. 依赖

WebView（零 Harmony）：
- `Vuplex.WebView.IWebView.add_MessageEmitted(EventHandler<EventArgs<string>>)`；订阅写法同 CabinetEverywhere `RailUi.HookConsole`（`DelegateSupport.ConvertDelegate`，托管侧用 `Action<Il2CppSystem.Object, T>`）

存在性核对：
- `BattleLogicWorld`：`_TrapManager`、`_AgentManager`、`_ActionManager`
- `TrapManager`：`_placedTraps`、`GetTrapHudStatus`（实例方法，gamekb `2026-12-17_27442676` 起由 static 改为实例，按 `tm.` 调用）、`OnStartPickupTrapPrey`、`OnStartTakeStoredPrey`
- `PlacedTrap`：`InstanceId`、`SlotNodeName`、`TrapConfigId`、`HasPrey`
- `ConfigManager`：`GetTrapSlotFloorByName`、`GetBuildingPositionAndRotation`、`Get_Config_Trap`；`Config_Trap.Prey_Capacity`
- `AgentManager.GetLeadingRole`、`GetAgentFloor(long)`
- `AgentTools.GetAgentComponent<T>(BaseAgent)`（`<TransformComponent>`）、`TransformComponent.Position`
- `ActionManager.HasActionInQueue(long, int, long)`
- 换层：`FloorRouteHelper.GetRoute`（排序时算楼层代价，只读）；`ActionManager.TryRecalibrateCrossFloorOnDequeue`（原版出队校正，只读、不改）
- WebUI：CoreUI1 页 `.trap-toggle-row`、`.trap-toggle-badge`、`.trap-toggle-chevron`、`.mature-toggle-row`、`.mature-patrol-btn`、`.entry-tip`
- `Root.html` 消息中继：`buildProtocol(3, sourceId, type, json)` → `window.vuplex.postMessage`

## 5. 已知边界

实机校准点（spec §10，未实机确认前不得当作事实引用）：
- C1：主角动作队列是追加模式——连发的多个请求全部保留并依次执行。不成立则改为串行。
- C2：多层批次每一步都正确换层。不成立则上报作者，不自行加补丁。
- C3：主角睡觉时点击的表现可接受。不成立则加守卫。

降级：
- 游戏更新改了 `.trap-toggle-row` 结构 → 找不到挂载点则按钮不出现。
- 游戏更新改了 Root 中继协议或 vuplex 事件 → 桥挂不上或协议串对不上，BepInEx 在日志里报错，按钮点了没反应；不包 try/catch。

## 6. 迭代维护清单

- 改桥的通道 → 同步 spec §12 与本文 §4；只有新增 Harmony 补丁时才写 `suite/tools/gamekb/moddeps.json`。
- 改 page.js 的挂载点或消息 type → 同步 spec §6 / §7 与本文 §3。
- 实机校准点有结论后 → 从本文 §5 与 spec §10 移除，结论写进 §1。
