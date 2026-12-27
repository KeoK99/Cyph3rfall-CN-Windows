import dnfile, struct, sys

PATH = r"E:\迅雷下载\软件\黑客帝国屏保\Cyph3rfall-Windows-1.0-x64\Cyph3rfall_extracted.dll"
pe = dnfile.dnPE(PATH)
md = pe.net.mdtables
d = open(PATH, "rb").read()

def rva2off(rva):
    for s in pe.sections:
        vs = s.Misc_VirtualSize or s.SizeOfRawData
        if s.VirtualAddress <= rva < s.VirtualAddress + max(vs, s.SizeOfRawData):
            return s.PointerToRawData + (rva - s.VirtualAddress)
    return None

# opcode -> (name, operand_size)  operand_size: 0 none, 1 int8, 2 int16, 4 int32/8, 8 int64, 'switch'
OP = {}
def setops(spec, base, names):
    for i, n in enumerate(names):
        OP[base+i] = (n, spec)

setops(0, 0x00, ["nop","break","ldarg.0","ldarg.1","ldarg.2","ldarg.3","ldloc.0","ldloc.1",
  "ldloc.2","ldloc.3","stloc.0","stloc.1","stloc.2","stloc.3","ldarg.s","ldarga.s","starg.s",
  "ldloc.s","ldloca.s","stloc.s","ldnull","ldc.i4.m1","ldc.i4.0","ldc.i4.1","ldc.i4.2","ldc.i4.3",
  "ldc.i4.4","ldc.i4.5","ldc.i4.6","ldc.i4.7","ldc.i4.8","ldc.i4.s","ldc.i4","ldc.i8","ldc.r4","ldc.r8"])
for op,sz in [(0x0e,1),(0x0f,1),(0x10,1),(0x11,1),(0x12,1),(0x13,1),(0x1f,1),(0x20,4),(0x21,8),(0x22,4),(0x23,8)]:
    OP[op] = (OP[op][0], sz)
OP[0x25] = ("dup",0); OP[0x26] = ("pop",0)
OP[0x27] = ("jmp",4); OP[0x28] = ("call",4); OP[0x29] = ("calli",4); OP[0x2a] = ("ret",0)
for i,n in enumerate(["br.s","brfalse.s","brtrue.s","beq.s","bge.s","bgt.s","ble.s","blt.s",
  "bne.un.s","bge.un.s","bgt.un.s","ble.un.s","blt.un.s","br","brfalse","brtrue","beq","bge","bgt",
  "ble","blt","bne.un","bge.un","bgt.un","ble.un","blt.un"]):
    OP[0x2b+i] = (n, 1 if i < 14 else 4)
OP[0x45] = ("switch","switch")
for i,n in enumerate(["ldind.i1","ldind.u1","ldind.i2","ldind.u2","ldind.i4","ldind.u4","ldind.i8",
  "ldind.i","ldind.r4","ldind.r8","ldind.ref","stind.ref","stind.i1","stind.i2","stind.i4","stind.i8",
  "stind.r4","stind.r8","add","sub","mul","div","div.un","rem","rem.un","and","or","xor","shl",
  "shr","shr.un","neg","not","conv.i1","conv.i2","conv.i4","conv.i8","conv.r4","conv.r8","conv.u4","conv.u8"]):
    OP[0x46+i] = (n,0)
OP[0x6f] = ("callvirt",4); OP[0x70] = ("cpobj",4); OP[0x71] = ("ldobj",4); OP[0x72] = ("ldstr",4)
OP[0x73] = ("newobj",4); OP[0x74] = ("castclass",4); OP[0x75] = ("isinst",4); OP[0x76] = ("conv.r.un",0)
OP[0x79] = ("unbox",4); OP[0x7a] = ("throw",0); OP[0x7b] = ("ldfld",4); OP[0x7c] = ("ldflda",4)
OP[0x7d] = ("stfld",4); OP[0x7e] = ("ldsfld",4); OP[0x7f] = ("ldsflda",4); OP[0x80] = ("stsfld",4)
OP[0x81] = ("stobj",4)
for i,n in enumerate(["conv.ovf.i1.un","conv.ovf.i2.un","conv.ovf.i4.un","conv.ovf.i8.un","conv.ovf.u1.un",
  "conv.ovf.u2.un","conv.ovf.u4.un","conv.ovf.u8.un","conv.ovf.i.un","conv.ovf.u.un","box","newarr","ldlen","ldelema"]):
    OP[0x82+i] = (n, 4 if i in (11,13) else 0)
