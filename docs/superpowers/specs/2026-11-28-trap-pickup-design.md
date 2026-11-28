# SurvivalLog.TrapPickup — 陷阱一键拾取（设计文档）

日期：2026-11-28 ｜ 状态：已实现并部署，待作者实机核对（`VERIFY.md`） ｜ 目标版本：首发版（版本号由作者定义，csproj 暂为 `0.1.0` 占位）

依据：gamekb `2026-11-19_new`（dump.cs 行号、反汇编二进制）、`2026-11-12_26615062`（tables）、本机 `StreamingAssets\WebUI\UI\CoreUI1\CoreUI1.html`（2026-11-22 版）与 `webui-core.js`。

版本基线：本机游戏是 build 26943964（2026-11-26，interop 已重生），比 gamekb 快照新。本文用到的关键函数已在本机二进制上逐指令复核，与 11-19 快照一致；用到的成员名与参数名在本机 interop 里都在。表数据基线仍是 11-12。

修订记录：
- v1.1：builder 审阅后删除跨楼层补丁——原版出队时自带换层校正（§3.2）。
- v1.2：作者要求精简。删掉「主角不在家」的判定与提示、就近路线、提示条、C# → JS 的状态推送。
- v1.3：作者要求再精简。删掉自动诱捕笼的补取（标记集合 + 挂在原版拾取流程上的补丁），删掉全部 try/catch 兜底和求值保护，删掉访问顺序排序。点击时把请求发出去就结束。
- v1.4：桥不再挂 Harmony 补丁，改订阅 WebView 的 `MessageEmitted`（§4.4、§7、§12）。`WebUIVm.HandleCallback` 已被 PreDisasterSpeed 占用，叠加补丁会导致启动闪退。

决策来源说明：带「作者定」的条目出自 2026-11-28 的对话（附录 A）。

---

## 1. 意图与动机

家里各楼层散布着陷阱，有了猎物要逐个处理：点「家中陷阱」条目 → 陷阱处弹出「拾取猎物」→ 再点 → 角色走过去收取。N 个陷阱要点 2N 次。

本 mod 在「家中陷阱」栏加一个图标按钮「一键拾取」：点一下，角色自动依次走到每个有猎物的陷阱处收取，一楼 / 地下室 / 二楼都会去。栏体拉宽到与「家中植物」栏等宽。

只做编排：全程调用游戏自己的收取请求，走路、换层、结算都由游戏动作队列完成；不写存档字段，删掉 dll 即完全还原。

## 2. 目标 / 非目标 / 反目标

**目标**
- 「家中陷阱」栏内出现与「巡园」喷水壶同款的图标按钮，悬停提示「一键拾取」；栏体与「家中植物」栏等宽。
- 点击后角色自动依次前往每个有猎物的陷阱（HUD 上带金点的「待收取」「已停工」），各楼层都去。

**非目标**
- 不做快捷键、不自动补饵、不拆除 / 搬运陷阱、不改陷阱的捕获逻辑。
- 不做任何「主角在哪」的判断：陷阱栏在家以外不显示，按钮也就不存在（作者定）。
- 不做提示条、不做进度显示。
- 不做任何兜底、异常处理或状态记录：点击时把请求发出去就结束，途中被打断就被打断（作者定）。
- 不为自动诱捕笼做额外处理：「已停工」的诱捕笼到访后恢复布防，猎物进笼子的储存格，照原版在陷阱面板取出。
- 背包放不下时不替玩家处理。

**反目标（做成了也算失败）**
- 猎物丢失或复制。
- 写存档结构、改配置表；改变原版手动收取的表现。
- 注入失败导致游戏 UI 崩溃 / 黑屏。

## 3. 事实依据（已核实）

