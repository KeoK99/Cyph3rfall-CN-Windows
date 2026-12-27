# Cyph3rfall 中文版（Windows x64）

本仓库基于 [Cyph3rfall for Windows 1.0](https://github.com/ikaazu/Cyph3rfall-Windows) 的官方发行包制作中文字符集改版：将雨滴字头中的日文半角片假名替换为简体汉字，保留原有的数字、英文与符号池，其余功能保持不变。

## 中文改动摘要

| 项目 | 原版 | 中文版 |
| --- | --- | --- |
| 雨滴字头字符集 | 半角片假名 `U+FF65–U+FF9F`（58 个） | 简体汉字 23 个 |
| 数字 / 英文 / 符号池 | `0-9`、`A-Z`、符号 | 完全保留 |
| 字符选取方式 | 每条雨流随机取 4 个字符 | 不变 |
| 运行平台 | Windows 11 x64 | Windows 11 x64 |

中文字符集：`矩阵代码世界网络数据未来密钥节点信号终端系统光`

## 文件清单

成品目录（`Cyph3rfall-Windows-1.0-x64-CN/`）：

- `Cyph3rfallCN.scr` — 中文版屏保主程序（约 75 MB，含 .NET 运行时，未纳入 Git 仓库）
- `InstallCN.cmd` — 中文版安装脚本，安装时将自身复制为 `%SystemRoot%\System32\Cyph3rfall.scr`
- `中文说明_CN.txt` — 面向普通用户的中文安装、使用与卸载说明
- `README_CN.md` — 本文件，中文技术说明与复现方法

补丁与分析脚本（`cn/`）：

- `patch_CN.py` — 修改主程序集 `#US` 字符串堆与 `MatrixGlyphPool.Build` 的 IL，并生成初版补丁
- `rebuild_CN.py` — 按 .NET 单文件 bundle 规范重建中文版 `.scr`
- `analyze_CN.py` — 基于 `dnfile` 列出类型与方法定义
- `ildump_CN.py` — CIL 反汇编工具，用于核对补丁前后的 IL 指令
- `Cyph3rfall_patched_CN.dll` — 补丁后的主程序集（128,000 字节，用于核对）

## 技术实现

原版 `.scr` 是 .NET 10 单文件打包的 Windows PE64 程序（Win32 GUI 子系统），包含 456 个内嵌条目，主程序集 `Cyph3rfall.dll` 以 raw DEFLATE 压缩内嵌在偏移 `0x987e00`，压缩长度 `0x11460`；bundle 头位于 `0x47eddec`，宿主内指针位于 `0x7f9b70`。

排查全部 IL 与资源后确认，唯一日文来源是 `MatrixGlyphPool.Build` 中循环生成的半角片假名 `U+FF65–U+FF9F`。补丁流程：

1. 复用元数据 `#US` 堆中一个未使用的等长字符串槽（偏移 `0x13a60 + 0x34c`，长度 48 字节），写入 23 个简体汉字的 UTF-16LE 串。
2. 将 `MatrixGlyphPool.Build` 的 IL（`0x459c`，39 字节）替换为 `newobj List<char>()` → `ldstr` → `string.ToCharArray()` → `List<char>.AddRange()`，其余字节用 `nop` 填充以保持长度不变。
3. 用 zopfli 以 raw DEFLATE 重新压缩主程序集，压缩结果小于原槽位长度。
4. 按 .NET 单文件 bundle 规范重建：更新 entry 0 的压缩长度，平移后续全部条目与 `deps.json`、`runtimeconfig.json` 的偏移，修正宿主中的 bundle 头指针。
5. 清除已失效的 Authenticode 安全目录（Data Directory 4），重新计算 PE 校验和。

## 复现方法

需要 Windows x64、Python 3 及依赖 `dnfile`、`zopfli`。

```bash
pip install dnfile zopfli
```

先从原版 `Cyph3rfall.scr` 解压出 entry 0（保存为 `Cyph3rfall_extracted.dll`）：

```python
import struct, zlib
d = open("Cyph3rfall.scr", "rb").read()
p = 0x47eddec + 12
def s7(p):
    b0 = d[p]; p += 1
    if b0 < 0x80: ln = b0
    else:
        b1 = d[p]; p += 1
        ln = ((b1 << 7) | (b0 & 0x7f))
    return d[p:p+ln], p + ln
_, p = s7(p); p += 40
off, size, csize = struct.unpack_from("<qqq", d, p)
open("Cyph3rfall_extracted.dll", "wb").write(zlib.decompress(d[off:off+csize], -15))
```

随后运行 `patch_CN.py` 生成 `Cyph3rfall_patched_CN.dll`，再运行 `rebuild_CN.py` 生成 `Cyph3rfallCN.scr`。脚本中 `SRC_DIR`、`OUT_DIR`、`PATCHED_DLL` 为本地绝对路径，按需修改。

## 验证结果

- 重建后全部 456 个 bundle 条目解压与尺寸校验通过；`deps.json`、`runtimeconfig.json` 位置正确。
- 中文版 `.scr` 已在 Windows 实机启动，无异常报错。
- 补丁后 IL 反汇编确认字头来源为 23 个简体汉字，无日文片假名残留。

## 已知限制

- 修改后原数字签名失效，SmartScreen 可能提示「未知发布者」，确认来源后选择「仍要运行」。
- 偏移与 IL 布局针对 Cyph3rfall for Windows 1.0 x64，不适用于其他版本或其他平台。
- 不适用于 macOS：`.scr` 为 Windows PE 程序。macOS 需使用作者独立发布的 Swift/AppKit 版本（v2.0.1，见 cyph3rfall.app），该版本与本补丁不兼容。
- 75 MB 的 `Cyph3rfallCN.scr` 超过 GitHub Contents API 单文件大小限制，因此未纳入 Git 仓库；请按上述复现步骤生成，或从本地成品目录获取。

## 致谢与许可

原项目由 Greg Stock（ikaazu）开发，官网 <https://cyph3rfall.app>，原仓库 <https://github.com/ikaazu/Cyph3rfall-Windows>。本中文版仅修改字符集与打包结构，版权归原作者所有。