for i,n in enumerate(["ldelem.i1","ldelem.u1","ldelem.i2","ldelem.u2","ldelem.i4","ldelem.u4","ldelem.i8",
  "ldelem.i","ldelem.r4","ldelem.r8","ldelem.ref","stelem.i","stelem.i1","stelem.i2","stelem.i4",
  "stelem.i8","stelem.r4","stelem.r8","stelem.ref"]):
    OP[0x90+i] = (n,0)
OP[0xa2] = ("stelem",4); OP[0xa3] = ("unbox.any",4)
for i,n in enumerate(["conv.ovf.i1","conv.ovf.u1","conv.ovf.i2","conv.ovf.u2","conv.ovf.i4","conv.ovf.u4","conv.ovf.i8","conv.ovf.u8"]):
    OP[0xb3+i] = (n,0)
OP[0xc2] = ("refanyval",4); OP[0xc3] = ("ckfinite",0); OP[0xc6] = ("mkrefany",4)
OP[0xd0] = ("ldtoken",4); OP[0xd1] = ("conv.u2",0); OP[0xd2] = ("conv.u1",0); OP[0xd3] = ("conv.i",0)
OP[0xd4] = ("conv.ovf.i",0); OP[0xd5] = ("conv.ovf.u",0); OP[0xd6] = ("add.ovf",0); OP[0xd7] = ("add.ovf.un",0)
OP[0xd8] = ("mul.ovf",0); OP[0xd9] = ("mul.ovf.un",0); OP[0xda] = ("sub.ovf",0); OP[0xdb] = ("sub.ovf.un",0)
OP[0xdc] = ("endfinally",0); OP[0xdd] = ("leave",4); OP[0xde] = ("leave.s",1); OP[0xdf] = ("stind.i",0)
OP[0xe0] = ("conv.u",0)

US = pe.net.metadata.streams.get(b'#US')
def user_string(token):
    rid = token & 0x00ffffff
    try:
        return US.get(rid).value
    except Exception:
        return None

def dump_method(mi):
    m = md.MethodDef.rows[mi-1]
    off = rva2off(m.Rva)
    if off is None: return
    flags = struct.unpack_from('<H', d, off)[0]
    if (flags & 3) == 3:
        hdr = ((flags >> 12) & 0xf) * 4
        size = struct.unpack_from('<I', d, off+4)[0]
    else:
        hdr = 1
        size = flags >> 2
    start = off + hdr
    end = start + size
    print(f"=== [{mi}] {m.Name.value}  rva={hex(m.Rva)} off={hex(start)} size={size}")
    p = start
    while p < end:
        op_pos = p
        op = d[p]
        name, osz = OP.get(op, (f"unk_{op:02x}", 0))
        v = ""
        if osz == 0: pass
        elif osz == 1:
            x = struct.unpack_from('<b', d, p+1)[0]; v = str(x) if name.startswith('ldc.') else f'0x{x&0xff:02x}({x})'; p += 1
        elif osz == 2:
            x = struct.unpack_from('<h', d, p+1)[0]; v = str(x); p += 2
        elif osz == 4:
            x = struct.unpack_from('<i', d, p+1)[0]
            v = f"0x{x&0xffffffff:08x} ({x})"
            if name == "ldstr":
                s = user_string(x)
                if s: v += f" {s!r}"
            p += 4
        elif osz == 8:
            x = struct.unpack_from('<q', d, p+1)[0]; v = str(x); p += 8
        elif osz == "switch":
            n = struct.unpack_from('<I', d, p+1)[0]; v = f"count={n}"; p += 4 + 4*n
        print(f"  {hex(op_pos)} IL_{op_pos-start:04x}: {name} {v}")
        p += 1

if __name__ == "__main__":
    for a in sys.argv[1:]:
        dump_method(int(a))
