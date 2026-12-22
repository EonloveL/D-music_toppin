# 协作看板（开发 / 评审）

> 约定：任务状态只用 `待评审 / 待开发 / 开发中 / 待验证 / 已完成 / 阻塞`。
> 开发侧负责实现与本地验证；评审侧负责方案确认、独立 code review 与验收复核。

## 当前任务（本批 T-101～T-105，对应用户 2026-12-22 的 5 项需求）

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件 | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-101 | 非管理观众只能切自己点且正在播放的歌 | 待评审 | 开发侧 | 非房管仅在当前**已起播**队列项属于自己（非零 UID 相等）时可切；默认 `SkipRequester`；Schema<6 只把 `SkipAll(0)` 迁到 1，保留显式 `SkipAdmin(2)/SkipOff(3)` 不放宽；纯函数 `EvaluateSkip` 覆盖解析过渡/切歌 N/关闭策略 | `src/MusicToppin/Danmaku.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/VoteSkipTests.cs`、`tests/DanmakuTests.cs` | `run-tests.ps1` | 首轮 review 可发布；返修后已收紧迁移范围、补 `EvaluateSkip` 单测，待增量复核 |
| T-102 | 切歌投票机制检查与加固 | 待评审 | 开发侧 | 投票默认关闭；仅策略非「仅房管/关闭」且显式开启时生效，菜单文案按实际生效状态显示；去重、换歌/切策略/换房间/达阈值清零；同房间短暂断连重连保留票与 key（不丢票）；「切歌 N」不进投票；空 key/外部播放/过渡期提示 3s 限流 | `src/MusicToppin/VoteSkipTracker.cs`、`src/MusicToppin/Danmaku.cs`、`src/MusicToppin/TrayApp.cs`、`tests/VoteSkipTests.cs` | `run-tests.ps1` | 开启投票会覆盖「仅点歌人」限制，已在菜单（仅生效时显示）与 README 明示 |
| T-103 | 每人队列上限（含正在播放），默认 3，可自定义 | 待评审 | 开发侧 | `Current` + `_items` 同观众计数（UID 优先、无 UID 昵称 trim 忽略大小写兜底），默认 3；菜单初始非空且显示当前值；`TakeNext`/`RestoreCurrent` 在 `Current` 非空时不静默覆盖；豁免：`ignoreRequesterLimit:true`（升级恢复、本地测试、付费 SC） | `src/MusicToppin/RequestQueue.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/RequestTests.cs` | `run-tests.ps1` | **SC 口径（开发侧决定，待评审/用户确认）**：付费 SC 豁免每人上限（与 `allowOverflow` 防付费被拒初衷一致），普通弹幕点歌受限；README/注释/单测已统一。手动「上一首」前进暂存栈不计入 |
| T-104 | 点歌人不在直播间播放时跳过，临时离开播放时已回来不跳过 | 待评审 | 开发侧 | 开关开 + `IsConnected` + `LiveStatus==1` 才启用（`AwaySkipPolicy` 纯函数）；支持 `DANMU_MSG`、`INTERACT_WORD`、`INTERACT_WORD_V2`(protobuf pb)、`SEND_GIFT`、`SEND_GIFT_V2`(protobuf)、`GUARD_BUY`、`ENTRY_EFFECT`、SC（排除撤回）；严格 UID 优先；起播前终判，回来互动不跳；未观测保守不跳；默认 TTL 60 分钟（3–120） | `src/MusicToppin/ProtobufWire.cs`（新增）、`src/MusicToppin/Danmaku.cs`、`src/MusicToppin/ViewerPresenceTracker.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/ViewerPresenceTests.cs` | `run-tests.ps1` + 真实/合成 protobuf 样本单测 | **平台限制**：B 站不推普通离场、不提供全量在线名单，安静观众超 TTL 仍可能被误跳（默认调大到 60 分钟并在菜单/README 明示）；真机多观众场景待手测 |
| T-105 | 点歌列表点歌人/歌曲错位与编号一致性 | 待评审 | 开发侧 | 当前行与待播行统一来自 `QueueItem`；待播编号 1..N 与「切歌 N」一致；垂直居中；`qSig` 用 JSON 序列化防碰撞；迟到 `Preview` 不覆盖已 `ApplyResolved` 的项（UI 线程原子回写）；历史回退重解析同步 `QueueItem` 字段；`PageVersion=13` 全链路一致 | `src/MusicToppin/QueueListSnapshot.cs`、`src/MusicToppin/RequestQueue.cs`、`src/MusicToppin/OverlayServer.cs`、`src/MusicToppin/TrayApp.cs`、`tests/QueueListSnapshotTests.cs`、`tests/OverlayTests.cs` | `run-tests.ps1` + `build.ps1` | 首轮 review 阻断（Preview 覆盖）及中项（历史回退未同步）已修，待增量复核 |

