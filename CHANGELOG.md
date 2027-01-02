# Changelog

## v1.12.10（2027-01-02）

### 平台歌曲 ID/链接点歌、歌手感知重排与网易云 EAPI v1 取流（T-143～T-145；OpenCode 三路审查返修、终稿复核与发版收口）

- **T-143 平台歌曲 ID/URL 点歌与歌手感知搜索重排（Antigravity `2631599`）** / **T-144 Spotify Track ID/URI/URL 点歌与重排（Antigravity `4965aaa`）**：
  - 网易云数字 ID（`id:`、`wy id:`、`wy` 前缀 ≥5 位纯数字）、QQ 数字 songid 与 songmid（`qq id:`、`mid:`、`songmid:`、`qq <songmid>/<songid>`）、网易云/QQ 单曲链接（`#/song?id=`、`m/song?id=`、`songDetail/`、`playsong.html?songmid=`、`/song/<id>` 等）按精确 ID 点歌；多音乐链接按文本出现顺序取最先有效一条，非法/冲突 ID 链接明确拒绝不回落搜 URL，`local`/`am`/`bv` 不被覆盖，显式平台与链接冲突拒绝；数字 ID 支持完整 `long` 范围与超长前导零归一。
  - Spotify `sp` + Track ID/`id:`/分享链接/URI、文案中段无 scheme 链接与中文句读收尾均精确识别，修复 `点歌 spotify:track:…` / `点歌 sp:track:…` 被旧前缀截掉 `spotify:` 的缺陷；解析逻辑下沉 `SpotifyClient.cs` 纳入单测；404/429/网络异常中文提示；统一 `id:<TrackId>` 冷却键。
  - 新增 `SongMatchRanker.cs`：歌名+歌手加权搜索重排与防错歌守卫——整串精确歌名优先（`Bad Guy`/`Stand by Me` 不被误拆）、空格猜歌手要求强匹配、纯版本词不作歌手、版本标记只扫歌名（`DJ Okawari`/`DJ Snake` 不降权）、短拉丁艺人禁子串（`IU` 不中 `Liu`）与 `feat.` 拆分、2619 对离线简繁折叠、严格幂等排序、单遍 O(n) 括号扫描；网易/QQ 搜索候选扩到 15 条并最多尝试 5 个候选；QQ 反查失败无 `HintTitle` 不盲播（防绕过黑名单与时长上限）；`QQMusic.LookupByIdOverride` 在测试中实际覆盖；songmid 去重与冷却改大小写敏感 `Ordinal`。
- **T-145 网易云 EAPI v1 取流、剔除冲突 `MUSIC_A` 与精确失败原因（Antigravity `805011c`）**：
  - 优先 PC 客户端 EAPI v1 `/eapi/song/enhance/player/url/v1`（`exhigh` → `standard`，AES-128-ECB + MD5，`e_r:false`），兜底旧版 `player/url?br=320000` 与 `outer/url`；Cookie 统一 `os=pc; appver=3.1.22`，带 `MUSIC_U` 时剔除游客 `MUSIC_A`，规范键名大小写、清理冲突 `osver` 与去引号。
  - OpenCode 返修：`-460` 风控立即止损并跳出候选循环（全程仅 1 次请求）、EAPI 传输失败不重打同路由 `standard`、仅传输失败且代理启用时才直连绕过（业务失败不直连）、恢复基线 `OuterUrl` 兜底资格（只看 `detailFee` 与旧版响应自身，修复 5 类基线可播新版失败的回归）且 `-460`/全传输失败不 outer、EAPI/旧接口/outer 超时收敛 8 秒并关闭 `Expect100Continue`、`PostEapi` 读回并按 `using` 释放非 2xx JSON 错误体（保留 HTTP 460 的 `code:-460`）、`AppendJsonEscaped` 补齐 `<0x20` 严格转义、`FormatPlayFailureReason` 分清网络超时/`-460`/`301`/数字专辑/VIP 三态/试听/无版权；失败原因全链按值 `out` 传递（`Resolve`/`ResolveById`/`ResolveWithDiag`/`TrayApp` 三元组）彻底消除全局静态串台与多候选覆盖，`DescribeResolveFailure` 来源守卫确保 QQ/B 站（含仅本地模式）/`Auto+Id QQ songmid` 绝不串网易原因；`TrayApp` 增解析取消令牌（切歌/停止/新解析取消旧任务）与 45 秒超时跳过保护；`TrayApp` 预览黑名单剔除覆盖 QQ `IsId`。
- **提交链、Review 闭环与代码冻结**：`8fb6ddf`（v1.12.9）→ `2631599` → `4965aaa` → `805011c` → **`081dec0a110e7016e72123f7d761e829fad52119`**（OpenCode 三路审查返修代码冻结，14 个 `.cs` 文件：8 生产 + 6 测试纯增 67 条断言，相对 `805011c` 旧断言 0 删改；相对 v1.12.9 测试 1504→1648 净增 144）。两轮首轮审查共 31 项 findings（含 H/M）在冻结前全部闭环或经原契约合理保留（跨语言拼音别名不返回错歌手同名曲，按既有测试 6/7/6d 锁定）；三位独立终稿复核对同一冻结 SHA `081dec0` **全部判「可发布」**（A 0B/0H/0M/3L、B 0B/0H/0M/3L、C 0B/0H/0M/2L），8 项非阻断 L 观察均已记入 README 与 COLLAB（不改冻结 SHA 以保持确认有效）。
- **测试与构建**：版本 bump 后唯一一次最终 `run-tests.ps1`（PS 5.1 隔离）**1648/0（exit 0）**，干净目录仅 `System32` PATH 独立 `unit-tests.exe` **1648/0**，玩家 JS 测试 PASS，测试与构建非回环 TCP/UDP = 0、HKCU 指纹 0 变化；唯一一次 `build.ps1` exit 0（stderr 0 字节）：`MusicToppin.exe` **2,615,808 B（2554.5 KB，`FileVersion 1.12.10.0`）**、`payload.zip` **5,941,679 B（5802.4 KB）**（25 个 `assets/outro` 精确集合，共 42 条目，与 `buildpp` 逐字节一致）、`MusicToppin-Setup.exe` **6,132,736 B（5989.0 KB）**（SHA256 `2367bbd28100997182258bf68cd38e020d1e49c24ab47d2a6daa27c4b6073fe9`）。手册 **69 页**通过 `PAGE_VERSION=31` 一致与硬门禁审计（exit 0，非末页最低填充 48.2%），重拍 `installer.png`（`v1.12.10`）并同步生成手册素材 `installer-crop.png`。
- **版本与兼容**：版本号 `1.12.10` / `1.12.10.0`，`DATE_DISPLAY="2027 年 1 月"`；`PageVersion` 保持 **31**（`OverlayServer.cs` blob 与 v1.12.9 一致），`OverlayServer.cs`/`build.ps1`/`run-tests.ps1`（相对 `805011c`）零差异；不覆盖已发布 `v1.12.9` / `v1.12.8` tag 与 Release。未对真实线上网易云/QQ/Spotify 接口做测试（EAPI 经 KAT/双 AES 库 42 组向量与回环 `PostEapi` 验证），真实账号 VIP/数字专辑/`-460` 与 QQ songid 反查表现需首次联网使用留意。


## v1.12.9（2026-12-30）

### v1.12.8 点歌列表显示热修复（hotfix / fix for 1.12.8；OpenCode 边界收紧、三路窄复核与发版收口）

- **浏览器源点歌列表显示修复（T-142）**：基于分支 `fix/ext-style-queue-list` 的修复提交 `85aed55`，OpenCode 边界补丁 `7faebfd` 与终稿代码冻结 **`de4612202e5f0fbd7631fae7780ec420352918b8`**。`QueueListEnabled` 默认关闭不变（未开启用户零画面变化）。
- **修复要点**：
  - `?ow=compact` 由全局隐藏改为**只对样式 3「守望先锋模式」隐藏点歌列表**，其它样式（含扩展样式 5–12）带参数也按开关显示；
  - 显式开启后空队列也显示「暂无点歌」与当前/下一首预告及点歌提示；有队列「… 还有 K 首」按未显示待播行准确计数；
  - 进入下播立即隐藏列表并清理状态，不再残留盖在下播画面上，退出下播恢复显示；
  - 矮源紧凑截条（≤300px 高前 5 行数据、≤160px 极矮源前 3 行数据，0 半行裁切，覆盖黑胶 261–300px 缝隙）与扩展样式窄源水平区间硬隔离避让（含 `?ow=compact` 典型 900×320、640×360 在默认 100% 缩放下 0 重叠；顶部 SC 自动下移让位）。
- **Review 闭环**：对 `7faebfd` R-B/R-C 可发布、R-A 0B/0H/2M/1L（`RA-R129-M1` 黑胶 261–300 半行缝隙、`RA-R129-M2` 900×320/640×360 默认缩放压卡）→ OpenCode 修复为 `de46122` → 三位原审查员终稿确认**全部判「可发布」**（R-A 0B/0H/0M/2L、R-B 0B/0H/0M/1L、R-C 0B/0H/0M/1L；非阻断 L 含用户拍板保留的 `RB129-L1` 来源标签文案与 R-C 同值属性微记录，以及 R-A 列出的外框/SC 浮层非阻断观察，均不影响文字可读与使用）。
- **测试与构建**：版本 bump 后唯一一次最终 `run-tests.ps1`（PS 5.1 隔离）**1495 → 1504/0（exit 0）**，干净目录仅 `System32` PATH 独立 `unit-tests.exe` **1504/0**，玩家 JS 测试 PASS；唯一一次 `build.ps1` exit 0（stderr 0 字节、0 warning/error）：`MusicToppin.exe` **2,559,488 B（2499.5 KB，`FileVersion 1.12.9.0`）**、`payload.zip` **5,904,463 B（5766.1 KB）**（25 个 `assets/outro` 精确集合，共 42 条目）、`MusicToppin-Setup.exe` **6,095,360 B（5952.5 KB）**（SHA256 `BE43CF33EF0A06A13ABFF22389A133B697C5AE7E95B8FDF7A405D725A4527FE3`）。手册 **67 页**通过 `PAGE_VERSION=31` 一致与硬门禁审计（exit 0）与关键页目检；Release 固定 4 资产（安装包 + PDF + DOCX + 离线 ZIP）。
- **版本与兼容**：版本号 `1.12.9` / `1.12.9.0`，`PageVersion` **31**（升级自动刷新 1 次保留原 URL 参数，美术与接口缓存键全同步为 `?v=31`）；不覆盖已发布的 `v1.12.8` tag 与 Release。未在 OBS 内置 CEF 实机对点歌列表做长时间挂机与真实直播间长测；普通非扩展样式在极窄小源请自选不压卡片的角。


## v1.12.8（2026-12-29）

### 新增与改进（Antigravity 开发 T-138～T-141，OpenCode 三路 review / 返修 / 终稿确认与发版收口）

- **下播新增 4 套风格，扩展至 10 套（0–9）**：风格 6 `白大理石 · 鎏金浮雕`（`ea45abe`）、风格 7 `赛博朋克 · 雨夜霓虹`（`ea45abe`、`38cde7b` 霓虹招牌与高楼闪烁）、风格 8 `夏日清凉午后`（`b7d4efc`、`e95bcbe` 富士写实海边檐廊与薄荷收音机）、风格 9 `治愈猫咖 · 喵呜茶话会`（`b7d4efc`、`e95bcbe`、`8d9ba58`、`9a0440e`）。桌面下拉与手机 H5 主机页同步为 10 套（H5 10 按钮 ≥44px），幕布仍仅风格 1。
- **猫咖 6 品种水彩立绘与 4 帧动作图集（`fd30104`）**：大橘、布偶、三花、暹罗、英短、奶牛 6 品种，每品种配 1 张 960×220 RGBA 四帧水彩动作图集（走 A / 走 B / 起跳 / 跃落）；`Assets/outro` 共 **25** 个美术文件，`build.ps1` 同步为 25 项精确白名单与 zip 集合断言。
- **OpenCode 返修与终稿固定跑位收口（`5059859` → `b32fff8` → 中间 `59ab252` → 代码冻结 `7d1e2d1`）**：
  - 首轮返修 `5059859`：四类弹幕行底部等厚透明 `border-bottom` 防露字、风格 6 标题单行与顶部 `#d6b04c`、封面 `.ok` 显隐与静态图 404 隐藏、雨幕 `ot7RainA/B` transform 动画、猫咖去定时器改 400ms 轮询节拍、`ShouldClearCurtainFeedback`、`build.ps1` 白名单门禁、`PageVersion` 29→30。
  - 按用户产品设计决定：彻底移除猫咪上下品种/动作文字标签（`.ot9-cat-tag` 0 残留，`b32fff8`），保留 4 帧动作图集动画并改为**离线核验的固定轮换跑位**（`7d1e2d1`）：5 拍固定剧本、三段腿 `onDone` 严格串行接力（同一时刻最多 1 只猫在跑、在飞猫 rAF ≤1、零运行时路径搜索与瞬移兜底），`footY` 脚底 Y 连续插值消除落地跳变；`<680px` 矮视口原地轻弹换班；`fillSimpleQ` 改 `limitBottom` 亚像素整行裁剪（修 `RA-R2-M1`），雨幕 `inset:-440px`（修 `RC2-L1`）。

### Review 与测试构建

- **三路 review 闭环**：首轮 R-A 0B/4H/3M/4L、R-B 可发布（0B/0H/0M/6L）、R-C 1B/0H/3M/2L；`5059859` round-2 R-B 与 R-C 可发布、R-A 0B/0H/4M/1L；终稿冻结 `7d1e2d1` 经三位原审查员窄复核**全部判「可发布」**（R-A 0B/0H/0M/0L、R-B 0B/0H/0M/0L、R-C 0B/0H/0M/1L 仅非阻断可选优化观察）。
- **测试**：版本 bump 后唯一一次最终 `run-tests.ps1`（PS 5.1 隔离）**1478 → 1495/0（exit 0）**，干净目录仅 `System32` PATH 独立 `unit-tests.exe` **1495/0**，玩家 JS 测试 PASS。
- **构建与产物**：唯一一次最终 `build.ps1` exit 0（stderr 0 字节、0 warning/error）：`MusicToppin.exe` **2,520,576 B（2461.5 KB，`FileVersion 1.12.8.0`）**、`payload.zip` **5,899,471 B（5761.2 KB）**（含精确 25 个 `assets/outro` 文件，共 42 条目）、`MusicToppin-Setup.exe` **6,090,240 B（5947.5 KB）**（SHA256 `00095E128FD5C509B782E6B65A8EA3259CE9A769B177C3600C95FC44B7506D66`）。手册 **67 页**通过 `PAGE_VERSION` 一致性与硬门禁审计（exit 0）与关键页人工目检；Release 固定 4 资产。
- **兼容与边界**：`OutroStyle` 默认 0 不变、旧值原编号保留（0–9，非法夹紧回 0），下播与幕布状态不落盘；`PageVersion` 30（从正式 28 或中间 29 升级均 reload 1 次并保留 URL 参数）。未在 OBS 内置 CEF 实机长时间标定画质/码率与真实直播间多日挂机，非推荐矮视口（<680px 高）猫咖按设计原地换班。


## v1.12.7（2026-12-27）

### 新增与改进（Antigravity 开发 T-136 / T-137，OpenCode 三路 review / 返修 / 终稿确认与发版收口）

- **样式 5 液态玻璃封面卡真液态折射与色散高光边框（T-136，`d0d47af`）**：新增 `#e5Bg` 封面背景层、SVG `#hudLiquidRefract` 湍流位移折射透镜（`backdrop-filter: url(#hudLiquidRefract) blur(12px) saturate(195%)`）与色散棱镜渐变边框；文字层在透镜上方不扭曲；接入专辑封面背景与光斑过渡。
- **桌面 HUD 拖动位置同步至大画布浏览器源（T-137，`26e836c`，除守望先锋样式 3）**：桌面浮窗工作区归一化位置经 `hudPosX`/`hudPosY` 下发，浏览器源按视口定位并支持 SC 自动避让。

### OpenCode review 返修与打磨（提交 `ff1accf` 与非阻断打磨 `04dde51`）

- **位置同步默认关闭与开关补齐（安全默认）**：`Settings.OverlayHudPosSync` 持久化（`ReadInt`/`WriteInt` 对称，缺键默认 `false`），托盘「样式 → 同步桌面浮窗位置到大画布源（守望先锋除外）」可勾选开关；`HudPosSync` 由全局设置与样式支持度共同决定。默认关时真实 Edge 对比 v1.12.6 基线 **96/96 组卡片位置 0 像素差、0 新重叠**。
- **URL 参数与自动视口规则**：`?syncPos=0` 最高优先关闭；`?syncPos=1` 单源开启（需 `≥640×360` 避开小源 `@media` transform 冲突，不受全局关限制；样式 3/下播/`show=false` 恒拒）；未传参随全局开关，自动开启仅 `iw≥1024 && ih≥600 && iw>ih`（排除 `800×600`、`640×360`、竖屏等）。`SupportsOverlayPositionSync` 限合法 0–12 非 3，越界 `Style` 输出 `hudPosSync:false`；`ComputeNormalizedPosition` 改 double 运算防极端 `int` 溢出。
- **防重叠纯函数布局求解器与 DOM 落位**：C# `ComputeHudSyncLayout` 与 JS 同构实现，联合卡片/上一首/内部提示堆栈、全局歌词、SC（尊重 `?sc`）、队列 4 角与 toast 最小化重叠；无空间时 `lyr-suppressed` 隐藏外部歌词不压卡，外部歌词本就隐藏时不增删 `lyr-suppressed`；toast 用 6 锚点 + 7×7 网格按原始重叠/间距/顺序选位并以 inline 定位脱离 `sc-top` 瞬移；队列角恢复用 `prevState`（下播传 `null` 也正确还原首选角）；样式 0/1/2 以 `#card` 锚定不受内部 toast 高度变化跳动。先写 CSS 变量后切启用类 + 首激活单帧 `hud-pos-noanim`（60ms 一次性 token 定时器移除）消除 `(20,20)` 滑翔。
- **样式 5 两端对比度、等比与封面切换**：桌面模糊缓存改为匹配目标宽高比的缩略图并 `object-fit:cover` 等比居中裁切源矩形、预合成焦散层（单次 `DrawImage`），红圆宽高比 `2.128 → 1.04`；桌面 scrim 移至弧面反光后并提强度、文字 alpha 提高、`DrawTimePair` 支持光晕阴影（新增 4 向环绕阴影），桌面文字带 P05 对比度白封面 ≥5.90/亮黄 ≥6.52；浏览器 `#ext5.has-cov-bg .ext-lg-lens` 加深色压暗渐变、`brightness(.95)`、文字 alpha 提升、`-webkit-backdrop-filter` 前置不覆盖标准 `url()`（Edge 实测折射像素位移仍生效）。已释放封面 `IsUsableCoverBitmap` 防御回退、Clip `try/finally` 恢复、缓存异常 `blur` 释放；`extSetCover` 去共享 `extLastCoverNonce` 改按单图 `src`/`data-cnonce` 幂等与迟到回调守卫，跨样式换歌封面正确刷新。
- **TrayApp/HudForm 集成细节**：`SetStyle` 末尾刷快照；解锁/显隐/离屏/绿幕切换显式刷快照；隐藏解锁 Toast 文案修正为已解锁说明、`ShowHud` 重置交互时间且隐藏期 `CheckRelock` 跳过；`HudForm.LogicalLocation` 用 `_hasOffscreenBackup` 修复 `(0,0)` 离屏恢复哨兵冲突；`ReleaseResources` 注释明确同 UI 线程契约；`run-tests.ps1` 注释更新；`PageVersion` 升至 **28** 全量同步，单测覆盖全部 7 处美术 `?v=` 精确版本、闭合引号防串行借用与 v24–v27 残留拒绝。

