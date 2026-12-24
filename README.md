# GG-LF-Unity3D-M0

最小验证模型：表现层数据以 3D 方式重构、真 3D 渲染。

## 验证目标
- Canonical 全规则模拟（复用自 GG-LF-Unity-M0 重构版：`Assets/Sim/GameData.cs` + `Assets/Sim/Canonical/CanonicalSimulation.cs`，来源注明）
- 真 3D 战场：地砖盒体按地形（草坪/根系/空间/灰腐）变色变高，固定透视相机，方向光+软阴影
- 表现数据层 `Assets/View/ViewState.cs`：模拟离散状态 -> 连续 3D 变换（平滑插值/朝向/姿态），与模拟解耦
- 单位/敌人程序化 3D 模型，Idle/Attack/Wounded 姿态，敌人平滑移动
- 射线拾取地砖部署 + 悬停高亮；最小 UI Toolkit（顶栏/可滚动卡牌库/开始波次/结算），指针事件统一支持移动端

## 未验证项
- 未经 Unity 编辑器编译/运行：PanelSettings 代码创建主题、射线拾取与 UI 透明层命中、阴影与模型站位需 Refresh 后确认
- 模型为程序化占位，非写实资产；卡池 UI 未全复刻原版
- 棋盘尺寸由 Canonical 决定（方形），非旧 5x7

## 运行
Unity 6.7 打开工程，打开 Assets/Scenes/Main，Play。选卡后点击地砖部署，点开始波次。