## 待评审队列

- 首轮 3 个独立 code review 已完成（对象 `498ec5b..4a26bf1`）；返修完成后需对返修提交做增量复核（重点核对下列阻断/中项修复是否到位且无新回归）：
  1. T-104 阻断：`INTERACT_WORD_V2` protobuf 解析（`ProtobufWire.cs` + `TryParseViewerActivity` 精确区分 `cmd` 与 `:后缀`）。
  2. T-105 阻断：`ResolveQueueDisplayAsync` 迟到预览覆盖正式解析（改为 `_ui.Post` 内 `item.ApplyPreview` 检查 `!Resolved`）与历史回退字段同步。
  3. 非阻断口径确认：SC 付费点歌豁免每人上限（开发侧已定，同步了 README/CHANGELOG/COLLAB）；Schema 6 只收紧 `SkipAll`；同房间断连保留投票。
- 用户本批尚未明确要求立即发布 v1.11.5；复核通过后先向用户汇报并确认是否发版（发版时再 bump 1.11.5、重出 PDF/DOCX 手册、合并 `main`、打 tag 发 Release）。

## 进度与验证记录

### 2026-12-22 初版（提交 `4a26bf1`，基线 `498ec5b`）
- 完成 T-101～T-105 初版；`run-tests.ps1` 418 通过 / 0 失败；`build.ps1` 通过（版本号未 bump，仍为 1.11.4）。
- 首轮 3 份独立 review 结论：
  - Reviewer 1（T-101/T-102）：**可发布**（无阻断/高级问题）。建议：抽纯 `EvaluateSkip` 补测；迁移不应把显式 `SkipAdmin/SkipOff` 放宽为 `SkipRequester`；投票菜单在未生效时不应写「覆盖」；断连保留 `_voteSkipSongKey` 与票；过渡期/空 key 提示 3s 限流；XML 注释与测试类注释错位。
  - Reviewer 2（T-103/T-104）：**有阻断**。① `INTERACT_WORD_V2`（`data.pb` protobuf）被子串匹配当明文读 `msg_type` 导致普通观众进场/回房 100% 丢失（默认开离开跳过时核心场景失效）；② `SEND_GIFT_V2` 灰度 protobuf 礼物活跃缺失且 `ParseGift` 产出空礼物；③ `ViewerPresenceTracker` UID+昵称 OR 查询导致同名污染/未观测误判、多余 `ToLowerInvariant()` 分配；④ 默认 TTL 15 分钟对安静观众偏激进，建议 45–60；⑤ 两个新菜单初始 `Text` 为空串；⑥ SC 受上限拒绝与付费 `allowOverflow` 体验冲突；⑦ `TakeNext`/`RestoreCurrent` 覆盖 `Current` 边界、测试步骤不贴近生产、关键路径缺单测。
  - Reviewer 3（T-105/回归构建）：**有阻断**。① `ResolveQueueDisplayAsync` 迟到 `Preview` 在正式解析后覆盖 `item.Title/SourceLabel`，导致 `▶` 当前行整首显示错歌名/平台（高/阻断）；② 历史回退/前进重解析后未同步 `QueueItem` 字段（中）；③ `qSig` 分隔符可碰撞、`mtPv` 硬编码 `'13'`、真实 `ToJson`/`BuildLyricsStateJson` 测试缺口、未播放时 `切歌 N` 静默无提示、SC 失败无 `_lastRequestResult`/日志、README 387/495 等过期描述、`WizardForm` 投票文案、COLLAB 文件列表笔误（多列 `NowPlaying.cs` 等）。独立复跑确认 418/0 与 `build.ps1` 通过，`PageVersion=13` 与编号/同源行均验证通过。

