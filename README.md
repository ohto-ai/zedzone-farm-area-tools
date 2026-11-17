# FarmAreaTools（农具范围操作）v0.3.0

ZED ZONE 代码 Mod：把农耕做成星露谷式的**工具 + 鼠标范围**操作。
**不新增任何游戏物品**，农具直接用原版 **铁质柴刀**；也不拦截原版按键。

需要 **ZedModsLoader**（Steam 创意工坊 `3834614258`）。

## 用法

手持对应物品，鼠标指向种植盆区域，按 **R**（默认，可配置）：

| 手持 | 范围动作 | 目标 | 消耗 |
|---|---|---|---|
| **铁质柴刀**（原版物品，视为农具） | 收获 / 拔除枯萎秸秆 | 成熟作物 / 秸秆（Stubble） | 无 |
| 种子（手上这一种） | 播种 | 空盆 | 每盆 1 颗该种子 |
| 含水的容器 | 浇水 | 缺水作物 | 按游戏水量扣除 |
| 堆肥 | 施肥 | 未施肥作物 | 每盆 1 份 |

- **枯萎秸秆**：收获后留下的干枯残株（游戏内 `PotHoverState.Stubble`）会随农具动作一并拔除。
  代码只对 `Stubble` 调用拔除，`Growing`（未成熟）和 `Mature`（待收获）绝不会被误拔。
- 鼠标为中心显示 **1×1–5×5** 方形范围；按 **+ / -**（主键盘或小键盘）调整。
- 方块颜色：绿 = 有可执行目标；黄 = 区域内有盆但当前无目标；红 = 缺少材料；灰 = 鼠标下没有种植盆。
- 区域内的种植盆会描边：绿色 = 将收获的成熟作物；橙色 = 将拔除的枯萎秸秆；青色 = 区域内但当前不处理。
- HUD 会分别显示「可收获 N」与「可拔除秸秆 M」。
- **原版 F 单盆交互完全不受影响**：想手动单盆操作时照常按 F 即可，R 只负责范围动作。
- 手持物识别：武器（柴刀）走武器槽——需要**拔出拿在手上**；种子/含水容器/肥料走道具槽。
  收起武器（切到别的物品/空手）时不会误显示范围。

## 材料

- 优先从背包/手持扣除。
- 不足时自动从附近容器取用（默认半径 10 米）。
- 播种只使用**手上这一种**种子，不会自动换品种；种子耗尽后只从附近容器补同 itemId 的种子。
- 浇水优先手持容器，耗尽后从背包/附近容器找其他含水容器。

## 快捷键配置

配置文件：`BepInEx\config\zedzone.farmareatools.cfg`

```ini
[Range]
## 初始范围 1..5
DefaultSize = 1
## 增大范围（= / +；小键盘 + 始终可用）
IncreaseKey = Equals
## 减小范围（-；小键盘 - 始终可用）
DecreaseKey = Minus

[Hotkeys]
## 范围动作触发键（手持对应物品对着种植盆按下即执行）
ActionKey = R

[Preview]
ShowArea = true
ShowOutlines = true

[Materials]
AutoPullFromContainers = true
ContainerRadius = 10

[Harvest]
## 视为农具的物品名字关键字（手持物品名包含即认定）
HoeItemName = 铁质柴刀
## 可选：按精确 itemId 认定农具；0 = 关闭（按名字匹配）
HoeItemId = 0
```

> 如果 `R` 与你的其它 mod 热键冲突，改 `ActionKey` 即可；在附近容器搜索框打字时 R 会自动静默。

## 构建

```powershell
cd C:\Users\OhtoAi\source\repos\ZedMods
build.cmd -Project FarmAreaTools
```

产物：`FarmAreaTools.dll` + `mod.json` → `游戏目录\Mods\FarmAreaTools\`

## 已知限制

- 代码 mod 不参与联机同步；联机时其他玩家需要安装相同版本。
- 范围操作会立即改变存档状态，建议先备份存档。
- 附近容器补料只扫描 `NearbyStorageLocator` 能识别的容器；地面掉落物暂不自动拾取。
- 拔除只针对秸秆（`Stubble`）状态；未成熟（`Growing`）与成熟待收获（`Mature`）的作物不会被拔除。
- 游戏更新后若 interop 失效，删除 `BepInEx\interop\` 或重跑加载器 `install.cmd`。
