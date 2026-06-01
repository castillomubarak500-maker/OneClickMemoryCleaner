# GitHub 项目简介

## 简短描述

Windows 一键释放内存小工具：双击运行，请求系统回收普通用户进程的空闲工作集，不结束程序、不常驻后台、不修改系统配置。

## 推荐 GitHub About

Lightweight Windows one-click memory working-set trimmer. No background service, no process killing, no system tweaks.

## 中文介绍

OneClickMemoryCleaner 是一个面向 Windows 的轻量级内存缓解工具，适合 8 GB、16 GB 等内存压力较高的电脑。它通过 Windows 官方 API 请求系统回收普通用户进程的空闲工作集，从而在电脑卡顿时临时增加可用内存。

工具默认采用安全策略：跳过系统核心进程、服务进程和低内存占用进程，不结束任何程序，不删除文件，不修改注册表，也不需要管理员权限。它适合作为桌面上的“一键释放内存”按钮，在同时运行 AI 助手、浏览器、Adobe 软件、IDE 等大型程序时按需使用。

需要注意的是，它不是物理内存扩容，也不是长期性能优化方案。清理后切回大型程序时，Windows 可能会重新加载部分数据，这是工作集回收的正常代价。
