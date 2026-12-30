# Cyph3rfall 中文版 1.6（Windows x64）

基于 [Cyph3rfall for Windows](https://github.com/ikaazu/Cyph3rfall-Windows) 源码制作的中文增强版：保留中文雨滴字符集，时间与日期由主雨幕正在下落的字符填充显现，并设置界面默认简体中文、支持 6 种界面语言实时切换（程序英文名称 `Cyph3rfall` 在所有语言下保持不变）。

## 版本演进

| 项目 | 1.0 | 1.1 | 1.2 | 1.3 | 1.4 | 1.5 | 1.6 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 雨滴字符集 | 23 个简体汉字 + 数字/英文/符号 | 整合进源码 | 不变 | 不变 | 不变 | 不变 | 不变 |
| 时间 / 日期 | 普通文字叠加层 | 下落字符动态浮雕字 | 独立雨痕亮度时钟 | 主雨幕下落字符亮度填充 | 同 1.3 | 雨幕融入度柔和校准 | 白色再降 30%、边缘再柔化 30%，可切换清晰模式 |
| 独立时钟图层 | 有 | 有 | 有 | 无 | 无 | 无 | 朦胧模式：无；关闭时恢复清晰文本 |
| 字号可调范围 | 36–144 | 36–144 | 36–288 | 36–288 | 36–288 | 36–288 | 36–288 |
| 设置界面语言 | 英文 | 英文 | 英文 | 英文 | **默认简体中文，可切换 6 种语言** | 同 1.4 | 同 1.4 |
| 版本标识 | 1.0 | 1.1 | 1.2 | 1.3 | 1.4 | 1.5 | 1.6（设置页与文件版本同步） |

## 1.6 朦胧模式与消息字体设置

- 时间/日期白色在 1.5 基础上再减弱 30%（`whiteGain` 0.25/0.36 → 0.175/0.252，笔画内字符向白插值的 `lit` 再乘 0.70），边缘模糊软化约 30%（模糊半径 1–3 → 2–4，模糊权重 0.62 → 0.70）。
- 「时间」页新增**朦胧模式**勾选开关（默认开启，写入配置并随 JSON 导入导出）：
  - 开启：时间/日期由主雨幕下落字符亮度场柔和显现，无独立图层。
  - 关闭：恢复原清晰字体叠加层（`FormattedText` 直接绘制时间/日期，保留字体、字号、半透明与配色联动），消息也强制恢复清晰字体形式。
- 「消息」页新增**消息字体**下拉、**消息字号**滑块（8–72，默认 14）与**消息字体朦胧效果**勾选开关（仅在朦胧模式开启时可用）：开启时用模糊字模融入雨幕，关闭时以清晰字体绘制。
- 消息字母位置按实际字宽与半倍字距连续排布（`RainMessage.Stride` 为浮点列距，`MessageStride` 的 tracking 由 `0.18 × pxSize` 减至 `0.09 × pxSize`），36 号字可见空白间距较上一版减半且不重叠；消息文字与光晕颜色统一取自 `ClockColors`，与时间/日期完全一致（随「时钟颜色随配色联动」「半透明时钟」变化）。
- 「消息」页新增**停留时间（秒）**滑块（`MessageHoldSeconds`，1–30 秒，默认 5 秒），控制消息完整显示后停留至淡出的时长；同步写入 `settings.json`、随视觉配置 JSON 导入导出，并支持 6 种界面语言。

## 1.5 时钟融入度校准

在 1.3/1.4 主雨幕亮度填充的基础上降低「白字块」观感，使时间/日期更像自然浮现于雨滴之间：

- `RainClockLight.cs`：亮度场模糊半径增至 `pxSize * 0.014`（1–3 px），模糊权重提高到 0.62；`boostGain` 由 2.2/3.0 降至 2.0/2.7，`whiteGain` 由 0.32/0.45 降至 0.25/0.36，笔画内亮度与白度更柔和。
- `RainCanvas.cs`：笔画内同列延长段 16 → 14，半格补字仅在笔画核心（`light2 > 0.14`）绘制且 alpha 降至 120–205；`litGain` 0.35 → 0.32，笔画内 alpha 下限 175 → 150–165。
- 仍无独立时钟图层：时间/日期只栅格化为亮度场，不绘制任何自有字符；雨滴未到达的位置保持纯黑。

## 1.4 界面本地化

- 设置窗口所有标签、选项、提示、按钮、页签、关于页、颜色名称与消息预设短语均改为简体中文，仅保留程序英文名称 `Cyph3rfall`（以及网址、邮箱、版权人姓名等专有信息）。
- 设置窗口右上角新增「界面语言」选择器，包含 6 种语言：
  - 中文简体（默认）
  - 中文繁體
  - English
  - Español
  - Français
  - Русский
- 切换语言即时刷新整个设置窗口、颜色下拉列表、速度选项与消息预设，无需重启；所选语言随设置保存到 `%APPDATA%\Cyph3rfall\settings.json`，托盘菜单与快捷键占用提示同步本地化。
- 时间/日期渲染沿用 1.3 的实现：时间/日期先栅格化为柔和亮度场，主雨幕在绘制每一列下落字符时延长笔画内同列拖尾、补半格同列字符，再按像素亮度场提亮笔画内已有雨滴像素；无独立时钟图层、不凭空补字。

中文字符集：`矩阵代码世界网络数据未来密钥节点信号终端系统光`

## 文件清单

成品目录（`Cyph3rfall-Windows-1.6-x64-CN/`）：

- `Cyph3rfallCN16.scr` — 1.6 中文版屏保主程序（Windows x64，.NET 10 单文件自包含）
- `InstallCN.cmd` — 中文版安装脚本，右键「以管理员身份运行」，安装为 `%SystemRoot%\System32\Cyph3rfall.scr`
- `中文说明_CN.txt` — 面向普通用户的中文安装、使用与卸载说明
- `README_CN.md` — 本文件，中文技术说明与构建方法
- `Cyph3rfallCN16-Windows-x64.zip` — 上述四个文件的完整打包，保留中文文件名

源码改动（1.4 新增/更新）：

- `src/Cyph3rfall/Localization/UiStrings.cs` — 新增：6 种语言的完整界面字符串与语言元数据
- `src/Cyph3rfall/Windows/SettingsWindow.xaml` — 全部界面文本改为绑定；新增「界面语言」选择器
- `src/Cyph3rfall/Windows/SettingsWindow.xaml.cs` — 即时语言切换与动态列表重建
- `src/Cyph3rfall/Models/Cyph3rfallSettings.cs` — 新增 `Language` 字段及规范化
- `src/Cyph3rfall/Rendering/ColorPreset.cs` — 颜色名称按当前语言输出
- `src/Cyph3rfall/Services/ReleaseCheck.cs`、`VisualProfile.cs`、`TrayService.cs`、`App.xaml.cs` — 提示与托盘菜单本地化
- `src/Cyph3rfall/Cyph3rfall.csproj` — 版本号 1.6.0.0
- `distribution/InstallCN.cmd` — 同步引用 `Cyph3rfallCN16.scr`
- 1.6 新增/更新：`Models/Cyph3rfallSettings.cs`（`HazeMode`、`MessageFont`、`MessageSize`、`MessageHaze`）、`Rendering/Overlays.cs`（清晰时钟回退与消息朦胧字模）、`Rendering/RainCanvas.cs`、`Rendering/RainClockLight.cs`、`Windows/SettingsWindow.xaml(.cs)`、`Localization/UiStrings.cs`、`Services/VisualProfile.cs`、`tests/Cyph3rfall.Tests/HazeModeTests.cs`
- `tests/Cyph3rfall.Tests/LocalizationTests.cs` — 新增：6 语言完整性、设置持久化与界面实时切换测试

`cn/` 目录保留 1.0 版二进制补丁脚本作为历史参考；1.1 起直接由源码构建，无需二进制补丁。

## 从源码构建

需要 Windows x64 与 .NET 10 SDK（`global.json` 指定 10.0.400，`rollForward: latestPatch`）：

```bash
dotnet test
dotnet publish src/Cyph3rfall/Cyph3rfall.csproj -c Release -p:PublishProfile=PortableCompressed -p:Platform=x64
```

`artifacts/publish/PortableCompressed/` 下生成单文件 `Cyph3rfall.exe`，将其复制并改名为 `Cyph3rfallCN16.scr` 即可作为屏保使用或安装。

## 验证结果

- `dotnet test` 87/87 通过（含字符集、时钟、渲染、字号上限、本地化与设置测试）。
- 新增 `AllLanguagesHaveCompleteStrings`、`LanguagePersistsAndNormalizes`、`SettingsWindowSwitchesLanguageLive`，覆盖 6 种语言字符串完整性、语言持久化及界面实时切换。
- 修复全屏启动时极小初始尺寸导致的 `RainClockLight.Build` 参数异常（`Math.Clamp` 下限 16 大于上限 2），并新增回归测试 `RainCanvasSurvivesTinyInitialSize`（覆盖 1×1 至 1280×720 的尺寸突变）。
- 已视觉核对中文设置界面（雨幕、关于页与语言选择器）与英文切换效果。
- 1.5 视觉核对 100 / 200 字号预览图与动态帧差异，确认轮廓由下落字符自然浮现、白块感显著减弱。
- 1.6 新增 `HazeModeTests`（朦胧模式与清晰模式切换、消息字号变化、设置持久化与 JSON 导入导出、大字号消息字间距与时钟配色一致性、停留时间自定义）及 `SettingsWindowAppliesAndReadsMessageHoldSeconds`，100/100 通过；预览图 `artifacts/preview16c/v16_message_36_tight.png` 与 `Dark-tab1.png` 已核对。

## 已知限制

- 修改后原数字签名失效；Windows SmartScreen 可能提示「未知发布者」，确认来源后选择「仍要运行」。
- 仅适用于 Windows 11 x64；不适用于 macOS（`.scr` 为 Windows PE 程序，macOS 需使用作者独立发布的 Swift/AppKit 版本）。
- 时钟轮廓由背景雨滴密度决定，若将雨滴密度调至很低，轮廓会变淡；建议字号调大（最高 288）。
- 大体积 `.scr` 超过 GitHub Contents API 单文件大小限制，不纳入 Git 仓库；本地测试直接使用成品目录中的文件。

## 致谢与许可

原项目由 Greg Stock（ikaazu）开发，官网 <https://cyph3rfall.app>，原仓库 <https://github.com/ikaazu/Cyph3rfall-Windows>。本中文增强版仅修改字符集、时钟渲染、字号范围、界面本地化与版本信息，版权归原作者所有。
