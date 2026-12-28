# Web 与 3D 数据对照

在 3D 工程根目录用 Node.js 运行 `node Tools/Data/CompareData.mjs`。默认读取同目录结构下的 `D:/GG-LF/src/data.js`，也可在命令末尾指定本机可信的 Web 模块路径。工具通过 import 加载模块，会执行模块代码。

使用原 Unity 导出器的字段映射生成候选 C#，落在新的 `Builds/Data-*/GameData.cs`。同目录的 `diff.json` 包含两端散列、引用错误和差异行。只归一化换行符。导出结果不一致、引用无法解析或数据指纹过期时退出码为非零。工具不会改写 Web 文件或正式游戏数据。

## 两次核对的范围

[战地手册](FIELD-GUIDE.md)由本体模拟和游戏内图鉴共用的定义生成。用 `pwsh -File Tools/Parity/Guide.ps1 -Check` 复核完整卡池、前置、发现顺序、变体实例和关卡禁配。未指定 `-Check` 时会重建手册。对照工具只验证定义、关系和导出结果，行为还要通过 Play Mode 和真实命令回放检验。

| 数据 | Web 迁移基线 | 新开 3D 本体 |
| --- | --- | --- |
| 卡 | 40 | 43，含两座制备建筑和镜面碎片 |
| 敌人 | 8 | 16 个原型、6 种类型、176 个单维变体。叛变宿主按来源单位保留身份 |
| 改造 | 6 | 12 件基础改造、4 个结构、2 个标签 |
| 进度 | 10 波表 | 各协议首局 6 波，后续无尽。另有 9 个探索节点和 3 波独立实验关 |

## Web 迁移基线结果

| 检查 | 结果 |
| --- | --- |
| 3D 使用的导出数据 | 4 个协议、40 张卡、8 类敌人、6 种改造、10 波 |
| 协议卡表、卡牌所属协议、前置卡、波次与精英引用 | 0 处失效 |
| 生成文件与 3D 的 GameData.cs | 0 行差异 |
| 归一化 SHA-256 | `c51c068cc20b1e209fbdd405d58246b6d445695b6fe18df4909449c5d689b6af` |

导出范围还包括空间地块、无尽参数、精英安排及仓库等常量。Web 的渲染、JavaScript 运行逻辑及未投影到 C# 的字段不在比较范围。模拟支持与单位、敌人模型的映射由 Unity 测试另行核对。

## 变更流程

先检查差异及引用，再决定是否采用候选文件。若采用，更新 `CampaignRun.DataHash`。即使导出数据未变，修改固定步、随机流或战斗判定等影响重放的逻辑时，发布后也要更新相应的规则编号。旧普通局使用 `Rules`，空间实验室使用 `LabRules`，早期候选本体使用 `FirstFieldRules`，新本体使用 `FrontierRules`。保留原始命令版本对应的 `OriginalRules`。旧规则缺少验证过的迁移路径时，读取程序会保护该模式的文件。已结算的战报不需要重跑战斗。

在隔离副本中执行 `pwsh -File Tools/Parity/Check.ps1 -Web -PlayMode -Full`，检查数据、说明、旧档、战斗结果和长局续读。可用 `node Tools/Parity/Check.mjs frontier Builds/FrontierRun-xxxx` 单独复查一次输出。取值还包括 `legacy`、`space`、`distinct`、`tactics`、`layers` 和对应 `field-1` 的 `first-frontier`、`first-tactics`、`first-layers`。行数排除表头，计算指纹时去除 UTF-8 BOM 与回车，保留行尾换行。详情见[复测方法](CONSISTENCY.md#复测方法)。
