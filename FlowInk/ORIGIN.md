# FlowInk integration

Copied from the user-provided `FlowInk-1.5.0` source folder. The original project
declares version `1.5.0-rc2` and targets .NET 8 for Windows. Its README, resources,
documentation and author information are retained. The original README lists its
license as `TBD`; this integration does not assign a new license to that code.

FlowInk is adapted as a .NET 5 WPF class library (`FlowInk.Integrated.dll`).
Its application entry point is excluded: HandyScreenshot creates the annotation
window inside the existing process. No separate FlowInk executable is built or
launched. Icons and default settings are embedded resources. Preferences are
stored under `%LOCALAPPDATA%/HandyScreenshot/FlowInk`, with migration from the
previous FlowInk settings when available. The pen, drawing, history, dialogs and
click-through functions retain their original implementation.
