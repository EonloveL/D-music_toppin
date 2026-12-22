# 协作看板（开发 / 评审）

> 约定：任务状态只用 `待评审 / 待开发 / 开发中 / 待验证 / 已完成 / 阻塞`。
> 开发侧负责实现与本地验证；评审侧负责方案确认、独立 code review 与验收复核。

## 当前任务（本批 T-101～T-105，对应用户 2026-12-22 的 5 项需求）

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件 | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-101 | 非管理观众只能切自己点且正在播放的歌 | 待评审 | 开发侧 | 非房管 `CanSkip` 仅在当前队列项属于该观众（UID 匹配）时为真；默认/迁移到 `SkipRequester`，且默认不再自动把无权限「切歌」转成投票绕过 | `src/MusicToppin/Danmaku.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/DanmakuTests.cs` | `run-tests.ps1` | 默认关闭自动投票；保留菜单让用户显式开启投票切歌 |
| T-102 | 切歌投票机制检查与加固 | 待评审 | 开发侧 | 投票去重、换歌/切策略/断连重置、阈值触发后防连跳正常；开启投票时明确提示会允许非点歌人集体切歌 | `src/MusicToppin/VoteSkipTracker.cs`、`src/MusicToppin/Danmaku.cs`、`src/MusicToppin/TrayApp.cs`、`tests/VoteSkipTests.cs` | `run-tests.ps1` | 与 T-101 的优先级关系在菜单和 README 写清 |
| T-103 | 每人队列上限（含正在播放），默认 3，可自定义 | 待评审 | 开发侧 | 队列中 + 正在播放的同一观众（按 UID 优先、昵称兜底）最多 N 首；默认 N=3；托盘可设 1/2/3/5/10/关闭限制/自定义；升级恢复队列不误截断 | `src/MusicToppin/RequestQueue.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/RequestTests.cs` | `run-tests.ps1` | 点歌恢复与本地测试参数单独豁免 |
| T-104 | 点歌人不在直播间播放时跳过，临时离开播放时已回来不跳过 | 待评审 | 开发侧 | 仅在已连接直播间且开播时启用；按进场/弹幕/礼物/SC/互动时间估算在线；在真正起播前最终判定，回来则保持播放；未观测到的点歌人保守不跳过 | `src/MusicToppin/Danmaku.cs`、`src/MusicToppin/ViewerPresenceTracker.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs` | `run-tests.ps1` + 估算单元测试 | **平台限制：B 站不推送普通观众离场、不提供全量在线名单**，只能活动估算；TTL 可配 |
| T-105 | 点歌列表点歌人/歌曲错位与编号一致性 | 待评审 | 开发侧 | 队列列表每行歌名、点歌人、平台来自同一 `QueueItem`；当前行与待播编号分离且和「切歌 N」的序号一致；行内垂直居中、签名包含当前行内容 | `src/MusicToppin/QueueListSnapshot.cs`、`src/MusicToppin/OverlayServer.cs`、`src/MusicToppin/TrayApp.cs`、`tests/QueueListSnapshotTests.cs` | `run-tests.ps1` | 同时修「无点歌时默认歌单下一首把待播数显示成 1」的问题 |

## 待评审队列

- 开发完成后提交 `dev` 并发起 3 个独立 code review（功能/权限/投票；队列上限/在线估算；列表一致性/回归/性能冗余）。
- 重点请评审侧确认：
  1. T-101 与 T-102 的优先级处理（`SkipRequester` 下开启投票切歌是否被视为对规则的显式覆盖）。
  2. T-104 基于活动时间估算在线的边界是否足够保守（未观测/未连接不跳过、起播前二次确认、默认 TTL）。

## 进度与验证记录

- 2026-12-22：开发侧完成 T-101～T-105 初版实现，本地从 `main`（v1.11.4 `498ec5b`）切到 `dev`。
  - 改动文件（代码）：`Danmaku.cs`、`VoteSkipTracker.cs`、`ViewerPresenceTracker.cs`、`RequestQueue.cs`、`Settings.cs`、`NowPlaying.cs`、`NowPlayingService.cs`、`OverlayServer.cs`、`TrayApp.cs`、`QueueListSnapshot.cs`；测试 `DanmakuTests.cs`、`RequestTests.cs`、`VoteSkipTests.cs`（未改）、`ViewerPresenceTests.cs`、`QueueListSnapshotTests.cs`、`OverlayTests.cs`、`TaskbarLyricsTests.cs`（未改）、`SmtcTimelineTests.cs`（未改）；`run-tests.ps1`、`README.md`、`CHANGELOG.md`、`docs/COLLAB.md`。
  - 验证命令：`powershell -NoProfile -ExecutionPolicy Bypass -File .\run-tests.ps1` → **418 通过 / 0 失败**；`powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` → 构建通过（当前产物仍为 v1.11.4 版本号，未 bump 发布版本）。
  - 请评审侧重点：
    1. T-101：默认/迁移强制 `SkipRequester` + 默认关投票切歌是否满足「非管理观众只能切自己点的当前歌」，以及用 `_currentOwnEntry.Started` 判断起播是否覆盖所有队列播放/回退路径。
    2. T-102：显式开启投票切歌后与 `SkipRequester` 的覆盖关系是否清晰可接受。
    3. T-103：上限计数是否包含 `Current` 且不漏掉恢复/SC 场景；`ignoreRequesterLimit` 使用范围。
    4. T-104：活跃度估算 + 起播前判定的平台限制与误跳风险，以及 `ViewerActive` 覆盖的 cmd 是否足够。
    5. T-105：`QueueList` 当前行+待播行同源生成、编号与「切歌 N」一致性、CSS 对齐。
