# HandyScreenshot

採用以下專案HandyScreenshot、CaptureExplorer、ShareX、

本项目是对目前 Windows 上最好用的截图工具 —— [Snipaste](https://www.snipaste.com/) —— 的一个模仿。不同点在于：Snipaste 采用 Qt/C++ 开发，未开源；本项目采用 WPF/C# 开发，并以 MIT 协议开源。旨在为 WPF 开发者提供一个参考案例。

目前本项目仍处于开发中，开发进度参考下方路径图。

![summary](images/summary.png)

## 路线图

* [x] 自动检测桌面 UI 元素外框，使裁剪框在 AutoDetect 模式下能够自动选中鼠标所在的 UI 元素；
* [x] Per-Monitor、High-Dpi 支持；
* [x] 截图裁剪框控件；
* [x] 放大镜控件：十字准星、颜色拾取器；
* [x] 设置面板及 Tray Icon；
* [x] 其它：全局/内置 HotKey 支持；
* [x] 工具栏控件：
  * [x] 截图相关基础功能：保存（到本地）、复制（到剪切板）、取消、Pin 在桌面；
  * [x] 图片编辑相关功能：
    * [x] 图形绘制：矩形/圆形绘制、直线/折线绘制、箭头、文字输入；
    * [x] 涂鸦：笔、马克笔、马赛克；
    * [x] 撤销/重做、橡皮擦；



## 參考軟體

- Capture .NET https://fishcodelib.com/capture.htm Win
- PixPin
- Snipaste
- PicPick 
- oCam
- ApowerREC
- Screen GIF
- VeiRun 快速啟動 https://meta.appinn.net/t/topic/91881
- Micasa image viewer
- SnagIt

開源類

- snow-shot https://github.com/mg-chao/snow-shot Rust Win/macOS
- SnapNeo C++ Win
- SnowAir https://github.com/CM-idea/SnowAir C++/Win
- eSearch https://github.com/xushengfeng/eSearch
- SunnyCapture https://github.com/XMuli/Sunny QT/C++ Win/Linux/macOS
- MarkShot LInux Rust https://github.com/jswysnemc/mark-shot
- Captura https://github.com/MathewSachin/Captura
- GifCapture https://github.com/chenjing1294/GifCapture
- Lertaro C# Win
- WinShun https://github.com/LingCore/WinShun
- SnapFind https://github.com/Loecedas/SnapFind C# Win *截图 OCR 识别与搜索工具*
- viz-annotate https://github.com/gupingan/viz-annotate Rust Tauri 
- PicViewer https://gitee.com/rgyxh/picviewer/releases 看圖參考圖軟體
- PaperTodo 极简windows便签 https://meta.appinn.net/t/topic/87156 c#
- TINKER https://github.com/liriliri/tinker TypeScript Win/MacOS/Linux 開源桌面效率工具箱
- OpenBoard
- ConvertZZ
- ppinkS C#/
- glnk

ScreenRuler 

SnipArc

KeyCastOW

keyviz

Carnac https://github.com/doggy8088/carnac C#





**基础信息**

| 软件                | 定位                             | 体积量级     | 便携   | 开源      |
| ------------------- | -------------------------------- | ------------ | ------ | --------- |
| **Micasa**          | 极简全屏、打开就看               | 约 1.2 MB    | 是     | 是（MIT） |
| Picasa Photo Viewer | 直接对标：极简看图（已停止更新） | 小（提取版） | 提取版 | 否        |
| void Image Viewer   | Everything 作者出品，轻量快速    | 约 0.4 MB    | 是     | 是（MIT） |
| ImageGlass          | 现代通用看图工具                 | 几十 MB      | 是     | 是（GPL） |
| IrfanView           | 经典工具型看图                   | 几 MB + 插件 | 是     | 否        |
| XnView MP           | 格式覆盖很全                     | 几十 MB      | 是     | 否        |
| 2345 看图王         | 国内功能型看图 / 图片管理        | 约 15–20 MB  | 否     | 否        |
| JPEGView            | 极简小工具                       | 约 1 MB      | 是     | 是（GPL） |
| Windows 照片        | 系统默认查看器                   | 系统内置     | 否     | 否        |