### 测试与构建

- 3 路独立首轮 review（R-A 0B/1H/5M/6L、R-B 0B/1H/1M/7L、R-C 0B/1H/3M/6L）→ OpenCode 返修 `ff1accf` → 原三位窄复核全部「可发布」→ 非阻断打磨 `04dde51` → 三位原审查员终稿确认全部「可发布」。单测 `run-tests.ps1` **1478/0**（较 v1.12.6 净增 33 项断言），无 Node 纯净 `PATH` 自包含单跑 **1478/0**，玩家 JS 测试 PASS；多组独立 C#/JS 差分（最高单组 32,000 组含退化尺寸全域）0 不一致。
- `build.ps1`（唯一一次最终构建）：`MusicToppin.exe` **2,152,960 B（2102.5 KB，`FileVersion 1.12.7.0`）**、`payload.zip` **2,969,328 B（2899.7 KB）**、`MusicToppin-Setup.exe` **3,160,064 B（3086 KB）**。手册 65 页过 `PAGE_VERSION=28` 硬门禁审计（非末页最低填充 ≥48.2%）。未执行安装器 `/S` 或卸载，用户真实注册表与数据目录零改动。
- 未实测边界：`backdrop-filter: url(#...)` 已在 Edge 159 实测生效并带纯模糊兜底，未在 OBS 内置 CEF 实机长测画质/码率；未在真实多屏环境做长时间物理拖动主观测试（几何 fuzz 与 Edge 矩阵覆盖）。


## v1.12.6（2026-12-26）

### 新增与改进（Antigravity 开发 T-132～T-135，OpenCode 独立 review / 返修 / 实测与发版收口）

- **点歌数据统计看板与 AI 年度报告提示词（T-132）**：托盘「弹幕点歌 → 点歌数据统计与 AI 报告…」与历史窗互开按钮（单例）；5 档时间范围（默认本年度）+ 可选主播/房间名、4 KPI、榜单/提示词/摘要三 Tab，一键复制提示词/摘要、导出 `.md` 报告与 CSV 明细。
- **年度点歌长期日志与 BV 解析标题 / B 站 UID / 直播场次升级（T-133）**：独立 `%LOCALAPPDATA%\MusicToppin\request-stats-log.tsv`（≤50,000 条、UTF-8 TSV、原子替换写入、首启过滤占位种子导入），记录真实歌名歌手/BV、锚定 UID、场次与开播时长与 CSV 明细导出。
- **复古影院幕布开关动画与第 6 套下播风格（T-134）**：风格 1 幕布 1.6s 开合动画（拉开/合上即点即切，桌面设置窗风格 1 按钮与手机 `/api/action/outro/curtain` 同步）；新增风格 5 `中古奇幻 · 冬日壁炉` 冬日壁炉框架（羊皮纸弹幕与附魔留音匣雏形）；`OutroStyle` 扩至 0–5、手机 `/api/action/outro/style` 严格 0–5。
- **写实美术打包、附魔留音匣播放器与风格 5 美术定稿（T-135）**：6 张写实美术资源进 `assets/outro` 随 `build.ps1`/`payload.zip` 打包安装；近景红砖石墙烟囱与红砖壁炉前景合成、火漆羊皮纸、留音匣唱片徽章/歌名/歌词进度与吟游诗人点歌册、法术火星光尘动画；附魔留音匣替换初版留声机方案。
- **OpenCode review 返修与安全/口径/视觉收口（提交 `422f4e2` 与非阻断打磨 `8533f06`）**：
  - **持久化与防数据丢失**：原子 `File.Replace`/`Move`（`MoveFileEx` 回退）取代 `File.Copy` 非原子覆盖；同内容读校验去写减少写冲突；`LoadFromFile` 持 `FileIoLock` 读共享流并返回枚举（`FileNotFound`/`Loaded`/`LoadFailedKeptMemory`），0 字节/仅表头/全无效/大面积撕裂（坏行 ≥10）/独占锁保留内存绝不种子覆盖；`TrayApp` 仅 `FileNotFound` 才种子导入并原子保存。编码只按 BOM 识别、无 BOM 固定 UTF-8 不回退 GBK（个别坏字节 U+FFFD 保其余行）；字段入库单行规范化，反斜杠与孤立代理可逆转义，剥离直接 `Deserialize` 首字符 BOM；深拷贝防外部篡改；种子单锁原子过滤非占位记录；CSV 公式与负号算术注入加 `'` 中和（保留纯负数与短横文本）；校验日期范围未来上界；场均分子只含有场次记录；确定性峰值、场次最小开播时间、空昵称不顶掉已知昵称、BV 占位标题可被真实标题替换、深拷贝快照。
  - **观众与提示词隐私/注入安全**：外发 AI 提示词观众榜不拼完整 UID（空昵称兜底「（昵称缺失）」，本地摘要保留 UID），按实际锚定情况写诚实规则并披露无 UID 人数误差；观众榜只列 `Uid>0` 组，排除手动/遥控标签与本地测试；摘要注明 BV 与手动次数可重叠及百分比统一分母、成功起播口径；`CleanPromptField` 单行化与结构分隔/列表编号中和并按长度上限截断（平台 Top 15）；非年度封面章节用范围名；滚动 300 兜底与长期 50,000 上限分开文案。
  - **起播时机、落盘性能与场次**：统计移到 `PlayAsync`/视频跟随成功起播后（失败不记、重播当前与历史回退不重复计），手动 BV 历史照旧记录而统计分离；后台单飞 `Task.Delay(1500)` 合并落盘（零常驻 Timer）+ 退出同步兜底，去掉入队/回填冗余 `Reload`；场次在 `LiveStatus != 1` 与 `LiveEnded` 清理、单调秒戳防同秒碰撞且保持 `room:unixSec` 格式与 WS 断线重连稳定。
  - **WinForms 与交互**：统计窗与历史窗布局幂等防重入、订阅 `Layout`/`ClientSizeChanged` 消除 `Scale` 二次缩放重叠、最小宽 760 消除底栏 2px 溢出；`Reload` 加跨线程守卫；自写 Win32 剪贴板写入总阻塞 <150ms 友好处理锁定且句柄内存无泄漏（含 `GlobalLock` 失败防御）；非下播点幕布按钮提示预设生效条件。
  - **服务端与叠层前端**：`AssetCache` `OrdinalIgnoreCase` + 512 软上限；`ReadRequest` 滑窗查 `\r\n\r\n` 支持头与 body 同包秒回 405/200；`/assets/outro` 空白/省略 Host 403、拒首尾空白文件名，冷读完整性校验防半截缓存与 0 字节断连并补 `nosniff`。三类弹幕垂直透明 border 消除半行露字；闭合幕布层消除黑缝与流苏交叉且帘体过渡/层级不变；羊皮纸 `551:860` 等比使火漆圆章正圆且文字在安全区；`has-custom-bg` 亮背景风格 1/0 增强对比度（风格 1 正文中位 6.04、风格 0 11.45）；720p 留音匣标题无孤字。`PageVersion` 24 → **25** 四处与 `?v=25` 同步。
- **质量与验证**：`run-tests.ps1` **1363 → 1445/0**（无 Node 纯净 `PATH` 单跑 `unit-tests.exe` 亦 1445/0）；`run-player-js-tests.ps1` PASS；`build.ps1` **0 警告 0 错误**：`MusicToppin.exe` **2,045,440 B（1997.5 KB，`FileVersion 1.12.6.0`）**、`payload.zip` **2,948,212 B（2879.1 KB）**、`MusicToppin-Setup.exe` **3,139,072 B（3065.5 KB）**。3 路全新独立 review（首轮 R-A 0B/0H/1M/6L、R-B 1B/3H/6M/9L、R-C 0B/1H/5M/6L）→ OpenCode 逐条返修 → 原三位审查员窄增量复核先对 `422f4e2` 均判「可发布」，合入非阻断打磨后对最终代码提交 `8533f06` 终稿确认亦**全部判「可发布」**。未执行安装器 `/S` 或卸载，未触碰用户运行实例与真实注册表/数据目录。


## v1.12.5（2026-12-26）

- **下播本地循环视频背景与 Range 流式分发（T-130）**：
  - 下播背景支持本地视频（MP4/M4V/WebM/MOV ≤300 MB，推荐 H.264 MP4 或标准导出 VP8/VP9 WebM 放本地磁盘）或图片（PNG/JPG/JPEG/WebP/BMP ≤20 MB）；视频 `<video muted loop playsinline>` 原生静音循环播放、不输出声音。
  - `/outro-bg` 视频直接从磁盘流式分发，支持单区间 HTTP `Range`（206/`Content-Range`/`Accept-Ranges`/HEAD 无正文/越界 416）；与 `/video/stream` 统一 `ResolveRange` 规则：多区间（逗号）与重复 `Range` 头忽略回 200 全量、`bytes=-0` 与 `start>=total` 一致 416、`start>end` 与语法畸形/`+` 号忽略回 200、后缀/结束位置夹紧到文件末尾；Content-Type 去 CRLF 防注入。文件共享打开不锁死，共用最多 16 并发流 worker；Host 白名单与非 GET/HEAD 限制不变。
  - 非下播不预载视频；退出下播/切图片/清空背景立即 `pause` 并移除 `src` 卸载，不在后台偷跑；`outroBgNonce` 全分支单调递增，避免清空后重载撞号漏换背景。
  - 编码不支持或文件失效时自动回落夜空渐变；叠加层 `<video>` 解码错误向本机 `/outro-video-error` 上报一次（仅收错误码 2–4、按 nonce+code 30s 去重），写日志并触发不抢焦点桌面轻提示（`UiToast`）建议转码，保存反馈也附编码提示；不加载 WebView2 预检。
- **5 套下播画面风格与手机遥控切换（T-131）**：
  - 新增 0 苹果液态玻璃（默认）/ 1 复古影院剧场 / 2 深夜黑胶电台 / 3 全画幅留白 / 4 日系明信片 / 拍立得 共 5 套下播主题（与普通样式 0–12 互斥隔离）；所有动态文本 `textContent` 防 XSS。
  - 桌面下播设置窗新增风格下拉（点「保存设置」生效落盘 `OutroStyle` 0–4，默认 0 老用户升级不变）；手机新增 `/api/action/outro/style`（HostOnly、严格整数 0–4 校验，受限链接 403），H5 新增「下播画面风格」5 按钮卡（移到队列上方、点击立即生效并同步桌面下拉、按钮全称统一 `min-height:44px`、360px 无横向溢出、busy 防连点、Admin 隐藏）。
  - 托盘与手机开启下播确认弹窗改为显示当前所选风格名；设置窗支持 WebP 说明占位图与缩略降采样、原背景文件失效自动清空并保存其余设置、图片按 DPI 降采样预览。
- **审查返修与自适应加固（OpenCode 独立返修）**：
  - 修复首轮 R-A 阻断项（`outroBgLastNonce`/`applyOutro` 在 `apply` 内每拍重置导致视频每 400ms 重 `load()` 卡死）、退出下播视频后台续播、5 风格长文案/720p 水平重叠与越界切底、style 0 弹幕溢出压标题、每拍无差别重建 5 套 DOM 等；修复 R-B 多区间截断/Range 边界不一致/路径非法字符抛异常；修复 R-C 设置窗跨 DPI 布局越界与最小尺寸提示压反馈。
  - 标题 `-webkit-line-clamp` 整行省略、正文整行 `line-height` 倍数高度封顶，超长按 `data-compact` 两档缩字号，720p 紧凑媒体查询；亮背景压暗与深色弹幕胶囊提升可读性；弹幕列表按可用高度整项容纳、徽标显示缓存总数（≤24）。
  - `PageVersion` 19 → **20** 四处同步（旧 v17/v19 页升级自动刷新一次并保留查询参数）。
- **质量与验证**：
  - `run-tests.ps1`：**1347 → 1363 项全部通过 / 0 失败**（纯 C# 离线自包含）；`tests/run-player-js-tests.ps1` PASS；`build.ps1` **0 警告 0 错误**：`MusicToppin.exe` **1,912,320 字节（1867.5 KB，FileVersion 1.12.5.0）**、`payload.zip` **2,181,422 字节（2130.3 KB）**、`MusicToppin-Setup.exe` **2,372,096 字节（2316.5 KB）**。
  - 三路全新独立 review（首轮 R-A 1B/2H/4M/4L、R-B 0B/0H/1M/5L、R-C 0B/0H/2M/4L）→ 逐条返修并补回归测试 → 三位原审查员窄增量复核最终均判**「可发布」**（R-A 判「可发布」、R-B 判「可发布」、R-C 判「可发布」）。真实 Edge CDP 视频连续播放/退出卸载/循环/nonce/错误上报/40 组布局矩阵、真实回环 Range 原始字节与并发、手机 H5 360px 与离屏 WinForms 多倍缩放实测通过。
  - 未实测边界：未在 OBS 实机做视频码率主观流畅度标定、未在真实物理手机实机点按（用 Edge 360px 移动仿真 + 回环 HTTP 权限测试覆盖）、未执行安装器 `/S` 或卸载；视频编码以浏览器内核支持为准，推荐 H.264 MP4 / VP8/VP9 WebM。零新增第三方 DLL/NuGet、零新增常驻 Timer，`net48 + C# 12`。

## v1.12.4（2026-12-25）

### 新增与改进（Antigravity 开发 T-125～T-129，OpenCode 独立 review / 返修 / 实测与发版收口）

- **视频点播（BV）独立音量与最高 200% 软件增益（T-125）**：
  - 托盘「播放控制 → 视频点播音量」：跟随点歌音量（默认，`VideoVolume=-1`）/ 静音 0% / 40%~100% / 120%~200%（增益）/ 自由调节 0%–200%。仅作用于 B 站 BV 视频，独立保存不污染普通点歌音量（`PlayerVolume` 始终夹在 0–100）。
  - 默认跟随语义保持旧版：应用播放器路径跟随点歌音量；「跟随视频」窗自出声缺省保持小窗 100%（不因升级变小）；显式 0–200% 两路生效。自由调节弹窗未改值直接关闭/Esc 不再把「跟随点歌音量」写死为固定值。
  - 播放中跨 100% 阈值（直连 ↔ 纯增益 Web Audio）调音量防抖换路（`Task.Delay(180)`，非 Timer），**保留当前播放进度与暂停态**，无需重播；降回 ≤100% 切回原生直连并旁路软限幅；`PlayCoreAsync` 支持起始位置/暂停态并同步备用流重试；双 `<audio>` 隔离保持（原生 `a` 永不 `createMediaElementSource`）。
  - 修复限幅曲线域错误：Web Audio `WaveShaper` 曲线输入域固定 [-1,1]（旧按 [-2,2] 生成导致小信号额外 ×2）；改为规范 [-1,1] 域、拐点 `T=0.75` / 上限 `C=0.95` / `oversample='2x'`，压缩路径 `trim.gain=1.6` 保持小声压补偿量级；真实 WebView2 实测 160% 增益 RMS=0.39584（理论 0.396）、换路 1.3s→2.4s 不重头、暂停态换路保持暂停、响度路径 RMS 0.521。
  - `/video` 页仅当 AudioContext 真正 `running` 后才绑定 `MediaElementSource`；suspended/resume 被拒时保持原生 `<video>` 音量并缓存失败标志，避免整路静音且调低音量无法恢复（Node VM 仿真验证）。
- **默认歌单时间指数权重随机（T-126）**：
  - 新增第三档轮播模式「时间权重随机（越久越易抽中）」，托盘菜单、管理窗下拉与手机遥控主机页三处同步。**全新安装默认该模式；老用户升级保留原模式**（注册表已有 0/1/2 原样保留；旧配置缺该键按顺序播放兼容；`MultiPlaylistConfig` 构造默认顺序用于旧配置迁移）。
  - 权重 `ell = -tau / max(|Δt|,1s)`（`tau=1800s`）经对数域 log-sum-exp 归一（无 NaN/下溢/全 0）；刚播曲短时间几乎抽不到、越久越易抽中、未播优先；`PeekNext` 预告锁定与 `excludeTrackKeys` 本轮失败排除一致。
  - `RecordLastPlayed` 移出 `ConsumeNext`，只在 `StartNextDefaultSongAsync` 真正 `PlayAsync` 成功且 generation 未变后写入；历史重播与「重播当前」成功也刷新；失败/被跳过/被抢占候选不再污染；`ClearAllTracks` 刷新歌单缓存保留衰减记忆（新增 `ClearLastPlayedHistory` 显式清理）；`playlist-last-played.tsv` 改 `File.Replace` 原子落盘（≤1000 条）。
- **SC 自动插队 + 本场付费礼物 / 上舰下一次点歌插队（T-129）**：
  - 所有 SC「点歌」自动进入 SC 插队层（同级 FIFO，当前曲不打断）；「置顶」仅保留 📌 标记不再额外提前；`updateSuperChat` 改按 `id|pinned|priorityTier|song|color` 动态签名刷新（延迟解析歌名/层级变化实时更新）。层级：SC(2) ＞送礼(1) ＞普通(0)，同级 FIFO；`InsertByPriority(..., bool? pinned)` 仅显式传值才改 `Pinned`，自动插队不再误标置顶（⚡ vs 📌 在托盘队列/QueueManager/LiveConsole/Remote H5/Overlay 全端区分）。
  - 本场送礼插队默认开启但仅**金币付费礼物与上舰**计资格（`DanmakuGift.IsPaidGift`：up 必计；gift 需 `price>0` 且 `coin_type!="silver"`；无价格信息的 V2 protobuf 包从严不计，免费礼物不可刷资格）；每位观众每场 1 次不叠加（UID 优先，无 UID 按昵称忽略大小写兜底）；不豁免权限/冷却/防重/每人上限/队列 20/黑名单/时长/离开跳过。
  - 资格入队成功 `TryConsume` 才消耗并写 `QueueItem.UsedGiftPriority/Uid/Name/Epoch`；`GiftPriorityTracker` 增加场次 epoch 与 `Refund`（同 epoch 才恢复）；`_queue.Changed` + `UpdateQueueMenu` 扫描 `SweepGiftPriorityItems` 与各失败分支显式 `RefundGiftPriorityIfUsed` 幂等退还（解析失败/黑名单/时长预览与终检/本地文件丢失/离开跳过/播放异常/被抢占 stale/队列管理窗/直播台/遥控/撤回/切歌 N/清空队列等所有未播成移除路径）；起播成功 `ConfirmGiftPriorityItem` 核销；`DanmakuClient.LiveEnded`（LiveStatus 1→0，覆盖 PREPARING/STOP_LIVE_ROOM_LIST/状态刷新）与断开/换房/关开关触发 `Reset()` 并推进 epoch 防跨场残留；关闭开关同时清 pending 资格。
  - 热更新快照升级为 11 段 item：新增 `ItemPriorityTiers` / `ItemPinnedFlags` 平行数组（旧 9 段按 SC ID 推导兼容），保存/恢复保留送礼/SC 插队层级与显式置顶；`RestoreQueueAfterUpdate` 对恢复的送礼项标记 `UsedGiftPriority`（当前场仍可退款）。