### 3.1 陷阱与 HUD
- 陷阱表 `Config_Trap` 共 5 种（表数据 11-12）：简易捕鼠夹、活捉笼、简易捕鸟网、铁制捕兽夹的 `Prey_Capacity` 为 0（猎物拿在手上，收取即进背包）；自动诱捕笼（id 5）`Prey_Capacity = 8`，带储存格，手上的猎物收取后先进储存格。
- 陷阱全量表 `TrapManager._placedTraps`（`Dictionary<long, PlacedTrap>`，dump.cs:445780）。`PlacedTrap`（445453）：`InstanceId`、`SlotNodeName`、`HasPrey`。
- HUD 状态 `TrapManager.GetTrapHudStatus(trap)`（446070，反汇编）：`HasPrey` 时，自动诱捕笼 → 3「已停工」，其余 → 1「待收取」；无猎物时，诱捕笼储存格有存货 → 1，否则有饵 → 0「布防中」、无饵 → 2「未布饵」。
- 「有猎物」在本 mod 里 ≡ HUD 状态 1 或 3，即前端标金点的条目（`CoreUI1.html:10071`），也就是栏上红色角标 `.trap-toggle-badge`（`:8933`）出现的原因。
- 栏的模板 `CoreUI1.html:8924-8954`：`.trap-panel`（`v-if`）> `.trap-toggle-row` > 图标 / 标题 / 角标（`v-if`）/ 箭头 `.trap-toggle-chevron`。

### 3.2 楼层与换层
- 楼层 = 地图 id：一楼 1、地下室 101、二楼 102，三者同属家的楼层组。全部 40 个陷阱槽都在这三层上。
- **换层由原版负责**：`ActionManager.Update`（374833，反汇编）在每个动作出队前调 `TryRecalibrateCrossFloorOnDequeue`（374773，反汇编）。它按目标 id 依次查角色实体 → 掉落物 → 陷阱（`TrapManager.GetTrapById` → `ConfigManager.GetTrapSlotFloorByName`），目标层 ≠ 主角当前层时用 `FloorRouteHelper.GetRoute(当前层, 目标层)` 在队首插入换层动作（动作 54）。每个请求出队时都按主角**当时**所在的层规划路线，一批里混着多个楼层、顺序任意都走得通。

### 3.3 原版收取链路
- 手动：点 HUD 条目 → `TrapManager.OnNormalClickTrap`（445904）在有猎物时于陷阱处弹交互按钮 → 点它 → `TrapManager.OnStartPickupTrapPrey(trapId)`（445862）：校验手上有猎物，发通知 `CrossFloorPlanActionRequest`（13002，动作 1802「拾取猎物」，不耗精力）。
- 面板「全部取出」→ `TrapManager.OnStartTakeStoredPrey(trapId, -1)`（445998）：把取货请求 -1 压进 `_pendingPreyTakeRequests[trapId]`，然后同样发 13002。
- 两个都是私有实例方法，interop 下可直接调。
- 到位后动作 1802 结算 → `TrapManager.OnPickupTrapPrey(trapId)`（445865，反汇编），三选一：
  - 该陷阱有待处理的取货请求 → 出队一个，调 `TakeAllFromStore(trap)`，随即返回；
  - 无请求、诱捕笼、手上有猎物 → 猎物放进储存格，陷阱恢复捕获；储存格已满则落入下一分支；
  - 无请求、其余情况 → 猎物结算进背包；装不下则保留猎物并弹陷阱面板提示。
- 结论：普通陷阱一次到访收干净；自动诱捕笼「已停工」时一次到访只把手上的猎物挪进储存格（原版行为，本 mod 不改）。

### 3.4 动作队列
- 主角的 `ActionCacheComponent` 是追加模式（`DoActionCache`，375359，反汇编）。巡园 `PlantChoreBatchManager.OnBatchRequest`（435270）就是循环连发 N 个请求，全部留在队列里依次执行。
- `ActionManager.AddAgentAction`（374758，反汇编）的去重只发生在同一个动作列表内；每次 `DoActionCache` 生成一个新列表，连发的多个请求互不吞并。
- 已入队检查 `ActionManager.HasActionInQueue(agentId, actionId, targetId)`（374851）。

