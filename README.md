# ApexPing 0.2.1 — 历史运行包归档

原程序时间：**2026-10-19 19:42:34 +08:00**（北京时间）。

该时间取自原 ZIP 内 ApexPing.exe 的记录，并与程序 PE 编译时间交叉核对；它是旧程序的构建时间依据，不是历史 GitHub 发布时间。

此归档于 **2026-10-24T01:39:51+08:00** 补录。标签日期采用上述原程序时间，归档提交和 GitHub 发布时间保留实际补录时间。

## 这一版的变化

- 修复同一语音首次播放过响：静音加载，加载完成后重新应用音量再播放。
- 音量滑块即时影响正在播放的声音，快速切换时取消旧文件待播放请求。

## 下载和记录

- [下载名称修订的 Windows 运行包](https://github.com/shaojun366/ApexPing/releases/download/v0.2.1/ApexPing-0.2.1-win-x64.zip)
- [版本发布页](https://github.com/shaojun366/ApexPing/releases/tag/v0.2.1)
- [原包 README](original-README.md)
- [时间、版本和校验记录](archive.json)

此标签保存原始说明和归档元数据。现存旧 ZIP 没有对应 C# 源码快照，GitHub 自动生成的 Source code 下载只包含这些归档记录；运行程序请下载上面的 ApexPing-0.2.1-win-x64.zip。

名称修订包大小：46426809 字节。

SHA-256：0c29416d189adc9efc86714cfd24b7c27cfee78a64d92de00278740da6dedd96
名称修订：2026-10-27 统一项目及包内文件名称为 ApexPing，重新计算 ZIP 校验值。可执行文件本体保留原版，旧程序内部标题和历史截图未重绘；原包校验值另存于 archive.json。原程序日期、Git 作者/提交者日期和标签日期均保留。