### 2026-12-22 返修（开发侧本地验证）
- **协议与离开跳过（T-104）**：新增零依赖只读 `ProtobufWire.cs`（支持 wire type 0/1/2/5 跳过、10 字节 varint 溢出与长度越界防御、坏 base64 拒绝、兼容 `data.pb`/`data.data.pb`），解析 `INTERACT_WORD_V2`（uid=1, uname=2, msg_type=5 限定 1–6）与 `SEND_GIFT_V2`（`gift_list`=10 → `gift_name`=2, `num`=3）；`ParseGift` 同步支持 `SEND_GIFT_V2`，`ParseGift`/活跃度解析精确匹配命令名（允许 `:后缀`，不误吞 `*_V2`）；`ViewerPresenceTracker` 改为有 UID 只写/只查 `_byUid`、无 UID 才用 `_byName`（`OrdinalIgnoreCase`，去掉多余 `ToLowerInvariant`）；抽纯 `AwaySkipPolicy.ShouldSkip`，默认 TTL 改为 **60**（预设 15/30/60/90/120，自定义 3–120），菜单补充「人在长时间无互动也会超时跳」提示；`LiveStatus` 改 volatile + 鉴权后主动 `RefreshLiveStatusAsync()`；`ParseDanmaku` 与 `HandleBody` 增加畸形数据防御/兜底；菜单初始文本非空修复。
- **切歌与投票（T-101/T-102）**：`DanmakuPermissions.EvaluateSkip` 纯函数承接 `TryHandleSkipCommand`（含 `Disabled/Direct/Vote/Deny/NeedPlayback`）；`MigrateSkipPolicyForSchema6` 纯函数只收紧 `SkipAll`、保留 `SkipAdmin/SkipOff`、关闭旧自动投票；投票菜单与顶部汇总按 `CanVoteSkip` 显示有效状态与提示；`ConnectLive` 只在换房间时清票，移除 `OnLiveConnectionChanged(false)` 清票（换歌仍由 `PushOwnState` key 变化清零），过渡期提示与外部播放提示加 3s 限流；修正 XML 注释与测试类注释。
- **队列上限与 SC（T-103）**：`TakeNext` 在 `Current != null` 时返回 null，`RestoreCurrent` 在 `Current != null` 或 `item == null` 时返回 false；SC 入队显式 `ignoreRequesterLimit: true`（付费豁免），SC 拒绝分支补 `_lastRequestResult` 与 `Logger.Write`；菜单初始文本修复；README/CHANGELOG 统一豁免范围。
- **点歌列表（T-105）**：新增 `QueueItem.ApplyResolved` / `QueueItem.ApplyPreview`（后者 `Resolved==true` 时拒绝写入）；`ResolveQueueDisplayAsync` 在 `_ui.Post` 内调用 `ApplyPreview` 与 `RefreshOverlaySnapshot`（与 UI 线程正式解析原子互斥）；`PlayOwnHistoryEntryAsync` 重解析后与视频跟随分支同步 `QueueItem.ApplyResolved`；`qSig` 改 `JSON.stringify(qSigParts)`；`mtPv` 统一 `String(st.pageVersion)`；抽出 `OverlayServer.BuildLyricsStateJson` 供单测直接 `Json.Parse` 验证；未播放时 `切歌`/「切歌 N」统一走 `NeedPlayback` 限流提示。
- **验证结果**：
  - `powershell -NoProfile -ExecutionPolicy Bypass -File .\run-tests.ps1` → **516 通过 / 0 失败**。
  - `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` → 构建通过，payload 校验通过（版本号仍为 1.11.4，未 bump）。
- **改动文件（累计本批）**：`Danmaku.cs`、`VoteSkipTracker.cs`、`ViewerPresenceTracker.cs`、`ProtobufWire.cs`（新增）、`RequestQueue.cs`、`Settings.cs`、`OverlayServer.cs`、`TrayApp.cs`、`WizardForm.cs`、`QueueListSnapshot.cs`；测试 `DanmakuTests.cs`、`RequestTests.cs`、`VoteSkipTests.cs`、`ViewerPresenceTests.cs`、`QueueListSnapshotTests.cs`、`OverlayTests.cs`；`run-tests.ps1`、`README.md`、`CHANGELOG.md`、`docs/COLLAB.md`。
