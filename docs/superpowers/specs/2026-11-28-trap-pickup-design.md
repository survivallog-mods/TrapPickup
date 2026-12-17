# SurvivalLog.TrapPickup — 陷阱一键拾取（设计文档）

日期：2026-11-28 ｜ 状态：已实现并部署，待作者实机核对（`VERIFY.md`） ｜ 目标版本：首发版 `1.0.0`

依据：gamekb `2026-11-19_new`（dump.cs 行号、反汇编二进制）、`2026-11-12_26615062`（tables）、本机 `StreamingAssets\WebUI\UI\CoreUI1\CoreUI1.html`（2026-11-22 版）与 `webui-core.js`。

版本基线：本机游戏是 build 26943964（2026-11-26，interop 已重生），比 gamekb 快照新。本文用到的关键函数已在本机二进制上逐指令复核，与 11-19 快照一致；用到的成员名与参数名在本机 interop 里都在。表数据基线仍是 11-12。

修订记录：
- v1.1：builder 审阅后删除跨楼层补丁——原版出队时自带换层校正（§3.2）。
- v1.2：作者要求精简。删掉「主角不在家」的判定与提示、就近路线、提示条、C# → JS 的状态推送。
- v1.3：作者要求再精简。删掉自动诱捕笼的补取（标记集合 + 挂在原版拾取流程上的补丁），删掉全部 try/catch 兜底和求值保护，删掉访问顺序排序。点击时把请求发出去就结束。
- v1.4：桥不再挂 Harmony 补丁，改订阅 WebView 的 `MessageEmitted`（§4.4、§7、§12）。`WebUIVm.HandleCallback` 已被 PreDisasterSpeed 占用，叠加补丁会导致启动闪退。
- v1.5：作者要求按距离远近派发（2026-12-05）。派发顺序改为「换层代价 → 层内最近邻」，与原版巡园 `PlantChoreBatchManager.OrderByRoute` 同算法（§3.6、§4.2、§5）。
- v1.6：修正诱捕笼派发（2026-12-05，作者缺陷单）。诱捕笼（`Prey_Capacity > 0`）改发 `OnStartTakeStoredPrey(-1)`，单个请求一次取空，不派两个事件；§3.3 按 `2026-12-05_27111138` 重核，纠正旧描述。
- v1.7：适配游戏更新（2026-12-17，build 27468613）。`GetTrapHudStatus` 由 static 改为实例方法，按 `tm.GetTrapHudStatus(t)` 调用（旧写法运行时 `MissingMethodException`，点击无反应）；新增状态 4「宠物收取中」不在收取范围（§3.1）。

决策来源说明：带「作者定」的条目出自 2026-11-28 的对话（附录 A）。

---

## 1. 意图与动机

家里各楼层散布着陷阱，有了猎物要逐个处理：点「家中陷阱」条目 → 陷阱处弹出「拾取猎物」→ 再点 → 角色走过去收取。N 个陷阱要点 2N 次。

本 mod 在「家中陷阱」栏加一个图标按钮「一键拾取」：点一下，角色自动依次走到每个有猎物的陷阱处收取，一楼 / 地下室 / 二楼都会去。栏体拉宽到与「家中植物」栏等宽。

只做编排：全程调用游戏自己的收取请求，走路、换层、结算都由游戏动作队列完成；不写存档字段，删掉 dll 即完全还原。

## 2. 目标 / 非目标 / 反目标

**目标**
- 「家中陷阱」栏内出现与「巡园」喷水壶同款的图标按钮，悬停提示「一键拾取」；栏体与「家中植物」栏等宽。
- 点击后角色自动依次前往每个有猎物的陷阱（HUD 上带金点的「待收取」「已停工」），各楼层都去；先近后远，同层收完再换层。

**非目标**
- 不做快捷键、不自动补饵、不拆除 / 搬运陷阱、不改陷阱的捕获逻辑。
- 不做任何「主角在哪」的判断：陷阱栏在家以外不显示，按钮也就不存在（作者定）。
- 不做提示条、不做进度显示。
- 不做任何兜底、异常处理或状态记录：点击时把请求发出去就结束，途中被打断就被打断（作者定）。
- 自动诱捕笼不做两步补取：靠单个「全部取出」请求一次取空（v1.6，§4.3）。
- 背包放不下时不替玩家处理。

