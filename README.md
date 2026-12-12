# ffmpeg GUI-Lite

**简体中文** · [English](README.en.md)

一款轻量、免安装的 Windows 音视频工具。拖入文件，即可用本机的 FFmpeg 和 ffprobe 批量转格式、调整码率、合并视频或查看媒体信息。

A portable Windows GUI for FFmpeg and ffprobe. Drag in files to batch-convert media, adjust bitrates, merge videos, or inspect streams. The interface is in Simplified Chinese. [Read the English guide](README.en.md).

![视频转换界面](docs/main.png)

## 快速开始

1. 在装有 .NET Framework 4.8 或更高 4.x 版本的 Windows 上，从本项目的 Releases 下载便携版 ZIP，解压到可写目录。也可以按下方步骤从源码构建。
2. 准备 [FFmpeg 和 ffprobe](https://ffmpeg.org/download.html)。便携包不含这两个程序。可将它们放在 GUI 旁的 `bin` 文件夹中，或使用系统 `PATH`。
3. 双击 `ffmpeg GUI-Lite.exe`。若需要手动指定程序，打开左侧「路径设置」，选择 `ffmpeg.exe`。ffprobe 留空时优先查找同目录的 `ffprobe.exe`。
4. 拖入文件，选择功能和输出参数，点击「开始转换」或「开始合并」。

## 功能

| 功能 | 用法 |
| --- | --- |
| 视频转换 | 支持 MP4、MKV、MOV、AVI、WebM、TS。可调整画质、码率、分辨率和帧率。 |
| 音频转换 | 从视频提取音轨，或转换为 MP3、M4A、WAV、FLAC、AAC、OGG、Opus。 |
| 视频合并 | 选中片段后上移或下移。兼容合并按首段画幅和帧率重新编码，快速合并直接复制参数匹配的音视频流。 |
| 媒体信息 | 查看时长、码率、编码、分辨率和音轨等信息，支持复制。 |

输出文件名前会加上 `输出_`，同名时自动加序号，例如 `输出_clip (1).mp4`。合并时以第一段的文件名为准。转换和合并只取首个非封面视频流和首条音轨，不保留字幕及附加音轨。实际编码能力取决于本机的 FFmpeg 构建。

程序把路径和参数写入同目录的 `settings.xml`。分享时请排除这个文件，并检查截图中的路径。详见[使用说明](portable/使用说明.txt)。

## 从源码构建

本项目使用 C# 和 Windows Forms。在 Windows 上打开 PowerShell，进入项目根目录后运行以下命令。

    .\build.ps1

脚本绘制应用图标，调用 .NET Framework 自带的 C# 编译器，生成 `portable\ffmpeg GUI-Lite.exe`。

## 本地测试

确保 ffmpeg.exe 和 ffprobe.exe 位于 PATH 中，并在 Windows 桌面会话中运行以下命令。

    .\test\run.ps1

测试会生成音视频样本、窗口截图和临时配置，验证批量转换、重名保护、视频合并与取消等行为。这些产物写入 test 目录，不应提交。

## 贡献者

| 贡献者 | 主要贡献 |
| --- | --- |
| [Vanguard1946](https://github.com/Vanguard1946) | 发起并维护项目，确定功能需求，测试实际使用效果。 |
| [OpenAI Codex](https://openai.com/codex/)（AI 编程助手） | 协助设计界面、编写代码、调试并进行自动化测试。 |

本项目是独立开发的图形前端，与 FFmpeg 官方项目无隶属关系。
