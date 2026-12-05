# 陷阱一键拾取 TrapPickup（Survival Log MOD）

> 作者 Night · 抖音 166660371 · 免费分享 · 不改存档 / 不改游戏文件
> 版本以本仓 csproj 为准；适配游戏版本以仓库兼容说明为准。

## 一、这是干什么的

家里的陷阱抓到猎物后，要逐个点「家中陷阱」条目、再点陷阱处弹出的「拾取猎物」，角色才走过去收。本 mod 在「家中陷阱」栏加一个爪印按钮「一键拾取」，点一下，角色自动走到每个有猎物的陷阱处收完，一楼、地下室、二楼都会去。

## 二、功能清单

- 「家中陷阱」栏内、箭头左侧出现爪印按钮，外观与「巡园」的喷水壶按钮同款，鼠标悬停显示「一键拾取」
- 点击后角色依次走到每个有猎物的陷阱（栏上带金点的「待收取」「已停工」）收取，先近后远，收完所在楼层再换层
- 每个陷阱发一次游戏原有的收取请求，走过去之后怎么收、装不装得下，都是游戏自己的规则
- 收取途中再点：已在队列里的陷阱不重复派发，新出现的猎物追加到队尾
- 没有待收猎物时按钮置灰
- 「家中陷阱」栏拉到与上方「家中植物」栏等宽

## 三、安全与还原

- 不改存档 / 不改游戏文件 / 删 dll 即还原
- 工作方式：只调用游戏自己的收取请求与取出接口——不修改任何游戏文件，也不写存档字段
- 走路、换层、收取结算都是游戏原有流程；猎物进不了背包时留在陷阱里，游戏原有的提示照常出现
- 手动点陷阱收取的流程与未装 mod 时一致
- 关闭总开关（General.Enabled）后，下次启动游戏起按钮消失、不再派发；署名气泡是套件内置行为，不受该开关控制

## 四、安装与卸载

**前置**：Steam 正版《生存日志》（AppID 4164790）+ BepInEx 6（IL2CPP）注入链（套件基座）。
- 把 `SurvivalLog.TrapPickup.dll` 放进 `<游戏目录>\BepInEx\plugins\`，重启游戏。

**卸载** = 删掉该 dll，存档不受影响。游戏更新后失效属正常，等适配新版即可；本 mod 不改任何游戏文件。

## 五、配置说明

配置文件：`BepInEx\config\com.local.survivallog.trappickup.cfg`。总开关为重启级；也可以在「MOD 管理中心」的「陷阱一键拾取」页启停。用记事本可改。

| 节.键 | 默认 | 说明（人话） |
|---|---|---|
| General.Enabled | true | 总开关（关闭=不注入不派发；重启生效）。 |
| Debug.Verbose | false | 派发明细日志（排查问题用，平时保持关闭）。 |

## 六、English

**Trap Pickup** — Adds a one-click paw button to the "Home Traps" bar that sends your character to every trap that has prey, on every floor, and collects it.

**Features**
- A paw-print button appears inside the "Home Traps" bar (same amber capsule style as the official "Patrol" button); hover shows its name
- One click and the character walks to each trap that has prey (the gold-dot "Ready" / "Halted" entries)
- Each trap gets the game's own pickup request; what happens on arrival follows the game's rules
- Clicking again while a run is in progress only adds traps that are not queued yet
- The button is dimmed while there is nothing to collect
- The "Home Traps" bar is stretched to the width of the "Home Plants" bar above it

**Requirements / Install / Uninstall**
Survival Log (Steam AppID 4164790) + BepInEx 6 IL2CPP. Drop `SurvivalLog.TrapPickup.dll` into `BepInEx\plugins\` and restart the game. Uninstall = delete the DLL; saves are not affected.

**Configuration**
Config file: `BepInEx\config\com.local.survivallog.trappickup.cfg`. Master switch (takes effect on the next launch) and a verbose logging toggle.

**Credits**
By Night (Douyin 166660371). Free for personal use. Do NOT re-upload or redistribute anywhere without permission.
