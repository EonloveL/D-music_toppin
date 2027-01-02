# 协作看板（开发 / 评审）

> 约定：任务状态只用 `待评审 / 待开发 / 开发中 / 待验证 / 已完成 / 阻塞`。
> 开发侧负责实现与本地验证；评审侧负责方案确认、独立 code review 与验收复核。

> **当前状态（2027-01-02 v1.12.10 已发布）**：**T-143（平台歌曲 ID/URL 点歌与歌手感知搜索重排）、T-144（Spotify Track ID/URI/URL 点歌与歌手重排）、T-145（网易云 EAPI v1 取流、剔除冲突 MUSIC_A 与精确失败原因）已完成并随 v1.12.10 正式发布**（分支 `feat/song-id-and-match-ranking`：`8fb6ddf` v1.12.9 → `2631599` T-143 → `4965aaa` T-144 → `805011c` T-145 → OpenCode 三路审查返修代码冻结 **`081dec0a110e7016e72123f7d761e829fad52119`**；两轮首轮审查发现的 H/M 项全部闭环或按既有契约合理保留，三位独立终稿复核对同一冻结 SHA 全部判**「可发布」**（A/B/C 均 0B/0H/0M，共 8 项非阻断 L 观察）；release commit 相对 `081dec0` 生产代码与 `tests/` 零差异，仅版本 bump 到 **1.12.10** 与手册/截图/公开文档/COLLAB 更新，`PageVersion` 保持 **31**（`OverlayServer.cs` blob `f3d7c521d9d34a1950e3268609b698ded00909d5` 与 v1.12.9 一致），单测 **1648/0**（较 v1.12.9 的 1504 净增 144）；已发布的 v1.12.9（Release `id=503387428`）与 v1.12.8（Release `id=502492873`）tag 与 Release 不覆盖、保持原样，详见下方「v1.12.10 发布收口记录」）。T-142 已随 v1.12.9 发布，T-138～T-141 已随 v1.12.8 发布，T-136～T-137 已随 v1.12.7 发布，T-116 已获用户真机验收通过；下方 v1.12.9 及更早历史发布记录与排期区块原样留存。

## v1.12.10 发布收口记录（2027-01-02，OpenCode）

### 1. 性质、任务编号、提交链与代码冻结关系
- **性质**：本版为正常功能/修复版本（非 hotfix），基于已发布 v1.12.9（`8fb6ddf`）之后的 3 个 Antigravity 提交与 OpenCode 统一返修代码冻结提交。发布版本号按标准递进定为 **`v1.12.10`**；已发布的 `v1.12.9`（`8fb6ddf`，tag `v1.12.9`，Release `id=503387428`）与 `v1.12.8`（`3522694`，tag `v1.12.8`，Release `id=502492873`）**保持不动、绝不覆盖**。
- **任务编号与范围**：**T-143**（`2631599` 平台歌曲 ID/URL 点歌与歌手感知搜索重排）、**T-144**（`4965aaa` Spotify Track ID/URI/URL 点歌与歌手重排）、**T-145**（`805011c` 网易云 EAPI v1 取流、剔除冲突 `MUSIC_A` 与精确失败原因）；下一空闲号顺延为 **T-146**（状态只用 `待评审 / 待开发 / 开发中 / 待验证 / 已完成 / 阻塞`）。
- **分支与提交链**：`feat/song-id-and-match-ranking` 基于 v1.12.9 release commit `8fb6ddf`：`8fb6ddf` → **`2631599`**（Antigravity T-143）→ **`4965aaa`**（Antigravity T-144）→ **`805011c`**（Antigravity T-145）→ **`081dec0a110e7016e72123f7d761e829fad52119`**（OpenCode 合并两轮三路审查 findings 的统一返修**代码冻结提交**，14 个 `.cs` 文件：8 生产 + 6 测试纯增 67 条断言，相对 `805011c` 旧断言 0 删改）。未 rebase、未改写任何 Antigravity 提交。
- **release commit 相对 `081dec0` 的差异**：生产代码与 `tests/` 零差异——`OverlayServer.cs` git blob 恒为 `f3d7c521d9d34a1950e3268609b698ded00909d5`（与 v1.12.9 完全一致，`PageVersion` 保持 **31**，叠层 HTML/JS 未改无需刷新浏览器源），`build.ps1` 与 `run-tests.ps1` 在 `805011c..081dec0` 与 `081dec0..release` 均零改动；仅运行 `bump_v1126.py 1.12.10 1.12.9 2027-01-02` 改 `VersionInfo.cs`（`1.12.10.0`/`1.12.10`）、`installer/Installer.cs`（`Version = "1.12.10"`，UI 显示 `v1.12.10`）、`MusicToppin.csproj`（`<Version>1.12.10</Version>`）与 `build_manual.py`（`VERSION`/`DATE_ISO`/`PAGE_VERSION=31`，人工同步跨年 `DATE_DISPLAY="2027 年 1 月"` 并补充点歌 ID/链接/Spotify/歌手重排/EAPI v1 与精确失败原因说明），以及手册/截图/README/CHANGELOG/roadmap/distribution/v2 文档/COLLAB。旧 v1.12.9 手册 PDF/DOCX 已 `git rm`，仅替换 `docs/screenshots/installer.png`（`v1.12.10`），其余历史引用图未动。

### 2. 两轮三路独立审查、OpenCode 返修与终稿复核（终稿全部判「可发布」）
- **首轮审查（Antigravity 提交 `2631599`/`4965aaa`，基线 `8fb6ddf`）**：R-A 需返修 0B/1H/4M/6L（`RA-H1` 纯多词歌名被二分猜歌手硬过滤删掉精确原唱 `Bad Guy`/`Purple Rain`/`lo-fi`/`Stand by Me`/`平凡-之路`；`RA-M1` 简繁差异 `米津玄师/米津玄師` 误杀与死分支 `Score>=20`；`RA-M2` 版本词当歌手；`RA-M3` DJ 艺名被版本降权；`RA-M4` 2 字符拉丁艺人子串误中 `IU`→`Liu`；`RA-L1..L6` songmid 大小写去重、URL 多链接/嵌套/`123abc`/`id=0`/重复 `id`、`local` 前缀被 URL/`id:` 绕过、`IsPositiveNumericId` 18 位上限、`Rank` 幂等、正则二次回溯与括号 O(n)）；R-B 需返修 0B/0H/2M/3L（`RB-M-1` `点歌 spotify:track:` 被旧前缀截掉 `spotify:`；`RB-M-2` QQ songmid 反查失败无 `HintTitle` 盲取流绕过黑名单与时长上限；`RB-L-1..3` 跨写法去重已知边界、句读边界、循环 `break` 与纯函数零覆盖）；R-C 需返修 0B/0H/1M/1L（`RC-M1` 同`点歌 spotify:track:`；`RC-L1` `LookupByIdOverride` 死钩子；net48/依赖/async/注入/日志/`finally`/0 外网/1504→1568 计数/编译全通过）。
- **EAPI 追加提交 `805011c` 专项审查（基线 `4965aaa`）**：R-A 需返修 0B/1H/2M/5L（`RA-E-H-1` `-460`/传输失败无差别级联与绕过代理直连；`RA-E-M-1` 全局 `LastFailureHint` 串台；`RA-E-M-2` `PickMoreInformative`/`FormatPlayFailureReason` 将 VIP `fee=1` 误诊为无版权/下架；`RA-E-L-1..5` `<0x20` JSON 转义、HTTP 460 错误体丢失、中文字面子串门槛/双括号、Cookie 键名规范、payload/AES 断言过宽）；R-B 需返修 0B/1H/4M/2L（`RB-E-H-1` EAPI Trial `trialHasUrl` 与 `effectiveFee` 否决 `OuterUrl` 致 5 类基线可播歌直接失败回归；`RB-E-M-1..4` 来源串台、并发/跨 `await` 串扰、候选覆盖、请求放大与无取消/超时；`RB-E-L-1..2` `detailFee` 误判与死参数/冗余代理检测）；R-C 需返修 0B/0H/1M/2L（`RC-E-M-1` 来源隔离；`RC-E-L-1` 候选 hint 覆盖；`RC-E-L-2` 变异 Mut-A 引号不转义 / Mut-B 密钥改 1 字符均未被旧测试抓住；EAPI 加密经双 AES 库 42 组向量与 CNG 解密交叉验证正确，连接池无雪崩，1581/0 与 0 外网通过）。
- **OpenCode 返修（`081dec0a110e7016e72123f7d761e829fad52119`）**：
  - `SongMatchRanker.cs`：`WholeTitleExact` 过滤豁免与排序优先 + 空格猜歌手强匹配；2619 对离线系统 NLS 烘焙繁→简折叠表；死分支改为可达 `WholeTitleExact` 豁免；精确版本词集禁作 `artistPart`（不误伤 `DJ Okawari`）；缺失词判定改 `歌名包含 or ScoreArtistMatch>0`（修 `iu` 在 `liu` 内子串误判）；版本标记只扫歌名；短拉丁艺人禁子串并支持 `feat.`/`ft.`/`with` 与 CJK 后缀前缀；去位置项实现严格幂等；括号剥离与别名提取改单遍 O(n) 扫描。
  - `SongRequest.cs`/`RequestQueue.cs`：`Uri` 白名单按文本顺序非重叠 URL token 解析 + 精确参数边界（多链接取先、嵌套不误提、冲突 `id`/`123abc`/`id=0` 拒绝不回落搜 URL、`/song/<id>` 与百分号编码支持）；`local`/`am`/`bv` 不被链接或 `id:` 覆盖、显式平台与链接冲突拒绝；`long` 全范围与前导零归一、裸数字去零 ≥5 位；`IsId` 去重与冷却大小写敏感 `Ordinal`。
  - `SpotifyClient.cs`/`QQMusic.cs`/`TrayApp.cs`：Spotify 前缀/入口解析下沉 `SpotifyClient.cs` 并回拼校验 `spotify:track:`（修 `点歌 spotify:track:`/`sp:track:` 全半角）、句读右边界、中段无 scheme 链接、伪域名与 23 位拒绝、404/429/网络中文提示、统一冷却键与入口单测；QQ 反查失败无 `HintTitle` 不盲播（`BuildResumeRequest` 断点续播保留），`LookupByIdOverride` 在测试中实际使用；TrayApp 预览黑名单剔除覆盖 QQ `IsId`。
  - `Netease.cs`/`SongResolvers.cs`/`TrayApp.cs`：`-460` 立即止损并跳出候选循环（1 次请求）、EAPI 传输失败跳同路由 `standard`、仅传输失败且代理启用才直连（业务失败不绕代理）、恢复基线 `OuterUrl` 兜底资格（S1/S2/S3/S4/S6 可播、S5 一致不 outer，`-460`/全传输失败不 outer）、超时收敛 8s 与 `Expect100Continue=false`、`PostEapi` 读回并释放非 2xx JSON 错误体（HTTP 460 `code:-460`）、`<0x20` 严格转义、Cookie 规范键名/去 `osver`/去引号、`FormatPlayFailureReason` 分清新顺序（网络超时/`-460`/`301`/Trial/`fee=1` VIP/404/数字专辑），失败原因按值 `out`（`ResolveWithDiag` 跟踪 `neteaseAttempted`，`TrayApp` 三元组带回局部变量，不再读全局 `LastFailureHint`）彻底消除串台与并发覆盖，`DescribeResolveFailure` 来源守卫排除 QQ/B 站/`Auto+IsId QQ songmid` 且无子串门槛/双括号；队列解析取消令牌（`StopOwnPlayback`/新解析取消旧任务）+ 45 秒超时跳过保护（续体仍回 UI 线程）；新增 6 个离线测试钩子（`EapiLevelHook`/`LegacyPlayerJsonHook`/`OuterUrlHook`/`SystemProxyActiveHook`/`SearchHook`/`LookupHook`，生产全 null、测试 `try/finally` 全恢复）与 KAT/独立 AES 解密/控制字符/止损矩阵/S1–S6/并发隔离/回环 `PostEapi` 回归测试。
- **终稿独立复核（对同一代码冻结提交 `081dec0a110e7016e72123f7d761e829fad52119`）**：因原审查模型月额度耗尽，改由 3 位使用当前可用模型的独立复核员并行重做终稿窄复核（各自独立 `git archive` 副本 `E:\m143fa/fb/fc` 与隔离 env，证据写 `review-final-v11210\{A,B,C}\report.md`，不覆盖前两轮证据），**三位全部判「可发布」**：
  - **复核 A（解析/重排/EAPI 纯函数）：可发布，0B / 0H / 0M / 3L**：原两轮 16 项 findings 全闭环（`RA-M1` 跨语言拼音别名安全取舍明确接受）；实测 `Bad Guy`/`Purple Rain`/`lo-fi`/`Stand by Me`/`平凡-之路`/`Lemon 米津玄师`/`周杰伦 翻唱`/`Flower Dance`/`IU` vs `Liu`/URL/19 位 ID/幂等 fuzz/49,893 字畸形串 10 次 11ms/50k 未闭合括号 10 次 7ms 等全过；双模式 1648/0、0 非回环连接全过。
  - **复核 B（平台链路/队列/TrayApp/EAPI 网络）：可发布，0B / 0H / 0M / 3L**：`RB-M-1/2`、`RB-E-H-1`、`RB-E-M-1..4`、`RB-L-2/3`、`RB-E-L-1/2` 全部闭环（`RB-L-1` QQ 数字 songid↔songmid 跨写法去重需联网映射，合理保留非阻断）；Spotify 入口全写法、QQ 反查失败 Vkey=0、请求次数/止损矩阵、S1–S6、17 组来源矩阵、并发隔离、`TrayApp` 取消/45s 超时/UI 续体均独立实测通过；全量 101 源 0 error/0 warning、双模式 1648/0、0 注册表写入与主仓未改自证通过（其首版探针误留 1 行 QQ 真实调用已披露并修正，最终探针与所有单测运行非回环 = 0）。
  - **复核 C（红线/测试/变异/0 网/HKCU）：可发布，0B / 0H / 0M / 2L**：`RC-M1`/`RC-L1`/`RC-E-M-1`/`RC-E-L-1`/`RC-E-L-2` 全闭环；变异复测 **Mut-A**（引号不转义）、**Mut-B**（`EapiKey` 改 1 字符）现均被单测非零退出杀死（Mut-B 明确 FAIL KAT 断言），额外 **Mut-C**（`ShouldTryOuterUrl` 恒 true）4 条断言命名 FAIL（被杀死；Mut-A/B 以未捕获异常终止属非阻断 `F-C-L-1`）；net48/零新依赖/零新常驻 Timer/`PageVersion=31`/日志脱敏/静态恢复/计数精确构成（1504→1581→1648、静态 1421→1498→1565 均 +144）/PS 5.1 4 次与干净 System32 2 次 1648/0/TCP UDP 0 非回环（远端仅 `127.0.0.1`）/全量 101 源直接 `csc` 0 error/0 warning/HKCU 与主仓自证全过。
- **非阻断已知小边界（8 项 L 观察 + `RB-L-1`，均不影响发布，不改冻结 SHA 以保持终稿确认有效，可作为后续 T-146+ 可选微调）**：① `RB-L-1` QQ 数字 songid 与 songmid 跨写法去重/冷却未合并（需联网映射，无错播/规则绕过）；② `F-A-L-1` 查询侧版本词仍扫整串含歌手名（`Flower Dance DJ Okawari` 时 `WantsDj=true`，原唱默认仍排第一）；③ `F-A-L-2` `PickMoreInformative` 未保护 `RootCode==301`（与旧版 404 并存时可能显示下架文案）；④ `F-A-L-3` 无 scheme 外层非音乐域参数嵌套平台链接仍可能被提取内层；⑤ `F-B-1` `Netease.Resolve` 入口取消预检位于 Lookup/Search 之后（生产队列路径由 `Resolvers` 预检，仅极窄竞态）；⑥ `F-B-2` 音乐链接紧贴中文逗号无空格会被拒（带空格/句点/括号/分享文案正常）；⑦ `F-B-3`/`F-C-L-2` 45s 超时迟到任务异常默认忽略/延迟未取消且 QQ 路径不接收取消令牌（结果由 generation 丢弃）；⑧ `F-C-L-1` 变异崩溃时测试诊断未包 `try/catch`（仍以非零 exit 拦截变异）。

### 3. 安全与红线执行记录
- **用户实例保护**：用户自己的安装版 `MusicToppin.exe`（PID **31676**，`E:\Music Toppin\MusicToppin.exe`）全程正在运行；全部审查、返修、最终测试与构建**未杀、未 attach、未重启、未覆盖安装、未运行安装器或 `Uninstall.exe`**；结束时仍为同一实例正常运行。所有测试/审查/构建子进程 `TEMP/TMP/LOCALAPPDATA/APPDATA` 均使用各自隔离环境目录（`E:\m143*-env`、最终 `E:\m143rel-env`）。
- **HKCU / 真实 AppData**：所有审查与最终测试仅 `winreg.KEY_READ` 只读快照，零 `AppSettings.Save()`/`RegOverridePredefKey`/写注册表调用；最终测试与唯一构建窗口 HKCU `LastWriteTime` 恒定 `134433361075518922`、值集合 0 变化。审查窗口内用户实例自身刷新过 `RecentTracks`/`NeteaseCookie`（属用户实例自写，非测试写入；**不回写旧 `.reg` 覆盖用户新登录态**），85 个非易变恢复参考键保持恢复后值不变。
- **0 真实平台 API 请求**：全部单测与最终测试/探针非回环 TCP/UDP 采样均为 0（含显式检查本机 TUN 代理 fake-IP `198.18.x.x`）；EAPI 加密/协议/回环 `PostEapi` 均为离线向量或 `127.0.0.1` 回环验证。如实披露的审查探针侧边角（非产品/单测行为）：`r1-eapi` 早期 R-C 探针 `"\r\n123".Trim()` 误发 1 次 QQ 只读详情请求（round1 已披露）、终稿复核 B 首版探针残留 1 行 QQ 匿名详情请求（已立即删除并改全钩子零外网）、复核 C 变异崩溃子进程触发 `WerFault.exe` 外部上报（非 `unit-tests.exe` 请求）——均已记录且不影响最终单测 0 非回环结论。

### 4. 最终唯一测试、唯一构建与手册/ZIP 核验
- **最终测试（版本 bump 后唯一一次 `run-tests.ps1`，PS 5.1 隔离 `E:\m143rel-env`）**：**exit 0，1648 通过 / 0 失败**（相对 v1.12.9 的 1504 净增 144：Antigravity +77 + OpenCode +67）；干净目录仅 `PATH=C:\Windows\System32` 单文件 `unit-tests.exe` → **1648/0（exit 0）**；`tests/run-player-js-tests.ps1` → PASS；测试与构建全程非回环 TCP/UDP = 0、HKCU 指纹 0 变化。
- **唯一一次最终 `build.ps1`（此后未重跑）**：exit 0，stderr **0 字节**，构建日志无 error：`MusicToppin.exe` **2,615,808 B（2554.5 KB，`FileVersion 1.12.10.0`）**、`payload.zip` **5,941,679 B（5802.4 KB，含精确 25 个 `assets/outro`、共 42 文件条目且与 `build\app` 逐字节一致）**、`MusicToppin-Setup.exe` **6,132,736 B（5989.0 KB）**。打包前后核对 `MusicToppin-Setup.exe` SHA256 恒等于原构建值 `2367bbd28100997182258bf68cd38e020d1e49c24ab47d2a6daa27c4b6073fe9`。
- **手册**：`build_manual.py` 活段新增精确 ID/链接/Spotify 点歌、歌手感知重排与防错歌规则、网易云 EAPI v1 取流与精确失败原因、时长预览/黑名单预检口径；`DATE_DISPLAY="2027 年 1 月"`；重拍 `installer.png`（`v1.12.10`）并由 `build_manual.py` 同步生成手册素材 `docs/manual/assets/installer-crop.png`，其它历史引用图未动；旧 v1.12.9 PDF/DOCX 已 `git rm`。手册共 **69 页**，硬门禁审计 **AUDIT_GATE: PASS（exit 0）**：非末页最低填充 **48.2%**、0 缺失标题、0 页底孤立标题、必填词缺失 0、禁用词与旧口径残留 0、`PAGE_VERSION == C# PageVersion == 31`；封面、第 20/22/26/29 页已 115 DPI 渲染人工目检。
- **离线 ZIP（用 `pwsh` 运行 `build_release_docs.ps1 -Version 1.12.10`）**：exit 0；ZIP 共 **83 文件条目**（82 个与打包时工作树逐字节一致 + `开始阅读.txt`），不含 `COLLAB.md` 与旧 v1.12.9 手册、含新 v1.12.10 手册与 `installer.png`、所有文本无 `@@`。
- **公开文档**：`README.md`、`CHANGELOG.md` 新增 v1.12.10 段且历史 `## v*` 段逐字节不变（27 / 56 段断言）；`docs/roadmap.md`（当前版本、最新发布块、已实现清单、T-143～T-145 行）、`docs/distribution.md`、`docs/v2-architecture.md`、`docs/v2-handoff.md` 同步完成。

### 5. 固定 4 资产清单（本地已核验；远端推送与 Release API 核验在 commit 后执行并在发版汇报给出结论）
- 目标：附注 tag `v1.12.10` 指向 release commit，`main`/`dev` 从 `8fb6ddf` 纯 `--ff-only` 快进并推送；创建 GitHub Release `v1.12.10`（Latest、非 draft、非 prerelease、target `main`，正文附 4 个 SHA256），并用 `gh api` 核验 `size`/`digest`（`sha256:<小写 hex>`）/`state=uploaded` 与下表一致，同时复核 `v1.12.9`（`id=503387428`）与 `v1.12.8`（`id=502492873`）的 Release 与 tag 未被改动。

| 资产 | 精确字节 | KB | SHA256（小写） |
|---|---|---|---|
| `MusicToppin-Setup.exe` | 6132736 | 5989.0 | `2367bbd28100997182258bf68cd38e020d1e49c24ab47d2a6daa27c4b6073fe9` |
| `manual-v1.12.10.pdf` | 7550440 | 7373.5 | `0c7e9771a13a96ad29e9092bb89607c4bf538229be4f60f5455e58431add2bb0` |
| `manual-v1.12.10.docx` | 17370153 | 16963.0 | `f128a07535fca245bf52b0a263dfe9f970899b5f9a493eb4b231b4ff0bd3b7d6` |
| `MusicToppin-Docs-v1.12.10.zip` | 52530002 | 51298.8 | `e884c8ed96420bf3ae57f82cab855fccac251db5fe736cc67a0fa9946bfcc8ba` |

---

## v1.12.9 发布收口记录（2026-12-30，OpenCode）

### 1. 性质、任务编号、提交链与代码冻结关系
- **性质**：本版是 **v1.12.8 的点歌列表叠层显示热修复（hotfix / fix for 1.12.8）**，发布版本号定为 **`v1.12.9`**（用户已明确选定该版本号策略，因为已装 `1.12.8` 的客户端 `Updater` 按 `info.Version <= CurrentVersion` 判断，同号覆盖不会触发自动更新，且不能覆盖已下载旧包的 SHA256）。已发布的 **tag `v1.12.8`（指向 `3522694`）与 GitHub Release `id=502492873` 保持不动、绝不覆盖**。
- **任务编号**：**T-142**（下一空闲号顺延为 T-143；状态只用 `待评审 / 待开发 / 开发中 / 待验证 / 已完成 / 阻塞`）。
- **分支与提交链**：`fix/ext-style-queue-list` 基于 v1.12.8 release commit `3522694`：`3522694` → **`85aed55`**（基础修复提交，作者 Eonlove，`PageVersion` 30→31）→ **`7faebfd`**（OpenCode 首轮矮源边界收紧）→ **`de4612202e5f0fbd7631fae7780ec420352918b8`**（OpenCode 修 R-A 的 M1/M2 后**最终代码冻结提交**，短号 `de46122`）。未 rebase、未改写 `85aed55` 或任何他人提交。
- **release commit 相对 `de46122` 的差异**：生产代码与测试代码零差异——`OverlayServer.cs` git blob 恒为 `f3d7c521d9d34a1950e3268609b698ded00909d5`，`tests/`、`build.ps1` 与 `de46122` 完全一致；仅运行 `bump_v1126.py 1.12.9 1.12.8 2026-12-30` 改 `VersionInfo.cs`（`1.12.9.0`/`1.12.9`）、`installer/Installer.cs`（`Version = "1.12.9"`，UI 显示 `v1.12.9`）、`MusicToppin.csproj`（`<Version>1.12.9</Version>`）与 `build_manual.py`（`VERSION`/`DATE_ISO`/`PAGE_VERSION=31`），以及手册/截图/README/CHANGELOG/roadmap/distribution/v2 文档/COLLAB。`PageVersion` 保持 **31**（相对 v1.12.8 的 30 升级，31 此前未对外发布）。

### 2. 三路原审查员窄复核与终稿确认（全部判「可发布」）
- **对中间冻结 `7faebfd` 的窄复核**：R-B 判「可发布」（0B/0H/0M/1L），R-C 判「可发布」（0B/0H/0M/1L），R-A 判「需返修」（**0B/0H/2M/1L**），提出 `RA-R129-M1`（OpenCode `7faebfd` 的通用 CSS 把黑胶样式 4 在 ≤300px 也限高 122px，而 JS `qSmallTiny` 排除了样式 4 → `261–300px` 落入「CSS 限高硬裁、JS 不截条」半行缝隙）与 `RA-R129-M2`（`?ow=compact` 典型源 `900×320`/`640×360` 位于 `301–360px` 断点上方，默认 100% 缩放恢复 368px 宽列表四角压卡片文字）及非阻断 `RA-R129-L1`（`?syncPos=1` 极小门槛既有重叠）。
- **OpenCode 修复（`de46122`）**：按用户先前授权「顺手修边界后发」原则，去掉 `qSmallTiny` 的 `st.style !== 4` 排除（修 M1）；新增 `qSmallMid`（扩展样式 5–12 在严格区间 `(min-height:301px) and (max-height:360px) and (max-width:1000px)` 截断）与对应 CSS 紧凑列表 + 水平硬隔离（`left/right:170px` + `scale(.62)`，≤430px 超窄 `128px` + `140px` + `scale(.48)`），并给 `has-sc.sc-top` 仅追加 `top:96px` 让顶部 SC（实测全部覆盖无 SC/底 SC/顶 SC）。**按用户明确决定不改 `RB129-L1` 与 R-C 的非阻断 `L1`**。
- **对终稿冻结 `de46122` 的增量终稿确认（三位全部「可发布」）**：
  - **R-A：可发布，0B / 0H / 0M / 2L**（报告 `C:\Users\linbo\AppData\Local\Temp\opencode\review-ra-v1129\final2\report.md`）：M1/M2 完全闭环；M1 246 组 + 全 13 样式 312 组防缝隙矩阵 `halfRowBad=0` 越界 0；M2 无 SC 528 组 + SC 顶/底 384 组列表-卡片重叠全 0、transform 被 SC 抢回 0 次、切角 256 瞬态样本 0 重叠越界；3200 组主矩阵全绿、v30→v31 升级恰好 reload 1 次保参（`ow=compact`/`sc`/`syncPos` 保留）。非阻断 L：`RA-R129R2-L1`（黑胶 `.vpeek` 外框局部贴边、文字 100% 不遮，属普通卡选角取舍）与 `RA-R129R2-L2`（SC 高优先浮层既有接触，选背向 SC 对角全为 0）。
  - **R-B：可发布，0B / 0H / 0M / 1L**（报告 `review-rb-v1129\final2\report.md`；唯一 L 为 `RB129-L1` 用户拍板保留项）：单测 1504/0 与干净目录 `System32` PATH 1504/0；`TestRun.Check` 净增 9 项（`OverlayTests` 55→64，`85aed55` +3、OpenCode +6），只加严不放宽；M1 9/9 与 M2 19/19 与顶部 SC 5/5 全过、末行距盒底恒有 7px 富余；确认托盘「大小」菜单真实标签为 `小 80%`/`标准 100%`/`大 120%`/`特大 150%`（无 60% 项），据此修正手册与 README 活段原先「60%~180%」的不精确表述。
  - **R-C：可发布，0B / 0H / 0M / 1L**（报告 `review-rc-v1129\final2\report.md`；唯一 L 为 R-C `L1` 用户拍板保留项）：`setInterval(` 恒 1、`setTimeout` 基线 10 不变、`requestAnimationFrame` 2 不变；25 资产集合与 26 处 `?v=31` 全对；新区间稳态 10s `#owQueue` childList/attribute 全 0；跨 `qSmallAll` 真实翻转阈值恰好 1 批次（300→301 窄扩展源两档桥接保持 true 故 0 多余重建属正确设计）；性能开销在噪声级（±0.35 ms/s 内）。

### 3. 本轮内部测试环境 HKCU 误写事故与用户授权恢复记录（重要安全备忘）
- **事故经过**：2026-12-30 **10:09:05.655**，R-B 为自己的设置持久化测试向测试宿主插补丁时，把调用 `AppSettings.Save()` 的代码插到了 `try/finally` **之外**（`finally` 已恢复 `RegOverridePredefKey` 真实 HKCU 映射），导致测试进程误写真实 `HKCU\Software\MusicToppin`（值个数仍 117，但值被 `AppSettings.Default()` 覆盖为默认，`NeteaseCookie`/`QQMusicCookie` 被清空为 `''`）。**与产品代码无关**。事故前后用户 `MusicToppin.exe` 均未在运行，因此用户尚未读到被覆盖设置。
- **紧急止损**：OpenCode 立即给仍在运行的 R-A/R-C 发硬性禁令（禁止任何写真实 HKCU API 与 `AppSettings.Save()`，禁止擅自恢复写真实注册表）；R-B 自身修复宿主位置与加哨兵后验证 10:09:05 后 0 再写。随后用只读提问征得用户拍板。
- **用户授权恢复（于 10:34:55 完成）**：用户明确选择「授权写回非敏感参考值 + 先备份」。OpenCode 执行：① 先 `reg export` 把完整 117 值导出两份标准 `.reg` 备份（桌面 `MusicToppin_HKCU_Backup_BeforeRecovery_20261230_103454.reg` 与 Temp `v1129-tools` 同名文件，可双击回滚）；② 用 `winreg.SetValueEx` **只写 85 个白名单非敏感参考键**（昨天只读参考子集非敏感值，其中 `QueueListEnabled=1`、`QueueListCorner='br'`、`QueueListScale=100` 强制使用事故前精确捕获值），严格排除 4 个 DPAPI Cookie/Token 与昵称/Uin（保持空值让 UI 如实提示未登录）与 `RecentTracks`（保留当前记录）；③ 独立只读快照回读验证 **85 个白名单键 100% 等于期望值、其余 32 个非白名单键 0 变化、键值总数仍为 117**，并在桌面写说明文件 `MusicToppin_Registry_Recovery_Note_20261230_103454.txt`（已修正 `Style` 不在参考子集故保持 0 的如实说明）。
- **恢复后完整性连续验证**：R-A/R-C/R-B 终稿审查及 OpenCode 版本 bump + 最终测试 + 构建全程只读采样真实 HKCU，`LastWriteTime` 原始值恒为 **`134430716952314878`（2026-12-30 10:34:55.231）**、全值哈希未变，**自恢复后至发版构建完成再无任何写入**。剩余待用户本人手动完成的事项：**下次启动软件后在「曲源（登录）」重新扫码登录网易云音乐与 QQ 音乐**（Cookie 为 DPAPI 密文被清空后无法找回）；如需恢复昨天 `Style=4` 黑胶可在托盘切换或另行确认补写。
- **防再犯硬规则（后续所有会话/审查必须遵守）**：测试宿主优先不编译 `Settings.cs`（采用回环 HTTP `/state` 内存注入或只读文件状态）；任何持久化测试必须全程位于 `RegOverridePredefKey` 生效的 `try` 块内、`finally` 恢复之前，且每次 `Save()` 前做临时键句柄/哨兵断言；补丁插桩不得用可能出现在 `finally` 外的锚点字符串；默认严禁 `AppSettings.Save()` 写测试。

### 4. 最终唯一测试、唯一构建与手册/ZIP 核验
- **最终测试（版本 bump 后唯一一次 `run-tests.ps1`，PS 5.1 隔离 `E:\m129rel-env`）**：**exit 0，1504 通过 / 0 失败**；干净目录仅 `PATH=C:\Windows\System32` 单文件 `unit-tests.exe` → **1504/0（exit 0）**；玩家 JS 测试 PASS。整个 bump+测试+构建窗口真实 HKCU 指纹 0 变化。
- **唯一一次最终 `build.ps1`（此后未重跑）**：exit 0，stderr **0 字节**、构建日志 0 warning/error；`MusicToppin.exe` **2,559,488 B（2499.5 KB，`FileVersion 1.12.9.0`）**、`payload.zip` **5,904,463 B（5766.1 KB，含精确 25 个 `assets/outro`、共 42 文件条目且与 `build\app` 逐字节一致）**、`MusicToppin-Setup.exe` **6,095,360 B（5952.5 KB）**。打包前后核对 `Setup.exe` SHA256 等于原构建值 `be43cf33...`。
- **手册**：`build_manual.py` 活段修正「且会抑制点歌列表」「OW 紧凑源不显示」「大小 60%~180%」旧口径，写入真实四档大小标签、默认关闭、`?ow=compact` 仅样式 3、空队列与汇总 K 口径、下播隐藏恢复、矮源紧凑与窄源避让阈值；新增 `queue-list-ext-style.png`（有队列实拍 + 空队列特写拼图，透明底示意注明）与更新 `installer.png`（`v1.12.9`），其它历史引用图未动（`git status docs/screenshots` 仅这 2 项变化）。`VERSION=1.12.9`、`DATE_ISO=2026-12-30`、`PAGE_VERSION=31`（拼接行未手改）。审计 **AUDIT_GATE: PASS（exit 0）**：**67 页**、非末页最低填充 **48.2%**、0 缺失标题、0 孤立标题、必填缺失 0、禁用 0、旧口径残留 0，额外禁用「且会抑制点歌列表」「OW 紧凑源不显示」「大小 60%~180% 可调」「当前页面版本v30」全为 0；封面、安装页、第 19/21/22 页已 115 DPI 渲染人工目检。旧 v1.12.8 PDF/DOCX 已 `git rm`。
- **离线 ZIP**：用 **`pwsh`** 跑 `build_release_docs.ps1 -Version 1.12.9` → exit 0；ZIP 共 **83 个文件条目**（82 个与打包时工作树逐字节一致 + 生成 `开始阅读.txt`），不含 `COLLAB.md` 与旧手册、含新 v1.12.9 手册与 `queue-list-ext-style.png`、所有文本无 `@@`。

### 5. 固定 4 资产清单（本地已核验；远端推送与 Release API 核验在 commit 后执行并在发版汇报给出结论）
- 目标：附注 tag `v1.12.9` 指向 release commit，`main`/`dev` 从 `3522694` 纯 `--ff-only` 快进并推送；创建 GitHub Release `v1.12.9`（Latest、非 draft、非 prerelease、target `main`，正文注明 hotfix for 1.12.8 并附 4 个 SHA256），并用 `gh api` 核验 `size`/`digest` 与下表一致，同时复核 `v1.12.8` 的 Release `id=502492873` 与 tag 未被改动。

| 资产 | 精确字节 | KB | SHA256（小写） |
|---|---|---|---|
| `MusicToppin-Setup.exe` | 6095360 | 5952.5 | `be43cf33ef0a06a13abff22389a133b697c5ae7e95b8fdf7a405d725a4527fe3` |
| `manual-v1.12.9.pdf` | 7516315 | 7340.2 | `d12ca45d20e0f1e70a7f0508c5f275037c9a73057f8590faa373e094e68cb4d9` |
| `manual-v1.12.9.docx` | 17366365 | 16959.3 | `778fcbbac1f742f3f969cffa602fb0501a8d120c22fa383e15c6bda8dc7153b6` |
| `MusicToppin-Docs-v1.12.9.zip` | 52487849 | 51257.7 | `4f06c5c30f75707275fc91f337cd909011ffa018fd97f86e94214f60d542a45c` |

---
## v1.12.8 发布收口记录（2026-12-29，OpenCode）

### 1. 范围、任务编号、提交链与版本
- **任务划分**：**T-138** 风格 6 白大理石 · 鎏金浮雕（Antigravity `ea45abe`）、**T-139** 风格 7 赛博朋克 · 雨夜霓虹（`ea45abe`、`38cde7b`）、**T-140** 风格 8 夏日清凉午后（`b7d4efc`、`e95bcbe`）、**T-141** 风格 9 治愈猫咖 · 喵呜茶话会（`b7d4efc`、`e95bcbe`、`8d9ba58`、`9a0440e`、动作图集 `fd30104`）。分支 `feat/outro-marble-cyber` 基于已发布 v1.12.7 `791c39d`。
- **不 rebase、不改写 Antigravity 历史**：提交链为 `791c39d` → Antigravity 6 个功能/美术提交（`ea45abe`、`38cde7b`、`b7d4efc`、`e95bcbe`、`8d9ba58`、`9a0440e`）→ OpenCode 首轮返修 **`5059859`** → Antigravity 动作图集 **`fd30104`** → OpenCode 去标签 **`b32fff8`** → 中间过渡 `59ab252` → **最终代码冻结 `7d1e2d1bae495ea92176b74caac6297fc591a3ca`**（`OverlayServer.cs` git blob `ae867a2297a0477be9b2c094c1a647f8930e700b`）。
- **release commit 与冻结代码的关系**：release commit 相对 `7d1e2d1` 生产代码零差异——仅运行 `bump_v1126.py` 修改 `VersionInfo.cs`（`1.12.8.0`/`1.12.8`）、`installer/Installer.cs`（`Version = "1.12.8"`，安装器窗口标题栏显示 `v1.12.8`；安装器 exe 沿用既有仅编 `Installer.cs` 方式故 Win32 FileVersion 资源保持 `0.0.0.0`）、`MusicToppin.csproj`（`<Version>1.12.8</Version>`）与 `build_manual.py`（`VERSION="1.12.8"`、`DATE_ISO="2026-12-29"`、`DATE_DISPLAY="2026 年 12 月"`、`PAGE_VERSION=30`），其余改动仅为手册/截图/README/CHANGELOG/roadmap/distribution/v2-architecture/v2-handoff/COLLAB。`OverlayServer.cs` 在 bump 前后 `git hash-object` 均为 `ae867a2297a0477be9b2c094c1a647f8930e700b`（与 `7d1e2d1` 完全一致），`PageVersion` 保持 **30**（29 与 30 均未对外发布，正式版 v1.12.7 为 28）。

### 2. 用户产品设计决定（替代纯静态轮换与动态搜索方案）
- **去标签**（用户原话："去掉猫咪上下的文字说明，因为会有动作说明对不上的问题，而且没必要说明品种用户自己看得懂"）：`.ot9-cat-tag` 在 `OverlayServer.cs` 与真实 DOM 中均为 **0**；仅静态立绘角落保留 `Zzz`/`♪` 等纯装饰环境符号。
- **保留跑动图集并固定轮换跑位**（用户原话："我觉得猫咪跑动的动画都是必要资产，可以固定轮换跑位"）：使用 Antigravity `fd30104` 交付的 6 张 960×220 RGBA 四帧水彩动作图集（走 A/走 B/起跳/跃落），由 `7d1e2d1` 实现离线全品种核验的**固定 5 拍轮换表 + 三段串行 `onDone` 接力**（`swap(1,0)`、`enter(3)`、`swap(0,3)`、`enter(3)`、`swap(2,3)`；命名走廊锚点纯公式计算、运行时零路径搜索零预算烧时；任意时刻最多 1 只猫在移动、在飞猫 rAF ≤1、驻留腿停 rAF 保留 `.ot9-parked` 干净立绘；`footY` 脚底 Y 连续插值配 `transform-origin:50% 100%`；`<680px` 矮视口走 `runSmallViewportStep` 原地轻弹换班不派演员）。同时清理全部 `planCatRoute`/`findPairMotions`/`prepareCatPlan`/`fallbackInstant` 实验代码（计数全 0），并纳入 `fillSimpleQ` 的 `limitBottom` 亚像素整行修复（`RA-R2-M1`）与雨幕 `inset:-440px -100px`（`RC2-L1`）。

### 3. 三路独立 review、返修与原审查员终稿复核结论
- **首轮 review**（各自独立隔离副本与回环 Edge）：R-A **0B/4H/3M/4L**、R-B **可发布（0B/0H/0M/6L）**、R-C **1B/0H/3M/2L** → OpenCode 返修 `5059859`（`PageVersion` 29→30、弹幕透明 `border-bottom`、风格 6 标题与 `#d6b04c`、封面 `.ok` 与静态图 `onerror`、雨幕 transform 动画、猫咖 400ms 轮询节拍与幂等停止、`ShouldClearCurtainFeedback`、`build.ps1` 白名单雏形，单测 1478→1494）。
- **Round-2 复核（对 `5059859`）**：R-B **可发布**（0B/0H/0M，`RB2-L1` 非阻断观察）、R-C **可发布**（0B/0H/0M/1L `RC2-L1` 雨幕余量），R-A **需返修**（0B/0H/4M/1L：`RA-R2-M1`～`M4` + 雨幕 L）。
- **终稿冻结 `7d1e2d1` 窄复核（续用三位原审查员各自会话，全新 `git archive` 隔离副本 `E:\m128fna/fnb/fnc` 与各自 `-env`，宿主由各自副本重编）——三位全部判「可发布」**：
  - **R-A**：**可发布，0B / 0H / 0M / 0L**（报告 `C:\Users\linbo\AppData\Local\Temp\opencode\review-ra-v1128\final\report.md`）。全部首轮与 round-2 findings 独立复测闭环：80 组队列矩阵推荐 1080p/720p `q2→2, q3→3, q4→4, q9→4` 0 半行 0 越界；四档视口 ≥80s 自然轮询观众可见（扣 4 实色卡 `visFrac≥0.35` 与 `≥0.20`）猫数/品种恒 4、重复品种 0 帧、落座 `|dyBottom|` 0.025–0.044px、推荐视口 `.nudge` 0 与 `fallbackInstant` 代码 0、演员重叠（含驻留）0 px²；25 资产 HTTP 25/25 200、4 图集帧位全现且 `img`/`sprite` 同显同隐 0 帧；v28→v30 与 v29→v30（含禁用 `sessionStorage`）均恰好 reload 1 次且 `sc`/`syncPos`/`ow` 保留、`mt_pv='30'`。
  - **R-B**：**可发布，0B / 0H / 0M / 0L**（报告 `review-rb-v1128\final\report.md`）。25 项 `build.ps1` 白名单抽取模拟 20/20（正向 4/4 放行、负向 16/16 拦截）；6 品种 36.4s 内全登场、200 拍引入 `[13,13,13,14,13,14]` 均匀，`RB2-L1` 改善为 `[12,12,8,8,8,12]` 维持非阻断观察；设置窗 96/120/144 DPI STA 与 `RegOverridePredefKey` 重定向全过、H5 360px 10 按钮 6/6（≥44px、无横向溢出、HostOnly 403）；断言未放水（`PageVersion==30`、26 个 `?v=30` URL、25 文件 `SetEquals` 等全保留）。
  - **R-C**：**可发布，0B / 0H / 0M / 1L**（报告 `review-rc-v1128\final\report.md`；唯一 `L-Perf-1` 为 `setActorPose` 内可选样式写入精简，明确「不改不阻塞发布」）。主 `Page` `setInterval(` 恒 1、全页 `setTimeout(` 与基线同为 10（0 新增）、猫咖定时器 0、在飞猫 rAF 峰值 1；6h 模拟 129,165 次静止期残留演员/`.moving` 为 0；切风格 8 与真实 `document.hidden` 隐藏均彻底归零、恢复可见正常重启；40 次 9↔7 往返 DOM 数完全相等；非风格 9 5s Mutation 0；风格 7 `TaskDuration` 7.56–9.13 ms/s、10s `Paint` 0；风格 9 空闲 7.64 ms/s 零 rAF、跑动综合约 73.8 ms/s（144Hz headless）Paint 总耗时 0.48 ms/s；`L-Perf-1` 按共识留作后续可选微优化、不改动三位已确认的冻结 SHA。

### 4. 最终测试与唯一一次构建（版本 bump 后各只运行 1 次，此后未重跑）
- **环境**：Windows PowerShell 5.1（`powershell.exe -NoProfile -ExecutionPolicy Bypass`），隔离 `TEMP/TMP/LOCALAPPDATA/APPDATA` 指向 `E:\m128rel-env\{tmp,local,roam}`。用户自身运行的安装版 `MusicToppin.exe`（PID 55348，`E:\Music Toppin\MusicToppin.exe`）全程未杀、未 attach、未重启、未覆盖安装；未运行安装器（含 `/S`）或 `Uninstall.exe`。
- **测试**：`run-tests.ps1` → **exit 0，1495 通过 / 0 失败**；`.cache\unit-tests.exe` 拷至干净目录、`PATH` 仅 `C:\Windows\System32` 独立运行 → **1495/0（exit 0）**；`tests/run-player-js-tests.ps1` → PASS；全量 `src/` 编译库 DLL 0 error（只编译不执行）；测试窗口真实 HKCU `Outro*` 键前后 0 变化（用户实例自身偶发更新 `RecentTracks` 等非 Outro 值，已区分归因）。
- **构建**：`build.ps1` → **exit 0**，`final-build.err` **0 字节**，构建日志 **0 warning / 0 error** 行，版本 `1.12.8`。`MusicToppin.exe` **2,520,576 B（2461.5 KB，`FileVersion 1.12.8.0`）**；`payload.zip` **5,899,471 B（5761.2 KB）**（文件条目 42 个，其中 `assets/outro` 精确 **25** 项与源/产物逐字节一致）；`MusicToppin-Setup.exe` **6,090,240 B（5947.5 KB）**。打包前后核对 `Setup.exe` SHA256 恒等于构建原值。构建与测试日志存于 `v1128-tools\final_build_info_v1128.json` 与 `final-build.out/.err`。

### 5. 手册、截图与离线文档包核验
- **手册**：`build_manual.py` 更新为 **10 套 / 0–9 / 10 按钮** 活口径、补风格 6–9 详表（含猫咖 6 品种、4 帧图集、无文字标签固定轮换跑位、`<680px` 降级、角标队列总数与列表前 N 行口径 `RB-L1`）、25 个内置美术分发说明、注册表 `OutroStyle` 0–9 与新增 FAQ。`python docs\manual\build_manual.py` → Word COM `SaveAs2`（ASCII 临时输出路径、保留真实 `LOCALAPPDATA`、只杀自身新起进程看门狗）导出 PDF，旧 `v1.12.7` PDF/DOCX 已 `git rm`。
- **手册审计**：`audit_manual_v1128.py 1.12.8` → **AUDIT_GATE: PASS（exit 0）**：共 **67 页**，非末页最低填充 **48.2%**、AST 62 个标题缺失 0、页底孤立标题 **0**、必填词缺失 **0**、禁用词 **0**、旧口径残留 **0**，封面与全部非封面页眉含 `v1.12.8`，`PAGE_VERSION == C# PageVersion == 30`；第 42–52、61 页等改动页已 115 DPI 渲染大图逐张人工目检（无孤字/孤标题/拉伸/半行裁切）。
- **截图**：全部先在临时目录生成并 `read` 人工目检合格后复制进 `docs\screenshots\`。新增未覆盖历史文件：`outro-styles-10.png`（5×2 总览）、`outro-new4-6-9.png`（新 4 风格 2×2 大图，默认美术底 + 真实专辑封面 + 队列弹幕）、`outro-style6-marble.png`/`outro-style7-cyber.png`/`outro-style8-summer.png`/`outro-style9-catcafe.png`、`outro-settings-form-10.png`（676×619，风格 1 幕布按钮可见）、`remote-mobile-10.png`（360px@2x，10 按钮 + 风格 1 幕布行 + 防误触控制，最小高 44px、无横向溢出、0 外网请求）；`installer.png` 按 `DrawToBitmap` 离屏更新为 `v1.12.8`（路径 `D:\MusicToppin` 无选中、未执行安装）。历史 README 段引用的 `outro-styles-6.png`、`outro-styles-5.png`、`outro-settings-form.png`、`remote-mobile.png` 等 SHA256 逐一核验未变；Edge 全程加 `--disable-extensions`（粉色扩展按钮 0 入镜、0 `chrome-extension://` 请求、0 JS 异常）。`installer-crop.png` 由 `build_manual.py` 自动刷新。
- **离线 ZIP**：核对 `Setup` SHA256 未变后用 **`pwsh`** 运行 `build_release_docs.ps1 -Version 1.12.8` → exit 0。Python `zipfile` 核验：`MusicToppin-Docs-v1.12.8.zip` 共 **82 个文件条目**，**不含 `COLLAB.md`**、不含任何旧版手册，包含新手册 PDF/DOCX 与全部新旧截图；除脚本生成的 `开始阅读.txt`（含 `Music Toppin v1.12.8 离线文档包`、无 `@@`）外，**81 个条目与打包时工作树逐字节一致**，所有文本文件无 `@@`。

### 6. 固定 4 资产清单（本地打包核验已完成；远端推送与 Release API 核验在提交推送后执行并在发版汇报给出结论）
- 目标配置：附注 tag `v1.12.8` 指向 release commit；`main`/`dev` 均 `--ff-only` 快进并推送；GitHub Release 为 **Latest、非 draft、非 prerelease、target `main`**，固定 4 资产，正文含 4 个 SHA256；随后用只读 `gh api` 核验 `releases/latest` 与 `releases/tags/v1.12.8` 的资产 `size`/`digest`（`sha256:<小写hex>`）与下表一致。

| 资产 | 精确字节 | KB | SHA256（小写） |
|---|---|---|---|
| `MusicToppin-Setup.exe` | 6090240 | 5947.5 | `00095e128fd5c509b782e6b65a8ea3259ce9a769b177c3600c95fc44b7506d66` |
| `manual-v1.12.8.pdf` | 7442655 | 7268.2 | `43c92b60e634943d36e8b6994ac56a2a14c59dfde2a781a6af3d536ea5e28174` |
| `manual-v1.12.8.docx` | 17060704 | 16660.8 | `8e29e026a91e7839e8ca59d7457dccb51eb492d39072ceff9b696df2d3c44fc0` |
| `MusicToppin-Docs-v1.12.8.zip` | 51826429 | 50611.7 | `b2be496f585d40ff40c49fd655dc235f2b147e34d9fc6f046ca036ff66109aa4` |

---
## v1.12.7 发布收口记录（2026-12-27，OpenCode）

### 1. 范围、任务编号、提交与版本
- **本轮 Antigravity 交付**：分支 `feat/hud-liquid-glass`（基线为已发布 v1.12.6 提交 `81923d72df7cff7a31c6a0bef8d8e1f1c42bbcb2`，Antigravity 交付 HEAD 为 `26e836c`，2 个功能提交，开发期版本保持 `1.12.6`、未推远端）；OpenCode 分配不冲突任务号并登记（COLLAB/roadmap 原最大 T-135）：
  - **T-136** `d0d47af` `feat(hud): 液态玻璃封面卡接入专辑封面真液态折射与色散高光边框`（样式 5 桌面 GDI 模糊封面背景与色散边框 + 浏览器 `#e5Bg` 封面背景层、SVG `#hudLiquidRefract` 折射透镜 `.ext-lg-lens`、封面切换逻辑改动）。
  - **T-137** `26e836c` `feat(overlay): 同步桌面 HUD 解锁拖动位置至大画布浏览器源（守望先锋样式除外）`（`HudStyleInfo` 归一化与样式支持判断、`OverlayState` `HudPosSync`/`HudPosX`/`HudPosY` 字段与 JSON、浏览器 `hud-pos-sync` CSS/JS 定位与 SC 位置调整、`TrayApp` 拖动事件与快照同步、单测）。
- **返修与收口提交链（不 rebase、不改写 Antigravity 历史）**：`26e836c`（Antigravity HEAD）→ **`ff1accf`**（`ff1accf4ded04500c7d5abe1ac950ced24946c46`，OpenCode 三路 review 逐条返修，单测 1458→1477）→ **`04dde51`**（`04dde517e3ceb2febd6056d474c8ea7fff10f439`，合入三路非阻断观察项打磨，单测 1477→1478）→ **本 release commit**（合并后 `main`、`dev` 与附注 tag `v1.12.7` 均指向同一提交）。
- **release commit 相对 `04dde51` 的代码差异**：仅 `VersionInfo.cs`（`1.12.7.0`/`1.12.7`）、`Installer.cs`（`Version = "1.12.7"`）、`MusicToppin.csproj`（`<Version>1.12.7</Version>`）版本号 bump，以及 `tests/HudStylesTests.cs` 1 行字符串契约断言括号分组修正（应 R-B 的 O-1 / R-C 终稿注记收紧 `&&` 断言，使 3 个子串全部真实参与判定）；`src/` 与 `installer/` 生产业务代码、`OverlayServer.PageHtml` 与 `PageVersion` 均与三位审查员确认的 `04dde51` **完全一致**。其余为手册/截图/公开文档/COLLAB 收口。
- **版本与常量统一**：`VERSION = 1.12.7`、`DATE_ISO = 2026-12-27`、`DATE_DISPLAY = "2026 年 12 月"`；`AssemblyVersion`/`AssemblyFileVersion = 1.12.7.0`、`AssemblyInformationalVersion = 1.12.7`；叠加层 `PageVersion` 由 v1.12.6 正式版的 25 升至 **28**（开发中间值 26/27 未发布；`OverlayState.PageVersion`、主页握手 `st.pageVersion !== 28`、7 处 `/assets/outro/*?v=28`、`/lyrics/state?v=28`、`VideoPage` 的 `VIDEO_PAGE_VERSION=28` 全部一致；手册 `PAGE_VERSION = 28` 同步一致）。新注册表键 `OverlayHudPosSync`（DWORD 0/1，缺键/默认 0=关）。

### 2. 三路独立 review、OpenCode 返修与原审查员复核结论
- **首轮 3 路独立审查（并行独立子会话、各自隔离 `git archive` 副本 `E:\m127ra/rb/rc` 与隔离 `TEMP/LOCALAPPDATA`，互不通气；Antigravity 基线实测 1458/0）**：
  - **R-A（叠层 CSS/JS/SVG 与真实 Edge 渲染）**：**0 阻断 / 1 高 / 5 中 / 6 低**（跨样式封面共享 `extLastCoverNonce` 串旧封面、640×360 歌词压卡、SC 按 `hudPosY>0.65` 切上下压歌词、四角队列与同步卡片重叠且基线 87 组新增重叠、亮封面压暗层在封面底下致文字表面对比度 1.8–3.4、先切 class 后读布局致首帧从 `(20,20)` 滑翔 180ms，另有竖屏越界/`?syncPos=1` 小源 transform 冲突/toast 重叠/`wrap` 高度含 `prevCard` 致卡片跳 42px 等低项）。**重要正面确认**：实测 Edge 159 中 `-webkit-backdrop-filter` 作为未知属性被 CSSOM 丢弃、标准 `backdrop-filter: url(#hudLiquidRefract)` **真实生效**（url-only 像素变化 8.42%，完整链相对纯 blur 有 38.68% 像素差异），文字层 z=4 在透镜之上不扭曲。
  - **R-B（GDI 渲染器与 TrayApp 集成/几何）**：**0 / 1 / 1 / 7**（RB-001 GDI 亮封面文字对比度 P05 仅 1.63–3.45 因 scrim 方向镜像与后置弧面反光二次提亮；RB-002 正方形模糊封面直接画入 `1.32W×1.40H` 矩形横向拉伸 2.128 倍；另有 SetStyle 先刷快照后调位置、离屏用 `_settings.X/Y`、异常路径 clip 未 `finally` 恢复与二次 DrawImage 失败叠 glow、`FontCache` 跨线程释放潜在竞争不可达生产、`ComputeNormalizedPosition` 极端 int 减法溢出、`diff>10` 阈值过弱等）。**确认无问题项**：58 处 `RefreshOverlaySnapshot` 均在 UI 线程、10 万组正常多屏负坐标 fuzz 0 越界、有封面缓存命中绘制比基线快约 45%、正常路径内存/GDI 句柄零增长。
  - **R-C（向后兼容/HTTP 契约/测试与红线）**：**0 / 1 / 3 / 6**（RC-H1 位置同步默认恒开且无 Settings/托盘/遥控开关、把 800×600 默认源与 1920×1080 居中源移走最多 +1488px 且 `?syncPos=0` 零文档；RC-M1 卡片压队列 42,909 px² 与 toast 10 组新增重叠、toast 随 `sc-top` 跳位；RC-M2 `extSetCover` 共享 nonce 致 `5→6(换歌)→5` 显示旧封面；RC-M3 `OutroModeTests` 把 `?v=24` 检查改成未发布中间值 `?v=26` 丢失对正式版 `?v=25` 防护且只点名 2/7 处美术 URL；RC-L1～L6）。**确认无问题项**：`/cover` 走内存字节无文件锁/GDI 锁、不占 16 视频流配额、464 并发全 200；`ToJson` `ClampUnit` NaN/Inf/-0/多文化防御完备。
- **OpenCode 返修 `ff1accf` 与非阻断打磨 `04dde51` 要点**：
  - **位置同步改为安全默认与完整开关**：`Settings.OverlayHudPosSync`（Load `ReadInt(key,"OverlayHudPosSync",0)==1`、Save `WriteInt` 对称，缺键默认 false）；托盘「样式」新增可勾选菜单「同步桌面浮窗位置到大画布源（守望先锋除外）」，`ToggleOverlayHudPosSync` 保存、同步 `Checked`、立即 `RefreshOverlaySnapshot()` 并弹说明气泡（含拖动前提与 `?syncPos=1/0`）。`SupportsOverlayPositionSync` 限合法 `0–12` 且非 3；新增同构 C# `ShouldSyncHudPosition` 与 JS `shouldSyncHudPos`（`syncPos=0` 恒关 → 样式/下播/显示守卫 → `syncPos=1` 要求 `iw>=640 && ih>=360` → 无 URL 参需全局开且 `iw>=1024 && ih>=600 && iw>ih`）。
  - **纯函数联合避让求解器**：C# `HudStyleInfo.ComputeHudSyncLayout` 与 JS `computeHudSyncLayout` 同构，对候选容器位置 × 歌词上下候选 × SC 顶/底候选 × 队列 4 角做重叠评分（重叠面积权重 `10^6` ≫ 歌词抑制惩罚 `100000` ≫ 距期望位移偏移 + 底部平局偏好），保证有零重叠解必选零重叠且优先显示歌词，确实无空间才加 `lyr-suppressed`（与 `updateGlobalLyrics` 的 `hidden` 类分离）；toast 用 6 智能锚点 + 7×7 网格候选按「原始重叠 → 6px 间距呼吸度 → 候选顺序」选位并以 inline `left/top/bottom:auto` 定位（与 `sc-top` 解耦）。样式 0/1/2 用主 `#card` 尺寸与 `wrap` padding 锚定，堆栈额外高度由相对 `getBoundingClientRect().bottom` 差算出（`prevCard`/内部 toast 不再反向推移主卡）。所有测量与 CSS 变量写入先于 class 切换，首次激活加 `hud-pos-noanim`（`transition:none !important`）+ 一次性 60ms token `setTimeout` 移除。停用/下播清理用 `prevState=st||lastHudSyncState` 还原用户首选队列角（打磨项 RA2-L1），歌词三态（显示/抑制/本就隐藏）稳态零多余 class 抖动（打磨项 RC2-L2）。
  - **样式 5 两端对比度、等比与封面幂等**：桌面模糊缓存改为匹配目标宽高比的 `48×bh` 缩略图 + `object-fit:cover` 居中裁切源矩形 + 预合成焦散层（单次 `DrawImage`），`IsUsableCoverBitmap` 防御已 Dispose 封面直接走 null fallback，`DrawLiquidGlass` 与 `DrawCoverRounded` clip `try/finally` 恢复，缓存失败释放局部 `blur`；桌面 scrim 改为 90° 自上而下 `alpha 176→204` 深 navy 画在弧面柔光（alpha 46）之后，文字 alpha 提至 240/255/238/226/234，`DrawTimePair` 支持 `shadow` 并升级 4 向环绕光晕阴影 `DrawTextHaloShadow`（随 `font.Size` 缩放）。浏览器 `#ext5.has-cov-bg .ext-lg-lens` 加深色压暗渐变 `rgba(10,15,28,.66)→.80`、去掉 `brightness(1.04)` 提亮改 `.95`、`-webkit-backdrop-filter` 挪到标准 `backdrop-filter` 之前，文字 alpha 提升。`extSetCover` 删 `extLastCoverNonce` 改按单图 `src`/`data-cnonce` 幂等 + `data-cnonce` 闭包守卫。
  - **集成与测试加固**：`SetStyle` 末尾刷快照；`ToggleLock`/`ShowHud`/`HideHud`/`SetOffscreenEnabled`/`SetGreenEnabled` 显式刷快照；隐藏解锁 Toast 改「已解锁…」陈述、`ShowHud` `TouchInteraction()` 且 `CheckRelock` 对 `!_hud.Visible` 跳过；`HudForm.LogicalLocation` 离屏用 `_offscreenBackup` 并加 `_hasOffscreenBackup` 布尔标志修复 `(0,0)` 既有 `Point.Empty` 哨兵恢复缺陷（打磨 N1）；`ComputeNormalizedPosition` 全 double 防溢出；`ReleaseResources` XML 注明同 UI 线程契约；`run-tests.ps1` 注释更新。`PageVersion` 25→28 全量同步；`OutroModeTests` 枚举全部 7 处 `/assets/outro/` 引用逐一验证版本号等于 `PageVersion` 且闭合引号取单双引号最早非负值防串行借用（RC2-L3）、拒绝 `?v=24/25/26/27`；`HudStylesTests`/`OverlayTests` 精确断言 `'/lyrics/state?v=' + PageVersion`。release commit 顺手把 O-1 测试断言括号与子串改严谨（1 行，纯测试文本）。
- **原三位审查员窄复核与终稿确认（续用各自原会话、全新 `git archive` 副本 `m127rX2`/`m127rX3`）**：
  - 对返修提交 **`ff1accf`**：三位**全部判「可发布」**（代码均 0B/0H/0M，仅少量非阻断观察项：R-A 1 低 RA2-L1、R-B 6 项非阻断观察 N1–N6、R-C 3 低 RC2-L1/L2/L3）。
  - 对终稿代码提交 **`04dde51`**（合入全部非阻断打磨）：三位终稿确认**再次全部判「可发布」**，无新增阻断/高/中/低缺陷（仅 R-B/R-C 同提的 1 行测试字符串括号笔误 O-1，已在 release commit 收紧且纯测试文本）。
  - 审查校准/工具侧如实记录：R-B 首轮 `FontCache` 并发释放测试在非生产多线程模型下复现崩溃，按 R-B「无需改架构」建议以 XML 契约注明 UI 线程调用并在单线程单测中验证；OpenCode 自测 Node DOM 桩首版 `removeAttribute('src')` 误走 `src` setter 导致假失败 1 例，修正桩后 0 失败（生产代码未因此改动）；R-B 首轮 `RbContrastExact` 对比脚本内写死输出路径，OpenCode 复测时重定向了输出 JSON 文件名并移回独立目录（首轮原始 `contrast_exact.json` 未被覆盖，已在 R-B round2 报告中如实声明）。未改任何 `measure` 判据库以掩盖失败。

### 3. 独立复核关键实测数据（各审查员自写 harness 独立测量，非复述开发方）
- **默认兼容零位移**：R-C 真实 Edge 159 对比 `81923d7` 基线页面，默认关裸地址 `/` **96/96 组（12 样式 × 8 视口）`dx=0, dy=0` 且 `syncClass=false`、重叠数与基线零差异**。
- **位置同步开启实测**：R-C 原 96 组全叠加矩阵 + 扩展 72 组（4 角队列 × scale 1.0/1.5）**0 重叠、0 越界**，外部歌词样式 0/2/4 0 抑制；SC 连续开关 5 次 toast 位置移动 **0px**；停用同步精确还原 `q-tl`/`q-bl` 首选角与卡片基线位置 `(749,452.5)`。R-A 自动域 324 组与强制小源 108 组卡片-歌词重叠全 0、SC 504 组与队列 324 组基线对比新增重叠全 0、`?sc` 强制 80/80 生效；冷启动与退出下播纯真实 400ms 轮询 rAF 轨迹首帧即目标点、最大偏差 **0px**（无 `(20,20)` 滑翔）。终稿 `04dde51` 上 R-A 实测 RA2-L1 四角 × 3 变体 **12/12** 恢复首选角、歌词 `lyr-suppressed` 增删 **0**（class MutationRecord 与基线完全一致）。
- **亮封面与 GDI 指标**：R-B 独立测 GDI 7 个真实文字带 P05 WCAG 对比度：纯白 ≥5.90、亮黄 ≥6.52、浅粉 ≥7.17、浅青 ≥6.42、荧光绿 ≥6.66、亮橙 ≥8.52（无封面 fallback 计入光晕最差邻域 P05 4.68，优于 v1.12.6 基线裸背景 3.14）；红圆外接框 W/H=**1.04**（s=1.5 亦 1.04，缓存内圆斑 ratio 精确 1.000）。R-A 测浏览器亮色封面（纯白/亮黄/浅黄绿/亮青）计入光晕所有文字对比度中位 ≥6.01、纯表面核心字形中位 ≥4.5，且折射像素位移仍真实生效、黑块率 0。
- **封面缓存与资源安全**：跨样式换歌切回、慢旧图 900ms 晚到、迟到 900ms 404 等用 canvas 解码像素颜色实测全部对应新封面；稳态 2.5s `/cover` 新增请求 **0**；服务端 `/cover` 240/240 并发 HTTP 200；已释放封面连续绘制与 30,000 次内存压测 `PrivateBytes` 增量 0 B、GDI 句柄零增长、Clip 完整恢复。`OverlayHudPosSync` 未在真实 HKCU 新增。
- **C#/JS 一致性**：策略 8,400 组穷举差分 0 不一致；布局求解器在含 NaN/±Inf/0/负数退化 toast 尺寸的 **32,000 组**下 14 个输出字段全域 0 不一致（R-C 终稿独立差分）。

### 4. bump 后唯一一次最终测试与构建（此后绝未再跑 `build.ps1`）
- **测试**：PS 5.1 跑 `run-tests.ps1` → **exit 0，1478 通过 / 0 失败**（v1.12.6 为 1445；Antigravity 自带 13 项至 1458，OpenCode 返修/打磨净增 20 项断言至 1478）。`.cache\unit-tests.exe` 单文件拷入干净目录、`PATH` 仅 `C:\Windows\System32`（无 Node）独立运行 → **exit 0，1478 PASS / 0 FAIL**（终稿代码审查员亦在独立副本实测 1478/0 一致）。`tests/run-player-js-tests.ps1` → **PASS（`ALL_JS_ASSERTIONS_PASSED`，exit 0）**。
- **构建**：PS 5.1 在隔离 `TEMP/TMP/LOCALAPPDATA/APPDATA`（`E:\m127rel-env`）跑 `build.ps1` → **exit 0**，错误日志 `final-build.err` 0 字节、构建日志无 warning/error 行，日志版本 `1.12.7`；`payload.zip` 含全部 6 张 `assets/outro` 美术图（共 23 个条目）。自本次构建完成后未再运行 `build.ps1`，每次打包/发布前核对 `MusicToppin-Setup.exe` SHA256 均等于构建时记录。
  - `MusicToppin.exe`：**2,152,960 B（2102.5 KB）**，`FileVersion 1.12.7.0`，SHA256 `764086D0D10CFC0D63C0414A11B83ACDD578706731C92A552FB7AD79238D27DD`。
  - `payload.zip`：**2,969,328 B（2899.7 KB）**，SHA256 `8F01ACF5C96C9174837EF87E65AF1DA14B58724E2B0D1CCF35FE38A22A7FEF69`。
  - `MusicToppin-Setup.exe`：**3,160,064 B（3086 KB）**，SHA256 `28D1D140FC8047F4C8F698A35629939737BA81C1162087A94E2D55F9C21FD7AC`。
- **红线核对**：net48 + C# 12（无 `record`/`init`/`required`）、零新增第三方 DLL/NuGet（`.csproj` 仅 `<Version>` 变化）、零新增常驻 Timer 与 JS `setInterval`/递归 `rAF` 轮询（仅一次性 60ms `noanim` 清理 `setTimeout` 与既有 `resize`/`onload` 事件监听）。

### 5. 手册、截图与离线文档包
- **手册**：`docs/manual/build_manual.py` 更新至 `VERSION="1.12.7"`、`DATE_ISO="2026-12-27"`、`PAGE_VERSION=28`。正文新增「位置同步：桌面 HUD 跟随拖动到大画布浏览器源（默认关闭）」完整小节（开关与注册表键、拖动前提与隐藏解锁/回锁提示、1024×600 横向自动门槛与排除项、`?syncPos=0/1` 优先级、联合避让与极端歌词抑制规则）、样式 5 液态折射/色散/对比度与封面切换说明、点歌列表避让说明、FAQ 新增 4 条（第 30～33 条，问题段 `keep_with_next` 防跨页孤标题）与一页速查对应行更新。`SETUP_KB`/`APP_KB` 由脚本从最终 `build\` 自动读取（`3086` KB / `2102.5` KB）。
- **手册成品与审计**：生成 `docs/直播点歌机使用说明_v1.12.7.docx` 并用 Word COM `SaveAs2`（保持真实 `LOCALAPPDATA`、ASCII 临时输出路径、90s 只杀自身新起 PID 看门狗）导出 PDF；旧 v1.12.6 手册已 `git rm` 移除。硬门禁审计 **PASS（exit 0）**：共 **65 页**，非末页最低正文填充率 **48.2%**（最高 99.6%，末页 27.2%），AST 预期标题 **0 缺失**、页底孤立标题 **0**、必填词缺失 **0**、禁用词命中 **0**、旧口径词命中 **0**、封面与非封面页眉全部含 `v1.12.7`、手册与 C# `PAGE_VERSION` 均为 **28**。关键页（第 9 页位置同步小节、第 15 页样式 5 双实拍与特写、第 16 页样式 5 说明、第 62 页 FAQ 32–33 完整成页）渲染大图人工目检通过（修掉了特写 caption 孤字与 FAQ 标题跨页分离）。
- **截图（均离屏/独立 Edge UDF 实拍，0 外网请求、未执行安装）**：重拍/更新 `docs/screenshots/installer.png`（`DrawToBitmap` 离屏渲染，`v1.12.7` 清晰无白块、展示路径 `D:\MusicToppin` 未安装）、`styles-5-12-desktop.png`（保留 6–12 原卡像素与徽标，替换样式 5 为新 GDI 实拍卡片）、`styles-5-12-browser.png`（真实 Edge 重拍 5–12 共 8 张透明卡片全新无缝 2×4 合成，样式 5 标注封面液态折射）、`obs-ext-style5-sc-queue.png`（真实 Edge 1920×1080 默认关同步下卡片居中 `(749,452.5)`、SC 底部、队列右上），新增 `hud-liquid-glass-refraction.png`（彩色封面折射与亮色封面压暗双卡特写）。全部经人工 `read` 看图确认无白块、无文字遮挡、无卡片矩形接缝、无越界。`installer-crop.png` 由手册脚本自动刷新。
- **离线 ZIP**：用 **`pwsh`** 运行 `docs/manual/build_release_docs.ps1 -Version 1.12.7` 生成 `build/release-docs/` 下 3 个文档资产。ZIP 经 Python `zipfile` 核验：共 **74 个文件条目**，不含 `COLLAB.md`、不含任何旧版手册 PDF/DOCX，包含 README/CHANGELOG/`开始阅读.txt`/v1.12.7 手册 PDF 与 DOCX/`build_manual.py` 及新截图（`hud-liquid-glass-refraction.png`、`styles-5-12-browser.png` 等）；包内 `README.md`/`CHANGELOG.md`/`roadmap.md`/`distribution.md`/`build_manual.py`/手册 PDF 与 DOCX/新截图与打包时工作树**逐字节一致**且无 `@@` 残留。
- **任务登记**：`docs/roadmap.md` 已在 T-135 后插入 `T-136`、`T-137`（状态 `已完成`、已随 v1.12.7 发布），顶部最新发布段与当前版本、已实现清单同步并保留 v1.12.6 段为历史发布记录；本表同步追加 T-136/T-137（`RC-L6` 关闭）。

### 6. 4 个 Release 资产（大小与 SHA256）
- 固定 4 资产：`MusicToppin-Setup.exe`、`manual-v1.12.7.pdf`、`manual-v1.12.7.docx`、`MusicToppin-Docs-v1.12.7.zip`。Release 设为 Latest、非 draft、非 prerelease、target `main`，附注 tag `v1.12.7` 指向 release commit。

| 资产文件名 | 字节数 | 大小（KB） | SHA256（小写 hex 即 GitHub `digest` 的 `sha256:` 后部分） |
| --- | --- | --- | --- |
| `MusicToppin-Setup.exe` | 3160064 | 3086.0 | `28d1d140fc8047f4c8f698a35629939737ba81c1162087a94e2d55f9c21fd7ac` |
| `manual-v1.12.7.pdf` | 7194286 | 7025.7 | `7794b34dc4ac6597c1c0648d0cd6414e13222d0ef7f0193ab7fd5620938c16f5` |
| `manual-v1.12.7.docx` | 8541339 | 8341.2 | `44413d55125834f7cbbec68a34aa45f11239c311e8bc8a6c83d8552a830ffb8d` |
| `MusicToppin-Docs-v1.12.7.zip` | 27029373 | 26395.9 | `b2a66863dd25880f52cfb783065a037861dce6965385134c0ba9b7a02afe80e9` |

### 7. 环境安全边界与未实测边界
- **用户真实环境零侵扰**：审查与测试全程未杀/attach/重启用户正在运行的 `MusicToppin.exe`（终稿确认时用户实例 PID 46648 存活未动）或用户 `msedge.exe`，未运行安装器 `/S`、`Installer.DoInstall`、`Uninstall.exe` 或主程序。真实 `HKCU\Software\MusicToppin` 始终为 **116 个值**（期间用户自身使用产生的配置如 `OutroStyle`、`Style=5` 保持原样，所有测试前后逐值 SHA256 哈希 0 差异，未写入 `OverlayHudPosSync`）；真实 `%LOCALAPPDATA%\MusicToppin` 在审查前后均为 **626 个文件** 0 增改缺。所有 `E:\m127*` 临时副本在清理时均先对 `.cache\nuget` junction 用 `rmdir` 只摘链接再删目录，主仓库 `.cache` 完好。
- **未实测边界（如实说明）**：`backdrop-filter: url(#hudLiquidRefract)` 已在真实 Edge 159（Chromium 159）实测生效并配了前置纯模糊 fallback；未在 **OBS 内置 CEF** 实机做长时间画质/码率主观标定（OBS CEF 若较旧不支持 `url()` 滤镜则按模糊退化，卡片压暗层与文字光晕仍保证可读，用户也可在 URL 加参数或反馈）。未在真实物理多显示器长时间拖动主观标定与真实直播间跨午夜挂机测试（以多屏几何 fuzz、Edge 多视口矩阵和真实状态机测试覆盖）。位置同步拖动定位需桌面浮窗可见（隐藏时按浮窗上次/逻辑位置同步，用户可先显示浮窗解锁定位，或对单源加 `?syncPos=0` 保持原位）。

## v1.12.6 发布收口记录（2026-12-26，OpenCode）

### 1. 范围、任务编号、提交与版本
- **本轮 Antigravity 交付**：分支 `feat/request-stats`（基线为已发布 v1.12.5 提交 `580f798ec534ec97f8ef2cfa741d9a8ac7873575`，Antigravity 交付 HEAD 为 `5f6b5ed`，6 个功能提交，开发期代码版本保持 `1.12.5`、未推远端）；OpenCode 分配不冲突任务号并登记（COLLAB/roadmap 原最大 T-131）：
  - **T-132** `e205c71`：点歌数据统计看板与一键复制 AI 年度报告提示词（统计窗口、时间范围、KPI/Top 榜、提示词与摘要复制、导出）。
  - **T-133** `f2ad879`：年度点歌统计升级（`RequestStatsLog` 长期统计日志、BV 解析标题、B 站 UID 锚定、直播场次统计、CSV 明细导出）。
  - **T-134** `84c160d`：复古影院幕布开关动画（1.6s 开合）与第 6 套下播风格 5 框架。
  - **T-135** `de0ddc4` + `c5b7b39` + `5f6b5ed`：6 张写实下播美术素材制作与打包接入、附魔留音匣播放器替换、风格 5「中古奇幻 · 冬日壁炉」美术定稿。
- **返修与收口提交链（不改写 Antigravity 历史、不 rebase）**：`5f6b5ed`（Antigravity HEAD）→ **`422f4e2`**（`422f4e2067b48b2eea4f53a0af9a91b910ee2eda`，OpenCode 三路 review 逐条返修并补 55 项离线单测）→ **`8533f06`**（`8533f0606e3dd74ae085fe83d687aebcc8e9228d`，合入 R-B/R-C 非阻断打磨并再 +2 断言，净增 82 项单测至 1445）→ **本 release commit**（合并后 `main`、`dev` 与附注 tag `v1.12.6` 均指向该提交）。
- **release commit 相对 `8533f06` 的代码差异已用 `git diff 8533f06 -- src/ installer/ tests/` 逐行核实**：仅 `VersionInfo.cs`（`1.12.6.0`/`1.12.6`）、`Installer.cs`（`Version = "1.12.6"`）、`MusicToppin.csproj`（`<Version>1.12.6</Version>`）版本号 bump，以及 `RequestStatsLog.cs` **1 行注释文字**修正（原注释误写 POSIX 重命名，改为与实际 `File.Replace`/`MoveFileEx` 实现一致）；`tests/` **零改动**，全部 C# 业务逻辑与 IL 与终稿 `8533f06` 完全一致。其余变更为手册脚本/手册成品/截图/README/CHANGELOG/roadmap/distribution/v2 文档/本看板。
- **版本与常量统一**：`VERSION = 1.12.6`、`DATE_ISO = 2026-12-26`、`DATE_DISPLAY = "2026 年 12 月"`；`AssemblyVersion`/`AssemblyFileVersion = 1.12.6.0`、`AssemblyInformationalVersion = 1.12.6`；叠加层 `PageVersion` 由 24 升至 **25**（`OverlayServer.cs` 4 处与静态美术 `?v=25`、手册 `PAGE_VERSION = 25` 同步一致）；下播风格数 `OutroStyleCount = 6`（`OutroStyle` 0–5，默认 0，风格 5 全称「中古奇幻 · 冬日壁炉」，幕布开合仅内存不落盘、默认拉开、退出下播自动复位拉开）。
- **文档与任务看板一致性**：`README.md`（新增 v1.12.6 段与活段落更新，原 23 个 `## v*` 历史发布段逐段字节相等断言通过）、`CHANGELOG.md`（新增顶部 v1.12.6 段，原 52 个历史版本段字节相等断言通过）、`docs/roadmap.md`（T-132～T-135 登记为已随 v1.12.6 发布，并注明用户新需求覆盖 2026-12-23 旧 F-08「纯本场无影响统计」否决、历史条文原样保留）、`docs/distribution.md`、`docs/v2-architecture.md`、`docs/v2-handoff.md` 均已同步。原 F-08 历史否决针对「纯本场且不影响后续行为的统计展示」，本轮 T-132/T-133 为用户明确拍板的年度/阶段复盘与 AI 报告/CSV 工具，属用户新决策覆盖。

### 2. 三路独立 review、OpenCode 返修与原审查员窄复核结论
- **首轮 3 路全新独立审查（全新会话、互不通气）**：
  - **R-A（下播叠层前端/美术/动效）**：**0 阻断 / 0 高 / 1 中 / 6 低**——三类弹幕 `line-clamp` 叠加垂直 padding 露底部半行、闭合幕布中央 121px 黑缝与流苏交叉、羊皮纸 `100% 100%` 拉伸致火漆圆章变竖椭圆、自定义亮背景风格 1 正文中位对比度仅 1.26、720p 留音匣「匣」孤字等。
  - **R-B（统计/日志数据层与资产 HTTP 服务端）**：**1 阻断 / 3 高 / 6 中 / 9 低**——`File.Copy` 非原子覆盖与残缺加载/启动种子覆盖可毁整年日志、无 BOM 坏字节回退 GBK 乱码、`AssetCache` 大小写变体内存膨胀、种子混入 BV/关键词占位致口径混杂、场均分子含无场次记录、CSV 公式注入、时间范围无上界、UID 文案夸大、提示词注入与百万字超长、300 条滚动历史上限误写 50,000、读头漏判合并包卡 3s、可变引用外泄、`/assets/outro` 大小写/空 Host/首尾空白/冷读半截入缓存与 0 字节断连等。
  - **R-C（WinForms UI 与 TrayApp 集成/设置与遥控）**：**0 阻断 / 1 高 / 5 中 / 6 低**——`Scale` 二次缩放致 KPI/文本框/底栏重叠与 2px 溢出、历史窗底栏二次缩放、预起播记统计致失败曲计入、每曲全量写 TSV 与冗余 `Reload` 卡 UI、场次未开播/轮播不清与同秒 ID 碰撞、本地测试 UID=1 污染观众榜与提示词 UID 文案矛盾、提示词带完整 UID、剪贴板锁定卡约 1.1s 等。
- **OpenCode 返修 `422f4e2` 与非阻断打磨 `8533f06` 要点**：
  - 前端：三类弹幕垂直 padding 改透明 border 消除半行露字；闭合态双层对称绒褶铺满消除黑缝与流苏交叉；羊皮纸按源图 `551:860` `aspect-ratio` 等比；自定义背景 `has-custom-bg` 增强暗层与弹幕胶囊（风格 0 正文中位对比度升至 11.45、风格 1 正文 6.04/标题 8.89/弹幕 14.88）；720p 留音匣标题不孤字；`PageVersion` 24→25 全量同步。
  - 数据与服务端：原子替换（`File.Replace`/`Move` + `MoveFileEx` 有界重试回退）+ 同内容去写；`LoadFromFile` 明确枚举返回，仅 `FileNotFound` 才种子导入并单锁原子过滤占位记录，0 字节/撕裂/独占锁绝不种子覆盖原盘；无 BOM 固定 UTF-8 不回退 GBK、孤立代理可逆转义、深拷贝防篡改；CSV 公式注入中和（保留纯负数 `-123` 与 `- 短横文本`）；提示词去完整 UID、`CleanPromptField` 清洗与长度上限；`AssetCache` `OrdinalIgnoreCase` + 512 软上限；`ReadRequest` 跨包滑窗查 `\r\n\r\n`；`/assets/outro` Host 白名单/首尾空白拒绝、完整魔数冷读校验防半截缓存、补 `nosniff`。
  - UI 与 TrayApp：布局幂等防重入并在 `Layout`/`ClientSizeChanged` 重算、最小宽 760；统计移到 `PlayAsync`/视频跟随/手动 BV 成功起播后（失败、重播当前、历史回退、本地测试均不计）；后台单飞 1.5s 合并落盘 + 退出同步兜底；场次非 `LiveStatus=1` 清理与单调秒戳；`BuildAiPrompt` 观众榜去完整 UID；自写 Win32 剪贴板写入 <150ms 友好失败与句柄零泄漏（`8533f06` 补 `GlobalLock` 失败防御、`TryPosixRename` 死代码清理、CSV `-` 规则收紧、`TopRequesters` 空昵称 `Name` 显示「（昵称缺失）」而 `Subtitle` 保留 UID、摘要补「成功起播口径」、`RequestStatsForm.cs` 源码裸 NUL 改为 `"\0"` 转义）。
- **原三位审查员各自原会话独立窄复核（全新 `git archive` 短路径隔离副本）**：
  - 对返修提交 **`422f4e2`**：三路均判**「可发布」**——R-A 布局矩阵 **106/106**、非矩阵 **59/59**、`PageVersion` 握手 **14/14**；R-B Pass B 统计 **89/89**、HTTP **53/53**、防数据丢失链 **13/13**；R-C `ui` **145/0**、`tray`/`http` 及专项并发、12 子进程退出强杀零撕裂全过。
  - 对终稿代码提交 **`8533f06`**：三位原审查员终稿确认**再次全部判「可发布」**（证据目录：`review-ra-v1126-evidence-r3`、`review-rb-v1126-evidence/round3`、`review-rc-v1126-evidence/round3`）。
  - **审查 harness 校准如实登记（均未改被测业务代码）**：R-B 校准 6 项 harness 自身互斥/笔误断言（`SEED-01/03` vs `SEED-02`、`TSV-02` vs `REC-09`、`CNT-01` 重叠计数布尔、`CSV-03` `cellIdx` 含 `"B站"`/`"BV..."` 笔误改 `{7,8,9}`、`SONG-02` Title+Artist 合并口径）；R-C 校准 2 项（`Session.LiveEnded1to0NotClearedUntilRefreshObserves0` 原硬编码期望旧 bug 行为、`HttpTests` 硬编码 `pv==24`→`25`）；R-A 校准 `PageVersion` 24→25 断言与 R1 `img[src*="x"]` 误中 `musicbox` 的选择器笔误。三位均核验 `measure-lib` 等判据库 SHA256 未变、非互斥基线 PASS 零回归。

### 3. bump 后唯一一次最终测试与构建（构建后未再重跑 `build.ps1`）
- **测试**：Windows PowerShell 5.1 跑 `run-tests.ps1` → **exit 0，1445 通过 / 0 失败**（较 v1.12.5 的 1363 净增 82 项）。将 `.cache\unit-tests.exe` 单文件拷入无源码干净目录、`PATH` 仅设 `C:\Windows\System32`（无 Node）独立运行 → **exit 0，1445 PASS / 0 FAIL**（自包含不依赖伴随 DLL）。`tests/run-player-js-tests.ps1` → **PASS（`ALL_JS_ASSERTIONS_PASSED`，exit 0）**。
- **构建**：Windows PowerShell 5.1 在隔离 `TEMP/TMP` 跑 `build.ps1` → **exit 0，0 警告 0 错误**，日志版本 `1.12.6`；`payload.zip` 分隔符归一化后含 6 张 `assets/outro` 图片（共 23 个条目）。自该次构建完成后**绝未再运行 `build.ps1`**，并在手册打包、提交与发布前反复核对 `MusicToppin-Setup.exe` SHA256 未变。
  - `MusicToppin.exe`：**2,045,440 B（1997.5 KB）**，`FileVersion 1.12.6.0`，SHA256 `669D29E7E1FDBD59DCB33E7C4F9971305BA0161ED8886C51D39A30F1BD6DB766`。
  - `payload.zip`：**2,948,212 B（2879.1 KB）**，SHA256 `3EFB827114AB250EC3132C9492F6811C96C8E69F47F9CB36B5C0194F03E39F6E`。
  - `MusicToppin-Setup.exe`：**3,139,072 B（3065.5 KB）**，SHA256 `A48BA9C9209BC9BBC4B34CDE5742AD5C2418F6A7B7C70A839FBD8F7880DA29C2`。
- **红线核对**：`net48 + C# 12`（无 `record`/`init`/`required`）、零新增第三方 DLL/NuGet、零新增常驻 Timer 或 JS `setInterval`/`requestAnimationFrame` 轮询（统计落盘为单次 `Task.Delay` 单飞合并，美术动效只在风格 5 可见时运行、切走/退出即停）。

### 4. 手册与截图
- **手册**：`docs/manual/build_manual.py` 已更新至 `VERSION="1.12.6"`、`DATE_ISO="2026-12-26"`、`PAGE_VERSION=25`，正文覆盖 6 套下播风格与幕布开合（桌面「合上幕布 / 拉开幕布」按钮与手机「影院幕布」行区分说明）、点歌数据统计完整小节（入口、5 档范围、成功起播口径、50,000 上限与原子落盘、UID 诚实披露、提示词去完整 UID、CSV UTF-8 BOM 与公式中和、数据位置与卸载随目录清理）、权限表、FAQ 新增 4 条与一页速查。`SETUP_KB=3065.5`、`APP_KB=1997.5` 自动读取最终安装包与主程序计算。
- **成品与硬门禁审计**：`docs/直播点歌机使用说明_v1.12.6.docx` 与 `.pdf`（旧 v1.12.5 手册已 `git rm` 移除，改由 Release 资产 `manual-v1.12.6.pdf/.docx` 分发）经 Word COM 导出 PDF（保持真实 `LOCALAPPDATA`、输出至 ASCII 临时路径后拷回）并通过自研硬门禁审计 **PASS（exit 0）**：共 **62 页**，非末页最低正文填充率 **48.2%**（最高 99.6%，末页 27.2%），预期 61 个标题 **0 缺失**、页底孤立标题 **0**、必填口径词缺失 **0**、旧版禁用词/旧口径命中 **0**、封面与非封面页眉全部含 `v1.12.6`、手册与 C# `PAGE_VERSION` 均为 **25**；关键页面已渲染大图人工目检（封面、目录、下播 6 风格与幕布页、统计小节与截图页、第 10 章、一页速查）版面干净无拉伸/半行/小标题异常。
- **截图（全部新拍并人工看图确认，不含真实桌面隐私/不执行安装）**：`docs/screenshots/` 下更新 `installer.png`（清晰显示 `v1.12.6`，未点安装）、`outro-settings-form.png`（风格 1 下拉 + 右侧幕布按钮）、`outro-overlay.png`（风格 1 闭合幕布实拍）、`remote-mobile.png`（720px 宽移动全页图，6 按钮与幕布按钮全 44px 高、`scrollWidth=360` 无横向溢出），新增 `outro-styles-6.png`（3×2 六风格实拍拼图 1936×942，风格 1 标注拉开态）、`outro-style5-hearth.png`（风格 5 全幅 1920×1080）、`request-stats-form.png`（统计窗 1060×900 干净离屏图，KPI 与条形完整无半行裁切）；`docs/manual/assets/installer-crop.png` 由手册脚本自动刷新。历史 `outro-styles-5.png` 保留不动供 v1.12.5 历史段引用。叠层与 H5 截图过程外网请求均为 0。

### 5. 离线文档 ZIP 与 4 个 Release 资产（大小与 SHA256）
- 用 **`pwsh`**（PowerShell 7，避免 PS 5.1 按 GBK 误解析中文无 BOM 脚本字面量）运行 `docs/manual/build_release_docs.ps1 -Version 1.12.6` 生成 `build/release-docs/` 下 3 个文档资产。ZIP 经 Python `zipfile` 核验：共 **73 个文件条目**，路径分隔符归一化后不含 `COLLAB.md`、不含任何旧版手册 PDF/DOCX，包含 `README.md`、`CHANGELOG.md`、`开始阅读.txt`、v1.12.6 PDF/DOCX、`build_manual.py` 与全部新截图（含 `outro-styles-6.png`、`request-stats-form.png`、`outro-style5-hearth.png`）；包内 `README.md`/`CHANGELOG.md`/`roadmap.md`/`distribution.md`/`build_manual.py` 与打包时工作树**逐字节一致**且无 `@@` 占位符；包内 PDF/DOCX 与 `docs/` 成品逐字节一致。
- 固定 4 个 Release 资产（Release 设为 Latest、非 draft、非 prerelease、target `main`；附注 tag `v1.12.6` 指向 release commit）：

| 资产文件名 | 字节数 | 大小（KB） | SHA256（小写 hex 即 GitHub `digest` 的 `sha256:` 后部分） |
| --- | --- | --- | --- |
| `MusicToppin-Setup.exe` | 3139072 | 3065.5 | `a48ba9c9209bc9bbc4b34cde5742ad5c2418f6a7b7c70a839fbd8f7880da29c2` |
| `manual-v1.12.6.pdf` | 7103862 | 6937.4 | `afbdc3407a4912acbcd56318b7d33bc68352933927f024b1f50c57a51767e379` |
| `manual-v1.12.6.docx` | 8442147 | 8244.3 | `0f64625034043537e53c1fb844d7092e1b775b620a7535cccf9054ed99834704` |
| `MusicToppin-Docs-v1.12.6.zip` | 26748386 | 26121.5 | `e6db275e380c079bf632048d554e178dc8c52486e9e46bf3ce7777c2af1a932f` |

### 6. 环境安全边界与未实测边界
- **用户真实环境全程零侵扰**：未杀/attach/重启用户正在运行的 `MusicToppin.exe`；未执行安装器 `/S`、`Installer.DoInstall` 或 `Uninstall.exe`；未读写真实 `HKCU\Software\MusicToppin`（核对仍为 **115 个值**且未新增 `OutroStyle`）与真实 `%LOCALAPPDATA%\MusicToppin`（核对 **578 个文件**且不存在 `request-stats-log.tsv`）；截图/测试/复核全部在隔离短路径副本、隔离 `TEMP/TMP`/`LOCALAPPDATA` 与离屏 WinForms/独立 Edge UDF 中完成；清理含 `.cache\nuget` junction 的副本前先 `rmdir` 只摘链接再删目录。
- **未实测边界（如实说明）**：未在 OBS 实机做长时间画质/码率主观标定；未在真实物理手机点按（用真实 Edge 360px 移动仿真 + 回环权限矩阵覆盖）；未在真实直播间跨午夜长时间挂机（用真实 `DanmakuClient` 状态机与场次回调模拟覆盖）；CSV 上传第三方 AI 平台由主播自行决定（工具本身不联网外发任何统计数据）。

## v1.12.5 发布收口记录（2026-12-26，OpenCode）

### 1. 范围、任务编号、提交与版本
- **本轮 Antigravity 交付**：分支 `feat/outro-video-bg`（基线为已发布 v1.12.4 提交 `b00caae`，2 个功能提交，开发期代码版本保持 `1.12.4`、未推远端）；OpenCode 分配不冲突任务号并登记：
  - **T-130** `dd570da` `feat(outro): 下播感谢模式支持本地视频静音循环背景与 Range 流式分发`
  - **T-131** `6295686` `feat(outro): 下播感谢模式新增 5 套可切换 UI 风格（含复古影院剧场）与手机遥控切换`
- **返修提交链（不 rebase、不改写 Antigravity 历史）**：`b00caae` → `dd570da`（T-130）→ `6295686`（T-131，审查基线 HEAD）→ **`96dc79b`** `fix(review): v1.12.5 批次三路 review 返修（T-130/T-131 下播视频循环/5套风格/Range边界/设置窗DPI与遥控一致性）`（8 文件 +1105/-246，单测 1347→1363）→ **`2965166`** `fix(review): 下播清空背景走直清分支零多余404 + 风格0队列按卡片高度整行自适应（R-A/R-B/R-C 复核低项收口）`（仅改 `OverlayServer.cs` 的 `Page` 内嵌 CSS/JS 与 `OutroModeTests` 原 1 行结构断言追加子串；测试数仍 1363）→ 本 release commit（统一 bump 至 `1.12.5`、更新 README/CHANGELOG/公开 docs/手册/截图/COLLAB 并移除旧 v1.12.4 手册；**C# 业务逻辑代码与 `2965166` 完全一致**）。
- **版本一致性**：`src/MusicToppin/VersionInfo.cs`（`AssemblyVersion`/`AssemblyFileVersion` = `1.12.5.0`、`AssemblyInformationalVersion` = `1.12.5`）、`installer/Installer.cs`（`const string Version = "1.12.5"`，安装器 `FileVersion` 属性本身不带版本号属既有设计）、`src/MusicToppin/MusicToppin.csproj`（`<Version>1.12.5</Version>`）、`docs/manual/build_manual.py`（`VERSION = "1.12.5"`、`DATE_ISO = "2026-12-26"`、`DATE_DISPLAY = "2026 年 12 月"`、`PAGE_VERSION = 20`）。
- **PageVersion 说明**：线上 v1.12.4 为 `17`；Antigravity 两个功能提交各升 1 至 `19`；OpenCode 修改叠层下播 CSS/JS 后按规则升至 **`20`** 并四处同步（`OverlayState.PageVersion = 20`、主页 `st.pageVersion !== 20`、OW `/lyrics/state?v=20`、`VideoPage` `VIDEO_PAGE_VERSION` 经 `__VPV__` 动态替换；`HudStylesTests` 同步为 20，`bump` 脚本从 C# 读取写入 `build_manual.py`）。真实 Edge 实测 v17→v20 与 v19→v20 旧页均**恰好刷新一次**并保留 `sc=top`、`ow=compact` 等参数、禁用 sessionStorage 也不死循环；v20 页面 `mt_pv='19'` 不误刷。
- **合并与分支约定**：发布提交在 `feat/outro-video-bg` 完成后，`dev` 与 `main` 均以 `--ff-only` 快进到同一提交；打附注 tag `v1.12.5`；SSH 推送 `main dev refs/tags/v1.12.5`；创建 Latest Release（非 draft、非 prerelease、target `main`）。

### 2. 三路独立 review → 逐条返修 → 原审查员复核全闭环
- **首轮 3 路全新独立审查（并行独立完成，均在 `git archive` 独立短路径副本中编译与测试，主仓库全程只读）结论：三路均判「需返修」**：
  - **R-A（叠层前端：5 套风格/视频背景/版本升级，会话 `ses_d5211f477ffex8XLVimxJLEeKd`）**：**1 阻断 / 2 高 / 4 中 / 4 低**。阻断 RA-B1：`outroBgLastNonce`/`clearOutroBgVideo`/`applyOutro` 误声明在 `apply(st)` 内，每 400ms 轮询重置导致每拍 `bgVid.load()`，实测 4s `currentTime` 只前进约 6ms；高 RA-H1 退出下播不清理 `<video>` 隐藏层仍 1 倍速循环；高 RA-H2 5 套风格在 1280×720 水平重叠、80/320 上限文案切顶切底；中 RA-M1 `ReloadOutroBg` 失败/清空 `_outroBgNonce=0` 与旧值撞号漏换；中 RA-M2 编码不支持时保存绿字成功而下播静默回退；中 RA-M3 每拍无签名重建 5 套主题 200+ 节点；中 RA-M4（存量 style 0）24 条弹幕压标题并飞出顶部；低 RA-L1～L4 亮背景对比度、无效 `queueList` 引用、结构断言缺失、风格名不一致。证据目录 `%TEMP%` 同级 `Temp/opencode/review-ra-evidence-6295686/`。
  - **R-B（视频 Range 流服务端/文件安全，会话 `ses_d5211f477ffdCOR2HeQxcY5EBc`）**：**0 阻断 / 0 高 / 1 中 / 5 低**。中 RB-M1 多区间 Range `bytes=0-1,3-4` 被 `.Split(',')[0]` 截断回单区间 206；低 RB-L1 `Path.GetExtension` 在 try 外遇 `|`/`<` 抛异常被全局吞掉致保存静默无反馈；低 RB-L2 `bytes=-0` 与 `start>end` 状态码分裂、接受 `+` 号、重复 Range 头覆盖；低 RB-L3 `contentType` 拼接未去 CRLF；低 RB-L4 UNC/NAS 路径提示；低 RB-L5 测试加固与 `ov.Start(0)` 撞固定端口段风险。（首轮已确认 16 并发上限/503、文件不锁死、截断 EOF 回收、Dispose 快速回收等通过。）
  - **R-C（遥控安全/设置窗/集成，会话 `ses_d5211f476ffeHx2bA5H4GWGbJc`）**：**0 阻断 / 0 高 / 2 中 / 4 低**。中 RC-M1 `LayoutCard` 用未缩放常数配已缩放控件位置致 120/144 DPI 越界并压反馈；中 RC-M2 96 DPI `MinimumSize` 下 `tipLbl` 与 `_feedbackLabel` 重叠 20px；低 RC-L1 `.webp` GDI+ 不支持预览空白无说明；低 RC-L2 原背景被移动/删除后连改标题风格也存不了；低 RC-L3 开启弹窗写死液态玻璃、H5 短名不一致与卡片位置靠后；低 RC-L4 `adminForbidden` 漏 `/api/action/outro/style` 及拒绝矩阵/布局单测。（首轮已确认新路由 HostOnly/受限 403/参数严格校验/H5 360px 布局/防连点/注册表默认兼容通过。）
- **返修要点（`96dc79b`）**：`applyOutro` 与背景 nonce/kind/签名缓存移至 `apply` 外持久作用域；视频仅一次 `load()`/`play().catch`、原生 `loop`、去 `onended` 手动循环；非下播显式 `applyOutro(null)` 清理（pause + 移除 src + 复位记忆值）；`ReloadOutroBg` 全分支 `AdvanceOutroBgNonce` 单调递增；队列/弹幕列表签名缓存 + `textContent`/`width` 赋值去重；弹幕按 `clientHeight` 整项预算只保留完整可容纳条目（徽标仍为缓存计数 ≤24）；5 套风格水平分带去重叠 + `data-compact` 两档 + `@media(max-height:800px)`，标题整行 `-webkit-line-clamp`、正文 `calc(line-height em * N)` 整行高度避免半行切字，亮背景压暗与深色弹幕胶囊；`ResolveRange` 统一供 `/outro-bg` 与 `/video/stream` 使用（多区间/重复头忽略回 200，`-0` 与 `start>=total` 一致 416，`start>end` 回 200，严格 `1*DIGIT` 拒 `+`），MIME 去 CRLF，`OutroPolicy` 路径/扩展名检查整体 try/catch 不抛；新增 `GET /outro-video-error`（仅收 2–4 整数、Host/GET 限制、30s `nonce:code` 去重）+ `TrayApp` 日志与 30s 节流 `UiToast`（`WS_EX_NOACTIVATE` 不抢焦点、`BeginInvoke` 封送，不加载 WebView2 预检）；`OutroPolicy.ComputeCardLayout` 纯函数布局 + Form 端 `SuspendLayout`/重入保护/多事件幂等重算并删去二次放大 `MinimumSize` 的 `OnScale`；WebP 说明占位与缩略降采样；原背景失效自动清空保存其余设置；托盘/手机开启确认显示动态当前风格名；H5 风格按钮全称统一 `min-height:44px`、`outroCard` 移到队列上方；补 `adminForbidden` 与纯 C# 回归测试。
- **原三位审查员增量复核（全部续用原会话、窄范围审各自编号）**：
  - **对 `96dc79b` 一轮增量复核**：R-B、R-C、R-A 分别独立实测后均判**「可发布」**（R-B：`RB-M1/L1~L5` 全 PASS，C# 窄复核 18/0、JS 11/0，20+20 混合并发 16×200/206 + 24×503 全回收、60 次断连句柄 454→454；R-C：`RC-M1~L4` 全 PASS，2500 次预览 GDI+1/USER 0、H5 14/14、HTTP 17/17、隔离子键持久化往返且真实 HKCU 115 值不变；R-A：原 11 项全 PASS，50 组布局矩阵 0 重叠/越界/半行切字，视频连续播放与退出卸载、v17/v19→v20 单次刷新实测通过）。R-A 另如实列出 2 个非阻断低遗留 `RA-96-L1`（清空时 `bgKind` 空串回退 `'image'` 多发一次本地 404，R-B/R-C 也观察到此现象）与 `RA-96-L2`（1280×720 下风格 0 队列卡第 7 行半行裁切）。
  - **终稿小收口与对 `2965166` 终稿窄确认**：OpenCode 顺手修掉这 2 个低遗留提交 `2965166`（清空直清分支立即 `img.src=null` 零多余 404、队列按 CSS `max-height` 固定容量做行预算避免反馈递减并保留 `… 还有 N 首`），三位原审查员再次对 `2965166` 做窄复核并**全部判「可发布」**：
    - **R-A 对 `2965166` 判「可发布」**：`RA-96-L1`/`RA-96-L2` PASS，26 组队列矩阵（2 分辨率 × 8 种队列数 × 3 文案组）全过、`scrollHeight<=clientHeight`、每拍 0 突变、无反馈递减，切换风格/缩放还原正常，视频生命周期/RA-M3/PageVersion=20 无损；独立 `build` 0 警告、单测 1363/0（含无 Node PATH）。
    - **R-B 对 `2965166` 判「可发布」**：`RA-96-L1` 干净消除（提取生产 JS 配 DOM 桩实测 9/0，清空后 10 拍累计 `/outro-bg` 请求为 0）；程序化剥离 `Page` 字面量后 C# 代码与 `96dc79b` 逐字节一致证明服务端零改动；独立单测 1363/0、`build` 0 警告。
    - **R-C 对 `2965166` 判「可发布」**：`OutroPolicy`/`OutroSettingsForm`/`RemoteControl*`/`TrayApp`/`Settings` 与 C# 服务端全部零改动；JS 直清逻辑与队列预算核查无耦合；独立复跑单测 1363/0。
  - **最终审查结论：三位原审查员全部完成对最终代码提交 `2965166` 的「可发布」签字**（本 release commit 在其上只改版本号、手册、README/CHANGELOG/公开 docs、截图与 COLLAB，不改 C# 业务逻辑）。`2965166` 精简证据另存于 `C:\Users\linbo\AppData\Local\Temp\opencode\review-ra-2965166-evidence\`，首轮/一轮证据目录均保留于同级 `Temp/opencode/`。

### 3. 最终唯一测试构建、手册与截图、4 资产
- **最终唯一构建指标**（bump 后仅在主仓库用隔离 `TEMP/TMP` + Windows PowerShell 5.1 跑**唯一一次** `run-tests.ps1` 和**唯一一次** `build.ps1`；此后**从未重跑 `build.ps1`**——安装包 SHA256 与构建完成时记录的哈希逐位一致验证）：
  - `run-tests.ps1`：**1347 → 1363 项通过 / 0 失败（exit 0）**（纯 C# 离线自包含）；将 `.cache\unit-tests.exe` 单独拷入干净空目录、`PATH` 仅 `C:\Windows\System32`（无 Node）独立运行同样 **1363/0（exit 0）**；`tests/run-player-js-tests.ps1` **PASSED（exit 0）**。
  - `build.ps1`：**0 错误 0 警告**（日志 `warning` 匹配行数 = 0）；`MusicToppin.exe` **1,912,320 字节（1867.5 KB，FileVersion `1.12.5.0`）**、`payload.zip` **2,181,422 字节（2130.3 KB）**、`MusicToppin-Setup.exe` **2,372,096 字节（2316.5 KB）**。
- **手册**：`docs/直播点歌机使用说明_v1.12.5.docx` / `.pdf`（PyMuPDF 审计 **56 页**：AST 60 个标题 **0 缺失**、页底孤立标题 **0**、必填关键词（含 `Range`、`静音循环`、`复古影院剧场`、`黑胶`、`明信片`、`v20`、精确体积 KB 等）**0 缺失**、禁用词 **0 命中**、封面与所有非封面页眉均为 `v1.12.5`、`PAGE_VERSION` C#=20 与手册=20 一致、非末页最低填充度 **48.2%**（全部 ≥45%）、末页封底 27.2%、旧口径短语 0 命中；移除旧 v1.12.4 手册文件）。Word PDF 导出注意：导出脚本不可把 `LOCALAPPDATA` 重定向到空目录（Word PDF 导出依赖其下的 Office/字体缓存，重定向到空目录会导致 `SaveAs2`/`ExportAsFixedFormat` 内部空转卡死；保持正常 `LOCALAPPDATA` + 输出到 ASCII 临时路径时实测 14 秒完成）。
- **截图**：重截 `installer.png`（清晰显示 `v1.12.5`）、`outro-settings-form.png`（含 5 套风格下拉、预览与无重叠布局）、`outro-overlay.png`（风格 0 新实拍）、`remote-mobile.png`（720px 宽 360px 视口 H5 全页，含位于队列上方的 5 套下播风格按钮与全称状态），新增 `outro-styles-5.png`（5 套风格 1920×1080 实拍拼图 + 速览卡，已同步更新 `docs/manual/assets/installer-crop.png`），均已人工看图确认清晰。
- **离线文档包**：`build/release-docs/MusicToppin-Docs-v1.12.5.zip` 共 **70 条目**（由 `pwsh` 运行 `build_release_docs.ps1` 生成；Python `zipfile` 校验排除 `COLLAB.md`、不含旧 v1.12.4 手册、包含 `outro-styles-5.png` 与新手册，`README.md`/`CHANGELOG.md`/`roadmap.md`/`distribution.md` 与打包时工作树逐字节一致且无 `@@` 残留）。
- **固定 4 资产（精确字节 / SHA256）**：
  | 资产 | 字节 | KB | SHA256 |
  |---|---|---|---|
| `MusicToppin-Setup.exe` | 2,372,096 | 2316.5 | `D878552E6A5CF7284DE6C9866BE04F85E1A1C977D7053990AC78225F4CCB4244` |
| `manual-v1.12.5.pdf` | 6,888,063 | 6726.6 | `E029457732A353D7F6117EAE618C82BE78D29ADF4C8797D88D6005F72EDE374A` |
| `manual-v1.12.5.docx` | 5,993,347 | 5852.9 | `A9AC4C64C36CAF439BEBF05E13780F7CC8862E736A312C8884FC31427400B5B0` |
| `MusicToppin-Docs-v1.12.5.zip` | 19,564,808 | 19106.3 | `4F0017C728356BA8689FAE37A08F8B0341F982041E3E4308CDB8CD03AE1E95E9` |

### 4. 安全边界、环境纪律与未实测声明
- **用户与环境红线遵守**：全程未杀/未 attach/未重启用户 `MusicToppin.exe`（盘点与复核结束时均无运行中的用户实例残留被触碰），未在真实环境运行安装器 `/S` 或卸载（`installer.png` 仅离屏实例化 `InstallForm` 截图）；未写真实 `HKCU\Software\MusicToppin`（R-C 复核隔离子键测试后自删子键并核实真实 `HKCU\Software\MusicToppin` 保持 115 个值且不含 `OutroStyle`），未碰真实 `%LOCALAPPDATA%\MusicToppin` 与 `E:\Music Toppin` 安装目录。所有单测/宿主/浏览器测试均使用回环随机空闲端口、隔离 `TEMP/TMP`（及隔离的测试环境）和独立 Edge UDF；本轮审查员均未使用 `subst` 盘符；所有测试进程均按自身 spawn 的 PID 精确回收，未按进程名批量杀进程。主仓库复核期 `git status` 始终干净、HEAD 未变。
- **安全与红线核对**：`net48 + /langversion:12`（无 `record`/`init`/`required`）；零新增第三方 DLL/NuGet；零新增常驻 Timer（复用既有 `UiToast` 内部自释放计时器）；纯显示不预载 WebView2、非下播零视频请求；UI 线程不做同步网络/大 IO（`/outro-video-error` 走浏览器异步 `fetch`，回调经 `BeginInvoke` 封送）；GDI 资源 `using` 与旧位图 `Dispose` 释放（实测 2500 次预览 GDI+1/USER=0）；默认配置向后兼容（`OutroStyle` 默认 0 苹果液态玻璃、老图片 ≤20MB 照常工作、下播状态不落盘）；T-116 遥控安全红线（私有 IPv4、HostOnly 受限 403、token/Origin/Host/POST/Content-Type/限流）与 T-116～T-129 既有功能零回归；全文本 `textContent` 防 XSS、普通样式 0–12 进出下播 39 组状态完全还原。
- **未实测 / 已知边界（如实声明）**：
  1. 未在 OBS 真机长时间监听 4K 高码率循环视频解码负载与主观流畅度（已在真实 Edge CDP 验证 H.264 MP4 与 VP9 WebM 连续播放/原生循环回绕/Range seek/退出卸载，并在回环验证共享 16 并发 worker 与回收）；ProRes MOV 等内核不支持的编码不支持播放但会自动回落夜空渐变并轻提示转码。
  2. 未在真实物理手机上点按 H5 新按钮（已用真实 Edge 360px 移动仿真测布局/触摸长按/点击/防连点/弹窗，并用回环 HTTP 实测权限 403/401/400/405/429）。
  3. 未连接真实 B 站直播间抓包验证下播期间所有弹幕/礼物形态；未测试视频放在慢速 NAS/UNC 网络盘上的实际 IO 延迟（手册已明确建议视频放本地 SSD/磁盘）。
  4. 桌面解码失败 `UiToast` 在测试宿主（无 WinForms 消息循环）下只写日志不弹窗（符合设计的安全回退），其源码属性已核对 `WS_EX_NOACTIVATE`/不抢焦点，真实桌面弹泡观感建议主播首次转码测试时留意。

## v1.12.4 发布收口记录（2026-12-25，OpenCode）

### 1. 范围、任务编号、提交与分支
- **本轮 Antigravity 交付**：分支 `feat/bv-volume`（基线为已发布 v1.12.3 提交 `1ede7b9`，5 个功能提交，开发期代码版本保持 `1.12.3`、未推远端、未改 PRD/看板）；OpenCode 按顺序分配不冲突任务号并登记：
  - **T-125** `cf2e4e4` `feat(audio): 视频点播（BV）独立音量与最高 200% 软件增益`
  - **T-126** `0637521` `feat(playlist): 默认歌单新增时间指数权重随机播放模式`
  - **T-127** `3c885dc` `feat(outro): 下播感谢液态玻璃叠层、停接新单与手机遥控歌单模式/防误触下播控制`
  - **T-128** `51f655d` `feat(request): 点歌历史追溯与一键拉进/移出播放黑名单`
  - **T-129** `28743d3` `feat(queue): 默认歌单默认时间权重随机、SC自动插队与本场送礼下一次点歌插队`
- **返修提交链（不改写 Antigravity 历史）**：`1ede7b9` → 5 个功能提交 → **`3427c2b`** `fix(review): v1.12.4 批次三路 review 返修（...）`（27 文件 +740/-124）→ 本 release commit（统一版本 bump、README/CHANGELOG/roadmap/公开 docs/手册/截图/COLLAB 与移除旧 v1.12.3 手册）。最终版本 `1.12.4`：`VersionInfo.cs`（`AssemblyVersion/FileVersion 1.12.4.0`、`AssemblyInformationalVersion 1.12.4`）、`installer/Installer.cs`（`1.12.4`）、`MusicToppin.csproj`（`1.12.4`）、`docs/manual/build_manual.py`（`VERSION 1.12.4`、`DATE_ISO 2026-12-25`、`PAGE_VERSION 17` 与 `OverlayState.PageVersion` 同步；`PageVersion` 15→17，旧 OBS 源升级自动刷新一次）。
- **合并与分支约定**：发布提交在 `feat/bv-volume` 完成后，`dev` 与 `main` 均以 `--ff-only` 快进到同一提交；打附注 tag `v1.12.4`；SSH 推送 `main dev refs/tags/v1.12.4`；创建 Latest Release（非 draft、非 prerelease、target `main`）。

### 2. 三路独立 review 与返修闭环（如实记录配额中断）
- **第 1 路（音频 / 歌单权重 / SC 与送礼插队）**：完成独立只读 review，首轮判**需返修：0 阻断 / 2 高 / 6 中 / 5 低**（P1-H1 直连中途调 >100% 不换路导致增益不生效且降回仍染 lim；P1-H2 免费银瓜子/0 元礼物可刷送礼插队资格；P1-M1 `PlaylistPlayMode` 默认 2 导致同类老用户按历史是否保存过分流；P1-M2 入队后未播成不退还送礼资格；P1-M3 同房间下播重开不清本场资格；P1-M4 `ConsumeNext` 选中即记 LastPlayed 污染失败候选；P1-M5 跟随视频缺省 -1 把小窗从 100% 降到 60%；P1-M6 所有自动插队误标 `Pinned` 显示 📌 已置顶；P1-L1 音量弹窗未改值关闭把跟随写死；P1-L2 `/video` AudioContext 挂起永久静音；P1-L3 限幅拐点偏低/未抗混叠且未旁路；P1-L4 热更新丢送礼插队层级；P1-L5 当前文档未同步）。OpenCode 逐条返修并补回归测试（见 `3427c2b` 提交说明）。
- **第 2 路（下播叠层 / 手机遥控安全 / WinForms 生命周期）与第 3 路（点歌历史 / 黑名单联动 / 持久化与全批集成）**：原计划并行独立审查员因外部子代理触发 `5-hour usage limit` 配额中断未产出报告；**第 1 路对 `28743d3..3427c2b` 的续用增量复核同样因该配额中断**（均已如实记录，未假报通过）。由 **OpenCode 按同口径接手独立源码/安全审查并修复**：
  - 发现并修复：Web Audio `WaveShaper` 曲线域错误（曲线固定 [-1,1] 输入域，旧 [-2,2] 生成使小信号额外 ×2；改规范域 `T=0.75/C=0.95/oversample='2x'` + 压缩路径 `trim=1.6` 保持小声压补偿，真实 WebView2 PCM 实测 160% RMS=0.39584）；`VideoPage` 仅在 AudioContext running 后绑定 `MediaElementSource`；`OutroSettingsForm` 退出下播不再被失效背景图校验卡死；`OutroPolicy` 截断不拆代理对；`OutroMode` 收尾停止自动续播默认歌单、`PushOwnState` 不再预告默认歌单下一首；`updateSuperChat` 改动态签名刷新（延迟歌名/置顶/层级变化）；`OverlayServer` 下播叠层 `z-index:100` 盖过 toast；`RequestHistory` 改为**入队即记录**并在预览/正式解析后原地回填真实元数据/精确 ID（无版权/时长/离开跳过也能追溯拉黑），保存改原子替换；`Outro` 叠层 XSS 实测纯文本安全。
  - 实测覆盖：`run-tests.ps1` 最终 **1338/0**（纯 C# 自包含）；`tests/run-player-js-tests.ps1` PASS；`build.ps1` 最终 **0 错误 0 警告**；Node 路由/视频页仿真 PASS（曲线奇对称/零 DC/旁路 lim/无并联双路/`a` 永不绑定/suspended 不绑图保原生音量）；隔离 UDF 真实 WebView2 PCM（1.6× RMS=0.39584、换路 1.3→2.4s 进度连续、暂停态换路保持暂停、降回 50% 直连线性、响度路径 RMS=0.521、旧 T-123 全套 sink/交替路由回归 0 失败）；真实 Edge CDP（下播叠层显隐、`/outro-bg` 200 与坏 Host 403、`<img onerror>`/`<script>` 纯文本不执行、`/state` 多次轮询稳定、SC/队列 ⚡ 与 📌 区分、退出恢复样式、零 JS 异常）；Node VM `/video` 页 AudioContext suspended/reject 与 running 两场景验证。
- **未取得外部三路最终「可发布」签字**：本轮因配额中断仅第 1 路完成首轮独立 review，OpenCode 已独立完成其余范围审查、返修与多路真实环境实测；建议用户验收时重点体验真机 OBS `/video` 小窗 150–200% 听感与下播叠层实际观感、真实直播间付费礼物/免费礼物插队行为（详见 Release 未实测声明）。

### 3. 最终构建、手册、截图与 4 资产（已写入 Release 正文与 API 校验）
- **最终唯一构建指标**（隔离 TEMP/TMP；`bump` 后只跑一次 `run-tests.ps1` + `build.ps1`，此后未重跑 `build.ps1`）：
  - `run-tests.ps1`：**1298 → 1338 项通过 / 0 失败**（纯 C# 离线自包含）。
  - `build.ps1`：**0 错误 0 警告**；`MusicToppin.exe` **1,712,640 字节（1672.5 KB，FileVersion 1.12.4.0）**；`payload.zip` **2,151,638 字节（2101.2 KB）**；`MusicToppin-Setup.exe` **2,342,400 字节（2287.5 KB）**。
- **手册**：`docs/直播点歌机使用说明_v1.12.4.docx` / `.pdf`（PyMuPDF 审计 **51 页**、60 个标题齐全、0 孤立标题、必填关键词 0 缺失、禁用词 0 命中、页眉与封面 v1.12.4 一致、除末页封底外无低填充页；已移除旧 v1.12.3 手册文件）。
- **截图更新**：重截 `installer.png`（v1.12.4）、`playlist-manager-form.png`（三档模式）、`remote-mobile.png`（H5 新控件）；新增 `outro-overlay.png`（1920×1080 真实 Edge 渲染）、`outro-settings-form.png`、`request-history-form.png`。
- **离线文档包**：`build/release-docs/MusicToppin-Docs-v1.12.4.zip` 69 条目（排除 `COLLAB.md`、无旧手册、README/CHANGELOG 无 `@@` 残留、与工作树一致）。
- **固定 4 资产（精确字节 / SHA256）**：
  | 资产 | 字节 | KB | SHA256 |
  |---|---|---|---|
  | `MusicToppin-Setup.exe` | 2,342,400 | 2287.5 | `4FAE1EB11B87C0937C47A3C71F737A1594C864981BBDF4A890ED2C1B9D920609` |
  | `manual-v1.12.4.pdf` | 6,564,749 | 6411.0 | `980F51C85B688BE97759F7F9AFACA8F71378ED8A8441A8DBACAFFACD091769C0` |
  | `manual-v1.12.4.docx` | 3,831,925 | 3742.1 | `52A6A1C67F961BC68595ED34761C29972D469261885C6E00A07DA9BBF09A2476` |
  | `MusicToppin-Docs-v1.12.4.zip` | 14,973,126 | 14622.2 | `244DBF05D74F5749CC1DCAB8521BD05F20991A59FA7AE2BAE0E56283800DB065` |

### 4. 发布、环境与未实测声明
- **GitHub Release**：`https://github.com/EonloveL/D-music_toppin/releases/tag/v1.12.4`（Latest、非 draft、非 prerelease、target `main`，正文附 4 资产 SHA256；API `digest`/`size` 与本地核对一致 —— 见本轮发布核验）。
- **用户/测试环境纪律**：用户运行实例在审查期间由 PID 18016 于 18:55:42 变为 **PID 36956（`E:\Music Toppin\MusicToppin.exe`）**（用户侧自行重启，非 OpenCode 操作）；OpenCode 全程未杀/未重启/未 attach 用户实例、未运行安装器 `/S` 或卸载、未修改 `E:\Music Toppin`、真实 `HKCU\Software\MusicToppin` 与真实 `%LOCALAPPDATA%\MusicToppin` 用户文件；所有单测/集成 harness 使用隔离 TEMP/ 回环随机端口与独立 UDF；发布核验时确认 PID 36956 仍存活且无遗留测试进程。
- **未实测/已知边界（如实声明）**：未连接真实 B 站直播间抓包验证付费/免费礼物 `price`/`coin_type` 全形态（按 B 站公开协议字段实现并从严过滤无价格 V2 包）；未在 OBS 真机监看 `/video` 自出声 150–200% 听感与下播叠层最终观感（已用真实 Edge/WebView2 验证 DOM/PCM/路由）；未用用户登录态 VIP 曲实听 200% 增益音色；未在真实物理手机重测新 H5 控件（用 Edge 360px 移动视口与单测 HTTP 403/确认校验覆盖）；未执行安装/卸载；`C:\Users\linbo\AppData\Local\Temp` 下测试目录保留用于排错，主仓库工作区发布后干净。
- **数据/兼容性**：新本机文件 `%LOCALAPPDATA%\MusicToppin\request-history.tsv`（≤300 条点歌历史）、`playlist-last-played.tsv`（≤1000 条默认歌单衰减记忆）；新注册表键 `GiftPriorityEnabled`（默认 1，仅付费礼物/上舰计）、`VideoVolume`（默认 -1 跟随）、`OutroBgPath`/`OutroTitle`/`OutroMessage`（下播开启状态不落盘）；老用户 `PlaylistPlayMode` 缺键保留顺序播放；零新增第三方 DLL/NuGet、零新增常驻 Timer；`net48 + C# 12` 无 record/init/required。

## v1.12.3 发布收口记录（2026-12-25，OpenCode）

### 1. 范围、任务编号、提交与分支
- **发布内容**：昨晚新增的 3 项功能统一编号并发版：**T-122 自定义单曲时长上限**（基础提交 `e235fd3`）、**T-123 应用内播放器响度均衡**（基础提交 `8a2f2f3`）、**T-124 八款新播放器样式 5–12**（基础提交 `587cd7c`，分支 `feat/styles-audio-limit`，基线为 v1.12.2 `96e9e56`）。用户未指定 PRD 编号，OpenCode 分配不冲突编号并在此登记。T-122 产品语义按既有弹窗「允许点歌的最大单曲时长 / 已跳过」与 5–15 分钟预设拍定为**方案 A 整曲预审拒播（超过上限整首不播、自动跳下一条，不是到时截断，在播不追溯）**。
- **返修提交链（不 rebase 改功能历史）**：`e235fd3` → `8a2f2f3` → `587cd7c` → `1d1a9a0`（首轮三路 review 返修）→ `fa1c1e8`（二轮增量与真实环境联调收口）→ `c5ec026`（三轮过渡控制守卫与历史两阶段提交）→ `2e57e1e`（四轮重播换路原子 token 守卫与引用一致提交；审查期间一个未外发本地提交已 amend 干净，最终全量测试通过后再入库）。最终版本 bump：`VersionInfo.cs`（`1.12.3.0` / `1.12.3`）、`installer/Installer.cs`（`1.12.3`）、`MusicToppin.csproj`（`1.12.3`），`build_manual.py` 同步 `1.12.3`。
- **合并与分支约定**：发布提交在 `feat/styles-audio-limit` 完成后，`dev` 以 `--ff-only` 快进到该提交，`main` 再以 `--ff-only` 对齐到同一发布提交；附注 tag `v1.12.3` 打在同一提交上（本记录随该提交入库，故不在正文内写自引用提交哈希，远端以 `ls-remote` 核对 `main`/`dev`/tag 一致）。
- **安全与兼容红线**：默认时长上限 0 与响度均衡关，老配置缺键读取安全；零新增第三方 DLL/NuGet、零新增常驻 Timer（`Rewind`/`TryApplySink` 仅信号量/短锁，扩展样式不启动 `_animTimer`）；纯显示不提前 `EnsurePlayer` 加载 WebView2；UI 线程无同步网络/大 IO；`PageVersion` 升至 15（主页常量、`/lyrics/state?v=15`、`VideoPage` `VIDEO_PAGE_VERSION` 三处一致）；样式 3 唯一 `BrowserOnly`；T-116 私有 IPv4/token/Origin/Host/POST/限流与 127.0.0.1 叠加层防护零回归（`RemoteControlServer.cs`/`RemoteControlModels.cs` 未改安全逻辑）。

### 2. 三路独立 review、返修与最终增量结论
- **样式（R-A，T-124）**：首轮判需返修（0 阻断 / 1 高 / 6 中 / 5 低）：高项重启回退样式 0；中项样式 5–12 观众 toast 不可见（连带样式 4）、浏览器源忽略 `lyricsEnabled`、桌面-only 不加载本地 `.lrc`、样式 8/11 编号恒 01、绿幕底框染绿、尺寸提示与避让；低项 4 处 `g.Clip` Region 未释放与字体缓存清理、电平柱步进、快捷控制台/向导说明、固定配色提示、样式 9 元信息与测量格式。返修后增量又提 N-L1（`?sc=top` toast 同位与小源 SC+toast 单 transform 覆盖）与 N-L2（单次气泡歌词开关措辞），已修并由真实 Edge 验证两两 0 重叠。**R-A 对 `fa1c1e8` 判「可发布」**，其后样式文件（`OverlayServer`/`HudStylesRenderer`/`HudForm`/`HudStyleInfo`/`QuickControlPanel`/`WizardForm`）零改动。
- **音频（R-B，T-123）**：首轮判需返修（**1 阻断 / 1 高 / 4 中 / 3 低**）：阻断 AN-01 开过均衡再关闭后跨源直连被 MediaElementSource 永久接管且 CORS 无跨源头致静音；高 AN-02 `HttpWebRequest` HTTPS 自动跳转剥 Referer 致 B 站 `upos`→PCDN 403（审查员用真实 CDN 302 到 `yirujs.com` 复现 403 与手动补 Referer 206）；中 AN-03 代理 10s 首字节慢于 8s 看门狗与 2 连接槽挤占、AN-04 `ctx.setSinkId` 未校验假成功、AN-05 开关生效口径混杂与备用旧快照、AN-06 慢头/并发无上限/Dispose 不清理；低 AN-07 非 2xx 分帧截断与后缀 Range、AN-08 主音量前置耦合与 ctx 不休眠、AN-09 注册表写入失败仍报成功。返修后增量陆续抓出 R-01～R-04（localhost/mapped IPv6、重播全量重拉、sink token 并发、测试断言薄弱）、F1（保留旧 `_current` 致过渡期暂停错位/重播旧歌）、H1/M1/L-a/L-b（换路刷新产生新 `ResolvedSong` 实例破坏 `_activeSong` 引用一致导致自然播完不连播；刷新 `await` 后无 token 守卫盖过停止）。全部修复后 **R-B 对 `2e57e1e` 判「可发布」（0 阻断/0 高/0 中/0 低）**，并独立复跑确认 1148/0 与无 Node 自包含 1148/0。
- **时长与集成（R-C，T-122 + 三提交交叉）**：首轮判需返修（0 阻断 / 6 高 / 8 中 / 7 低）：覆盖 Preview 无 Duration、BV 预览死分支、本地曲目无文件头时长、拒绝后用户冷却/歌曲冷却/每人名额未释放、SC 横幅残留与样式 4/5–12 toast 不可见、历史/手动 BV/热更新续播绕过或中断、弹窗 DPI/省略/菜单回显/文案歧义。二轮复核提出 N-M1～N-M5 与 N-L1～N-L6（历史栈卡死、手动 BV 延迟停旧曲被自然结束吞掉、重播重拉过期直链、单测硬依赖 Node/源码目录/硬编码盘符、均衡 sink 失败清 CABLE 配置；续播豁免泄漏、video-follow 绕过终检、Auto 本地兜底误删、`_activeUseNorm` 漂移、`?sc=top` toast 重叠、RF64 `ds64` 尾块计入），三轮又抓 F-01～F-05（预提交早退栈不回滚、`_suppressSinkFailed` 跨锁卡 true、catch 无守卫清 pending 等），以及 R3-H1 / R3-L1。全部修复后 **R-C 对 `2e57e1e` 判「可发布」**，并独立用 `git archive` 在 Temp 编译实测 1148/0、无源码无 Node 目录 1148/0、独立 JS 测试 PASSED。
- **三路最终结论**：样式 R-A、音频 R-B、时长与集成 R-C **最终增量复核全部判「可发布」**。

### 3. 最终定稿验证与唯一构建（版本 `1.12.3`，定稿后未再重跑 `build.ps1`）
- **最终单测**：隔离 `TEMP/TMP`、Windows PowerShell 5.1 运行 `run-tests.ps1`：**通过 1148 项 / 失败 0 项（exit 0）**（976 → 1148，新增 172 项检查覆盖时长上限与文件头/RF64、队列回滚与历史两阶段预选提交、热更新快照兼容、代理 Range/302/分帧/慢头/并发/断开回收、播放路由与 token 纯函数、13 款样式契约等）。单测程序拷到无源码目录、`PATH` 仅 System32（无 Node）独立运行实测 **1148/0 exit 0**。独立 `tests/run-player-js-tests.ps1`（Node v24 跑真实 `PlayerAudioPage.Html` JS 11 组场景）：**`player-js-tests PASSED`（exit 0）**。
- **最终唯一构建**：隔离 `TEMP/TMP` 运行 `build.ps1`（版本一致性自检通过）：**0 错误 0 编译警告**。
  - `MusicToppin.exe`：**1,554,432 字节（1518 KB）**，FileVersion **`1.12.3.0`**
  - `payload.zip`：**2,114,765 字节（2065.2 KB）**
  - `MusicToppin-Setup.exe`：**2,305,536 字节（2251.5 KB）**，SHA256 `1515F39B69F2933524003FFE3D3DC6E7EA4A0F9838245A687B719C030F71597B`
- **运行环境纪律**：用户正在运行的实例 PID `1812396` 与真实安装目录、真实 `HKCU\Software\MusicToppin` 全程未动；所有测试仅使用回环随机端口、隔离 UDF 与隔离 TEMP/TMP；未执行安装器 `/S` 或卸载。

### 4. 独立与真实环境验证汇总
- **审查员独立实测**：三位审查员分别在自建 Temp 快照目录编译运行单测（均得 1148/0 或对应轮次全过）与独立 Node 测试，多人独立复跑了「无源码 + 无 Node PATH」单测自包含验证；R-B 自写 Node 测了「建图半途 WaveShaper 异常→关闭旧 ctx 换未绑定 `normA`→重试成功」并验证通过（该场景也已固化进 `player-js-harness.js` 场景 11）。
- **真实 WebView2（主代理隔离 UDF harness，扬声器音量置 0 全程静音）**：原生 OFF 直连不建 `AudioContext`；开均衡后 `createMediaElementSource` 全程只绑定 `normA`（原生 `a` 绑定次数 0）、只建 1 个 AudioContext；`AnalyserNode` 挂 `__lim` 测得真实 PCM RMS ≈ **0.505–0.508**（压限链信号非零，同时 `MasterGain=0` 保证音箱静音）；`seekTo(20)` 经代理 Range 正常跳转续播；开→关中途不改当前路由、下一首跨源直连恢复有声且 `ctx` suspend；6 轮 HTTP 代理均衡与跨源直连交替无串流无静音；真实设备枚举后 `ctx.sinkId` 与 `a.sinkId` 均精确等于所选设备 ID；并发慢 `setSink` 被新 token 取代后旧 token 轮询恒为 `WAIT` 不冒领成功；非法设备 ID 透传真实 `NotFoundError` 到 `__sinkErr`；`playAudio` 返回布尔与活动元素一致。全组 `failures=0`。
- **代理公网只读实测（匿名无 Cookie，单响应 ≤2KB）**：`upos-sz-mirrorcos/coso1/estgoss` 直连镜像新旧均 206；对当前会 302 跳 PCDN 的 `upos-sz-mirrorhw.bilivideo.com` 与 `upos-sz-mirrorhwo1.bilivideo.com`（5 个签名 URL 样本）对比：**旧 `HttpWebRequest` 自动跳转 5/5 返回 HTTP 403，新 `PlayerPageServer` 手动逐跳补 Referer 代理 5/5 返回 HTTP 206 且精确读到 2048 字节音频数据**（耗时约 0.21–0.51s）。R-B 亦独立实测 `upos` 302 后 HEAD 200 且 0 body。客户端断开代理（不调 Dispose）实测 104–290ms 内主动中止上游；真实转发中途调 `Dispose` 23–35ms 返回。
- **真实 Edge 浏览器源 CDP 测试（`msedge --headless=new` 独立 user-data-dir）**：根/body 背景透明、`omitBackground` PNG 四角 alpha=0；0–12 经 `/state` 热切换往返 26 次不刷新页面、按实际渲染可见性判定每次仅目标容器可见；`playedCount=23` 显示 `NO.23` 与 `♪ STAGE 23`；`lyricsEnabled=true` 显示歌词且无 `#lyricsGlobal` 双歌词，`false` 时歌词句不出现；样式 0 全局歌词正常、样式 1 始终无歌词；全 13 样式 toast（样式 3 在其规范尺寸 1920×1080 测）祖先链可见且与各自可见卡片重叠为 0；480×240 下 5–12 在 SC 底部 + toast、SC 顶部（`?sc=top`，toast 自动置底部）+ toast 同时在场三种元素两两重叠全为 0；样式 5 与 6 在 1920×1080 下卡片+SC+点歌列表两两 0 重叠；全程 0 个未捕获 JS 异常（`EDGE_SUMMARY failures=0`）。
- **桌面 GDI 自检与配图**：5–12 绿幕模式全像素 `alpha=255`、四角纯 `#00FF00`，透明模式外角 `alpha=0`；400 次透明/绿幕交替渲染 GDI 句柄增量 **0**；桌面拼版、浏览器源拼版（干净无残留 toast）与 1920×1080 同屏示例均已人工看图确认清晰无遮挡。

### 5. 文档、手册与离线文档包
- `README.md`（当前版本/手册链接、13 款样式与歌词/热键/快捷控制台说明、隐私段补 5–12 与任务栏歌词外部搜词及本机代理边界、手机遥控 13 样式、新增 `## v1.12.3 新功能与变更` 含配图、目录树新文件、已知限制、测试与体积——历史 `v1.12.2` 及以下发布段未改）、`CHANGELOG.md`（顶部新增 `## v1.12.3（2026-12-25）`，旧版本段 0 行删除）、`docs/roadmap.md`（顶部 v1.12.3 发布记录与 T-122/123/124 对照 `已完成`；`T-117` 仍 `待开发` 低优先、`T-118` 仍 `待评审`、`T-119` 仍 `阻塞`）、`docs/{distribution,v2-architecture,v2-handoff}.md`（版本 `1.12.3`、测试数 1148、精确体积、新文件地图与纯 C# / Node 测试入口说明）已同步，全文零 `@@` 令牌残留。
- 截图：重截 `docs/screenshots/installer.png`（角标 **`v1.12.3`**，离屏绘制未安装），已人工查看确认；新增 `docs/screenshots/styles-5-12-desktop.png`（桌面 GDI 2×4 实拍拼版）、`styles-5-12-browser.png`（真实 Edge 浏览器源 2×4 拼版）、`obs-ext-style5-sc-queue.png`（1920×1080 卡片居中/底部 SC/右上队列同屏示例）。
- 手册：`docs/manual/build_manual.py` 升 `VERSION = "1.12.3"`、`DATE_ISO = "2026-12-25"`，体积在生成时直接读定稿构建产物（`1518 KB` / `2251.5 KB`），`PAGE_VERSION = 15` 与 C# `OverlayState.PageVersion` 一致且审计校验相等（全文零写死 `v14`）；样式表扩为 13 款并新增 OBS 尺寸表与准星提醒、5–12 配色/歌词/逐字线性高亮与电平刷新边界、「单曲时长上限」整章小节（默认值、豁免矩阵含「点歌 local」、终检/预览分工、反馈与回滚、热更新续播）、「响度均衡」小节（菜单名、默认值、下首/重播生效、作用范围、动态压限非 LUFS 归一、双 audio/代理/跳转/预算、CABLE 保护）、手机遥控 13 样式与代点时长开关、升级续播说明、FAQ 新增 5 条、速查卡与隐私数据段。生成 `docs/直播点歌机使用说明_v1.12.3.docx`（**2,490,580 字节**）与 PDF（**2,175,190 字节**，Word COM `ExportAsFixedFormat`），`git rm` 旧 `v1.12.2` DOCX/PDF。PyMuPDF 审计：**44 页**，非末页填充率 **48.2%–99.6%**，末页 **27.2%**（独立「写在最后」页），**57 个 AST 标题全部存在、0 页底孤行标题**，全部必需关键词命中，`v14`/旧体积 `1334.5`/`2209.5`/`五种样式`/令牌占位零残留，封面与全部非封面页眉均为 `v1.12.3`；已人工查看全部缩略拼版确认排版干净。
- 离线文档包：用 `pwsh`（UTF-8 无 BOM 脚本在 Windows PowerShell 5.1 下会被按 GBK 误解析，故用 PowerShell 7 执行，未改脚本）运行 `docs/manual/build_release_docs.ps1 -Version 1.12.3`，生成 `MusicToppin-Docs-v1.12.3.zip` 共 **66 条目**：核验不含 `COLLAB.md`、不含旧 v1.12.2 手册，包含 v1.12.3 PDF/DOCX、最新 README/CHANGELOG（无令牌残留）/roadmap（含 T-122/123/124）与全部截图（含 3 张新配图与 v1.12.3 安装器图）。

### 6. 固定 4 资产、Release 计划与已知边界 / 未实测声明
- 固定 4 资产（本地精确字节与 SHA256，上传后须以 `gh api .../releases/latest` 核对 API `digest` 与 size 全部一致）：
  1. `MusicToppin-Setup.exe`：**2,305,536 字节**，SHA256 `1515F39B69F2933524003FFE3D3DC6E7EA4A0F9838245A687B719C030F71597B`
  2. `manual-v1.12.3.pdf`：**2,175,190 字节**，SHA256 `C76DC982ACC74952643D305466DE9A5CE785B69834F04964B5219275BEE67019`
  3. `manual-v1.12.3.docx`：**2,490,580 字节**，SHA256 `804C8D4B7D9D3961B1227A868F885F06FFDA2321397B16204074D4A67989DDEE`
  4. `MusicToppin-Docs-v1.12.3.zip`：**7,900,819 字节**，SHA256 `7D93593BA8C876C3D2CFE07F41BE3F254323221780056D72CD9A1619E3A8CC07`
- **已知边界与未实测声明（如实记录）**：
  - **响度均衡**：是动态压限平滑（threshold -18dB / ratio 4 + trim + 软限幅约 -1.4dBFS 上限 + 后置 MasterGain），不是逐曲 LUFS 精准归一；开启/关闭均下一首或重播起生效，只作用应用内 `WebView2Player` 音频。本机**未安装 VB-CABLE 虚拟声卡、未接 OBS 做实听电平与主播主观听感标定**（已在真实 WebView2 验证路由 `sinkId`、非零 PCM 信号、主音量后置与失败回退逻辑）；首次开启建议用户在监听/OBS 电平表确认响度档位。开启后经 127.0.0.1 同源代理多一跳转发，seek 依赖上游 Range 支持；登录态 QQ/网易 VIP 曲未做完整实听（公网验证均匿名只读小 Range）。旧 WebView2 不支持 `AudioContext.setSinkId` 时会自动回退原生原声并保留可用设备配置（原生设备也失效才回默认），后续歌直接走原声直至升级 WebView2 Runtime。
  - **时长上限**：普通在线关键词与在线优先 Auto 的本地兜底不在预览阶段不可逆删除（防候选 1 超长误杀本可播的候选 2），统一在起播前终检（轮到前暂占待播位；被拒后名额/冷却立即释放）。默认「点歌 local」按普通观众受限。若主播开启「本地测试/遥控/手动 BV」开关，手机代点超长歌可能在入队后被异步跳过（手机返回已入队，跳过原因在电脑/画面提示显示）。换模式重播的原生引用一致与自然播完连播已通过代码不变量复核与纯函数单测验证，未用真实账号跑完整首歌人工听音验收。
  - **样式与热键**：5–12 为内置固定配色（配色/透明度菜单不改其卡片底色，菜单项本身未置灰，已在向导弹窗气泡与手册明确说明）；快捷控制台缩略快选卡仍只放前 5 款（顶部标签显示当前全部 13 款选中名）。样式 9 高亮为句内线性近似非音节时间戳；桌面 6/10/12 电平柱随快照约 0.5s 步进刷新。热键循环会经过样式 3 自动开启「直播叠加层」，继续切到样式 4 后叠加层保持开启（手册已写明可手动关）。
  - **候选任务与发版未做项**：`T-117`（待开发低优先）、`T-118`（待评审）、`T-119`（阻塞）保持不动。为保护用户正在运行的实例（PID 1812396）与真实配置，本轮**未执行安装器 `/S` 静默安装或卸载测试**（安装器 `Version` 常量与版本自检逻辑未改业务路径）；离线 ZIP 须用 PowerShell 7 运行脚本（无 BOM UTF-8 在 PS 5.1 下中文误读为已知工具现象，仓库脚本未改）。

## v1.12.2 发布收口记录（2026-12-24，OpenCode）

### 1. 范围、提交与分支
- **发布内容**：**T-116 主播手机局域网扫码遥控点歌台**（默认关闭；同 Wi-Fi 扫码 H5 遥控台；主机链接全部权限 + 助播/受限链接仅队列与点歌；离线二维码；私有 IPv4 独立服务 4830–4839；写操作 POST+token+Origin/Host+限频；现有 `127.0.0.1` 叠加层与 DNS rebinding 防护不动）。
- **开发/返修提交**：Antigravity `780b19b`（服务端/安全/二维码核心 + 60 项测试）→ `67c3371`（设置窗/托盘/内嵌音频暂停）；OpenCode 独立 review 返修 `7c2dc97`（QR、慢连接、超时代次、暂停看门狗、H5、设置回滚等 + 回归测试，最终单测 976/0）。
- **改动文件**：新增 `src/MusicToppin/{QrCode,RemoteControlModels,RemoteControlServer,RemoteControlForm}.cs`、`tests/RemoteControlTests.cs`；修改 `src/MusicToppin/{TrayApp,Settings,WebView2Player,Json}.cs`、`run-tests.ps1`、`tests/TestMain.cs`；版本 `VersionInfo.cs` / `Installer.cs` / `MusicToppin.csproj` 升至 `1.12.2`；文档/手册/截图/离线文档包同步。`OverlayServer.cs` 零改动；零新增第三方 DLL/NuGet、零新增常驻 Timer；旧配置缺失新键安全读取为关闭。
- **发布分支**：`feat/t116`（含 T-116 功能 + review 返修）合入本地 `dev`；发布提交后 `main` 以 `--ff-only` 合入，`dev`/`main` 指向同一发布提交，附注 tag `v1.12.2` 打在 `main` 发布提交上（远端 `main`/`dev`/tag 经 `ls-remote` 核对一致）。

### 2. 三路独立 review、返修与增量复核
首轮三路独立 review（安全/网络、UI/线程/播放器、需求/集成回归）**均判需返修**；OpenCode 全部返修后，三路增量复核最终均判 **可发布**。
- **安全/网络（R-S）**：抓出阻断 **Q1 离线二维码格式信息坐标错误且覆盖暗模块，标准扫码器不可识别**；高 **S1 慢连接按单次 Read 重置超时可占满 16 并发槽（slowloris）**；中 **S2 超时/关闭/换 token 后延迟动作仍可能执行**、**S3 设置保存/启动失败/切换地址状态不一致**；低 S4 畸形 fragment 异常、S5 JSON 尾部垃圾/头边界/Content-Type 过宽、S6 H5 44px/确认默认取消/重绘后重复提交、S7 暂停失败仍报成功。返修：QR 按 ISO 重写格式位/保留暗模块 + PictureBox CenterImage + 卡片 resize 重绘；头/体阶段 3s 总时限；鉴权锁内记录 generation 与动作执行前比较（换 token 延迟请求体 401）；TryCallWithTimeout/TrayApp 改 TaskCompletionSource + guard.Cancelled + ServerGeneration + DeadlineUtc；Save 回读校验回滚；Json 尾部严格校验/Content-Type 仅 application/json(+charset=utf-8)/重复关键头 400；H5 busy 集合/确认框/44px；Pause/Resume 成功后才改标志并返回真实失败。
- **UI/线程/播放器（R-U）**：抓出高 **H1 最小尺寸二维码裁切/静区不足**、**H2 暂停中重播/无历史上一首不恢复**；中 M1 暂停失败/标志、M2 ManualResetEventSlim 超时释放竞态、M3 设置回滚、M4 H5 in-flight 重绘重复提交、M5 prev/next 空闲假成功/重播判定不一致；低 L1–L7（44px/安全区/静音/未知状态/连接徽章、旧 poll 覆盖、畸形 fragment、网卡回退 token/下拉不一致、CanReplay、AcceptLoop 代次、音量防抖）。另指出房管代点可能经 HandleDanmaku 触发指令——返修改为 **request-only 路径 `HandleDanmakuSongRequest`**，且 `RemoteValidation.IsForbiddenRequestQuery` 显式拒绝切歌/撤回/Spotify 指令并补测试，HTTP 层覆盖房管全部主机路由 403 零副作用。增量复核又抓出 **RewindAsync 未重置看门狗 `_lastPosition/_lastProgressUtc`**（播到 >20s 重播会被误判卡住自动切歌）→ `SeekAsync`/`RewindAsync` 同步重置基线。
- **需求/集成（R-Q）**：复核相同 QR 阻断、slowloris 高、暂停重播高、设置/地址/fragment/44px/URL 文案/暂停/音量/Content-Type 等问题；增量复核抓出 **自定义 `CanReplay` 收紧导致 B 站视频默认「走应用播放器」模式重播回归** → 改回 `_videoSong != null || (_player != null && _player.Current != null)` 与 replay 动作同判定。其余低残余（fragment catch 分支清 sessionStorage、鉴权 generation 纳入 `_tokenSync` 锁快照）已一并补修；`readToken`/`render` 401 后不重绘等 H5 回归已修复。
- **三路最终增量结论**：安全/网络 **可发布**、UI/线程/播放器 **可发布**、需求/集成 **可发布**（无阻断/高/中；低残余已补修）。
- **公开文案口径（用户拍板方案 2）**：窗口使用「助播 / 受限链接（同 Wi-Fi，仅队列与点歌）」/「复制受限链接」，并注明异地房管无法访问；底层协议角色仍为 `admin`/`host`，H5 徽章与队列标记保留「房管 / 房管遥控」；已写入 `docs/dev-spec-t116.md` 3.2。

### 3. 最终验证与构建
- `run-tests.ps1`：**976 项通过 / 0 失败**（隔离 `TEMP/TMP`）；新增 QR 暗模块/双副本格式码/hello 参考矩阵、慢头/慢体总时限、HTTP 读/写限流、房管全主机路由 403、延迟请求体换 token 竞态、重复关键头/JSON 尾检/Content-Type、重绑保留 token、超时迟到结果安全等回归。
- `build.ps1`：**0 错误 0 编译警告**；版本 `1.12.2`。产物：`MusicToppin.exe` **1,366,528 字节（1334.5 KB，FileVersion 1.12.2.0）**、`payload.zip` **2,071,631 字节（2023.1 KB）**、`MusicToppin-Setup.exe` **2,262,528 字节（2209.5 KB）**，SHA256 `E8883065500074C90728A51569F8CDFDF23D977D770C45AEEB1DFAFA62BB3E8E`。
- 独立实测：WinForms 离屏默认（756×619/客户端 740×580，QR 164px）/最小（680×580，QR 123px）布局与二维码；OpenCV 实际解码 host/受限二维码内容一致、静区 4 模块（16/12px）；Chrome 移动模拟 360px 视口无横向滚动、触控 `.sm` 44px、XSS 仅文本不执行、清空确认默认焦点「取消」、畸形 fragment 显示链接不完整并隐藏主页、房管受限页隐藏主机控制区；JS `node --check` 通过。**未在真实物理手机通过 Wi-Fi 实扫码**（开发环境无真机），已如实写入 `CHANGELOG.md`，建议用户安装后用同 Wi-Fi 手机实测。
- 运行环境：用户已安装实例 PID 218004 与真实注册表全程未动；未执行安装器/卸载器。

### 4. 文档、手册与离线文档包
- `README.md`、`CHANGELOG.md`、`docs/{distribution,v2-architecture,v2-handoff}.md` 更新至 `1.12.2`、976 项测试、1334.5 KB/2209.5 KB，新增 T-116 功能/默认值/安全边界/已知限制与目录树；`docs/roadmap.md` 更新为 T-116 已随 v1.12.2 发布并移出候选池；`docs/COLLAB.md` 更新。
- 截图：重截 `docs/screenshots/installer.png`（角标 `v1.12.2`）；新增 `docs/screenshots/remote-control-form.png`（默认尺寸深色窗体，真实运行回调/二维码）与 `docs/screenshots/remote-mobile.png`（Chrome 360×1320 移动模拟真实渲染，正常示例数据）；均人工看图。
- 手册：`docs/manual/build_manual.py` 升 `1.12.2`，新增第 05 章「手机局域网扫码遥控（同 Wi-Fi，v1.12.2 新增）」、两条设置/手机配图、FAQ 与速查卡；生成 `docs/直播点歌机使用说明_v1.12.2.docx`（**1,529,805 字节**）与 PDF（**1,655,084 字节**），`git rm` 旧 v1.12.1 DOCX/PDF。PyMuPDF 审计：**35 页**，非收尾页填充率 **59.2%–98.8%**，末页 27.2%（独立「写在最后」页），52 个 AST 标题全部存在、0 页底孤行标题，`1.12.2`/新体积/全部关键词齐全，占位符与 `2170.5KB`/`1188.5KB` 零残留；已人工查看缩略拼版确认 T-116 章节、FAQ 与末页排版。
- 离线文档包：`build_release_docs.ps1` 生成 `MusicToppin-Docs-v1.12.2.zip` 共 **63 条目**，核验不含 `COLLAB.md`、不含旧手册，包含 v1.12.2 PDF/DOCX、README/CHANGELOG/公开 docs（含更新后的 roadmap）与全部截图（含两张新配图）。

### 5. 固定 4 资产与 Release 记录
- Release：`https://github.com/EonloveL/D-music_toppin/releases/tag/v1.12.2`（Latest、非 draft、非 prerelease、target `main`），固定 4 资产；API `digest` 与本地 SHA256 全部一致：
  - `MusicToppin-Setup.exe`：2,262,528 字节，SHA256 `E8883065500074C90728A51569F8CDFDF23D977D770C45AEEB1DFAFA62BB3E8E`
  - `manual-v1.12.2.pdf`：1,655,084 字节，SHA256 `4351845267977E3717261CAE2B106AB13FB15D91F45A4CC72B62B6160FA458AE`
  - `manual-v1.12.2.docx`：1,529,805 字节，SHA256 `AAF3A75D488F6F0B0BE26FB00B6159FD52CA7CBAAE467FEED47E560C66841968`
  - `MusicToppin-Docs-v1.12.2.zip`：5,577,677 字节，SHA256 `0A91ED5193B2E51DF0EF195830E9896E268591B0445AAFCC1CDAF5B311A9DE44`
- 自动更新链路核对：`Updater.ParseGitHubManifest` 在 4 资产中只匹配名称含 `MusicToppin-Setup` 的 `.exe`，SHA256 取资产 API `digest`；`tag_name=v1.12.2` 可供 v1.12.1 客户端检测并校验升级。
- 已知限制 / 未实测项：手机端仅同一 Wi-Fi / 私有 IPv4，跨公网/异地房管/AP 隔离网络不可用；未在真实物理手机实扫（环境限制，需用户同 Wi-Fi 手机实测）；暂停/继续仅应用内音频（外部播放器/B 站视频不支持）；手机代点暂不支持 Spotify；`T-117`/`T-118` 仍候选，`T-119` 维持 `阻塞`。

## T-116 启动排期与交接（2026-12-24 用户拍板，当前有效）

### 排期与分工
- **用户拍板（2026-12-24，v1.12.1 发布后）**：现在启动 **T-116 主播手机局域网扫码遥控点歌台**，本批只做 T-116，不再与旧批次混合。
- **唯一需求与验收准绳**：[dev-spec-t116.md](dev-spec-t116.md)（PRD 风格，只规定需求、默认值、边界、安全模型与验收矩阵，不规定代码模板/方法签名）。开工前必须完整通读。
- **分支与基线**：`feat/t116`（从本地 `dev` v1.12.1 `2bd23c7` + 本需求文档提交拉出，已建好；不要用旧 `feat/next-batch`）。`dev`/`main` 当前均为 v1.12.1 发布提交 `2bd23c7`；T-116 代码只提交在 `feat/t116`。
- **开发分工**：
  - **Antigravity**：T-116 编码实现、离线单元测试、WinForms 窗口/二维码/回环 HTTP 与（条件允许）同局域网真实手机扫码自测；开始开发时把任务表 T-116 行状态改为 `开发中`，完成并自测通过后改 `待验证`，在交接备注写清提交、文件、验证命令/结果、实际菜单文案/端口范围/URL fragment 参数与 API 头名/动作清单、已知限制。
  - **OpenCode**：独立 code review（含安全/越权/并发/资源专项）、返修复核、README/CHANGELOG/图文手册/离线文档包、最终统一版本 bump 与 4 资产 Release。
- **版本与发布纪律**：开发期间代码版本号保持 **`1.12.1`** 不动（`VersionInfo.cs` / `Installer.cs` / `MusicToppin.csproj` 均不改）；**不得**打 tag、推 `main`、创建/修改 GitHub Release、生成新版手册；最终发版版本号（建议 `v1.12.2`，以用户拍板为准）与发布由 OpenCode 在 review 闭环后执行。
- **交接/边界**：`docs/COLLAB.md` 只更新自己负责的 T-116 区块；**不自行修改** `README.md` / `CHANGELOG.md` / 用户手册 / `docs/roadmap.md`。完成后等待 OpenCode 独立 review，未确认前不要标 `已完成`。

### T-116 开发交接备注（Antigravity → OpenCode）
- **分支与版本**：`feat/t116`（基线 `d3ba094`，源自 `dev` v1.12.1 `2bd23c7`）；代码版本号保持 **`1.12.1`** 未改，未推 `main`/`dev`、未打 tag、未发 Release、未改 `README.md`/`CHANGELOG.md`/手册/`docs/roadmap.md`。
- **提交与文件清单**：
  1. `780b19b` `feat(remote): T-116 局域网手机遥控服务端、鉴权安全与离线二维码核心` — `docs/COLLAB.md`, `src/MusicToppin/QrCode.cs`, `src/MusicToppin/RemoteControlModels.cs`, `src/MusicToppin/RemoteControlServer.cs`, `tests/RemoteControlTests.cs`, `tests/TestMain.cs`, `run-tests.ps1`
  2. 本提交 `feat(remote): T-116 手机遥控设置窗、托盘入口与内嵌音频暂停控制` — `docs/COLLAB.md`, `src/MusicToppin/RemoteControlModels.cs`（`LiveRoomId` 扩为 `long`）, `src/MusicToppin/WebView2Player.cs`（`PauseAsync`/`ResumeAsync`/`IsUserPaused` 及看门狗暂停保护）, `src/MusicToppin/Settings.cs`（`RemoteControlEnabled`/`RemoteControlConfirmed`/`RemoteControlBindIp`，默认全关、token 不落盘）, `src/MusicToppin/RemoteControlForm.cs`（新增非模态深浅主题窗口）, `src/MusicToppin/TrayApp.cs`（托盘入口、UI 线程快照/动作派发、首次安全确认弹窗）
- **实际菜单、端口、URL 与协议接口**：
  - 托盘菜单路径：**`播放控制 → 局域网手机遥控…`**；窗口标题：**`局域网手机遥控`**。
  - UI 文案调整（2026-12-24 用户拍板方案 2）：为避免误导异地房管以为可跨公网访问，设置窗口将原「房管链接」界面文案改为 **`助播 / 受限链接（同 Wi-Fi，仅队列与点歌）`**，并在安全提示注明「受限链接仅限同 Wi-Fi 助播/副设备使用（异地房管无法访问）」；底层协议角色仍保持 **`admin`** / **`host`**，队列标记仍为 `房管遥控` / `手机遥控`。
  - 默认端口范围：**`4830–4839`**（生产模式仅绑定 RFC1918 私有 IPv4，避开叠加层 `4681–4750` 与本地音频 `4760–4820`；`OverlayServer` 本机回环与 DNS rebinding 防护未动）。
  - 访问 URL 格式：**`http://<IP>:<端口>/#t=<token>`**（仅 fragment 传参，H5 读入 `sessionStorage`，不经查询串/cookie/磁盘/日志）。
  - API 鉴权请求头：**`X-MT-Token`**（192-bit CSPRNG base64url，恒定时间比较）。
  - 端点与角色：
    - `GET /`：内嵌自包含 H5（零外链、CSP + `Referrer-Policy: no-referrer` + `X-Frame-Options: DENY` + `nosniff` + `no-store`，无 CORS/cookie）
    - `GET /api/state`（`host` / `admin`）：白名单快照（不含 token/cookie/路径/直链/堆栈）
    - `POST /api/action/request`（`host` / `admin`）：沿用本地测试入队语义，Requester 为 `手机遥控` / `房管遥控`
    - `POST /api/action/queue/move`、`queue/promote`、`queue/remove`（`host` / `admin`）：基于稳定 item `id`，过期 `id` 返回 `409`
    - `POST /api/action/queue/clear`（仅 `host`，H5 二次确认）
    - `POST /api/action/playback/prev`、`next`、`replay`、`pause`、`resume`（仅 `host`；`pause`/`resume` 仅限应用内音频，B 站视频/外部 SMTC/无会话返回 `409`）
    - `POST /api/action/volume`、`style`、`hud`（仅 `host`）
- **自测与验证结果**：
  - `run-tests.ps1`：**通过 948 项，失败 0 项**（含 `tests/RemoteControlTests.cs` 全套离线安全与真实回环 TCP/HTTP 测试：192-bit token 与恒定时间比较、RFC1918 私有 IP 校验、Host/Origin/方法/415/413/431/400/深层嵌套 JSON、读 10/1s 与写 10/5s 与 5 次鉴权失败锁定 60s 限流、房管越权 403 零副作用、查询串/Cookie token 拒收 401、旧队列 `id` 竞态 409、`RotateTokens` 后旧 token 立即 401、H5 零外链/零 `innerHTML`/零 `localStorage`、`OverlayServer` 回环与非本机 Host 403 回归、`Stop()` 28ms 完成、连续启停 15 次无异常）。
  - `build.ps1`：**0 错误、0 编译警告**（版本 `1.12.1`）：`MusicToppin.exe` = **1310.5 KB**、`payload.zip` = **2017.5 KB**、`MusicToppin-Setup.exe` = **2204 KB**；零新增第三方依赖/DLL、零新增常驻 Timer。
  - WinForms 布局与二维码自检 harness（深色 `SetThemeMode(0)` / 浅色 `SetThemeMode(1)` × `740×560` / `680×530`）：**`fails=0`**；两张离线二维码白底黑码、4 模块静区、内容不同且无重叠裁切；底部安全提示在 `680×530` 最小宽度下 2 行完整显示（`prefH=34 <= h=40`）。截图曾保存至 `%TEMP%\t116_ui_check\remote_{dark|light}_{740x560|680x530}.png`（已人工检视深浅两版 680×530 截图，临时脚本已清理）。
- **已知限制与未实测项（如实记录）**：
  - **未在真实物理手机相机/浏览器通过 Wi-Fi 实扫验证**（当前开发环境无同局域网真实手机联调条件，留待 OpenCode / 用户真机验收）。
  - `pause`/`resume` 仅适用于应用内音频播放（点歌/默认歌单/本地曲库）；B 站视频（无论声音模式）与外部播放器（SMTC）及无会话时返回 `409`。
  - 仅限同一局域网私有 IPv4 访问，不支持跨公网直连（如需异地助播，建议后续独立评估 Tailscale `100.64.0.0/10` 虚拟局域网可选支持）。

## 最新批次排期与分工（2026-12-24 用户拍板，优先级最高）

> **历史留存提示**：本节为上一批攒发时的排期记录（`T-120/T-121/T-113/T-114` 已随 v1.12.1 发布）；其中「T-116 本批不做」已被上方 2026-12-24 后续拍板「T-116 启动排期与交接」取代。

> 本节为 **2026-12-24 用户最新拍板**，优先级高于下方 2026-12-23 旧规划区块中「未排期候选不主动开工」等旧说明。下方 2026-12-23 区块原文作为历史拍板记录保留，不覆盖他人记录。

### 批次范围与分工（请 Antigravity 开工前先看这里）
1. **下一批攒齐一起发（现在不发版）**：
   - **T-120** 视频播放逻辑与网络优化（`ccd88f8` 未添加 `/video` 源按需仅音频不预下载视频 + 360P/480P/720P 画质档位 + review 修复）：由 **OpenCode 正在进行三路独立 review / debug 收口**，Antigravity **不重做 T-120**。
   - **T-121** QQ 音乐：只登录 QQ 音乐时无平台前缀裸点歌优先走 QQ 音乐、解析与取流和 `qq 歌名` 一致。
   - **T-113** 自定义点歌口令与触发词别名（用户确认范围：**仅点歌口令**，不做切歌/撤回别名、不做自动回复）。
   - **T-114** 多歌单合并 / 随机播放（洗牌不短时间重复）/ 定时换歌单（惰性判定、不中断当前播放、默认关）。
2. **下下版本发版功能（本批严禁提前做）**：**T-116** 主播手机局域网扫码遥控点歌台。保持 `待开发` 排期记录，等下一批发布时再由用户/OpenCode 确认启动。
3. **开发分工（2026-12-24 用户指定）**：
   - **Antigravity**：负责 `T-121`、`T-113`、`T-114` 三项的编码实现、单测与自测；严格按 **`T-121` → `T-113` → `T-114`** 顺序，逐项独立 commit。
   - **OpenCode**：负责需求与验收文档（PRD）、三路独立 code review / debug 复核、文档与图文手册（PDF/DOCX）、离线文档包以及最终攒齐合并 `dev`/`main` 与发版。
4. **唯一需求与验收准绳**：下一批 Antigravity 三项任务的详细行为、默认值、边界与验收矩阵统一见 **[dev-spec-next-batch.md](dev-spec-next-batch.md)**（PRD 风格，不定方法签名与代码模板）。
5. **版本与发布纪律**：开发期间代码版本号一律保持 **`1.12.0`**（`VersionInfo.cs` / `Installer.cs` / `csproj` 均不改）；**不 bump 版本、不推 `main`、不打 tag、不发 Release、不出新版手册**。OpenCode 对 T-120 的 review 修复只提交本地 `dev`，暂不推远端。下一批全部 review 通过后由 OpenCode 统一 bump 版本并发布固定 4 资产 Release。

### 给 Antigravity 的当前行动指令
- 现在可基于本地 `dev`（或从其拉 `feat/next-batch` 分支）开始 **第 1 步 `T-121`**，把任务表中 `T-121` 状态从 `待开发` 改为 `开发中`；完成并自测后改 `待验证` 再做 `T-113`、`T-114`。
- 不要改 `T-120`（OpenCode 正在 review 该行与代码），不要碰 `T-116`（下下批）。

## v1.12.1 发布收口记录（2026-12-24，OpenCode）

### 1. 范围与分支合并
- 发布内容：**T-120** 视频按需缓存与画质档位（OpenCode 三路 review 返修）、**T-121** 仅登录 QQ 时裸点歌优先走 QQ、**T-113** 自定义点歌口令与别名、**T-114** 多歌单合并 / 随机洗牌 / 定时换歌单（Antigravity 开发 + OpenCode review 返修）。**T-116 手机扫码遥控点歌台仍为下下批 `待开发`，本批未做**。
- 多 worktree 隔离：`E:\t120wt`（`fix/t120-review`，修复链 `56ed403`→`c5aa872`→`32951d1`→`ccff5ea`）与 `E:\nbwt`（`fix/next-batch-review`，含 Antigravity `1e5d4ae`/`0be208c`/`0f86b63` 与 T-113/T-114 返修 `aeade2b`/`6e22430`）。四线合并提交 **`4ed2d5d4defbe9130628a6ebdd493cc78c02638e`**（`tests/TestMain.cs` 一处测试注册冲突已解），本地 `dev` ff-only 指向该合并提交。主工作区 `E:\D-music_toppin` 与用户运行实例全程未动。
- 版本 bump：`VersionInfo.cs` 三处 `1.12.1.0`/`1.12.1`、`installer/Installer.cs` `const Version = "1.12.1"`、`MusicToppin.csproj` `<Version>1.12.1</Version>`、`build_manual.py` `VERSION = "1.12.1"`；开发期文件中的 `1.12.0` 仅在发版定稿时统一替换。

### 2. 独立 review 与返修结论
- **T-120（R-A / R-B / R-C 三路独立 review）**：R-A 抓出 `A-H1/A-M1/A-M2` 等，返修链 `56ed403`→`c5aa872`→`32951d1`→`ccff5ea`，对 `32951d1` 含 `N-L1/N-L2` 增量判 **可发布**；R-B 抓出 `B-H1/B-M1/B-M3/B-M4/B-L6`，对 `ccff5ea` 判 **可发布**（783/0、完整构建 0 警告）；R-C 初审抓出 `C-M1`（旧 `/video` 页升级 Referer 兜底心跳）等，已实现并补真实回环 HTTP 单测；R-C2 增量复核因外部子代理配额中断未完成，其初审基线由 OpenCode 自测覆盖。最终修复口径：缓存项锁定显式 `Quality` 快照、前台流优先下载槽 + 块级合作取消、`ShouldPrefetchVideo()` 只看活跃 `/video` 客户端、`VideoAudio=1` 无活跃源回退应用播放器并锁定 `_videoFollowEffective`、心跳单调 `CompareExchange` + UTC 归一、`/video/stream` 迁限量专用线程 + `Dispose` 关 socket 总预算 1.5s、旧 `/video` 页 Referer 兼容、`VideoPage` `pageVersion` 自刷新（`PageVersion` 保持 14 不 bump）、流 URL `&qn=` 锁定会话画质、`OverlayState.videoQuality` 供 iframe 回退档位跟随。
- **T-121（R-D 独立 review）**：判 **可发布**，0 阻断/高/中；低项 `D-L1`/`D-L2` 已修，`D-L3` 保留现状。核对：仅 QQ 可用时 `Auto` 首选 QQ 且候选/取流与 `qq` 一致、失败才兜底网易/本地；不原地改写 `Source`/`DedupeKey`；`Auto+IsId` 绝不进 QQ songmid；`Preview`/平台标签/失败文案一致。
- **T-113（R-E 独立 review → 返修 `aeade2b`）**：R-E 首轮判 **需返修**：阻断 `E-B1`（最小尺寸布局）、高 `E-H1/E-H2/E-H3`、中 `E-M1/E-M2/E-M3`、低 `E-L1~E-L4`；OpenCode 全部修复并补测试（SC 与弹幕统一认当前口令且禁裸平台前缀、禁用词补撤回同义词 `取消/删歌/删除/撤销/remove/del` 与 `sp/spotify`、UI/校验禁止全部分隔符确保往返无损、`Validate` 严格拒重而 `FromPersisted` 保持容错、保存回读校验失败回滚、`OnSaveTry` 改返回 `bool`）。R-E 增量复核因外部配额中断未完成；OpenCode 独立 WinForms harness 实测深浅主题默认/最小尺寸均无重叠裁字、`|` 红字拒绝、`onSaveTry=false` 红字失败（43 PASS / 2 项仅 GDI 瞬时阈值，GC 后收敛）。
- **T-114（R-F 独立 review → 返修 `6e22430`）**：R-F 首轮判 **需返修**：阻断 `F-B1`（连续 3 首无版权即永久锁死）、高 `F-H1`（预告错误回退旧缓存 A1）/`F-H2`（共享冷却互踩）、中 `F-M1~F-M7`、低 `F-L1~F-L6`；OpenCode 全部修复并补测试（`Resolve==null` 试下一首不同候选、单轮最多 10 个不同候选、整轮全失败才暂停 5 分钟且 `IsDefaultPlaylistPaused` 到期自动解除、队列播完回默认歌单重置熔断、`PeekNext=null` 不再用旧歌单缓存兜底、每歌单独立 60s 冷却 + 在途加载合并、`MultiPlaylistInitialized` 防清空后旧 ID 复活、隐藏旧单歌单菜单统一经 `SaveMultiPlaylistToSettings`、仅选曲变化才失效预告并立即重锁刷新、`PlaylistManagerForm` 最小 740×604 动态布局与字体 Dispose、`SyncPlayMode` 双向同步、ID 前导零归一 + URI Host 严格校验）。R-F 增量复核因外部配额中断未完成；OpenCode 自检 harness 复核最小尺寸「清空列表」/复选框完整可见、`SyncPlayMode` 保存不覆盖、非法时间红字拒绝（GC 后 GDI 36<42、49<61 收敛）。
- **发版前视觉复查**：`PlaylistManagerForm` 改列宽后原生横向滚动条可能重新露出形成白带，已在 `FitColumns()` 后再次 `HideNativeScrollBars()` 并调整 `ReloadList()` 顺序；重跑 harness 截图确认白带消失，并取默认尺寸深浅两窗体截图用于手册/README。

### 3. 最终联合回归与构建
- 联合全量单测：`run-tests.ps1` **888 项通过 / 0 失败**（隔离 `TEMP/TMP`）。
- 最终完整构建（版本 `1.12.1`，隔离 `TEMP/TMP`，发版唯一一次定稿构建）：**0 错误、0 编译警告**。
  - `MusicToppin.exe`：**1,217,024 字节（1188.5 KB）**，FileVersion **`1.12.1.0`**
  - `payload.zip`：**2,031,642 字节（1984 KB）**
  - `MusicToppin-Setup.exe`：**2,222,592 字节（2170.5 KB）**，SHA256 `7A12937495B2722A72B95A54DCB03A26315BF4BE0AA65A01F0CBD15D955B4937`

### 4. 文档、手册与离线文档包
- 更新 `README.md`、`CHANGELOG.md`、`docs/{distribution,v2-architecture,v2-handoff}.md`：版本 `1.12.1`、测试数 888、精确体积、四项新功能/默认值/边界/已知限制、目录树与手册链接。
- 截图：重截 `docs/screenshots/installer.png`（角标 `v1.12.1`，只 `Show`+`PrintWindow` 未执行安装）；新增 `docs/screenshots/request-command-form.png`、`docs/screenshots/playlist-manager-form.png`（WinForms harness 默认尺寸真实渲染）。
- 手册：`build_manual.py` 升 `1.12.1`、日期 `2026-12-24`，新增自动选平台 QQ 优先说明、自定义点歌口令、多歌单/随机/定时换歌单、视频画质与按需省流、B 站视频排查 FAQ 与两张设置窗配图；生成 `docs/直播点歌机使用说明_v1.12.1.docx`（1,293,109 字节）与 PDF（1,524,301 字节），`git rm` 旧 `v1.12.0` 手册。PyMuPDF 审计：**32 页**，非收尾页填充率 **62.2%–98.8%**，末页 27.2%（独立「写在最后」页），AST 51 个标题全部存在，0 页底孤行标题，`1.12.1`/新体积/关键词齐全，无占位符与 `v13` 残留；已人工查看缩略拼版确认新章节与截图排版正常。
- 离线文档包：`build_release_docs.ps1` 生成 `build/release-docs/`：`MusicToppin-Docs-v1.12.1.zip` 共 60 条目，核验不含内部看板 `COLLAB.md`、不含旧手册，包含 v1.12.1 PDF/DOCX 手册、README、CHANGELOG、公开 docs 与全部截图（含两张新窗体配图）。

### 5. 固定 4 资产与发布
- 分支/标签：本地 `dev` 发布提交后 `main` `--ff-only` 合入，`dev` 与 `main` 指向同一提交；附注 tag `v1.12.1` 打在 `main` 发布提交上。远端 `main`/`dev`/`refs/tags/v1.12.1` 经 `ls-remote` 核对一致。
- Release：`https://github.com/EonloveL/D-music_toppin/releases/tag/v1.12.1`（Latest、非 draft、非 prerelease、target `main`），固定 4 资产，API `digest` 与本地 SHA256 逐一核对：
  - `MusicToppin-Setup.exe`：2,222,592 字节，SHA256 `7A12937495B2722A72B95A54DCB03A26315BF4BE0AA65A01F0CBD15D955B4937`
  - `manual-v1.12.1.pdf`：1,524,301 字节，SHA256 `2E341489BE6B61003B380B6A6912664D7DAC6D1BD8D10534F0C5A8CCF7C91043`
  - `manual-v1.12.1.docx`：1,293,109 字节，SHA256 `4D1567F31A99B6A175F2A3E0FD8589F211938943CC96E30D2916E1CDF6AC014B`
  - `MusicToppin-Docs-v1.12.1.zip`：4,975,851 字节，SHA256 `D68D107BF1BC2B384085B140DF9FA1A64CF7897F48D04B6A8221AF570D34023B`
- 自动更新链路核对：`Updater.ParseGitHubManifest` 在 4 个资产中只匹配名称含 `MusicToppin-Setup` 的 `.exe`，SHA256 取该资产 API `digest`；`tag_name=v1.12.1` 可被 v1.12.0 客户端检测并校验升级。
- 已知限制 / 范围外：多歌单仅支持网易云 / QQ 音乐在线歌单（默认歌单暂不直接轮播本地曲库）；定时换歌单为默认歌单切下一首时惰性判定（最小粒度分钟、零新增常驻 Timer）；自定义口令仅点歌触发词，不改变切歌 / 撤回 / 切歌 N；B 站非 faststart 视频起播偏慢、版权/站外播放限制可能回退官方 iframe；`T-116` 留待下下批；`T-117`/`T-118` 候选未排期，`T-119` 维持 `阻塞`。

## 需求池与下一批次排期（2026-12-23 用户拍板落盘，v1.11.9 之后）

> 总需求池、防重复清单与已否决理由见 [roadmap.md](roadmap.md)；下一批次 v1.12.0 的**详细需求与验收场景唯一来源**见 [dev-spec-v1.12.0.md](dev-spec-v1.12.0.md)（只规定需求、默认值、边界与验收，具体代码实现由开发方自行设计）。本节只新增规划区块，不改动下方 T-109～历史批次记录。
> 状态严格使用：`待评审 / 待开发 / 开发中 / 待验证 / 已完成 / 阻塞`。`待开发` 中除「下一批次（v1.12.0）」四项外均为未排期候选，未经用户挑选不主动开工；开发方完成单个子任务后改 `开发中` → 自测通过后改 `待验证` 并在此发起 review，评审/用户确认后再改 `已完成`。

### 用户拍板结论（2026-12-23）
1. 下一批次包含四项（先选组合 1 的 T-110/T-111/T-112，随后追加 T-115 黑胶封面一起发）：目标版本 **v1.12.0**（开发中途版本号保持 `1.11.9` 不动，全部 review 通过后发版前统一 bump）。严格按 **T-110 → T-111 → T-112 → T-115** 顺序开发，逐项独立 commit、单测与自测。
2. **本次开发分工（用户指定）**：**Antigravity 负责编码实现、单元测试、本地自测与进度更新；OpenCode 负责独立 code review、debug 返修与发版收口**（review 全部通过后统一更新 README/CHANGELOG/图文手册/截图，发布固定 4 资产并核对 API digest）。Antigravity 开工前请先通读 `docs/dev-spec-v1.12.0.md`（重点是第 1–2 章分工/红线、第 7–10 章测试交付、发版交接与不做的范围外清单）。
3. **抖音弹幕获取（T-119，原 F-10）往后搁置**：状态 `阻塞`（排期被用户暂缓），恢复必须由用户重新拍板。
4. **直接移除、不占任务表、不再提议**：
   - 原 **F-07 礼物/上舰自动点歌**：用户判断无意义，移除。
   - 原 **F-08 本场点歌统计与导出**：纯统计不影响后续点歌行为则无意义，移除纯统计展示/CSV 导出方案（未来只有明确的「数据反哺点歌行为」新机制且获用户认可才重新评审，不做报表/排行榜面板）。
   - 原 **F-12 B 站弹幕区机器人自动回执**与**公网观众网页点歌台**：高风险/高依赖，不立项（理由见 `roadmap.md` 第六节）。

### 规划任务表

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件（预估） | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-110 | `ListView` 深色滚动条视觉收口（原选项 #2） | 已完成 | Antigravity（开发）/ OpenCode（review） | 队列管理与直播点歌台列表滚动条深浅主题一致、无原生白色轨道；自绘选中底色/强调竖条/置顶色与原有单选、拖动排序、重载后选中保持逻辑零回归；滚轮/键盘/轨道翻页/滑块拖动位置同步；空列表/横向滚动条/高 DPI 正常；支持热换肤（完整标准见需求书第 3 章） | `UiScrollMath.cs`, `UiScrollList.cs`, `UiTheme.cs`, `QueueManagerForm.cs`, `LiveConsoleForm.cs`, `tests/UiScrollMathTests.cs`, `tests/TestMain.cs`, `run-tests.ps1` | `run-tests.ps1` 577/0 + `build.ps1` 通过 (`MusicToppin.exe` 1015.5 KB, `Setup` 2108.5 KB) | 已提交 `feat(ui): T-110 ListView 自绘深浅主题滚动条`；待 OpenCode review 实机截图与滚动交互复核 |
| T-111 | 禁歌黑名单 + 严格同曲防重开关（原 F-01） | 已完成 | Antigravity（开发）/ OpenCode（review） | 歌名/歌手关键字与平台精确 ID/BV 拉黑，管理窗增删/合并去重导入导出（UTF-8/GBK 不乱码）/清理待播；默认拦普通弹幕与 SC（SC 开关可调）、本地测试默认豁免（可开关检验规则）；拉黑当前曲不自动切歌；严格跨关键词防重默认关；本地测试拒绝时正确显示红字；观众画面拦截提示有节流；空配置与 v1.11.9 一致（完整场景见需求书第 4.9 节） | `SongBlacklist.cs`, `BlacklistForm.cs`, `ResolvedSong.cs`, `Netease.cs`, `QQMusic.cs`, `Bilibili.cs`, `SongResolvers.cs`, `RequestQueue.cs`, `Settings.cs`, `TrayApp.cs`, `tests/BlacklistTests.cs`, `tests/TestMain.cs`, `run-tests.ps1` | `run-tests.ps1` 600/0 + `build.ps1` 通过 (`MusicToppin.exe` 1037 KB, `Setup` 2119.5 KB) | 已提交 `feat(request): T-111 禁歌黑名单与严格同曲防重`；待 OpenCode review 复核 |
| T-112 | 本地音乐曲库点歌与在线无版权兜底（原 F-03） | 已完成 | Antigravity（开发）/ OpenCode（review） | 多目录后台扫描 MP3/FLAC/WAV/M4A 与索引持久化（扫描不触发 WebView2 加载、不锁用户文件）；`点歌 local/本地 歌名`（禁止裸 `local` 防聊天误触）与三档模式矩阵、显式平台默认不跨本地（可开关）；高置信匹配防《晴天》配《晴天娃娃》；有真实进度/时长与 seek 且不受 OBS 叠加层开关影响而断流；同名 `.lrc`（含 GBK）接入歌词且切歌清空；热更新恢复/历史重播一致（完整矩阵与场景见需求书第 5.5、5.11 节） | `LocalAudioTags.cs`, `LocalLibrary.cs`, `LocalAudioServer.cs`, `LocalLibraryForm.cs`, `Lyrics.cs`, `SongRequest.cs`, `RequestQueue.cs`, `QueuePersistence.cs`, `Settings.cs`, `ResolvedSong.cs`, `SongResolvers.cs`, `TrayApp.cs`, `tests/LocalLibraryTests.cs`, `tests/TestMain.cs`, `run-tests.ps1` | `run-tests.ps1` 652/0 + `build.ps1` 通过 (`MusicToppin.exe` 1069 KB, `Setup` 2131.5 KB) | 已提交 `feat(library): T-112 本地音乐曲库点歌与在线无版权兜底`；`Uninstall.cs` 已确认清理 `%LocalAppData%\MusicToppin`；待 OpenCode review 实机播放/seek 与管理窗截图复核 |
| T-113 | 自定义点歌口令与触发词别名（仅点歌口令） | 已完成 | Antigravity（开发）/ OpenCode（PRD/review/发版） | 支持额外 1–5 个点歌别名与可选替换主触发词（默认留空与 v1.12.0 完全一致）；严格分隔符/结构头匹配，最长口令优先，防「点歌姬」「点的」「DJ小姐姐」误触；`口令 qq/wy/local/id:/BV` 与原生点歌同解析并走相同权限/队列/黑名单/T-121 路由；别名不与保留平台前缀/切歌撤回冲突；持久化重启保留，既有 `SongRequest` 单测零修改通过（完整见 `dev-spec-next-batch.md` 第 4 章） | `SongRequest.cs`, `Settings.cs`, `RequestCommandForm.cs`, `TrayApp.cs`, `tests/RequestCommandTests.cs`, `tests/TestMain.cs` | `run-tests.ps1` 801/0 + `build.ps1` 0 警告通过 (`MusicToppin.exe` 1141.5 KB, `Setup` 2152.5 KB) | 已提交 `feat(request): T-113 自定义点歌口令与触发词别名`（`feat/next-batch`）；既有 `RequestTests` 零修改全过；OpenCode 独立 review（R-E）与返修 `aeade2b` 已闭环（增量复核配额中断由 OpenCode 独立 WinForms 布局实测覆盖），已随 **v1.12.1** 发布（2026-12-24） |
| T-114 | 多歌单合并 / 随机播放 / 定时换歌单 | 已完成 | Antigravity（开发）/ OpenCode（PRD/review/发版） | 默认歌单扩展为最多 10 个网易云/QQ 歌单混排列表（同平台 ID 去重、旧单歌单自动迁移、顺序模式默认下与 v1.12.0 一致）；顺序/洗牌随机（窗口 `min(20,池/2)` 且小池不连重、下一首预告锁定一致）；定时换歌单默认关、最多 4 时段惰性判定（含跨午夜规则、只在默认歌单选下一首时生效、绝不中断当前曲或抢占点歌队列）；点歌永远优先，默认歌单不被观众黑名单拦截；连续失败有熔断上限；**零新增常驻 Timer**（完整见 `dev-spec-next-batch.md` 第 5 章） | `PlaylistScheduler.cs`, `PlaylistManagerForm.cs`, `Settings.cs`, `TrayApp.cs`, `tests/PlaylistSchedulerTests.cs`, `tests/TestMain.cs`, `run-tests.ps1` | `run-tests.ps1` 841/0 + `build.ps1` 0 警告通过 (`MusicToppin.exe` 1165.5 KB, `Setup` 2162 KB) | 已提交 `feat(playlist): T-114 多歌单合并、随机洗牌与定时换歌单`（`feat/next-batch`）；OpenCode 独立 review（R-F）与返修 `6e22430` 已闭环（增量复核配额中断由 OpenCode 自检 harness 覆盖），已随 **v1.12.1** 发布（2026-12-24） |
| T-115 | 真实专辑封面与黑胶斜探构图（**仅黑胶卡片样式**，原 F-05 收敛版） | 已完成 | Antigravity（开发）/ OpenCode（review） | **只改黑胶卡片**（桌面与浏览器源）：方形封套在前不旋转、黑胶在后从斜上方探出约半张（像从封套取出）且露出盘面随播放旋转、暂停停转；方向支持自动（桌面随屏幕象限）与左上/右上/左下/右下手动（浏览器 auto 默认右上并支持 URL 参数覆盖）；防屏幕四角/四边裁切、窗口切换不跳动；文字在独立信息区不压图；快切歌不串封面且不阻塞起播；无封面/加载失败回退现有经典黑胶样式；透明无灰底残留、绿幕纯绿无残影；浏览器源优先保持 `440×240` 且歌词/SC/队列叠加不重叠、页面版本升级自动刷新（完整场景见需求书第 6.6 节） | `VinylCover.cs`, `VinylCoverBitmap.cs`, `ResolvedSong.cs`, `Netease.cs`, `QQMusic.cs`, `SmtcReader.cs`, `NowPlayingService.cs`, `Settings.cs`, `HudRenderer.cs`, `HudForm.cs`, `OverlayServer.cs`, `TrayApp.cs`, `tests/VinylCoverTests.cs`, `tests/TestMain.cs`, `run-tests.ps1` | `run-tests.ps1` 702/0 + `build.ps1` 通过 (`MusicToppin.exe` 1118.5 KB, `Setup` 2142.5 KB) | 已提交 `feat(vinyl): T-115 黑胶卡片专辑封面与斜探构图`；仅改 Style 4，浏览器源保持 `440×240`、`PageVersion` 13→14；待 OpenCode review 实机截图（桌面四方向/绿幕/透明 + 浏览器源 440×240 叠加组合）与手册发版收口 |
| T-116 | 主播手机局域网扫码遥控点歌台（原 F-06） | 已完成 | Antigravity（开发）/ OpenCode（PRD/review/发版） | 默认关闭；独立局域网服务只绑定私有 IPv4；主机/房管两种随机 token 链接（fragment 不外泄）；查看当前播放/队列/最近弹幕/直播状态、本地搜歌代点、队列上移/下移/置顶/移除（房管仅队列管理与点歌）、主机专属上一首/下一首/重播/暂停继续（仅应用内音频）/音量 0–100/5 种样式/桌面浮窗显隐；写操作强制 POST+token+Origin/Host 校验+限频；H5 自包含无外链并防 XSS；首次开启安全确认与防火墙提示；现有 127.0.0.1 只读叠加层与 DNS rebinding 防护不动（完整见 `docs/dev-spec-t116.md`） | `OverlayServer.cs`（保持本机只读服务不动）、独立遥控监听/安全逻辑、内嵌 H5、本地二维码生成、遥控设置窗（新增，名称可自定）、`TrayApp.cs`、`Settings.cs`、`run-tests.ps1`、`tests/` 新测试与 `tests/TestMain.cs` | `run-tests.ps1` 全量离线单测（token/Host/Origin/方法/大小/限流/角色/队列 id 竞态/回环 HTTP）+ `build.ps1` 0 警告 + WinForms 主题/最小尺寸/句柄自测 + 同局域网手机扫码实测（未实测需如实注明） | **2026-12-24 用户拍板启动**；基线 `dev` v1.12.1 `2bd23c7`，分支 `feat/t116`；详细需求与验收见 `docs/dev-spec-t116.md`；开发期间版本保持 `1.12.1`，不推 `main`/不打 tag/不发 Release/不改手册；开始开发时把本行状态改 `开发中`，自测完成改 `待验证` 并写交接备注；预计 1.5–2 天；OpenCode 三路独立 review（安全/网络、UI/线程/播放器、需求/集成）首轮均需返修，返修 `7c2dc97` 后三路增量复核均判 **可发布**（低残余已补修）；最终单测 976/0、构建 0 警告，已随 **v1.12.2** 发布（2026-12-24）；**2026-12-25 用户真机验收通过（功能正常）**（用户原话「T-116验收通过，功能正常」；自 v1.12.3 起手机端样式列表亦同步扩为 0–12 共 13 款）|
| T-117 | V3 宠物分层动作与战斗识别进阶（原 F-09） | 待开发 | 开发侧 | 阶段 A（0 新美术）：眨眼/抖耳/张嘴跟唱/歪头动作互斥状态机不冲突现有礼物/点歌动作；阶段 B（独立排期）：像素采样阵亡/大招识别不读内存不挂钩子，绿幕与性能达标 | `OverlayServer.cs`（OW 页面 JS/CSS 与 `/lyrics/state` 动作 nonce）、`KillDetector.cs`（阶段 B 参考） | 离屏浏览器截图/帧状态断言 + CPU/截图频率占用核查 | 未排期候选，低优先；阶段 A 预计 1–1.5 天，阶段 B 1.5–2 天（仅针对 OW UI 标定） |
| T-118 | 酷狗曲源（或咪咕第三曲源）取流可行性实测与接入评审（原 F-11） | 待评审 | 开发侧 → 评审侧 | 先用临时脚本实测匿名搜索与 tracker 取流成功率（免费/热门曲可播比例、有无 11 秒式试听截断或 403）；拿到实测数据后评审决定：可播率高才接入 `SongResolvers`，失效则记录结论关闭 | 调研脚本（临时目录，不进主程序）→ 若通过评审再改 `src/MusicToppin/Kugou.cs`（新增）、`SongResolvers.cs` | 接口实测报告（样本量 ≥100 首）+ 若接入则补解析/取流单测 | 未排期；先花约 0.5 天实测接口现状再决定是否投入开发，不盲目写签名 |
| T-119 | 抖音直播间弹幕点歌 / 双平台合流（原 F-10） | 阻塞 | 开发侧 | （搁置中，暂无开发验收）恢复条件：用户明确重启该需求 → 先做 0.5–1 天 spike 验证弹幕稳定性/登录要求 → 评审通过后再定验收标准 | 待定（路线①原生 WS+签名+protobuf；路线②WebView2 页面转发） | 待定（先做 spike 报告） | **用户 2026-12-23 决定往后搁置**；阻塞原因 = 用户排期暂缓 + 外部非公开签名/网页链路维护成本高；恢复前需用户重新拍板 |
| T-120 | 视频按需缓存与视频小窗画质档位 | 已完成 | 开发侧（开发）/ OpenCode（review） | 未添加活跃 /video 浏览器源且声音走应用播放器时仅播音频、不预下载视频（后来打开 /video 源时仍能出画面）；托盘「播放控制 → 视频小窗画质」支持 360P 省流 / 480P 标清 / 720P 高清（默认 720P，非法持久化值回落 64）；缓存按（BV、画质）区分且大小写不同 BV 文件名不碰撞、切画质/失败/淘汰不串文件；BV 弹幕点歌/手动 BV/历史回退/升级恢复与两种 VideoAudio 模式无回归；零新增常驻计时器、零新增第三方依赖 | `src/MusicToppin/{Bilibili,OverlayServer,Settings,TrayApp,VideoCache}.cs`, `tests/OverlayTests.cs` | `run-tests.ps1`（基线 737/0）+ 三路独立 code review + 增量复核 | 用户侧新提交 `ccd88f8` 已在本地 `dev`（基于 v1.12.0 `0c82fe1`）；OpenCode 三路独立 review（R-A/R-B 判 **可发布**；R-C 初审 C-M1 已修并有真实回环 HTTP 单测，R-C2 增量复核因外部配额中断由 OpenCode 单测/回环测试覆盖）+ 返修链 `56ed403`→`c5aa872`→`32951d1`→`ccff5ea`；已随 **v1.12.1** 发布（2026-12-24） |
| T-121 | QQ 音乐：只登录 QQ 时裸点歌优先走 QQ 并与 `qq` 一致 | 已完成 | Antigravity（开发）/ OpenCode（PRD/review/发版） | 「仅 QQ 可用」（QQ 有 `Available` 可用会话且网易 `!IsUsable`）时，`Source=Auto` 普通点歌第一优先走 QQ，搜索候选与取流逻辑与 `qq 歌名` 一致；QQ 失败才按 README 承诺兜底网易/本地；**不原地改写 `request.Source`/`DedupeKey`**；`Auto+IsId` 网易数字 id 绝不进 QQ songmid；`Preview` 平台顺序一致、显示真实平台标签；QQ 优先失败文案如实反映 QQ 不误导「网易游客身份」；显式 `wy/qq/local` 与本地三档矩阵零回归（完整见 `dev-spec-next-batch.md` 第 3 章） | `SongRequest.cs`, `SongResolvers.cs`, `TrayApp.cs`, `tests/ResolverTests.cs` | `run-tests.ps1` 752/0 + `build.ps1` 0 警告通过 (`MusicToppin.exe` 1133.5 KB, `Setup` 2149 KB) | 已提交 `feat(resolver): T-121 仅登录QQ音乐时裸点歌优先走QQ且不污染Auto请求`（`feat/next-batch`）；OpenCode 独立 review（R-D）判 **可发布**（0 阻断/高/中；D-L1/D-L2 已修、D-L3 保留现状），已随 **v1.12.1** 发布（2026-12-24） |
| T-122 | 自定义单曲时长上限（整曲拒播、SC/本地测试开关） | 已完成 | OpenCode（review/返修/手册/发版；基础提交 `e235fd3`） | 默认 0 不限制（预设 5/6/8/10/15 分钟、自定义 0 或 1–120 分钟、DPI 弹窗、父菜单回显）；口径为超过上限整首不播、自动跳下一条（非到时截断），正在播放不追溯；普通弹幕含「点歌 local」按普通观众受限，SC/本地测试/手机遥控代点/手动 BV 默认豁免各由开关控制，默认歌单永远豁免；精确 ID/BV/确定性本地预览提前剔除，普通关键词与在线优先本地兜底留起播前终检；被拒释放冷却与名额（不误清新记录）、清 SC 横幅、全 13 样式可见 toast，不计黑名单/历史/投票/默认歌单熔断；历史两阶段只读预选+引用校验提交不卡死不丢项、手动 BV 拒绝续播不空场；热更新旧快照兼容、当前续播一次性豁免起播后消费 | `SongDurationLimit.cs`, `LocalAudioDuration.cs`（新）, `SongResolvers.cs`, `Bilibili.cs`, `RequestQueue.cs`, `QueuePersistence.cs`, `Settings.cs`, `TrayApp.cs`, `run-tests.ps1`, `tests/DurationLimitTests.cs`, `tests/QueuePersistenceTests.cs` | 最终 `run-tests.ps1` 1148/0（纯 C# 离线、无 Node 自包含同过）+ `build.ps1` 0 警告 + 单元矩阵/四格式文件头与 RF64 ds64/只打 `/view` 离线钩子单测 | 无单独 PRD 编号，统一分配 T-122 对应提交 `e235fd3`；语义按用户既有弹窗文案拍板方案 A 整曲预审拒播；返修提交 `1d1a9a0`→`fa1c1e8`→`c5ec026`→`2e57e1e`；三路 review R-C 最终判「可发布」，随 **v1.12.3** 发布（2026-12-25） |
| T-123 | 应用内播放器响度均衡（动态压限平滑音量） | 已完成 | OpenCode（review/返修/手册/发版；基础提交 `8a2f2f3`） | `播放控制 → 响度均衡（动态压限平滑音量）` 默认关、注册表回读失败回滚；定位为动态压限（非逐曲 LUFS 归一），开关均下一首/重播起生效且只作用应用内播放器音频；双 `<audio>` 隔离（原生 a 永不 createMediaElementSource）杜绝开关后跨源 CORS 静音；同源代理手动逐跳 302 补 Referer/Range、首字节预算 4.5s、Range 后缀/416/非 2xx close 分帧、慢头总时限与并发上限、Dispose 主动回收；setSink 按真实出口 Promise 与 token 校验，均衡 ctx sink 失败回退原生原声且不清用户已选 CABLE 配置；重播同模式 seek 复用缓冲、换模式刷新 URL 字符串保持引用且有原子 token 守卫 | `WebView2Player.cs`, `PlayerAudioPage.cs`（新）, `PlayerPageServer.cs`, `Settings.cs`, `TrayApp.cs`, `tests/AudioNormalizeTests.cs`, `tests/player-js-harness.js`（新）, `tests/run-player-js-tests.ps1`（新） | 最终 `run-tests.ps1` 1148/0 + `tests/run-player-js-tests.ps1` PASSED + `build.ps1` 0 警告 + 隔离 UDF 真实 WebView2（AnalyserNode PCM RMS≈0.506、sinkId 精确匹配、6 轮切换无串流）+ 匿名公网 mirrorhw 5/5 403→5/5 206 | 对应提交 `8a2f2f3`；返修链同上至 `2e57e1e`；音频审查 R-B 首轮抓出 1 阻断（跨源 CORS 静音）1 高（302 丢 Referer）等并逐轮复核，最终对 `2e57e1e` 判「可发布」（0/0/0/0）；随 **v1.12.3** 发布（2026-12-25） |
| T-124 | 8 款新播放器样式（编号 5–12，桌面与浏览器源） | 已完成 | OpenCode（review/返修/手册/发版；基础提交 `587cd7c`） | 新增 5 液态玻璃封面卡 / 6 灵动岛音浪胶囊 / 7 极简电影字幕 / 8 日系杂志侧标 / 9 逐字流光歌词 / 10 无框 LED 点阵灯牌 / 11 经典 GameBoy LCD / 12 Hi-Fi 荧光管功放屏，共 13 款（0–12）；热键循环 0–12、手机遥控样式 0–12、重启恢复不回退样式 0；内置固定配色与桌面歌词边界清晰、绿幕有底框卡片不透明、透明 alpha=0；浏览器源尊重歌词开关、`playedCount` 编号正确、Toast 全样式可见且小源与 SC 避让；GDI 句柄/字体缓存无泄漏、扩展样式不启动换歌动画 Timer；样式 3 仍为唯一 BrowserOnly，样式 0–4 不污染 | `HudStyleInfo.cs`, `HudForm.cs`, `HudStylesRenderer.cs`, `OverlayServer.cs`, `TrayApp.cs`, `QuickControlPanel.cs`, `WizardForm.cs`, `tests/HudStylesTests.cs`, `tests/VinylCoverTests.cs` | 最终 `run-tests.ps1` 1148/0 + `build.ps1` 0 警告 + 真实 Edge CDP（0–12 免刷新互斥、NO.23/STAGE 23、歌词开关、全 13 toast 与 SC+toast 组合两两 0 重叠、0 JS 异常）+ GDI 离屏拼版与绿幕像素自检 | 对应提交 `587cd7c`；PageVersion 升至 15 三处同步（v14→v15 单次自动刷新）；样式审查 R-A 复核 `fa1c1e8` 判「可发布」且其后样式文件零改动，随 **v1.12.3** 发布（2026-12-25） |
| T-125 | 视频点播（BV）独立音量与最高 200% 软件增益 | 已完成 | Antigravity（基础提交 `cf2e4e4`）/ OpenCode（review 返修、实测与发版；返修提交 `3427c2b`） | 托盘「播放控制 → 视频点播音量」支持跟随点歌音量（默认 -1）/0/40–100/120–200%/自由调节 0–200%，仅作用 BV 不污染音乐音量；跟随视频缺省保持小窗 100%；>100% Web Audio 软限幅增益（规范 [-1,1] 曲线域、T=0.75/C=0.95/2x、trim=1.6）；播放中跨阈值调音量防抖换路保进度/暂停态，降回 ≤100% 旁路 lim 回直连；双 `<audio>` 隔离零回归；/video AudioContext 未 running 不绑定保持原生音量；弹窗未改值关闭不写死跟随 | `VideoVolumePolicy.cs`, `VolumeDialog.cs`, `PlayerAudioPage.cs`, `WebView2Player.cs`, `OverlayServer.cs`, `Settings.cs`, `TrayApp.cs`, `tests/VideoVolumeTests.cs` | `run-tests.ps1` 1338/0 + `build.ps1` 0 警告 + `run-player-js-tests.ps1` PASS + Node 路由仿真 + 真实 WebView2 PCM（160% RMS=0.39584、进度连续、暂停态保持、响度 RMS=0.521） | 第 1 路首轮抓出 P1-H1/M5/L1/L2/L3（及 OpenCode 补修 WaveShaper 曲线域）；均已在 `3427c2b` 修复并实测；第 1 路增量复核因外部子代理配额中断（OpenCode 自检+harness 兜底）；随 **v1.12.4** 发布（2026-12-25） |
| T-126 | 默认歌单时间指数权重随机播放模式 | 已完成 | Antigravity（基础提交 `0637521`）/ OpenCode（review 返修、发版；返修提交 `3427c2b`） | 新增第三档「时间权重随机（越久越易抽中）」；全新安装默认该项，老用户升级保留原模式（已有 0/1/2 原样，缺键默认顺序兼容；`MultiPlaylistConfig` 构造默认顺序）；权重 `exp(-1800/max(|Δt|,1s))` log-sum-exp 归一稳定；`RecordLastPlayed` 仅真实起播成功后记录（`ConsumeNext` 失败/被抢占不污染）；历史回播/重播刷新；`ClearAllTracks` 保留衰减记忆；`playlist-last-played.tsv` 原子替换（≤1000）；预告锁定与 exclude 排除零回归；三处模式同步 | `PlaylistScheduler.cs`, `PlaylistManagerForm.cs`, `Settings.cs`, `TrayApp.cs`, `tests/PlaylistSchedulerTests.cs` | `run-tests.ps1` 1338/0（含默认模式迁移矩阵/ConsumeNext 不写 LastPlayed/刷新保留记忆/往返）+ `build.ps1` 0 警告 | 第 1 路 P1-M1/M4/L4 返修；老用户升级不改变既有行为（向后兼容）；随 **v1.12.4** 发布（2026-12-25） |
| T-127 | 下播感谢液态玻璃叠层、停接新单与手机遥控轮播切换/防误触下播控制 | 已完成 | Antigravity（基础提交 `3c885dc`）/ OpenCode（review 补审返修、发版；返修提交 `3427c2b`） | 托盘「播放控制 → 下播感谢模式（停接新单）」与「样式 → 下播感谢模式设置…」；停接弹幕/SC/本地测试/手机遥控新单，当前曲与待播继续播完，队列播完不续默认歌单；OBS 1920×1080 液态玻璃叠层（3D 弹幕墙 24 条/主标题 ≤80/正文 ≤320 换行/当前播放/队列/可选背景图 ≤20MB 仅本机 `/outro-bg` 校验 Host）；全文本 `textContent` 防 XSS；下播开启状态不落盘重启恢复直播；退出不依赖背景图校验、代理对截断安全；手机主机新增三档轮播切换与防误触下播控制（折叠+勾选+长按 1.5s+二次确认；HostOnly 403、confirm 强制、下播代点拒绝）；PageVersion 15→17 | `OutroPolicy.cs`, `OutroSettingsForm.cs`, `OverlayServer.cs`, `RemoteControlModels.cs`, `RemoteControlServer.cs`, `Settings.cs`, `TrayApp.cs`, `tests/OutroModeTests.cs`, `tests/RemoteControlTests.cs` | `run-tests.ps1` 1338/0 + `build.ps1` 0 警告 + 真实 Edge CDP（叠层显隐、/outro-bg 200/403、XSS 纯文本、稳定轮询、零 JS 异常）+ 离屏窗体截图 | 原 R2 因外部配额中断，OpenCode 独立完成安全/生命周期审查并修复：退出下播卡死、下播后默认歌单续播、SC 横幅动态刷新、叠层 z-index 盖 toast、代理对截断；真实 Edge/截图目检通过；随 **v1.12.4** 发布（2026-12-25） |
| T-128 | 点歌历史追溯与一键拉进/移出播放黑名单 | 已完成 | Antigravity（基础提交 `51f655d`）/ OpenCode（review 补审返修、发版；返修提交 `3427c2b`） | 新增「弹幕点歌 → 点歌历史追溯（快捷拉黑）…」：入队即记录（≤300 条，含入队后未播成/被跳过；不含未命中口令聊天与默认歌单），预览/解析后回填真实歌名/歌手/平台/精确 ID 或 BV；多关键词筛选、仅看已拉黑、双击/右键切换；一键拉进优先精确 ID/BV（保大小写、本地不误判 QQ）否则歌名关键字，不切断当前播放；移出命中宽规则先弹清单确认（默认取消）；清空历史确认且不影响黑名单；`request-history.tsv` 原子替换防损坏清空 | `RequestHistory.cs`, `RequestHistoryForm.cs`, `TrayApp.cs`, `RequestQueue.cs`, `run-tests.ps1`, `tests/RequestHistoryTests.cs` | `run-tests.ps1` 1338/0（含占位回填/原子覆盖无临时残留/宽规则移除/平台映射）+ `build.ps1` 0 警告 + 离屏窗体截图 | 原 R3 因配额中断，OpenCode 补审发现原实现仅起播后记录导致未播成无法追溯拉黑，改入队即记+元数据回填并原子保存；随 **v1.12.4** 发布（2026-12-25） |
| T-129 | SC 自动插队与本场付费礼物/上舰下一次点歌插队 | 已完成 | Antigravity（基础提交 `28743d3`）/ OpenCode（review 返修、实测与发版；返修提交 `3427c2b`） | 所有 SC 点歌自动进入 SC 插队层（同级 FIFO，不打断当前曲），「置顶」仅保留 📌 不再提前；⚡/📌 在 Overlay/托盘/QueueManager/LiveConsole/Remote H5 区分；`updateSuperChat` 动态签名刷新；送礼插队默认开但仅金币付费礼物/上舰计（`IsPaidGift` 过滤银瓜子/0 价/无价格 V2），每人每场 1 次不叠加，不豁免任何配额/规则；入队消耗标记 UsedGiftPriority+场次 epoch，未播成（解析/黑名单/时长/文件/离开/异常/抢占/手动移除/清空/撤回等）幂等退还；`LiveEnded` 1→0/断开/换房/关开关清空并推进 epoch；热更新快照 11 段保留 tier/pin/送礼退款标记且旧格式兼容 | `GiftPriorityTracker.cs`, `Danmaku.cs`, `RequestQueue.cs`, `QueuePersistence.cs`, `QueueListSnapshot.cs`, `TrayApp.cs`, `OverlayServer.cs`, `QueueManagerForm.cs`, `LiveConsoleForm.cs`, `RemoteControlModels.cs`, `RemoteControlServer.cs`, `Settings.cs`, `tests/GiftPriorityTests.cs`, `tests/QueuePersistenceTests.cs` | `run-tests.ps1` 1338/0（送礼付费过滤/epoch 退款/层级 FIFO/⚡📌/11 段快照往返/旧格式兼容）+ `build.ps1` 0 警告 + Edge（SC 横幅 ⚡/📌 vs 队列）+ 真实 Edge 叠层零 JS 异常 | 第 1 路抓出 P1-H2/M2/M3/M6/L4 等并返修；下播重开/关开关/迟到返还场次隔离已验；随 **v1.12.4** 发布（2026-12-25） |
| T-130 | 下播本地循环视频背景与 `/outro-bg` Range 流式分发 | 已完成 | Antigravity（基础提交 `dd570da`）/ OpenCode（review 协调、逐条返修、实测与发版；返修提交 `96dc79b`、`2965166`） | 下播设置支持视频 MP4/M4V/WebM/MOV ≤300MB 与图片 ≤20MB；视频 `muted loop playsinline` 静音原生循环；非下播不预载、退出/切图/清空立即 pause+移除 src 卸载；`/outro-bg` 磁盘流式 Range（单区间 206/Content-Range/HEAD 无正文/越界与 -0 为 416，多区间与重复头忽略回 200、start>end 回 200、拒 +、MIME 去 CRLF）；与 `/video/stream` 共用 16 并发 worker 且共享打开不锁文件；Host 白名单与非 GET/HEAD 限制；编码失败自动回落渐变并经 `/outro-video-error` 去重上报+桌面轻提示；`outroBgNonce` 全分支单调递增且清空走直清分支零多余 404 | `OutroPolicy.cs`, `OverlayServer.cs`, `TrayApp.cs`, `OutroSettingsForm.cs`, `Settings.cs`, `tests/OutroModeTests.cs`, `tests/OverlayTests.cs` | 最终 `run-tests.ps1` 1363/0（无 Node PATH 独立运行 1363/0）+ `build.ps1` 0 警告 + 真实 Edge CDP 视频连续播放/循环/退出卸载/清零零 404 + 真实回环 socket Range 原始字节精确与并发不锁文件（R-A、R-B 原审查员均判「可发布」） | 首轮 R-B 提 RB-M1/RB-L1~L5，R-A 提视频每拍重载卡死与退出泄漏等，已全部返修并由原审查员窄复核通过；推荐 H.264 MP4 / VP9 WebM 放本地磁盘，编码以浏览器内核支持为准；随 **v1.12.5** 发布（2026-12-26） |
| T-131 | 下播 5 套可切换 UI 风格与手机遥控切换 | 已完成 | Antigravity（基础提交 `6295686`）/ OpenCode（review 协调、逐条返修、实测与发版；返修提交 `96dc79b`、`2965166`） | 5 套风格 0 苹果液态玻璃（默认）/1 复古影院剧场/2 深夜黑胶电台/3 全画幅留白/4 日系明信片 / 拍立得，与普通样式 0–12 互斥；桌面下拉保存生效、手机 `/api/action/outro/style` 即点即切并同步下拉（HostOnly，受限 403 零副作用，严格整数 0–4）；`OutroStyle` 注册表默认 0 兼容老用户、下播状态不落盘；H5 按钮全称一致 `min-height:44px` 自适应高度、360px 无横向溢出、busy 防连点、Admin 隐藏、卡片位于队列上方；开启确认弹窗显示当前风格名；长文案 compact + 标题整行 line-clamp + 正文整行高度、队列与弹幕按高度整行容纳不半行裁切、徽标缓存计数 ≤24；`PageVersion` 20 四处同步 | `OverlayServer.cs`, `OutroPolicy.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `RemoteControlModels.cs`, `TrayApp.cs`, `Settings.cs`, `tests/OutroModeTests.cs`, `tests/RemoteControlTests.cs`, `tests/HudStylesTests.cs` | 最终 `run-tests.ps1` 1363/0 + `build.ps1` 0 警告 + 真实 Edge CDP 40/50 组布局矩阵与 26 组队列矩阵零重叠零越界零半行切字、H5 360px 实测、离屏 WinForms 跨 DPI 无重叠零漂移（R-A、R-C 原审查员均判「可发布」） | 首轮 R-A 提 1B/2H/4M/4L、R-C 提 2M/4L，已全部返修并复核定稿 `2965166` 三路均「可发布」；5 风格推荐 OBS 全幅源 1920×1080（1280×720 已适配）；随 **v1.12.5** 发布（2026-12-26） |
| T-132 | 点歌数据统计看板与一键复制 AI 年度报告提示词 | 已完成 | Antigravity（基础提交 `e205c71`）/ OpenCode（review 协调、逐条返修、实测与发版；返修提交 `422f4e2`、终稿 `8533f06`） | 托盘「弹幕点歌 → 点歌数据统计与 AI 报告…」与历史窗「统计 / AI 报告…」互开单例；今日/近 7 天/近 30 天/本年度（默认）/全部记录 5 档范围（前四档排除未来日期）+ 可选房间名；4 KPI 与年度榜单/AI 提示词/纯文本摘要三 Tab；一键复制提示词、复制摘要、导出 `.md`（UTF-8 无 BOM）与 `.csv`（UTF-8 BOM `EF BB BF` + 公式中和保留纯负数与 `- 文本`）；剪贴板锁定 <150ms 友好失败；跨线程 `Reload` 守卫与幂等 DPI 布局（最小宽 760 无重叠无裁切） | `RequestStatsForm.cs`, `RequestStats.cs`, `RequestHistoryForm.cs`, `TrayApp.cs`, `tests/RequestStatsTests.cs` | 最终 `run-tests.ps1` 1445/0（无 Node PATH 独立运行 1445/0）+ JS 测试 PASS + `build.ps1` 0 警告 + 离屏 WinForms 跨 DPI/最小尺寸 16 组零重叠 + 剪贴板 300 次句柄零泄漏（R-C 原审查员对 `422f4e2` 与 `8533f06` 均判「可发布」） | 首轮 R-C 提 0B/1H/5M/6L（Scale 二次缩放重叠、预起播误计、UI 卡写盘等），R-B 提提示词 UID/注入/CSV 安全项，已全部返修并终稿确认；随 **v1.12.6** 发布（2026-12-26） |
| T-133 | 年度点歌长期统计日志与 BV 标题/UID/直播场次/CSV 升级 | 已完成 | Antigravity（基础提交 `f2ad879`）/ OpenCode（review 协调、逐条返修、实测与发版；返修提交 `422f4e2`、终稿 `8533f06`） | 独立 `%LOCALAPPDATA%\MusicToppin\request-stats-log.tsv`（≤50,000 条 UTF-8 TSV，独立于 300 条入队历史，卸载随数据目录清理）；原子 `File.Replace`/`Move`（`MoveFileEx` 有界重试回退）+ 同内容去写 + 后台单飞 1.5s 合并落盘 + 退出同步兜底；仅 `FileNotFound` 种子导入过滤占位记录，0 字节/撕裂/独占锁绝不覆盖原盘；无 BOM 固定 UTF-8、孤立代理可逆转义、深拷贝快照；按成功起播计入（失败/重播当前/历史回退/本地测试不计）；观众按 UID 锚定合并（观众榜只列 `Uid>0`，外发提示词去完整 UID），无 UID 误差诚实披露；场次 `LiveStatus=1` 建立/非 1 清理、单调秒戳防同秒碰撞、重连保场；场均分子只含场次记录、BV/手动可重叠注明、BV 占位标题可替换 | `RequestStatsLog.cs`, `RequestStats.cs`, `TrayApp.cs`, `Danmaku.cs`, `OverlayServer.cs`, `tests/RequestStatsTests.cs` | 最终 `run-tests.ps1` 1445/0 + 8 线程并发种子零重复/孤立代理往返/损坏拒载/12 子进程退出强杀零撕裂 + 后台落盘与退出并发压测无丢失（R-B、R-C 原审查员对 `422f4e2` 与 `8533f06` 均判「可发布」） | 首轮 R-B 提 1B/3H/6M/9L（File.Copy 非原子覆盖毁日志、GBK 回退乱码、口径混杂、注入与超长等），已全部返修并经原审查员三轮窄复核判可发布；随 **v1.12.6** 发布（2026-12-26） |
| T-134 | 复古影院幕布开合动画与第 6 套下播风格框架 | 已完成 | Antigravity（基础提交 `84c160d`）/ OpenCode（review 协调、逐条返修、实测与发版；返修提交 `422f4e2`、终稿 `8533f06`） | 风格 1 幕布 1.6s 平滑开合（中途反向平滑回落、切走/退出即停、闭合切回无闪帧）；桌面设置窗选风格 1 显示「合上幕布 / 拉开幕布」立即生效（非下播提示预设），手机「影院幕布」行 44px 按钮调 HostOnly `/api/action/outro/curtain`（严格布尔 `closed`、受限 403、非风格 1 隐藏）；幕布默认拉开、仅内存不落盘、退出下播自动复位；闭合时文案 z-index 5 与顶底栏 z-index 6 在幕布上方不被遮挡；`OutroStyle` 扩至 0–5、手机 `/api/action/outro/style` 严格 0–5，`PageVersion` 升至 25 | `OverlayServer.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `RemoteControlModels.cs`, `OutroPolicy.cs`, `TrayApp.cs`, `tests/OutroModeTests.cs`, `tests/RemoteControlTests.cs` | 最终 `run-tests.ps1` 1445/0 + 真实 Edge CDP 幕布过渡/反向/roundtrip/首帧即闭合与文案层级实测 + H5 360px 幕布行 44px 无溢出 + `/outro/curtain` HostOnly/严格参数矩阵（R-A、R-C 原审查员判「可发布」） | 首轮 R-A 提闭合幕布 121px 黑缝与流苏交叉，已改为闭合层纯绒褶铺满并复核通过；幕布状态不落盘重启回拉开；随 **v1.12.6** 发布（2026-12-26） |
| T-135 | 写实下播美术打包、附魔留音匣播放器与风格 5 美术定稿 | 已完成 | Antigravity（基础提交 `de0ddc4`、`c5b7b39`、`5f6b5ed`）/ OpenCode（review 协调、逐条返修、实测与发版；返修提交 `422f4e2`、终稿 `8533f06`） | 6 张写实美术进 `assets/outro` 随安装包分发（`payload.zip` 含全部 6 图），`/assets/outro` 磁盘流式分发带 Host 白名单、首尾空白拒绝、`AssetCache` 忽略大小写 + 512 软上限、冷读魔数完整性校验防半截缓存与 `nosniff`；风格 5 `中古奇幻 · 冬日壁炉`（`OutroStyle=5`，默认仍 0）：近景红砖石墙烟囱与红砖壁炉前景、火漆羊皮卷弹幕（等比 `551:860`、火漆圆章正圆、文字在安全区）、牌匾、附魔留音匣（唱片/徽章、歌名歌手歌词进度、`HH:MM` 补零）与吟游诗人点歌册（前 4 首无序号）、火星光尘仅在风格 5 可见时运行；三类弹幕透明 border 消半行露字、自定义背景对比度增强、720p 无孤字 | `OverlayServer.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `build.ps1`, `assets/outro/*`, `tests/OutroModeTests.cs`, `tests/OverlayTests.cs` | 最终 `run-tests.ps1` 1445/0 + `build.ps1` 0 警告（payload 含 6 图）+ 真实 Edge 56 矩阵 + 50 扩展组全过（0 重叠/0 露字/0 越界/0 JS 异常、火漆圆章 `w/h≈1.03`、风格 0/1 自定义背景对比度达标）+ `/assets/outro` HTTP 53/53（R-A、R-B 原审查员判「可发布」） | 首轮 R-A 提羊皮纸拉伸/弹幕露半行/亮背景对比度 1.26/720p 孤字、R-B 提 AssetCache 大小写炸弹/冷读半截/空 Host 等，已全部返修并复核通过；随 **v1.12.6** 发布（2026-12-26） |
| T-136 | 液态玻璃封面卡真液态折射与色散高光边框 | 已完成 | Antigravity（基础提交 `d0d47af`）/ OpenCode（三路 review 协调、逐条返修、实测与发版；返修 `ff1accf`、打磨终稿 `04dde51`） | 浏览器源 `.ext-lg-bg` 封面层 + `#hudLiquidRefract` SVG 湍流位移折射透镜（前置 `-webkit-backdrop-filter` 纯模糊兜底、文字 z=4 在透镜上不扭曲）+ 色散棱镜渐变边框；桌面 GDI 按目标宽高比 `48×bh` 模糊缓存并 `object-fit:cover` 等比居中裁切、预合成焦散层单次绘制；两端深色压暗 scrim 画在封面与柔光之上、高 alpha 文字与四向光晕阴影保证亮封面可读；`extSetCover` 去共享 `extLastCoverNonce` 按单图 `src`/`data-cnonce` 幂等与迟到守卫；已释放封面防御与 Clip `finally` 恢复 | `OverlayServer.cs`, `HudStylesRenderer.cs`, `tests/HudStylesTests.cs` | 最终 `run-tests.ps1` 1478/0（无 Node PATH 独立 1478/0）+ 玩家 JS PASS + `build.ps1` 0 警告/错误输出 + 真实 Edge 159 折射像素位移与亮封面文字对比度实测、跨样式/慢快切像素颜色验证 + R-B 法 GDI 7 文字带 P05 ≥5.90（R-A/R-B 对 `ff1accf` 与 `04dde51` 均判「可发布」） | 首轮 R-A/R-B/R-C 提出跨样式旧封面（RA-H1/RC-M2）、GDI 拉伸 2.12 倍与亮封面 P05 1.63–3.45（RB-001/002）、浏览器亮封面对比度 1.8–3.4（RA-M4），已全部返修并由原审查员复核关闭；绿幕不画封面背景；随 **v1.12.7** 发布（2026-12-27） |
| T-137 | 桌面 HUD 解锁拖动位置同步到大画布浏览器源（默认关闭，守望先锋除外） | 已完成 | Antigravity（基础提交 `26e836c`）/ OpenCode（默认安全收口、布局求解器重写、实测与发版；返修 `ff1accf`、打磨终稿 `04dde51`） | 注册表 `OverlayHudPosSync` DWORD 默认 0（老用户升级 0 像素位移）+ 托盘「样式 → 同步桌面浮窗位置到大画布源（守望先锋除外）」勾选开关；URL `?syncPos=0` 最高优先关、`?syncPos=1` 单源开（≥640×360）；自动仅 ≥1024×600 横向源（排除 800×600/竖屏），样式 3/下播/未显示恒关；C# `ShouldSyncHudPosition`/`ComputeHudSyncLayout` 与 JS 同构联合避让求解器（卡片堆栈/歌词/SC/四角队列/toast 最小重叠，空间不足 `lyr-suppressed` 不压卡）；主 `#card` 锚定防跳动、首激活 `noanim` 防 `(20,20)` 滑翔、停用 `prevState` 还原首选队列角；`OverlayHudPosSync` 不落盘幕布类状态无侵入，`PageVersion` 25→28 | `Settings.cs`, `HudStyleInfo.cs`, `TrayApp.cs`, `HudForm.cs`, `OverlayServer.cs`, `tests/HudStylesTests.cs`, `tests/OutroModeTests.cs` | 最终 `run-tests.ps1` 1478/0 + 默认关对比基线 96/96 组 `dx=dy=0`、开启后矩阵 0 新增重叠/0 越界/SC 开关 toast 0 移动/首帧轨迹 0px 滑翔 + 队列首选角恢复 12/12 + C#/JS 差分 32,000 组全域 0 不一致（R-A/R-C 终稿确认「可发布」，三位终稿全过） | 首轮 RC-H1 默认开启破坏老布局（+1488px 跳位）、RC-M1/RA-M1~M3 队列/toast/歌词/SC 重叠、RA-M5 `(20,20)` 滑翔与 RA-L4 跳动等全部返修并复核关闭；默认关闭需托盘开关或 `?syncPos=1` 开启；随 **v1.12.7** 发布（2026-12-27） |
| T-138 | 下播风格 6「白大理石 · 鎏金浮雕」 | 已完成 | Antigravity（基础提交 `ea45abe`）/ OpenCode（三路 review 协调、返修、实测与发版；返修 `5059859`、冻结 `7d1e2d1`） | 新增卡拉卡塔暖白大理石与鎏金脉络美术底、浮雕徽章播放器与奶油金边面板；`OutroStyle=6`（0–9 合法区间、默认仍 0、非法值夹紧 0）；标题 1080p 单行金色浮雕（`#d6b04c`）、弹幕底部透明边框防露字、队列 `limitBottom` 亚像素整行裁剪；真实封面 `.ok` 显示、无封面/404/损坏隐藏不破图 | `OverlayServer.cs`, `OutroPolicy.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `build.ps1`, `Assets/outro/*`, `tests/OutroModeTests.cs` | 最终 `run-tests.ps1` 1495/0（干净目录仅 System32 PATH 亦 1495/0）+ 唯一一次 `build.ps1` exit 0 + 真实 Edge 弹幕/队列矩阵 0 半行 0 越界（R-A/R-B/R-C 对冻结 `7d1e2d1` 终稿均判「可发布」） | 首轮 R-A 风格 6 标题换行/露字/队列裁剪、封面显隐等已返修闭环；`RA-R2-M1` 队列误裁由亚像素 `limitBottom` 修复并复核关闭；随 **v1.12.8** 发布（2026-12-29） |
| T-139 | 下播风格 7「赛博朋克 · 雨夜霓虹」 | 已完成 | Antigravity（基础提交 `ea45abe`、`38cde7b`）/ OpenCode（三路 review 协调、返修、实测与发版；返修 `5059859`、冻结 `7d1e2d1`） | 琥珀金与电光青雨夜高空窗景、全息终端 HUD 弹幕/播放器/队列面板、霓虹标题与封面 HUD 框；雨幕改 `ot7RainA/B` transform 双伪元素动画且 `inset:-440px -100px` 全相位不露底；`OutroStyle=7`，静态美术 404 `onerror` 隐藏；切走/退出即停动画 | `OverlayServer.cs`, `OutroPolicy.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `build.ps1`, `Assets/outro/*`, `tests/OutroModeTests.cs` | 最终 `run-tests.ps1` 1495/0 + 唯一一次 `build.ps1` 通过 + 雨幕 41 相位矩阵 `allCover:true`、风格 7 `TaskDuration` 7.56–9.13 ms/s 且 10s `Paint` 0 次（R-C 终稿确认「可发布」） | 首轮雨幕 background-position 重绘高耗与静态图破图等已返修为 transform 动画；round-2 `RC2-L1` 与 R-A 雨幕 L 由 `-440px` 闭环；随 **v1.12.8** 发布（2026-12-29） |
| T-140 | 下播风格 8「夏日清凉午后」 | 已完成 | Antigravity（基础提交 `b7d4efc`、`e95bcbe`）/ OpenCode（三路 review 协调、返修、实测与发版；返修 `5059859`、冻结 `7d1e2d1`） | 富士胶片感海边檐廊默认美术底（海浪/风铃/汽水瓶/白纱帘）、薄荷绿复古收音机内嵌真实封面与频谱、浅蓝玻璃队列与风铃签弹幕列；`OutroStyle=8`；弹幕透明下边框防露字、队列亚像素整行裁剪、气泡/波光动画切走即停 | `OverlayServer.cs`, `OutroPolicy.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `build.ps1`, `Assets/outro/*`, `tests/OutroModeTests.cs` | 最终 `run-tests.ps1` 1495/0 + 唯一一次 `build.ps1` 通过 + 真实 Edge 1920×1080/1280×720 截图与队列/弹幕矩阵全过、chime 与 center 几何重叠 0（三位终稿判「可发布」） | 首轮封面显隐与弹幕露字等随 `5059859` 返修闭环；随 **v1.12.8** 发布（2026-12-29） |
| T-141 | 下播风格 9「治愈猫咖 · 喵呜茶话会」6 品种、动作图集与固定轮换跑位 | 已完成 | Antigravity（基础提交 `b7d4efc`、`e95bcbe`、`8d9ba58`、`9a0440e`、图集 `fd30104`）/ OpenCode（去标签 `b32fff8`、冻结 `7d1e2d1` 固定三段串行跑位与收口） | 日系绘本猫咖与黑板/猫爪弹幕/猫耳唱机；6 品种（大橘/布偶/三花/暹罗/英短/奶牛）水彩立绘与 6 张 960×220 RGBA 四帧动作图集；按用户决定无 `.ot9-cat-tag` 上下文字标签；固定 5 拍三段 `onDone` 串行轮换跑位（同一时刻至多 1 只猫移动、在飞猫 rAF ≤1、中间驻留停 rAF、`footY` 脚底插值），`<680px` 矮视口原地轻弹换班；`PageVersion` 30 与 26 处 `?v=30` URL、25 项 `build.ps1` 白名单 | `OverlayServer.cs`, `OutroPolicy.cs`, `OutroSettingsForm.cs`, `RemoteControlServer.cs`, `build.ps1`, `Assets/outro/cat-*` 等 25 文件, `tests/OutroModeTests.cs` | 最终 `run-tests.ps1` 1495/0 + 干净 System32 自包含 1495/0 + 唯一一次 `build.ps1`（payload 精确 25 图集/美术）+ R-A 四档 ≥80s 观众可见猫/品种恒 4（visFrac≥0.35 与 ≥0.20）、落座跳变 ≤0.044px、重叠 0、兜底 0；R-C 在飞 rAF ≤1、静止残留 0、定时器 0；R-B 6 品种 36.4s 全登场（三位终稿全判「可发布」） | 首轮 H 项与 round-2 `RA-R2-M2/M3/M4`、标签悬空/跳变由去标签与固定三段串行跑位闭环；非阻断观察 `L-Perf-1`（可选样式写入精简）与 `RB2-L1`（坑位驻留 80% vs 53.3% 已改善）不阻塞发布；随 **v1.12.8** 发布（2026-12-29） |
| T-142 | 浏览器源点歌列表叠层显示热修复（hotfix for v1.12.8 → v1.12.9） | 已完成 | 分支基础修复 `85aed55`（Eonlove）/ OpenCode（边界补丁 `7faebfd`、M1/M2 修复与代码冻结 `de46122`、实测、审查协调与发版） | 开启点歌列表时 `?ow=compact` 只对样式 3 隐藏（其它样式含 5–12 带参数也显示）；空队列显示暂无点歌与当前/下一首预告和提示；下播即隐藏不残留、退出恢复；`QueueListEnabled` 默认 false 老用户零变化；≤300px 矮源紧凑截前 5 行数据（≤160px 前 3 行）不截半行且黑胶 261–300 无缝隙；扩展样式 5–12 在 ≤300px 与 301–360px 高且 ≤1000px 宽窄源默认 100% 水平硬隔离避让（顶部 SC 下移让位）；PageVersion 30→31 | `OverlayServer.cs`, `tests/OverlayTests.cs`, `tests/HudStylesTests.cs`, `tests/OutroModeTests.cs`, 发版时 `VersionInfo.cs`/`Installer.cs`/`MusicToppin.csproj`/`build_manual.py` 与文档截图 | 最终唯一一次 `run-tests.ps1` **1504/0** + 干净目录仅 System32 PATH **1504/0** + 唯一一次 `build.ps1` exit 0（0 warning/error，payload 25 资产）+ R-A 3200 组矩阵全绿与终稿 M1 246/312 组、M2 528+384 组全过 + R-B/R-C 终稿复核确认「可发布」 | 非阻断 L 用户已知悉接受：`RB129-L1`（空队列来源标签文案固定）与 R-C `L1`（下播同值 class 微记录）按用户拍板不改；R-A 所列黑胶外框局部贴边与 SC 浮层非阻断观察文字不遮；随 **v1.12.9** 发布（2026-12-30） |
| T-143 | 平台歌曲 ID/URL 点歌与歌手感知搜索重排 | 已完成 | Antigravity（提交 `2631599`）/ OpenCode（三路审查返修、冻结 `081dec0`、实测与发版） | 网易云数字 ID（`id:`/`wy id:`/`wy` 前缀 ≥5 位纯数字）、QQ 数字 songid 与 songmid（`qq id:`/`mid:`/`songmid:`/`qq <songmid>/<songid>`）、网易云/QQ 单曲链接按精确 ID 点歌（多链接按文本序取先、嵌套不误提、冲突/非法 ID 拒绝不搜 URL、`local`/`am`/`bv` 不被覆盖、显式平台与链接冲突拒绝）；新增 `SongMatchRanker.cs` 歌手感知重排防错歌（`WholeTitleExact` 豁免与优先、空格猜歌手强匹配、纯版本词不作歌手、版本标记只扫歌名、短拉丁艺人禁子串与 `feat.` 拆分、2619 对离线简繁折叠、严格幂等、O(n) 单遍括号扫描）；QQ 反查失败无 `HintTitle` 不盲播；songmid 去重/冷却大小写敏感 Ordinal | `SongMatchRanker.cs`, `SongRequest.cs`, `QQMusic.cs`, `RequestQueue.cs`, `Netease.cs`, `SongResolvers.cs`, `SpotifyClient.cs`, `TrayApp.cs`, `run-tests.ps1`, `tests/SongMatchRankerTests.cs`, `tests/RequestTests.cs`, `tests/QQMusicTests.cs` | 最终唯一一次 `run-tests.ps1` **1648/0** + 干净目录仅 System32 PATH **1648/0** + 唯一一次 `build.ps1` exit 0（0 error，payload 25 资产）+ 三位独立终稿复核对冻结 `081dec0` 全判「可发布」（0B/0H/0M） | 首轮 H/M 与 L 项由 `081dec0` 闭环（跨语言拼音别名按既有测试 6/7/6d 合理保留不播错歌手）；非阻断 L 记入上方收口记录；随 **v1.12.10** 发布（2027-01-02） |
| T-144 | Spotify Track ID/URI/URL 点歌与歌手重排 | 已完成 | Antigravity（提交 `4965aaa`）/ OpenCode（三路审查返修、冻结 `081dec0`、实测与发版） | Spotify `sp` + Track ID/`id:`/`open.spotify.com/track` 链接/`spotify:track:` URI 精确点歌与统一 `id:` 冷却键；修复 `点歌 spotify:track:`/`点歌 sp:track:` 被旧前缀截断退化搜索（全半角冒号）、文案中段无 scheme 链接、中英文句读/括号收尾、伪域名与 23 位拒绝、404/429/网络中文提示；解析下沉 `SpotifyClient.cs` 纳入单测并支持自定义触发词/别名贴链接；搜索重排复用歌手感知算法 | `SpotifyClient.cs`, `TrayApp.cs`, `SongMatchRanker.cs`, `tests/SpotifyClientTests.cs`, `tests/SongMatchRankerTests.cs` | 最终唯一一次 `run-tests.ps1` **1648/0** + 干净目录 **1648/0** + 唯一一次 `build.ps1` exit 0 + 三位独立终稿复核对冻结 `081dec0` 全判「可发布」（0B/0H/0M） | 首轮 `RB-M-1`/`RC-M1`/`RB-L-2/3` 与 `RC-L1` 由 `081dec0` 闭环；Spotify 精确点歌需已授权登录 + Premium + 活动设备；随 **v1.12.10** 发布（2027-01-02） |
| T-145 | 网易云 EAPI v1 取流、剔除冲突 MUSIC_A 与精确失败原因 | 已完成 | Antigravity（提交 `805011c`）/ OpenCode（两轮 EAPI 专项审查返修、冻结 `081dec0`、实测与发版） | 优先 PC 客户端 EAPI v1（`exhigh`→`standard`，AES-128-ECB+MD5）并兜底旧版 320k 与 outer；Cookie 统一 `os=pc; appver=3.1.22`、有 `MUSIC_U` 剔除游客 `MUSIC_A`、规范键名/去 `osver`/去引号；`-460` 与全传输失败立即止损（含候选循环）、业务失败不绕代理直连、恢复基线 `OuterUrl` 兜底资格（S1–S6）、超时收敛 8s 与关 `Expect100Continue`、`PostEapi` 读回并释放非 2xx JSON 错误体、`<0x20` 严格转义；`FormatPlayFailureReason` 分清网络/风控/登录/数字专辑/VIP/试听/无版权；失败原因按值 `out`（`ResolveWithDiag` + `TrayApp` 三元组）消除静态串台与候选覆盖、`DescribeResolveFailure` 来源守卫；队列解析取消令牌与 45s 超时跳过；QQ IsId 预览黑名单/时长预检对齐 | `Netease.cs`, `SongResolvers.cs`, `TrayApp.cs`, `tests/NeteaseTests.cs`, `tests/ResolverTests.cs` | 最终唯一一次 `run-tests.ps1` **1648/0**（含 KAT/AES 独立解密/止损矩阵/S1–S6/并发隔离/回环 PostEapi）+ 干净目录 **1648/0** + 唯一一次 `build.ps1` exit 0 + 三位独立终稿复核对冻结 `081dec0` 全判「可发布」（0B/0H/0M）；Mut-A/B/C 变异均被测试杀死 | `RA-E-H-1`/`M-1/M-2`、`RB-E-H-1`/`M-1..4`、`RC-E-M-1`/`L-1/L-2` 全闭环；非阻断 L 与 `Review-Final` 记录见上方收口；未对真实线上 EAPI 发测试（按 KAT/双 AES 向量/回环验证）；随 **v1.12.10** 发布（2027-01-02） |

### next-batch 开发交接备注（Antigravity → OpenCode）
- **分支与版本**：`feat/next-batch`（基于本地 `dev` `79ba12e` 拉出，避开 OpenCode 正在 `dev` 上进行的 T-120 review 冲突）；代码版本号保持 **`1.12.0`** 未改，未动 `main` / tag / Release / 手册版本，未碰 `T-120` 文件与 `T-116`。
- **提交顺序与改动文件**：
  1. `1e5d4ae` `feat(resolver): T-121 仅登录QQ音乐时裸点歌优先走QQ且不污染Auto请求` — `SongRequest.cs`, `SongResolvers.cs`, `TrayApp.cs`, `tests/ResolverTests.cs`（`run-tests.ps1` 752/0）
  2. `0be208c` `feat(request): T-113 自定义点歌口令与触发词别名` — `SongRequest.cs`, `Settings.cs`, `RequestCommandForm.cs`, `TrayApp.cs`, `tests/RequestCommandTests.cs`, `tests/TestMain.cs`（`run-tests.ps1` 801/0；既有 `RequestTests` 零修改全过）
  3. T-114 `feat(playlist): T-114 多歌单合并、随机洗牌与定时换歌单` — `PlaylistScheduler.cs`, `PlaylistManagerForm.cs`, `Settings.cs`, `TrayApp.cs`, `tests/PlaylistSchedulerTests.cs`, `tests/TestMain.cs`, `run-tests.ps1`（`run-tests.ps1` 841/0）
- **最终验证**：`run-tests.ps1` **841 项通过 / 0 失败**（注：T-114 最终仅移除未用字段 `_defaultPlaylistLoadTask` 后重跑 `build.ps1`）；`build.ps1` **0 错误、0 警告**（`MusicToppin.exe` **1165.5 KB**、`payload.zip` **1975.5 KB**、`MusicToppin-Setup.exe` **2162 KB**）；`git diff --check` 无告警。
- **新增菜单精确路径与文案**：
  - `弹幕点歌 → 点歌口令与别名设置…`
  - `默认歌单 → 多歌单与轮播设置…`
  - `默认歌单 → 轮播模式：顺序播放`
  - `默认歌单 → 轮播模式：随机洗牌（不短重复）`
- **Review 重点关注 / 已知说明**：
  - 既有 `ResolverTests` 保持全过并按 PRD 3.4 补齐 10 组场景（其中黑名单平台隔离用例因 `ArtistKeyword` 跨平台通用，改用 `TitleKeyword` 限定网易验证）。
  - T-114 为零新增常驻 Timer 惰性判定；请 review 侧实机复核 `RequestCommandForm` 与 `PlaylistManagerForm` 深浅主题/最小尺寸观感、真实网易/QQ 歌单并发拉取与定时跨时段切歌体验，以及合并最新 `dev`（T-120 review 修复）后联合回归。

### v1.12.0 开发交接备注（Antigravity → OpenCode review & 发版收口）
- 分支：`feat/v1.12.0`（基于 `dev`，未动 `main`、未打 tag、未操作 Release）；代码中版本号保持 `1.11.9` 未提前 bump。
- 提交顺序：`1d72ace` (T-110) → `e13f9f2` (T-111) → `4d9cce4` (T-112) → `fdde584` (T-115)；原工作区 `src/MusicToppin/Assets/app.ico` 后经用户确认为 Antigravity 同批开发的 Liquid Glass 新图标，由 OpenCode 找回校验后并入本次发布（160,816 字节，16/24/32/48/64/256 多分辨率）。
- 交接时测试与构建：`run-tests.ps1` **702 项通过 / 0 失败**（`LocalLibraryTests` 绑定本机回环 `HttpListener` 做 HTTP 206 Range 与路径穿越校验）；`build.ps1` 通过（含新图标时 `MusicToppin.exe` **1,145,344 字节 / 1118.5 KB**、`payload.zip` **1956.3 KB**、`MusicToppin-Setup.exe` **2,193,920 字节 / 2142.5 KB**）。
- 新菜单路径（供发版手册/README 核对）：
  1. `弹幕点歌 → 点歌黑名单`（含管理黑名单…、把当前歌加入黑名单、各项开关与严格同曲防重）、`弹幕点歌 → 本地音乐曲库`（含本地曲库管理…、重新扫描本地曲库、三档模式单选、指定平台失败兜底开关）、`样式 → 黑胶探出方向`（自动/左上/右上/左下/右下，以代码实际菜单文案为准）。
  2. 本地曲库支持 `.mp3 / .flac / .wav / .m4a`（不支持 APE/WMA/转码）；指令为 `点歌 local 歌名` 或 `点歌 本地 歌名`（禁止裸 `local` 防闲聊误触）；`Uninstall.cs:380–382` 已确认卸载时删除 `%LocalAppData%\MusicToppin`（在安装文件成功删除后执行，覆盖 `blacklist.txt` 与 `local-library.tsv`）。
  3. 浏览器源保持 `440×240` 默认尺寸；`OverlayState.PageVersion` 已从 `13` 升到 `14`（常量、页面握手与 `/lyrics/state?v=14` 三处均已同步）；新增 `/cover` 图片端点与 `?vinylDir=tl|tr|bl|br` 参数说明。

### OpenCode 独立 review、debug 返修与 v1.12.0 发布记录（2026-12-23）

#### 1. 三路并行独立 code review（基于 Antigravity 基线 `fdde584`，隔离快照实测）
- **R-A（T-110 滚动条 + T-115 黑胶斜探）**：单测复跑确认 Antigravity 自报 702/0 属实；实测抓出 T-110 自绘滚动条 `Height=0`/`Visible=false` 死锁与滚轮失效、滑块对比度/hover 反向、Qm 歌曲列弹性问题；T-115 `_coverNonce` 清零复用导致快切串封面、`#vinyl.dir-*` 选择器污染经典回退卡、440×240 小源歌词 CSS 被 `#lyricsGlobal.below-vinyl` 覆盖错位等阻断/高/中问题。
- **R-B（T-111 黑名单与严格防重）**：抓出 SC 第二道防线被拒后未走统一反馈（可能残留画面「已置顶」横幅/漏提示）、QQ songmid 短链与精确 ID 解析及大小写被归一、严格防重跨前缀/ID 交叉漏判、升级恢复队列误命中黑名单、普通关键词预览阶段按候选 1 歌手误删可播好歌、迟到预览覆盖拒绝原因 Toast、最小宽度「关闭」按钮遮挡等阻断/高/中项。
- **R-C（T-112 本地音乐曲库）**：抓出管理窗最小尺寸「添加文件夹」等按钮越界、全局 `LyricsParser.Parse` 改行前空格影响原契约、歌词 `key` 泄露本地路径、伴奏兜底误配原曲、junction 目录循环索引、`local:` 解析恒真测试、HTTP 服务并发启停竞态、本地文件缺失报错文案误导、切样式闪清歌词等阻断/高/中项。

#### 2. OpenCode 返修与三轮增量复核闭环（全部判定「可发布」）
- **返修提交链**（分支 `feat/v1.12.0`，已 ff-only 合入 `dev`）：
  - `0463021`：首轮三路 review 全部阻断/高/中及主要低项返修 + 回归单测（559 → 728 项）；同时找回用户确认的 Liquid Glass 新图标 `app.ico`（160,816 字节，SHA256 `F94E6F07ED3DA5AED0DC2BF092456E6B31EE46A18B5C232E79D2B41863C79A13`）并正式提交 git 跟踪。
  - `b411f7d`：横向原生滚动条恢复隐藏 `SB_BOTH`（修掉 `0463021` 仅隐藏 `SB_VERT` 在最小尺寸/紧贴列宽下露出的原生白横条与 17px 残留槽位）、延迟一帧合并 `BeginInvoke` 列宽收口、补 `点歌 local：` 冒号后空内容拒绝单测与 6 张干净配图（728 → 729 项）。
  - `f1ae42a`：`PersistBlacklist()` 改返回 `bool`，保存失败只保留一条完整自说明警告 Toast，不再被同帧成功提示覆盖（H4b）。
  - `3c10e64`：黑胶 440×240 小源满队列只渲染前 5 条队列项 + 自动 `… 还有 N 首` 页脚（最多 6 整行），`max-height` 122px，`qSigParts` 纳入小源布尔量支持跨 260px 阈值重排（T-115 低 4 收口）。
- **增量复核结论**：
  - **T-111（R-B）→ 可发布**：H-1～M-7、L-1～L-6 全 PASS；增量 N-1 在 `f1ae42a` 用 `SbProbe` 实测最小尺寸静置 2 秒 `Hstate=32768、HrectW=0`（深浅原生横竖条均不可见）、H4b 保存失败三条快捷路径均只弹 1 条 `warn=True` 警告且 0 条成功提示（成功路径恰 1 条成功 Toast，6/6 过）。
  - **T-112（R-C）→ 可发布**：全部 B/M/L 修复 PASS（独立 harness 40/0），含真实非提权本地音频播放/Range/Seek 与 OBS 叠加层开关解耦、LRC GBK/缩进/key 哈希、防伴奏错配等。
  - **T-110（R-A）→ 可发布**：在含 `b411f7d` 的最新代码上用 `BitBlt(GetWindowDC)` 真实屏幕窗口像素核验四窗 `VDiff=0`、自绘条可见可交互、滚轮每次精确 3 行且自绘条不双倍、轨道翻页与拖动贴底同步、滑块深浅对比度均 ≥3.55:1 且 hover 方向正确、最小尺寸 `colSum==clientW`、表头 `置顶` 完整、底部无白条；连续 10 次 Reload 与 6 次深浅换肤零异常。
  - **T-115（R-A）→ 可发布（12/12 全过）**：封面 nonce 单调递增快切收敛/迟到慢图不覆盖、经典卡回退零污染、小源单行/两行歌词框不裁切不压图、绿幕逐像素 `A=255,#00FF00`、封套内侧阴影无外溢、默认歌单封面参数与 SMTC 回访 `ForceRefreshThumbnail` 均 PASS；低 4 终验 56 PASS / 0 FAIL（16/16 满负载矩阵全部 6 整行完整显示 `scrollHeight==clientHeight==113`、末行 `… 还有 N 首` 完整、与黑胶重叠面积 0、跨 260px 双向重排、其他样式与其他尺寸源不受影响）。

#### 3. 最终测试、干净构建与图标核验
- 版本号统一升至 **`1.12.0`**（`VersionInfo.cs` 三处 `1.12.0.0`/`1.12.0`、`installer/Installer.cs` `Version`、`MusicToppin.csproj` `<Version>`、`build_manual.py` `VERSION`）。
- `run-tests.ps1`：**729 项通过 / 0 失败**（exit 0）；`build.ps1`：**零编译警告通过**（版本一致性检查 1.12.0 通过）。
- 产物精确值：`MusicToppin.exe` **1,156,608 字节（1129.5 KB，FileVersion 1.12.0.0）**、`Uninstall.exe` **179,200 字节（175 KB，含新图标）**、`payload.zip` **1961 KB**、`MusicToppin-Setup.exe` **2,199,040 字节（2147.5 KB）**。
- 图标确认：`app.ico` 构建前后 SHA256 不变，未被 `gen-icon.ps1` 覆盖；三个正式 exe 经 `Icon.ExtractAssociatedIcon` 提取均命中新 Liquid Glass 深色图标。用户已安装实例 `E:\Music Toppin\MusicToppin.exe`（PID 1596452）与真实注册表设置全程未动，`%LocalAppData%\MusicToppin` 无黑名单/曲库索引测试残留。

#### 4. 文档、手册与离线文档包核验
- **截图**：重截 `docs/screenshots/installer.png`（566×365，深色干净全窗、右上角角标 `v1.12.0`、路径 `D:\MusicToppin` 无蓝色选区残留，只 `Show`+`PrintWindow` 未执行安装）；新增 `app-icon-new.png`、`vinyl-cover-peek.png`、`vinyl-cover-peek-4dirs.png`、`blacklist-form.png`、`local-library-form.png`、`queue-dark-scrollbar.png`（均已人工看图）。
- **手册与文档**：`README.md`、`CHANGELOG.md`、`docs/{distribution,v2-architecture,v2-handoff,roadmap}.md`、`docs/manual/build_manual.py` 同步 v1.12.0 菜单真实文案、功能默认值与边界、测试数 729 与最终精确体积；手册 `PageVersion` 文案 `v13 → v14`；`git rm` 旧 v1.11.9 DOCX/PDF。
- **PDF/DOCX 校验**：导出 `docs/直播点歌机使用说明_v1.12.0.docx`（1,242,037 字节）与 PDF（1,422,769 字节），PyMuPDF 核验共 **28 页**，非末页及非独立收尾页正文填充率均 ≥45%（最低非收尾页 68.7%），末页为完整独立「写在最后 + 项目主页 + 版本 v1.12.0 落款」页；关键词 `1.12.0`/`点歌黑名单`/`本地音乐曲库`/`点歌 local`/`黑胶探出方向`/`vinylDir`/`v14`/`2147.5 KB`/`1129.5 KB` 齐全，`v1.11.9`/`1652 KB`/`858.5 KB`/`v13`/占位符零残留，并已人工查看缩略拼版与关键新章节高清页。
- **离线文档包**：`docs/manual/build_release_docs.ps1` 生成 `MusicToppin-Docs-v1.12.0.zip`；核验不含内部看板 `COLLAB.md`、不含 v1.11.9 旧手册，包含 v1.12.0 PDF/DOCX 手册、`README.md`、`CHANGELOG.md`、公开 `docs/*.md` 与全部截图。卸载清理说明已按 `installer/Uninstall.cs` 实际行为如实写明（清理安装目录、`HKCU\Software\MusicToppin` 及 `%LocalAppData%\MusicToppin` 下黑名单/曲库索引/WebView2 缓存，个别占用文件为尽力清理）。

#### 5. Git 与 GitHub Release 发布记录
- 分支与标签：`feat/v1.12.0` 先 ff-only 合入 `dev`，发布提交在 `dev` 提交后 `main` 以 `--ff-only` 合入，`dev` 与 `main` 指向同一发布提交；tag `v1.12.0` 为附注标签打在 `main` 发布提交上（远端 `main`/`dev`/`refs/tags/v1.12.0` 经 `ls-remote` 核对一致，本地 `origin/main`、`origin/dev` 引用同步对齐）。
- Release：`https://github.com/EonloveL/D-music_toppin/releases/tag/v1.12.0`（Latest、非 draft、非 prerelease、target `main`），固定上传 4 个资产，`gh api .../releases/latest` 逐一核对 API `digest` 与本地 SHA256 完全一致，正文中文完整并附 4 个 SHA256：
  - `MusicToppin-Setup.exe`：2,199,040 字节，SHA256 `2BB880E117F860442F7A1080CB61080739BE20CE3DC88D47FC43292726CCC0BB`
  - `manual-v1.12.0.pdf`：1,422,769 字节，SHA256 `AC74D7201A262F3210FB419D3AAD66EF3AC6C34359F506899CD7932DB08AFED4`
  - `manual-v1.12.0.docx`：1,242,037 字节，SHA256 `9910BF76E62E2479C41932B3B95B2C9F917B0CF34A669CABB40AB22D99967851`
  - `MusicToppin-Docs-v1.12.0.zip`：4,767,000 字节，SHA256 `FA5D0313D24E648023A7EA5451040BB67C6A60E55CF5D62B9D61876F34DB5281`
- 自动更新链路核对：`Updater.ParseGitHubManifest` 在 4 个资产中只匹配名称含 `MusicToppin-Setup` 的 `.exe`（不会误选 PDF/DOCX/ZIP），SHA256 直接取该资产 API `digest`（`sha256:...`），`tag_name=v1.12.0` 解析正常，v1.11.9 客户端可自动检测并校验升级到本版。
- 已知取舍 / 范围外（维持规划决策不变）：
  1. 本地曲库支持 MP3/FLAC/WAV/M4A，不支持 APE/WMA/转码；默认歌单轮播本期不接本地曲源；匹配宁缺毋滥（宁可提示本地未找到也不配近似错歌/伴奏）。
  2. 黑名单规则保存在 `%LocalAppData%\MusicToppin\blacklist.txt`：若写入失败本次运行仍生效并弹警告 Toast，重启恢复原名单；精确 ID 规则 BV/songmid 大小写敏感为有意设计。
  3. 严格跨关键词防重默认关闭；刚入队尚未预览回填元数据的「裸关键词 ↔ id:」瞬时交叉无法靠纯字符串预判（回填后立即拦截），属物理信息边界。
  4. 抖音弹幕点歌（T-119）继续按用户决定搁置（状态 `阻塞`）；T-113/114/116/117/118 候选未排期，不主动开工；F-07/F-08/F-12 维持移除/不立项。

## 批次 T-109（2026-12-23）：界面主题（深色/浅色/跟随系统）、自绘确认框与轻提示、快捷键盘交互与安装/卸载深色化的 review、返修与 v1.11.9 发布

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件 | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-109a | T-109 界面主题与交互改动独立 code review + debug 返修 | 已完成 | 开发侧 | 不破坏 v1.11.6 切歌/投票/权限/队列/离开跳过 TTL 30 分钟、安装 `/S` 静默与回滚、卸载安全目录判定、HUD 绿幕/透明/穿透、任务栏歌词穿透与低占用无新增常驻计时器约定；无阻断/高/中残留缺陷 | `src/MusicToppin/{UiTheme,TrayApp,TrayClickState,QuickControlPanel,LiveConsoleForm,WizardForm,QueueManagerForm,PlayerDeviceForm,PlayerCheckForm,UpdateDialog,WebLoginForm,HudEditToolbar,Settings}.cs`、`installer/{Installer,Uninstall}.cs`、`build.ps1`、`run-tests.ps1`、`tests/{TestMain,TrayClickStateTests}.cs` | 三轮独立 code review + 三轮增量/专项复核 + WinForms 离屏渲染/真实键盘与托盘消息断言 + `run-tests.ps1`（559/0）+ `build.ps1` | 首轮 1 阻断及多项高/中；增量复核 R3 另抓出 1 弹窗消息区中项，均已返修并复验通过 |
| T-109b | v1.11.9 发布与文档/手册/离线文档包同步（固定 4 资产） | 已完成 | 开发侧 | 版本严格递增到 1.11.9；`dev` 提交后 ff-only 合入 `main` 并打 `v1.11.9` tag 推送；Release 为 Latest、非 draft/prerelease、target `main`；固定上传 Setup、PDF、DOCX、离线文档 ZIP 4 个资产并核对 API digest | 版本文件、`CHANGELOG.md`、`README.md`、`docs/{distribution,v2-architecture,v2-handoff}.md`、`docs/manual/{build_manual.py,build_release_docs.ps1}`、`docs/screenshots/{installer,wizard,quick-panel-light}.png`、`docs/直播点歌机使用说明_v1.11.9.{pdf,docx}` | PyMuPDF 页数/填充率/关键词校验 + ZIP 内容核查 + `gh release view` 与 API `digest` 核对 | 后续版本固定附带手册 PDF/DOCX 与离线文档包（`docs/distribution.md` checklist 第 8/9 项） |

### T-109 首轮三方独立 code review 结论
- **R1（主题/色板/Toast 专项）**：H1 非模态窗口只改顶层 Form 背景导致 `UiCard` 标题、直播间数值、`HudEditToolbar` 透明度在浅色底上对比度跌至 1.00–1.6:1；H2 `UiToast` 快速连发时旧实例 `Dispose` 清空静态引用引发 NRE 被吞、第二条提示丢失；H3 普通非分层窗口仅设 `WS_EX_TRANSPARENT` 不能穿透鼠标；H4 `UiToast` 构造期 `TopMost=true` 抢焦点导致快捷面板 `Deactivate` 误关。另含 `UiToast` 无 UI 线程封送/像素字体与测量 flags 不一致/长 URL 截断、`UiDialog` 缺限高滚动区与 `TopMost` 遮挡、`ApplyMenu` 字体重复分配等中低项。
- **R2（主题切换/托盘/列表专项）**：B1 非模态热换肤跨定时器后颜色混搭/文字不可读；H1 浅色语义色（Success/Warning/Danger）与 `TextMuted`、Primary 按钮阈值附近色、菜单圆点/选中竖条对比度不足 4.5；H2 对 `ListView` 本体 `SetWindowTheme` 破坏自绘选中行（变系统蓝/Explorer 浅蓝、强调竖条被染）；H3 托盘单击硬编码 220ms 延迟小于系统默认 500ms 双击时间，慢双击先弹面板再关并切浮窗，且「按下失焦先关→抬起误重开」竞态；M 模态框开着切主题导致半深半浅、Esc/右键菜单与延迟 timer 冲突、`Settings.Save` 未夹取 `UiThemeMode` 等。
- **R3（快捷键盘/安装卸载/弹窗专项）**：M1 快捷面板自定义开关/样式卡/色板 `WndProc` 未过滤长按自动重复（长按空格连翻十几次锁定/OBS 状态），Space KeyDown 触发与默认 Click 叠加；M2 未显式 `TabIndex` 导致 Tab 先跳底部样式卡再跳回顶部；M3 安装/卸载 10 处原生浅色 `MessageBox` 未换深色自绘、安装/卸载 `DarkButton` 红底白字对比度不足且缺焦点框、卸载器未嵌 manifest 高 DPI 模糊；M4/M5 弹窗与按钮焦点/对比度/`UiDialog` 按钮枚举与默认焦点不一致（`PlayerDevice` 回车误改设备风险）；低项含 `LiveConsole` 空弹幕提示未按未连接/连接中/未开播/等弹幕分支区分、更新进度条跨线程更新、紧凑源复制提示含长 URL 撑爆 Toast 且丢了 `&align=1` 对位提示等。

### T-109 返修与增量复核结论（三位审查员全部「可发布」）
1. **主题与色板（`UiTheme.cs`/`TrayApp.cs`）**：新增 `CapturePalette` 旧色板快照 → 非模态窗按旧色→新色映射递归刷新容器/文字/列表行与置顶 `Warning` 行/DWM 标题栏/滚动条，不重绑 `StyleListView`/`StyleListBox` 事件；浅色语义色与 `TextMuted` 全底色 ≥4.5，Primary 三态经 `EnsureFillContrast` 各自保证 ≥4.5，浅色 `Danger` 改浅粉底深红字；模态对话框开着时拦截手动与系统换肤（还原菜单勾选 + Toast 提示先关闭对话框）；新增顶层 `ThemeBroadcastWindow` 监听 `WM_SETTINGCHANGE`/`WM_THEMECHANGED` 实现「跟随系统」，模态期间错过的系统主题记 `_pendingSystemThemeSync` 由既有 2s `_idleTimer` 与菜单 `Opening` 补刷（不新增计时器）；`ListView` 本体不再 `SetWindowTheme`（保护自绘选中行，原生滚动条保留为已知取舍），`ListBox`/`RichTextBox` 滚动条立即跟随主题翻转且 `TrackedScrollbarControls` 随 `Disposed` 清理；`Settings.Save` 夹取 `UiThemeMode` 0..2。
2. **`UiToast` / `UiDialog`**：`UiToast` 改 `ShowMessage` 静态入口（UI 线程封送、无消息循环裸线程只记日志不建窗）、`OnHandleCreated` 用 `SetWindowPos` + `SWP_NOACTIVATE` 置顶不抢焦点、`WM_NCHITTEST→HTTRANSPARENT` 真物理点击穿透、目标屏像素字体与统一 `TextFormatFlags.NoPrefix`、外宽按工作区夹取与避让快捷面板；紧凑源提示改短两行并恢复 `&align=1` 提示、补剪贴板失败提示。`UiDialog` 去强制 `TopMost`、位置夹取工作区、支持 OK/OKCancel/YesNo（非法枚举抛 `ArgumentOutOfRangeException`）、YesNo 统一「是/否」、`defaultCancel` 参数（`PlayerDeviceForm` 传 `true` 使默认焦点与 `AcceptButton` 同落「否」）；**短消息改用 `Label` 按 `GetPreferredSize` 精确排版**（永不出现滚动条、不裁字），仅超长异常文本用限高只读 `RichTextBox` 并调 `ApplyScrollbarTheme`（修复 R3 增量复核发现的卸载确认末行挤出、安装提权第 5 行裁切与 `PlayerDevice` 旁 17px 白条滚动条轨道）。
3. **快捷面板键盘与对比度（`QuickControlPanel.cs`）**：自定义开关/样式卡/色板过滤 `WM_KEYDOWN` bit30 长按重复，Space 改 `KeyUp` 单次触发并 `SuppressKeyPress`；显式 `TabIndex` 按视觉顺序排列；非激活开关焦点环改 `EnsureContrast(..., 3.0)`；`ClosedByDeactivate` 区分关闭原因、释放 ToolTip。
4. **托盘单击/双击状态机（新增 `TrayClickState.cs` + 8 个单测）**：延迟对齐 `SystemInformation.DoubleClickTime` 替代 220ms 墙钟防抖，结合 `MouseDown` 按下标记、失焦关闭时间戳与延迟期取消解决慢双击闪开、「失焦先关又重开」竞态；延迟窗口内 Esc 取消且不吞键、右键点击/菜单 `Opening` 取消延迟且不顶右键菜单；菜单字体改静态共享 `SharedMenuFont`。
5. **安装/卸载深色化（`installer/Installer.cs`、`Uninstall.cs`、`build.ps1`）**：10 处原生 `MessageBox` 全部替换为独立文件内深色自绘弹窗（`ShowDarkMessage`/`ShowUninstallDialog`），短文本 `Label` + 超长 `RichTextBox` 配 `DarkMode_Explorer` 滚动条，`/S` 静默、提权 `runas` 与目录安全校验逻辑未动；`DarkButton` 深字对 Primary 三态对比度 ≥4.75、补焦点框与字体释放；卸载器编译补 `/win32manifest`（`asInvoker` + PerMonitorV2，不改变代码内 `RelaunchElevated` 与 `/S` 路径）。
6. **增量复核结论**：R1 增量复核 **可发布**（原 H/M/L 全 PASS，复跑 559/0）；R2 增量复核 **可发布**（非模态跨 1s 定时器热换肤最低对比度 4.90、模态拦截与菜单勾选恢复、Toast 不抢焦点不误关面板、6 条真实 `NotifyIcon` 消息序列全过且 `ThreadException=0`、复跑 559/0）；R3 首轮增量复核仅余弹窗消息区「中 1」（其余键盘长按/Tab、托盘状态机、卸载器 manifest 安全、按钮对比度 7020 组全过），修复后短范围只读复验判 **可发布**（默认卸载确认/5 行提权/PlayerDevice 均为 Label、底部留白 7–8px 零裁切零白条、默认回车安全返回 No/False，120 行超长消息滚动条亮白像素 ≤0.3% 且按钮全在客户区内）。

### T-109 测试、构建与 WinForms 验证记录
- **单元测试/构建**：`git diff --check` 通过；`run-tests.ps1` **559 项通过 / 0 失败**（新增 `TrayClickStateTests` 8 项）；`build.ps1` 版本一致性 `1.11.9` 通过：`MusicToppin.exe` **879,104 字节（858.5 KB，FileVersion 1.11.9.0）**、`Uninstall.exe` **25,600 字节（25 KB，含 manifest）**、`payload.zip` **1,654,625 字节（1615.8 KB）**、`MusicToppin-Setup.exe` **1,691,648 字节（1652 KB）**。用户已安装实例 `E:\Music Toppin\MusicToppin.exe` 未受影响。
- **WinForms 离屏/行为断言**：自建带 PerMonitorV2 manifest 的临时验证程序 `SUMMARY FAIL COUNT = 0`（覆盖色域暴力对比度测试、`UiToast` 连发/物理穿透/不抢快捷面板焦点/长文本换行、ListView 自绘选中无系统蓝、非模态深↔浅跨定时器对比度 ≥4.5、真实 `keybd_event` 键盘长按与 Tab 顺序、`UiDialog` 回车/Esc/defaultCancel/长消息可达与 PlayerDevice 默认 No、安装/卸载弹窗只调弹窗函数不执行安装卸载并截图人工核查）。测试涉及注册表 `UiThemeMode`/`AppsUseLightTheme` 均已还原。

### T-109 文档、手册与 v1.11.9 发布记录
- **截图与手册排版**：重截 `docs/screenshots/installer.png`（566×365，深色干净全窗、右上角角标 `v1.11.9`、无旧浅色裁切与背景窗文字残留）与 `wizard.png`（926×713，深色滚动条），新增浅色 `docs/screenshots/quick-panel-light.png`（372×520）；重裁 `docs/manual/assets/hud-killfeed-crop.png`（`(32,20,436,270)` 精确卡片框，去掉左侧/顶部网页文字并保留完整灰卡）与 `hud-neon-crop.png`（`(21,20,425,201)` 完整圆角）。
- **手册脚本修复（`docs/manual/build_manual.py`）**：补 `Heading 1` 样式 `page_break_before=True`（原 `page_break()` 为空实现导致除 05/08/10 外各章连排、第 03 章直接接在第 02 章页尾）；修正 `_ui_shot` 与 `风格速览` 表格漏设 `columns[i].width`（`tblGrid`）导致的图片压字与图注错位，双图高度配平使图注基本同线；`data_table` 取消全表 `keep_with_next`（改为单行 `cantSplit`、仅表头 `keep_with_next`+`tblHeader` 跨页重复表头、≤4 行短表整表同页并连前导说明）；`callout` 加 `cantSplit` 不跨页拆断；`image` 图与图注 `keep_with_next`；空 spacer 改精确小行距；第 06/07 章局部紧凑消除章末孤立提示框/单行溢出，末尾「几个使用小习惯」移到「写在最后」之前。
- **手册与离线文档包校验**：导出 `直播点歌机使用说明_v1.11.9.docx`（941,455 字节）与 PDF（1,148,170 字节），PyMuPDF 核验 **23 页**，非末页填充率均在 **59.5%–98.6%**（末页为完整独立的「写在最后 + 项目主页 + 版本落款」页，**0 稀疏页**），`v1.11.9`/界面主题/跟随系统/穿透/双击托盘图标/新体积关键词齐全，`v1.11.8`/旧体积零残留，人工看图确认第 02/04 章与速查/末页排版；`git rm` 旧 `v1.11.8` DOCX/PDF。
- **固定 4 资产发布机制**：新增 `docs/manual/build_release_docs.ps1`（从 `VersionInfo.cs` 自动读版本，生成 `build\release-docs\` 下的 `manual-v{版本}.pdf`、`.docx` 与 `MusicToppin-Docs-v{版本}.zip`；离线包含 `README.md`、`CHANGELOG.md`、`开始阅读.txt`、`docs/` 公开 `.md`（排除内部看板 `COLLAB.md` 避免循环哈希）、新旧手册、截图、mockups 与手册脚本/资产，共 49 个条目），并写入 `docs/distribution.md` checklist 第 8/9 项作为后续发版固定要求。
- **Release 发布记录**：tag `v1.11.9`（打在 `main` 发布提交），Release `https://github.com/EonloveL/D-music_toppin/releases/tag/v1.11.9`（Latest、非 draft/prerelease、target `main`），固定 4 个资产（本地 SHA256 与 GitHub API `digest` 逐一核对）：
  - `MusicToppin-Setup.exe`：1,691,648 字节，SHA256 `3923B7701042AF5CBC24030802B91FBC440F6D6D5937826EB17544110F9E55A2`
  - `manual-v1.11.9.pdf`：1,148,170 字节，SHA256 `65A2E6DC311AE2D7135A996A1E6AA97ED8A209A1E1C267C34C5E8BCBEFB53EBF`
  - `manual-v1.11.9.docx`：941,455 字节，SHA256 `94DF019CF2D8098C36DA3996F8914F847616885D728E02BA21E3F9D219AA8250`
  - `MusicToppin-Docs-v1.11.9.zip`：3,852,644 字节，SHA256 `10209E395512C0216259C77E2E7953BB52B86B2B29F4CAF130B204523ED835A6`
- **已知限制 / 待真机确认（不阻塞发版）**：
  1. `ListView` 本体不设 `SetWindowTheme` 以保护自绘选中行/强调竖条，因此深色主题下队列管理/直播台 `ListView` 的纵向滚动条轨道仍是系统亮色（README 已如实写明；`ListBox`/`RichTextBox` 滚动条已跟随主题）。
  2. 托盘极窄竞态窗口：先点桌面使面板失焦关闭后 **≤120ms 内**立刻点托盘重开，会被状态机判为「本次点击关面板」而吞掉这一次打开（隔 350ms 以上再点正常），属防抖保护的已知取舍。
  3. 模态对话框开着时手动切主题需先关模态（提示文案已说明），不做跨模态热替换。
  4. 125%/150% 真实桌面高 DPI 观感、Windows 设置里真实切换系统深/浅色（自动广播 `WM_SETTINGCHANGE` 实机链路）、快捷面板键盘/鼠标实机手感需真机确认；v1.11.6 以来真机多观众投票、离开跳过 TTL、SC 豁免 smoke 继续列入 `distribution.md` 手测清单。

## 批次 T-108（2026-12-22）：UI 交互提升（快捷控制台 / 直播点歌台 / 编辑工具条与拖拽吸附）的 review、返修与发布

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件 | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-108a | UI 交互改动功能/视觉/稳定性 review + debug | 已完成 | 开发侧 | 新增快捷控制台、直播点歌台、HUD 解锁工具条与拖拽吸附、向导成功反馈；不破坏既有功能/权限/队列/HUD 绿幕透明穿透/低占用约定；无阻断、无高优先级缺陷；面板/列表布局与对比度正确 | `src/MusicToppin/QuickControlPanel.cs`（新增）、`LiveConsoleForm.cs`（新增）、`HudEditToolbar.cs`（新增）、`TrayApp.cs`、`HudForm.cs`、`WizardForm.cs`、`UiTheme.cs` | 三轮独立 code review + 增量复核 + WinForms 离屏渲染/行为断言 + `run-tests.ps1` + `build.ps1` | 首轮 1 阻断/多项高、中；已全部返修并复核 |
| T-108b | v1.11.8 发布与文档/手册/截图更新 | 已完成 | 开发侧 | 发布 v1.11.8（Latest、非 draft/prerelease、target `main`），资产 `MusicToppin-Setup.exe` + `manual-v1.11.8.pdf`；README/CHANGELOG/docs/手册同步新功能、体积与截图 | 版本文件、`CHANGELOG.md`、`README.md`、`docs/manual/build_manual.py`、`docs/screenshots/{quick-panel,live-console,hud-edit-toolbar}.png` | `run-tests.ps1` + `build.ps1` + PyMuPDF 校验 + API digest 核对 | Setup SHA256 `2F9E730BE01196D9DA3F6C739DFF47C98D007F3D4CEAD20652BD8CF57B0F8B15`；`manual-v1.11.8.pdf` SHA256 `5F861C07E8CA5E23A5C60899A0CC5F6AB7864D5BB7B3D97AC4742601B14186CB` |

### T-108 首轮三方独立 code review 结论（0 可放行，均判需返修）
- **R1（快捷控制台专项）**：H1 激活态开关在霓虹青/薄荷绿/紫罗兰/暖金下固定白字对比度仅 2.09–3.5:1，圆点/边框同色不可辨；M1 数值文字构造时固定旧 Accent 且自定义深色不可读；M2 面板打开期间外部音量/透明度变化不回填、关闭可能旧值覆盖；M3 守望先锋样式下「显示浮窗」「OBS 叠加层」是死开关且无禁用说明；M4 大量字体/计时器未释；M5 音量滑块未设 `SnapOnDrag`；M6 `AutoScaleMode.None` 高 DPI 适配问题；L1 剪贴板异常误报未开启；L2 Esc/Deactivate 保护；L3 FormClosed sender；L4 未用成员/可访问性；L5 弱化文字/深色主题；L6 退出释放顺序；L7 防御性 null/异常。顺带发现启动时未显示工具条、工具条 Click 内自毁风险、工具条字体泄漏。
- **R2（直播点歌台专项）**：**B1 阻断**——当前播放 `_npTitle/_npSub` 透明标签锚点越界且 z-order 压住停止/重播/切歌按钮，默认与最小窗口均不可点/不可见；H1 右栏状态与点歌反馈标签同源溢出，`AutoEllipsis` 失效并硬裁切；H2 队列表头「状态」与内容「置顶」不符、固定列宽导致默认表头白块/30 条白色纵滚动条/最小窗口白色横条并裁掉列；H3 最小 780×480 实时弹幕区仅 21px、权限下拉截断；H4 拖动排序后按旧索引选中错行，后续移除/移动可能作用到错误歌曲；M1 裸 `BV号` 等快捷点歌解析失败仍显示 ✓；M2 异步预览回填歌名后待播列表未刷新；M3 权限区 `Resize` 混用未缩放常量导致 125% 重叠，默认窗口 768p@125% 可能超出工作区；L1–L6 字体/计时器、快照空值、下拉索引防御、重入/重复刷新、Reconnect 房间优先级、「置顶」语义。
- **R3（HUD 工具条与回归）**：高-1 `SyncEditToolbar` 在启动未锁、空闲自动隐藏/自动显示、`SetHudVisible` 提前返回等路径漏同步；高-2 工具条未排除离屏/遮挡采集，违反“主播屏幕看不到”的既有承诺；中-1 拖拽吸附在窗口大于工作区/跨 DPI 屏/光标与窗口不同屏时会跳到工作区外，阈值未按 DPI 缩放；中-2 工具条（及快捷面板）未适配高 DPI；中-3 新增窗体字体 GDI 泄漏；中-4 文档/体积/功能未同步（须升版本）；低-1 快捷面板操作未刷新 `TouchInteraction`；低-2 向导守望先锋分支缺成功反馈；低-3 计时器只挂 FormClosing。

### T-108 返修内容（全部落实）
1. `QuickControlPanel.cs`：`QuickToggleTile` 按最终底色 `TextOnAccent(bg)` 选标题/副标题/圆点颜色、激活边框混合 `AccentTextOnSurface`；数值文字用 `AccentTextOnSurface` 并在 `RefreshState` 刷新；`_syncingSliders` 回填外部音量/透明度，`OnFormClosed` 检测到外部新值时不回写旧滑块；style 3 下浮窗/叠加层卡片 `Blocked` 灰化/拦截并显示「由浏览器源显示」「守望先锋必需」；音量 `SnapOnDrag=true`；改 `AutoScaleMode.Dpi + 96DPI` 并在 `OnShown` 重定位；`_ownedFonts` + `Dispose` 释放字体/计时器（`UiButton` 新增 `_baseFont` 并释放）；`_closing`/Esc 处理；`CopyOverlayUrlSilent` 三态错误文案；移除未用成员、补 AccessibleName/Role；回调支持 HUD `TouchInteraction`。
2. `LiveConsoleForm.cs`：`LayoutNpCard` 按 `npActions.Width` 算标题/副标题宽度并 `BringToFront`；`AddStatusRow`/`_reqFeedback` 按父容器 resize 设宽并保留 `AutoEllipsis`；`FitColumns` + `QueueFitColumns` 让 `歌曲` 列弹性铺满（`HandleCreated/ClientSizeChanged/Resize` + 延后一帧 + `ShowScrollBar(SB_HORZ,false)` 清除动态缩小时残留横向滚动条），表头「状态」→「置顶」；默认 `ClientSize=920×544`、`MinimumSize=820×560`、`OnLoad` 按工作区夹取；权限区布局常量改 `Dp()`；`ReloadQueue(preferred)` 按 `QueueItem` 引用保持选中并防重入，拖动/移动/移除均选对项；`SubmitLocalRequest` 改 `Func<string,string>` 返回真实错误/成功并只在成功清空输入；权限下拉索引防御、实时弹幕按整行数滚到底（修复初次打开不回底与最小窗口末行半裁切）、快照空值/Tick 异常保护、计时器 `OnShown` 启动与 `Dispose` 释放；字体 `_ownedFonts` 释放；保留原生纵向白色滚动条为已知系统控件视觉限制（与 QueueManager/LiveStatus 一致）。
3. `HudEditToolbar.cs` / `HudForm.cs` / `TrayApp.cs`：工具条改 Dpi 缩放并释放字体；`EditToolbarAllowed` 排除离屏/遮挡状态；`SyncEditToolbar` 集中到 `ShowHud/HideHud`、`SetHudVisible` 各分支、`ToggleOccluded`、`SetOffscreenEnabled`，并补 `MoveHudTo` 位置菜单退出离屏路径；拖拽吸附用 `Screen.FromRectangle(candidate)`、阈值按 `DeviceDpi/96` 缩放、超工作区方向不吸附；快捷面板打开期间作用于 HUD 的回调刷新 `TouchInteraction`；`ExitApp` 先关闭面板/工具条/直播台再释放播放器/弹幕；`UpdateQueueMenu`/`_queue.Changed`/预览回填统一刷新直播台；本地 BV 号等补「点歌」前缀并返回真实结果（含 Spotify 异步路径规避旧结果误报）；`ReconnectLive` 优先当前房间，无房间调起连接框。
4. `UiTheme.cs`：`MakeHeader` 标题/副标题字体改静态共享，避免每次开窗新建泄漏；`UiButton` 释放构造字体。
5. `WizardForm.cs`：提取 `FlashApplySuccess()`，守望先锋模式应用后同样显示绿态/✓ 反馈（1.6s Timer 关闭/Dispose 释放）。

### T-108 增量复核与本地验证记录
- **增量复核**：R1 **可发布**（H1/M1–M6/L1–L6 与顺带发现均 PASS，仅余低优先自定义深色圆点/滑块填充、防御性 null/异常、键盘可访问性等建议）；R3 **仍需返修**仅 `MoveHudTo` 位置菜单退出离屏漏同步一行 + 低项 Spotify 异步反馈/行尾空白（均已修复）；R2 **仍需返修**仅实时弹幕初次不回底/最小窗口末行半裁切（已修并本地复测 `TopIndex` 与整行显示）、原生白色纵滚动条（保留为已知限制）、若干低残留（已修 `MakeHeader` 字体与 `Dispose` 顺序）。
- **测试/构建**：`run-tests.ps1` **551 项通过 / 0 失败**；`git diff --check` 通过；`build.ps1` 版本一致性 `1.11.8` 通过：`MusicToppin.exe` **828,928 字节（809.5 KB，FileVersion 1.11.8.0）**，`MusicToppin-Setup.exe` **1,665,024 字节（1626 KB）**。
- **行为/渲染断言（WinForms 实测）**：快捷面板外部改音量关闭不覆盖（`vol=45 commit=0`）、`RefreshState` 回填滑块并清 dirty；直播台当前播放标签 `Right=233 < actions.Left=243`，状态标签 `Right=399 ≤ 卡片 413`，反馈标签 `Right=445 ≤ 面板 447`；默认/30 条/最小窗口 `columnsTotal == ClientSize.Width`、无横向滚动条（动态从 920 拖到 820 后 `HSCROLL=False`）；移动第 3 首到队首后仍选中同一 `QueueItem`、移除的是当前选中项；12 条实时弹幕默认 `TopIndex=7`、最小窗口 `TopIndex=8` 与可见整行数一致；快捷面板 4 种主题/守望先锋禁用态截图人工看图通过。
- **截图/文档**：新增 `docs/screenshots/quick-panel.png`（372×520）、`live-console.png`（936×583）、`hud-edit-toolbar.png`（304×38）；README/CHANGELOG/docs 同步为 `1.11.8`、主程序约 `809.5 KB`、安装包约 `1626 KB`；手册升级到 `1.11.8`，在 04 章新增快捷控制台/直播点歌台/编辑工具条与拖拽吸附说明及并排截图，新增向导应用成功反馈说明；重出 `直播点歌机使用说明_v1.11.8.docx`（941,679 字节，SHA256 `DA98007CD4D2E5C57BE6462342EA2B4916805979D47BE553627319F71FEAB7CE`）与 PDF（**24 页、0 稀疏页** 每页均 ≥324 字符，关键词齐全、旧文案零残留，1,142,740 字节，SHA256 `5F861C07E8CA5E23A5C60899A0CC5F6AB7864D5BB7B3D97AC4742601B14186CB`），`git rm` 旧 `v1.11.7` DOCX/PDF。
- **发布记录**：tag `v1.11.8`（`main` 发布提交），Release `https://github.com/EonloveL/D-music_toppin/releases/tag/v1.11.8`（Latest、非 draft/prerelease、target `main`，资产 `MusicToppin-Setup.exe` + `manual-v1.11.8.pdf`）；Setup SHA256 `2F9E730BE01196D9DA3F6C739DFF47C98D007F3D4CEAD20652BD8CF57B0F8B15`，`manual-v1.11.8.pdf` SHA256 `5F861C07E8CA5E23A5C60899A0CC5F6AB7864D5BB7B3D97AC4742601B14186CB`。
- **已知限制/待真机确认（不阻塞发版）**：100% DPI 下渲染与行为已核对；125%/150% 高 DPI 真实桌面截图、快捷面板/编辑工具条实际观感、真机托盘左键/双击与离屏/遮挡切换、快捷点歌 Spotify 异步提示需真机确认；原生白色纵向滚动条按既有 QueueManager/LiveStatusForm 口径保留；v1.11.6/1.11.7 遗留真机多观众投票、离开跳过 TTL、SC 豁免与深色弹窗手测继续列入手测待办。

## 批次 T-107（2026-12-22）：Antigravity 侧 UI 美术改动的 code review、debug、手册与发布

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件 | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-107a | UI 美术改动功能与稳定性 review + debug | 已完成 | 开发侧 | 不破坏既有功能/权限/投票/队列逻辑；弹窗无白底浅字不可读、无文字裁切/重叠、子菜单深色可读、勾选状态准确；GDI 资源不随交互泄漏；滑块/下拉/列表交互等价；任务栏歌词穿透与透明度、HUD 绿幕与 alpha 不被破坏；低占用无新增后台计时器 | Neon 工作区改动：`UiTheme.cs`（新增）、`WizardForm.cs`、`TrayApp.cs`、`HudRenderer.cs`、`TaskbarLyricsForm.cs` 等 16 文件 | 三次独立 code review + WinForms 离屏渲染截图人工核查 + `run-tests.ps1` + `build.ps1` | 已全部返修并本地验证；接手时预览进程 `build\app\MusicToppin.exe` 锁输出已关闭 |
| T-107b | v1.11.7 发布与手册/文档更新 | 已完成 | 开发侧 | 发布 v1.11.7（非 draft/prerelease、Latest、target `main`），资产含 `MusicToppin-Setup.exe` + `manual-v1.11.7.pdf`；手册重截深色截图并修正历史文案；README/CHANGELOG/docs 版本与体积同步 | 版本文件、`CHANGELOG.md`、`README.md`、`docs/manual/build_manual.py`、`docs/screenshots/{wizard,live-status,update}.png` | `run-tests.ps1` + `build.ps1` + PyMuPDF 校验 + API digest 核对 | Setup SHA256 `53F16B9B18406ED71293C1FC4B9C2C930A9D49D89A8EAD30094ECA72D725622C`；`manual-v1.11.7.pdf` SHA256 `CAF6BE546AE9FFAC59CF6D2B4FB67BD2EC1EB7D3B90CB19C6499554F2C6A3047` |

### T-107 首轮三方独立 code review 结论（对象：Neon 工作区改动，0 阻断）
- **R1（`UiTheme` 专项）**：高-1 `UiButton` Primary 白字配亮 Accent 对比度仅 1.54–2.66，需按 `RelativeLuminance >= 0.1791` 自动选深字/白字；高-2 `StyleComboBox` 收起态原生白框/浅灰箭头/黑箭头，`DrawItem` 未防 `e.Index >= Items.Count` 会抛越界，且 `ComboBoxEdit` 态误画强调竖条/失焦变灰，并提供完整 `UiComboBox` 实现；中项 `UiSlider` 丢失捕获/失焦未复位 `_dragging`、未按下滑过改值。
- **R2（弹窗/菜单集成）**：`UpdateDialog` 新增 `AcceptButton = _primary` 会让启动自动更新/阅读说明时按 Enter 直接下载安装重启；`UiSlider` 键盘 Up/Down/PageUp/PageDown 方向与原版 TrackBar 相反且缺 Home/End；`QueueManagerForm` 列总宽不足导致表头白块、长队列纵滚动条出现时底部弹出白色横滚动条，末列名「状态」与内容不符；`SnapOnDrag` 应仅音量开启。
- **R3（HUD/向导/手册）**：向导「弹幕点歌」权限卡 `policyGroup` 下拉框压住 `_requestHint/_skipHint` 上半截、默认文案折 2 行被裁；`ClientSize(920,694)` 在 768p+125% DPI 外框出屏；`SelectTab` 每次新建字体不释放；`HudRenderer.DrawCard` sheen 条件 `fill.A < 255 || fill.G != 255` 恒真（绿幕/灰卡也画高光）、4 处 `g.Clip` 未及时释放；`PlayerCheckForm`/`PromptDialog` 长文字缺 `AutoEllipsis`；手册历史文案与截图清单（重截 `wizard.png`、`live-status.png`，建议重截 `update.png`，修正立即更新/显示浮窗/颜色与权限路径/页面版本日志关键词等）。
- **直播画面安全（R3 逐像素对比通过）**：绿幕/透明/点击穿透/光晕同心/进度条不重叠均未被破坏，无新增后台计时器；`HudRenderer` 的 `DrawCard`/`Region` 修复仅在原有绘制路径上收敛 sheen 条件和释放方式。

### T-107 返修内容（工作区全部落实）
1. `UiTheme.cs`：加入 `UiComboBox : ComboBox`（`OnDrawItem` 统一绘制 + `WndProc` 覆盖 `WM_PAINT/WM_NCPAINT/WM_PRINT/WM_PRINTCLIENT`，`PrintWindow` 使用 `m.WParam` HDC，`SmoothingMode.None` 外框；`LyricStyleForm._animation` 与 `WizardForm._requestPolicy/_skipPolicy` 改用 `new UiComboBox`，`StyleComboBox` 不再额外订阅 `DrawItem`）；`UiButton` 主按钮按 `Luminance >= 0.1791` 选择深色字/白字，hover/pressed 分档、焦点环随文字色，`AccentHover` 混白改 0.12，`Accent` 局部读取；`AccentTextOnSurface` 供深色面板强调色数值文字过暗时自动提亮（`LyricStyleForm/OpacityDialog/VolumeDialog/HotkeyDialog`）；`UiSlider` 捕获/失焦复位、左键检查、Min/Max 互夹、Wheel 设 Handled、`IsInputKey` 与 `OnKeyDown` 对齐原生 TrackBar（↑/PageUp 减、↓/PageDown 增、Home/End）、`SnapOnDrag` 默认 false 仅 `VolumeDialog` 开启；`WrapInput` 背景改 Transparent、Padding `(10,8,10,8)`；禁用菜单勾选圆点改 `TextMuted`。
2. `WizardForm.cs`：权限卡按 R3 坐标表重排（`policyGroup (0,302,432,176)`、`_requestPolicy(100,28)`、`_requestHint(100,61,316,20)`、`_skipPolicy(100,87)`、`_skipHint(100,120,316,20)` 等），case 1 文案改单行短句；`ClientSize(920,684)`、`header` 80、`tabBar` 40、`OnLoad` 按工作区顶部兜底；共享 `_tabFontNormal/_tabFontBold` 并在 `Dispose` 释放；标签支持左右方向键切页；右栏 478 / `commandHelp` 436、`_steps` Y=28。
3. `UpdateDialog.cs`：删除 `AcceptButton = _primary`，保留 `CancelButton = _secondary`（Esc=稍后）。
4. `QueueManagerForm.cs`：列名「状态」→「置顶」；新增 `FitLastColumnWidth()`（`HandleCreated`/`ClientSizeChanged` + `_adjustingColumns` 防重入，最小 40）铺满末列，消除表头白块与纵向滚动条触发的底部白横条；未对 ListView 本体调用 `SetWindowTheme`。
5. `HudRenderer.cs`：`DrawCard` 增加 `bool green = false`，sheen 条件改 `!green && accent`（`Draw`/`DrawPrevCard` 两处调用点更新）；4 处 `g.Clip` 改 `using (var old = g.Clip)`。
6. 其余：`PlayerCheckForm._status`、`PromptDialog` 提示 label 启 `AutoEllipsis`；`TrayApp.ApplyTheme` 末尾刷新非模态 `_queueManager`。

### T-107 本地验证与发布记录（2026-12-22）
- **测试/构建**：`run-tests.ps1` **551 项通过 / 0 失败**；`build.ps1` 版本一致性 `1.11.7` 通过，`MusicToppin.exe` **788,992 字节（770.5 KB，FileVersion 1.11.7.0）**，`MusicToppin-Setup.exe` **1,649,664 字节（1611 KB）**。
- **交互断言（WinForms 实测）**：`UiSlider` 键盘实测 `up=45 / down=55 / pgup=40 / pgdn=60 / home=0 / end=100`，释放鼠标捕获后未按键移动值不变（与按下瞬间一致）；`UpdateDialog.AcceptButton == null` 且 `CancelButton != null`；`PrintWindow(PW_RENDERFULLCONTENT=2)` 渲染人工看图确认：向导 tab0/tab1 无重叠裁切、下拉框收起态无白框、7 套 Accent（含霓虹青/薄荷绿/紫罗兰/暖金/纯白/纯黑）Primary 按钮文字清晰、队列 5/30 项无表头白块与底部白横条、Prompt 圆角输入框正常。
- **增量复核说明**：曾向三位原审查员会话发起增量复核，但三者均触发审查侧外部模型 5 小时用量上限未返回；全部返修项已由上述本地断言、截图与代码逐项核对覆盖。如评审侧额度恢复，可在此基础上补一次只读复核。
- **手册/文档**：重截并覆盖 `docs/screenshots/wizard.png`（926×713）、`live-status.png`（586×589）、`update.png`（546×389），其余 HUD/安装/叠加层截图未动；`build_manual.py` 版本 `1.11.7`、体积 `约 1611 KB`/`约 770.5 KB`，历史错误文案全部修正（立即更新/显示浮窗/颜色→背景透明度→自定义/弹幕权限完整路径与通过票数/`ow page: loaded`/直播间状态…省略号/向导四标签说明）。Word COM 导出 PDF：`直播点歌机使用说明_v1.11.7.pdf` **1,059,027 字节**，SHA256 `CAF6BE546AE9FFAC59CF6D2B4FB67BD2EC1EB7D3B90CB19C6499554F2C6A3047`；DOCX **876,630 字节**。PyMuPDF 校验 **23 页、0 空白/孤行页（每页均 ≥127 字符）**、新关键词全在、旧文案零残留；人工看图确认封面、p6 向导图、p8 日常操作、p11-12 权限表、p14 状态窗、p16/17 更新与日志说明、p21 性能表、p22 速查卡排版正常；`git rm` 旧 `v1.11.6` DOCX/PDF。
- **README/docs 同步**：README 版本/手册链接更新为 1.11.7、补深色 UI 与向导四标签说明、文件树新增 `UiTheme.cs`、修正「显示浮窗」与体积；`CHANGELOG.md` 新增 v1.11.7 段；`docs/distribution.md`、`v2-architecture.md`、`v2-handoff.md` 版本与体积同步为 1.11.7 / 1611 KB / 770.5 KB。
- **发布**：tag `v1.11.7`（打在 `main` 发布提交），Release `https://github.com/EonloveL/D-music_toppin/releases/tag/v1.11.7`（非 draft、非 prerelease、Latest、target `main`，资产 `MusicToppin-Setup.exe` + `manual-v1.11.7.pdf`）；Setup SHA256 `53F16B9B18406ED71293C1FC4B9C2C930A9D49D89A8EAD30094ECA72D725622C`，`manual-v1.11.7.pdf` SHA256 `CAF6BE546AE9FFAC59CF6D2B4FB67BD2EC1EB7D3B90CB19C6499554F2C6A3047`。
- **待真机确认（不阻塞发版）**：新深色弹窗/托盘菜单在真实桌面上的观感、高 DPI 小屏（1366×768@125%）向导显示、各功能弹窗真实操作（滑块透明度/音量拖动、队列管理拖动排序、更新提示按钮）；v1.11.6 遗留真机多观众投票、离开跳过 TTL、SC 豁免 smoke 继续列入手测待办。

## v1.11.5 批次任务（T-101～T-105 历史记录；其中 T-101/T-102 的切歌与投票规则已被下方 T-106 取代）

| ID | 标题 | 状态 | 负责人 | 验收标准 | 涉及文件 | 验证方式 | 阻塞/备注 |
|---|---|---|---|---|---|---|---|
| T-101 | 非管理观众只能切自己点且正在播放的歌 | 已完成 | 开发侧 | 非房管仅在当前**已起播**队列项属于自己（非零 UID 相等）时可切；默认 `SkipRequester`；Schema<6 只把 `SkipAll(0)` 迁到 1，保留显式 `SkipAdmin(2)/SkipOff(3)` 不放宽；纯函数 `EvaluateSkip` 覆盖解析过渡/切歌 N/关闭策略 | `src/MusicToppin/Danmaku.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/VoteSkipTests.cs`、`tests/DanmakuTests.cs` | `run-tests.ps1` | 3 方独立复审均「可发布」；待用户确认发版及真机弹幕抽测 |
| T-102 | 切歌投票机制检查与加固 | 已完成 | 开发侧 | 投票默认关闭；菜单文案按实际生效显示（仅点歌人开启才提示覆盖；仅房管/关闭提示不生效；所有人提示投票不触发）；换歌/切策略/换房间/达阈值/手动重播清零，同房间短暂断连重连保留；「切歌 N」不进投票；拒绝/过渡期提示 3s 限流 | `src/MusicToppin/VoteSkipTracker.cs`、`src/MusicToppin/Danmaku.cs`、`src/MusicToppin/TrayApp.cs`、`tests/VoteSkipTests.cs` | `run-tests.ps1` | 开启投票会覆盖「仅点歌人」限制，菜单与 README 已明示 |
| T-103 | 每人队列上限（含正在播放），默认 3，可自定义 | 已完成 | 开发侧 | `Current` + `_items` 同观众计数（UID 优先、无 UID 昵称 trim 忽略大小写兜底），默认 3；菜单初始非空且点击即时刷新；`TakeNext`/`RestoreCurrent` 在 `Current` 非空时不覆盖；豁免：付费 SC、升级恢复、本地测试 | `src/MusicToppin/RequestQueue.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/RequestTests.cs` | `run-tests.ps1` | **付费 SC 豁免每人上限**口径已获两位复审员认可，README/注释/单测统一；待向用户确认。手动「上一首」前进暂存栈不计入 |
| T-104 | 点歌人不在直播间播放时跳过，临时离开播放时已回来不跳过 | 已完成 | 开发侧 | `AwaySkipPolicy`：开关开 + `IsConnected` + `LiveStatus==1` 才启用；支持 `DANMU_MSG`、`INTERACT_WORD`、`INTERACT_WORD_V2`(protobuf)、`SEND_GIFT`、`SEND_GIFT_V2`(protobuf)、`GUARD_BUY`、`ENTRY_EFFECT`、SC（排除撤回）；严格 UID 优先；起播前终判；未观测保守不跳；默认 TTL **30 分钟**（用户最终确认，预设 10/15/30/60/90，可调 3–120） | `src/MusicToppin/ProtobufWire.cs`（新增）、`src/MusicToppin/Danmaku.cs`、`src/MusicToppin/ViewerPresenceTracker.cs`、`src/MusicToppin/Settings.cs`、`src/MusicToppin/TrayApp.cs`、`tests/ViewerPresenceTests.cs` | `run-tests.ps1` + 真实/合成 protobuf 单测 + 复审员 10 万次模糊测试 | **平台限制**：B 站不推普通离场、在线榜仅前 100 且离场不剔除；用户已知悉并接受 TTL=30 下安静超时未说话观众会被跳；真机多观众 smoke 列入手测待办 |
| T-105 | 点歌列表点歌人/歌曲错位与编号一致性 | 已完成 | 开发侧 | 当前行与待播行统一来自 `QueueItem`；待播 1..N 与「切歌 N」一致；垂直居中；`qSig` JSON 序列化防碰撞；迟到 `Preview` 在 UI 线程原子拒绝覆盖已 `ApplyResolved` 项；历史回退重解析同步字段；`PageVersion=13`（v1.11.4 基线为 12，升级自动 reload 一次） | `src/MusicToppin/QueueListSnapshot.cs`、`src/MusicToppin/RequestQueue.cs`、`src/MusicToppin/OverlayServer.cs`、`src/MusicToppin/TrayApp.cs`、`tests/QueueListSnapshotTests.cs`、`tests/OverlayTests.cs` | `run-tests.ps1` + `build.ps1` + Node VM | 复审员 WinForms 200 组线程顺序仿真与 Node VM v12→v13 升级闭环独立验证通过 |

## 追加批次 T-106（2026-12-22）：按用户澄清修正 T-101/T-102 切歌与投票规则

> 背景：v1.11.5（`7fd724f`）发布后，用户指出 Release 中「切歌权限收紧 / 投票切歌默认关闭」的描述与开发理解有误。经多轮对话澄清，用户最终明确确认了以下规则（**本节为 T-101/T-102 的最新权威验收依据，替代下方旧记录中的规则口径**）。

### 用户确认原话摘录（验收第一手依据）
1. 「对所有非房管统一就是——当前正在播的歌是自己点的就能切，别人的歌不能切但是可以计票的，对于默认歌单一样的逻辑生效的。你只需要计数有多少用户单独发送了『切歌』，在播放周期内满足设置数量的用户投票就切歌。保留房管/关闭。关闭就是没人允许切歌同样的投票切歌也不开启，仅房管模式其实不影响投票切歌，房管切歌就一定能切，其他用户满足票数也可以切。」
2. 「错了。房管模式下点歌人自己也能切自己点的歌。」
3. 「区别应该是开不开启观众投票切歌。另外其实还有全部用户可以随意切歌的切歌模式。切歌模式和点歌权限管理应该分开设置。就是点歌的设置和切歌的设置可以按需求组合（逻辑不冲突的情况下）所有人保留，这个是没有切歌鉴权的情况。严格只认『切歌』，管理员可以指定任意编号提前切歌（移除待播列表），点歌用户只可以指定移除/切歌自己点的歌曲。（在对应设置下）默认5票」
4. 对开发整理后的最终四档表（仅点歌人=投票关、仅房管=投票开，两档直切规则均为房管+点歌人可直切）与「切歌 N=移除待播第 N 首（非提到马上播）、原撤回保留原规则」的确认：用户回复「1. 是的」「2. 对」，并同意作为 **v1.11.6** 发布并同步手册与 Release 说明。

### 任务表（状态随 review 推进）
| ID | 标题 | 状态 | 负责人 | 验收标准（严格对照上方用户原话） | 涉及文件 | 验证方式 | 备注 |
|---|---|---|---|---|---|---|---|
| T-106a | 四档切歌模式与投票开关绑定（与点歌权限解耦） | 已完成 | 开发侧 | `仅点歌人(1)`=默认，房管/点歌人（当前已起播自己歌）直切、非点歌人拒绝不计票（投票关）；`仅房管(2)`=房管直切、点歌人也能直切自己的歌，其他非点歌人（含默认歌单场景）发「切歌」计票满票切（投票开）；`所有人(0)`=无鉴权人人直切；`关闭(3)`=含房管在内都不能弹幕切、不投票。点歌权限 `RequestPolicy` 不受影响独立组合 | `Danmaku.cs`（`CanSkip`/`IsVoteSkipActive`/`EvaluateSkip`）、`TrayApp.cs`、`Settings.cs`（Schema 7）、`WizardForm.cs` | `run-tests.ps1` 四档矩阵单测 | 取消独立 `VoteSkipEnabled` 开关参与逻辑（保留字段兼容注册表读写）；`IsVoteSkipActive` 仅 `SkipAdmin` 为 true |
| T-106b | 投票计数与严格「切歌」触发 | 已完成 | 开发侧 | 只累计单独发送「切歌」（仅去首尾空格，正文严格为「切歌」二字）的用户；同播放周期内去重（1 人 1 票），默认 5 票满票切当前歌；换歌/手动重播新周期清零，未换歌短暂断连保留；切歌触发词不含「换歌/下一首/跳过/切歌吧/切歌！」 | `Danmaku.cs`（`IsPlainSkipCommand`）、`VoteSkipTracker.cs`、`TrayApp.cs`（`TryVoteSkip`/`PushOwnState`/`StopOwnPlayback`） | `run-tests.ps1` | 通过票数默认 5（`Settings.VoteSkipThreshold`），菜单 3/5/8/10 预设（代码夹取 2–20） |
| T-106c | 「切歌 N」改为移除待播第 N 首（保留原撤回） | 已完成 | 开发侧 | `切歌 N` 把待播列表第 N 首（与列表待播编号 1..N 一致，不含 ▶ 当前行）用 `RemoveAt(N)` 移除，不打断当前播放（不 Move、不 SkipAsync）；房管可移除任意 N；非房管只能移除自己点的第 N 首（`IsOwner` 非零 UID 匹配），不能移别人的也不计票；`SkipOff` 下禁用；3 秒防刷；原 `TryHandleRemoveCommand`（撤回）逻辑不改 | `Danmaku.cs`（`TryParseSkipToPosition`/`EvaluateSkipToRemove`）、`TrayApp.cs` | `run-tests.ps1` 权限矩阵+真实队列集成 | 「在对应设置下」落实为：`SkipOff` 禁用，其余三档执行「房管任意 N、非房管限本人 N」；原「撤回」仍走 `RemovePolicy` |
| T-106d | v1.11.6 发布与文档/手册/Release 说明更新 | 已完成 | 开发侧 | 三次独立 review 通过后 bump 1.11.6、CHANGELOG 定版日期、重出 v1.11.6 PDF/DOCX 手册并替换 v1.11.5 手册文件、同步 README/各 docs 测试数与版本、合并 `main`、打 `v1.11.6` tag、发非 draft/prerelease Latest Release（Setup + `manual-v1.11.6.pdf`），并在 v1.11.5 Release 正文顶部加注说明规则已由 v1.11.6 修正 | 版本文件、`CHANGELOG.md`、`README.md`、`docs/manual/build_manual.py` | `run-tests.ps1` + `build.ps1` + API digest 核对 | 用户已确认发 v1.11.6 并同步手册与 Release 说明；v1.11.5 Release 加勘误注便于已看到描述的人理解 |

### T-106 首轮三方独立 review 与返修记录（2026-12-22，初版对象 `c2e83d0`）
- **三位独立审查员对运行时代码一致认定无逻辑阻断**：R1（规则/迁移/菜单）与 R2（投票执行链/默认歌单）结论「可发布（非阻断建议）」；R3（移除待播/回归/独立验证）独立编译复跑 **544/0**、720 组 `EvaluateSkipToRemove` 反射组合遍历 0 不一致、确认弹幕分发/撤回/点歌零互穿，但抓出 2 个用户可见文案中项（M1、M2），故综合判「需返修」。
  - **M1**：`README.md:90` 当前弹幕指令表仍写「切歌 3 = 切到待播队列第 3 首」，与实际删除待播行为相反，有误导删除风险。
  - **M2**：向导 `_skipHint`（固定 `316×34`）「仅房管」57 字文案折成 3 行，第 3 行「当前歌（含默认歌单）。」被裁掉。
- **返修内容（全部落实并本地验证）**：
  1. 修 M1：`README.md` 第 90 行拆为 `切歌` 与 `切歌 3（切歌 N）` 两行，明确切歌 N 是移除待播、不打断当前、权限与禁用条件；v1.10.5 历史段加历史行为注。
  2. 修 M2：向导标签改「切歌模式」，下拉项统一口径，四条 `_skipHint` 改单行短提示（不动固定坐标）；用 WinForms `TextRenderer`（9.5pt YaHei、316 宽）实测四条全部 `h=19px`（约 139–197px 宽），零裁切且天然突出「投票关/投票开」区别。
  3. 修 L2 菜单路径：向导底部与手册撤回路径均改为「弹幕点歌 → 弹幕撤回」，并写清本页只改点歌/切歌。
  4. 编号解析收紧与 bug 修复：`SkipToPositionRegex` 收紧为 `^切歌\s*(?:第\s*(\d{1,3})\s*首|(\d{1,3})\s*首?)$`（只收 `切歌3/切歌 3/切歌3首/切歌第3首`，不收 `切歌第3`）；改正过程中出现 `Groups[1]` 非捕获导致解析空串的问题，被新增正则单测当场拦截修复，双捕获组取成功组。
  5. 抽生产共用纯方法 `DanmakuPermissions.ExecuteSkipToRemove`（取 `Items[N-1]` 的 owner → `EvaluateSkipToRemove` → 仅 `Remove` 才 `RemoveAt`），`TrayApp` 直接调用该方法，消除测试手抄 `RemoveAt` 的覆盖假信心。
  6. 移除防刷独立时间戳 `_lastSkipRemoveUtc`（不与直切/投票共享 `_lastSkipCommandUtc`），命中 3s 防刷给 `_lastSkipNoticeUtc` 限流 toast 与 `_lastRequestResult`，不静默吞指令；拒绝分支不占执行防刷。
  7. 其他非阻断项顺手修：`PushOwnState` 投票周期 key 维护前移到 `_service` 判空之前（请求者字符串提前算好复用）；`SkipDeniedMessage(SkipRequester)` 改为「普通观众只能切自己点且正在播的歌；房管可以切全部」；投票菜单关闭文案去叠字；`README`/向导「仅房管」直切条件补「当前正在播」；`Danmaku.cs` 旧四档注释同步。
  8. 测试补强：替换原弱 5 票循环为「默认阈值 5 前 4 票不达、重复票不加、第 5 票达阈值、显式 Reset 后重投为 1」；补 `"点歌 切歌"`/`切歌第3` 等关键字负例、`EvaluateSkip` 矩阵 `NeedPlayback`/`Disabled`/`Deny` 与非法 policy 防御及提示非空；`ExecuteSkipToRemove` 在真实 `RequestQueue` 上验证非本人拒绝队列不变、本人删对、关闭与越界不移除、房管任意删且 `Current` 不变。
  9. 手册 `build_manual.py`：逐处清理 R1/R3 列出的全部旧文案（`切歌`/`切歌 3` 表、权限表四档与撤回路径、投票切歌行、两段投票说明、`切歌 N` 与播放状态无关说明、速查卡 3 行），版本 `1.11.6`、体积 `约 745.5 KB`/`约 1600 KB`；并给 `05 弹幕点歌` 单独补 `page_break_before=True`（试过全局 `Heading 1` 分页会产生空白页/孤行页，已回退并改为单章分页）。
- **返修本地验证**（Windows PowerShell 5.1）：
  - `run-tests.ps1` → **551 通过 / 0 失败**。
  - `build.ps1` → 版本一致性 `1.11.6` 与 payload 校验通过；`MusicToppin.exe` `FileVersion=1.11.6.0`、763,392 字节（**745.5 KB**），`MusicToppin-Setup.exe` 1,638,400 字节（**1600.0 KB**）。
  - 手册重出 `docs/直播点歌机使用说明_v1.11.6.docx` + Word COM 导出 PDF（1,022,752 字节，替换并 `git rm` 旧 `v1.11.5` PDF/DOCX）：PyMuPDF 校验 **23 页、无任何 <80 字符空白/孤行页**、新规则关键词齐全、旧规则句（顶上来并切过去/需手动开/覆盖仅点歌人限制）零残留；人工看图确认第 11 页章首与表格排版干净。
  - 当前 Setup SHA256：`A0EF4D98A24425373EF71E15B0F9A43FB2974A29D7040E72D3C1A3BFD0239C4C`；PDF SHA256：`35F5DED5DF99C03DF714AB39288424FA8822383A2D919431201F9F99F9708C88`（最终发布提交若只改 `COLLAB.md` 等不入 payload 的文档，哈希不变；发布前会再核对）。
- **增量复核结果（对象返修提交 `bae62c1`）**：三位原审查员复核结论**全部 `可发布`、无阻断/高/中遗留、无新 bug**：
  - R1 复核：L1–L6 与手册 8 处全部核验已修复，PDF/DOCX 提取双查旧句 0 命中，对生产 `ExecuteSkipToRemove` 做 **3000 组随机组合反射测试 0 不一致**，正则捕获组反射实测全部正确。
  - R2 复核：新发现阻断/高/中/低问题 **0/0/0/0**，确认正则双分支互斥、key 前移等价、独立防刷不连切不误删、测试断言真实。
  - R3 复核（原判需返修者）：M1、M2、L2 全部确认已修复，独立编译复跑 **551/0**，PyMuPDF 实测 PDF 23 页最少 163 字符/页、SHA256 与记录一致、页眉无 v1.11.5 残留。
- **v1.11.6 发布记录（复核全部通过后执行）**：
  - 发布内容只追加测试注释/Markdown 对齐（不改 `src/`、不重跑 `build.ps1`），安装包与手册 PDF 哈希保持不变：Setup SHA256 `A0EF4D98A24425373EF71E15B0F9A43FB2974A29D7040E72D3C1A3BFD0239C4C`，`manual-v1.11.6.pdf` SHA256 `35F5DED5DF99C03DF714AB39288424FA8822383A2D919431201F9F99F9708C88`。
  - tag `v1.11.6`（打在 `main` 发布提交上），Release `https://github.com/EonloveL/D-music_toppin/releases/tag/v1.11.6`（非 draft、非 prerelease、Latest、target `main`，资产 `MusicToppin-Setup.exe` + `manual-v1.11.6.pdf`）；v1.11.5 Release 正文顶部追加勘误说明指向 v1.11.6（保留原正文备查）。
  - 真机多观众投票 smoke（3 秒内 5 人连发「切歌」第 5 票切当前、点歌人直切、默认歌单计票切下一首）列入真机手测待办（未虚报真机验证）。

## 评审结论与发布状态（v1.11.5 历史记录，规则已被上方 T-106 取代）

- **三轮独立 code review + 返修后三方独立复审均已完成**：初版 `4a26bf1` 抓出 2 个真实阻断（`INTERACT_WORD_V2` protobuf 未解析、迟到 `Preview` 覆盖正式解析），已全部修复并补回归单测；返修后复审对象 `5e9e1fd`，三位复审员均给出 **可发布 / 无阻断无高** 结论。
- 复审员的非阻断小建议已顺手处理完毕（`RefreshLiveStatusAsync` 房间+代次守卫、`SEND_GIFT_V2` `switch=true`+有效礼物名过滤、protobuf 字段号与 `msgType` 回绕防御、投票空 key 限流与 `SkipAll` 菜单文案/即时刷新/重播清票、`SetMaxPerRequester` 即时刷新标题、`TestMain.cs` 清单与注释修正）。
- **用户已确认口径并批准发布 v1.11.5**（2026-12-22）：离开跳过默认 TTL **30 分钟**（介于 10 与 60 之间的折中，预设 10/15/30/60/90，可调 3–120 或关闭）；付费 SC 点歌豁免每人上限（普通弹幕默认每人 3 首含正在播放）保留。
- 真机多观众 smoke（真房 TTL 离开跳过、弹幕回房不跳、SC 豁免实测）尚未跑，列入后续手测待办（不阻塞本次发版）。

## 进度与验证记录

### 2026-12-22 初版（提交 `4a26bf1`，基线 `498ec5b`）
- 完成 T-101～T-105 初版；`run-tests.ps1` 418/0；`build.ps1` 通过（版本未 bump，仍为 1.11.4）。
- 首轮 3 份独立 review 发现的核心问题：
  - R1（T-101/102）：可发布；建议抽纯决策补测、迁移保留 `SkipAdmin/SkipOff`、投票菜单文案只在生效时提示覆盖、断连保留票、提示限流。
  - R2（T-103/104）：有阻断——`INTERACT_WORD_V2`（`data.pb` protobuf）被子串匹配当明文读 `msg_type` 导致普通观众进场/回房丢失；另有 `SEND_GIFT_V2` 灰度礼物活跃与空礼物事件、UID+昵称 OR 查询同名污染、TTL 15 偏激进、菜单初始空白文本等。
  - R3（T-105/回归）：有阻断——`ResolveQueueDisplayAsync` 迟到 `Preview` 覆盖正式解析导致 `▶` 当前行显示错歌名/平台；历史回退未同步 `QueueItem`、`qSig` 分隔符碰撞等。

### 2026-12-22 返修 1（提交 `5e9e1fd`）
- 新增 `ProtobufWire.cs`（零依赖只读 wire-format），支持 `INTERACT_WORD_V2` 与 `SEND_GIFT_V2`（同时修 `ParseGift` V2 空礼物）；严格 UID 优先 `ViewerPresenceTracker`；`AwaySkipPolicy` 纯策略与默认 TTL 60；`EvaluateSkip` 纯决策与 `MigrateSkipPolicyForSchema6`（只收紧 `SkipAll`）；投票跨短暂断连保留与限流；`QueueItem.ApplyResolved/ApplyPreview` 消除预览竞态；历史回退同步 `QueueItem`；`qSig` JSON 序列化；SC 入队 `ignoreRequesterLimit: true` 并补失败日志；菜单初始文本修复。
- 自测：`run-tests.ps1` 516/0；`build.ps1` 通过；Node VM 脚本语法与列表渲染测试 8/8。

### 2026-12-22 复审（对象 `5e9e1fd`）与复审后最终小修（当前 `dev` 工作区 → 提交中）
- **三方复审结论（全部可发布，无代码阻断）**：
  - R1 复审：`可发布`，仅低优先级文案/限流/刷新建议（空 voter key 限流、`SkipAll` 菜单文案、子菜单即时刷新、重播清票、`RefreshLiveStatusAsync` 代际校验）。
  - R2 复审：`有非阻断建议`（无阻断/高，不阻塞发布）；独立编译仓库原文件做 10 万次随机/截断 fuzz 0 异常 0 死循环，确认 `TakeNext` 收紧无生产卡死路径、SC 豁免口径合理一致；建议 `RefreshLiveStatusAsync` 房间+代次守卫、`SEND_GIFT_V2` 对齐网页端 `switch=true` 且 `giftName` 非空、protobuf 字段号 `0x1FFFFFFF` 上限与 `msgType` 在 `ulong` 判 1..6 防回绕。
  - R3 复审：`可发布`；独立编译复跑 516/0、主程序 744 KB 一致；WinForms 线程上下文仿真 200 组 0 错误（53 次预览先到被正式覆盖、147 次后到被拒）；Node VM 验证 v1.11.4（PageVersion 12）→ v13 自动 reload 一次且不二次刷新。仅指出 COLLAB 漏列 `TestMain.cs` 及可选注释清理。
- **开发侧最终小修**：
  - `ProtobufWire.cs`：新增 `TryReadTag` 统一校验字段号 `1..0x1FFFFFFF`（拒绝 32 位回绕）；`msgType` 在 `ulong` 上判 `1..6` 再转 int；`TryParseGiftBroadcast` 新增解析 field 11 `switchOn`。
  - `Danmaku.cs`：`ParseGift` V2 要求 `switchOn && giftName.Length > 0`（对齐网页端，避免灰度影子包重复触发宠物礼物或空名字礼物），活跃记录保持宽松；`RefreshLiveStatusAsync` 捕获并校验 `Volatile.Read(ref _generation)` 与 `info.RoomId == room == RoomId`，拒绝跨房/跨会话旧响应。
  - `TrayApp.cs`：投票空 key 回退纳入 `_lastSkipNoticeUtc` 3s 限流并写 `_lastRequestResult`；投票菜单与汇总对 `SkipAll` 显示「投票不触发/无需」；`_refreshVoteSkipMenu` 在开关/票数变更后立即刷新子菜单标题；`SetMaxPerRequester` 即时刷新菜单标题；手动重播当前（`RestartOwnPlayback`/`RestartVideo`/无历史重播）`_voteSkip.Reset()`。
  - 测试：补 `SEND_GIFT_V2` `switch=false`/缺省/`gift_list` 缺失拒绝与活跃保留测试、字段号/msgType 回绕拒绝测试、`INTERACT_WORD_V2` `msg_type=1..6` 合成测试。
  - 文档：COLLAB 文件清单补 `TestMain.cs` 与 `docs/v2-danmaku.md`，`OverlayServer.QueueListEnabled` 注释修正，`README.md`/`CHANGELOG.md` 同步投票与 SC/V2 说明。
- **最终本地验证**（Windows PowerShell 5.1）：
  - `powershell -NoProfile -ExecutionPolicy Bypass -File .\run-tests.ps1` → **526 通过 / 0 失败**。
  - `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1` → 构建通过，版本一致性（1.11.4）与 payload 校验通过；实测 `MusicToppin.exe` **745.0 KB**、`payload.zip` **1572.5 KB**、`MusicToppin-Setup.exe` **1599.5 KB**（README 已同步 745 KB / 约 1600 KB 与 526 项测试）。
### 2026-12-22 TTL 调整为 10 分钟（用户指定）
- 用户经询问「离开判定原理/是否可拉在线观众列表」后，决定默认 TTL 改为 **10 分钟**。开发侧同时提供了 B 站接口与 WS 只读实测证据：在线榜接口 `queryContributionRank` 服务端自带 `list_end_prompt: "- 最多展示100名观众哦 -"`（`count` 300/1150 的房翻页也只返回重复的前 100 人），旧 `getOnlineGoldRank` 在 `onlineNum=300` 的房间仅返回 48 个 UID；官方规则为「贡献值>0 入榜」「同场离开重进继承贡献值」（离场不除名）；WS 推流 `ONLINE_RANK_COUNT` 仅数字、`ONLINE_RANK_V3` 仅约 7 个榜位、`LIKE_INFO_V3_UPDATE` 无个人 uid。故不采用在线榜对比方案，维持事件估算。
- 改动：`Settings.cs` `RequesterAwayMinutes` 字段与读取默认值 `60 → 10`；菜单预设 `5/10/15/30/60`（`10 分钟（默认）`），自定义仍 3–120；菜单与 README 提示精确说明「回来需发弹幕/送礼/重新进房才算可观测互动、切回标签页无事件、点赞只有汇总不计个人活跃」；补 `TTL=10` 窗口边界单测。
- 验证：`run-tests.ps1` → **529 通过 / 0 失败**；`build.ps1`（Win PowerShell 5.1）通过，产物 `MusicToppin.exe` 745.0 KB、`MusicToppin-Setup.exe` 1599.5 KB。
### 2026-12-22 v1.11.5 正式发版（用户确认：TTL=30 分钟，然后发布）
- 版本同步：`VersionInfo.cs`（1.11.5.0 / 1.11.5）、`installer/Installer.cs`（1.11.5）、`MusicToppin.csproj`（1.11.5）；`CHANGELOG.md` 定版 `v1.11.5（2026-12-22）`；`README.md` 当前版本、PDF 链接与新增 v1.11.5 说明段同步；`docs/distribution.md`、`docs/v2-architecture.md`、`docs/v2-handoff.md` 版本/体积/测试数刷新。
- TTL 最终改为 **30**（字段默认与 `ReadInt` 默认均 30，预设 `10/15/30/60/90` 标 `30 分钟（默认）`，单测改为 TTL=30 窗口边界）。
- 手册更新：`docs/manual/build_manual.py` 版本 `1.11.5`、日期 `2026-12-22`，修正投票默认关闭与权限文案、补充每人上限/SC 豁免/离开跳过 TTL 30 与列表对齐说明、体积数字；生成 `docs/直播点歌机使用说明_v1.11.5.docx` 并用 Word COM `ExportAsFixedFormat` 导出 PDF，替换旧 `v1.11.4` docx/pdf；PyMuPDF 校验 **22 页、0 空白文本页**，`v1.11.5`/`2026-12-22`/`默认 30 分钟`/`默认关闭`/`仅点歌人` 均在文中；人工看图核验封面、第 11 页权限表、第 12 页离开跳过段落排版无溢出。
- 发布前最终验证（Windows PowerShell 5.1）：
  - `run-tests.ps1` → **529 通过 / 0 失败**。
  - `build.ps1` → 版本一致性（1.11.5）与 payload 校验通过；`MusicToppin.exe` `FileVersion=1.11.5.0`，762,880 字节（**745.0 KB**）；`MusicToppin-Setup.exe` 1,637,888 字节（**1599.5 KB ≈ 1600 KB**）。
  - Setup SHA256：`1FA6AFFE697BBFEEA2DD2E136F97CB31A361F079D7F3264EE0B7793830092A6C`（发版后已与 GitHub Release 资产 `digest` 核对）。
  - 手册 PDF（`manual-v1.11.5.pdf`）：1,012,735 字节，SHA256：`C309EEAEB0D046EA07702FC88F179844B2B6BDA890A06C0D2D72A0E3C41F775C`。
- 发布点：tag `v1.11.5`（打在 `main` 发布提交上），Release `https://github.com/EonloveL/D-music_toppin/releases/tag/v1.11.5`（非 draft、非 prerelease、Latest，资产 `MusicToppin-Setup.exe` + `manual-v1.11.5.pdf`）。
- **本批累计改动文件（相对 `498ec5b`）**：源码 `Danmaku.cs`、`VoteSkipTracker.cs`、`ViewerPresenceTracker.cs`、`ProtobufWire.cs`（新增）、`RequestQueue.cs`、`Settings.cs`、`OverlayServer.cs`、`TrayApp.cs`、`WizardForm.cs`、`QueueListSnapshot.cs`；测试 `DanmakuTests.cs`、`RequestTests.cs`、`VoteSkipTests.cs`、`ViewerPresenceTests.cs`、`QueueListSnapshotTests.cs`、`OverlayTests.cs`、`TestMain.cs`；工程/文档 `run-tests.ps1`、`README.md`、`CHANGELOG.md`、`docs/v2-danmaku.md`、`docs/COLLAB.md`（共 22 个文件）。
