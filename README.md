# OneClickMemoryCleaner

一个面向 Windows 的轻量级“一键释放内存”工具。它适合在 8 GB、16 GB 等内存压力较高的电脑上临时缓解卡顿，尤其适用于同时运行 Codex、浏览器、Photoshop、剪辑软件、IDE 等大型程序的场景。

## 项目简介

OneClickMemoryCleaner 是一个无需常驻后台的 Windows 小工具。双击运行后，它会遍历当前用户会话中的普通进程，跳过系统核心进程和服务进程，然后调用 Windows 官方 API 请求系统回收这些进程的空闲工作集（working set）。工具不会结束程序、不会删除文件、不会修改系统配置，也不需要管理员权限。

它的目标不是“凭空增加物理内存”，而是在内存紧张时把部分暂时不用的进程内存页交还给系统，让前台任务获得更多可用 RAM。运行后，切回大型软件时 Windows 可能会重新加载部分数据，这是工作集回收的正常代价。

## 功能特点

- 双击即用，无需常驻后台。
- 默认安全模式，跳过系统核心进程、服务进程和小内存进程。
- 不结束任何进程，不清理磁盘文件，不修改注册表。
- 运行后弹窗显示清理前后可用内存、内存占用率、请求回收的进程数量。
- 支持静默模式，便于放入快捷方式或计划任务。
- 支持模拟运行，便于调试和验证。

## 适用场景

- 电脑只有单条 16 GB 或更小内存，经常被大型软件占满。
- 同时运行 AI 助手、浏览器、Adobe 软件、游戏、IDE 时出现明显卡顿。
- 不想安装常驻型“系统优化软件”，只需要一个按需运行的小工具。

## 不适用场景

- 程序已经假死、系统已无响应：此时应优先关闭高占用程序或重启。
- 需要长期提高性能：应考虑增加物理内存、减少开机启动项、关闭后台大型程序。
- 期望清理后大型软件完全不重新加载：工作集回收后，部分程序再次切回时可能短暂变慢。

## 使用方法

下载或自行编译 `OneClickMemoryCleaner.exe`，双击运行即可。

可选命令行参数：

```powershell
OneClickMemoryCleaner.exe --silent
OneClickMemoryCleaner.exe --dry-run
OneClickMemoryCleaner.exe --aggressive
```

参数说明：

- `--silent`：静默运行，不弹出结果窗口，结果仍会写入本地日志。
- `--dry-run`：只统计会处理哪些进程，不真正请求回收。
- `--aggressive`：扩大处理范围。一般不建议日常使用，默认安全模式已经足够。

最后一次运行日志位置：

```text
%LOCALAPPDATA%\OneClickMemoryCleaner\last-run.txt
```

## 从源码构建

环境要求：

- Windows 10/11 x64
- .NET SDK 10.0 或更高版本

构建：

```powershell
dotnet build .\OneClickMemoryCleaner.csproj -c Release
```

发布为单文件 exe：

```powershell
dotnet publish .\OneClickMemoryCleaner.csproj -c Release -r win-x64 -p:PublishSingleFile=true --self-contained false -p:DebugType=None -p:DebugSymbols=false -o .\publish
```

生成文件：

```text
publish\OneClickMemoryCleaner.exe
```

## 技术原理

工具主要使用两个 Windows API：

- `EmptyWorkingSet`：请求系统尽可能移除指定进程工作集中的页面。
- `GlobalMemoryStatusEx`：读取清理前后的物理内存状态。

官方文档：

- Microsoft Learn: [EmptyWorkingSet function](https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-emptyworkingset)
- Microsoft Learn: [GlobalMemoryStatusEx function](https://learn.microsoft.com/en-us/windows/win32/api/sysinfoapi/nf-sysinfoapi-globalmemorystatusex)

实现上，程序会尽量限制处理范围：

- 跳过 `System`、`csrss`、`winlogon`、`services`、`lsass` 等系统关键进程。
- 默认只处理当前登录会话中的普通进程。
- 默认跳过工作集低于 64 MB 的进程，避免无意义操作。

## 安全说明

这个工具不会杀进程，但它也不是“性能增强器”。它只是把一部分可回收的工作集交还给 Windows 内存管理器。释放效果取决于当前系统状态、程序访问模式和 Windows 的内存调度策略。

建议把它当作临时缓解卡顿的按钮，而不是替代增加内存或优化工作流的长期方案。

## 开源许可

本项目基于 MIT License 开源。
