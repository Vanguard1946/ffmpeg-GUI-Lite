# ffmpeg GUI-Lite

[简体中文](README.md) · **English**

A lightweight, portable Windows GUI for FFmpeg and ffprobe. Drag in files to convert audio and video in batches, adjust bitrates, merge clips, or inspect media streams.

**The app interface is in Simplified Chinese.** This guide includes the Chinese labels so you can find each control.

![Video conversion screen with a file drop area and output settings](docs/main.png)

## Quick start

1. On Windows with .NET Framework 4.8 or a later 4.x release, download the portable ZIP from the project's Releases page. Extract it to a folder you can write to. You can also build the app from source below.
2. Install [FFmpeg and ffprobe](https://ffmpeg.org/download.html) separately. If both programs are already on your system `PATH`, you can skip this step. Otherwise, place them in a `bin` folder next to the app.
3. Open `ffmpeg GUI-Lite.exe`. To select a custom build, click **路径设置** (Paths) and choose `ffmpeg.exe`. Leave the ffprobe field blank to look for `ffprobe.exe` in the same folder first.
4. Drag files into the window, choose a task and output settings, then click **开始转换** (Start conversion) or **开始合并** (Start merge).

## Features

| Sidebar label | What you can do |
| --- | --- |
| 视频转换 · Video | Convert to MP4, MKV, MOV, AVI, WebM, or TS. Adjust quality, bitrate, resolution, and frame rate. |
| 音频转换 · Audio | Extract audio from a video or convert to MP3, M4A, WAV, FLAC, AAC, OGG, or Opus. |
| 视频合并 · Merge | Use **上移** (Move up) and **下移** (Move down) to reorder clips. **兼容合并** re-encodes clips to match the first clip’s dimensions and frame rate. **快速合并** copies compatible streams without re-encoding. |
| 媒体信息 · Media info | View and copy duration, bitrate, codec, resolution, and track details. |

To set a target video bitrate, select **指定码率** under **画质模式**, then enter a value in kbps. Available encoders depend on your FFmpeg build.

## Output and privacy

The app prefixes output names with `输出_` and adds a number to avoid overwriting files. For example, converting `clip.mkv` to MP4 twice produces `输出_clip.mp4` and `输出_clip (1).mp4`. Merged files use the first clip’s name.

Conversion and merging use the first non-cover video stream and the first audio track. Subtitles and additional audio tracks are omitted.

The app stores tool paths and preferences in `settings.xml` next to the executable. Leave this file out of shared copies and check screenshots for local paths. The [full usage notes](portable/使用说明.txt) are in Chinese.

## Build from source

The app uses C# and Windows Forms. Run the following command in PowerShell from the project root on Windows.

    .\build.ps1

The script draws the app icon and uses the .NET Framework C# compiler to build `portable\ffmpeg GUI-Lite.exe`.

## Run the tests

Make sure both `ffmpeg.exe` and `ffprobe.exe` are on your `PATH`. Run this command from the project root in a Windows desktop session.

    .\test\run.ps1

The tests cover batch conversion, file name collisions, video merging, and cancellation. They generate sample media, screenshots, and temporary settings under `test`. Keep these files out of commits.

## Contributors

| Contributor | Contributions |
| --- | --- |
| [Vanguard1946](https://github.com/Vanguard1946) | Created and maintains the project, defines feature requirements, and tests the app in everyday use. |
| [OpenAI Codex](https://openai.com/codex/) (AI coding assistant) | Helped design the interface, implement features, debug the app, and run automated tests. |

This project is an independent front end and is not affiliated with the FFmpeg project.
