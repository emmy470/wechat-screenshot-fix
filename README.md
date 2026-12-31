# 微信截图修复

适用于 Windows 10/11 x64 的单文件微信托盘工具。双击 EXE 后，程序在当前登录会话中检查微信的运行状态，需要时启动 `Weixin.exe`，随后驻留在任务栏通知区域，并持续清除微信窗口的截图排除标志，使微信自带截图、QQ 截图等常见截图工具能够捕获微信主窗口和独立聊天窗口。可直接使用 Windows 自带的 .NET Framework，免安装、免 Python。

微信 4.2.x 会将 `WDA_EXCLUDEFROMCAPTURE`（`0x11`）写入主窗口和独立聊天窗口，使窗口从系统屏幕捕获管线中排除（窗口本身并未隐藏，但所有截图工具都拍不到它）。由于系统不允许跨进程调用 `SetWindowDisplayAffinity` 撤销该标志（返回 `ERROR_ACCESS_DENIED 5`），本工具通过远程线程在微信进程内执行一段 23 字节 x64 代码将标志改回 `WDA_NONE`（`0`），并每 0.5 秒巡检一次以处理新建窗口和微信重新设置标志的情况。该清除仅作用于当前运行实例，不修改微信安装文件与聊天数据；微信退出重启后会重新生效。

## 下载与使用

