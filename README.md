# qshot

打照一款基於Windows 最好用的截圖軟體!!

採用以下專案HandyScreenshot、CaptureExplorer、ShareX、目前本项目仍处于开发中，开发进度参考下方路径图。；本项目采用 WPF/C# 开发，并开源。旨在为 WPF 开发者提供一个参考案例。Qt/C++ 开发



![summary](images/summary.png)

## 開發路線圖

* [x] 自动检测桌面 UI 元素外框，使裁剪框在 AutoDetect 模式下能够自动选中鼠标所在的 UI 元素；
* [x] Per-Monitor、High-Dpi 支持；
* [x] 截图裁剪框控件；
* [x] 放大镜控件：十字准星、颜色拾取器；
* [x] 设置面板及 Tray Icon；
* [x] 工具栏控件：
  * [x] 截图相关基础功能：保存（到本地）、复制（到剪切板）、取消、Pin 在桌面；
  * [x] 图片编辑相关功能：
    * [x] 图形绘制：矩形/圆形绘制、直线/折线绘制、箭头、文字输入；
    * [x] 涂鸦：笔、马克笔、马赛克；
    * [x] 撤销/重做、橡皮擦；



## 參考軟體

- 截圖軟體：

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

  - [DeskSoft HardCopy Pro](https://www.desksoft.com/HardCopyPro.htm) 

  - SnipArc


- 開源類

  - snow-shot https://github.com/mg-chao/snow-shot Rust Win/macOS
  
  - SnapNeo C++ Win
  
  - YGShot C++ Win
  
  - SnowAir https://github.com/CM-idea/SnowAir C++/Win
  
  - eSearch https://github.com/xushengfeng/eSearch
  
  - SunnyCapture https://github.com/XMuli/Sunny QT/C++ Win/Linux/macOS
  
  - MarkShot LInux Rust https://github.com/jswysnemc/mark-shot
  
  - Captura https://github.com/MathewSachin/Captura
  
  - GifCapture https://github.com/chenjing1294/GifCapture
  
  - SnapFind https://github.com/Loecedas/SnapFind C# Win *截图 OCR 识别与搜索工具*
  
  - PicViewer https://gitee.com/rgyxh/picviewer/releases 看圖參考圖軟體
  
    | 金山截圖 3.3                                                 | QQ截图 3.0 (OCR)                                             | Snipaste  | Capture .NET | PixPin    |
    | ------------------------------------------------------------ | ------------------------------------------------------------ | --------- | ------------ | --------- |
    | ![image-20261221230401540](C:\Users\PIN\Desktop\git\HandyScreenshot-Native-Source\README\image-20261221230401540.png) | ![image-20261221231108855](C:\Users\PIN\Desktop\git\HandyScreenshot-Native-Source\README\image-20261221231108855.png) | 约 1.2 MB | 是           | 是（MIT） |
    | I                                                            |                                                              |           |              |           |
    |                                                              |                                                              |           |              |           |
  
- TINKER https://github.com/liriliri/tinker TypeScript Win/MacOS/Linux 開源桌面效率工具箱


- 快速鍵顯示：Carnac https://github.com/doggy8088/carnac C#/keyviz/KeyCastOW

- 快速鍵小抄：FlyKey鍵指如飛/Cheatsheet

- 效率工具：RunAny/Quicker/[不忙盒子](https://github.com/bm-qihengzhi/BmScriptsBox)/uTools

- 搜尋工具：Everything/[WinShun](https://github.com/LingCore/WinShun)/Lertaro C# Win

- 放大鏡：Zzoom/OneLoupe/

- 取色器：Free_Color_Picker/color_snatch/InstantEyedropper/JustColorPicker

- 螢幕標註&白板：[Markon](https://github.com/ifer47/markeron )/IPEVO Annotator/Screenink/水豚鼠标助手/[Inkeys](https://github.com/Alan-CRL/Inkeys/)/glnk/ppinkS (C#)/準教鞭x/OpenBoard/ZoomIt/[viz-annotate](https://github.com/gupingan/viz-annotate) (Rust+Tauri) /

- 拼圖工具：PureRef

  | 水豚鼠标助手(閉源)(60M)            | Markon                                                       | IPEVO Annotato                                               | Epic.Pen                                                     | Screenink |
  | ---------------------------------- | ------------------------------------------------------------ | ------------------------------------------------------------ | ------------------------------------------------------------ | --------- |
  | ![image-158](images/image-158.png) | ![image-20261220094628090](C:\Users\PIN\AppData\Roaming\Typora\typora-user-images\image-20261220094628090.png) | <img src="https://cdn.shopify.com/s/files/1/0757/7131/4468/files/software-annotator-feature-advanced_tools.jpg?v=1705906262" alt="software-annotator-feature-advanced_tools" style="zoom:67%;" /> | 是                                                           | 是（MIT） |
  | Inkeys                             | 準教鞭                                                       | ZoomIt                                                       | Pointofix                                                    |           |
  |                                    |                                                              |                                                              | <img src="C:\Users\PIN\Desktop\git\HandyScreenshot-Native-Source\README\image-20261222001627332.png" alt="image-20261222001627332" style="zoom:33%;" /> |           |

- 尺：ScreenRuler/WinImage

| ScreenRuler | WndSizer                                                     | YKRuler | ScreenRuler |      |      |
| ----------- | ------------------------------------------------------------ | ------- | ----------- | ---- | ---- |
|             | <img src="C:\Users\PIN\Desktop\git\HandyScreenshot-Native-Source\README\image-20261222002153166.png" alt="image-20261222002153166" style="zoom: 25%;" /> |         |             |      |      |
|             |                                                              |         |             |      |      |
|             |                                                              |         |             |      |      |

其他工具：ConvertZZ/PaperTodo 极简windows便签 https://meta.appinn.net/t/topic/87156 c#

















