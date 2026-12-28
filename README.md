# 截图隐藏取消程序

“截图隐藏取消程序”是一个面向 Windows 10/11 x64 的单程序托盘小工具，GitHub 仓库名为 `start_wechat_tray`。用户手动运行唯一的 EXE 后，它会启动桌面版微信 `Weixin.exe`，随后驻留系统托盘，右键即可再次启动微信或退出程序。

仓库提供完整 C# 源码、无需 Python 的构建脚本、自动化测试，以及由 GitHub Actions 构建的免安装单文件程序。

## 项目范围

项目中文名是“截图隐藏取消程序”。当前仓库实际实现的功能限于微信的启动与托盘生命周期管理。它不会修改微信文件，不会打开微信进程进行读写，不包含进程注入、内存写入、窗口显示亲和性修改、DWM 标志修改、截屏采集或自动化控制功能。当前版本无法取消 Windows 的截屏隐藏，也无法绕过微信的截屏或自动化防护。

本项目使用自己的绿色播放图标，不分发微信程序、微信图标或腾讯的任何组件。

## 功能

- **单程序运行**：本地构建成品只有 `截图隐藏取消程序.exe`，一次双击同时完成环境启动和托盘驻留，不需要搭配 VBS、批处理或其他运行组件。GitHub Release 使用拼音文件名 `JietuYincangQuxiaoChengxu.exe`，程序内部的产品名、窗口标题和托盘提示仍为“截图隐藏取消程序”。
- **免 Python 运行**：不需要安装 Python、Node.js、Visual Studio 或 .NET SDK。
- **手动启动**：双击 EXE 即可，不弹出控制台窗口。
- **识别已运行的微信**：发现 `Weixin.exe` 进程已存在时直接复用现有实例，不重复拉起进程。
- **自动定位安装位置**：微信未运行时，可从注册表和常见安装目录查找 `Weixin.exe`。
- **显式指定路径**：支持 `--wechat` 参数和 `START_WECHAT_TRAY_WEIXIN` 环境变量，适合安装在自定义目录的电脑。
- **托盘常驻**：创建托盘图标并显示“启动微信”“退出”两个菜单项。
- **单实例运行**：同一 Windows 登录会话内只保留一个托盘实例。
- **正常清理**：右键选择“退出”后移除托盘图标、释放资源并结束进程。
- **不以管理员身份运行**：应用清单使用 `asInvoker`，普通用户权限即可启动。

## 下载与使用

### 下载单程序

