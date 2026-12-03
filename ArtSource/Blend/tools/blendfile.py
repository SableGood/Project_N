# Minimal .blend reader (uncompressed, 64-bit little endian, Blender 4.x old header)
import struct, re
class Blend:
    def __init__(self, path):
        d = open(path, 'rb').read()
        assert d[:7] == b'BLENDER', 'not blend (compressed?)'
        self.psize = 8 if d[7:8] == b'-' else 4
        assert d[8:9] == b'v'
        self.d = d
        P = self.psize
        off = 12
        self.blocks = []
        self.byptr = {}
        while off < len(d):
            code = d[off:off+4]
            ln, = struct.unpack_from('<i', d, off+4)
            ptr, = struct.unpack_from('<Q' if P == 8 else '<I', d, off+8)
            sdna, cnt = struct.unpack_from('<ii', d, off+8+P)
            hdr = 16 + P
            blk = (code, ln, ptr, sdna, cnt, off+hdr)
            self.blocks.append(blk)
            if ptr: self.byptr[ptr] = blk
            if code == b'ENDB': break
            if code == b'DNA1': self._dna(off+hdr)
            off += hdr + ln
    def _dna(self, o):
        d = self.d
        assert d[o:o+4] == b'SDNA'; o += 4
        def strs(o, tag):
            assert d[o:o+4] == tag, (d[o:o+4], tag); o += 4
            n, = struct.unpack_from('<i', d, o); o += 4
            out = []
            for _ in range(n):
                e = d.index(b'\0', o); out.append(d[o:e].decode('latin1')); o = e + 1
            o = (o + 3) & ~3
            return out, o
        self.names, o = strs(o, b'NAME')
        self.types, o = strs(o, b'TYPE')
        assert d[o:o+4] == b'TLEN'; o += 4
        self.tlen = list(struct.unpack_from('<%dh' % len(self.types), d, o)); o += 2*len(self.types)
        o = (o + 3) & ~3
        assert d[o:o+4] == b'STRC'; o += 4
        n, = struct.unpack_from('<i', d, o); o += 4
        self.structs = []
        self.sidx = {}
        for i in range(n):
            t, nf = struct.unpack_from('<hh', d, o); o += 4
            fields = []
            off = 0
            for _ in range(nf):
                ft, fn = struct.unpack_from('<hh', d, o); o += 4
                name = self.names[fn]
                isptr = name.startswith('*') or name.startswith('(*')
                dims = [int(x) for x in re.findall(r'\[(\d+)\]', name)]
                cnt = 1
                for x in dims: cnt *= x
                size = (self.psize if isptr else self.tlen[ft]) * cnt
                bare = re.sub(r'\[.*', '', name).lstrip('*').replace('(*', '').replace(')()', '').replace(')', '')
                fields.append((bare, self.types[ft], isptr, dims, off, size))
                off += size
            self.structs.append((self.types[t], fields))
            self.sidx[self.types[t]] = i
    def fields(self, tname):
        return {f[0]: f for f in self.structs[self.sidx[tname]][1]}
    def get(self, tname, base, field):
        f = self.fields(tname)[field]
        _, ft, isptr, dims, off, size = f
        o = base + off
        if isptr:
            fmt = '<Q' if self.psize == 8 else '<I'
            if dims: return list(struct.unpack_from('<%d%s' % (size // self.psize, fmt[1]), self.d, o))
            return struct.unpack_from(fmt, self.d, o)[0]
        prim = {'int': 'i', 'float': 'f', 'short': 'h', 'char': 'b', 'uchar': 'B', 'double': 'd', 'int64_t': 'q', 'uint64_t': 'Q', 'int8_t': 'b', 'uint': 'I', 'ushort': 'H', 'int32_t': 'i', 'uint32_t': 'I', 'int16_t': 'h', 'uint8_t': 'B', 'bool': 'B'}
        if ft == 'char' and dims:
            raw = self.d[o:o+size]
            return raw.split(b'\0')[0].decode('utf-8', 'replace')
        if ft in prim:
            n = size // struct.calcsize(prim[ft])
            v = struct.unpack_from('<%d%s' % (n, prim[ft]), self.d, o)
            return v[0] if not dims else list(v)
        return o   # nested struct: return its offset
    def blk(self, ptr):
        return self.byptr.get(ptr)
    def by_code(self, code):
        return [b for b in self.blocks if b[0] == code]
    def sname(self, blk):
        return self.structs[blk[3]][0]