- **点歌历史追溯与一键拉黑 / 移出（T-128）**：
  - 新增「弹幕点歌 → 点歌历史追溯（快捷拉黑）…」窗口与 `RequestHistoryStore`（最多 300 条，UTF-8 TSV 原子替换保存，损坏行跳过且不清空现有内存；`Clear`/拉黑/移出/窗体刷新联动）。
  - 改为**入队成功即记录**（占位查询串），预览/正式解析后原地回填真实歌名/歌手/平台/精确 ID 或 BV 号，无版权/时长拒播/离开跳过等入队后未播成请求也可追溯拉黑；不含未命中口令的聊天与默认歌单。
  - 一键拉进优先精确 ID/BV（保留大小写，本地曲目不误判 QQ），无 ID 退回歌名关键字，不切断当前播放；移出命中歌名子串/歌手等宽规则先弹清单二次确认（默认取消）；支持多关键词筛选（歌名/歌手/BV/ID/点歌人）、仅看已拉黑、双击/右键快速切换、复制 ID/BV、清空历史确认（不影响黑名单）。`%LOCALAPPDATA%\MusicToppin\request-history.tsv`。
- **下播感谢模式与液态玻璃叠层 + 手机遥控扩展（T-127）**：
  - 托盘「播放控制 → 下播感谢模式（停接新单）」开启（确认默认取消）/退出；「样式 → 下播感谢模式设置…」设置可选背景图（PNG/JPG/JPEG/WebP/BMP ≤20 MB）、主标题（≤80 字）、正文（支持换行 ≤320 字）与启停；标题/正文留空保存恢复默认，截断不拆 emoji 代理对；退出下播不依赖背景图校验（背景图删除/改名也能退出）；下播开启状态仅内存永不落盘，重启自动回直播模式。
  - 开启后停接新点歌（弹幕/SC/本地测试/手机遥控代点，`_outroMode` 前置拦截并提示即将下播）；当前曲与已入队待播继续播完，`ContinuePlayback` 增加下播收尾 guard：队列播完后不再自动续播新的默认歌单曲目，`PushOwnState` 不再预告默认歌单下一首；主播手动控制/历史回退/手动 BV 仍可用。
  - OBS 浏览器源（建议 1920×1080）下播叠层：液态玻璃折射背景 + 左侧 3D 折叠弹幕墙（最近 24 条实时滚动）+ 中部感谢主标题/正文 + 右侧当前播放（封面/歌词/进度）与待播队列；`z-index:100` 盖过 toast；开启时隐藏普通卡片/OW/黑胶/样式 5–12/歌词/列表并自动带上队列，退出恢复；全部动态文本 `textContent` 防 XSS；`/outro-bg` 仅本机 Host（非本机 403），无图/失效 404 回退夜空渐变。
  - 手机遥控：主机页新增默认歌单三档轮播切换（与电脑端同步）与「下播感谢与收尾控制」防误触卡片（默认折叠；展开 + 勾选确认 + 长按 1.5 秒 + 二次确认弹窗默认取消）；`/api/action/playlist/mode` 与 `/api/action/outro` 服务端 HostOnly（受限链接 403 零副作用）、`outro` 强制 `confirm==true`；下播期间手机代点拒绝并提示；状态快照/队列项新增 `playlistMode/outroMode/priorityTier` 且受限角色能力关闭。
- **审查与验证（如实记录）**：
  - 第 1 路独立（音频/歌单权重/送礼与 SC 插队）完成首轮审查：0 阻断 / 2 高 / 6 中 / 5 低，已全部对照返修（含审查中发现并修复的 `WaveShaper` 规范曲线域问题）；**第 2、3 路审查员与第 1 路增量复核因外部子代理 5 小时配额上限中断**，由 OpenCode 按同口径独立完成第 2/3 路源码/安全审查与修复（下播退出被背景图卡死、SC 横幅动态签名、`/video` 挂起静音、历史入队即记录、原子保存、下播后默认歌单续播、代理对截断等），并以单测 + 真实 WebView2 PCM + Node 仿真 + 真实 Edge CDP 实测验证。
  - `run-tests.ps1`：**1298 → 1338 项通过 / 0 失败**（纯 C# 离线自包含）；`tests/run-player-js-tests.ps1` PASS；`build.ps1` **0 错误 0 编译警告**：`MusicToppin.exe` **1,712,640 字节（1672.5 KB，FileVersion 1.12.4.0）**、`payload.zip` **2,151,638 字节（2101.2 KB）**、`MusicToppin-Setup.exe` **2,342,400 字节（2287.5 KB）**。
  - 实测：隔离 WebView2 PCM（1.6× 增益 RMS=0.39584、换路进度连续、暂停态保持、响度路径 RMS=0.521）；Node 路由/视频页仿真（曲线对称/零 DC/旁路 lim/无并联双路/`a` 永不绑定/suspended 不绑定保持原生音量）；真实 Edge CDP（下播叠层显隐、`/outro-bg` 200/403、XSS 纯文本、⚡/📌 区分、稳定轮询、零 JS 异常）。未实测：真实 B 站直播间礼物 `price/coin_type` 全形态抓包、OBS 实听 200% 音色与下播叠层最终观感、安装器 `/S`/卸载（保护用户运行实例）、VIP 曲 200% 实听。
  - 兼容性：默认配置向后兼容（`VideoVolume=-1`、`GiftPriorityEnabled=true` 仅付费礼物计、老用户 `PlaylistPlayMode` 缺键保留顺序、下播不落盘、历史/衰减记忆缺失空初始化）；零新增第三方 DLL/NuGet、零新增常驻 Timer；`net48 + C# 12` 无 record/init/required；`PageVersion` 15 → 17，旧 OBS 源升级自动刷新一次。

## v1.12.3（2026-12-25）

### 新增与改进（昨晚三项新功能 OpenCode 三路独立 review / debug 返修与发版收口；另记录 T-116 真机验收）

- **自定义单曲时长上限（T-122，`弹幕点歌 → 单曲时长上限`）**：
  - 默认 **0 不限制**，预设 5/6/8/10/15 分钟与自定义 0 / 1–120 分钟整数；弹窗 DPI 缩放、错误红字两行不省略、父菜单与「当前值」同步回显。产品口径拍定为**方案 A「整曲预审拒播」**：超过 N 分钟的点歌整首不播、自动跳下一条（不是到时截断），**正在播放的歌曲不追溯**。
  - 时长来源补全：`Preview` 网易云精确 ID（抽可注入查找钩子）与网易/QQ 搜索候选回填 `Duration`；BV 轻量预览 `Bilibili.PreviewView` 只请求 `/x/web-interface/view` 不取 `playurl`（消除原 BV 预览恒 null 死分支）；本地曲库 `ResolveLocal`/`PreviewLocal` 与纯文件头解析 `LocalAudioDuration`（WAV/RF64 含 `ds64`/FLAC/M4A/MP3 含 Xing/VBRI，元数据缓存，不整文件读、UI 无同步 IO）使观众「点歌 local」真正受上限约束（注意 `点歌 local` 属普通观众，不吃本地测试豁免）。
  - 两道防线避免误删：预览提前出队仅限精确匹配（ID / BV / 显式本地或纯本地/本地优先 Auto 的确定性本地匹配）；普通在线关键词与普通在线优先回退本地统一留起播前终检按最终选曲判定。拒绝走 `RequestQueue.ReleaseRejectedItem` 仅回滚仍等于本次入队时间戳的冷却并释放 Current/每人名额（不误清后续新记录），清 SC `Pinned`/`Song` 横幅，`++_requestResultEpoch` 写最近结果，通过独立的 `#overlayToast` 让全 13 款样式都可见；文案原因前置、时长向上取整（`Math.Ceiling`）、长标题截断。
  - 历史/手动/热更新一致性：「上一首 / 下一首」历史采用**两阶段只读预选 `PeekFirstAllowedFromTop` + 后台 fresh 重解析与 fresh 时长终检全通过后在同一同步块 `CommitRemoveTop` 提交**——早退/代次取消栈与 `Started` 零变化，确认提交后循环弹出不可用历史项并合并一条提示（不中断当前播放、不卡死栈顶、不造成两栈重叠或丢歌；全部超限清不可用项后返回 false 走正常兜底）；手动 BV / `--play-bv` 按本地测试开关口径（默认豁免），恢复基线先停后解析避免旧曲自然结束顶掉代次，时长拒绝/解析失败后清 `_manualPlaybackPending` 再 `ContinuePlayback()` 保证续播不空场（catch 清标记也加代次守卫）；`QueuePersistence` 向后兼容 7 段 `item` / 10 段 `current` 并可选存 SC ID / 本地测试标记，恢复当前续播项设 `SkipDurationCheck` 保住 `_resumeSeekSeconds` 且在终检通过后（含视频跟随分支）立即消费。
- **应用内播放器响度均衡（T-123，`播放控制 → 响度均衡（动态压限平滑音量）`）**：
  - 默认关闭，`HKCU\Software\MusicToppin` DWORD `LoudnessNormalize` 持久化并回读校验（写盘失败回滚内存值与菜单勾选并提示失败）；Toast 开/关均写明「下首/重播起…」，开关统一**下一首/重播起生效**（`SetLoudnessNormalizeAsync` 只改标志不动当前图，JS `setLoudnessNormalize` no-op）。文案与手册如实标明是**动态压限平滑音量（非逐曲 LUFS 归一）**，只作用应用内 `WebView2Player`（网易/QQ/本地/应用播放器出声的 BV），不影响外部 SMTC、Spotify 客户端或跟随视频小窗自出声；纯显示切开关不提前 `EnsurePlayer` 加载 WebView2。
  - 双 `<audio>` 隔离修复 CORS 静音与假路由：原生 `<audio id="a">` 永不调用 `createMediaElementSource`；专用 `<audio id="normA">` 进 Web Audio 图（`src → compressor(-18dB, knee 18, ratio 4) → trim(0.8) → WaveShaper 软饱和(峰值上限约 0.85 ≈ -1.4dBFS) → master(__lastVol) → destination`），`normA.volume=1` 主音量后置解耦压限，0 音量精确静音；切路停并卸载非活动元素、`__playSeq` 防旧 play reject 误伤新歌、直连与停止时 `AudioContext.suspend()`；`playAudio` 返回真实 `isNorm` 同步 `_activeUseNorm`（含主备重试）；本地歌均衡开启时 `RegisterLocalFile` 直读文件流支持 Range/HEAD。
  - `PlayerPageServer` 重构传输与安全：手动逐跳 301/302/303/307/308（≤5 跳，每跳重设完整 Chrome UA、B 站链锁定 Referer/Origin 或网易 Referer、`AddRange` Range），`IsSafeRedirectTarget` 限 http/https、禁 userinfo/localhost/.local/跨源环回/私网/link-local/IPv4-mapped IPv6 绕过（不回传外部 Location、不带 Cookie）；`FirstByteBudgetMs=4500` 总首字节预算（超时回 504 走备用，看门狗卡住也先试一次备用）；严格 `TryNormalizeSingleRange` + `AddRange`（后缀 `-N`、开放 `N-`、定长），非 2xx close 分帧转发真实 body 并透传 416 `Content-Range`，HEAD 无 body；3s 头读取总时限、连接 32/流 8 信号量上限（满即拒绝/503）、Accept 退避、`Poll` 检测下游断开主动 `Abort` 上游（实测约 0.1–0.3s 中止）、`Dispose` 关闭活动 socket/请求并限时等待（实测在真实转发中 23–35ms 返回）。查询 `%XX` 校验 400、严格 Host/Origin 校验、固定状态短语与 header 清洗、无 CORS、`nosniff`/`no-store`。
  - 设备路由验证与回退：`setSink` 按实际出口只测 `AudioContext.setSinkId`（`preferNorm=true`）或 `a.setSinkId`（`preferNorm=false`）的 Promise，默认设备传 `''`；C# 以 `_sinkGate` 串行化并核本次返回 token 原子轮询 `__sinkToken` + `__sinkDone`（上限约 2s，不再固定盲等 120ms）。均衡 `AudioContext` 出口失败时参数化抑制 `SinkFailed`（无共享字段竞态），回退原生 `a` 按原选设备原声播放，仅原生 sink 成功才发「按原选设备播放」轻提示（不清除 CABLE 等持久化配置；原生也失败则走基线 `SinkFailed` 回默认）；运行时无 `AudioContext.setSinkId` 缓存 `_normSinkUnsupported` 后续直接走原生直连。重播 `RewindAsync` 模式未变直接 `Seek(0)` 复用缓冲（避免重拉与过期重下跳歌），模式变化才重新解析最新直链并完整起播；过渡期 `_playTransitioning` + `_current=null` 拦截暂停/继续/重播/seek 防 T-116 暂停标志与实际声音错位。
- **8 款新播放器样式（T-124，编号 5–12）与样式基建**：
  - 新增液态玻璃封面卡(5)、灵动岛音浪胶囊(6)、极简电影字幕(7)、日系杂志侧标(8)、逐字流光歌词(9)、无框 LED 点阵灯牌(10)、经典 GameBoy LCD(11)、Hi-Fi 荧光管功放屏(12)，桌面 GDI+ 与浏览器源同步支持；`PageVersion` 升为 **15** 触发 v1.12.2（v14）旧页自动升级一次（VM 验证 v14→v15 只 reload 一次并保留 query）；`HudStyleInfo`（13 名称/Clamp/`GetFlags`/`HasBuiltInLyrics`/`HasMotionBars`/`ShouldLoadLocalLyrics`）、远程/手机 0–12 校验与 H5 `STYLE_NAMES` 同步。
  - review 返修：启动 `_hud.SetStyle(_settings.Style)` 修重启回退样式 0；`OverlayState` 输出 `playedCount`/`timelineEstimated` 让样式 8/11 显示真实编号；5–12 内置歌词尊重浏览器源 `lyricsEnabled`（关闭时回退歌名/状态不叠全局歌词），本地 `.lrc` 与在线歌词在 5–12 正确加载；新增 `<body>` 直属 `#overlayToast` 让样式 4/5–12 toast 真正可见并处理切换隐藏、SC（顶部/底部）与 toast 的小源组合避让 CSS；绿幕下 5/6/7/10 底框不透明、透明模式角像素 alpha=0；4 处 `g.Clip` 改 `using var` + `HudStylesRenderer.ReleaseResources` 退出幂等释放字体缓存；扩展样式不启动 `_animTimer`；样式 9 `MeasureString` 改 `NoWrap` 与绘制一致、`DrawRightText` 补省略；`QuickControlPanel` 显示当前 13 款选中样式名（前 5 卡快选说明）、`WizardForm` 补 13 款与尺寸/固定配色说明。`OverlayServer` CSS 规则均限定 `body.style-ext`，样式 0–4 选择器与行为未污染，样式 3 仍是唯一 `BrowserOnly`。
- **T-116 用户真机验收**：用户反馈 **「T-116验收通过，功能正常」**（2026-12-25 记录到 `docs/COLLAB.md`，此前已随 v1.12.2 发布）。
- **三路独立 review 与真实环境验证**：
  - 样式（R-A）、音频（R-B）、时长与集成（R-C）首轮三路独立 review 均判需返修（R-A 0 阻断/1 高/6 中/5 低；R-B 1 阻断/1 高/4 中/3 低；R-C 0 阻断/6 高/8 中/7 低），经多轮返修与窄范围增量复核闭环，**三路最终增量复核均判「可发布」**（样式 R-A、音频 R-B、时长与集成 R-C；最终代码提交 `2e57e1e`）。
  - `run-tests.ps1`：**976 → 1148 项通过 / 0 失败**，纯 C# 离线自包含（不依赖 Node；单测 exe 在无源码目录且 `PATH` 不含 Node 下实测全过）；播放器 JS 行为测试独立在 `tests/run-player-js-tests.ps1`（需 Node）。`build.ps1` **0 错误 0 编译警告**：主程序约 **1518 KB**、安装包约 **2251.5 KB**（版本 `1.12.3`）。无新增第三方 DLL/NuGet、无新增常驻 Timer。
  - 真实 WebView2（隔离 UDF，扬声器音量置 0 静音，AnalyserNode 挂 `__lim` 测真实 PCM）验证：初始 OFF 不建 AudioContext、压限 PCM 非零、`createMediaElementSource` 只绑 `normA`（只建 1 ctx）、seek Range 206、开→关中/跨源切换恢复直连有声、6 轮 HTTP 代理与跨源直连交替无串流、真机 `AudioContext.sinkId`/`a.sinkId` 精确等于所选设备 ID、非法设备透传 `NotFoundError`、旧 token 慢 setSink 不冒领成功。真实 Edge CDP 验证 0–12 免刷新互斥切换、`NO.23`/`STAGE 23`、`lyricsEnabled` 开关、全 13 样式 toast 可见且与卡片 0 重叠、480×240 下 SC（底部/`?sc=top`）+toast+卡片三者两两 0 重叠、SC+队列+卡片在 1920×1080 零重叠、零 JS 异常。匿名只读公网（不带 Cookie、每响应 ≤2KB）实测会跳 PCDN 的 `upos-sz-mirrorhw/mirrorhwo1` 旧自动跳转 5/5 **403**、新代理 5/5 **206** 且 2KB 完整音频字节。
  - 未实测项（如实声明）：本机无 VB-CABLE 虚拟声卡、未接 OBS 实听电平标定（路由与压限 PCM 信号已验证）；未用真实物理手机重测本轮样式/代点（T-116 上轮已获用户真机验收通过）；未用用户登录态 Cookie 做 QQ/网易 VIP 曲均衡听音（公网测试均匿名只读小 Range）；未执行安装器 `/S` 或卸载（保护用户正在运行的实例与配置）。


## v1.12.2（2026-12-24）

### 新增与改进（Antigravity 开发 T-116，OpenCode PRD / 三路独立 review / debug 返修与发版收口）