**反目标（做成了也算失败）**
- 猎物丢失或复制。
- 写存档结构、改配置表；改变原版手动收取的表现。
- 注入失败导致游戏 UI 崩溃 / 黑屏。

## 3. 事实依据（已核实）

### 3.1 陷阱与 HUD
- 陷阱表 `Config_Trap` 共 5 种（表数据 11-12）：简易捕鼠夹、活捉笼、简易捕鸟网、铁制捕兽夹的 `Prey_Capacity` 为 0（猎物拿在手上，收取即进背包）；自动诱捕笼（id 5）`Prey_Capacity = 8`，带储存格，手上的猎物收取后先进储存格。
- 陷阱全量表 `TrapManager._placedTraps`（`Dictionary<long, PlacedTrap>`，dump.cs:445780）。`PlacedTrap`（445453）：`InstanceId`、`SlotNodeName`、`HasPrey`。
- HUD 状态 `TrapManager.GetTrapHudStatus(trap)`（446070，反汇编）：`HasPrey` 时，自动诱捕笼 → 3「已停工」，其余 → 1「待收取」；无猎物时，诱捕笼储存格有存货 → 1，否则有饵 → 0「布防中」、无饵 → 2「未布饵」。v1.7 按 `2026-12-17_27442676` 重核（0x3618480）：改为实例方法，0–3 判定不变，仅新增 `HasPrey` 且陷阱 id 在 `_petPreyClaims` 中 → 4「宠物收取中」；官方前端 `isTrapUrgent = status === 1 || status === 3`，金点与红色角标都不含 4，筛选条件不变。
- 「有猎物」在本 mod 里 ≡ HUD 状态 1 或 3，即前端标金点的条目（`CoreUI1.html:10071`），也就是栏上红色角标 `.trap-toggle-badge`（`:8933`）出现的原因。
- 栏的模板 `CoreUI1.html:8924-8954`：`.trap-panel`（`v-if`）> `.trap-toggle-row` > 图标 / 标题 / 角标（`v-if`）/ 箭头 `.trap-toggle-chevron`。

### 3.2 楼层与换层
- 楼层 = 地图 id：一楼 1、地下室 101、二楼 102，三者同属家的楼层组。全部 40 个陷阱槽都在这三层上。
- **换层由原版负责**：`ActionManager.Update`（374833，反汇编）在每个动作出队前调 `TryRecalibrateCrossFloorOnDequeue`（374773，反汇编）。它按目标 id 依次查角色实体 → 掉落物 → 陷阱（`TrapManager.GetTrapById` → `ConfigManager.GetTrapSlotFloorByName`），目标层 ≠ 主角当前层时用 `FloorRouteHelper.GetRoute(当前层, 目标层)` 在队首插入换层动作（动作 54）。每个请求出队时都按主角**当时**所在的层规划路线，一批里混着多个楼层、顺序任意都走得通。

### 3.3 原版收取链路（v1.6 按 gamekb `2026-12-05_27111138` 重核，RVA 为该快照；旧描述与二进制不符处已纠正）
- 手动：点陷阱 → `TrapManager.OnNormalClickTrap`（0x29327D0）：无猎物时在陷阱处弹交互按钮；有猎物时直接开陷阱面板（通知 0xfa6）。
- `TrapManager.OnStartPickupTrapPrey(trapId)`（0x2935900）：校验手上有猎物，发通知 `CrossFloorPlanActionRequest`（13002，动作 1802「拾取猎物」，不耗精力，`targetFloorId = 0`）。
- `TrapManager.OnStartTakeStoredPrey(trapId, -1)`（0x2935AB0）：储存格有存货**或**手上有猎物才派发；把取货请求 -1 压进 `_pendingPreyTakeRequests[trapId]`，然后同样发 13002。
- 两个都是私有实例方法，interop 下可直接调。
- 到位后动作 1802 结算 → `TrapManager.OnPickupTrapPrey(trapId)`（0x2932B40）：
  - 有待处理请求 → 出队一个：`-1` → `TakeAllFromStore(trap)`；`-2` → 诱捕笼先把手上猎物挪进储存格，再开储存面板。随即返回；
  - 无请求且手上有猎物 → 猎物直接进背包（`ItemManager.TryAddItemToBag`），**不分陷阱类型**；装不下则保留猎物并提示；
  - 其余 → 不做任何事。
