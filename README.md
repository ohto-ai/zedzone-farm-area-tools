# FarmAreaTools（农具范围操作）

ZED ZONE 代码 Mod：把农耕做成星露谷式的**工具 + 鼠标范围**操作。

需要 **ZedModsLoader**（Steam 创意工坊 `3834614258`）。

## 用法

手持对应物品，鼠标指向种植盆区域，按 **F**：

| 手持 | 范围动作 | 目标 | 消耗 |
|---|---|---|---|
| 锄头 | 收获 | 成熟作物 | 无 |
| 种子（手上这一种） | 播种 | 空盆 | 每盆 1 颗该种子 |
| 含水的容器 | 浇水 | 缺水作物 | 按游戏水量扣除 |
| 堆肥 | 施肥 | 未施肥作物 | 每盆 1 份 |

- 鼠标为中心显示 **1×1–5×5** 方形范围；按 **+ / -**（主键盘或小键盘）调整。
- 方块颜色：绿 = 有可执行目标；黄 = 区域内有盆但当前无目标；红 = 缺少材料；灰 = 鼠标下没有种植盆。
- 区域内的种植盆会描边：绿色 = 本次目标；青色 = 区域内但当前不处理。
- 不手持上述物品时，F 的原版行为完全不变。

## 材料

- 优先从背包/手持扣除。
- 不足时自动从附近容器取用（默认半径 10 米）。
- 播种只使用**手上这一种**种子，不会自动换品种；种子耗尽后只从附近容器补同 itemId 的种子。
- 浇水优先手持容器，耗尽后从背包/附近容器找其他含水容器。
- 配置：`BepInEx\config\zedzone.farmareatools.cfg`

```ini
[Range]
## 初始范围 1..5
DefaultSize = 1
## 增大范围（= / +；小键盘 + 始终可用）
IncreaseKey = Equals
## 减小范围（-；小键盘 - 始终可用）
DecreaseKey = Minus

[Preview]
ShowArea = true
ShowOutlines = true

[Materials]
AutoPullFromContainers = true
ContainerRadius = 10

[Harvest]
## 范围收菜必须手持锄头
RequireHoe = true

[Debug]
HoeItemId = 780001
```

## 锄头

新增近战工具「锄头」：

- 手工合成：**木材 ×10 + 废金属 ×5 + 麻绳 ×1**
- 或控制台/修改器：`additem 780001`
- 数据 mod 位置：`Mods\MeleeWeapons\FarmHoe\`（或 `FarmHoe.zedmod`）
- 数据 mod 未加载时，范围收菜不可用；其他三种动作不受影响。

## 构建

```powershell
cd C:\Users\OhtoAi\source\repos\ZedMods
build.cmd -Project FarmAreaTools
```

产物：

- `FarmAreaTools.dll` + `mod.json` → `游戏目录\Mods\FarmAreaTools\`
- `data\MeleeWeapons\FarmHoe\` → `游戏目录\Mods\MeleeWeapons\FarmHoe\`

## 已知限制

- 代码 mod 不参与联机同步；联机时其他玩家需要安装相同版本。
- 范围操作会立即改变存档状态，建议先备份存档。
- 附近容器补料只扫描 `NearbyStorageLocator` 能识别的容器；地面掉落物暂不自动拾取。
- 游戏更新后若 interop 失效，删除 `BepInEx\interop\` 或重跑加载器 `install.cmd`。
