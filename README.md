# PhoneToDesk

在 Windows 上双击 `PhoneToDesk.exe`，让同一局域网中的 iPhone 使用「屏幕镜像」投到电脑。接收器通过 UxPlay Windows 解码视频，并在本机提供 JPEG 帧给兼容的 MCP 服务。投屏本身不需要 ESP32、Python 或 Codex。

## 使用

1. 打开程序，等到面板显示「接收器已就绪」。首次启动会校验并按需解压组件。图形渲染使用 Windows 自带的 D3DCompiler_47.dll。
2. 在 iPhone 控制中心打开「屏幕镜像」，选择 **PhoneToDesk**。需要配对码时，在程序里点「显示」。
3. 在电脑上点「显示投屏画面」可以把视频窗口带到前台。最小化主窗口会保持接收器运行。
4. 在 iPhone 的「屏幕镜像」中点「停止镜像」即可断开。点主窗口右上角的 × 或「退出程序」会同时退出 PhoneToDesk 和托盘中的接收器。

本程序面向 Windows x64，使用系统的 .NET Framework 4.8 和 Apple Bonjour 服务。更换电脑时需要先确认 Bonjour 正在运行。系统防火墙需要允许接收器与手机通信。程序仅接收视频，不转发音频。

## 更新自己的程序

1. 关闭 PhoneToDesk 面板。日常修改界面可编辑 [src/Program.cs](src/Program.cs)，接收器、配对与画面管道在 [src/Receiver.cs](src/Receiver.cs)，图标由 [scripts/Icon.ps1](scripts/Icon.ps1) 生成。
2. 双击 [重新构建.cmd](重新构建.cmd)。看到 `PhoneToDesk.exe is ready.` 就表示已更新根目录的程序。旧版保存在 `.build/PhoneToDesk.previous.exe`。
3. 重新打开程序。如果升级前旧版接收器仍在系统托盘中，请先退出它。需要回退时，关闭面板，把备份复制回项目根目录并改名为 `PhoneToDesk.exe`。

使用 Windows PowerShell 5.1、系统 C# 编译器和支持 zstd 的 tar.exe。当前目录已缓存四个依赖包，可离线重建。Git 仅跟踪源码、依赖清单和子模块版本。复制到另一台电脑并希望离线重建时请带上 `vendor/packages`。

## 更新第三方引擎

- [vendor/uxplay-windows](vendor/uxplay-windows) 是 UxPlay Windows 源码子模块，内含 [libuxplay](vendor/uxplay-windows/libuxplay)。初始化子模块运行 `git submodule update --init --recursive`。
- 默认构建使用 [Packages.json](scripts/Packages.json) 指定的 Windows x64 发布包和 MSYS2 UCRT64 组件，所有输入包均校验 SHA-256。首次从 Git 检出时会按清单下载缺少的依赖。只编辑第三方源码不会改变预编译包。
- 升级发行版时，将子模块检出到匹配的版本并更新其子模块，核对发布文件名、下载地址和 SHA-256，然后同步修改清单，再重新构建。请一并检查发布版的参数解析、插件和许可证。当前版本使用制表符把 GStreamer 管道作为单个参数传入。
- 如需自行修改投屏引擎，按 [上游构建说明](vendor/uxplay-windows/DEVELOPERS-GUIDE.md) 编译，将引擎和所需插件准备成完整运行目录，再运行 `powershell.exe -NoProfile -File .\scripts\Build.ps1 -Runtime "D:\path\to\runtime"`。自定义构建不改变默认依赖清单。
- 验证命令为 `powershell.exe -NoProfile -File .\tests\Smoke.ps1`，覆盖配置生成、旧名称迁移、首次解压、复用和插件加载。运行 `powershell.exe -STA -NoProfile -File .\tests\Layout.ps1` 检查 100%、150% 和 200% 缩放。
- 关闭现有投屏程序后，在已装 Bonjour 的 Windows 桌面运行 `powershell.exe -STA -NoProfile -File .\tests\Lifecycle.ps1`，验证最小化、关窗和启动中退出。

## 本机设置

- 设备名为 PhoneToDesk，配对码保存在当前用户的本机设置里。新安装自动生成随机配对码。旧版自动迁移名称并保留原配对码。不要公开分享本机的 arguments.txt、args.txt 或配对码。
- UxPlay 使用 `%APPDATA%\leapbtw\uxplay-windows\arguments.txt`。程序保留其他应用的配置，如果发现冲突会给出提示。
- 运行组件默认存放在 `%USERPROFILE%\.local\share\PhoneToDesk`。已安装早期版本的电脑会复用原接收器路径以保留防火墙规则。画面接口仅监听 `127.0.0.1:7123`，局域网投屏使用 47100–47102。停止镜像后再处理敏感内容。
- 这个项目负责投屏。已有的 `iphone-mcp` 与 ESP32 负责输入控制，两者单独维护。

## 组件来源

- [UxPlay Windows 2.0.0.1736](https://github.com/leapbtw/uxplay-windows/releases/tag/2.0.0.1736) 和 [第三方许可说明](vendor/uxplay-windows/LICENSE.rtf)
- [libuxplay 许可文件](vendor/uxplay-windows/libuxplay/LICENSE)
- [MSYS2 UCRT64](https://repo.msys2.org/mingw/ucrt64/) 的 GStreamer 1.28.10 组件，具体版本和校验值见依赖清单。
