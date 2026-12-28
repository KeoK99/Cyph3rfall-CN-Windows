# Cyph3rfall 中文版 1.1（Windows x64）

基于 [Cyph3rfall for Windows](https://github.com/ikaazu/Cyph3rfall-Windows) 源码制作的中文增强版：保留中文雨滴字符集，并将**时间与日期改为由持续下落的字符组成的动态浮雕效果**。

## 1.1 版改动

| 项目 | 1.0 中文版 | 1.1 中文版 |
| --- | --- | --- |
| 雨滴字符集 | 23 个简体汉字 + 数字/英文/符号 | 不变（已直接整合进源码） |
| 时间 / 日期 | 普通文字叠加层 | **下落字符构成的动态浮雕字** |
| 浮雕质感 | 无 | 左上光源梯度明暗 + 流动光泽 + 右下投影 |
| 版本标识 | 1.0 | 1.1（设置页 About / 文件版本同步） |

**动态浮雕时钟的实现**：先把当前时间与日期栅格化为高度掩模，按 3×3 平滑后计算左上方向的梯度得到凸起浮雕明暗；时钟区域内的每个字符格持续向下滚动并随机更换为雨滴字符（汉字、数字、英文、符号），叠加随时间流动的光泽与 1px 右下投影。掩模按内容缓存，时间文本变化时重建，每帧只重绘可见字符。

原有设置项全部保留：`Show local time`、`Show date`、`Let rain show through the time and date`、`Match the rain color preset or Spectrafall cycle color`、`Size`、`ClockFont`，以及时钟在画面上方轻微漂移以减轻静态像素。

中文字符集：`矩阵代码世界网络数据未来密钥节点信号终端系统光`

## 文件清单

成品目录（`Cyph3rfall-Windows-1.1-x64-CN/`）：

- `Cyph3rfallCN11.scr` — 1.1 中文版屏保主程序（Windows x64，.NET 10 单文件自包含，约 72 MiB）
- `InstallCN.cmd` — 中文版安装脚本，右键「以管理员身份运行」，安装为 `%SystemRoot%\System32\Cyph3rfall.scr`
- `中文说明_CN.txt` — 面向普通用户的中文安装、使用与卸载说明
- `README_CN.md` — 本文件，中文技术说明与构建方法

源码改动：

- `src/Cyph3rfall/Rendering/EmbossClock.cs` — 1.1 新增：动态浮雕字符时钟渲染器
- `src/Cyph3rfall/Rendering/Overlays.cs` — 时钟叠加层接入 `EmbossClock`
- `src/Cyph3rfall/Rendering/GlyphColumn.cs` — 中文字符集 `MatrixGlyphPool`
- `src/Cyph3rfall/Cyph3rfall.csproj` — 版本号 1.1.0.0

`cn/` 目录保留 1.0 版二进制补丁脚本（`patch_CN.py`、`rebuild_CN.py`、`analyze_CN.py`、`ildump_CN.py`）作为历史参考；1.1 版直接由源码构建，无需二进制补丁。

## 从源码构建

需要 Windows x64 与 .NET 10 SDK（`global.json` 指定 10.0.400，`rollForward: latestPatch`）：

```bash
dotnet test
dotnet publish src/Cyph3rfall/Cyph3rfall.csproj -c Release -p:PublishProfile=Portable
```

`artifacts/publish/Portable/` 下生成单文件 `Cyph3rfall.exe`，将其复制并改名为 `Cyph3rfallCN11.scr` 即可作为屏保使用或安装。

## 验证结果

- `dotnet test` 全部通过（含字符集、时钟、渲染与设置测试）。
- 中文版 `.scr` 已在 Windows 实机启动并核对时钟/日期字符浮雕效果。

## 已知限制

- 修改后原数字签名失效；Windows SmartScreen 可能提示「未知发布者」，确认来源后选择「仍要运行」。
- 仅适用于 Windows 11 x64；不适用于 macOS（`.scr` 为 Windows PE 程序，macOS 需使用作者独立发布的 Swift/AppKit 版本）。
- 时钟效果依赖字体与 DPI 缩放，极端窄屏下会自动缩小以适配宽度。
- 72 MiB 的 `Cyph3rfallCN11.scr` 超过 GitHub Contents API 单文件大小限制，不纳入 Git 仓库；请从 Release 资产下载或按上述步骤构建。

## 致谢与许可

原项目由 Greg Stock（ikaazu）开发，官网 <https://cyph3rfall.app>，原仓库 <https://github.com/ikaazu/Cyph3rfall-Windows>。本中文增强版仅修改字符集、时钟渲染与版本信息，版权归原作者所有。