### 3.5 页面与通道
- 陷阱栏所在页 = `UI/CoreUI1/CoreUI1.html`，page id `CoreUI1`（灾后 HUD）；Root 用 page id 作 iframe 的 id（`Root.html:493`）。
- 「巡园」按钮模板 `CoreUI1.html:8882-8896`：`span.mature-patrol-btn.has-entry-tip[data-interactive]`，`@click.stop`，内含 16×16 SVG 与悬停气泡 `.entry-tip.tip-below > .entry-tip-title`。样式 `.mature-patrol-btn`（6866-6885）与 `.entry-tip`（5370-5405）都是页面全局类，可直接复用；官方在栏展开时隐藏气泡（`:8893`）。
- 两栏都是内容撑宽的 `inline-flex`（`.mature-toggle-row` 6820、`.trap-toggle-row` 7093），陷阱栏只是内容少才短。
- 点击穿透：选择器含 `[data-interactive]`（`webui-core.js:126`），`MutationObserver` 防抖重报。
- JS → C#：`window.parent.postMessage({type, data, sourcePageId:'CoreUI1'})` → `Root.html` 无条件中继为 `${typeId}\x1E${pageId}\x1E${type}\x1E${json}` 并调 `window.vuplex.postMessage`（`Root.html:264-266`、`:428-436`）→ 原生 `IWebView.MessageEmitted` → 游戏分发给 `WebUIVm.HandleCallback(string messageType, string jsonData)`（257460）。C# → JS：`ReduxUISystem.Instance.GetWebUILayer().canvasWebViewPrefab.WebView.ExecuteJavaScript` 进 `#CoreUI1` 的 `contentWindow`（`PreDisasterLoot/.../Injector.cs` 同款）。

## 4. 方案取舍

### 4.1 走路方式
| 方案 | 取舍 | 结论 |
|---|---|---|
| A. 逐个发原版收取请求，交给游戏动作队列 | 与巡园同一机制；走路、换层、结算全是原版；不写任何游戏字段 | **选** |
| B. 直接调 `OnPickupTrapPrey` 结算，不走路 | 最快，但作者明确要角色走过去 | 弃（作者定） |
| C. 自己往 `ActionManager` 塞动作列表 | 要自己算路线、拼参数，还绕开了 `TrapManager` 的登记 | 弃 |

### 4.2 跨楼层
原版出队校正（§3.2）已经覆盖，本 mod 不加补丁、不做任何楼层可达性判断、不排访问顺序（按陷阱表的枚举顺序发）。

审阅时否决的做法：给 `BattleLogicWorld.DispatchPlanAction` 挂 prefix 预先固化换层路线。出队校正会跳过已成形的换层动作，主角中途换了层之后固化的路线就是错的。

### 4.3 自动诱捕笼的第二步（作者定：不做）
要一次到访连存货一起收进背包，得给 `OnPickupTrapPrey` 挂 postfix 并记录「哪些陷阱是本 mod 发起的」。v1.2 做过，作者否决：这些状态会跨存档残留、会多出一套兜底分支，而解决不了什么问题。现在保持原版行为。

### 4.4 JS → C# 的桥
| 方案 | 取舍 | 结论 |
|---|---|---|
| A. 订阅 WebView 的 `MessageEmitted` | 纯事件订阅，零 Harmony，不与任何 mod 共用挂点（CabinetEverywhere / CodexHint 订阅 `ConsoleMessageLogged` 同款） | **选** |
| B. Harmony prefix 挂 `WebUIVm.HandleCallback` | 该挂点已被 PreDisasterSpeed 占用；叠加第二层补丁后，运行时在首次加载 `WebUIVm` 派生类型时崩溃（`coreclr!ClassLoader::PropagateCovariantReturnMethodImplSlots` 空指针；2026-11-28 实机 10 份转储：谁先加载谁崩，CraftQueue、CabinetEverywhere 都中过） | 弃（试装版实锤） |
| C. 轮询页面的请求变量（PreDisasterLoot v1.2 做法） | 点击触发却要常驻轮询，有延迟 | 不需要 |

## 5. 执行算法

```
点击（入队，下一帧在 MonoBehaviour.Update 里执行）
  world = BattleLogicWorld.Instance；tm = world._TrapManager；act = world._ActionManager
  heroId = world._AgentManager.GetLeadingRole().InstanceId
  todo = tm._placedTraps 里 HUD 状态 ∈ {1, 3} 且 !act.HasActionInQueue(heroId, 1802, t.InstanceId) 的陷阱
  foreach t in todo：
      t.HasPrey → tm.OnStartPickupTrapPrey(t.InstanceId)
      否则      → tm.OnStartTakeStoredPrey(t.InstanceId, -1)
```

- 发完即结束，mod 不再参与。之后的走路、换层、结算、被打断，全是游戏自己的事。
- `HasActionInQueue` 是原版自带的查询，巡园也用：收取途中再点，已经在队列里的陷阱不重复发。
- 背包装不下：沿用原版，猎物留在陷阱，下次点击会再试。
- 没有 try/catch、没有判空、没有状态记录（作者定）。`Debug.Verbose` 打开时每发一个请求打一行日志。

## 6. UI 与交互