- **局域网手机扫码遥控点歌台（T-116）**：
  - 托盘「播放控制 → 局域网手机遥控…」新增非模态深浅主题设置窗：默认关闭，开启后展示主机链接 / 助播受限链接二维码与明文链接、可选局域网地址、换新链接与安全提示；首次启用有安全确认与 Windows 防火墙提示，不自动改防火墙、不要求管理员权限。
  - 独立局域网 HTTP 服务仅绑定选定 RFC1918 私有 IPv4（端口 4830–4839 顺延，避开叠加层 4681–4750 与本地音频 4760–4820）；关闭/退出立即停止监听并关闭连接；重启或换新链接重新生成 token；既有 `127.0.0.1` 叠加层与 DNS rebinding 防护保持不变。
  - 手机端 H5 自包含（零外链/零第三方库，360px 竖屏无横向滚动、44px 触控区），每 2 秒轮询、后台暂停、断网退避重试、写操作防重复提交；token 只放 URL fragment、用自定义请求头携带，不落盘不进日志。
  - 主机链接（全部权限）：查看直播/当前播放/进度/队列/最近弹幕；代点歌；队列上移/下移/置顶/移除/清空（二次确认默认取消）；上一首/下一首/重播；暂停/继续（仅应用内音频，外部播放器/B站视频不支持）；音量 0–100；5 种样式；桌面浮窗显隐（守望先锋模式自动禁用并提示）。助播 / 受限链接（仅同 Wi-Fi）：只可查看、代点歌及队列单曲管理，主机专属路由服务端强制 403。
  - 手机代点歌沿用现有本地点歌解析/入队链路，不经过切歌/撤回/Spotify 指令处理器；不受观众点歌权限/冷却/每人上限，仍受队列上限 20、视频点播开关、本地测试黑名单开关约束；Requester 为「手机遥控 / 房管遥控」；手机端暂不支持 Spotify 代点。
  - 安全与协议：写操作强制 `POST` + token + 严格 `Origin`/`Host` 校验 + 写限流（10 次/5 秒）+ 读限流（10 次/秒）+ 鉴权失败锁定；请求体 16KB/请求头 8KB 上限、请求头/体阶段总时限 3 秒防 slowloris；CSP/nosniff/no-referrer/X-Frame-Options/no-store、无 CORS/cookie；状态 JSON 白名单与 H5 全 `textContent` 防 XSS；JSON 严格尾检、Content-Type 仅 `application/json`（可带 `charset=utf-8`）、重复关键头拒绝；超时/关闭/换 token 后排队动作按代次/截止时间丢弃。
  - 修复稳定性和体验：QR 格式信息坐标错误（原码不可扫，已按 ISO 标准修复并由 OpenCV 实解 + 参考矩阵单测验证）；暂停态重播/无历史上一首自动恢复并重置看门狗进度基线；暂停/继续等待脚本结果并返回真实失败；Pause/Resume 失败不回滚标志；设置保存回读校验失败回滚、切网卡失败保留旧监听与 token、启动监听失败回写关闭；二维码按最小尺寸重绘不裁切、URL 两行全宽显示、复制按钮明确区分；H5 确认框默认取消、音量 0 显示静音、音量滑块防抖/串行、旧轮询 epoch 丢弃、畸形 fragment 提示不误用旧 token。
- **独立 review、返修与验证**：
  - 三路独立 review（安全/网络、UI/线程/播放器、需求/集成回归）首轮均判「需返修」；OpenCode 逐条返修后三路增量复核通过；首轮抓出的阻断问题为二维码不可扫（已修并实测可解码）。
  - `run-tests.ps1`：**888 → 976 项全部通过**（新增 QR 格式/参考矩阵、慢头/慢体、HTTP 限流、超时迟到结果、房管全主机路由 403、重复头/严格 Content-Type/JSON 尾检、重绑保留 token 等回归）；`build.ps1` **0 错误 0 编译警告**：主程序约 **1334.5 KB**、安装包约 **2209.5 KB**（版本 `1.12.2`）。
  - 离线实测：WinForms 窗口默认/最小尺寸布局与字体释放、OpenCV 实际解码 host/受限二维码（123–164px、4 模块白边）；Chrome 移动模拟 360px 视口无横向滚动、44px 触控区、XSS 仅文本显示、清空确认默认焦点取消、畸形 fragment 提示、房管受限页隐藏主机区。未在真实物理手机通过 Wi-Fi 实扫（受环境限制），建议用户安装后用同 Wi-Fi 手机扫码验收；应用运行实例与真实注册表在开发/验证期间未改动。
- **兼容性**：默认配置（未启用手机遥控）下与 v1.12.1 行为一致，旧配置缺失新键安全读取为关闭；无新增第三方 DLL/NuGet、无新增常驻 Timer。

## v1.12.1（2026-12-24）

### 新增与改进（Antigravity 开发 T-121/T-113/T-114，OpenCode 开发 T-120 review 修复、三路独立 review / debug 返修与发版收口）

- **视频按需缓存与视频小窗画质（T-120，用户提交 + OpenCode 独立 review/debug 返修）**：
  - 新增托盘「播放控制 → 视频小窗画质」：**360P 省流 / 480P 标清 / 720P 高清（默认）**，切换对下一首/重播的视频生效（当前小窗不闪断）；旧画质的后台预下载自动停止并让出下载通道。
  - **按需省流**：没有添加活跃 `/video` 浏览器源时 BV 点歌只播音频、不预下载视频（不建缓存也不占带宽）；添加并激活 `/video` 源后才按所选画质缓存小窗；「跟随视频」模式无活跃源时自动回退应用播放器发声，`VideoSound` 按本首生效模式锁定不双声道。
  - 修复 review 抓出的：画质缓存键与下载取流传入错位导致串档（缓存项锁定显式 Quality 快照）；切画质被旧 720P 全量下载阻塞 20s 返回 503 回退官方 iframe（前台 `/video/stream` 优先队列 + 后台任务块级合作取消）；失败任务按引用相等移除不误删并发重建新任务；长阻塞 `/video/stream` 从 ThreadPool 迁到限量专用线程（心跳 `/state` 最大延迟由 20.5s 降到 ~34ms）；`Dispose` 主动关流 socket 并用总预算 Join；先成功打开缓存文件再写 200/206 头；BV 格式门禁 + URL 编码；小窗流 URL 锁定会话 `qn` 防切档后手动 seek 换文件；`/state` 识别旧版 `/video` 页的 Referer 心跳（热更新升级无需手动刷新 OBS 源），新小窗页支持 `pageVersion` 自刷新；回退 iframe 画质跟随当前档位；起播提前推送快照并行加载小窗。
- **只登录 QQ 音乐时裸点歌优先走 QQ（T-121）**：
  - 只登录 QQ 音乐（应用内登录或客户端可播会话导入）时，不写前缀的「点歌 歌名」优先走 QQ 音乐，候选搜索 / vkey 取流与「qq 歌名」完全一致；QQ 全部候选取不到流才兜底网易云（含游客免费曲）与 T-112 本地曲库兜底；都登录仍网易云优先、QQ 兜底。
  - 解析成功后**不原地改写原始 `Source=Auto` 请求**（`DedupeKey` 与重试/历史恢复语义稳定，按最新登录态动态路由）；`点歌 id:123` 始终按网易云数字 ID 解析，**绝不误当 QQ songmid**；`Preview` 与正式解析首选平台一致；`SourceLabel` 未解析时显示「自动」；解析失败提示按真实 QQ 优先链路说明，不再误导为「网易云是游客身份」。
- **自定义点歌口令与触发词别名（T-113，仅点歌口令）**：
  - 托盘「弹幕点歌 → 点歌口令与别名设置…」新增深浅主题设置窗：主触发词可留空（默认「点歌 / 點歌」）或填写 1–12 字符替换默认；额外别名 1–5 个（每行一个或逗号/顿号分隔）；最长口令优先、严格分隔符/平台头/BV 匹配防误触（「点歌姬」「点关注」「点的炸鸡」「DJ小姐姐」「DJqqabc」均不触发），默认配置与 v1.12.0 既有解析 100,500 组差分模糊零差异。
  - 弹幕与付费留言 SC 统一认当前生效口令（SC 特权 / 置顶 / 客套话保护一致，SC 仍禁裸平台前缀）；本地测试框、状态窗「测试点歌」、解析失败提示与「最近点歌」均按当前口令动态适配，不再硬编码「点歌」。
  - 禁用冲突词覆盖撤回同义词（取消 / 删歌 / 删除 / 撤销 / remove / del）与 sp / spotify，防止点歌口令被撤回或 Spotify 处理器截胡误删队列歌曲；口令内禁止空格/冒号/竖线/逗号/顿号/分号，重复别名明确红字拒绝（不静默丢弃）；保存后回读校验落盘，失败红字提示并回滚旧配置不假报成功；字体显式释放无 GDI 增长泄漏。
- **多歌单合并 / 随机播放 / 定时换歌单（T-114）**：
  - 托盘「默认歌单 → 多歌单与轮播设置…」新增管理窗：支持最多 10 个网易云 / QQ 音乐歌单混排（链接/纯数字 ID 自动识别平台、同平台 ID 归一化去重、Uri 严格校验 Host 防伪装域名）、上移/下移/移除/清空与后台异步拉取歌单名；旧单歌单配置仅在首次加载时严格按 legacySource 自动迁移为列表第 1 项；`MultiPlaylistInitialized` 保证清空列表后重启不复活旧 ID。
  - 轮播模式：「顺序播放（默认，跨歌单循环）」与「随机洗牌（不短重复，窗口 `min(20, 池/2)`、池 2 交替、池 1 循环）」；`PeekNext` 锁定「下一首」预告与实际起播一致（点歌插队/失败跳过除外）；托盘菜单与已开设置窗双向同步，保存仅在影响选曲的配置变化时失效并立即重锁预告与刷新 HUD/Overlay。
  - 定时换歌单默认关、最多 4 条不重复 `HH:mm` 规则、惰性判定（零新增常驻 Timer，切下一首才生效、绝不打断当前歌/不抢点歌队列，跨午夜按最后一条延续）；指定时段歌单为空/拉取失败回落整个歌单列表。
  - 失败保护：单曲取流失败按既有规则跳过（单轮排除已失败候选最多尝试 10 个不同候选，不误触熔断）；整轮全失败或歌单全部拉取失败进入 5 分钟暂停（到期自动恢复 / 队列回切恢复 / 菜单「恢复默认歌单（清除暂停）」一键恢复）；每个歌单独立 60 秒失败冷却 + 同歌单在途加载任务合并；多歌单（≥2）隐藏旧「使用网易云/QQ 音乐歌单」菜单统一单一事实源；管理窗最小尺寸 740×604 下按钮/复选框/下拉均完整可见，字体显式释放。

### 质量与验证

- 需求书 `docs/dev-spec-next-batch.md`；`run-tests.ps1` 单元测试 **729 → 888 项全过**；`build.ps1` **零编译警告**通过：主程序 `MusicToppin.exe` 约 **1188.5 KB**、安装包 `MusicToppin-Setup.exe` 约 **2170.5 KB**（版本 `1.12.1`）。
- 独立 review 与 debug：T-120 三路独立 review（R-A/R-B 最终判「可发布」，R-C 初审问题已修复并由回环 HTTP 单测覆盖；R-C2 增量复核因外部配额中断）；T-121 独立 review 判「可发布」（低项 D-L1/D-L2 已修、D-L3 保留现状）；T-113 / T-114 分别由独立审查员审查并完成返修（布局锚点、SC 口令、撤回同义词、熔断恢复、预告锁定、加载冷却、最小尺寸裁剪等；增量复核因外部配额中断，由 OpenCode 独立 WinForms 自检 harness 覆盖）。
- 既有规则零回归：切歌严格二字与切歌 N、四档模式与投票、权限、队列上限与 SC 特权、离开跳过 TTL 30 分钟、黑名单、本地曲库、安装 `/S` 与覆盖回滚、卸载清理安全、HUD 绿幕/透明/穿透与任务栏歌词。
- 不破坏向后兼容：新功能默认配置下与 v1.12.0 行为一致（黑名单默认空、严格防重默认关、本地目录默认空、黑胶无封面回退经典、画质默认 720P、自定义口令默认留空、默认歌单默认顺序/定时关）。

## v1.12.0（2026-12-23）

### 新增（Antigravity 开发，OpenCode 独立 review / debug / 发版收口）

- **列表深色/浅色自绘滚动条（T-110）**：队列管理、直播点歌台待播列表、黑名单管理与本地曲库列表统一使用跟随界面主题的自绘纵向滚动条（无原生白色滚动条轨道），完整保留列表自绘选中行底色、左侧主题色强调竖条与置顶行警示色。支持滚轮、轨道翻页、滑块拖动、键盘上下/PageUp/PageDown/Home/End 滚动同步；歌曲/内容列弹性收口保证最小窗口下「平台」「置顶」列不裁切、不出现底部白色横条；无新增常驻计时器、不对 ListView 调用 `SetWindowTheme`。
- **点歌黑名单与严格同曲防重（T-111）**：
  - 托盘「弹幕点歌 → 点歌黑名单」新增「管理黑名单…」自绘窗口与快捷「把当前这首歌加入黑名单」。支持三种规则：**歌名关键字**（可限定平台）、**歌手关键字**、**精确歌曲 ID**（网易云数字 ID、QQ songmid、B 站 BV，支持粘贴歌曲链接 / `id:` 自动识别，大小写敏感保留原值）。
  - 默认对普通弹幕与付费留言（SC）点歌同时生效（「黑名单对付费留言(SC)生效」可关）；本地测试点歌默认豁免（可单独开启约束以测试规则）；观众可见画面拦截提示默认开并带 3 秒节流（SC 被拒不受节流影响，且不会残留「📌 已置顶」点歌横幅）。
  - 采用「入队预检 + 起播前真实元数据终检」两道防线：歌手关键字或精确 ID 在点歌入队后查出真实歌手/ID 也能拦截，**保证命中黑名单的歌曲不会出声播放**；命中后自动跳过继续下一首（连续跳过不死循环、不抢占新歌）。黑名单普通弹幕在预览阶段不做多候选误删（防止「候选 1 无版权但歌手被拉黑、候选 2 为正常歌手可播」的能播好歌被误删）。
  - **拉黑不自动切断当前播放**；升级热更新恢复的队列豁免黑名单；主播手动 BV、默认歌单轮播与历史重播不受拦截。支持在黑名单管理窗增删、多选删除、合并去重导入 txt（兼容 UTF-8/GBK 与中文标签）与导出 UTF-8 txt（中文不乱码）、一键清理待播队列命中项（加轻提示）；保存失败会保留警告提示不被后续提示覆盖。
  - 新增独立开关「严格防止重复点同一首歌（跨关键词查重）」（**默认关闭**，不改动原有 5 分钟冷却与队列去重）：开启后只要当前在播或待播队列里已有同一首歌（跨 `wy`/`qq` 前缀、`id:` 与歌名关键词已回填映射、歌手+歌名组合识别），即使超过 5 分钟也拒绝重复点，不误杀《晴天娃娃》等不同歌。
- **本地音乐曲库点歌与在线无版权兜底（T-112）**：
  - 托盘「弹幕点歌 → 本地音乐曲库」提供「本地曲库管理…」「重新扫描本地曲库」、三档模式单选与「指定平台（wy/qq）失败时也用本地兜底」开关。支持添加多个本地文件夹（可选含子目录，自动跳过 junction 防循环），后台扫描 MP3 / FLAC / WAV / M4A（不支持 APE/WMA，不做转码），自动读取标签或解析文件名 `歌手 - 歌名`，索引本地持久化，**扫描建索引不加载 WebView2**、不删除硬盘文件、不锁死文件句柄。
  - 指令：`点歌 local 歌名` / `点歌 本地 歌名`（支持 `点歌 local：歌名` / `LOCAL:晴天` 冒号写法；**不支持裸 `local 歌名`** 防英文闲聊误触）。三档模式：①**在线优先，失败自动本地兜底（默认）** ②优先本地，找不到再走在线 ③仅用本地曲库；默认显式 `wy`/`qq` 前缀尊重观众指定平台不跨本地（可用开关开启指定平台失败也兜底）。
  - 高置信防错配匹配：优先原曲与歌手消歧，宁缺毋滥不误配《晴天娃娃》，**观众没明确点伴奏时绝不把《晴天 (伴奏)》等无人声纯伴奏兜底播出来**；支持查询「晴天 Live」匹配括号版本。
  - 本地音频由独立的本机回环（`127.0.0.1`）流式服务提供（端口自动顺延、只按索引哈希 ID 映射文件、防目录穿越与伪造 ID、Host 白名单校验，与 OBS「直播叠加层」开关完全解耦——开关叠加层或切换样式不断流），支持 HTTP Range 拖动进度（206/416）与精确时长进度显示。
  - 支持同名 `.lrc` 本地歌词（UTF-8 / UTF-16 / GBK 自动识别、行首缩进与逐字标签清洗），不联网搜词，接入现有浏览器源歌词叠层与任务栏歌词；切到无歌词歌曲立即清空旧歌词；歌词 key 使用哈希指纹不暴露本地磁盘路径。
- **黑胶卡片专辑封面与斜探构图（T-115，仅黑胶卡片样式）**：
  - 黑胶卡片有专辑封面时切换为「**前层正立方形封面封套 + 后层黑胶唱片斜向探出约半张（从封套取出感）**」，封面正立不转、露出的盘面纹理与高光随播放旋转（暂停停转），文字在独立圆角信息面板中显示不压封面/盘面。桌面非绿幕保留通透质感（无整窗灰底残留），绿幕模式纯 `#00FF00` 背景无半透明边。
  - 托盘「样式 → 黑胶探出方向（仅黑胶卡片）」可选 **自动（默认）/ 左上 / 右上 / 左下 / 右下**：桌面自动模式按浮窗所在屏幕象限（左上/右上/左下/右下区域）决定探出方向，切换方向或有无封面窗口位置与尺寸稳定不跳动，贴屏幕四边/四角时探出圆盘不被屏幕边缘裁切。
  - 封面来源覆盖外部播放器 SMTC 缩略图（本地流读取，异常独立容错不干扰标题刷新，切回外部自动补刷）与本应用内网易云/QQ 点歌与默认歌单封面元数据；下载在后台异步进行**不阻塞起播**，内容哈希单调版本号保证浏览器源快切歌不串旧封面；无封面、加载中、下载/解码失败时回退原有经典黑胶圆盘样式（桌面与浏览器源均保持原布局）。
  - 浏览器源保持默认 **`440×240`** 尺寸与 **`PageVersion` 13 → 14**（OBS 旧页面自动刷新），`?vinylDir=tl|tr|bl|br` URL 参数可手动指定浏览器内探出方向（`auto` 默认右上）；修复并验证了 `440×240` 小源下歌词显示位置与滚动、SC（顶部/底部）、点歌列表（四角紧凑显示）组合避让互不遮挡，其他四种样式画面与叠加层完全不受影响。
- **全新 Liquid Glass 应用图标**：更新为深色玻璃质感圆角方砖 + 霓虹圆环多分辨率图标（16/24/32/48/64/256 px），主程序、托盘、安装包与卸载器统一使用新图标。

