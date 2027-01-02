# 分发方案（V1）

面向的用户是「不熟 OBS、只想开播时挂个歌名」的主播。分发要解决三件事：**敢装（不报毒）**、**装得上（渠道通）**、**能升级（不用重新教一遍）**。

---

## 一、发布前必须做的四件事

### 1. 代码签名（最重要，决定"敢不敢装"）

未签名的 exe 会触发：

- Windows SmartScreen「Windows 已保护你的电脑 / 未知发布者」
- 360 / 电脑管家 直接拦截（本程序会枚举窗口、发送媒体键、读音频会话，行为特征容易被判可疑）

| 证书类型 | 价格（国内代理参考） | 效果 |
|---|---|---|
| OV（组织验证） | ¥1000–3000 / 年 | SmartScreen 需要累积下载量才转好，初期仍可能提示 |
| EV（扩展验证） | ¥3000–5000 / 年，需硬件 UKey | **立即**获得 SmartScreen 信誉，最省心 |

签名顺序（`build.ps1` 每次都会重新编译并打包，**不要在签名后重跑 build.ps1**）：

```powershell
# 1. 先正常构建出 build\app
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 2. 签内层主程序
signtool sign /fd sha256 /tr http://timestamp.digicert.com /td sha256 /a build\app\MusicToppin.exe

# 3. 重新打包 payload + Setup（或直接在 build.ps1 的 [2/5] 编译完成后加签名步骤）
# 4. 签外层安装器
signtool sign /fd sha256 /tr http://timestamp.digicert.com /td sha256 /a build\MusicToppin-Setup.exe
```

> 现状：`build.ps1` 里还没有签名步骤，发布的是未签名包。买了证书后建议把内层 exe 的签名放在编译完成后、`payload.zip` 打包前。

### 2. 版本号与更新日志

已补 `src/MusicToppin/VersionInfo.cs`（当前 `AssemblyVersion 1.12.10.0`），安装器常量同步为 `1.12.10`。
每次发版改这几处：`src/MusicToppin/VersionInfo.cs`、`installer/Installer.cs` 的 `Version`、`CHANGELOG.md`（`MusicToppin.csproj` 仅历史兼容，顺手同步即可）。

### 3. 杀软白名单（决定"装完还能不能跑"）

提交误报申诉（免费，通常 1–3 个工作日）：

- 360 开放平台 → 误报申诉
- 腾讯哈勃 / 电脑管家 → 文件申诉
- Microsoft WDSI：`https://www.microsoft.com/en-us/wdsi/filesubmission`
- 火绒：论坛或邮件

申诉时附上：安装包、SHA256、程序用途说明（"读取本机媒体元信息及用户已登录客户端的本地会话，仅向对应音乐平台发起取流请求，不含音源"）。

### 4. 隐私与免责说明（放在下载页）

- 读取：本机 SMTC / 窗口标题 / 音频会话状态，仅用于本机显示与切歌
- 登录：网易云 / QQ 音乐客户端本地会话只保存在本机（DPAPI 加密）；使用对应平台播放/歌单时会随请求发往该平台
- 联网：点歌、默认歌单、视频小窗会访问网易云 / QQ 音乐 / B 站接口；更新检查只上报当前版本号
- 不含任何音乐内容，只显示元信息；请遵守各直播平台规则

---

## 二、分发渠道矩阵

| 渠道 | 作用 | 优点 | 代价 |
|---|---|---|---|
| **自己的落地页**（主） | 下载 + 教程 + 更新说明 | 完全可控、可埋统计、可放 30 秒上手视频 | 要域名/备案（国内服务器） |
| **蓝奏云**（备） | 国内免登录直链 | 约 2287.5 KB 秒传秒下，最适合小白 | 单文件 100MB 内、偶尔限速 |
| **GitHub Releases** | 更新源 + 技术用户 | 免费、有 API、可放校验值 | 国内访问慢，需镜像 |
| **QQ 群 / 微信群** | 种子用户、反馈 | 传播快、能直接收到崩溃反馈 | 人工维护 |
| **winget** | 技术受众 | `winget install` 一条命令 | 需 PR 到 winget-pkgs，审核慢 |
| **Microsoft Store** | 信任背书 | 不报毒、自动更新 | 需企业账号 + MSIX 重打包，和当前安装器架构不同 |