全部元素注入 CoreUI1 iframe 内。按钮与提示复用官方类（`mature-patrol-btn has-entry-tip`、`entry-tip tip-below`），不新增样式语言、不加动画。

```
[图标] 家中陷阱 [角标] (爪印) [箭头] ·········································
└────────────────── 与上方「家中植物」栏等宽 ──────────────────────────┘
```

- **按钮**：`span.tp-btn.mature-patrol-btn.has-entry-tip[data-interactive]`，插在 `.trap-toggle-row` 内、箭头之前。内含 16×16 自绘 SVG（爪印，`fill="currentColor"`，画法同喷水壶），`aria-label="一键拾取"`。
- **悬停提示**：`.entry-tip.tip-below > .entry-tip-title`，文字「一键拾取」，向下展开；栏处于展开态（`.trap-toggle-row.is-expanded`）时隐藏，与喷水壶一致。
- **点击**：`stopPropagation()`（不触发行的展开 / 收起），发 `TP_PICKUP`。
- **置灰**：行内没有 `.trap-toggle-badge`（即没有待收猎物）时加 `.is-idle`（`opacity: 0.45`、`cursor: default`）。纯视觉：点击照常发消息，由 C# 决定有没有事做。
- **栏宽**：`.mature-toggle-row` 存在时，把它的外宽度（`offsetWidth`）扣除陷阱栏自身的左右内边距与边框后写成 `.trap-toggle-row` 的 `min-width`（两栏的官方 CSS 都是内容盒模型，页面没有全局 border-box 重置），不存在时清除；页面被隐藏、宽度读到 0 时不改，保留上一次的值。

## 7. JS ↔ C# 契约与注入

JS → C# 只有一种消息：`window.parent.postMessage({type:'TP_PICKUP', data:{}, sourcePageId:'CoreUI1'}, '*')`。C# → JS 没有消息。

- 桥：`TrapBridge` 订阅 WebView 的 `MessageEmitted`（`IWebView.add_MessageEmitted(EventHandler<EventArgs<string>>)`），按 `\x1E` 切开协议串、只认第 3 段为 `TP_PICKUP`；事件处理器只置一个待处理标志，执行放在 MonoBehaviour 的 `Update()`（主线程、不在 WebView 回调栈内，与 PreDisasterLoot 一致）。桥随 `Injector.Tick` 挂载：按 WebView 原生指针判重，WebView 重建后自动重订。
- page.js 以自己注入的样式节点（`#tpCss`）为「已安装」标记：标记绑在当前文档上，页面重建或原地重载后自然失效。文档还在解析（`readyState` 为 `loading`）或 `<body>` 未出现时直接返回不装。C# 每 2 秒重跑一次安装脚本（page.js 自己判断要不要装）。
- `.trap-panel` 是 `v-if` 渲染的，栏隐藏再出现时整行 DOM 重建；角标也是 `v-if` 节点，出现时会被 Vue 插在箭头之前、即本按钮之后。page.js 用一个 `MutationObserver`（body 子树 childList）在每次变化后做三件事：按钮不在行里就重建并插到箭头之前、按钮不在箭头前就移回去、然后刷新置灰与栏宽。不碰 Vue 实例。
- 移位后调 `core.clickThrough.syncNowAfterReflow()`，让按钮立刻可点。

## 8. 工程结构与配置

