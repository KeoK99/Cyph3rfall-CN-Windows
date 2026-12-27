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

# map MethodDef -> TypeDef
tmap = {}
for ti, td in enumerate(md.TypeDef.rows):
    if not td.MethodList:
        continue
    start = td.MethodList[0].row_index
    nxt = [r.MethodList[0].row_index for r in md.TypeDef.rows[ti+1:] if r.MethodList]
    end = nxt[0] if nxt else len(md.MethodDef.rows)+1
    for mi in range(start, end):
        tmap[mi] = td.TypeName.value

# print methods of selected types
targets = set(sys.argv[1:]) if len(sys.argv) > 1 else {"MatrixGlyphPool", "GlyphAtlas", "GlyphRaster"}
for mi, m in enumerate(md.MethodDef.rows, 1):
    tn = tmap.get(mi, "?")
    if tn in targets:
        off = rva2off(m.Rva)
        size = 0
        if m.Rva and off is not None:
            # fat header?
            b0 = d[off]
            if (b0 & 3) == 3:
                size = ((b0 >> 4) & 0x0FFF) * 4
                hdr = 12
            else:
                size = b0 >> 2
                hdr = 1
        print(f"[{mi}] {tn}.{m.Name} rva={hex(m.Rva)} off={hex(off) if off else None} code_size={size}")
