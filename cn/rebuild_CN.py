import os, struct, shutil, zlib, sys
import zopfli.zlib as zopfli_zlib

SRC_DIR = r"E:\迅雷下载\软件\黑客帝国屏保\Cyph3rfall-Windows-1.0-x64"
OUT_DIR = SRC_DIR + "-CN"
ORIG_SCR = os.path.join(SRC_DIR, "Cyph3rfall.scr")
PATCHED_DLL = r"D:\AI storage space\WorkBuddy\spaces\2026_12_02_20-30-27\work_cyph3rfall\Cyph3rfall_patched_CN.dll"
OUT_SCR = os.path.join(OUT_DIR, "Cyph3rfallCN.scr")

BUNDLE_HEADER = 0x47eddec
HEADER_END = 0x47f48e5          # end of last file entry (3 bytes padding follows)
HEADER_SIZE = 0x47f48e8 - BUNDLE_HEADER
DATA_START = 0x987e00           # entry 0 compressed data
ENTRY0_CSIZE = 0x11460          # original compressed size
NEXT_DATA = DATA_START + ENTRY0_CSIZE   # 0x999260
APPHOST_PTR_OFF = 0x7f9b70      # stores absolute file offset of bundle header

orig = open(ORIG_SCR, "rb").read()
assert len(orig) == 0x47f85f8
assert struct.unpack_from("<Q", orig, APPHOST_PTR_OFF)[0] == BUNDLE_HEADER

# Parse bundle header
p = BUNDLE_HEADER
major, minor, nfiles = struct.unpack_from("<IIi", orig, p); p += 12
assert (major, minor, nfiles) == (6, 0, 456), (major, minor, nfiles)
def read_s7(p):
    b0 = orig[p]; p += 1
    if b0 < 0x80: ln = b0
    else:
        b1 = orig[p]; p += 1
        ln = ((b1 << 7) | (b0 & 0x7f))
    return orig[p:p+ln], p + ln
bundle_id, p = read_s7(p)
deps_off, deps_sz, rc_off, rc_sz, flags = struct.unpack_from("<qqqqQ", orig, p); p += 40
entries_start = p
entries = []
for i in range(nfiles):
    off, sz, csz = struct.unpack_from("<qqq", orig, p); p += 24
    ftype = orig[p]; p += 1
    name, p = read_s7(p)
    entries.append((off, sz, csz, ftype, name))
assert p == HEADER_END, (hex(p), hex(HEADER_END))

# Compress patched DLL (raw DEFLATE)
comp = zopfli_zlib.compress(open(PATCHED_DLL, "rb").read())[2:-4]
delta = len(comp) - ENTRY0_CSIZE
print("new compressed size", len(comp), "delta", delta)
assert delta < 0

def adjust(off):
    return off + delta if off >= NEXT_DATA else off

# Build new header bytes
new_hdr = bytearray()
new_hdr += struct.pack("<IIi", major, minor, nfiles)
new_hdr += bytes([len(bundle_id)]) + bundle_id
new_hdr += struct.pack("<qqqqQ", adjust(deps_off), deps_sz, adjust(rc_off), rc_sz, flags)
for i, (off, sz, csz, ftype, name) in enumerate(entries):
    if i == 0:
        assert off == DATA_START and sz == 0x1f400 and csz == ENTRY0_CSIZE
        new_hdr += struct.pack("<qqq", off, sz, len(comp)) + bytes([ftype, len(name)]) + name
    else:
        new_hdr += struct.pack("<qqq", adjust(off), sz, csz) + bytes([ftype, len(name)]) + name
assert len(new_hdr) == HEADER_END - BUNDLE_HEADER
new_hdr += orig[HEADER_END:0x47f48e8]   # 3-byte alignment padding
assert len(new_hdr) == HEADER_SIZE

new_header_off = BUNDLE_HEADER + delta
new_file_size = new_header_off + HEADER_SIZE

out = bytearray()
out += orig[:DATA_START]
out += comp
out += orig[NEXT_DATA:BUNDLE_HEADER]
out += new_hdr

# Update apphost bundle header pointer
struct.pack_into("<Q", out, APPHOST_PTR_OFF, new_header_off)

# Clear Authenticode security directory (dd4) and update PE checksum
pe = struct.unpack_from("<I", out, 0x3c)[0]
opt = pe + 24
magic = struct.unpack_from("<H", out, opt)[0]
dd = opt + (112 if magic == 0x20b else 96)
struct.pack_into("<II", out, dd + 4 * 8, 0, 0)
struct.pack_into("<I", out, opt + 64, 0)
total = 0
for i in range(0, len(out), 2):
    total = (total + (out[i] | (out[i+1] << 8))) & 0xffffffff
total = (total & 0xffff) + (total >> 16)
cksum = (((total & 0xffff) + (total >> 16)) & 0xffff) + len(out)
struct.pack_into("<I", out, opt + 64, cksum & 0xffffffff)

assert len(out) == new_file_size
os.makedirs(OUT_DIR, exist_ok=True)
open(OUT_SCR, "wb").write(out)
cmd = open(os.path.join(SRC_DIR, "Install.cmd"), encoding="ascii").read()
cmd = cmd.replace("%~dp0Cyph3rfall.scr", "%~dp0Cyph3rfallCN.scr")
cmd = cmd.replace("running Install.cmd", "running InstallCN.cmd")
cmd = cmd.replace("Right-click Install.cmd", "Right-click InstallCN.cmd")
open(os.path.join(OUT_DIR, "InstallCN.cmd"), "w", encoding="ascii", newline="\r\n").write(cmd)
print("written", OUT_SCR, len(out), "bytes; header at", hex(new_header_off), "checksum", hex(cksum))
