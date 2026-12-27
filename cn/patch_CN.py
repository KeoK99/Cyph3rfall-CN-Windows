import os, struct, zlib, hashlib, shutil
import zopfli.zlib as zopfli_zlib

SRC_DIR = r"E:\迅雷下载\软件\黑客帝国屏保\Cyph3rfall-Windows-1.0-x64"
OUT_DIR = SRC_DIR + "-CN"
SCR = os.path.join(SRC_DIR, "Cyph3rfall.scr")
DLL = os.path.join(SRC_DIR, "Cyph3rfall_extracted.dll")
OUT_SCR = os.path.join(OUT_DIR, "Cyph3rfallCN.scr")

# Bundle entry 0 (Cyph3rfall.dll)
BUNDLE_HEADER = 0x47eddec
DLL_OFFSET = 0x987e00
DLL_SIZE = 0x1f400
DLL_CSIZE = 0x11460

# Metadata #US stream
US_FILE_OFFSET = 0x13a60
US_SLOT_OFFSET = 0x34c      # previously unused 'FOLLOW THE WHITE RABBIT' string
US_SLOT_LEN = 48            # 1 len byte + 46 UTF16 bytes + 1 sentinel
CHINESE = "矩阵代码世界网络数据未来密钥节点信号终端系统光"
assert len(CHINESE) == 23

# IL patch in MatrixGlyphPool.Build (IL_0000..IL_0026, 39 bytes)
IL_OFFSET = 0x459c
IL_LEN = 0x27

d = bytearray(open(DLL, "rb").read())
assert len(d) == DLL_SIZE

# 1. Replace unused #US slot with Chinese glyph string (exact same length)
us_abs = US_FILE_OFFSET + US_SLOT_OFFSET
assert d[us_abs] == 0x2f, hex(d[us_abs])
payload = CHINESE.encode("utf-16le") + b"\x00"
assert len(payload) == 47
d[us_abs:us_abs + US_SLOT_LEN] = bytes([0x2f]) + payload

# 2. Patch Build IL: List<char> pool.AddRange("矩阵...".ToCharArray()); nop pad
new_il = bytes.fromhex(
    "73ca01000a"   # newobj List<char>()
    "0a"           # stloc.0
    "06"           # ldloc.0
    "724c030070"   # ldstr 0x7000034c  (Chinese string)
    "28cc01000a"   # call string.ToCharArray()
    "6fcd01000a"   # callvirt List<char>.AddRange(char[])
) + b"\x00" * (IL_LEN - 22)
assert len(new_il) == IL_LEN
d[IL_OFFSET:IL_OFFSET + IL_LEN] = new_il

# 3. Recompress with raw DEFLATE
comp = zopfli_zlib.compress(bytes(d))[2:-4]   # strip zlib header & adler32 -> raw deflate
print("new compressed size", len(comp), "original", DLL_CSIZE, "delta", len(comp) - DLL_CSIZE)
assert len(comp) <= DLL_CSIZE, "compressed DLL no longer fits original bundle slot"

# 4. Build patched SCR keeping all bundle entry offsets intact
orig = bytearray(open(SCR, "rb").read())
block = comp + b"\x00" * (DLL_CSIZE - len(comp))
orig[DLL_OFFSET:DLL_OFFSET + DLL_CSIZE] = block

# 5. Clear invalid Authenticode security directory (dd4) and update PE checksum
pe = struct.unpack_from("<I", orig, 0x3c)[0]
opt = pe + 24
magic = struct.unpack_from("<H", orig, opt)[0]
dd = opt + (112 if magic == 0x20b else 96)
sec_rva, sec_size = struct.unpack_from("<II", orig, dd + 4 * 8)
print("clearing security dir", hex(sec_rva), hex(sec_size))
struct.pack_into("<II", orig, dd + 4 * 8, 0, 0)

# PE checksum (standard POSIX csum with 16-bit fold, checksum field excluded)
struct.pack_into("<I", orig, opt + 64, 0)
total = 0
for i in range(0, len(orig), 2):
    w = orig[i] | (orig[i + 1] << 8)
    total = (total + w) & 0xffffffff
total = (total & 0xffff) + (total >> 16)
cksum = ((total & 0xffff) + (total >> 16)) & 0xffff
cksum = (cksum + len(orig)) & 0xffffffff
struct.pack_into("<I", orig, opt + 64, cksum)

os.makedirs(OUT_DIR, exist_ok=True)
open(OUT_SCR, "wb").write(orig)
cmd = open(os.path.join(SRC_DIR, "Install.cmd"), encoding="ascii").read()
cmd = cmd.replace("%~dp0Cyph3rfall.scr", "%~dp0Cyph3rfallCN.scr")
cmd = cmd.replace("running Install.cmd", "running InstallCN.cmd")
cmd = cmd.replace("Right-click Install.cmd", "Right-click InstallCN.cmd")
open(os.path.join(OUT_DIR, "InstallCN.cmd"), "w", encoding="ascii", newline="\r\n").write(cmd)
print("written", OUT_SCR, len(orig), "bytes")
print("checksum", hex(cksum))