### 质量与回归验证
- Antigravity 按序分 4 个提交开发（`T-110 → T-111 → T-112 → T-115`），OpenCode 进行三路并行独立 code review 与实测（含真实硬件 `mouse_event` 滚轮 A/B、WebView2 元素矩形与 canvas 像素采样、SC 横幅状态与并发导入保存测试、非提权真实 WebView2 本地音频播放/Seek/Range 与叠加层开关测试），随后直接完成全部返修并由原审查员做增量复核。
- 单元测试 **559 → 729 项**全过；`build.ps1` 构建通过（含新图标）：主程序 `MusicToppin.exe` 约 **1129.5 KB**，安装包 `MusicToppin-Setup.exe` 约 **2147.5 KB**。切歌/投票规则、权限、队列上限与离开跳过 TTL 30 分钟、安装 `/S` 静默与回滚、卸载清理逻辑均未改动。
- 卸载说明：卸载程序仍会清理安装目录、`HKCU\Software\MusicToppin` 注册表及 `%LocalAppData%\MusicToppin` 本地数据目录（黑名单 `blacklist.txt` 与曲库索引 `local-library.tsv` 一并清理）。

## v1.11.9（2026-12-23）

### 新增（界面主题与交互体验，三轮独立 review + 增量复核）

- **深色 / 浅色 / 跟随系统界面主题**：托盘「颜色 → 界面主题」新增「深色（默认）/ 浅色 / 跟随系统」（设置存注册表 `UiThemeMode`，默认深色保持向后兼容）。托盘菜单（含各级子菜单）与已打开的非模态窗口（快捷面板、直播点歌台、队列管理、编辑工具条、直播间状态等）立即换肤；「跟随系统」通过常驻轻量消息窗口监听 `WM_SETTINGCHANGE` / `WM_THEMECHANGED` 随系统深浅自动切换。模态对话框打开期间安全拦截换肤并提示先关闭对话框；跟随系统在模态期间错过的系统切换会在关闭模态后由既有 2 秒空闲定时器/菜单打开自动补同步（不新增计时器）。
- **自绘确认框与统一轻反馈**：新增 `UiDialog`（支持 OK / OKCancel / YesNo、深色或浅色自适应、高对比徽标、限高防出屏）替换主程序全部 6 处系统 `MessageBox`；新增右下角 `UiToast` 轻提示（不抢焦点、鼠标点击穿透、到时自动销毁销毁、避让快捷面板）与自绘圆角 `UiProgressBar`、主题化悬停 `ToolTip`。
- **安装器 / 卸载器深色化**：安装器主界面、进度条与卸载确认窗口改为深色圆角风格；安装/卸载过程中所有确认与结果弹窗（安装失败、路径无效、目录校验、提权确认与失败、卸载权限/失败/目录保护/完成共 10 处）全部替换为独立文件内的深色自绘弹窗，不再出现浅色系统框；静默 `/S`、`/DIR`、`/ELEVATED` 与提权/备份回滚/安全目录校验业务逻辑未改动。
- **快捷面板易用性**：按钮、开关、样式缩略卡与配色圆点均支持主题化悬停提示与键盘操作（Tab 顺序严格按视觉从上到下、从左到右，Space 松开时单次触发、Enter 单次触发，过滤长按自动重复）；自绘元素随 DPI 缩放。恢复「**双击托盘图标**快速显示/隐藏桌面浮窗」（单击打开快捷控制台），列表（队列管理、直播点歌台）新增空队列与无弹幕状态引导及「连接直播间…」快捷入口。

### 修复（三轮独立 code review 发现）

- **非模态热换肤混搭/隐形文字**：原只改顶层 Form 背景导致卡片标题、直播间数值、工具条透明度出现 1.00:1 对比度不可读；改为切换前色板快照（`CapturePalette`）→ 非模态控件树按旧色→新色精确映射（容器/卡片背景、文字、列表行及置顶行 `Warning`、滚动条、DWM 标题栏），并刷新状态显示，定时器后续刷新也不破坏。
- **`UiToast` 多个实测失效**：修复快速连续触发时旧实例 Dispose 清空静态引用导致 NRE 被吞、第二条提示不出现；修复普通非分层窗口仅靠 `WS_EX_TRANSPARENT` 不穿透鼠标（增加 `WM_NCHITTEST → HTTRANSPARENT` 并保留原扩展样式）；修复构造期 `TopMost=true` 建句柄时抢焦点导致快捷面板被误关（改句柄建好后 `SetWindowPos` 带 `SWP_NOACTIVATE`）；补 UI 线程封送与无消息循环裸线程保护；统一目标屏像素字体测量/绘制及相同 `TextFormatFlags` 避免长 URL 截断；紧凑源提示改为短句两行并恢复 `&align=1` 对位提示、补剪贴板失败反馈。
- **ListView 自绘选中行回归**：移除对 `ListView` 本体 `SetWindowTheme("DarkMode_Explorer"/"Explorer")` 的调用（实测会把自绘选中行覆盖成系统蓝/Explorer 浅蓝并染改强调竖条），保留原生滚动条作为已知取舍；`ListBox` 与 `RichTextBox` 滚动条跟踪并在换肤时立即翻转深浅色。
- **对比度与焦点可达性**：浅色语义色 `Success/Warning/Danger` 与 `TextMuted` 加深至在常见底色与选中行底色上 ≥4.5；Primary 按钮 normal/hover/pressed 各自经 `EnsureFillContrast` 微调保证任意自定义色文字 ≥4.5（修复阈值附近 3.67:1）；浅色 `Danger` 按钮改浅粉底深红字；浅色次级按钮焦点框由白改深色；滑块轨道/填充/拇指环与进度条轨道/填充保证非文字图形对比度；菜单勾选圆点与选中竖条、确认框徽标字形均做对比度兜底。
- **弹窗可读性与防误操作**：短消息一律用按自身排版精确测量的 `Label`（不出现滚动条、不裁字），仅超长异常详情使用带主题滚动条的限高滚动区（修复卸载确认末行与安装提权第 5 行被挤出可视区）；去掉 `UiDialog` 强制 `TopMost`，位置夹取在工作区内；YesNo 统一为「是/否」，显式支持 OKCancel，非法按钮枚举抛 `ArgumentOutOfRangeException`；`PlayerDevice` 用 `defaultCancel:true` 使默认焦点与 `AcceptButton` 一致落在「否」，回车/Esc 不会误改设备。
- **键盘与托盘状态机**：快捷面板自定义开关/样式卡/色板 `WndProc` 过滤 `WM_KEYDOWN` 长按自动重复（`lParam` bit 30），Space 改 `KeyUp` 单次触发并 `SuppressKeyPress`（修复长按空格 16 次翻转锁定/OBS 状态），补显式 `TabIndex`（修复 Tab 先跳底部样式卡再跳回顶部）；托盘单击延迟由硬编码 220ms 改为按 `SystemInformation.DoubleClickTime` 对齐（修复 220–500ms 慢双击先弹面板再关并切浮窗），抽出纯状态类 `TrayClickState` 解决「按下触发失焦先关面板、抬起又重开」竞态，延迟期按 Esc、右键点击或打开右键菜单均可正确取消延迟且 Esc 不吞键、不顶掉右键菜单。
- **其它**：安装器/卸载器 Primary 按钮红底改深字（对比度由 3.55/hover 3.14 提升至 ≥4.75），补按钮焦点框与字体释放；卸载器编译补 `asInvoker` PerMonitorV2 manifest（消除高 DPI 位图缩放模糊，不改变代码内 `runas` 提权与 `/S` 静默路径）；更新进度条回调移到 UI 线程封送；`MakeHeader`/`ApplyMenu` 字体共享、资源随 `Dispose` 释放；`Settings.Save` 对 `UiThemeMode` 同步夹取 0..2。

### 文档 / 手册 / 发布资产

- 重截深色 `docs/screenshots/installer.png`（替换旧浅色且带背景窗口残留文字截图）与 `wizard.png`（深色滚动条），新增浅色 `quick-panel-light.png`；README、手册与 docs 同步主题/快捷交互/安装卸载/Release 资产说明。
- 手册升级为 `v1.11.9`（重新导出 PDF/DOCX，移除旧的底部 35px 裁切以免裁掉新安装器按钮）。
- 新增 `docs/manual/build_release_docs.ps1` 一键生成离线文档包 `MusicToppin-Docs-v{版本}.zip` 并整理 `manual-v{版本}.pdf`/`.docx`；`docs/distribution.md` 发版清单固定要求 Release 附带 **4 个资产**（安装包、PDF 手册、DOCX 手册、离线文档包）并逐一核对 SHA256 digest。

### 其它

- 单元测试 **551 → 559 项**（新增 8 条托盘单击/双击纯状态机序列断言）；`run-tests.ps1` 559/0、`build.ps1` 通过（主程序 879,104 字节 / **858.5 KB**，安装包 1,691,648 字节 / **1652 KB**）。独立 WinForms 验证覆盖色域暴力测试、`UiToast` 物理点击穿透与连发、非模态跨定时器换肤对比度、键盘长按/Tab 实测与 `UiDialog` 长短消息按键断言全部通过。

## v1.11.8（2026-12-22）

### 新增（UI 交互提升，三轮独立 code review + 返修）

- **快捷控制台**：左键单击托盘图标弹出轻量深色面板（失焦/Esc 自动关闭销毁、无面板时常驻占用为 0）。集中提供上一首 / 重播 / 下一首、音量与背景透明度滑块、显示浮窗 / 锁定穿透 / OBS 叠加层 / 任务栏歌词 / 绿幕 / 直播连接 6 个状态开关、五种样式缩略快选、5 套配色预设，以及直播点歌台 / 上屏向导 / 更多菜单入口；守望先锋样式下浮窗与叠加层开关改为明确禁用说明态；面板打开期间外部改音量/透明度会同步回填且不会被旧滑块值覆盖。
- **直播点歌台**：双栏深色管理窗口（托盘右键「直播点歌台…」或快捷控制台进入，单例、关闭即销毁）。左栏当前播放 + 切歌/重播/停止、快速本地点歌测试（回车提交，自动补全「点歌」前缀并校验结果）、待播队列（拖动/上移/下移/置顶/移除）；右栏直播间状态、点歌/切歌权限快捷下拉框、实时弹幕流。队列列表列宽自适应、按歌曲引用保持选中，异步回填歌名/平台后即时刷新。
- **HUD 解锁编辑工具条与拖拽吸附**：解锁浮窗后自动显示迷你工具条（回锁 / 样式 / 透明度 − + / 居中），不抢焦点、回锁/隐藏/离屏/遮挡自动收起；拖动浮窗靠近屏幕左右边缘、水平中线或上下边缘自动吸附（阈值随 DPI 缩放）。
- **向导应用成功反馈**：点击「一键应用推荐配置」后按钮短暂变为「✓ 已应用推荐配置」且状态行变绿，守望先锋模式分支同样有反馈。

### 修复（三方独立 review 发现）

- **快捷控制台**：激活态开关卡片按最终底色自动选深/浅文字（修复霓虹青/薄荷绿/紫罗兰/暖金下白字不可读），圆点与边框同步高对比；数值文字改用 `AccentTextOnSurface` 并随换色即时刷新；音量滑块启用 5% 步进；面板打开时外部音量/透明度变化同步回填并避免旧值回写；自绘控件改 DPI 缩放；字体与计时器随窗体释放；复制地址区分未开启与剪贴板失败；Esc/失焦关闭防重入；退出时先提交面板再释放播放器。
- **直播点歌台**：修复当前播放标题/副标题透明标签锚点越界导致「切歌 / 重播 / 停止」按钮被覆盖不可点；修复右栏状态与点歌反馈标签宽度越界导致省略号失效/硬裁切；队列表头「状态」改「置顶」、弹性列宽铺满（消除表头白块与最小尺寸横向滚动条）、默认窗口高度收敛到 544 并提高最小尺寸至 820×560；修复拖动排序后选中错行导致误删/误移；裸 `BV号` 等快捷点歌统一补「点歌」前缀并返回真实成功/失败反馈；修复异步预览回填后待播列表不刷新；权限区布局按 DPI 缩放，补工作区兜底；补计时器/字体释放、快照空值与下拉框索引防御、重连优先使用当前房间。
- **HUD 工具条与拖拽**：`SyncEditToolbar` 覆盖启动、自动显示/隐藏、`SetHudVisible` 提前返回及离屏/遮挡采集切换，采集模式下不再错误悬浮置顶工具条；拖拽吸附改用窗口所在屏幕、窗口大于工作区时不再跳到工作区外；吸附阈值按 DPI 缩放。
- **全局**：`UiButton` 构造的默认字体在按钮释放时一并释放，减少反复打开窗口的 GDI 字体残留。

### 文档 / 手册 / 截图

- 新增 `docs/screenshots/quick-panel.png`、`live-console.png`、`hud-edit-toolbar.png`；README、手册补充快捷控制台、直播点歌台、编辑工具条与拖拽吸附说明。
- 手册升级为 `v1.11.8` 并重新导出 DOCX/PDF；同步版本、体积与 README / docs。

### 其它

- 单元测试保持 **551 项** 全过；`build.ps1` 构建通过（主程序 828,928 字节 / **809.5 KB**，安装包 1,665,024 字节 / **1626 KB**）。
- 三轮独立 review 首轮与增量复核记录见 `docs/COLLAB.md` T-108 区块。

## v1.11.7（2026-12-22）

### 新增 / 变更（UI 美术改动，三轮独立 review + 返修）

- **深色电竞风界面**：新增 `src/MusicToppin/UiTheme.cs` 自绘主题与基础控件（圆角按钮/卡片、滑块、深色下拉框 `UiComboBox`、深色菜单渲染器），统一托盘菜单、上屏向导、更新/直播间状态/队列管理/音量/透明度/歌词样式/快捷键/播放器检查/提示/登录等窗口的深色外观与 DWM 标题栏；强调色跟随 HUD 主题色（5 套预设或自定义颜色），纯 WinForms + GDI+、零外部依赖、不新增后台计时器。
- **向导布局**：改为深色四标签页（快速上屏 / 弹幕点歌 / 全部功能 / 常见问题），标签字体复用并在关闭时释放、支持左右方向键切页；窗口高度收敛到 `920×684`（外框约 713px，兼容 1366×768 笔记本工作区），打开时按工作区顶部兜底。
- **队列管理窗口**：末列自适应铺满客户宽度，长队列出现纵向滚动条时不再出现表头右侧白块和底部白色横向滚动条；末列列名「状态」改为「置顶」。
- **HUD 安全**：保持绿幕/透明/点击穿透/任务栏歌词穿透与透明度行为不变；仅强调色主卡绘制顶部高光（绿幕与灰卡保持干净），裁剪区域改用 `using` 及时释放。

### 修复（三轮独立 review 发现）

- **主按钮文字对比度**：按 Accent 相对亮度（WCAG 阈值 0.1791）自动选择深色文字或白字，修复霓虹青/薄荷绿/紫罗兰/暖金等亮色主题下 Primary 按钮白字不可读；hover/pressed 分档与焦点环随文字色。
- **原生下拉框白框**：`UiComboBox` 统一绘制收起编辑区、下拉箭头区与边框，覆盖 `WM_PAINT / WM_NCPAINT / WM_PRINT / WM_PRINTCLIENT`，消除原生白框/浅灰箭头；`OnDrawItem` 防越界并修正编辑态误画强调竖条/失焦变灰。
- **滑块交互**：键盘方向对齐原生 TrackBar（↑/PageUp 减、↓/PageDown 增，支持 Home/End）；丢失鼠标捕获/失焦复位拖拽状态，未按下按键时鼠标滑过不改值；最小/最大值互夹；音量拖动按 5% 步进，透明度与歌词宽度保持连续微调；滚轮事件标记 Handled。
- **向导「弹幕点歌」页**：点歌权限提示改为单行短句并重排权限卡坐标，修复下拉框压住提示文字/默认文案折行被裁；标签字体由每次 `SelectTab` 新建改为共享字段并在 `Dispose` 释放；窗口高度适配 768p。
- **更新弹窗误触**：移除 `AcceptButton = _primary`，保留 `CancelButton = _secondary`（Esc=稍后），避免阅读更新说明或启动自动检查弹窗时按 Enter 直接下载安装并重启。
- **细节**：输入框圆角外改用透明背景；`PlayerCheckForm` 状态与 `PromptDialog` 提示启用 `AutoEllipsis`；切换主题色时同步刷新队列管理窗口；深色面板上的强调色数值文字过暗时自动提亮保证对比度；禁用菜单项勾选圆点配色修正。

### 文档 / 手册 / 截图

- 重截 `docs/screenshots/wizard.png`、`live-status.png`、`update.png` 为深色界面；其余 HUD/安装/叠加层截图未动。
- 手册与 README 同步更新版本号、体积（主程序约 770.5 KB / 安装包约 1611 KB）、深色 UI 说明与文件树 `UiTheme.cs`；修正手册历史文案：「立即安装」→「立即更新」、「显示悬浮窗」→「显示浮窗」、颜色/背景透明度/权限与投票菜单路径（`弹幕权限（点歌 / 切歌）→ 投票切歌 → 通过票数` 等）、日志关键词 `ow page: loaded`（当前页面版本 v13）与「直播间状态…」省略号。

### 其它

- 单元测试保持 **551 项** 全过；`build.ps1` 构建通过（主程序 788,992 字节 / 770.5 KB，安装包 1,649,664 字节 / 1611 KB）。
- 三轮独立 review 结论与返修验证记录见 `docs/COLLAB.md` T-107 区块。

## v1.11.6（2026-12-22）

### 修正（按需求澄清修正 v1.11.5 的切歌/投票规则理解偏差）

- **切歌四档重定义（与点歌权限完全分开，可自由组合）**：
  - **仅点歌人（默认，观众投票关）**：房管可直切全部；非房管只能直切自己点且已起播的歌；非点歌人发「切歌」拒绝且不计票（不再有单独投票开关覆盖仅点歌人限制）。
  - **仅房管（观众投票开）**：房管可直切全部，**点歌人也能直切自己点的歌**；其他非点歌人发「切歌」计票，播放周期内满设定票数即可切当前歌；默认歌单（无点歌人）对非房管同样走计票逻辑、满票可切。
  - **所有人（无切歌鉴权）**：所有观众发「切歌」均可直切，无需投票。
  - **关闭**：弹幕切歌全部关闭（含房管弹幕切），投票切歌也不开启。