新仓 `E:\Game\Mod\survivallog-mods\TrapPickup\`，骨架以 PreDisasterLoot 仓为底本复制改名。

| 文件 | 职责 |
|---|---|
| `SurvivalLog.TrapPickup/TrapPickupPlugin.cs` | `BepInPlugin`；cfg；`Enabled` 为真时挂 ticker（每帧取请求，每 2 秒重装 page.js）；`WelcomeTip.Install(Log)` |
| `TrapBridge.cs` | 订阅 `MessageEmitted`，只认 `TP_PICKUP`，置标志 |
| `TrapPickupEngine.cs` | §5：筛选与派发 |
| `Injector.cs` | 取 WebView、挂桥、安装 page.js |
| `page.js`（EmbeddedResource） | §6 / §7 |
| `modcenter.json` | mcSpec 2，`groups: []`，仅启停 |
| `DESIGN.md` / `CHANGELOG.md` / `VERIFY.md`；仓根 `README.md` / `ReleaseREADME.md` / `release.ps1` / `LICENSE` / `.gitignore` / `ModShared/` | 套件惯例件 |

- 标识：`Guid = com.local.survivallog.trappickup`，`Name = TrapPickup`，中文名「陷阱一键拾取」；版本号由作者定义（csproj 与 Plugin 常量同字面）。
- cfg：`General.Enabled`（默认 true；关闭 = 不装补丁、不注入，重启级）、`Debug.Verbose`（默认 false）。
- 行数上限按作者全局约定：单个文件 ≤ 500 行，辅助文件 ≤ 300 行。不写测试夹具。
- 首版只走独立仓 `release.ps1`，不做套件登记。建远程仓、commit、发版均等作者指示。

## 9. 验证

1. 构建：`E:/Game/Mod/survivallog-mods/sdk/dotnet/dotnet.exe build <工程目录> -c Release`，判退出码（禁管道）。
2. 部署：游戏关闭时把 dll 拷到 `<游戏>\BepInEx\plugins\`；`powershell Start-Process 'steam://rungameid/4164790'` 启动。
3. 实机清单见仓内 `VERIFY.md`（作者执行）。

## 10. 实机校准点（dump 无方法体，须实机确认）

| 编号 | 待确认 | 若不成立的处理 |
|---|---|---|
| C1 | 正常对局里主角动作队列是追加模式：连发的多个 1802 请求全部保留并依次执行 | 改为串行：完成一个再发下一个 |
| C2 | 多层批次每一步都正确换层 | 上报作者，不自行加补丁 |
| C3 | 主角睡觉时点击：请求入队后的表现可接受 | 加守卫：`BattleLogicWorld.IsLeadingRoleSleeping()`（391562）为真时不派发 |

## 11. 风险与降级

| 风险 | 处置 |
|---|---|
| 游戏更新改了 `.trap-toggle-row` 结构 | 找不到挂载点则按钮不出现 |
| 游戏更新改了 Root 中继协议或 vuplex 事件 | 订阅挂不上或协议串对不上时 BepInEx 在日志里报错，按钮点了没反应；不包 try/catch |
| 原版 VM 收到未知 messageType | PreDisasterSpeed / PreDisasterLoot 的自定义 type 生产在役，官方丢弃未绑定事件 |
| 页面重建导致按钮丢失 | MutationObserver 重挂（§7） |

## 12. 依赖清单（登记套件时写入 moddeps.json）

Harmony：无。不挂任何补丁，不登记 moddeps.json。

WebView：
- `Vuplex.WebView.IWebView.add_MessageEmitted(EventHandler<EventArgs<string>>)`；订阅写法同 CabinetEverywhere `RailUi.HookConsole`（`DelegateSupport.ConvertDelegate`，托管侧用 `Action<Il2CppSystem.Object, T>`）
- `Root.html` 消息中继：`buildProtocol` + `window.vuplex.postMessage`

存在性核对：
- `BattleLogicWorld`：`_TrapManager`、`_AgentManager`、`_ActionManager`
- `TrapManager`：`_placedTraps`、`GetTrapHudStatus`、`OnStartPickupTrapPrey`、`OnStartTakeStoredPrey`
- `PlacedTrap`：`InstanceId`、`SlotNodeName`、`HasPrey`
- `AgentManager.GetLeadingRole`
- `ActionManager.HasActionInQueue(long, int, long)`
- 换层依据（只读、不改）：`ActionManager.TryRecalibrateCrossFloorOnDequeue`、`FloorRouteHelper.GetRoute`
- WebUI：CoreUI1 页 `.trap-toggle-row`、`.trap-toggle-badge`、`.trap-toggle-chevron`、`.mature-toggle-row`、`.mature-patrol-btn`、`.entry-tip`

---

## 附录 A 决策记录（2026-11-28）

| 议题 | 结论 |
|---|---|
| 归属 | 新建独立 mod `TrapPickup` |
| 入口 | 「家中陷阱」栏内的图标按钮（省空间）；不做快捷键 |
| 栏体 | 延长到与「家中植物」栏等宽 |
| 行为 | 点击后角色自动走到每个有猎物的陷阱处收取 |
| 范围 | 不限楼层：一楼 / 地下室 / 二楼全部在一键拾取范围内（换层由原版出队校正完成，不加补丁） |
| 精简 | 越简单越好：不做「主角在哪」的判断，不做提示条，不做补取，不做兜底和异常处理，不做状态记录；按钮只负责触发收取，发完就结束 |
