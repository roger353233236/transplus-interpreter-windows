# 译加 AI 同传 for Windows

TransPlus AI Interpreter is a Windows desktop client for live bilingual captions. It uses Alibaba Cloud Qwen LiveTranslate 3.8 for both transcription and translation.

## 安装与使用

1. 在 [Releases](../../releases) 下载 0.12 的 Windows 安装 ZIP，解压并双击安装程序。面向 Windows 10/11（x64，.NET Framework 4.8）。0.12 的安装程序未做 Authenticode 签名。
2. 在「设置」填你自己的百炼地域（北京或新加坡）、业务空间 ID 和 API Key。不要把 Key 发到聊天、Issue 或 Pull Request。
3. 选电脑声音或麦克风，选译出语，然后点「开始同传」。译入语由千问自动识别。会中更换译出语时，新连接就绪后再交接；新连接失败时继续尝试使用旧会话。

原文和译文左右各半，字幕先从顶部出字，到中间才开始滚动。两栏字号可独立调，最近三行保持实色。字幕分段不会删除历史；200 ms 是客户端处理百炼停顿标记的阈值，并非服务端分段保证。

## 数据与费用

安装本身不联网。只有开始同传并确认后，应用才把所选音源传给阿里云百炼，API 费用由你自己的百炼账号承担。本应用不把音频或字幕保存成文件；本机会话内暂存字幕以便翻看。选择「安全保存」才会用 Windows 当前账户的 DPAPI 加密保存百炼配置。在软件中可「清除 Key」。

[百炼 LiveTranslate WebSocket 文档](https://help.aliyun.com/zh/model-studio/livetranslate-realtime-websocket-access)

## 构建

在 Windows PowerShell 运行 `./build.ps1`。脚本使用 Windows 上的 .NET Framework C# 编译器，无需下载安装依赖。输出在 `dist/`，包含应用及安装程序。`./build.ps1 -Test` 运行离线自测，不采音、不调用 API。自测仅写入本机测试结果，并在临时目录验证安装。

## License and branding

The source code and build scripts are licensed under the [MIT License](LICENSE). The TransPlus / 译加 names, trademarks and official logo are not part of that license. The source tree does not include the official logo artwork; do not use it to brand modified builds or forks or imply endorsement. See [BRANDING.md](BRANDING.md).