**推荐组合**：落地页（主下载 + 教程）→ 蓝奏云镜像（防官网挂）→ GitHub Release（更新检查源）→ QQ 群（种子与反馈）。

> 直播间直接挂下载链接容易被判违规，通常走「粉丝群公告 / 主页简介 / 视频简介」这条路。

---

## 三、更新机制（已实现）

安装器支持静默覆盖安装（`/S` 返回 0，会先杀掉运行中的进程），所以链路很短：

```
启动 3.2s → GET 更新清单 → 版本比较
   → 有新版本：弹「发现新版本」对话框
   → 点「立即更新」→ 下载到 %TEMP% → SHA256 校验
   → 写延迟批处理：等本进程退出 → Setup /S → 重新拉起
```

![更新提示](screenshots/update.png)

**发布方要做的只有一件事**：挂一个静态 JSON。

```json
{
  "version": "1.12.4",
  "url": "https://example.com/musictoppin/MusicToppin-Setup.exe",
  "sha256": "7F906ADE…",
  "notes": "修复：解锁后立即回锁\n新增：背景透明度"
}
```

- 也直接兼容 **GitHub Releases API**（自动读 `tag_name` / `browser_download_url` / `body`），把 `DefaultManifestUrl` 指向
  `https://api.github.com/repos/<owner>/<repo>/releases/latest` 即可，无需自建服务
- 地址写死在 `src/MusicToppin/Updater.cs` 的 `DefaultManifestUrl`，用户零配置
- 测试时可以用注册表 `HKCU\Software\MusicToppin\UpdateUrl` 覆盖，不影响发布值
- 清单**必须提供** `sha256`：没给校验值会拒绝自动安装；校验失败会丢弃安装包并提示重试
- 用户点「稍后」则本次不更新，下次启动再检查

注意事项：

- **必须用户确认后**才安装（会关掉正在播歌的程序）
- 更新采用「先解压到临时目录、成功后替换」：下载/解压失败或文件被占用时保留旧版本；替换成功才清理旧文件
- 自动检查失败是静默的（只写日志），手动检查才会弹提示，避免打扰
## 四、每次发版的 checklist

1. 改版本号（`VersionInfo.cs` / `Installer.cs`，顺手同步 `csproj`、`CHANGELOG.md`、`README.md` 和 `docs/v2-*.md`，最后全仓搜一遍旧版本号确认无残留）
2. `powershell -ExecutionPolicy Bypass -File .\run-tests.ps1`
3. `powershell -ExecutionPolicy Bypass -File .\build.ps1`
4. 手测：安装 → 首启向导 → 播放显示 → 穿透 → 卸载
   - 只登录 QQ 客户端：日志出现 `qq: imported client session`，点 QQ 歌能取到 vkey；微信登录/多账号也试一次。
   - 网易云未登录/失效时点 VIP 歌：不应播 30/45 秒试听，应跳过或走 QQ。
   - 网易云失效 + QQ 可用：`点歌 歌名` 优先走 QQ；断网启动不应提示「登录已失效」。
   - 任务栏歌词：默认关闭；开启后贴靠主屏/副屏/竖排任务栏空白区；重启后仍开启；测试点击穿透/位置/宽度/透明度；本应用不播放时用 SMTC 播放器显示歌名/歌词（无时间轴播放器歌词按估算进度推进）；全屏/无会话自动隐藏。
   - 歌词样式与队列：托盘「样式 → 歌词样式…」调字号/宽度/圆角/动画；托盘「弹幕点歌 → 点歌队列 → 管理队列…」拖动排序。