- **严格只认「切歌」二字**：去首尾空格后正文须严格等于「切歌」才切歌/计票；移除「换歌 / 下一首 / 跳过 / 切歌吧 / 切了」等旧同义词与尾标点兼容，避免观众聊天误触发切歌或误计票。
- **投票随切歌模式开关 + 播放周期计数**：取消独立「投票切歌开启/关闭」开关（仅「仅房管」模式开启），通过票数默认 **5 票**（菜单预设 3/5/8/10，内部夹取 2–20）；只累计单独发送「切歌」的用户，同一播放周期内按用户去重（1 人 1 票），满票切当前并清零，换歌/手动重播开新周期，未换歌的短暂断连重连保留票。
- **「切歌 N」改为移除待播第 N 首**：不再把第 N 首插队提到马上播，而是直接从待播列表移除第 N 首（提前切掉不播，不中断当前播放，编号与列表待播编号一致）；**房管可指定任意 N，点歌用户只能指定移除自己点的第 N 首**（不能移别人的，也不进投票）；「关闭」模式下禁用；移除使用独立 3 秒防刷时间戳（不与直切/投票共享），命中防刷给出限流提示不静默吞。原「撤回」指令与撤回权限保持原规则不变。
- **Schema 7 迁移**：从 v1.11.4 及更早（Schema<6）升级的原「所有人」收紧为默认「仅点歌人」；已装过 v1.11.5（Schema 6）的用户保留其当前所选切歌档位。

### 其它

- 单元测试 529 → **551** 项（四档切歌决策全矩阵与非法值防御、投票模式绑定与默认阈值计数/清零、严格关键字与编号解析边界、`切歌 N` 由 `ExecuteSkipToRemove` 纯函数串联真实队列执行测试、Schema 7 迁移）。

> 勘误说明：v1.11.5 的切歌/投票默认与「切歌 N」定义是对需求的偏差实现，请以 v1.11.6 为准；已升级过 v1.11.5（Schema 6）的用户切歌档位保留，投票行为按所选模式自动对齐。

## v1.11.5（2026-12-22）

### 变更 / 修复

- **切歌权限收紧**：默认及新安装迁移到「仅点歌人（房管可切全部）」；从旧版升级只把原「所有人」收紧为「仅点歌人」，保留原显式「仅房管 / 关闭」不放宽。非房管只有在当前已起播的队列歌曲是自己点的时候才可切歌（按非零 UID 匹配），默认歌单/解析中的下一首不算。
- **投票切歌默认关闭**：旧版默认开启的投票切歌会在无权限「切歌」时触发投票，现已改为显式开启。仅在投票实际生效（投票开启且策略为「仅点歌人」）时菜单才标注「覆盖仅点歌人限制」；「仅房管/关闭」标明当前策略下不生效，「所有人」标明人人可直切、投票不触发。「切歌 N」无权限直接拒绝、不计票；同房间短暂断连重连保留票数和歌曲 key（换歌/切策略/换房间/达阈值/手动重播当前仍清零），避免重连恢复窗口丢票；过渡期与空 key 等提示均加 3 秒限流。
- **每人点歌上限**：应用内队列中 + 正在播放的歌曲按人计数（UID 优先，无 UID 昵称兜底），默认每人最多 3 首；托盘「弹幕点歌 → 每人点歌上限」可选 1/2/3/5/10/不限或自定义（0–50），菜单初始即显示当前值不再空白。付费留言 SC 点歌（保持付费不被配额拦截）、升级恢复队列与本地测试豁免；修复恢复队列/回退 `Current` 覆盖边界并补测试。
- **点歌人离开跳过**：默认开启，在起播前最后检查一次点歌人近期活跃（进场/弹幕/礼物/上舰/SC/互动），超过 TTL（默认 **30 分钟**，预设 10/15/30/60/90，可配 3–120 分钟）才跳过；起播前回来互动（发弹幕/送礼/重新进房）的正常播放，在播歌曲不中途跳过。支持 B 站现行 `INTERACT_WORD_V2`（protobuf `data.pb` / `data.data.pb`）进场/互动，以及灰度 `SEND_GIFT_V2`（protobuf）礼物活跃，同时修复 `SEND_GIFT_V2` 被解析成空昵称/空礼物事件的问题，并与网页端一致只把 `switch=true` 且带有效礼物名的 V2 包当作礼物事件（避免灰度影子包重复触发宠物礼物互动，送礼人活跃记录不受 `switch` 影响）。严格「UID 优先、昵称仅无 UID 兜底」，同名观众互不干扰；未观测/未连接/未开播保守不跳过，菜单明确提示「人在但超时长未说话也会跳；回来发弹幕/重进房不跳」。
- **点歌列表对齐与元数据一致性**：队列列表行统一由 `QueueItem` 自身字段生成（当前行 `▶`、待播 1..N），「切歌 N」与待播行编号一致；修复行内点歌人垂直对齐、默认歌单下一首把待播数误显示成 1；`qSig` 改用 JSON 数组序列化避免分隔符碰撞。修复迟到预览（`Preview`）晚于正式解析返回时覆盖当前播放歌曲名/平台的竞态；历史回退/前进重解析（含跨平台回退）后同步 `QueueItem` 字段，保证 `▶` 当前行与实际播放一致。
- **协议健壮性**：弹幕 `HandleBody` 业务解析整体兜底防单条畸形包断连；`ParseDanmaku` 用户数组越界/类型加固；弹幕重连鉴权成功后主动刷新一次 `LiveStatus`，`LiveStatus` 改 volatile 保证跨线程可见，`RefreshLiveStatusAsync` 增加房间号与连接代次校验防止跨房间/跨会话旧响应覆盖开播状态。
- **文档/菜单**：点歌列表已知限制说明修正（各浏览器源样式均支持，OW 紧凑源不显示）；向导与 README 同步投票默认关闭、仅房管/关闭下投票不生效、每人上限豁免范围与离开估算 TTL 60 说明。

### 其它

- 单元测试 387 → 529 项（新增 V2 protobuf 样本/畸形字节与回绕防御/`switch` 过滤、离开跳过纯策略 `AwaySkipPolicy`（含默认 TTL=30 分钟窗口边界）、切歌纯决策 `EvaluateSkip` 与 Schema 6 迁移、严格 UID 优先与并发冒烟、预览迟到覆盖与连续离开跳过模拟等）。
- 新增 `docs/COLLAB.md` 协作看板记录 T-101～T-105 与三轮独立 code review 返修记录。

## v1.11.4（2026-12-17）

### 新增

- **任务栏歌词增强**：支持多显示器（主屏 / 鼠标所在屏 / 所有屏幕）、副屏任务栏（`Shell_SecondaryTrayWnd`）、竖排任务栏旋转贴靠；托盘「任务栏歌词」子菜单可调点击穿透、位置（居中/靠左/靠右）、宽度（自动/360/480/600/760）和透明度（100%~50%）。
- **歌词样式编辑器**：托盘「样式 → 歌词样式…」可调字号、宽度、圆角和动画（淡入 / 滚动 / 逐字高亮），作用于 OBS 浏览器源歌词；页面版本升到 12，旧浏览器源会自动刷新。
- **点歌队列管理**：托盘「弹幕点歌 → 点歌队列 → 管理队列…」可拖动行排序，也支持上移/下移/置顶/移除。

### 修复

- **任务栏歌词时间轴**：对提供 `LastUpdatedTime` 的 SMTC 播放器按经过时间外推进度；对新版网易云等不提供时间轴的 SMTC 播放器（或窗口标题兜底）按检测到的播放时长估算进度，歌词随播放推进；不显示虚假的进度条。
- **歌词加载**：多 key 并发加载、切歌/切换任务栏歌词/切到守望先锋样式时立即加载，避免 A→B→A 重复请求；`Clear` 后用 generation 丢弃过期请求。

### 其它

- 单元测试 377 → 387 项。

## v1.11.3（2026-12-16）

### 新增

- **任务栏歌词条**：在主屏 Windows 任务栏（应用图标区与系统托盘之间）显示当前歌曲、歌手、当前歌词和进度；默认关闭，托盘「播放控制 → 任务栏歌词」开启后会记住，下次启动继续显示。
- 任务栏歌词跟随全局正在播放：本应用播放时显示本应用歌曲；本应用不播放时，通过 SMTC 显示后台播放器（新版网易云、Spotify、Apple Music、浏览器等）的歌曲信息与歌词；无会话自动隐藏，全屏/任务栏自动隐藏时跟随隐藏。

### 修复 / 适配

- **新版网易云音乐 SMTC 适配**：优先使用 SMTC 获取歌名、歌手、进度和播放状态；SMTC 取不到元数据或未注册时自动降级到窗口标题 + 进程音频会话。

### 许可证

- 项目自 2026-12-16 起采用 `Music Toppin Non-Resale License 1.0`：允许个人/商业使用、修改和免费分发，**禁止未经授权转售安装包**（`MusicToppin-Setup*.exe`）；此前以 MIT License 发布的版本仍按 MIT 授权。
- 安装包内附 `LICENSE` 文件。

### 其它

- 单元测试 365 → 377 项。

## v1.11.2（2026-12-06）

### 修复

- **QQ 音乐客户端登录态真正导入可用**：读取 `WebkitCachePath.ini` 中的可配置缓存路径；不再只认 `qm_keyst`/`qqmusic_key`，而是把 `.qq.com` / `.ptlogin2.qq.com` 域下的登录 cookie（`pt2gguin`、`ptcz`、`RK` 等）全部用于 vkey 取流，解决部分 QQ 音乐版本“显示登录但取不到流”的问题。

## v1.11.1（2026-12-04）

### 修复

- **自动路由优先真正可用的登录平台**：网易云 cookie 失效/只登录 QQ 时，不再优先走网易云；QQ 音乐客户端已登录时会自动读取客户端会话（uin + 取流 key）用于播放。
- **QQ 客户端会话导入**：支持 Chromium v10/v11 加密 cookie、新旧 `WebkitCache` 目录、多账号/微信登录；「曲源（登录）」新增「从官方客户端同步登录」，退出登录后不会在下次启动时自动导入。
- **不再播放网易云试听片段**：接口返回 `freeTrialInfo` 的试听地址会被拒绝；`OuterUrl` 兜底也会按试听段和文件体积粗判，避免播一小段就切歌。
- **网易云登录校验**：账号校验结果区分「有效 / 确定失效 / 网络失败」，失效后不参与自动优先；网络失败不会误判。
- 切歌/点歌失败提示会区分「网易云登录已失效」和「游客身份」。

### 其它

- 单元测试 332 → 364 项。

## v1.11.0（2026-12-02）

### 新增

- **付费留言（SC）显示**：B 站醒目留言按 B 站下发的展示时长显示在直播画面上（OW 顶部，其他样式默认底部，可用 `?sc=top|bottom` 强制；自动避开当前歌曲卡片），带金额、昵称、内容和剩余时间进度条；撤回会同步消失。托盘「弹幕点歌 → 直播画面显示付费留言（SC）」可开关。
- **付费留言点歌 / 置顶**：付费留言里发「点歌 歌名」即可点歌；加「置顶」（或「置頂」）会插到队列第一首，下一位播放；队列和托盘里会用 📌 标出。
  - 默认开启，可在「弹幕点歌 → 付费留言可点歌」关闭；付费留言点歌不受普通点歌权限/冷却限制。
  - 只认「点歌」开头；裸 `qq 歌名`、裸 BV 链接不会误触发。
- **点歌播放设备**：托盘「播放控制 → 点歌播放设备…」可以把应用内播放器的声音送到指定输出设备（如 VB-CABLE 的 CABLE Input），OBS 只把这一路混进直播，本地扬声器不受影响。首次扫描会授权一次麦克风权限（作为输出设备选择的授权），不会录音。
- **多弹幕工具共存**：断线重连会短暂复用 token / 服务器列表（240 秒），并给重连加随机抖动；同机/同 IP 同时开其他弹幕工具时，减少 `getDanmuInfo` 请求和同时重连触发的风控。

### 修复

- 直播画面元素版本升到 v11，旧 OBS 源会自动刷新一次；如果仍空白，删除浏览器源重新添加。
- 从旧版页面升级时，reload 会尽量从 referrer 补回 `ow=compact` / `align` / `pet` / `sc` 等查询参数（浏览器允许带 referrer 时），减少紧凑源升级后布局丢失。
- 付费留言解析兼容 `SUPER_CHAT_MESSAGE` / `SUPER_CHAT_MESSAGE_DELETE`，忽略日文重复推送；空 data 不再生成 ¥0 空横幅。
- 付费留言撤回会同步撤掉由它产生的待播歌曲；已播放中的只清 📌，不强停。
- 切直播间 / 断开直播会清空上一场的付费留言，避免跨房间残留。
- 输出设备不可用（拔掉虚拟声卡 / ID 失效）会回退系统默认并提示，不再静默假装已隔离；设备 ID 跨重启按保存的设备名重新匹配。
- 断线重连在登录/游客连续秒断、会话刷新、手动恢复登录态时都会清 token 缓存，避免 4 分钟复用坏 token。

### 其它

- 单元测试 281 → 332 项。

## v1.10.6（2026-12-02）

### 修复

- **游客弹幕连接**：B 站自 2025-06-27 起要求 `getDanmuInfo` 的 Cookie 带 `buvid3`，缺失时容易直接 `-352` 风控（表现为「获取弹幕服务器失败」或连上就断）。现在首次进直播间会用官方 `finger/spi` 接口领一个游客 `buvid3`，自动补进房间解析、token、`getConf` 回退和 WebSocket 鉴权；登录 Cookie 自带 `buvid3` 时不受影响。
- **风控重试**：`getDanmuInfo` 返回 `-352` / `-403` 时同时刷新 wbi key 和游客 `buvid3` 再试一次，不再只等 wbi 过期。
- **诊断日志**：`getDanmuInfo` 失败改用 `getConf` 时记录原因和错误码，方便排查「连不上直播间」。

### 其它

- 单元测试 276 → 281 项（游客 buvid3 的 Cookie 合并与鉴权包）。

## v1.10.5（2026-11-30）

### 新增

- **切歌 N**：弹幕发「切歌 5」会按点歌列表显示序号切到第 5 首；队列不够会提示，不会被投票偷换成切当前。
- **升级断点恢复**：点「立即安装」前保存正在播放的歌曲、已播放秒数和待播队列；升级重启后先接着播当前这首并从原位置 seek，再继续待播队列。普通关闭应用不保存、不重放。正在播的默认歌单/手动 BV 也会转换恢复。
  - 恢复细度为歌曲级 + 秒级位置，不是无缝衔接（安装重启仍会中断几秒）。首次从 1.10.4 升到 1.10.5 时旧版只写待播队列，因此这一次只恢复待播队列。
- **音量快捷键**：`Ctrl+Alt+↑` / `Ctrl+Alt+↓` 每次 ±5% 调节点歌姬内部播放音量；被占用时回退到 `Ctrl+Shift+↑/↓`，托盘显示实际键位。

### 修复

- **页面版本 v9**：v1.10.4 的 OW 显示修复没有升页面版本，已打开的 v8 旧页面不会 reload，仍会保持空白；升到 v9 强制旧 OBS/直播姬源刷新。
- **下一首/切歌与点歌列表编号对齐**：有点歌队列时优先播队列第 1 首，只有队列为空才使用「回退后的下一首」，不再出现列表第 1 首与实际下一首不一致。

### 文档

- README/使用手册同步 v1.10.5；使用手册重做为面向普通用户的图文版（安装、上屏、点歌、升级、快捷键、常见问题），Release 附带 `manual-v1.10.5.pdf`。

### 其它

- 启动日志输出 `version: 1.10.5 (page v9)`，便于 OBS 排查。
- 单元测试 273 → 276 项。

## v1.10.4（2026-11-30）

### 修复

- **守望先锋样式浏览器源不显示**：v1.10.2 将歌词/点歌列表全局化时，`apply()` 中 `style === 3` 分支误删了 `ow.className='on'`，导致 `#ow` 容器一直保持 `display:none`；无论换什么主题、重启软件或删除浏览器源都只能临时缓解。已恢复该语句，并增加 OverlayTests 回归测试防止再次误删。

### 改进（低占用）

- **叠加层 HTTP 响应减少分配冗余**：`QueueJson.AppendTo` 不再为每个队列项新建 `StringBuilder`，直接往主 builder append；`CurrentStateJson` 缓存空状态 JSON，避免 fallback 路径重复分配。
- **移除闲置刷新**：`TrayApp.CheckIdle` 中每分钟一次的 `RefreshOverlaySnapshot` 由 `Apply()` 每 500ms 覆盖，属于冗余工作，已移除。

### 文档

- 用户使用手册（README + PDF/DOCX）同步到 v1.10.4，补充 v1.10.3 全局歌词/点歌列表、宠物互动扩展、Markdown 更新对话框等说明。

## v1.10.3（2026-11-30）

### 改进

- **更新对话框支持 Markdown 渲染**：发现新版本提示框中的 release notes 原来以纯文本显示，可读性差；现在用 WebBrowser 控件渲染为 HTML，支持标题、列表、粗体、斜体、行内代码、链接、引用块和分隔线。

## v1.10.2（2026-11-30）

### 重大变更

- **歌词与点歌列表从「守望先锋模式」中解耦，变为全局浏览器源叠层**：
  - 新增托盘开关「样式 → 浏览器源显示歌词（极简除外）」，所有样式（除 Style 1 极简外）的浏览器源都能显示逐行歌词。
  - 「浏览器源显示点歌列表」同样变为全局：击杀播报 / 环状毛玻璃 / 守望先锋 / 黑胶卡片样式下，浏览器源均可显示点歌列表。
  - Style 1「极简」仍不显示歌词，保持轻量化。
- `/state` 接口现在也会返回 `lines` 歌词行，供非守望先锋样式使用；守望先锋样式继续走 `/lyrics/state` 以获取圆环对位等专属字段。

## v1.10.1（2026-11-29）

### 新增

- **守望先锋宠物模式新增互动事件**：
  - **点歌成功**（`request`）：弹幕点歌加入队列时宠物发光 + 跳跃 + 🎵🎶✨💫 音符粒子。
  - **切歌成功**（`skip`）：弹幕切歌时触发 ⏭️🎵✨💫 粒子。
  - **投票切歌通过**（`voteskip`）：多人投票达到阈值切歌时触发 📊⏭️✨💫 粒子。
  - **关注**（`follow`）：直播间观众关注时触发 ⭐❤️✨💫 粒子；解析 `FOLLOW` / `USER_FOLLOW` / `INTERACT_WORD(msg_type=关注)` 三种协议。
- 宠物互动统一走 `TriggerPetEvent` 方法，礼物 / 上舰 / 击杀 / 点歌 / 切歌 / 投票切歌 / 关注共用同一套触发逻辑。

## v1.10.0（2026-11-29）

### 新增

- **宠物摇尾巴动画**：三只宠物改成「主体 + 独立透明尾巴」两层素材，尾巴按各自根部旋转摆动；不再使用旧内核不支持的 clip-path，也不会出现重复猫。待机浮动、礼物/上舰发光跳动、节拍脉冲保留。
- **页面版本 v8**：页面结构更新，旧浏览器源会自动 reload；若日志没有 `ow page: loaded v8`，刷新或删除重加浏览器源一次。

## v1.9.2（2026-11-29）

### 修复

- **更新后浏览器源空白**：v1.9.1 页面握手在每次渲染前读取 `sessionStorage`，部分 OBS/直播姬配置禁用存储时读取异常会中断整页渲染。现在读取/写入都做了兜底，页面版本升到 v7；即使存储不可用也会正常显示卡片、宠物和点歌列表。
- **热更新保存队列加固**：保存不再依赖 HUD 窗口句柄，改用 UI 线程同步上下文；保存失败时叠加层提示，避免窄配置下静默丢待播歌。
- **更新失败提示**：区分下载失败与安装/启动失败，不再统一显示「下载失败」。