- `TakeAllFromStore(trap)`（0x293A7B0）：储存格全部搬进背包；**全部成功且陷阱手上仍有猎物 → `PickupCagePrey`（0x2938280）顺手把手上的也收进背包**，陷阱恢复捕获；有失败则弹「背包已满」提示（`Text_TrapManager_1`），手上猎物保留。
- 结论：普通陷阱发 `OnStartPickupTrapPrey` 一次收干净；诱捕笼若也发 `OnStartPickupTrapPrey`，到位只收手上那只、储存格存货不动（v1.0.0 缺陷）；发 `OnStartTakeStoredPrey(-1)` 则一次到访取空。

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

### 3.6 派发顺序（2026-12-05，gamekb `2026-12-05_27111138` 反汇编，RVA 均为该快照）
- **请求即入队**：`OnStartPickupTrapPrey`（0x2935900）发 13002，参数 `targetFloorId = 0`、动作 1802、`targetPos = ConfigManager.GetBuildingPositionAndRotation(SlotNodeName).Item1`；`BattleLogicWorld.DispatchPlanAction`（0x31B47B0）同步 `DoActionCache` 追加一个动作列表。连发时队列顺序 = 发送顺序。
- **换层在出队时补**：`ActionManager.TryRecalibrateCrossFloorOnDequeue`（0x30D2CE0）按主角当时的层调 `FloorRouteHelper.GetRoute`（0x274F410），把动作 54 插到队首。`GetRoute`：两端同组且都不是 hub → `[hub, dst]`，否则 `[dst]`；hub = 组内 `EntryNodeName` 为空的图（`GetFloorGroupHub` 0x300CAA0），家中即一楼。所以地下室 ↔ 二楼 2 步，其余跨层 1 步。
- **原版先例**：巡园批次 `PlantChoreBatchManager.Scan`（0x283CBB0）末尾调 `OrderByRoute(heroFloor, heroPos, pending, output)`（0x283C590）——楼层按 `FloorCost(heroFloor, f)` 升序、平手按楼层 id；层内从 `heroPos` 起做 XZ 最近邻。`FloorCost`（0x283B9A0）：同层或任一非正 → 0；`GetRoute` 为空 → 99；否则步数。
- **取数**：主角位置 `AgentTools.GetAgentComponent<TransformComponent>(主角).Position`（巡园同款）；主角层 `AgentManager.GetAgentFloor(heroId)`（0x3126740）；陷阱层 `ConfigManager.GetTrapSlotFloorByName`（0x30122D0，出队校正用的就是它）。均为 interop 公开成员（Mono.Cecil 核对）。

## 4. 方案取舍

### 4.1 走路方式
| 方案 | 取舍 | 结论 |
|---|---|---|
| A. 逐个发原版收取请求，交给游戏动作队列 | 与巡园同一机制；走路、换层、结算全是原版；不写任何游戏字段 | **选** |
| B. 直接调 `OnPickupTrapPrey` 结算，不走路 | 最快，但作者明确要角色走过去 | 弃（作者定） |
| C. 自己往 `ActionManager` 塞动作列表 | 要自己算路线、拼参数，还绕开了 `TrapManager` 的登记 | 弃 |

### 4.2 跨楼层
原版出队校正（§3.2）已经覆盖，本 mod 不加补丁、不做任何楼层可达性判断。派发顺序按原版巡园同款规则排：换层代价 → 层内最近邻（§3.6、§5）；v1.5 之前是按陷阱表的枚举顺序发。

审阅时否决的做法：给 `BattleLogicWorld.DispatchPlanAction` 挂 prefix 预先固化换层路线。出队校正会跳过已成形的换层动作，主角中途换了层之后固化的路线就是错的。

