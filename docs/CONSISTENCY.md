# 3D 本体 M0–M5 对照与验收

从[3D 路线图](ROADMAP-3D.md)的本体里程碑和旧设计 §2–3.6、§5.5–5.10 出发，逐项核对玩家能使用的入口、模拟和表现，再把代码中已有的规则补回说明。本文记录验收范围。[本体玩法](CAMPAIGN.md)说明操作和公式，[战地手册](FIELD-GUIDE.md)列出具体对象，[实战记录](PLAYTEST.md)给出测量结果和局限。历史测试使用当时的规则，读档时保留版本。

## 双向补齐

以 `3ae0f5db` 的 3D 版作为空间实验室之前的对照。既有操作、战斗表现和旧档继续保留。文档中的未来设想按[本体里程碑](ROADMAP-3D.md#2-本体里程碑)归类。发生冲突时按下文的版本规则分别处理。

| 范围 | 从规划补入游戏 | 从实际行为补入说明 |
| --- | --- | --- |
| M0–M1 | 一次性导入、设置、只读回放、助手复盘、按实际命中补全技能反馈 | [导入范围和存档格式](SAVES.md)、[技能反馈的触发条件](MODELING-PIPELINE.md#攻击与状态的显示依据)、[战场输入优先级](../README.md#战役操作) |
| M1.5 | 三波实验、门号与边线、双面镜、引力和质量 | [实验装置、关闭条件和七组对照](SPACE-LAB.md)。实验记录和普通协议进度互不影响 |
| M2 | 研发、双谱系制备、拓扑、局外蓝图与多楼排产、嫁接和过载 | [等待、退款、过载与拆件](CAMPAIGN.md#装配与量产)。合法配装与稳定性由图鉴和手册共用同一枚举规则 |
| M3 | 九站探索、手性转化、抗体、查封、残留和失败记忆 | [压力、奖励、撤离与扩散](CAMPAIGN.md#探索残骸与样本)。失守可选择带回物品和推迟结算。战术样本区分无研发首局、撤离和通关 |
| M4 | 观测四态、双向门、单向多入口、投影与镜面弯折、六类敌人 | [负载、出入口与射界](CAMPAIGN.md#观测网络)、[16 个原型和 176 种单维变体](FIELD-GUIDE.md#敌人原型与变体)，标明禁配和出场门槛 |
| M5 | 运行时蒙皮、画质与阴影分档、音效、Windows 升级和交付检查 | [测量硬件与负载](PERFORMANCE.md)、[构建和升级操作](../README.md#windows-快速启动)，区分实机测试与待验收事项 |

## 规划与实现

从左列的游戏入口找到对应行为，点击右列可查看[模拟规则](../Assets/Sim/Canonical)、[战场表现](../Assets/View)、[操作界面](../Assets/Game)或[测试断言](../Assets/Tests)。[Windows 实机脚本](../Tools/Interface)在独立的项目副本中运行。测试中的预置场景只用来检查指定条件，机器人胜负仅统计真实命令。

实际依赖见[工程与验证](../README.md#工程与验证)。模拟程序集没有对表现层、操作界面和测试的引用。Unity 6000.7 中的静态生命周期标记用条件编译隔离。生成战地手册时单独编译全部模拟源码，不加载 UnityEngine。

| 阶段与入口 | 游戏中应当看到的行为 | 实现与核验 |
| --- | --- | --- |
| M0 启动器、选择协议 | 单按钮、Enter、直启、已有窗口、亮度共用本机配置。档案与设置分开 | [启动器](../Tools/Launcher/Launcher.cs)、[亮度](../Assets/View/DisplayBrightness.cs)、[本机偏好](../Assets/View/PresentationOptions.cs)、[独立包验证](../Tools/Launcher/Package.ps1) |
| M0 数据与战局 | 统一固定步、独立随机流、种子与命令次序。Web 基线保持 40 张卡，新本体另加 3 张 | [数据对照](DATA-CHECK.md)、[战斗步进](../Assets/Sim/Canonical/CanonicalSimulation.cs)、[命令与重放](../Assets/Sim/Canonical/CampaignRun.cs)、[卡表测试](../Assets/Tests/FieldGuideTests.cs) |
| M0 首局与恢复 | 1×7、3×7、5×7。悬停或滑过拾取，前置未满足隐藏。三档案各分模式双份轮换、损坏回退与旧格式读取 | [存档规则](SAVES.md)、[读写](../Assets/Game/CampaignSave.cs)、[档案](../Assets/Game/DefenderArchives.cs)、[恢复测试](../Assets/Tests/CampaignSaveTests.cs)、[实机](../Tools/Interface/JourneyCheck.cs) |
| M1 四协议 | 各协议首局六波，此后直接无尽。无尽按行列交替增长到 15×15，增长期间底座先浮起、格面后装配。旧局沿用旧调度 | [首局判定](../Assets/Game/CampaignSave.cs)、[开局](../Assets/Game/GameBootstrap.cs)、[扩图](../Assets/View/BoardExpansion3D.cs)、[跨进程实测](../Tools/Interface/JourneyCheck.cs)、[波次记录](WAVE-REVIEW.md) |
| M1 操作 | [普通单击](CAMPAIGN.md#选中与移动)优先部署，悬停检视，单击固定。固定可移动友军后点空地移动，点另一实体切换检视。框选后下一次点棋盘格优先下达队伍移动指令。召回与再部署、能量、曲率、小地图、暂停菜单 | [指针](../Assets/Game/BattlePointer.cs)、[战局操作](../Assets/Game/CampaignControls.cs)、[队伍落点](../Assets/Sim/Canonical/CampaignRun.cs)、[小地图](../Assets/Game/TacticalHud.cs)、[实机](../Tools/Interface/RailCheck.cs) |
| M1 模型与攻击 | 骨骼挂点、按头出手、短时命中、拦截、光束、叠波、支援、受击、护盾紧贴血条。电磁干涉只改变亮度 | [模型管线](MODELING-PIPELINE.md)、[骨架](../Assets/View/ModelRig3D.cs)、[弹道与命中](../Assets/View/BattleEffects3D.cs)、[波环](../Assets/View/RadiationField2D.cs)、[动作测试](../Assets/Tests/BattleRigTests.cs)、[干涉测试](../Assets/Tests/RadiationFieldTests.cs)、[实机](../Tools/Interface/RailCheck.cs) |
| M1 记录、回放与导入 | 逐波损失、继承、余能和原因可复核。最近结算可只读播放。Web 按档案一次性带回历史，进行中对局只导入摘要 | [战报](../Assets/Sim/Canonical/WaveReport.cs)、[回放](../Assets/Game/Playback.cs)、[导入](../Assets/Sim/Canonical/WebHistory.cs)、[战报测试](../Assets/Tests/WaveReportTests.cs)、[导入测试](../Assets/Tests/FrontierTests.cs)、[实机](../Tools/Interface/FrontierCheck.cs) |
| M1.5 空间实验室 | 5×9 三波。单对边门、双面镜、真实与虚拟阻挡、牵引与质量。实验室有独立存续和记录 | [装置](../Assets/Sim/Canonical/SpatialLab.cs)、[三波编排](../Assets/Sim/Canonical/SpatialScenario.cs)、[操作](../Assets/Game/SpatialControls.cs)、[规则测试](../Assets/Tests/SpatialLabTests.cs)、[实机](../Tools/Interface/SpaceCheck.cs)、[七组对照](SPACE-LAB.md) |
| M2 研发实验室 | 协议理解、混合初步、灰腐试探。无尽刷新纪录才发数据，探索通行条件与提前跳阶段分开。局外按协议预配装与预览基础数值，草稿、保存和免费重置分开 | [进度](../Assets/Sim/Canonical/ResearchLedger.cs)、[预配装](../Assets/Game/BlueprintEditor.cs)、[跨局结算](../Assets/Game/ResearchSession.cs)、[研发测试](../Assets/Tests/ResearchTests.cs)、[实机](../Tools/Interface/FrontierCheck.cs) |
| M2 战场装配 | 12 个基础件、4 个结构、2 个标签。两种建筑并行制备，排队、退款、查封、断电和满仓等待。蓝图与手动装配共用库存。缺件可按完成时间在多座建筑间分配，每笔订单独立记录实付材料。图鉴和手册共用制备物配装表 | [槽位](../Assets/Sim/Canonical/Workshop.cs)、[制备](../Assets/Sim/Canonical/Fabrication.cs)、[排产](../Assets/Sim/Canonical/BlueprintProduction.cs)、[战场操作](../Assets/Game/ResearchDesk.cs)、[订单测试](../Assets/Tests/ResearchTests.cs) |
| M2 稳定与继承 | 多数扣 10、少数扣 35、持平都扣 35。30 即过载，烧灼停在最大生命 10%，敌人仍可击杀。详情栏显示烧灼速度及预计剩余时间。零件、标签和建筑分清继承、掉落与回收条件 | [过载](../Assets/Sim/Canonical/Fabrication.cs)、[锻造](../Assets/Sim/Canonical/EnemyWorkshop.cs)、[残骸继承](../Assets/Sim/Canonical/Exploration.cs)、[状态栏](../Assets/Game/BattleOverlay.cs)、[改造测试](../Assets/Tests/ResearchTests.cs)、[干扰测试](../Assets/Tests/DisruptionTests.cs) |
| M3 九站探索 | 主支线与六个专项节点，3–10 波。预清理、常规和接种有各自压力与上限。查封、拆除、净化、残骸、抗体与重返。提前撤离和失守时可自选素材数量、样本及手性，失守保存后可重进结算。图鉴与手册共用九站出场限制 | [关卡](../Assets/Sim/Canonical/Missions.cs)、[探索](../Assets/Sim/Canonical/Exploration.cs)、[撤离](../Assets/Game/ResearchSession.cs)、[关卡测试](../Assets/Tests/MissionTests.cs)、[九站实战](PLAYTEST.md) |
| M3 灰腐与失败记忆 | 病毒、主动、环境基础进程每秒 10、5、1。新局的根系只减半环境进程，隔离可暂停环境同化。非中性宿主叛变或受控，双锁按四类职能异化。最多三道错齿痕迹。仅活动档案前台计时传播，倒计时独立于副官提示 | [同化](../Assets/Sim/Canonical/Exploration.cs)、[叛变攻击](../Assets/Sim/Canonical/GrayCombat.cs)、[残留](../Assets/Sim/Canonical/ResearchLedger.cs)、[副官](../Assets/Sim/Canonical/Adjutant.cs)、[战场提示](../Assets/Game/FieldNotice.cs)、[标题](../Assets/Game/ProtocolTitle.cs)、[进度测试](../Assets/Tests/FrontierTests.cs) |
| M4 观测网络 | 静默保底，空间管方向与范围，散射管频率或场强，高能管目标数和通道增益。双向配对与单向多进一出，门按编号供电，过载分级关闭，镜面与奇点共用预览几何 | [四态](../Assets/Sim/Canonical/ObserverModes.cs)、[门网](../Assets/Sim/Canonical/GateNetwork.cs)、[镜面](../Assets/Sim/Canonical/FieldGeometry.cs)、[射界](../Assets/Sim/Canonical/FieldSight.cs)、[预览](../Assets/Game/SpacePlanner.cs)、[分边测试](../Assets/Tests/IndependentGateTests.cs)、[调度测试](../Assets/Tests/NetworkOrderTests.cs) |
| M4 敌人 | 6 类、16 原型、每种 11 个单维变体，含禁配与出场条件。叛变宿主另保留来源模型和攻击。轮廓、附加部件与图鉴共用身份 | [原型](../Assets/Sim/Canonical/Threat.cs)、[出场](../Assets/Sim/Canonical/ThreatSchedule.cs)、[攻击](../Assets/Sim/Canonical/ThreatCombat.cs)、[干扰](../Assets/Sim/Canonical/Disruption.cs)、[过门测试](../Assets/Tests/GateEncounterTests.cs)、[外观测试](../Assets/Tests/FrontierRigTests.cs) |
| M5 表现与设置 | Blender 蒙皮模型、实时光影、细节层级、动作分档、三档画质、五个战场音效、音量与静音。守备者呼号和草坪编号显示在本地 | [模型库](../Assets/View/BlenderLibrary.cs)、[蒙皮](../Assets/View/ModelRig3D.cs)、[音效](../Assets/View/BattleAudio.cs)、[画质](../Assets/View/PresentationOptions.cs)、[设置](../Assets/Game/FieldManual.cs)、[性能记录](PERFORMANCE.md) |
| M5 交付 | Windows x64 独立构建，保留上版。千级测试分开记录帧耗、内存、负载和回放，实机脚本通过不计作真人评价 | [启动与验证](../README.md)、[构建](../Tools/Launcher/Build.ps1)、[打包](../Tools/Launcher/Package.ps1)、[升级](../Tools/Launcher/Upgrade.ps1)、[测量](../Tools/Performance/Measure.ps1)、[离线验收页](../Tools/Interface/Review.mjs) |

## 从旧草案追到当前实现

[旧设计](../../../GG-LF-Unity-M0/docs/ROADMAP.md)在 §5.7 汇总了 §5.5 和 §5.6 的玩法。下表按原条目编号列出当前可操作的入口。模拟文件在 [Canonical](../Assets/Sim/Canonical)，界面在 [Game](../Assets/Game)。

| 原条目 | 在游戏中核对 | 代码与复测位置 |
| --- | --- | --- |
| 1 三协议身份 | 打开[协议卡表](FIELD-GUIDE.md#共生协议)，对照共生相邻、方舟供能和观测四态。混沌可以混装 | [槽位](../Assets/Sim/Canonical/Workshop.cs)、[制备](../Assets/Sim/Canonical/Fabrication.cs)、[观测](../Assets/Sim/Canonical/ObserverModes.cs)、[跨协议测试](../Assets/Tests/ProtocolInteractionTests.cs) |
| 2 实验与探索 | 在实验进度看各协议纪录、连续失守和开放条件，再按[节点路线](FIELD-GUIDE.md#探索路线)出发 | [研发](../Assets/Sim/Canonical/ResearchLedger.cs)、[开局](../Assets/Sim/Canonical/CampaignRun.cs)、[任务](../Assets/Sim/Canonical/Missions.cs)、[研发测试](../Assets/Tests/ResearchTests.cs)、[关卡测试](../Assets/Tests/MissionTests.cs) |
| 3 改造、槽位与蓝图 | [装配与量产](CAMPAIGN.md#装配与量产)中从预配装到制备、断电、手动装配和嫁接 | [补件](../Assets/Sim/Canonical/BlueprintProduction.cs)、[生产](../Assets/Sim/Canonical/Fabrication.cs)、[装配](../Assets/Game/ResearchDesk.cs)、[嫁接测试](../Assets/Tests/GraftingTests.cs) |
| 4 稳定性与抗体 | 对照[稳定性](FIELD-GUIDE.md#结构标签和稳定性)和[灰腐化](CAMPAIGN.md#灰腐化)，分看烧灼、同化、左右锁和融合职能 | [稳定](../Assets/Sim/Canonical/Fabrication.cs)、[转化](../Assets/Sim/Canonical/Exploration.cs)、[叛变攻击](../Assets/Sim/Canonical/GrayCombat.cs)、[状态栏](../Assets/Game/BattleOverlay.cs)、[本体测试](../Assets/Tests/FrontierTests.cs) |
| 5 单位改进 | [单位战术](CAMPAIGN.md#协议单位与战术)中核对相邻稳定、藤网、回收、隔离、降稳、技能和七头形态 | [藤网](../Assets/Sim/Canonical/VineNetwork.cs)、[本体战斗](../Assets/Sim/Canonical/FieldCombat.cs)、[基础战斗](../Assets/Sim/Canonical/CanonicalSimulation.cs)、[协议测试](../Assets/Tests/ProtocolInteractionTests.cs)、[动作测试](../Assets/Tests/BattleRigTests.cs) |
| 6 观测重构 | 在[观测节点右栏](../Assets/Game/FacingControls.cs)或[空间调度](CAMPAIGN.md#观测网络)逐边编号，检查供能、引力、通行、镜面与反射后的实际命中 | [门网](../Assets/Sim/Canonical/GateNetwork.cs)、[预览几何](../Assets/Sim/Canonical/FieldGeometry.cs)、[空间原型](../Assets/Sim/Canonical/SpatialLab.cs)、[调度](../Assets/Game/SpacePlanner.cs)、[分边测试](../Assets/Tests/IndependentGateTests.cs)、[交战测试](../Assets/Tests/GateEncounterTests.cs) |
| 7 与 §5.8 敌人矩阵 | 作战图鉴逐项选原型，对照[变体与限制](FIELD-GUIDE.md#敌人原型与变体)和实战预警 | [变体](../Assets/Sim/Canonical/Threat.cs)、[战斗](../Assets/Sim/Canonical/ThreatCombat.cs)、[干扰](../Assets/Sim/Canonical/Disruption.cs)、[灰腐](../Assets/Sim/Canonical/GrayCombat.cs)、[图鉴测试](../Assets/Tests/FieldGuideTests.cs)、[干扰测试](../Assets/Tests/DisruptionTests.cs) |
| 8 数值与验证 | [实战记录](PLAYTEST.md)区分版本、种子、指令规则、逐波战果和归因。新局和历史局分别核对 | [逐波](../Assets/Sim/Canonical/WaveReport.cs)、[机制统计](../Assets/Sim/Canonical/FieldReport.cs)、[战术脚本](../Tools/Headless/Program.cs)、[回归基线](../Tools/Parity/Expected.json) |
| 9 待定项 | 关卡限制、压力、养殖、重访收益及镜面、质量和曲率参数见[玩法手册](CAMPAIGN.md)。装机与启动见[工程说明](../README.md) | [关卡](../Assets/Sim/Canonical/Missions.cs)、[收益](../Assets/Sim/Canonical/ResearchLedger.cs)、[压力](../Assets/Sim/Canonical/Exploration.cs)、[镜面](../Assets/Sim/Canonical/FieldGeometry.cs)、[Windows 构建](../Tools/Launcher/Build.ps1) |
| §5.9–5.10 本体叙事 | 在[战场处理](CAMPAIGN.md#探索残骸与样本)查看污染封锁和病毒继承，重返失守节点核对错齿与手性，切档核对副官记忆，在「研发实验室 → 实验进度」关闭提示，查看[逐波复盘](CAMPAIGN.md#战场阅读与复盘) | [失守记录](../Assets/Sim/Canonical/ResearchLedger.cs)、[副官](../Assets/Sim/Canonical/Adjutant.cs)、[历史战报](../Assets/Sim/Canonical/WaveArchive.cs)、[提示开关](../Assets/Game/ResearchDesk.cs)、[复盘测试](../Assets/Tests/WaveReportTests.cs) |

## 同一需求出现不同版本时

- 玩家给四协议指定的首局六波、后续无限波次优先。旧草案的十波混合战役在本体对应混沌无尽的第十波进度门槛。三波原型、探索关和旧存档各保留原波次。
- 本体采用固定俯角的实时三维模型。可移动单位看实际朝向，武器跟随射向。旧版多方向精灵数量用于历史估算。单层镜像共享敌方生命，投影取反射面的手性和姿态，六镜面、RTS、MOBA 留在扩展规划。
- 本体沿用 §5.7 第 8 项的基础数值。一级结构、二级结构、标签的标准工时为 30、60、45 秒，地形和供电改变实际耗时。1、3、10 为普通、精英、建筑基础质量。2 能量每门每秒，单向出口可由多个入口共用。标记加伤 30%，频域基础降稳 5、阈值眩晕 1 秒。各类例外见[观测网络](CAMPAIGN.md#观测网络)和[图鉴](FIELD-GUIDE.md)。
- §5.7 中关于过载和灰腐的早期例子与详细规则有差别。采用独立的稳定性和同化进程。过载可在模拟战出现，只有探索的非中性宿主会累积同化进程。不会因过载直接转化，也不凭单锁免除过载。新版对失守采用可选择的撤离格，旧局按出发时的规则结算。
- 草案未规定的九站路线、容量与压力曲线采用本轮可复测的数值。测试记录注明固定种子、命令与策略，不能用一套机器人的胜率推断所有玩家的难度。
- 当前版本用《草坪碎片》作游戏名，「基因齿轮」作改造技术名，副官暂名「栖栓 · R07」。副官统一负责战中提示、结算复盘与档案记忆。可以关闭提示，决定由玩家作出。名称仍可由制作方调整。

## 复测方法

在项目根目录使用 PowerShell 7。代码检查需要安装项目指定的 Unity 6000.7.1f1、Windows 构建模块、Node.js 与 .NET Framework。编码实机片段和读取 PNG 需 FFmpeg。普通运行游戏只需完整解压的 Windows 包。

| 指令 | 实际检查 |
| --- | --- |
| `pwsh -File Tools/Parity/Check.ps1` | README 与 docs 的表格列数、分隔行、本地链接和标题锚点、Unity 资源和元数据配对、GUID 唯一性、五个 PCM 文件、图集像素尺寸、迁移表指纹。另编译图集生成器和战地手册生成器，在临时目录或内存中重现结果。 |
| 加 `-Web` | 从相邻 Web 工程重新导出数据，核对旧表及存档测试输入。具体路径见[数据对照](DATA-CHECK.md)。 |
| 加 `-PlayMode` | 在 `Builds/CoreTest-*` 独立副本中运行 Unity 测试。遇到跳过、失败、空套件、漏测或组内用例数与[行为测试表](#unity-行为测试)不符会报错。检查 Test.xml 和 Test.log。 |
| 加 `-FirstField` | 以 `field-1` 读档入口复现首轮候选版的 64 个组合、110 局战术和 449 局本体对局，逐份核对 8 张表。 |
| 加 `-SecondField` | 以 `field-2` 读档入口复现 64 个组合、40 个独立种子、110 局战术与 449 局本体对局。按上一版的 11 份文件核对。 |
| 加 `-ThirdField` | 沿用 1.1.4 的 `field-3` 规则，复核 64 个组合、40 个独立种子、110 局战术、449 局战役与探索和 500 局无尽的 15 份原始表 |
| 加 `-EndlessSweep` | 仅追加四协议的 500 局无尽压力样本，每局做两次回放。检查结果、逐波、漏防和首次边射边推进事件。 |
| 加 `-Full` | 含 `-FirstField`、`-SecondField`、`-ThirdField` 和 `-EndlessSweep`，另跑旧版 60 局、实验室 21 局和 243 次复演、64 个开关组合、五组 101 波续局、40 个不重复种子的音画事件回放、110 局战术对照与 449 局本体对局。核对 [55 份表格的行数与 SHA-256](../Tools/Parity/Expected.json)和[实测报告](PLAYTEST.md)。 |

`-Web -PlayMode -Full` 可同时使用。完整运行到最后应输出 `All selected checks passed.`。普通脚本不会刷新参考值。完整回归会在各组测试前和最后一次复核时比较源码、数据、测试工具和工程配置的摘要。若运行中输入改变，提示变化的文件，防止把不同构建的结果合为一次通过。[存档指令表](SAVES.md#存档指令表)列出 30 个指令编号和各自的参数。检查时按编号比对枚举声明与命令执行分支，避免旧录像被解释成另一种操作。若有预期内的平衡更改，先按种子、波次和命令找出首个分歧，复核战果与重放，再更新对应的参考值和文档。改动发布过的战斗规则时还要维护旧存档和回放版本。

### 1.1.5 复核

按[复核清单](ROADMAP-3D.md#23-本体复核与修正)逐项区分旧行为和当前修正。[装配预览](../Assets/Sim/Canonical/Fabrication.cs)只读计算临时邻接关系，[残骸操作](../Assets/Sim/Canonical/Exploration.cs)先验证编号和格子再扣费，[引力场](../Assets/Sim/Canonical/CanonicalSimulation.cs)合成后再衰减，[频域投影](../Assets/Sim/Canonical/FieldGeometry.cs)按目标的实际命中位置应用免疫。[双份存档](../Assets/Game/CampaignSave.cs)保护已结算的未来版本录像。[触屏](../Assets/Game/CampaignControls.cs)、[小地图](../Assets/Game/GameBootstrap.cs)、[竖向箭头](../Assets/View/SpatialEffects3D.cs)和[跨门连接](../Assets/View/FrontierEffects.cs)作为交互或画面修复共用，不改变历史伤害。

在独立目录按组运行回归，再逐份校验内容指纹与行数。未将并行运行记作一次连续的 `-Full`。两轮 Play Mode（`CoreTest-fd878d8e` 与 `CoreTest-ae6c9e70`）均通过 16 组 670 项，比上版多 39 项。第二轮同时核对 Web 原始数据、两个守备者导入样本、卡牌图集和战地手册。

| 规则 | 分组（与右列依次对应） | 复测目录（均在 Builds 下） | CSV 数 |
| --- | --- | --- | ---: |
| 旧战役 | 60 局 | `WaveRun-770ab86e` | 3 |
| 三波实验室 | 21 局、243 次复演 | `SpatialRun-fd1aed15` | 3 |
| `field-1` | 64 组开关、110 局战术、449 局战役与探索 | `LayerCheck-163ba43c`、`FrontierRun-b440a5dc`、`FrontierRun-741b51c2` | 8 |
| `field-2` | 64 组开关、40 个独立种子、110 局战术、449 局战役与探索 | `LayerCheck-08f85379`、`FrontierRun-8b56fc1a`、`FrontierRun-b88ad581`、`FrontierRun-dc1e383b` | 11 |
| `field-3` | 同上，另有 500 局无尽 | `LayerCheck-5cbce40f`、`FrontierRun-e2ad93ea`、`FrontierRun-9a069455`、`FrontierRun-4755bf20`、`FrontierRun-20c32060` | 15 |
| `field-4` | 同上，使用新规则 | `LayerCheck-b280ce36`、`FrontierRun-210e0be2`、`FrontierRun-da4dfbbb`、`FrontierRun-6129cfd0`、`FrontierRun-ef3700e2` | 15 |

19 组、55 份 CSV 都与参考值一致。另有 `CheckpointRun-2d73eff6` 核对[五组 101 波续局](SAVES.md#无尽压力)。[实测报告](PLAYTEST.md)按 449 局与 110 局两组结果重建，共 559 条记录、1,523 份常规逐波战报，其中 40 局基线重合。固定策略在这些种子下结果相同。残骸重叠、最后一件改造被吞、外推叠加和频域免疫由针对性用例单独验证。

### 1.1.4 整体回归

`pwsh -File Tools/Parity/Check.ps1 -Web -PlayMode -Full` 完整通过。运行期间 369 个源码、数据、工具和工程输入保持不变。Unity 的 `CoreTest-2e114a5a` 通过 [16 组、631 项](#unity-行为测试)。Web 原数据与导出代码的指纹一致，旧守备者档案导入用例通过。14 组基准共 40 份 CSV 的行数和内容指纹均吻合。

| 规则 | 检查了什么 | 复测目录 | 匹配的表 |
| --- | --- | --- | ---: |
| 旧战役 | 60 局、360 份逐波记录、41 次漏防 | `WaveRun-e0670a77` | 3 |
| 空间实验室 | 21 局、243 次复演，含 57,198 条轨迹记录 | `SpatialRun-29205f06` | 3 |
| `field-1` | 64 组开关组合、110 局战术、449 局战役与探索 | `LayerCheck-033b32dd`、`FrontierRun-a97889b0`、`FrontierRun-6f419354` | 8 |
| `field-2` | 64 组开关组合、40 个独立种子、110 局战术、449 局战役与探索 | `LayerCheck-3f622fee`、`FrontierRun-7a7f1bb8`、`FrontierRun-2cb7aadb`、`FrontierRun-953ebe14` | 11 |
| `field-3` | 64 组开关组合、40 个独立种子、110 局战术、449 局战役与探索 | `LayerCheck-50f54f6e`、`FrontierRun-47415e0e`、`FrontierRun-c1fca4bf`、`FrontierRun-491040ec` | 11 |
| `field-3` 无尽压力 | 125 组种子 × 4 个协议，每局做两次重放 | `FrontierRun-a6037fe8` | 4 |

新局中的 110 局战术与 449 局战役和探索合计 559 局。360 局配对探索单独汇总，其余对局保留 1,523 份逐波记录，[实测报告](PLAYTEST.md)与复测数据一致。500 局无尽另有 7,434 份逐波记录，6,507 次漏防，22 名喷吐者首次边射边推进。上述样本采用固定策略，不能直接推算玩家的胜率。另有 `CheckpointRun-ba4d0931` 通过了[五组 101 波快照与续局](SAVES.md#无尽压力)，这五组按步数、快照长度、战报和恢复后的状态核对，不计入 40 份文件。

同版 Windows 测试工程的 318 个资源、源码和包文件与交付输入逐项相同。[千敌三档](PERFORMANCE.md#114-三档画质)记录 7,200 帧，[战役、扩图和密集技能](PERFORMANCE.md#114-战役复测)记录 23,454 帧，[同进程四局无尽](PERFORMANCE.md#114-连续四局)记录 93,716 帧。三种测试分别检查高密度负载、关键操作与跨局耗时，帧率上限和模拟推进方式不同。

### 历史版本回归

1.1.2 的 `-Web -PlayMode -Full` 全部通过。下表记录 25 份参考文件对应的运行目录，行数与内容指纹均一致。`field-2` 核对 559 条对局记录及 1,519 份常规逐波战报。`CheckpointRun-76fdc4f8` 和强化核对后的 `CheckpointRun-6954c320` 均通过[五组无尽续局](SAVES.md#无尽压力)。与 1.1.2 的构建输入逐文件对照，1.1.3 仅调整空间实验室镜头、对应测试和版本号。

| 规则 | 组合与协议 | 战术 | 探索与其他 |
| --- | --- | --- | --- |
| `field-1` | `LayerCheck-e343156c` | `FrontierRun-98042227` | `FrontierRun-44fbae8a` |
| `field-2` | `LayerCheck-15425d27` | `FrontierRun-ad94f72f` | `FrontierRun-bfe2964c`，另以 `FrontierRun-3f9e1064` 验证 40 个不同种子 |
| 旧战役与实验室 | `WaveRun-de547a8b` | — | `SpatialRun-10c20301` |

首轮候选版 `field-1` 的 8 个参考文件取自 `LayerCheck-da6e156d`、`FrontierRun-7af004bd`、`FrontierRun-4970c0e3`。使用 `SampleRules` 从恢复入口创建旧对局，复跑 64 组、559 局和 663 次回放（含 40 局无尽从头重演）。逐步调试时可给 `Tools/Frontier/Check.ps1` 或 `Tools/Parity/Layers.ps1` 单独加 `-FirstField` 或 `-SecondField`，不传这两个选项时采用 `field-3`。组合数据的 `Layers.rules` 和对局的 `research.txt` 均须符合所选版本。

### 1.1.4 的规则差异

固定种子、研发进度和策略，记录每次指令并重放。从首次分歧起，机器人会根据各自的场面继续下令。对比上一版 `field-2` 的 `FrontierRun-bfe2964c` 和 `field-3` 初次调整爆区、空间裂解与牵引后的 `FrontierRun-a713482b`，89 局完整流程中有 3 局记录变化，876 份逐波记录中有 7 份变化，627 条漏防中有 6 条变化。胜负和守住的波数均相同。360 局配对探索有 39 局记录变化，仅一局由胜转败。

为分清原因，各阶段都保留了中间样本，用同一输入逐步对照模拟。以下各次差异可以出现在同一局，不能直接相加。

- **起爆位置与空间裂解子体**。对比旧版和 `FrontierRun-83a2f827`。废齿保管局种子 50 第 12,373 步和深层齿心种子 51 第 7,781 步，高压核心分别在列坐标 4.998 与约 5.990 爆炸。手性污染与地形干扰改用受伤格的范围。配对探索中 14 局首先改变手性污染范围，2 局改变地形干扰，1 局为分岔水渠种子 110 接种时第 4,690 步在门出口起爆。另 4 局为深层齿心的空间裂解子体投影，威力从 65% 改为 25%。
- **胜负改变的探索**。深层齿心种子 103 常规局原先通关，改动后第 10 波失守。在上述对照中，第 14,450 步编号 921 的子体投影对 24 号观测节点的伤害由 5.915 降为 2.275。后续阵形与指令也发生变化。该策略在末站的结果由 10/10 变成 9/10，不能据此推断降低投影威力通常会提高关卡难度。
- **镜像起爆**。加入弱爆炸的 `FrontierRun-e47794b6` 和上个中间样本的四张结果表逐字节相同。另用固定场景对照只有入口、只有出口、两个爆区重叠及只有投影覆盖的目标，见 [GateEncounterTests](../Assets/Tests/GateEncounterTests.cs) 和下方的实机检查。
- **寄生牵引与多格建筑**。对比 `FrontierRun-e47794b6` 与 `FrontierRun-a713482b`。配对探索另有 25 局变化，7 局也出现在第一次对照中。深层齿心的 17 局首先改变附着后的腐藤轨迹。斜角防线的 7 局由高压核心靠近 2×2 电能加速器边缘时开始蓄压，1 局由腐藤在加速器外缘继续附着。完整流程中，种子 49 第 5,597 步的腐藤继续附着，种子 51 第 4,971 步的腐藤牵引质量由 1 增至 11。这两局有逐波记录变化，整局统计不再变化。
- **共生无尽种子 48**。第 15 波第 27,670 个累计模拟步，数值型高压核心在列坐标约 2.998 自爆，波及 33 号光合聚能器的边角。原先还剩 75 生命，新版剩 9。第 16 波最后六次漏防相应提前 2.9 秒，仍守住 15 波。总步数从 31,694 降至 31,636。
- 至此 110 局战术、40 局独立种子和 64 个开关组合的结果表均未变。附着与多格受击的边界用例见 [DisruptionTests](../Assets/Tests/DisruptionTests.cs)。
- **致命伤归属**。给同一场景分别用旧、新判定，见 `Encounters-fd124b61`。40 局首局有 24 局、40 局无尽有 21 局首次差异来自光能打击或火炮打击。此前最后命中的单位装了自复制齿轮，曾因战术卡击杀而参与复制判定。例如共生种子 42 第 5 波第 8,631 步，编号 433 的齿轮宿主由战术卡击败。新版不再将此次击杀记给 29 号芽孢射手。战术对照有 24/110 局、48/643 份逐波记录改变，漏防合计从 308 次变为 307 次，胜负未变。独立种子 40 局结果未变。
- **腐蚀来源**。对照 `LayerCheck-22a66dd8` 与 `LayerCheck-9160103b`，11 个组合首次差异都来自双锁芽孢射手的腐蚀击杀。以编号 44 为例，在第 2 波第 1,044 步，22 号病毒死于 6 号射手的腐蚀，原先记给 14 号观察者。净化使灰腐格数由 15 变为 13。该组合随后在第 4 波失守。逐步记录见 `Encounters-2556521a`。
- **喷吐者与持续回复**。核对击杀来源时，`FrontierRun-c66b7a0d` 的共生无尽种子 44 超时。复测 `Encounters-b3760fb1` 中，第 13 波的 1,148 号喷吐者在列坐标 2.996 持续打击同时拥有光合皮肤与隔离装甲的光合增幅器，目标回复抵消伤害。种子 46 和 49 在第 11、13 波也未能在 90,000 步内结束。加入连续 8 次未取得进展就边射边推进的规则后，三局分别在第 15,674、13,054、17,884 步触发推进，最终守住 16、14、13 波，耗时分别为 26,827、25,001、19,988 步。其余 37 局无尽与调整前结果相同。详见[敌军的路线与支援](CAMPAIGN.md#敌军的路线与支援)。
- **根系同化**。在四项改造与排产完成后，`FrontierRun-3c1696b6` 与改动前的 `FrontierRun-542af3e7` 四表内容一致。根系减半环境增量后，`FrontierRun-c1a23034` 四张表也与上述样本相同。对照 `LayerCheck-afb93fff` 与 `LayerCheck-1a007ba0` 则有 8 个组合变化。逐步记录 `Encounters-adc8b1b9` 表明，首个差异均来自第 5 行第 1 列的光合增幅器。编号 47 在第 2,629 步的环境增量从每秒 0.5625 变为 0.28125，最终从失守变为守住 4 波，核心剩 74。
- **截至根系调整**。对比 `FrontierRun-bfe2964c` 和 `FrontierRun-c1a23034`。首局 24 场、无尽 21 场、九站 2 场，共 47/89 局统计有变。11 场无尽的守住波数改变。按模式、协议、种子、节点、波号匹配后，逐波记录中 224 条改变、5 条移除、12 条新增，合计 876 → 883。漏防合计 627 → 641。360 局配对统计仍有 39 局改变。
- **生命上限与嫁接**。1.1.4 新局换装、调级和改变邻接时维持生命比例。旧局保留加上限差值、最低补至 1 点的刷新规则。种子 42 的共生首局，第 2 波芽孢射手上限从 200 提升到 300，原有 166.35 生命随之变成 249.525，旧算法会变成 266.35。给观测节点装卸共生标签，拆后连线距离在新局立即复原。检查步骤见 [GraftingTests](../Assets/Tests/GraftingTests.cs)。
- **定位分歧**。在临时副本 `Encounters-13aae0a1` 同时求出两种算法的值，记录第一次分歧的波号、时刻、宿主及生命。诊断版与正式规则输出逐行相同。与前一步相比，完整流程中 54 局出现逐波差异，首次差异分为提上限 17 局、降上限 11 局、未满 1 点 26 局。44 局结算行有变化。仅方舟无尽种子 43 多守住一波。配对探索 104 局的首次差异均是不足 1 点的生命。战术 110 局与独立 40 局分别有 54、15 局出现逐波差异。另用 `Encounters-4ad70f28` 同步执行新旧命令，组合 28、29 在第 6,698 步，30、31 在第 6,577 步出现差异，均为节点剩余 0.97224 生命。四组各提前 6 步结束，胜负未变。
- **连发窗口调整前的 1.1.4 与 1.1.3**。对比 `FrontierRun-bfe2964c` 和 `FrontierRun-8c6a8183`，40 场首局中有 34 场结算行变化，40 场无尽中有 34 场变化，九站中有 3 场变化，共 71/89。12 场无尽守住的波数有变。按协议、模式、节点、种子和波号匹配，逐波记录中 296 条改变，5 条移除，13 条新增，合计 876 → 884。漏防 627 → 643。360 局配对探索有 130 局统计变化。两代旧规则沿用各自的参考值。

#### 光能打击与连发窗口

旧草案 §5.6 要求光能打击克制灰腐形态，未指定倍率。`Encounters-63191296` 中普通敌人、站在灰腐格上的普通敌人和敌方灰腐形态均承受 100、200、300。新局采用两倍基础威力。`Encounters-9a8439ad` 的第三组变为 200、400、600，前两组和旧局不变。在一座光合转换器影响下，三次成本为 9、18、36。`Encounters-49b69ac3` 分别只命中投影、同时覆盖和只命中本体，均只扣一次。

原迁移数据规定间隔不超过 15 秒仍计连发。`Encounters-ae89079b` 在 10 个时间点施放，经过第 300 步时 7 组因浮点余量提前重置。`Encounters-e9a3eb36` 全部保留连击，另核对第 301 步重置。只切换此项判定的两个构建为 `SolarCompare-10ec8e4b`、`SolarCompare-65b964a1`。独立种子旧窗口 `FrontierRun-815bb6aa` 与原 40 局三张表完全一致。新窗口 `FrontierRun-e20867d0` 的差异限于共生 2001–2010 各局的第 3 至 6 波。战术脚本连发到 4 时会等连击归零。十局均通关，合计漏防 2 → 3，剩余核心总和 2,162 → 2,128，操作数 2,254 → 2,322。

战术对照 `FrontierRun-7089dd65` 也逐表复现了原记录。新窗口 `FrontierRun-2503dd9e` 仍为 110 局、643 波，胜负不变。差异限于共生的两组各 10 局。自动装配组漏防 3 → 2，无装配组 2 → 5，全部战术合计 307 → 309。

`FrontierRun-84608869` 与 `FrontierRun-322fa763` 只切换连发窗口。89 局中 20 局共生发生变化。十场六波首局仍通关，漏防 3 → 2。十场无尽累计守住 145 → 142 波，漏防 152 → 148。九站与 360 条专项记录不变。种子 1–125 的无尽对照 `FrontierRun-6e2db7b1` 逐表复现 `FrontierRun-fea84a54`。切换窗口后 `FrontierRun-9f092af7` 仅共生的 125 局变化，四协议合计 7,436 波、6,510 次漏防。下文另列地块封锁修正后的结果。

#### 共生与地块保护

`Encounters-12d8db45` 先放步兵，装神经加速和冷却液循环，再放相邻芽孢射手和实木壁垒。部署当步稳定 38，下一步 39。召回壁垒当步 31，下一步 30。`Encounters-8dda36d5` 先统一统计共生，同一步就得到 39 和 30。过载锁定仍按原规则处理。

`Encounters-9bdd9e9c` 部署隔离墙立即召回，原地剩余 1,000,000 秒保护。火炮覆盖后墙的刷新又会把 15 秒改成 1 秒。`Encounters-3514defd` 把墙保护和技能期限分开。召回后原格可立即感染，叠加火炮的五组分别在第 299 步拦截、第 300 步放行。两层灰腐先后受到火炮和 E2 隔离墙净化，`Encounters-d206a2d6` 的封锁终点从开炮后 15 秒缩至 2.05 秒，`Encounters-2a8da4ff` 保留 15 秒。

`RuleSplit-d2161f71` 保留原计时，`RuleSplit-249f0fc2` 保留原共生顺序。独立种子与战术表在后者逐行复现新结果。校准封锁终点使无装配共生十局的剩余核心总和 2,128 → 2,122，操作数 2,322 → 2,314，漏防仍为 3 次。组合 42、43 的结算余能从 13,276.624425 变为 13,276.406350，其他列和另 62 行不变。`RuleSplit-2e06bf3b` 在封锁改动前复现原 110 局。只拆分隔离墙保护的 `RuleSplit-4ed344e3` 中，混沌默认组多两条指令。新计时下共生默认组少一条。`FrontierRun-37a3d824` 的 110 局漏防明细与 `FrontierRun-2503dd9e` 相同。

`FrontierRun-302289dd` 的战役和探索组共 449 局，重放 489 次。相对 `FrontierRun-322fa763`，89 条结算记录中 5 条变化。单独保留原计时的 `RuleCompare-6b89c006` 只改变混沌首局 42 和 45。校准计时另改变共生首局 48、方舟无尽 45 和探索第七站 49。360 条专项记录中有 37 条随计时改变，胜负不变。保留原共生顺序的 `RuleCompare-60bd7a9d` 与新结果逐表相同。

#### 残骸继承与换齿权

旧设计 §5.9 要求灰腐残骸可被病毒继承。此前普通病毒只从活体吞食取得零件。1.1.4 新局让可行动的噬脑病毒从脚下受污染的残骸转移基础件，沿用携带上限和掉落规则。`Encounters-b57865b1` 的四例分别转移 1、2、0、0 件。净化回收并击杀病毒后，每组神经加速和冷却液循环各一件。旧局、错齿、无零件样本、净化、过期、眩晕、相邻格和其他敌人均未触发。两只病毒先后拿到不同的零件，已满和同名时不重复转移。

`RailQA-593e435e` 在 Windows 战场查看污染提示，两项处理按钮均被禁用。病毒继承一件后，检视栏显示零件和剩余空位。净化后点击回收，最终仓库两件。`Encounters-b20e7939` 在废齿保管局分别提前开启第二波和第三波。十步后工单剩余 29.375 秒和 30 秒，步兵都击中目标。第三波查封 25 秒，主动解除制备建筑后速率恢复到 1.25，步兵仍被查封。

`FrontierRun-2a43ff48` 从同一批种子重新运行 449 局、489 次重放。与加入残骸继承前的 `FrontierRun-302289dd` 相比，89 条结算、880 条逐波记录、635 次漏防和 360 条探索专项记录逐行相同。残骸和病毒相遇的正例由专门的场景与实机检查覆盖。

`Encounters-ed84d371` 逐件检查[掉落来源](CAMPAIGN.md#探索残骸与样本)。病毒从受污染的残骸取得一件神经加速，仓库空时击杀入库一件，满仓时仍为 30 件。改造匠魂消耗整具残骸、经济型病毒与匠魂从仓库取走零件、齿轮宿主自改造这四例各有一件锻造件，均未返还。战场检视与实际掉落共用筛选条件和顺序。

`RailQA-6f07d6c8` 发现查封时仍可点击「拆」，模拟会拒绝，顶栏余额在面板打开时也可能沿用操作前的值。调整后，`RailQA-8aeca4ae` 的实机检查在 29 能量时禁用解封，300 能量时依次解除突变温室和步兵的查封。顶栏、面板和实际余额同步为 270 和 240。查封时不可拆装，制备工单在解封后从原进度继续。石油矿井保留查封，场上每秒净产能由 5.10 降至 0.10，25 秒到期没有第三次扣费。已完整套用的蓝图不能重复提交。检视携带者可看到「击杀可入库」，填满仓库后显示「无（满仓）」。

脚本 `Tools/Interface/Check.ps1` 和 `Tools/Launcher/Upgrade.ps1` 启动玩家前会检查现有的 `LawnFragments` 进程。单实例模式可能在写出日志前阻止另一个窗口启动。复测宜逐项运行，已有进程仍在运行时，脚本最多等五分钟，不会关闭玩家的游戏。

#### 暂停调度与重新部署

在隔离副本中给 4 个节点分配 2 对门。`Encounters-28c85598` 调高曲率时，卡牌冷却立即改变，可通行的门却要再过一步才关闭。`Encounters-40e52c27` 在同一步就得到 6 → 2 扇的容量变化。重复召回、另建、重部署的 `Encounters-9fc78a69` 曾得到 3 个双向端点和两座增幅器，`Encounters-eb0f93ef` 的新局分别为 2 和 1，旧局保持原结果。上述场景由 [NetworkOrderTests](../Assets/Tests/NetworkOrderTests.cs) 固定。另从种子 42 的观测无尽新局出发，仅通过部署和拾取建成两座节点、引力控制器与曲率增幅器，在第 1,381 步连续配对、调节、召回和重部署。重载后在该步仍有 2 扇门开放、容量 4，能量约 8.605。

相位锚预览按扣除建造费用后剩余的能量试算。两对门同时申请供电时，`Encounters-65165ba1` 在余量 0.2001、0.25、0.299 时显示了实际不会开启的镜面。预览和结算改用同一份分配逻辑，`Encounters-9f49672e` 的 15 组均相符。余量 0.15 无法启动一对门，能开启镜面。余量 0.25 先给一对门供电，镜面待机。余量 0.301 可同时开启。`Encounters-fe629920` 固定 120 种端点组合、0–16 容量、3 种步长、相位锚有无和 66 种余量，逐项与 `CoreTest-9e4c1e4f` 中的原分配逻辑对照。807,840 组中 637,200 组有门通行，363,240 组有镜面。供电阶段、开放数、各端点状态、实际出口与镜面开关均相同。

#### 独立边线与跨门命中

`Encounters-6b0526fc` 的 13 组到期时刻中，9 组在第 40 步仍需多等一步。`Encounters-2ba66bc4` 的同一批主门、附加门和双向通行均在第 40 步恢复。第 39 步不可提前返回。两个相邻步兵的共生计数在暂停中从 1、0 变成 0、1，`Encounters-248bce93` 的投影从第 5 行第 2 列同步移至第 5 行第 5 列。旧局仍按原判定。

在 1280×720 的 `RailQA-3cc53a6b` 中，点开下边门后编号落在可视区外。`RailQA-78f100c6` 在自动换行完成时定位编号行，验证展开和切换单向模式后 01–08 号均完整可见。

`Encounters-a0d77c1f` 在两座节点配置八扇门，前三组通电共耗 12/秒，第 4 组待机。步兵从下边穿越。第 6 版快照恢复所有通行方向和编号。撤回控制器后降至两扇、4/秒，放回后恢复六扇。`Encounters-b429281f` 的高压核心可从额外开设的右边入口通过，出口处预警与实际爆炸都在第 4 行第 3 列，两个节点生命分别为 300、165。酸液弹使用实际入门边与出口，寄生腐藤原路断开时解除附着。

`Encounters-971d6a3f` 使用种子 42 的观测无尽，仅执行前置建造、拾取与调度。第 1,036 步尚未产生快照，容量仅够第一对。第 1,156 步存下首波快照。第 1,381 步建成曲率增幅器，容量足够两对。分别从零和首波快照回放，各自与原局的能量、随机状态、两条路径和负载吻合。

#### 投影耐久与恢复

`Encounters-308e6b9a` 中的步兵本体生命为 300/300，投影受击后余 92/105。装入神经加速后，旧投影仍有 92 点，超过 78.75 的新上限。新局按投影独立比例调整。`Encounters-bcdf1495` 的结果为 69/78.75，改用隔离装甲后为 147.2/168。卸下后均为 92/105。`Encounters-fd00e38f` 在断电时装配后恢复供电，读数一致。未产生过的投影和已经击碎的投影不参与换算。普通恢复原先在第 60 步还剩约 2.29×10⁻¹⁵ 秒，`Encounters-e82d9eb4` 在新局中分别于第 60 步和散射下的第 30 步恢复。两代旧规则保留原始耐久和计时。

`ProbeSite-22c8126d`、`ProbeSite-486ad17f` 和 `ProbeSite-d81d7c41` 各跑 53 局、57 次重放，前两组在 135 波和 36 条专项记录中复现原始数据。第三组包含投影改动，变化始于深层齿心。对这站的 101–110 号种子四种策略再作隔离。只改耐久换算的 `MirrorSplit-43a15531` 仍与旧记录一致。只改恢复计时的 `MirrorSplit-a35f0cf2` 与同时改两项的 `MirrorSplit-7ace3982` 完全相同。两者都只改变 135 波中的末站第 9、10 波伤害列和该站 40 条配对记录中的 18 条，胜负不变。

#### 防止波次停滞

`FrontierRun-74940c28` 使用种子 1–125，每个种子四局无尽，初始没有研发加成。守过第 10 波后停止增援，仍按原样提前开波。每局最多运行 90,000 个模拟步。500 局均正常结算。快照起播与从零重放合计 1,000 次，核对 7,434 份逐波记录、6,507 次漏防和 22 名喷吐者首次推进的时刻。触发推进的 14 局均为共生。这组数据只描述固定策略下的结束情况。

| 协议 | 守住波数的范围 | 最长一局的种子 | 最长步数 |
| --- | ---: | ---: | ---: |
| 共生 | 12–20 | 67 | 56,652 |
| 方舟 | 8–14 | 116 | 24,198 |
| 观测 | 9–14 | 123 | 23,843 |
| 混沌 | 14–25 | 66 | 41,940 |


`FrontierRun-74940c28` 与仅修正连发窗口的 `FrontierRun-9f092af7` 比，有四局方舟的逐波数据变化。37、45 号种子各从守住 13 波变为 12 波。73、115 号种子仍守住 13 波。只切回地块原计时，`TargetSeeds-df26fbc4` 以四协议各跑这四个种子，16 局、236 波和 219 次漏防全部复现原记录。

历史样本 `FrontierRun-fea84a54` 为 7,458 波、6,517 次漏防，23 局触发 26 次推进。它对比调整生命前的 `FrontierRun-8e66398a`，有 272 局的逐波数据变化。首个差异按上限增加、上限降低、生命不足 1 统计为 130、66、76 局。242 局的结算记录变化，其中 8 局的守住波数变化，共生种子 24 多守住 2 波，方舟 43 多守住 1 波，另有 6 局各少守住 1 波。

### Unity 行为测试

右栏门号和边线操作更新后，`CoreTest-06305bab` 通过 **16 组、677 项**，无跳过。下表为这次执行的用例数。新增 7 项分边测试覆盖双向和单向门转向、源边与目标边冷却、越界与占用、空间态消退和无尽快照。另用种子 42 的观测无尽，在首次快照前后分别移动单向入口，核对回放和续局中的编号、能量与门网负载。

1.1.5 的 `CoreTest-fd878d8e` 通过 **16 组、670 项**。该版新增 39 项，覆盖未知录像保护、残骸身份与重放、蓝图顺序、共生预估、锁定与继承、外推和频域判定、警示箭头与跨门寄生。

1.1.4 的 `CoreTest-176ac68c` 和 `CoreTest-2e114a5a` 均通过 **16 组、631 项**，没有遗漏或跳过的用例。测试按实际执行的协议、模型和参数组合分别计数。点击测试组可查看复现条件与断言。增删用例后运行 `-PlayMode` 复核每组计数。[历次测试的变化](#历次测试的变化)保留各次运行目录。

| 测试组 | 用例 | 对应说明与关键行为 |
| --- | ---: | --- |
| [CampaignSaveTests](../Assets/Tests/CampaignSaveTests.cs) | 37 | [首局与续局](SAVES.md)。模式分离、同一步指令、自动写盘失败、旧档迁移、损坏回退与未知版本录像保护 |
| [BattleRigTests](../Assets/Tests/BattleRigTests.cs) | 154 | [战场模型](MODELING-PIPELINE.md)。待机、移动、开火、受击、同时爆炸退场、血条、拾取、扩张和多头增减 |
| [RadiationFieldTests](../Assets/Tests/RadiationFieldTests.cs) | 4 | [电磁波](MODELING-PIPELINE.md)。衰减随传播时长变化，先合成再平方，波结束后清场 |
| [WaveReportTests](../Assets/Tests/WaveReportTests.cs) | 4 | [逐波复盘](WAVE-REVIEW.md)。只计实际损失、修复与漏防，重放不产生重复记录 |
| [SpatialLabTests](../Assets/Tests/SpatialLabTests.cs) | 31 | [三波实验室](SPACE-LAB.md)。门牌可见性、编号、边线、供电、镜像同源击杀、质量偏移和中局回放 |
| [GraftingTests](../Assets/Tests/GraftingTests.cs) | 42 | [四种嫁接](CAMPAIGN.md#嫁接)。按受体显示装配效果、标签限制、节点射程、护盾共享、破盾孢子、标记共生、根系电弧、本体生命和投影独立耐久比例、断电及重建计时 |
| [ResearchTests](../Assets/Tests/ResearchTests.cs) | 82 | [研发与装配](CAMPAIGN.md#装配与量产)。蓝图成本、制备退款、过载、抗体、腐蚀与击杀来源、残骸、失败痕迹及在线残留 |
| [MissionTests](../Assets/Tests/MissionTests.cs) | 16 | [九站探索](CAMPAIGN.md#探索残骸与样本)。预置硬件、撤离预测、产量上限、狙击射界与左右手性 |
| [NetworkOrderTests](../Assets/Tests/NetworkOrderTests.cs) | 25 | [门网调度](CAMPAIGN.md#观测网络)。暂停内连续调节、即时通行、重部署、标签与曲率容量、低电量镜面预览、备战席上限及无尽读档 |
| [GateEncounterTests](../Assets/Tests/GateEncounterTests.cs) | 36 | [空间变体](CAMPAIGN.md#空间型敌人如何使用门与投影)。起爆时机、出口、阻断、地形与手性边界、飞行、镜像起爆与重叠伤害、临时锻造、换位和裂解子体 |
| [DisruptionTests](../Assets/Tests/DisruptionTests.cs) | 56 | [观测网络](CAMPAIGN.md#观测网络)。多入口、投影命中、变体干扰、调度限制、附着牵引、多格受击、酸液推进和密集时的目标选择 |
| [FrontierTests](../Assets/Tests/FrontierTests.cs) | 19 | [本体档案](SAVES.md)。一次性导入、研发存续、结算与撤离、奇点、敌人矩阵和只读回放 |
| [FieldGuideTests](../Assets/Tests/FieldGuideTests.cs) | 26 | [战地手册](FIELD-GUIDE.md)。卡池、合法配装、关卡限制、实时数值、残血读数、叛变宿主和副官提示 |
| [ProtocolInteractionTests](../Assets/Tests/ProtocolInteractionTests.cs) | 61 | [协议单位与战术](CAMPAIGN.md#协议单位与战术)。光能打击、目标形态、镜像去重、费用窗口、稳定性、回收、净化、隔离、接触、治疗、残骸继承与查封 |
| [IndependentGateTests](../Assets/Tests/IndependentGateTests.cs) | 38 | [分边调度](CAMPAIGN.md#观测网络)。独立编号、边线门转向与两边冷却、冲突处理、失去空间态、跨门攻击与通行、在场与备战席快照、只读回放 |
| [FrontierRigTests](../Assets/Tests/FrontierRigTests.cs) | 46 | [表现与画质](MODELING-PIPELINE.md)。建造、朝向、变体骨骼、多头射手双锁与增减、投影姿态、图标、亮度、阴影与音效 |

#### 历次测试的变化

下表保留各次 Play Mode 目录以便定位首次改动。各行是同一套件逐次增加用例的结果，不能累加。

| 版本 | 对应运行 | 通过数 | 新增或核对的内容 |
| --- | --- | ---: | --- |
| 1.1.4 | `CoreTest-176ac68c`、`CoreTest-2e114a5a` | 各 631 | 入库预览与实物核对，包含漏防、满仓、部分空位和敌方锻造件 |
| 1.1.4 | `CoreTest-fb608cc2`、`CoreTest-dc7a0738` | 各 623 | 污染残骸转移、回收、旧档和第三波换齿权 |
| 1.1.4 | `CoreTest-36c5ad7b` | 607 | 多层净化、失守记录和感染计数 |
| 1.1.4 | `CoreTest-2a980b5d` | 603 | 共生和方舟战术 |
| 1.1.4 | `CoreTest-7d79fc70` | 586 | 调度、通行冷却、共生和镜面 |
| 1.1.4 | `CoreTest-7d6da0b8` | 576 | 同节点多扇门与快照，增至 16 组 |
| 1.1.4 | `CoreTest-5bcb593d` | 555 | 光能打击，增至 15 组 |
| 1.1.4 | `CoreTest-de7429b5` | 546 | 友方投影独立耐久、供电和恢复 |
| 1.1.4 | `CoreTest-0840d77f` | 534 | 相位锚预览 |
| 1.1.4 | `CoreTest-9e4c1e4f` | 524 | 暂停调度和备战席，增至 14 组 |
| 1.1.4 | `CoreTest-d4e3f740` | 509 | 各宿主的标签说明 |
| 1.1.4 | `CoreTest-69071375` | 500 | 残血读数 |
| 1.1.4 | `CoreTest-0d1fc9dd` | 492 | 四类嫁接、生命比例和旧版重放，增至 13 组 |
| 1.1.4 | `CoreTest-8f58ef60` | 471 | 标记后的接触读数和转化显示 |
| 1.1.4 | `CoreTest-f0c0d71a` | 468 | 四种基础件、蓝图制备和重置、失守后部分撤离、根系减半同化及过载预警 |
| 1.1.4 | `CoreTest-c91aeda0` | 435 | 喷吐者打不穿回复防线、消耗护盾、切换目标及两代旧规则 |
| 1.1.4 | `CoreTest-7c162286` | 428 | 腐蚀、击杀归属和装配效果 |
| 1.1.4 | `CoreTest-85dfdd04` | 413 | 多头射手及其镜像在单锁、双锁和增减头数时的骨架与挂点 |
| 1.1.4 | `CoreTest-f0889ccc` | 409 | 补入上述四项多头形态检查前的记录 |
| 1.1.3 | `CoreTest-0bb60a15` | 363 | 1024×768、1280×720 和 1440×600 的门牌位置 |
| 1.1.2 | `CoreTest-85430925`、`CoreTest-deaacf0c` | 各 360 | 两轮基线 |

### 组合测试

运行 `pwsh -File Tools/Parity/Layers.ps1`。可指定 `-Mask 0` 至 `-Mask 63` 中的一个值，各项取值相加。固定为种子 42 的分岔水渠，预置已守住前哨、完成三次有效失守、持有 12 份素材与左右样本的档案。随后通过正式指令出发、部署和战斗。仅切回原始敌人调度的开关编入测试程序。

| 取值 | 启用项 |
| ---: | --- |
| 1 | 在光合增幅器上装配机械件。有蓝图时套用蓝图。 |
| 2 | 研发蓝图、突变温室和结构，部署、排队、制备。 |
| 4 | 研发芽孢射手双锁，安装共生件，主动开始灰腐化。 |
| 8 | 连接 1 号门，部署镜面碎片。 |
| 16 | 部署引力控制器。与 8 同开时检查弯折。 |
| 32 | 启用 16 原型的变体调度。 |

当前 64 组中 62 胜、2 败。编号 44、45 均在守完第 3 波后失守。每组按完整命令回放，核对胜负、随机状态、核心、能量、击杀、过载、异化、制备、通行、投影、变体和压缩战报。全开在第 7,774 步通过 4 波，核心剩余 220，共 87 条指令，制备 1 次、转化 1 次、穿门 12 次、生成 3 个敌方镜像，遇到 13 个变体。该测试验证组合能共同工作，难度统计另见[战术对照](PLAYTEST.md)。

### Blender 体验版核对

- `CoreTest-591de3ee` 通过 16 组 677 项。66 套参考骨架通过比对。Blender 源文件导出的 167 条网格记录与游戏模型库逐字节一致。
- `RailQA-5e604d7c` 通过 156 帧切场检查。第 74–80 帧换景遮罩内帧差为零。三个能量孢收集后没有残留模型，七个头均有出弹，双源电磁波重叠 186 帧。`RailQA-a8cd7e25` 记录三波 2,014 帧，核心 40/40。`RailQA-d2b9b85a` 核对 16 类敌人、门网、装配和亮度。
- 上述工程、千敌测试 `Perf-9259633d` 和单独的 Unity 本体 `LaunchBuild-8cc5403e` 均对齐 356 个资源和依赖输入。`PackageQA-ca783cb2` 核对 25 个工程设置与 173 个解压文件，直接启动通过。`Review-sWgCUj` 收录录像、截图和 Blender 渲染图。
- 独立启动器构建 `LaunchBuild-4bfe68d1` 触发 Microsoft Defender 检测，两份启动器已隔离，检测性质待复核。体验包仅含独立 Unity 游戏，未带启动器。没有进行移动真机验收。

### 切场与光照

可按 [工程与验证](../README.md#工程与验证)中的 `Review.mjs` 命令将三波实验、切场、多头开火、双源叠波、本体战场和密集画面整理到同一份离线核对页。脚本核对四份测试工程中的 Assets 和 Packages 与当前工程逐文件相同，读取 Windows 日志、视频规格、三档人数和截图。打开输出目录里的 `index.html` 即可查看。完整保留旁边的 `media` 目录。测试期间的预设状态会在页面中说明。

**观测节点门号与独立边线复测**　`RailQA-b307340d` 在「分岔水渠」开波后模拟鼠标打开[门号设置](CAMPAIGN.md#观测网络)，模拟触控将入口从 03 改为 06。第 23 至 63 步之间战斗继续，出口仍为 03，旧通道关闭。在独立战斗场景中，主门从未编号改为 01、08 后关闭。下边增开的 02 号入口仅用一条[调向指令](SAVES.md#存档指令表)移至左边，保留原出口，再改为 03 号双向门并删除。测试同时核对取消增开、失去空间态、同号冲突、绿框配对提示和切换选中节点。1024×768、1440×600、1280×720 三种尺寸都可点到门号、取消和装配入口。截图见 `GateNumberInspector.png`、`GateAdd1280.png`、`GateSideInspector.png`。

`RailQA-3aa87485` 在实验室将 A 门从 02 改为 04 再还原，朝向不变，顶部编号和通路同步更新。保留教学关四个门号和固定双门。三波共 2,015 帧，核心 40/40，拾取和关闭检查通过。本地 Windows 构建 `LaunchBuild-f9d55919` 通过启动器自检。Unity 测试、两份实机测试与本地构建的 318 个源资源文件均和工程一致。

**战斗右栏调向复测**　[观测网络](CAMPAIGN.md#观测网络)的朝向按钮仅在选中本体后显示。`RailQA-59df7d64` 在交战中把 1 号单向入口从右边转到左边，原出口和下边的 2 号双向门仍然连通。战斗继续推进，冷却结束后可再次转向。静默、越界、占用及同号冲突均限制对应操作。相位锚由下边转到右边，观察者投影从第 1 行第 6 列移到第 2 行第 5 列。截图见 `GateInspector.png`、`AnchorInspector.png`。同轮使用独立触点跨帧拖动曲率滑杆，另测鼠标往返拖动。

`RailQA-2078bf30` 从右栏将实验室 A 门转到左边再转回右边，保留 2 号配对，三波共 2,015 帧。`CoreTest-82ce350d` 通过 670 项 Unity 测试。本地构建 `LaunchBuild-84ec08b3` 单独运行启动器自检通过，原 1.1.5 压缩包未替换。

**右栏曲率调节复测**　1.1.5 打包后的本地更新见[曲率调节](CAMPAIGN.md#观测网络)。`RailQA-e1b43ffc` 在第一波交战中向实际滑块发送按下、移动与释放事件。从 8 拖出面板至 0，再移至 16、8。每档战斗都继续推进，分别记录一次调节指令。供能充足且有两对门时，三档的曲率能耗依次为每秒 0、16、8，卡牌冷却缩减为 0%、80%、40%，剩余门容量为 2/6、0/2、0/4。悬停、切换建筑及选中投影时不显示滑杆，装配入口仍能点击。截图为 `CurveInspector.png`。本地构建 `LaunchBuild-b6446faa` 通过启动器自检，保留下文原 1.1.5 压缩包。

**1.1.5 交互与画面**　`RailQA-cb4ef875` 检查 1024×768、1440×600、1280×720 的列表与战场边角，均能点到预期位置。模拟触控覆盖点选、第二次点按只移动一次、暂停、回放、双指和滑动拾取。小地图核对旧战役、实验关和当前投影，关镜后不残留。七头开火掩码为 127，双源叠波 186 帧。多段录制沿用启动器入口。超过 40 秒后核对进程路径，仅等待该独立目录的录制程序，拒收读取错误或窗口尺寸不符的画面。

`Frames.mjs` 对同批 156 帧的切场录像逐帧核对。遮罩内第 74–80 帧完全一致。第 41 帧平均通道差最大，为 4.495，第 40 帧大幅变化的像素比例最高，为 1.251%。`RailQA-03dd1d96` 核对同格残骸与门口预警，同机位旧参数、亮度 0、50、100 的平均明度为 64.718、58.063、74.570、90.570。默认档 P05 / P95 为 23 / 170，接近黑与白的比例为 0% 和 0.083%。`RailQA-1c1e6967` 的三波实验视频共 2,015 帧，拾取、投影、安全关闭与恢复通过，三波结束核心 40/40。

**1.1.5 离线核对**　用上述三份实机记录、千敌场景 `Perf-6b24d041` 和解压测试 `PackageQA-01bb9ccd` 生成 `Review-5LCvgF`。四个测试工程分别核对 318 个输入。另解压到 `ReviewTest-bddfa1f9` 校验全部 41 个媒体文件和首页。Edge 在 1440、1024、390、320 像素窗口宽度下均无水平溢出。34 张对照图、4 段视频均能加载，左右切图、Esc 关闭和三波章节跳转通过。窄窗口仅验证离线网页。

**1.1.4 离线核对**　输入依次是 `RailQA-3470d112`、`RailQA-5790afb9`、`RailQA-8aeca4ae`、`Perf-782486f5` 和 `PackageQA-35a163ab`。核对页按 M0–M5 分七节，包含 33 张可放大的截图、4 张视频封面和 4 段视频。其中三波实验室封面复用第二波的镜面截图，共 40 份媒体。验收压缩包与 Windows 游戏包分开。解压后，在本机浏览器以 1440、1024、390、320 像素宽检查导航和布局，测试左右方向键、Esc、三波定位及所有媒体读取。此项只测核对页面的显示，不代表游戏完成移动端适配。

| 离线核对包 | 字节 | SHA-256 |
| --- | ---: | --- |
| `草坪碎片-3D本体-M0-M5-v1.1.5-实机验收.zip` | 64,588,508 | `f5edcdfe6020d51ebd136093c78a77537529a57c1eec44f0568eb6f2de4d3b6b` |
| `草坪碎片-3D本体-M0-M5-v1.1.4-实机验收.zip` | 64,092,349 | `f0d591a09c96fe635b67757835ed3eed633aba6f9d60a101ff1abce70d035bf2` |

先运行 `pwsh -File Tools/Interface/Check.ps1 -Transition -Heads -Field`，再运行 `pwsh -File Tools/Interface/Check.ps1 -Frontier`。两次各输出一个 RailQA 目录。用 `node Tools/Interface/Frames.mjs <切场目录> <本体目录>` 读取原始帧和同机位 PNG。多头检查逐个验证 7 个头的发射，电磁场检查同步和错相双源。Windows 验证还包含卡牌裁切、三种分辨率、鼠标划过和模拟触摸路径、摄像机缩放后拾取及扩图复位。1.1.2 的 `RailQA-a28c9353` 另以不录制方式通过 29 次卡栏检查，三个窗口尺寸下的边角均可拾取。

切场样本 `RailQA-d3e1cbe8` 和 1.1.4 的 `RailQA-572eb28d`、`RailQA-69f14738`、`RailQA-3be76352`、`RailQA-3470d112` 均为 1280×720、每秒 60 帧的 156 张 RGB 原始帧，含切换前后停留。2.4 秒的过渡期间，以第 0 帧起算，第 74–80 帧在遮罩内逐帧完全一致。相邻两帧 RGB 通道绝对差的全屏平均值最大为 4.369，发生在第 41 帧。三个通道绝对差之和超过 180 的像素占比最高为 1.132%，发生在第 39 帧。原始数据另存为 Frames.csv。此结果仅覆盖录制的路线与帧率。

光照样本 `RailQA-12a42654`（1.1.2）包含背光步兵、地块边缘、激光与放电。将同一战局停在同一帧，固定模型、材质、相机和模拟。旧光照重设为 `79a6c9a` 时的雾色、环境和主光参数。现用着色器保留高光压缩。采样区为屏幕左上角起的 x=300–1159、y=120–604。明度为 (54R+183G+19B)/256 四舍五入，取值 0–255。接近黑与白的阈值分别为 ≤5 和 ≥250。

| 光照 | 平均明度 | P05 | 中位数 | P95 | 接近黑 | 接近白 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 旧参数 | 64.657 | 16 | 55 | 156 | 0.099% | 0.075% |
| 滑杆 0 | 58.001 | 17 | 48 | 147 | 0% | 0.075% |
| 默认 50 | 74.515 | 23 | 65 | 170 | 0% | 0.075% |
| 滑杆 100 | 90.522 | 27 | 81 | 181 | 0% | 0.075% |

1.1.4 的 `RailQA-e683744b` 沿用上述采样区，旧参数、滑杆 0、默认和滑杆 100 的平均明度分别为 64.595、57.940、74.459、90.476。默认的 P05 / P95 为 23 / 169，接近黑和白的占比分别为 0% 和 0.071%。`RailQA-e304d29b` 同一场景复测得到 64.620、57.960、74.488、90.515。默认 P05 / P95 为 23 / 169，接近黑为 0%，接近白为 0.073%。

1.1.4 本体构建对应的 `RailQA-8aeca4ae` 实测如下。默认亮度相对旧参数平均明度增加 9.855，接近白的比例未上升。

| 光照 | 平均明度 | P05 | 中位数 | P95 | 接近黑 | 接近白 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 旧参数 | 64.734 | 17 | 55 | 156 | 0.099% | 0.083% |
| 滑杆 0 | 58.078 | 17 | 48 | 148 | 0% | 0.083% |
| 滑杆 50 | 74.589 | 23 | 65 | 170 | 0% | 0.083% |
| 滑杆 100 | 90.591 | 27 | 81 | 180 | 0% | 0.083% |

空间实验室 `RailQA-4df98158`、1.1.2 的 `RailQA-e26b94a7`、1.1.3 的 `RailQA-b08c7b85` 和 1.1.4 的 `RailQA-fdd3857f`、`RailQA-1410fbfa`、`RailQA-ba3535f8`、`RailQA-5790afb9` 使用 `pwsh -File Tools/Interface/Check.ps1 -RecordSpace` 以 1280×720、30 FPS 录制，直接编码为 H.264，共 2,015 帧（67.17 秒）。录制帧数与视频文件一致。1.1.2 至 1.1.4 均在第 597、1,145、1,970 帧分别守住三波，累计击杀 3、7、13 个敌人，核心均为 40/40。检查通过了检视、拾取、断电关闭与恢复。1.1.3 修复了宽屏底部门号遮挡，见[门牌与操作栏](SPACE-LAB.md#门牌与操作栏)。切场样本另核验 7 个头各自开火（位图 127）、双源叠波 186 帧、悬停部署和两人编队。`RailQA-e6c23c6d` 与 `RailQA-12a42654` 还通过单向门同号限制、单向出口状态、首站通关、暂停、重新进场结算、战报、只读回放和三档案隔离。

`RailQA-12a42654` 在 1024×768、1280×720、1440×600 以及战中装配菜单中核对图鉴页。每个制备物与探索节点都能查到，末站可滚到视口内，查看期间战局步数不变。

1.1.4 的 `RailQA-be001079` 在上述流程外另布置两次空间型高压核心。单向门供电时，2 号门将敌人送到第 4 行第 3 列，入口与出口生命分别为 300、165。干扰入口时，出现在检视栏的是原地引爆倒计时，生命分别为 165、300。`GateBlastWarning.png` 与 `LocalBlastWarning.png` 保存预警，两个 `Hit.png` 分别记录起爆时的画面。脚本核对退场中的骨架位置、唯一的本体爆炸事件和通行方向。`RailQA-6bd1758d` 另在出口铺设镜面，新增目标仅在紫色虚线范围内，爆炸后余 266.25 生命。位于两个爆区交叠处的出口节点仍余 165。

`RailQA-e683744b` 复测了这三处爆炸，并在同一次运行中检查寄生腐藤。`Tether.png` 中实木壁垒质量为 1，附着的腐藤合计质量为 2，吸血威力 12，间隔 1.4 秒，下一次吸血还剩 1.35 秒。`Detached.png` 中腐藤质量恢复为 1，宿主仍位于第 2 行第 4 列。反复重建战场时的资源计数见[性能记录](PERFORMANCE.md)。

在 `RailQA-6d2ece02`、`RailQA-5406d0cf`、`RailQA-b9318266` 分阶段验收后，`RailQA-a101e0b7` 用同一个 Windows Player 复测以下场景。窗口为 1280×720，蓝图编辑另测 1024×768 和 1440×600。演示中的特定感染、低血量、怪物位置和照明场景由验收程序设置。失守、撤离、重进、库存扣款与装备使用游戏本身的操作和结算。

| 场景与截图 | 当场核对 |
| --- | --- |
| 多头射手 `NormalShooter`、`DualShooter`、`DualShield`、`DualDistance` | 2–7 头的挂点分别验证。七头模型和双锁外观同为 23 根骨骼，顶点 3,756 → 6,661。护盾条贴合生命条，近、远景下状态标记与最高挂点间隔约 15.58 和 2.82 像素。 |
| 腐蚀 `Corrosion`、`AfterCorrosion` | 主、副目标基础腐蚀量为 7.5888 和 5.0592。施加者与击杀归属同为 2 号动员步兵。持续效果到期后不再显示剂量和来源。 |
| 酸液 `AcidStalled`、`AcidAdvance`、`AcidMelee` | 连续 7/8 次未压低耐久时预警。推进期间的列坐标为 2.633，接敌后为 0.491，此时近战系数 2.41。停止显示远程落点。 |
| 蓝图 `Blueprint1024`、`Blueprint1280`、`Blueprint1440`、`QueueBlueprint`、`QueuedBlueprint` | 切换、保存、丢弃草稿、清空、取消重置与免费移除。排产齿轮支架实付 20 能量、根钻臂和隔离装甲各 1 件。保留蓝图需要的自复制齿轮与根须锚定。读档还原相同原料。 |
| 失守 `Loss`、`LossChoice`、`NextSite` | 首站实际失守后保存返回，再次进入选带 2 份中的 1 份。入账 1 份、残留 36，失守次数增加 1，重访初始压力提高。 |
| 根系与过载 `RootCover`、`Overload` | 左旋动员步兵有单锁，环境同化每秒 0.5，邻居使常规受伤减少 10%。装冷却液后稳定性 30，烧灼每秒 16.875。当前生命 56.25/225，仅计烧灼约 2 秒到下限，抵达后速率为 0。 |
| 标记 `MarkedVirus`、`MarkedGray` | 3 号标记观察者命中 6 号病毒。接触宿主进程 50.5%，每秒 +10，眩晕时为 0。转化后的 7 号灰腐动员步兵显示左旋和满进程，标记到期后读数移除。 |
| 传播 `Spread1024`、`Spread1280`、`Spread1440`、`SpreadPaused` | `RailQA-b1c9a6d6`、`RailQA-791e10e8` 与 `RailQA-649dbb5f` 均用关闭提示的档案实测。底栏为倒计时预留的区域与正文之间依次相隔 21.43、17.50、14.04 个界面单位。战斗暂停时继续显示，切换档案独立，观看只读回放时隐藏且计时冻结。 |
| 嫁接 `GraftGuide1024`、`GraftGuide1280`、`GraftGuide1440`、`GraftPreview`、`GraftArmor` | `RailQA-8c6ecf5c` 和调整换行后的 `RailQA-649dbb5f` 滚动至图鉴末尾，核对共生与方舟标签。给动员步兵安装共生标签和隔离装甲时战局步数保持不变，生命 60/300 → 96/480，防吞食 2 次、防翻转 1 次。另以 0.4 和 0.0001 生命核对残血读数。 |
| 暂停调度 `Curve0`、`Curve16`、`Curve8` | `RailQA-de49d6b3`、`RailQA-f814deb5` 的曲率依次为 0、16、8。开放数 / 上限为 4/6、2/2、4/4，负载为 8、4、8，冷却缩减为 0%、80%、40%。滑杆保持选中，第 0 步和能量 4,100 不变。 |
| 镜面预览 `AnchorStandby`、`AnchorReady` | `RailQA-f814deb5` 在建造余量 0.25 时显示黄色的供能不足提示，余量 0.31 时显示镜面与朝向。两次都未扣费，场上实际门数及镜面数未变。 |
| 光能打击 `SolarPreview` | `RailQA-60869cd0`、`RailQA-e4c7b0a8` 和 `RailQA-e304d29b` 同时覆盖朊粒幂虫、叛变步兵及步兵投影，显示普通 1×100、灰腐 1×200、能量 9。实际分别余 400、25，下一击对灰腐形态基础威力 400。 |
| 分边 `SideEditor`、`SideRoutes`、`SideField`、`SideDetail` | `RailQA-e4c7b0a8` 和 `RailQA-e304d29b` 在调度页实际设定 8 扇门，6 扇开启。友军从 2 号节点的下边入口抵达第 4 行第 6 列。检视显示四个编号和本节点的负载 6/秒，控制器离场后只开启右边两扇门。 |
| 跨门冷却 `SideCooldown` | `RailQA-e304d29b` 通过 2 号门后，附近的 1 号门显示通行冷却 2.0 秒并禁用按钮，暂停时能量和步数不变。 |

### Windows 程序

`pwsh -File Tools/Launcher/Package.ps1` 将源文件、启动器和独立构建对应起来。发布目录中的上一版 Player 与启动器保留在新构建的 PreviousGame 和 PreviousLauncher.exe。从 1.1.2 开始，脚本还校验资源的 `.meta`、Packages 和导入前的 ProjectSettings 副本，后者单独存放在构建目录 `SourceSettings`。打包脚本校验全新解压目录的启动器和游戏文件，依次测试封面、点击、Enter、直启。每次由同一 Player 检查主相机、协议标志与 UI 就绪，记录亮度、版本与耗时。使用 `-gglf-check` 时不读写真正的守备者档案。不启用验收命令时玩家自行操作。

**1.1.5 本体构建** `LaunchBuild-4163e1b6` 核对了 316 个 Assets 文件、2 个 Packages 文件和 25 个工程设置。将压缩包解到新建的中文路径 `PackageQA-01bb9ccd`，启动器与 173 个游戏文件逐个匹配。点击、Enter、直启各一次，分别用 4.04、4.46、4.38 秒从创建进程到就绪，均读出亮度 75 和 1.1.5。同期还在构建和回放，只验证入口与设置。

**1.1.4 本体构建** `LaunchBuild-78db2175` 的 316 个 Assets 文件、2 个 Packages 文件和 25 个工程设置与本地工程相同。保留上一版启动器与游戏。全新中文路径 `PackageQA-35a163ab` 解压的启动器和 173 个游戏文件与构建输出逐项一致。点击、Enter 和直启从创建进程至就绪检测点分别为 3.22、2.91、2.94 秒，三次均读到亮度 75 和版本 1.1.4。同机另有无画面回放。每项一次，仅验证启动和设置读取。

**1.1.3 本体构建** `LaunchBuild-f57d6438`、独立解压目录 `PackageQA-f54cefc9`。检查 302 个资源与源码文件、2 个依赖文件、25 个工程配置。启动器与 173 个游戏文件核验通过。点击、Enter、直启的 Player 到就绪检测点分别为 3.49、3.16、4.79 秒，都读到原有亮度 75。每项只测一次，期间有另一个测试版本在构建。此处只确认启动路径可用。另用 .NET 的 `PEReader` 逐项比较 1.1.2 和 1.1.3 中有方法体的项目程序集方法，核对声明类型、方法名、签名和中间语言指令。Sim 的 889 个与 Game 的 499 个方法均相同，View 的 268 个方法中只有 `BoardView3D.BattleCameraPose` 的指令改变。时间戳与构建标识会随打包变化。

| Windows x64 程序包 | 字节 | SHA-256 |
| --- | ---: | --- |
| `草坪碎片-3D本体-M0-M5-v1.1.5-Windows-x64.zip` | 39,577,362 | `a0d0be3dd306385534e9733f7e467ba1eac102d8f4cb3e2be68dc16db0c0f0bf` |
| `草坪碎片-3D本体-M0-M5-v1.1.4-Windows-x64.zip` | 39,575,602 | `5ed14c6523e05ca555c9373bc4e49e9e4127bcce10cab0088e9871534bc10805` |
| `草坪碎片-3D本体-M0-M5-v1.1.3-Windows-x64.zip` | 39,555,487 | `30e81c30889f6549962fb01229a99db0e332994bbad966d94af204dd2b478636` |

1.1.2 本体构建 `LaunchBuild-1c7f60e6`、新解压目录 `PackageQA-8b8ffc58`。核对 302 个 Assets 输入文件、2 个 Packages 文件和 25 个工程设置文件，启动器与 173 个游戏文件一一吻合。点击、Enter、直启分别为 4.13、2.92、4.97 秒，三次亮度均为 75。记录期间同机有回放与构建任务，每项一次，仅作入口及就绪检查。`草坪碎片-3D本体-M0-M5-v1.1.2-Windows-x64.zip` 共 39,555,475 字节，SHA-256 为 `28bdc02194e42b3a8ea7a139898ab7f93cc75a4191d09af4aa4697e49ccf0452`。

1.1.1 本体构建 `LaunchBuild-74d57b2d`、新解压目录 `PackageQA-e032f803`。启动器和 173 个游戏文件与构建一致。点击、Enter 与直启的 Player 到就绪检测点分别为 3.77、3.22 和 3.01 秒，均读取本机亮度 75。每项只测一次。`草坪碎片-3D本体-M0-M5-v1.1.1-Windows-x64.zip` 共 39,553,017 字节，SHA-256 为 `827a3827e4300d2222d540249c89474d66e7100df314fb6a9c1cff0bc3506ce8`。重新打包的时间戳可能不同，请以当次脚本输出为准。

1.1.5 的 `RailQA-f240dfaa` 通过三次启动。共生首局在第 1,253 步、第 2 波保存 21 条命令。第二次启动核对状态后续至第 12,151 步，以 251 条命令守住六波，核心 220。第三次启动进入 5×7 无尽，首局回放至第 12,151 步后胜场仍为 1。另见[旧版及同版跨进程的 36 份进度](SAVES.md#windows-升级)。

`pwsh -File Tools/Interface/Check.ps1 -Journey` 将同一启动器复制到带有验证程序的独立测试目录，使用三次启动专用的临时档案。`RailQA-25118403`、1.1.2 的 `RailQA-6a688f40` 和调整生命比例前 1.1.4 的 `RailQA-e12d1456` 得到相同结果。第一次从共生首局进入第 2 波，在第 1,253 步、场上仍有敌人时暂停保存并退出。第二次核对实体、资源、两路随机状态和步数后继续，累计 258 条指令，在第 12,271 步胜利，守住 6 波，核心 220。第三次进入 5×7 的无尽模式，方舟首局仍然可用。完整重放共生首局，与结算状态、逐波战报吻合，胜场保持 1。为缩短检查时间，普通命令按每帧最多 24 步推进，全程没有改动敌我属性。此处使用默认备战时长，与批量测试的提前开波不同。

调整生命比例后，1.1.4 的 `RailQA-ec91e615` 同样在第 1,253 步保存并核对 21 条命令。续局后在第 12,142 步以 254 条命令守住六波，核心余 170。第三次启动进入 5×7 无尽，回放到第 12,142 步仍吻合，胜场保持 1。

校准连发和地块封锁后，`RailQA-b040dc65` 和使用 1.1.4 打包启动器的 `RailQA-2f57c685` 均在第 1,253 步保存，首段 21 条命令。重启续到第 12,151 步，251 条命令守住六波，核心 220。第三次启动检查 5×7 无尽和第 12,151 步回放，胜场仍为 1。

首轮候选构建 `LaunchBuild-c4aff593`、解压检查 `PackageQA-33edc247`，共 173 个游戏文件。三个入口从 Player 进程创建至第 12 帧后的检测点分别为 3.17、2.84 和 2.77 秒，读取的亮度均为本机已有的 75。只测了一次，不用于比较不同入口的启动快慢。先后两版程序的三档案升级另见[存档升级](SAVES.md#windows-升级)。

## 验收边界

- 本机 Windows 测试覆盖键鼠与模拟触控。触屏真机、色觉差异下的辨识、玩家对单协议教学与探索难度的反馈需要单独记录。手柄、移动端或 WebGL 发行均未进入本轮交付。
- 存档回归覆盖坏数据、旧格式、断写模拟和恢复。真实物理断电、另一台全新机器上的驱动和权限组合，需要在相应设备上复验。
- 资源来源与构建输入随工程记录。最终名称、美术签收、发行授权、签名与商店发布由制作方确认。