- **页面版本 v7**：旧浏览器源会自动 reload；若日志没有 `ow page: loaded v7`，刷新或删除重加浏览器源一次。

- **测试**：单元测试 266 → 267 项。

## v1.9.1（2026-11-29）

### 修复

- **热更新队列边界**：只保存待播队列（队列满 20 首也不会丢歌；正在播的那首不跨重启恢复）；安装启动失败时清掉快照，避免下次普通重启重复恢复；空快照/损坏快照立即清理；缺少保存时间的快照不再恢复。
- **页面握手**：页面版本 v6 首次加载不再多 reload 一次；只有服务端页面版本变化时才 reload。
- **测试**：队列持久化补边界用例，单元测试 263 → 266 项。

## v1.9.0（2026-11-29）

### 新增

- **热更新保留点歌队列**：点「立即安装」后先把当前播放 + 待播队列保存到 `%LOCALAPPDATA%\MusicToppin\pending-queue.txt`，安装重启后自动恢复并接着播；不再因为更新把观众点的歌弄丢。最多恢复 20 首（与队列上限一致），保存超过 12 小时的队列不恢复。只恢复应用内点歌队列；外部播放器/默认歌单当前曲目不跨重启恢复。队列文件仅存本机，恢复后自动删除。

### 修复

- **OBS 里宠物看起来不会动**：待机动画原来只有约 1.2% 的呼吸缩放，没有鼓点/礼物时几乎不可见；改为明显的上下浮动 + 轻微缩放，礼物/节拍反应保留。
- **页面版本 v6**：页面结构版本升到 v6；已加载的旧浏览器源会自动 reload，日志出现 `ow page: loaded v6` 即新页面生效。

### 其它

- 单元测试 253 → 263 项（新增热更新队列持久化）。

## v1.8.0（2026-11-29）

### 新增

- **多人投票切歌**：没有切歌权限的观众发「切歌」不再直接被忽略，而是按不同观众累计票数；同一观众每首只能投一票，换歌自动清零；达到阈值（默认 5 票）自动切掉当前歌曲。托盘「弹幕权限 → 投票切歌」可开关、改 3/5/8/10 票；有切歌权限的观众仍然一票直接切；弹幕切歌设为「仅房管/关闭」时不接受投票。

### 改进（低占用）

- **页面版本 v5**：点歌列表改为按变化更新 DOM，页面结构版本升到 v5；旧浏览器源会因版本不一致自动 reload（日志 `ow page: loaded v5`）。
- **点歌列表 DOM 不再每 400ms 重建**：只有队列/当前播放/位置/大小变化时才更新，静止时不做 DOM 操作。
- **Spotify 点歌少一次 API 调用**：去掉每条请求的 `/v1/me`，直接搜索 + 入队；Premium 限制由 queue 的 403 识别，保留同观众 30 秒 / 同曲 5 分钟冷却。
- **外部歌词切歌短路**：发现歌曲已切换就不再继续请求旧歌的 QQ 歌词接口，避免一次最长 12 秒的无用请求。


### 其它

- 点歌成功提示保持「先正在解析歌名…，再更新为歌名 - 歌手（平台）」，不回显弹幕原文。
- 单元测试 244 → 253 项（新增投票切歌）。

## v1.7.0（2026-11-29）

### 新增

- **Spotify 点歌**：托盘「Spotify 点歌 → 设置 / 登录…」填 Spotify Developer App 的 Client ID（PKCE + `http://127.0.0.1:4680/callback` 回调），授权后弹幕发「点歌 sp 歌名」/「点歌 spotify 歌名」会把歌曲加入 Spotify 队列；需要 Spotify Premium 才能控制播放。
- **无 Premium 自动降级**：Spotify 未登录 / 非 Premium / 没有活动设备时，点歌命令会提示原因，并自动保留「外部播放器歌词」显示，不影响看歌词。
- **QQ 音乐歌词修复**：QQ 歌词接口现在返回 JSONP（`MusicJsonCallback({...})`）且歌词是 HTML 转义（`&#58;` / `&#10;`），旧代码直接 `Json.Parse` 整个响应导致永远拿不到歌词；已改为剥离 JSONP + HTML 解码，并补回归测试。
- **点歌列表增强**：列表同时显示「正在播放」+ 待播队列；当前曲目/队列每首显示音源平台（网易云 / QQ音乐 / B站）；点歌成功提示改为显示解析后的「歌名 - 歌手（平台）」，不再回显弹幕原文。
- **浏览器源点歌列表**：样式菜单新增「浏览器源显示点歌列表」，只显示在守望先锋浏览器源（桌面浮窗不显示）；位置可选左上/右上/左下/右下，大小可选 80%/100%/120%/150%，与卡片/歌词互不替代。
- **守望先锋右侧卡片降级**：没有歌词（QQ 音乐客户端播放、歌曲无 LRC、歌词接口失败等）时，右侧卡片不再直接消失，改为浅色「上一首」卡片；连上一首也没有时显示「暂无歌词」。
- **外部播放器歌词**：守望先锋模式下，播放器不是本应用时（Spotify / Apple Music / 系统媒体播放器），通过 SMTC 的歌名+歌手去网易云/QQ 歌词库匹配并显示同步歌词；按歌名+歌手做候选排序，找不到时保持无歌词。

- **浏览器源页面版本 v4**：1.7.0 新增点歌列表/右侧降级卡片，页面版本握手升到 v4；升级后旧浏览器源会收到版本不一致提示自动 reload，若未刷新请在 OBS/直播姬删除旧源重新添加一次（日志 `ow page: loaded v4`）。

- **测试**：新增 QQ 歌词 JSONP/HTML 解码、页面版本握手回归；单元测试 240 → 244 项。

### 说明

- Spotify 官方未在中国大陆提供服务，且没有官方歌词 API；歌词仍来自网易云/QQ 歌词库，可能与 Spotify 版本略有差异。
- Spotify 点歌只控制 Spotify 客户端，应用不直接播放 Spotify 音频；HUD/歌词跟随系统 SMTC。
- 使用前需在 Spotify Developer Dashboard 把 Redirect URI 配成 `http://127.0.0.1:4680/callback`；Spotify 官方未在中国大陆提供服务，且需要 Premium + 活动设备才能控制播放。
- 外部 QQ 客户端播放走窗口标题通道，没有播放进度，歌词可显示但不保证跟唱滚动。

## v1.6.1（2026-11-28）

### 新增

- **全局快捷键**：`Ctrl+Alt+PageDown` 切歌、`Ctrl+Alt+PageUp` 上一首、`Ctrl+Alt+S` 循环切换样式（击杀播报 → 极简 → 环状毛玻璃 → 守望先锋 → 黑胶卡片）；组合被占用时自动尝试 `Ctrl+Shift` / `Alt+Shift` 变体，托盘「播放控制」显示实际注册的键位。
- 没有采用裸 `PageDown`：全局裸键会抢占浏览器/OBS/直播姬的翻页滚动；如确实需要单键，可后续加开关。

## v1.6.0（2026-11-28）

### 新增

- **黑胶卡片样式（4）**：仿 now-playing-service 的播放器卡片，既作为桌面浮窗（默认屏幕顶部居中、可拖动）显示，也可在开启叠加层后作为浏览器源（440×240）显示；旋转黑胶盘 + 歌名/歌手/点歌人 + 进度/时间 + 下一首。
- **守望先锋宠物互动**：宠物动画直接集成进守望先锋模式（`/`），不单独开浏览器源；单张 PNG（呼吸/弹跳），礼物/上舰触发发光 + 爱心/彩带；跟随「样式 → 主题」切换暹罗/腊肠/德文。
- **击杀互动**：托盘「击杀互动」框选屏幕区域 + 抓取击杀模板，用归一化互相关模板匹配（不 OCR）触发宠物动作；可调匹配灵敏度、带冷却；`--fake-kill` 可本地验证。
- **音乐律动**：从系统输出电平检测鼓点并估计 BPM，宠物呼吸周期与节拍脉冲跟随音乐（不抓音频采样）；托盘「击杀互动 → 音乐律动」可开关。
- **真实礼物/上舰事件**：弹幕流解析 `SEND_GIFT` / `GUARD_BUY`，经 `petEvent/petEventId/petEventAt` 下发，守望先锋模式触发宠物发光 + 粒子 + 文案；页面重载不会重放历史事件；`--fake-gift=gift|up` 可本地验证。
- **礼物解析测试**：新增 SEND_GIFT / GUARD_BUY 解析用例；页面单图结构回归测试（217 → 240 项）。

### 修复

- **守望先锋宠物重复猫**：移除「本体 + 尾巴」同图双层绘制（旧实现会在部分内核下多出一只静态猫），改为单张 PNG；宠物图加载失败自动重试，度量失败有回退定位。
- **页面版本握手**：`/lyrics/state` 返回 `pageVersion`，页面常量不一致时自动 reload；每次加载打日志 `ow page: loaded v3`，便于确认浏览器源已换新页面。旧版本（v=2）页面没有握手逻辑，升级后需在 OBS/直播姬删除浏览器源重新添加一次。
- **旧内核兼容**：`inset:0` 改为 left/top/right/bottom 回退，避免直播姬旧 Chromium 下整层错位。
- **OW toast**：独立定时器，切换黑胶样式时清理，避免旧文案卡住。
- **紧凑源**：托盘新增「复制守望先锋紧凑源地址」；卡片相对圆环位置与全屏一致（左卡 −428 / 右卡 +88 / 卡底 +121）；提示 900×320（调过圆环对位时 900×390）。

### 调整

- 守望先锋模式只使用一个浏览器源（全屏 `/` 或紧凑 `/?ow=compact` 二选一），不再提供独立宠物源。
- 页面请求 `lyrics/state?v=3`；`v=2` 日志已移除。
## v1.5.5（2026-11-28）

### 新增

- **守望先锋模式紧凑源**：地址加 `?ow=compact`，浏览器源 900×320，按 1920×1080 的 1:1 像素裁出「圆环 + 左右卡片 + 歌词」，直接拖到大招圆环上对齐，不用铺满全屏、不用缩放；圆环尺寸与对位设置联动。
- **对位辅助**：`?ow=compact&align=1` 显示红色虚线圆环和顶部基准线，按圆环（而不是卡片）对齐；对齐后去掉 `&align=1`。
- **宠物上下微调**：托盘「样式 → 守望先锋对位微调」新增宠物上移/下移 10px、恢复默认；URL 支持 `&pet=` 直接覆盖（±80px）。
- **浏览器源分辨率自检**：`/check` 页面显示当前渲染像素，按全屏/紧凑源分别给出尺寸建议，避免文字卡片被放大发糊。
- **V3 宠物动态化方向**：[docs/v3-pets-dynamic.md](docs/v3-pets-dynamic.md) 记录呼吸/音乐律动/观众互动/战斗识别的数据来源、动作清单、素材规格与阶段计划。

### 调整

- **守望先锋宠物定位**：三主题按同一视觉接触校准（暹罗 26 / 腊肠 30 / 德文 70），并默认全局下移 **20px**；升级后首次启动也会应用（已手动调过偏移的保留自己的值）。
- 紧凑源圆环位置固定，切换主题不再导致整块画布位移、不用重新对位。
- 页面请求 `lyrics/state?v=2`，日志会打印 `lyrics page: v2 (pet offset support)`，便于确认浏览器源是否加载新页面。
- 上屏向导和 README 补充直播姬用法：浏览器源宽/高填 1920/1080（默认 800×600 铺满画布会糊）。


### 修复

- **视频代理/缓存健壮性**：拿不到总长度时不再空等 20 秒（直接 503 让播放器回退）；下载必须读满 Content-Length，截断文件视为失败并重下；BV 号大小写变体不再共用同一缓存文件；只接受 B 站 CDN 的 https 直链；补响应写超时与单次 serve 总超时。
- **宠物「恢复默认位置」**：恢复到出厂默认 20px（之前错误归 0）。
- **`/check` 自检页**：紧凑源按 900×320 判定，经典样式建议 400×320，不再误报“必须 1920×1080”。

## v1.5.4（2026-11-28）

### 修复

- **宠物不再遮住发光圆环**：圆环画在宠物上层，圈内（大招充能/图标）始终完整可见；三张宠物图按各自透明留白单独校准，猫身只搭在圆环上沿，不再压进圈心。

## v1.5.3（2026-11-28）

### 修复

- **OBS 导入后对位偏移**：OBS 新建浏览器源默认内部尺寸是 800×600，拖满 16:9 画布时会被非等比拉伸；页面原先按等比缩放，导致整体偏上、卡片变形。现在页面按 X/Y 分别铺满视口，正好抵消 OBS 的拉伸，画布上仍是 1920×1080 的比例。

### 新增

- **「样式 → 守望先锋对位微调」**：圆环上移/下移（每次 10px）、放大/缩小（每次 4px）、恢复默认。不同 HUD 缩放或英雄下可直接在托盘里对准，不用改配置或等发版。
- 默认对位按新截图校准：圆环直径 104px、中心 Y 925（1920×1080 画布），宠物随圆环自动缩放。

## v1.5.2（2026-11-28）

### 改进

- **守望先锋模式对齐游戏 HUD**：按 1280×720、游戏 HUD 缩放 100% 实测（中心 640,627、直径约 70px）把圆圈调到 1920×1080 画布的中心 (960, 940)、直径 106px；浏览器源铺满 16:9 画布时，圆圈正好套住游戏的大招圆环。
- **卡片避开技能图标**：左卡 532–872、右卡 1048–1388（避开右下技能区 1428 起、左下头像 250 止、大招上方天使回血/增伤图标 893–1029），距圆圈 35px、距最近的技能图标 19px 以上；手部/武器遮挡可用「背景透明度」解决。
- 宠物图与圆圈按比例缩放（164px）；点歌提示上移到技能图标上方。

### 说明

- 对位前提：16:9 画布 + 守望先锋「选项 → 游戏 → HUD 缩放」保持默认 100%；改过 HUD 缩放时圆圈尺寸/位置会随之变化。
- 从 v1.4.5 升级且开过歌词叠层的用户会自动迁到守望先锋模式：需在 OBS 添加 1920×1080 浏览器源，桌面浮窗在该样式下自动隐藏。

## v1.5.0（2026-11-27）

### 新增

- **守望先锋模式（显示歌词）**：托盘「样式」新增该样式，主叠层 `/` 显示底部圆圈（留空给直播姬大招/能量）+ 左右卡片 + 歌词；OBS 只需 `/` 和 `/video` 两个浏览器源。
- **九种主题**：「样式 → 主题」可切 无装饰 / 暹罗猫 / 腊肠狗 / 德文猫 / 春节 / 圣诞 / 万圣 / 中秋 / 情人。宠物主题用透明 PNG（放在安装目录 `assets/themes/`，不嵌入 exe），节日主题用 emoji + 节日配色，不占体积。
- **视频点播开关**：托盘「播放控制 → 视频点播」；关闭后 BV 点歌和手动 BV 都会被拒绝。

### 变更

- 歌词显示并入守望先锋模式：移除独立 `/lyrics` 页面与托盘「歌词叠层」入口；之前开过歌词叠层的用户升级后自动迁移到守望先锋模式。
- 守望先锋模式只在浏览器源渲染（宽 1920 高 1080），桌面浮窗在该样式下自动隐藏；需要窗口采集 / 绿幕 / 离屏采集请使用其它样式。
- 主程序约 415 KB，主题图随安装包分发，不进 exe。

### 修复

- 修复 `/lyrics/state` 歌词 JSON 的多余逗号：守望先锋模式的歌词、宠物图、节日装饰、光晕现在正常显示（已补回归测试）。
- 去掉 `color-mix()`，兼容 OBS 旧内核；圆环光晕、标签色按强调色用 JS 计算 rgba。
- 左右卡片与圆圈间距对称（各 46px）；卡片背景透明度跟随「背景透明度」设置（数值越小越透明，默认 96%）。
- 守望先锋模式下遮挡模式 / 离屏采集 / 关闭叠加层都会被拦截并提示；切换样式时「显示浮窗」勾选状态同步。
- 轮询请求不再写日志，避免长播把诊断日志冲掉。

### 说明

- 歌词只对本应用播放（点歌 / 默认歌单）生效，外部播放器不显示歌词。
- 歌词按 `source + id/mid` 缓存、切歌自动重取；取不到歌词时不显示歌词行，也不显示占位提示。

### 测试

- 单元测试 217 项全部通过（歌词解析、歌词 JSON、HTTP Range、BV 校验等）。

## v1.4.5（2026-11-27）

### 新增

- **点歌播放时显示点歌人**：HUD（经典/环状）与 OBS 叠加层都会显示「点歌人：xxx」；非点歌播放（默认歌单/手动）不显示。
- **队列拖动排序**：托盘「点歌队列」里每首可以上移一位 / 下移一位 / 移除（前 10 首）。

### 修复

- **视频缓存失败条目不再永久黑屏/截断播放**：下载失败即清理字典与部分文件，下次请求自动重试；缓存文件被清理后，陈旧条目会自动重建。
- **Range 越界返回 416**，不再回 200 从头重发；HEAD 请求不再等待预缓冲。
- **缓存清理与字典生命周期同步**（TrimToLimit 快照锁、启动清理同步移除条目）。
- **视频播放 15 秒无数据自动回退官方播放器**，避免下载卡住时黑屏转圈。
- 删除旧直链代理死代码；点歌人昵称清理换行符；环状 tag 增加「点歌人」前缀。
- 文档/版本同步到 1.4.5；单元测试 186 → 191（新增队列移动测试）。

## v1.4.4（2026-11-26）

### 改进

- **视频点播本地缓存**：解析到 MP4 后后台下载到 `%TEMP%\MusicToppin\video`，页面从本地文件按 Range 读取；
  先缓冲 8MB 再起播，之后边下边播。游戏抢带宽时只会拖慢下载，不会直接卡画面。
- 下载限速 **3MB/s**、单任务串行；缓存总量上限 **2GB**（超了删最旧），2 天前的残留启动时清理。

## v1.4.3（2026-11-26）

### 新增

- **环状回退反向动画**：本应用内回退到上一首（有历史）时，环状卡片反向滚动——新当前从上一首槽位滚入，原当前滚到下一首槽位；无历史时只重头播当前，外部播放器仍走系统 SMTC。四个方向一致。

## v1.4.2（2026-11-26）

### 新增

- **播放控制「上一首」真正回退**：本应用播放的歌曲（点歌队列 / 默认歌单 / 手动 BV）会记录本次运行内的最近播放历史（最多 12 首，重启清空）；「上一首」回到上一首，没有历史时才重头播当前。新增「重播当前」只重头播放当前曲目。
- **环状毛玻璃景深**：当前播放文字不发光、保持锐利；上一首/下一首保留很轻的同色光晕并降低透明度，文字保持可读。
- **环状切歌滚动**：正向切歌时旧上一首在原槽位淡出、当前/下一首滚入。四个方向一致，二次缓出；绿幕模式跳过淡出残影。