1. 在电脑上安装以 `Weixin.exe` 为主程序的 Windows 桌面版微信。
2. 下载并双击 `WeChatShotFix.exe`。运行只需这一个文件。[下载最新版 EXE](https://github.com/emmy470/wechat-screenshot-fix/releases/latest/download/WeChatShotFix.exe) · [查看版本记录](https://github.com/emmy470/wechat-screenshot-fix/releases)
3. 在任务栏通知区域找到绿色播放图标。若图标折叠在隐藏区域，可点击任务栏右下角的上箭头展开。

同一 Windows 登录会话内只保留一个托盘实例。微信退出后，托盘程序仍会运行。右键点击图标可使用以下菜单。

| 菜单 | 操作 |
| --- | --- |
| 启动微信 | 每次打开菜单时刷新状态。微信运行时此项变灰，退出微信后再次打开菜单即可启动。 |
| 设置微信路径... | 打开文件选择框，选择本机的 `Weixin.exe` 并保存到 `%APPDATA%\WeChatShotFix\settings.ini`。命令行参数和环境变量优先于此设置。 |
| 恢复自动查找 | 清除已保存的微信路径，恢复自动查找。未保存路径时此项不可用。 |
| 自动清除截图隐藏 | 默认勾选。勾选时每 0.5 秒自动巡检并清除微信窗口的截图排除标志；取消勾选后停止后台巡检。 |
| 立即清除一次 | 立即对当前存在的微信窗口执行一次清除（含新拉出的独立聊天窗口），并弹出结果提示。 |
| 关于与免责声明 | 在本机查看版本号、功能范围、使用责任及许可信息。 |
| 退出 | 移除托盘图标并结束启动器，微信可继续运行。 |

## 免责声明

- 本项目由第三方独立开发和维护。微信、Weixin、WeChat 的名称和商标归相应权利人所有。
- 请仅在获得授权的设备和账号上使用本工具，遵守适用法律、微信服务协议及所在组织的规定，尊重他人的隐私和合法权益。
- 启动器在本机检查定位和启动微信所需的进程名称、登录会话、安装信息及程序路径；清除截图隐藏时会向微信进程注入远程线程调用系统 `SetWindowDisplayAffinity`。
- 清除微信的截图排除标志属于绕过微信客户端防护策略。请仅在本机截取本人聊天内容，避免频繁自动化调用；该操作可能触发微信账号风控，相关风险由使用者自行承担。
- Windows 或微信升级、安装位置变化及系统权限设置都可能影响兼容性。软件按原样提供。在适用法律允许的范围内，作者和版权人依 MIT 许可证免于承担明示或默示担保责任，以及因使用或分发本软件产生的索赔、损害赔偿或其他责任。具体条款见 [MIT 许可证](LICENSE)。

## 指定微信位置

微信已在当前会话中运行时，启动器直接驻留托盘。需要启动微信时，程序按以下顺序定位可执行文件。

1. 命令行参数 `--wechat`，支持空格或等号传值。
2. 环境变量 `START_WECHAT_TRAY_WEIXIN`，空白值视为未设置。
3. 托盘菜单「设置微信路径...」保存的路径，存放在 `%APPDATA%\WeChatShotFix\settings.ini`。
4. Windows 的 `App Paths\Weixin.exe` 和微信的 `Software\Tencent\Weixin\InstallPath` 注册信息。
5. 卸载信息中的 `DisplayIcon`、微信安装目录 `InstallLocation`，以及系统和用户目录下的 `Tencent\Weixin`。

命令行、环境变量和托盘菜单保存的路径都需指向实际的 `Weixin.exe`。指定或保存的路径无效时，程序会提示修正；命令行参数和环境变量优先于托盘菜单保存的路径。更改命令行参数或环境变量后，请先从托盘退出原实例；通过托盘菜单修改的路径在下一次启动微信时生效。

在下载目录打开 PowerShell，按需选用下列命令。示例路径按微信默认安装位置给出，实际路径请以本机安装位置为准。

```powershell
.\WeChatShotFix.exe --help
.\WeChatShotFix.exe --wechat 'C:\Program Files\Tencent\Weixin\Weixin.exe'
```

如需为以后双击启动指定路径，也可直接使用托盘菜单「设置微信路径...」，或设置当前用户的环境变量并在新的登录会话中启动程序。

```powershell
[Environment]::SetEnvironmentVariable(
    'START_WECHAT_TRAY_WEIXIN',
    'C:\Program Files\Tencent\Weixin\Weixin.exe',
    'User'
)
```

## 校验下载文件

发布的 EXE 尚未签名。将同一版本的 `.exe.sha256` 与 EXE 存放在同一目录，执行下列命令。返回 `True` 表示文件名和 SHA-256 均与发布记录一致。[下载最新版校验文件](https://github.com/emmy470/wechat-screenshot-fix/releases/latest/download/WeChatShotFix.exe.sha256)

```powershell
$file = Get-Item -LiteralPath '.\WeChatShotFix.exe'
$recorded = Get-Content -Raw -Encoding UTF8 -LiteralPath ($file.FullName + '.sha256')
$hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$recorded.Trim() -ceq ($hash + '  ' + $file.Name)
```

## 从源码构建

在 Windows x64 上使用 Windows PowerShell 5.1 和 .NET Framework 4.x 自带的 C# 编译器构建。源码位于 [src](src)，测试位于 [tests](tests)。

```powershell
git clone https://github.com/emmy470/wechat-screenshot-fix.git
cd .\wechat-screenshot-fix
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

默认构建会先在临时目录编译，再运行测试。本地默认构建输出 `dist\微信截图修复.exe` 和同名 `.sha256`；`-ForRelease` 发布构建采用固定英文文件名 `WeChatShotFix.exe` 与 `WeChatShotFix.exe.sha256`（版本资源产品名为“微信截图修复”）。所有 EXE 均内嵌 MIT 许可全文。

| 操作 | 命令 |
| --- | --- |
| 生成发布版文件 | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -ForRelease` |
| 只运行测试 | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1` |
| 跳过本地测试 | `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -SkipTests` |

测试用隔离的同名程序验证冷启动，并通过 WinForms 菜单控件检查启动、禁用、恢复和退出。GitHub Actions 在主分支和拉取请求上执行构建与校验，版本标签触发单文件发布。[Windows 构建记录](https://github.com/emmy470/wechat-screenshot-fix/actions/workflows/build.yml)

提交问题时，请附上 Windows 版本、微信版本、复现步骤和已脱敏的报错文本。[反馈问题](https://github.com/emmy470/wechat-screenshot-fix/issues)

## 许可证

[MIT License](LICENSE) © 2026 Kingsley
