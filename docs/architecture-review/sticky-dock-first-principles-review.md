# Sticky / Dock first-principles review

这份审查针对便利贴窗口、Dock 成组、吸附、调整大小和持久化这一条用户路径。
目标是保持用户看到的行为，同时减少状态数量、跨线程协议和“失败就禁止操作”的分支。

## 结论

便利贴的基本事实只有两类：

1. `StickyNoteData` 是持久化模型，保存内容、可见性、组关系和最后一次确认的位置。
2. `StickyNoteWindow` 是模型的窗口投影，拖动期间可以暂时领先模型。

Dock 是窗口投影上的一个交互算法。它计算跟随窗口的位置和一次完成后的组关系；它不应该成为标题拖动的前置条件，也不应该拥有第二份持久化事实。

本次先落地最影响体验的一条原则：标题拖动永远允许原生窗口拖动。Dock 队列满、场景投影晚到或 Dock 手势无法启动时，只跳过 Dock 增强；分隔线和 Dock 尺寸调整仍由 Dock 计划接管，避免只改变组内一个窗口。

## 当前设计中不合理的地方

### 外部行为层

- 标题拖动和 Dock 事务绑定。`StickyUiHost.TryHandleLocalDockEvent` 在提交队列满或局部场景未就绪时调用 `RejectDockGesture`，导致“移动便利贴”这一基础功能依赖后台 ACK。
- 拖动失败被当成布局错误处理。用户只是移动一张窗口，却可能进入 rollback、deferred snapshot 和 deferred scene 的等待链。
- 组吸附、组关系提交、窗口位置保存同时发生，用户无法区分“窗口移动成功”和“吸附关系提交失败”。

### 协调层

- `StickyUiHost` 同时管理窗口注册、Dock 算法、ACK 队列、回滚、快照延迟、拓扑切换、侧边页签和退出收尾，形成一个多状态巨型协调器。
- `_pendingLocalDockRollback`、`_deferredDockSnapshotIds`、`_deferredDockScene` 和 `_activeLocalDockDependency` 互相组合，实际形成了隐含状态机，但状态没有统一的生命周期对象。
- `StickyDockCommitQueue` 保存 pending commit、依赖关系、已接受 scene 历史和取消后代。单一 Sticky STA 实际上只有一个正在执行的原生手势，却维护了类似分布式事务的模型。

### 数据层

- `StickyUiEvent` 同时携带 snapshot、WindowFacts、topology、sequence 和 Dock commit。每个消费者都重新判断这些字段是否互相匹配。
- `StickyNoteUiSnapshot` 和 `WindowFacts` 都带有位置含义，导致代码不断区分 DIP、物理像素、捕获拓扑和当前拓扑。
- 多处“捕获—验证—修正—再次捕获”是对不可信输入的重复防御；窗口 HWND 由同一个 STA 创建和读取，正常路径不需要把每一次读取都当成并发冲突。

### 测试层

- 许多测试验证内部拒绝、ACK 顺序和回滚细节，而用户真正关心的是：标题拖动、组跟随、吸附、取消、重启后位置是否正确。
- 自测场景依赖反射修改私有状态，说明生产协调器缺少一个可直接驱动的手势边界。

## 目标架构

```text
StickyWorkspace                 持有模型和唯一保存入口
  ├─ StickyWindowRegistry        noteId -> live window session
  ├─ DockInteraction             一个活动手势，纯计算 + follower placement
  └─ StickyPersistence           完成手势后合并一次，异步落盘

StickyWindowSession              只负责一个窗口的显示、输入和事实捕获
DockInteraction                  只负责 group baseline -> live layout -> result
DockCommitResult                 一次不可变结果：位置、关系变化、受影响 noteId
```

一次标题拖动的理想路径是：

```text
MouseDown
  -> 记录组 baseline（失败也允许 source 原生移动）
MouseMove
  -> DockInteraction 计算 followers；计算失败只停止 followers
MouseUp
  -> 捕获 source/followers 最终事实
  -> Workspace 一次性合并组关系和位置
  -> 异步保存
```

这里不需要 rollback 阻塞用户，也不需要为了一个连续拖动维护多个未确认的 scene。若保存失败，模型保留最后一次已确认位置，下一次窗口事实同步再纠正；窗口本身不会被锁死。

## 建议的后续重构顺序

1. 将 `StickyUiHost` 中的 Dock 字段和方法迁移到 `DockInteractionCoordinator`，让 Host 只做 STA/session 路由。
2. 把标题拖动、水平缩放、分隔线缩放统一为 `Begin / Update / Complete / Cancel` 四个入口；删除按事件类型散落的重复分支。
3. 用一个 `ActiveDockGesture` 替代 rollback、deferred scene、deferred snapshot 和 dependency id 的组合；同一 STA 只允许一个活动手势。
4. 把 `StickyUiEvent` 的几何事件收敛为 `WindowGeometryChanged(noteId, facts)`，把 `DockCommitResult` 单独交给 Workspace；窗口事件不再携带模型快照。
5. 删除 ACK 历史和多代 pending commit。用户连续拖动时只保留最后一个未提交结果，提交成功后刷新一次 Dock scene。
6. 把测试重心移到用户路径：单张拖动、根/子便签组拖动、吸附/拆分、跨 DPI、隐藏成员恢复和重启持久化。

## 当前落地

- 标题拖动不再因为 Dock 提交队列压力或局部 Dock 手势无法启动而被拒绝。
- 尺寸调整仍然要求 Dock 本地计划，避免破坏组内几何关系。
- 标题拖动的吸附候选在手势开始时采样一次；移动过程中只计算当前源窗口和这份稳定候选集，避免每个鼠标消息重新遍历并查询所有 HWND。
- 提交队列只保留最近一次已接受场景用于下一笔结果重基线，移除了无生产用途的多代 ACK 场景历史。
- 后续重构可以在保持这一行为契约的前提下，逐步删除旧的事务式协调器。