### 4.3 自动诱捕笼一次取空（v1.6）
不需要第二步，也不需要补丁：诱捕笼直接发原版「全部取出」`OnStartTakeStoredPrey(trapId, -1)`，到位后 `TakeAllFromStore` 自带「清空储存格 + 顺手收走手上猎物」（§3.3）。判定用 `Config_Trap.Prey_Capacity > 0`。普通陷阱仍发 `OnStartPickupTrapPrey`，不改用「全部取出」：`TakeAllFromStore` 开头对 `GetTrapStoreItems` 的结果判空即抛异常，不对无储存格的陷阱冒险。

v1.2 的做法（给 `OnPickupTrapPrey` 挂 postfix 并记录「哪些陷阱是本 mod 发起的」）仍否决：这些状态会跨存档残留、会多出一套兜底分支。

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
  hero = world._AgentManager.GetLeadingRole()；heroId = hero.InstanceId；cfg = ConfigManager.Instance
  todo = tm._placedTraps 里 HUD 状态 ∈ {1, 3} 且 !act.HasActionInQueue(heroId, 1802, t.InstanceId) 的陷阱，
         每个带上 楼层 = cfg.GetTrapSlotFloorByName(t.SlotNodeName)
                      位置 = cfg.GetBuildingPositionAndRotation(t.SlotNodeName).Item1
  foreach t in OrderByRoute(AgentManager.GetAgentFloor(heroId), TransformComponent(hero).Position, todo)：
      t.HasPrey 且 Prey_Capacity ≤ 0 → tm.OnStartPickupTrapPrey(t.InstanceId)
      否则（含所有诱捕笼）        → tm.OnStartTakeStoredPrey(t.InstanceId, -1)

OrderByRoute(heroFloor, heroPos, pending)        // 同原版 PlantChoreBatchManager.OrderByRoute
  floors = pending 里出现过的楼层（去重），按 FloorCost(heroFloor, f) 升序、平手按楼层 id
  cur = heroPos
  foreach f in floors：
      循环取 pending 里楼层 = f、离 cur 的 XZ 距离平方最小者 → 输出、移除、cur = 它的位置
FloorCost(a, b)：a == b 或任一 ≤ 0 → 0；FloorRouteHelper.GetRoute(a, b) 为空 → 99；否则步数
```

- 发完即结束，mod 不再参与。之后的走路、换层、结算、被打断，全是游戏自己的事。
- `HasActionInQueue` 是原版自带的查询，巡园也用：收取途中再点，已经在队列里的陷阱不重复发；新陷阱按点击瞬间主角的位置排，追加到队尾。
- 距离是直线距离，不是寻路距离；别的楼层第一个去哪只能估（与原版巡园一致，从主角当前坐标起算）。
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
- `TrapManager`：`_placedTraps`、`GetTrapHudStatus`（实例方法，v1.7）、`OnStartPickupTrapPrey`、`OnStartTakeStoredPrey`
- `PlacedTrap`：`InstanceId`、`SlotNodeName`、`TrapConfigId`、`HasPrey`
- `ConfigManager`：`GetTrapSlotFloorByName`、`GetBuildingPositionAndRotation`、`Get_Config_Trap`；`Config_Trap.Prey_Capacity`
- `AgentManager.GetLeadingRole`、`GetAgentFloor(long)`
- `AgentTools.GetAgentComponent<T>(BaseAgent)`（`<TransformComponent>`）、`TransformComponent.Position`
- `ActionManager.HasActionInQueue(long, int, long)`
- 换层：`FloorRouteHelper.GetRoute`（排序时算楼层代价，只读）；`ActionManager.TryRecalibrateCrossFloorOnDequeue`（原版出队校正，只读、不改）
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
| 派发顺序（2026-12-05） | 按距离远近：换层代价 → 层内最近邻，原版巡园同算法（作者：「无风险就做」） |
| 诱捕笼一次取空（2026-12-05） | 缺陷单：诱捕笼改发「全部取出」(-1)，单个请求一次取空；不派两个事件、不加补丁 |