从本仓库的 [Releases](https://github.com/emmy470/start_wechat_tray/releases) 下载最新的 `JietuYincangQuxiaoChengxu.exe`。这是同一个中文程序的发布文件名，保存后直接双击运行，不需要解压或安装。

| 发布资源 | 用途 |
| --- | --- |
| `JietuYincangQuxiaoChengxu.exe` | 唯一运行程序，文件描述与界面名称为“截图隐藏取消程序”，可放到任意本地目录、固定到开始菜单或创建快捷方式 |
| `JietuYincangQuxiaoChengxu.exe.sha256` | 可选的完整性校验文本，供下载后核对，不需要运行 |

程序尚未进行代码签名，下载后 Windows 可能显示“未知发布者”。可在确认 SHA-256 一致后选择继续运行，或按下方步骤从源码自行构建。

在 PowerShell 中核对下载文件：

```powershell
$file = '.\JietuYincangQuxiaoChengxu.exe'
$expected = (Get-Content -Raw -Encoding UTF8 -LiteralPath ($file + '.sha256')).Split()[0]
(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() -eq $expected
```

应用只在你双击它时运行。它不会添加开机启动项、计划任务或系统服务。

### 托盘操作

1. 手动运行 `截图隐藏取消程序.exe`。
2. 如果微信尚未运行，程序会查找并启动 `Weixin.exe`，然后继续显示托盘图标。
3. 图标右键菜单包含“启动微信”和“退出”。微信已在运行时，“启动微信”显示为不可用。
4. 微信后来退出时，再次打开右键菜单会重新检查进程状态，此时可点击“启动微信”。
5. 点击“退出”结束托盘程序。退出本程序不会关闭微信。

托盘程序不会随微信退出而自动结束，也不会随 Windows 登录自动启动。

### 指定微信位置

程序会校验指定文件存在且文件名是 `Weixin.exe`。命令行参数的优先级高于环境变量和自动发现。

```powershell
# 直接指定，适用于本次启动
& '.\截图隐藏取消程序.exe' --wechat "D:\Apps\Tencent\Weixin\Weixin.exe"

# 也可以使用等号形式
& '.\截图隐藏取消程序.exe' '--wechat=D:\Apps\Tencent\Weixin\Weixin.exe'

# 仅当前 PowerShell 会话有效的环境变量
$env:START_WECHAT_TRAY_WEIXIN = "D:\Apps\Tencent\Weixin\Weixin.exe"
& '.\截图隐藏取消程序.exe'
```

需要让以后双击 EXE 也使用自定义路径时，可设置当前用户的环境变量，随后重新开始运行程序。

```powershell
[Environment]::SetEnvironmentVariable(
    "START_WECHAT_TRAY_WEIXIN",
    "D:\Apps\Tencent\Weixin\Weixin.exe",
    "User"
)
```

## 查找微信的方式

仅在当前没有 `Weixin.exe` 进程时执行查找，顺序如下。

1. 读取 `--wechat` 参数。若已提供但无效，界面会提示错误。
2. 未提供参数时读取 `START_WECHAT_TRAY_WEIXIN` 环境变量。
3. 查询当前用户和本机的 `App Paths\Weixin.exe` 注册表项。
4. 查询 32 位和 64 位注册表视图中的卸载信息，从 `DisplayIcon` 和 `InstallLocation` 提取位置。
5. 检查 `Program Files`、`Program Files (x86)` 和用户本地程序目录下的常见 Tencent 安装目录。

找到候选路径后都会检查文件名与文件是否存在。不同电脑的盘符和目录可以不同，源码中没有写死用户名、盘符或 Python 路径。

## 从源码构建

构建环境为 64 位 Windows 10/11 和 Windows PowerShell 5.1 或更高版本。系统自带的 .NET Framework 4.x 已包含 C# 编译器和运行时，不需要另外安装开发工具。

```powershell
git clone https://github.com/emmy470/start_wechat_tray.git
cd .\start_wechat_tray
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会完成以下步骤。

1. 使用系统 `csc.exe` 以 x64、优化和警告视为错误的配置编译源码。
2. 若缺少 `assets\app.ico`，使用 Windows 自带的 `System.Drawing` 重新生成多尺寸图标。
3. 将唯一运行成品输出到 `dist\截图隐藏取消程序.exe`，并生成同名的 `.sha256` 校验文件。
4. 编译并运行冒烟测试。仅构建时可加 `-SkipTests`。

构建过程不调用 Python、npm、NuGet 或外部下载。构建脚本、测试和图标生成器只用于源码开发，最终用户不需要运行它们。单个成品 EXE 可复制到其他 Windows 10/11 x64 电脑运行。

### 运行测试

```powershell
.\tests\run-tests.ps1
```

测试使用隔离的 `Weixin.exe` 替身验证真实进程启动分支，不会启动、关闭或修改已安装的微信。托盘测试使用内存中的启动器替身，覆盖菜单文本、重复启动判断、启动调用和退出后的图标释放。

## 目录结构

```text
start_wechat_tray/
├─ src/
│  ├─ Program.cs                    应用入口、单实例互斥量
│  ├─ StartupOptions.cs             参数和环境变量解析
│  ├─ WeixinLocator.cs              Weixin.exe 定位与路径校验
│  ├─ WeixinLauncher.cs             进程状态检查、启动与结果封装
│  ├─ TrayApplicationContext.cs     托盘图标、右键菜单和生命周期
│  ├─ TrayIconFactory.cs            图标加载
│  ├─ AssemblyInfo.cs               程序集元数据
│  └─ app.manifest                  普通用户权限与系统兼容声明
├─ tests/
│  ├─ SmokeTests.cs                 不依赖测试框架的快速验证
│  ├─ FakeWeixin.cs                 只写标记文件的启动替身
│  └─ run-tests.ps1
├─ tools/New-AppIcon.ps1            生成应用图标的 PowerShell 脚本
├─ assets/app.ico                   仓库自带的多尺寸图标
├─ .github/workflows/build.yml      Windows 构建、产物上传与标签发布
├─ build.ps1
├─ LICENSE
└─ README.md
```

## 原理与权限

程序通过 Windows 进程名判断 `Weixin` 是否已运行。需要启动时，先确定 `Weixin.exe` 的路径，再调用标准的 `Process.Start` 和 Shell 启动流程，行为等同于手动双击微信快捷方式。

程序只读取注册表和自身启动参数，在本机检查文件并创建托盘窗口。它不访问网络，不读取聊天内容，不申请调试权限，也不向其他进程分配内存或创建远程线程。

## 实际验证

2026-12-28 在 Windows 11 24H2 x64（内部版本 10.0.26100）上验证了以下内容。

- Windows PowerShell 5.1 运行 `build.ps1` 成功，生成 x64 单程序 `截图隐藏取消程序.exe`。
- 8 项冒烟测试全部通过，包含参数解析、路径校验、显式路径启动替身、已运行状态保护、托盘菜单和退出清理。
- 成品目录只有一个可执行文件，程序文件版本为 `1.0.1.0`，窗口标题与托盘提示为“截图隐藏取消程序”。
- GitHub Actions 对单独发布的 EXE 重新计算 SHA-256，与随附校验文件一致后才上传发布。
- 本机已安装的微信注册版本为 4.1.13.7，并且已有 5 个 `Weixin.exe` 进程。运行成品后这 5 个 PID 前后完全一致。
- 重复运行成品时，第二个实例立即以退出码 0 结束，第一个实例继续驻留。
- 向第一个实例的消息线程发送正常退出消息后，进程以退出码 0 结束。

本机验证没有关闭正在使用的微信，所以真实微信的冷启动分支由命名和路径校验符合要求的隔离替身覆盖。其他微信版本，包括 4.2.x，尚未在本机做版本兼容性验证。程序只依赖进程名和安装后的 `Weixin.exe` 文件名，不解析微信版本或内部组件。

## 参与改进

提交问题前，请先确认使用的是 Release 中的最新构建，并在 Issue 中附上 Windows 版本、微信注册版本、操作步骤和界面报错文本。请勿在公开 Issue 中上传聊天记录、账号信息、访问令牌或其他个人数据。

修改代码后请运行 `build.ps1`，确认编译和测试全部通过，再提交 Pull Request。功能改动应继续遵守本项目的范围，不引入微信进程注入或内容采集。

## 许可证

[MIT License](LICENSE) © 2026 Kingsley
