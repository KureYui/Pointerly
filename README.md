# Pointerly 指针管理器 1.2.2

作者 [KureYui](https://github.com/Mengkangping)

## 下载与安装

在 [GitHub Releases](https://github.com/Mengkangping/Pointerly/releases) 下载 Windows x64 的 `.msi` 安装包。

双击 `Pointerly-1.2.2-win-x64.msi` 打开中文安装向导。在“安装位置和快捷方式”页选择目录，可勾选“创建桌面快捷方式”，首次安装默认不勾选。开始菜单始终保留 Pointerly 入口。

安装成功后，“启动 Pointerly”默认勾选。点击“完成”即可打开程序，取消勾选则只关闭向导。修复、卸载和静默安装时不会自动启动程序。

安装包自带 .NET 10 运行时，界面使用 Avalonia 11.3.24。便携版请保留 Pointerly.exe 同目录的三个 DLL。

程序按当前用户安装，默认目录为 `%LOCALAPPDATA%\Programs\Pointerly`。在 Windows 设置的“应用”中卸载时会保留皮肤库和现有鼠标设置。要恢复系统方案，请先在程序中切换至 Windows 内置方案。

Pointerly 采用 [MIT 许可证](LICENSE)。Lucide 图标的许可见 [Lucide-LICENSE.txt](Lucide-LICENSE.txt)。

## 软件截图

### 指针皮肤管理

以 Windows 内置的 Aero 方案为例，可以切换指针角色和预览大小。

![Pointerly 指针皮肤管理，正在预览 Windows Aero](docs/screenshots/cursor-library.png)

### 鼠标设置

调整指针大小、速度和双击间隔，并在右侧测试区即时试用。

![Pointerly 鼠标设置，显示指针大小和鼠标测试区](docs/screenshots/mouse-settings.png)

## 使用

1. 点击右上角“导入皮肤”，可以多选文件夹、ZIP、CUR、ANI，也可以将它们直接拖入窗口。对于含多个 ZIP 及解压副本的资源，直接选择最外层文件夹即可。底部 CUR 与 ANI 数量包含重复文件。将鼠标放在统计上可查看 ZIP 数量和跳过详情。
2. 在皮肤库筛选导入、已安装或系统方案。点选下方角色，在预览区切换浅色和深色、缩放或暂停。预览大小仅影响窗口。
3. 点击“应用方案”并确认后，修改当前用户的 Windows 指针。回退箭头可恢复上一次配置。缺少的角色采用系统默认值。若活动方案来自本工具，请先切换至系统内置方案再清理数据。
4. “安装”将方案登记到当前用户的 Windows 指针列表。同名方案自动追加序号。“卸载”移除用户方案登记，保留原始文件。完整外部方案会先备份到本地库，文件缺失的方案仅移除登记。当前方案需先切换。Windows 内置方案禁止卸载。
5. 垃圾桶仅删除未使用且未安装的本地副本。删除上一套使用过的副本会一起清除对应的回退记录。
6. 鼠标设置支持即时调整。滑块停下约 0.4 秒后自动保存，开关切换后立即保存。指针大小共 15 档，基准尺寸为 32 到 256 像素，拖动时最多每 125 毫秒调整一次。切换页面和关闭窗口时会先处理最后一次调整。系统拒绝写入时，程序尝试恢复最近保存的值，并在底部显示错误。
7. 右上角的撤销箭头可恢复进入鼠标设置页时的配置。刷新或重新进入页面会更新这份记录。恢复默认采用应用预设，包括第 1 档大小、速度 10、双击间隔 500 毫秒、每格滚动 3 行、左键为主键、开启指针精确度及打字隐藏，关闭轨迹和 Ctrl 定位。此操作也可以撤销。
8. 在右侧点阵区试用单击、双击、移动和滚轮。双击结果按当前间隔与点击位置估算，滚轮累计按设置的行数或屏数计算。测试区的刷新图标只清空测试记录。更换皮肤仍需点击“应用方案”。

## 识别范围

- 支持文件夹、ZIP 和最多四层 ZIP，支持 CUR / ANI。请先自行解压 RAR、7z 和加密包。
- 读取同目录 INF 的常见 Windows 角色定义和方案名，或按中英文文件名识别。不会执行安装指令。未分配的有效指针独立入库，作为主指针。混合多套且文件名无规律时，建议按套分文件夹。
- 以 17 个角色的文件内容和顺序在工具库内去重。外部安装方案独立显示，同名方案可按来源区分。仅支持本地盘符路径。只导入可信来源。
- 单个指针上限 32 MiB，单次读取预算 4 GiB，最多 10 万项。文件损坏或无权限时统计异常并继续处理其他项。
- 皮肤库存放在 %LOCALAPPDATA%\Pointerly\Themes，上一套配置存放在 %LOCALAPPDATA%\Pointerly\previous.json。安装后请保留对应的库文件。

## 技术选择与验证

Avalonia 负责界面和交互。预览依赖 Windows 的 LoadImageW 和 DrawIconEx，使用 ANI 的帧时间，设置使用当前用户注册表和 SystemParametersInfoW。此版本仅支持 Windows。

两个样例目录合计 14 个 ZIP，扫描 221 个 ANI，0 个 CUR，识别 8 套，重复 5 套，跳过 282 项，异常 0 项。每套 17 个角色，主指针 24 帧。另测了静态与动态混合、单文件、嵌套 ZIP、损坏文件、路径越界和删除保护。测试环境拒绝刷新系统指针，返回错误 5。错误 6 的重试和逐角色替换分支使用模拟测试。实际桌面切换、大小及安装卸载写入尚未实测。

1.2 的界面交互测试在隔离配置上运行，覆盖快速拖动、停止后自动保存、开关、恢复默认、撤销、离页保存和写入失败回退。未在真实桌面上执行连续写入测试。

若操作失败，将鼠标悬停在底部错误提示可查看完整步骤和错误码。若刷新和回退同时失败，程序保留切换前的临时备份。

## 源码构建

安装 .NET 10 SDK，用支持 .NET 10 的 Rider 或 Visual Studio 打开 `Pointerly.sln`。等待 NuGet 还原完成，选择 Pointerly 启动配置。Visual Studio 按 F5 调试，Rider 点击运行按钮。首次还原需要访问 NuGet 或已有依赖缓存。

生成 MSI 时，在源码根目录打开 PowerShell，运行 `.\installer\build.ps1`。首次打包会从 NuGet 下载 WiX 5.0.2 及配套的 UI 扩展，在 `bin\installer` 下生成自包含安装包。普通开发调试不需要 WiX。

在 Windows x64 安装 .NET 10 SDK 后，在源码根目录运行以下命令。自测模式在当前目录创建独立的 check- 开头的测试目录，使用 Windows Aero 作为静态样例。

```powershell
dotnet build
dotnet run -- --test
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:EnableCompressionInSingleFile=true -p:DebugType=None
```