5. 签名 `MusicToppin.exe`（重新打包）→ 签名 `MusicToppin-Setup.exe`
6. `Get-FileHash build\MusicToppin-Setup.exe -Algorithm SHA256`
7. 在版本提交上打 tag（`git tag -a v1.12.10 -m "Music Toppin v1.12.10"`），推送 `main` 和 tag
8. 生成并校验手册与离线文档包：更新 `docs/manual/build_manual.py`（VERSION、文案，体积与页面版本自动/常量同步，按需更新截图）→ 运行生成 DOCX，用 Word COM `SaveAs2`（输出到 ASCII 临时路径、保持真实 `LOCALAPPDATA` 以免 Office 缓存缺失卡死）导出同名 PDF → PyMuPDF 检查页数与无空白页 → 用 `pwsh -NoProfile -ExecutionPolicy Bypass -File .\docs\manual\build_release_docs.ps1 -Version <版本>`（脚本含 UTF-8 中文路径字面量，须用 PowerShell 7 `pwsh` 运行）（生成 `build\release-docs\` 下的 `manual-v{版本}.pdf`、`manual-v{版本}.docx`、`MusicToppin-Docs-v{版本}.zip`，并输出各文件 SHA256）
9. GitHub Release：必须已发布（不能 draft / prerelease），确认成为 Latest、target `main`；**固定上传 4 个资产**：`MusicToppin-Setup.exe` + `manual-v{版本}.pdf`（图文手册）+ `manual-v{版本}.docx`（可编辑手册）+ `MusicToppin-Docs-v{版本}.zip`（README、CHANGELOG、`docs/` 公开使用文档（不含内部协作看板 `COLLAB.md`）与截图及手册的离线包）；正文附各资产 SHA256，并用 API 核对每个资产 `digest` 与本地 SHA256 一致
10. 上传：落地页 + 蓝奏云 + GitHub Release（附 changelog 与 SHA256）
11. 发公告（B 站动态 / QQ 群），配一段 30 秒「三步上屏」演示
12. 收反馈：让用户发 `%TEMP%\musictoppin.log` 和播放器窗口标题
13. 更新闭环：装上一版 → 检查更新 → 升级 → 重启确认版本正确且不再重复提示

---

## 五、下载页文案模板

> **Music Toppin** —— 开播时自动把「正在播放」显示在画面上。
>
> 约 2287.5 KB，免安装运行时，支持网易云 / QQ音乐 / Apple Music / Spotify / 浏览器。
>
> 1. 双击安装
> 2. 打开你常用的音乐软件放歌
> 3. 按向导把浮窗加进 OBS / 直播姬 / 直播伴侣
>
> 常见问题：
> - 为什么没有进度条？—— Apple Music 和部分播放器不向系统提供时长，浮窗会自动隐藏进度条
> - 为什么显示「未知」？—— 第三方播放器的播放列表读不到，这是系统限制
> - 杀毒软件报警？—— 程序会读取本机媒体信息并发送媒体键，已被误报，请加白名单或等申诉通过

---

## 六、成本与风险

| 项 | 量级 | 说明 |
|---|---|---|
| EV 证书 | ¥3000–5000 / 年 | 最省心；OV 便宜但初期 SmartScreen 仍提示 |
| 域名 + 国内轻量服务器 | ¥100–300 / 年 | 只放静态页 + 版本 JSON，够用 |
| 蓝奏云 | 免费 | 有限速，适合备用 |
| 平台规则 | — | 直播间挂链接有风险，走粉丝群/简介 |
| 版权 | — | 只显示元信息，不碰音源；若 V2 内置播放要另外评估 |

**体积是优势**：约 2287.5 KB 的安装包在群文件、网盘、邮件里都几乎瞬传，比动辄 70 MB 的 Electron 方案更容易传播。