## v1.4.1（2026-11-26）

### 修复

- **经典/极简样式贴边方向**：击杀播报样式贴左侧时下方灰卡改为左对齐、强调竖条换到右侧，切歌时灰卡向左展开；极简样式只切换强调竖条位置；贴右侧保持原来的右对齐与纵向堆叠动画。四角按水平方向判断，自由拖动按最终落位后的窗口中心判断。

## v1.4.0（2026-11-26）

### 新增

- **默认播放歌单（网易云 / QQ 音乐二选一）**：托盘「默认歌单」→ 设置对应平台歌单链接或 ID。
  默认歌单会持续播放；有新点歌时排在当前曲目之后，点歌队列空了自动继续默认歌单的下一首。
  歌单只持久化平台 ID/名称；启用时读取歌单元信息到内存，播放时逐首取直链。
- **环状毛玻璃样式**：托盘「样式 → 环状毛玻璃」。可放在屏幕 **上 / 下 / 左 / 右**，圆心在屏幕外侧；
  下一首/上一首分列两侧，切歌时沿圆周滚动到当前卡。文字按歌名/歌手颜色渲染同色光晕，卡片使用半透明毛玻璃、
  高光、细噪点和彩色透光效果。位置菜单新增「左侧 / 右侧」。
- 上屏向导「全部功能」补充环状样式说明。
- **合并 v1.2.6**：视频小窗改为本地 `/video/stream` 代理 MP4（带 Referer / Range，纯画面，无 B 站播放器 UI）；代理失败自动回退官方播放器，不再黑屏。视频小窗按真实宽高比自适应，留白透明，不再出现 letterbox 黑边。
- 单元测试 148 → **186 项**（新增歌单解析、默认歌单/点歌优先级、权限与测试点歌覆盖）。

### 修复

- **离屏/遮挡采集被自动隐藏破坏**：无播放 4 秒后不再真 `Hide()` 处于离屏/遮挡模式的窗口；重新显示时恢复采集位置与 Z 序，尺寸变化也不会再自动退出离屏采集。
- **手动 BV 播放失败后 HUD 永久停在旧状态**：失败时统一走 `StopOwnPlayback()`，恢复 SMTC/窗口采集。
- **WebView2 播放卡住**：`play()` 被拒、首帧超时、长时间无进度会触发失败并跳到下一首；`PlayAsync` 失败会回滚 `Current`，避免队列永久卡住。
- **wbi 签名失效**：`getDanmuInfo` 返回 -352/-403 时清除缓存并重试一次，不再最长 11 小时只走旧接口。
- **登录态降级后不恢复**：手动重连直播间时会从设置恢复 B 站 cookie/uid。
- **测试点歌被队列冷却挡住**：本地测试（`--fake-danmaku`、直播间状态「测试点歌」）跳过权限与队列冷却/去重。
- **直播间状态最近弹幕不更新**：12 条满了以后不再只靠数量判断，增加版本号，列表会持续刷新。
- **安装目录误删风险**：只有确认是真正的 MusicToppin 安装目录（`MusicToppin.exe` 产品名匹配或注册表 InstallLocation 匹配）才允许替换；不再因为任意 `Uninstall.exe` 整目录删除。
- **升级不再先删旧版本**：先解压到同盘临时目录，成功后替换；失败保留旧版本并回滚。
- **更新失败不再静默**：静默安装传 `/DIR`、检查退出码；失败会记录日志并重新拉起旧程序。
- **GitHub Release 资产选择**：按 `MusicToppin-Setup*.exe` 匹配 URL 与 digest，不会把 `SHA256SUMS.txt` 当安装包。
- **卸载更干净**：无写权限时主动提权；先删除安装文件再删卸载注册项；一并清理 WebView2 数据目录。
- **启动/唤醒**：SMTC 异常会重建 manager 并限制日志频率；COM 对象补充释放；本地 HTTP 改为按块读头并正确响应 HEAD。
- **权限细节**：撤回默认「仅本人（房管可撤全部）」；点歌/切歌被拒会写日志并在开启气泡提示时通知；上屏向导打开时优先保持当前实际采集模式，不静默切换。
- **反作弊保守模式**：托盘「播放控制 → 反作弊保守模式」可禁用媒体键切歌（不向系统注入上一首/下一首按键）；不影响点歌、默认歌单和 SMTC 控制。
- `Settings.VideoAudio` 默认值与注释统一；`--fake-danmaku` 与「测试点歌」不再受默认权限限制。

## v1.3.0（2026-11-26）

### 新增

- **点歌权限**（默认「粉丝团灯牌或舰长」）：托盘「弹幕权限」或「弹幕点歌 → 点歌权限」随时切换「所有人 / 粉丝团灯牌或舰长 / 仅舰长（大航海）/ 关闭」。
  粉丝团灯牌必须是**本直播间**的牌子；舰长、提督、总督都按大航海处理。
- **切歌权限**（默认「仅点歌人」，房管可切全部）：新增「仅房管」。
  普通观众只能切自己点的那首；带房管标识的观众始终可以切全部。托盘可随时切回「所有人」。
  旧配置的「关闭」会自动映射到新版的「关闭」；旧默认「所有人」会升级为推荐的「仅点歌人」，随时可在托盘切回所有人。
- **上屏向导重做**：按开播软件自动推荐上屏方式，支持一键开启浏览器源叠加层 / 绿幕 / 离屏采集；
  新增「弹幕点歌」页（连接直播间、曲源登录、权限设置、观众指令速查）、完整功能说明和常见问题。
  可自动识别本机 OBS / 直播姬 / 直播伴侣，并把当前叠加层、浮窗、绿幕状态直接显示出来。
- 弹幕协议补充 **粉丝牌（info[3]）** 与 **大航海等级（info[7]）** 解析，供权限判定使用。

### 修复

- 托盘锁定/解锁不再重复调用一次编辑态刷新。
- 权限设置增加数值范围校验，异常注册表值不会让点歌/切歌意外失效或放开。

## v1.2.6（2026-11-26）

### 修复

- **视频小窗不再是 B 站 iframe**：改为本地 `/video/stream?bvid=…` 代理 B 站 MP4（带 Referer / Range），
  页面用 `<video>` 直接播放。画面里不再出现 B 站播放器 UI、「登录后享高清」提示和小程序信息。
- 代理支持 `Range`（可拖动进度）；`durl` 解析改走 JSON，修复 `\\u0026` 转义导致的 CDN 959/403。

## v1.2.5（2026-11-26）

### 修复

- **部分直播间完全收不到弹幕**：根因是这类房间只通过 **protover=3（brotli）** 下发弹幕，而 .NET Framework 没有 brotli，之前整包被丢弃。
  现在内置托管 brotli 解码（BrotliSharpLib），并改用 **getDanmuInfo（wbi 签名）+ 2245 端口** 的新弹幕链路。
- **登录后连接被秒断**：登录态 token 与鉴权包的 `uid` 必须一致；`nav` 接口返回的是 `mid`，之前读成 `uid=0`。
  现在正确取 uid，并在连续秒断时自动回退游客连接。
- 弹幕服务器重连时轮换节点；会话刷新默认改为 300 秒（避免连接过于频繁被限流）。

### 新增

- **B 站扫码登录（弹幕用）**：「弹幕点歌 → B 站：登录（扫码，弹幕用）…」，登录后弹幕连接带账号；
  部分房间只给登录用户下发弹幕。

## v1.2.4（2026-11-26）

### 修复

- **长时间后收不到弹幕**：B 站弹幕 token/订阅会静默失效（连接还在、心跳也在，但不再推 DANMU_MSG）。
  新增「会话刷新」：默认每 **60 秒**主动换一条新连接（重新拿 token）；菜单「弹幕点歌 → 会话刷新」可改 60/120/300 秒或关闭。
- 顺带：日志会记录 `danmaku: 会话刷新（Ns）`，便于确认。

## v1.2.3（2026-11-26）

### 修复

- **重开直播后收不到弹幕**：主播重开播时 B 站会下发 `PREPARING` → `LIVE`，但旧 WebSocket 不会断、弹幕订阅却已失效（表现为「第一条之后再也收不到」）。
  现在收到本房间的 `LIVE` / `PREPARING` 或下播列表包含本房间时，会主动换一条新连接，重新拿 token 订阅。

## v1.2.2（2026-11-26）

### 改进

- 直播间状态窗口增加「**最后收包**」和协议包总数：能区分「连接死了」和「房间没人说话」；正常房间 15 秒内应有包
- 日志增加 `danmaku cmd:`：第一次收到某种命令时记录（DANMU_MSG / INTERACT_WORD / ONLINE_RANK 等），便于排查收不到弹幕

## v1.2.1（2026-11-26）

### 修复

- **弹幕假连接**：120 秒收不到任何协议包就判定为半开连接并自动重连；日志 `danmaku tick` 增加 `lastPacket=Ns`
- **视频点播没声音**：视频声音默认改为「走应用播放器」（OBS 浏览器源不一定允许带声自动播放）；
  升级时自动把旧配置迁移到「走应用播放器」；需要音画同源可在「播放控制 → 视频声音」切「跟随视频」

## v1.2.0（2026-11-26）

### 新增

- **曲源登录**：网易云 / QQ 音乐都支持应用内打开官方登录页扫码，登录后自动保存 cookie，不用手动复制
- **网易云：从官方客户端同步登录**（推荐）：本机装了网易云客户端并登录过，自动读出会话（DPAPI + AES-256-GCM 解 CEF cookie），会员曲按账号权限放，零操作
- **QQ 音乐取流（S3）**：`点歌 qq 歌名` → 搜索 → vkey 取流 → 播放；匿名时部分免费歌可放，其余需要登录
- **播放器检查**：列出网易云 / QQ 音乐的「已安装 / 运行中 / 登录」状态，支持「再次检查」和「启动」客户端；
  登录态分别读网易云 CEF cookie、QQ 音乐内嵌浏览器 cookie（`pt2gguin`）
- **网易云取流（S3）**：`点歌 起风了` / `点歌 wy …` / `点歌 id:1330348068` → 搜索/详情 → 320k 直链（`player/url`），失败再走 `outer/url` 128k 兜底；无版权/需要会员的歌自动跳过并提示
- 按来源分派的取流器 `SongResolvers`（网易云 / QQ 音乐 / B 站 BV），加平台只需加一个 case
- **弹幕点歌**：托盘「弹幕点歌 → 连接直播间…」，输入房间号或 `live.bilibili.com` 链接即可接入 B 站直播弹幕；观众发「点歌 BV…」自动入队并播放
- 弹幕客户端 `DanmakuClient`：短号解析、游客鉴权、30 秒心跳、zlib 解包、`DANMU_MSG` 解析、断线自动重连（2 秒起翻倍，最长 30 秒）
- 队列接上播放：第一首自动开播、放完自动下一首、放不了的那首提示并跳过；托盘显示连接状态与队列长度，菜单可断开/清空/手动下一首
- **HUD 队列预览**：点歌播放时多一行「下一首 ↓（队列 N）」，队列变化实时更新，队列空了自动收起
- **托盘队列列表**：「点歌队列（N 首）」可展开看前 10 首（歌名 + 点歌人），并可「下一首 / 清空」
- **叠加层同步**：OBS 浏览器源也显示「下一首」，点歌成功/放不了会在叠加层底部弹 4.5 秒提示（观众可见，主播画面不受影响）
- **视频小窗**：B 站视频点播时，叠加层的 `/video` 页在直播画面里用小窗播放；默认**视频自带声音**（音画同步，音量在 OBS 源调），可切「走应用播放器」用点歌音量；主播桌面不出现，只进直播画面
- **叠加层端口**：两个浏览器源共用一个端口；优先上次端口，被占用自动往后找并记住；托盘提供「复制叠加层地址 / 复制视频小窗地址」
- **单队列播放**：同一时间只放一首；手动点播会先停掉队列播放，避免多平台/视频同时出声
- **点歌音量**：托盘「播放控制 → 点歌音量」预设 + 自定义滑块，默认 60%，实时生效并记住；只改内置播放器，不动系统音量
- **按登录自动选平台**：`点歌 歌名` 只登录一个平台就用它，都登录网易云优先、QQ 兜底；`wy` / `qq` 前缀强制指定
- **点歌指令容错**：`qq 歌名`（不带「点歌」）、`点歌：歌名`、`点歌，歌名`、`点歌qq 歌名`（少空格）都能识别；`点歌姬` 仍不会误判
- **弹幕切歌 / 撤回**：观众发「切歌」切当前（可设所有人 / 仅点歌人 / 关闭）；「撤回」「撤回 2」「撤回 歌名」撤掉待播的歌，正在播的只能切歌
- **直播间状态诊断**：托盘「直播间状态…」显示 开播状态 / 弹幕连接 / 收到条数 / 最后一条时间 / 最近错误；
  未开播会明确提示（未开播时 B 站不推弹幕），可一键重连；日志增加 `danmaku first` / `danmaku tick`
- 抖音直播间链接识别（暂不支持连接，提示原因）；酷狗按需求先移除
- 零依赖只读 JSON 解析（`Json.cs`），弹幕与 B 站接口不再靠字符串截取
- **发布前修复（三次独立评审）**：播放代际防重入（切歌/停止不再双播或丢歌）；手动点播失败不再卡住队列；
  `b23.tv` 无 scheme / 完整 B 站链接 / `点歌BV…` 少空格都能识别；`qq id:` 明确拒绝；撤回加权限与防刷；
  全部取流请求补 `ReadWriteTimeout`；断线重连代际隔离；视频时长缺失按 10 分钟兜底；退出清理视频计时器；
  叠加层 `/state` 只接受本机 Host、非 GET 返回 405、未知路径 404、nosniff；
  登录 cookie 用 DPAPI 加密落盘；临时 cookie 库 `try/finally` 清理；SQLite 文本按 UTF-8 解码；日志防 CRLF 注入并轮转
- **1.2.0 收尾**：队列冷却改按 uid（同名不误伤、改昵称不绕过）；先连后开播时每分钟自动刷新开播状态；
  叠加层状态改为 UI 线程快照（HTTP 线程不再读 WinForms 字段）；退出加 `_exiting` 守卫
- 单元测试扩到 **148 项**（点歌解析 + 队列 + 弹幕协议 + JSON + 网易云/QQ 解析 + 权限），`run-tests.ps1` 一键跑，退出码即结果
- 调试入口：`--room=5050`（启动即连弹幕）、`--fake-danmaku="点歌 BV…"`（注入假弹幕，自动化验证）、`--login-test=netease|qq`（打开登录窗口）
- 文档：`docs/v2-danmaku.md`（协议笔记与排错）、`docs/v2-sources.md`（曲源接口、登录方式与候选平台调研）
- 已并入 **v1.1.1**：直播叠加层（OBS 浏览器源）、离屏采集、遮挡模式（详见下方 v1.1.1）

### 变更

- 点歌/连接/播放的提示默认**不再弹 Windows 气泡**：只写日志 + 更新托盘菜单状态行，避免直播时右下角反复弹通知影响键鼠输入判定；需要气泡可在「弹幕点歌 → 点歌/播放时弹气泡提示」打开

### 修复

- 点歌播放失败时 WebView2 不通知上层，会静默卡住；现在报错并自动跳下一首
- `WebView2Player.Failed` 事件只声明未触发（备用地址也失败时无人处理）

## v1.1.1

### 新增

- **直播叠加层（OBS 浏览器源）**：托盘开启后得到一个本地地址，OBS 添加「浏览器」源粘贴即用。桌面浮窗可以关掉，观众端照常显示——「自己打游戏看不到、直播里看得到」。
- **离屏采集模式**：浮窗移到所有显示器之外，主播屏幕上完全看不到；窗口仍然可见，直播姬 / 直播伴侣用「窗口采集」选 `Music Toppin` 即可（已实测直播姬可用）。
- **遮挡模式**：取消置顶并压到 Z 序最底，被全屏/无边框游戏盖住；适合只能抓「屏幕内」窗口的采集软件。
- 三种采集模式互斥，设置会记住，重启后保持。

### 说明

- 叠加层地址端口从 4681 起自动找空闲，页面背景透明、配色与桌面浮窗一致
- 切回桌面且没有窗口遮挡时，遮挡模式会露出浮窗；这种情况建议用离屏采集

## v1.1.0

### 新增

- **自定义安装目录**：安装界面可以直接改路径或点「浏览…」；`/S /DIR="D:\Apps\MusicToppin"` 支持静默指定；装到受保护目录会自动提示以管理员身份重跑；升级时沿用上次安装位置
- **自定义锁定快捷键**：托盘右键「锁定快捷键」→ 按下即录制，必须带 Ctrl/Alt/Shift；被占用会提示并自动退回原组合；可彻底禁用
- **自动更新**：读取更新清单（自建 JSON 或 GitHub Releases API）→ 提示新版本 → 下载、SHA256 校验 → 静默覆盖安装并自动重启；发布方可只挂一个静态 JSON
- **V2 起步**：点歌指令解析（`点歌` / `點歌`、`wy` / `qq` / `am` 前缀、`id:123`、`BV 号`、`b23.tv` 短链）+ 队列核心（去重、用户冷却、歌曲冷却、上限、顶歌、按人撤回），附 27 项单元测试
- 文档：`docs/v2-architecture.md`（含 BV 点播的可行性评估）、`docs/code-review-v1.md`（三轮独立评审与修复记录）、`docs/distribution.md`

### 修复

- 干净构建会残留上次产物并被打进安装包（安装包 109.5 KB → 85.5 KB）
- 解锁后 1 秒内被自动回锁，编辑模式几乎不可用
- 首次启动的上屏向导会弹两次（嵌套模态）
- 多显示器下位置被强制拉回主屏，负坐标副屏判定为非法
- 锚点定位不做屏幕夹取，长标题/高 DPI 下卡片会顶出屏幕
- 颜色菜单色块错位（预设和透明度项被贴上色块，歌名/歌手永不刷新）
- 拖动没有鼠标捕获，MouseUp 丢失后窗口粘着光标
- 全局音量峰值冒充「某播放器正在播放」——改为按进程音频会话判断
- 选源无滞回导致历史与「已播 N 首」被反复写脏
- SMTC 元数据刷新失败后永久陈旧；轮询无看门狗
- 安装中关窗会崩溃并留下半安装
- 静默安装失败仍弹模态框、退出码恒为 0（现在返回 0/1）
- 透明度滑块每动一格写一次注册表

## v1.0.0

- 首个版本：击杀播报风格悬浮窗，双通道读取系统正在播放（SMTC + 窗口标题/音频会话）
- 歌名/歌手完整换行、上一首、进度条、暂停态
- 下方「播放完毕 / 更早播放」灰卡堆叠与下移动画
- 自定义颜色（主题色/歌名/歌手）与背景透明度
- 位置预设 + 自由拖动 + 锚点记忆
- 鼠标穿透（打游戏不误触）+ 一键绿幕模式 + 首次启动上屏向导
