# Blend → objects with world-space triangles + materials (Blender 4.2 DNA)
import struct, math
import numpy as np
from blendfile import Blend

def eul_mat(rot, mode):
    orders = {1: 'XYZ', 2: 'XZY', 3: 'YXZ', 4: 'YZX', 5: 'ZXY', 6: 'ZYX'}
    def R(ax, a):
        c, s = math.cos(a), math.sin(a)
        if ax == 'X': return np.array([[1,0,0],[0,c,-s],[0,s,c]])
        if ax == 'Y': return np.array([[c,0,s],[0,1,0],[-s,0,c]])
        return np.array([[c,-s,0],[s,c,0],[0,0,1]])
    o = orders.get(mode, 'XYZ')
    ang = {'X': rot[0], 'Y': rot[1], 'Z': rot[2]}
    m = np.eye(3)
    for ax in o: m = R(ax, ang[ax]) @ m
    return m

def quat_mat(q):
    w, x, y, z = q
    n = math.sqrt(w*w+x*x+y*y+z*z) or 1
    w, x, y, z = w/n, x/n, y/n, z/n
    return np.array([[1-2*(y*y+z*z), 2*(x*y-w*z), 2*(x*z+w*y)],
                     [2*(x*y+w*z), 1-2*(x*x+z*z), 2*(y*z-w*x)],
                     [2*(x*z-w*y), 2*(y*z+w*x), 1-2*(x*x+y*y)]])

def axang_mat(axis, ang):
    a = np.array(axis, float); n = np.linalg.norm(a)
    if n < 1e-9: return np.eye(3)
    a /= n; c, s = math.cos(ang), math.sin(ang); x, y, z = a
    return np.array([[c+x*x*(1-c), x*y*(1-c)-z*s, x*z*(1-c)+y*s],
                     [y*x*(1-c)+z*s, c+y*y*(1-c), y*z*(1-c)-x*s],
                     [z*x*(1-c)-y*s, z*y*(1-c)+x*s, c+z*z*(1-c)]])

class Reader:
    def __init__(self, path):
        self.b = b = Blend(path)
        self.objs = {}
        for blk in b.by_code(b'OB\0\0'):
            base = blk[5]
            name = b.get('ID', b.get('Object', base, 'id'), 'name')[2:]
            self.objs[blk[2]] = (name, base)
        self._world = {}

    def g(self, t, base, f): return self.b.get(t, base, f)

    def world(self, ptr):
        if ptr in self._world: return self._world[ptr]
        name, o = self.objs[ptr]
        G = lambda f: self.g('Object', o, f)
        loc = np.add(G('loc'), G('dloc'))
        size = np.multiply(G('size'), G('dscale'))
        mode = G('rotmode')
        if mode == 0: R = quat_mat(G('dquat')) @ quat_mat(G('quat'))
        elif mode == -1: R = axang_mat(G('drotAxis'), G('drotAngle')) @ axang_mat(G('rotAxis'), G('rotAngle'))
        else: R = eul_mat(G('drot'), mode) @ eul_mat(G('rot'), mode)
        M = np.eye(4); M[:3, :3] = R @ np.diag(size); M[:3, 3] = loc
        par = G('parent')
        if par and par in self.objs:
            pinv = np.array(G('parentinv')).reshape(4, 4).T   # Blender float[4][4] is column-major rows → transpose
            M = self.world(par) @ pinv @ M
        self._world[ptr] = M
        return M

    def layer(self, cd_base, name):
        b = self.b
        lp = b.get('CustomData', cd_base, 'layers')
        n = b.get('CustomData', cd_base, 'totlayer')
        if not lp: return None
        blk = b.blk(lp)
        sz = b.tlen[b.sidx['CustomDataLayer']] if False else None
        lsize = sum(f[5] for f in b.structs[b.sidx['CustomDataLayer']][1])
        for i in range(n):
            lb = blk[5] + i * lsize
            if b.get('CustomDataLayer', lb, 'name') == name:
                dp = b.get('CustomDataLayer', lb, 'data')
                db = b.blk(dp)
                return db
        return None

    def uv_layer(self, cd_base):
        # v047 첫 UV 맵 (CD_PROP_FLOAT2 = 49, 이름이 '.'로 시작하는 내부 층 제외)
        b = self.b
        lp = b.get('CustomData', cd_base, 'layers'); n = b.get('CustomData', cd_base, 'totlayer')
        if not lp: return None
        blk = b.blk(lp)
        lsize = sum(f[5] for f in b.structs[b.sidx['CustomDataLayer']][1])
        for i in range(n):
            lb = blk[5] + i * lsize
            nm = b.get('CustomDataLayer', lb, 'name')
            if b.get('CustomDataLayer', lb, 'type') == 49 and not nm.startswith('.'):
                dp = b.get('CustomDataLayer', lb, 'data')
                return b.blk(dp) if dp else None
        return None

    def raw(self, blk): return self.b.d[blk[5]:blk[5]+blk[1]]

    def socket_val(self, node, ident):
        b = self.b
        sp = b.get('ListBase', b.get('bNode', node, 'inputs'), 'first')
        while sp:
            sb = b.blk(sp)[5]
            if b.get('bNodeSocket', sb, 'identifier') == ident:
                link = b.get('bNodeSocket', sb, 'link')
                dv = b.get('bNodeSocket', sb, 'default_value')
                if link:   # 연결돼 있으면 RGB 노드 등 출력 기본값
                    lb = b.blk(link)[5]
                    fs = b.get('bNodeLink', lb, 'fromsock')
                    if fs:
                        fsb = b.blk(fs)[5]
                        dv2 = b.get('bNodeSocket', fsb, 'default_value')
                        if dv2: dv = dv2
                if not dv: return None
                db = b.blk(dv)
                st = b.get('bNodeSocket', sb, 'type')
                if st == 0: return struct.unpack_from('<f', b.d, db[5] + 4)[0]   # SOCK_FLOAT: subtype, value
                return struct.unpack_from('<4f', b.d, db[5])
            sp = b.get('bNodeSocket', sb, 'next')
        return None

    def material(self, ptr):
        b = self.b
        if not ptr or not b.blk(ptr): return None
        mb = b.blk(ptr)[5]
        name = b.get('ID', b.get('Material', mb, 'id'), 'name')[2:]
        col = [b.get('Material', mb, 'r'), b.get('Material', mb, 'g'), b.get('Material', mb, 'b')]
        emi = 0.0
        nt = b.get('Material', mb, 'nodetree')
        if nt and b.blk(nt):
            ntb = b.blk(nt)[5]
            np_ = b.get('ListBase', b.get('bNodeTree', ntb, 'nodes'), 'first')
            while np_:
                nb = b.blk(np_)[5]
                if b.get('bNode', nb, 'idname') == 'ShaderNodeBsdfPrincipled':
                    bc = self.socket_val(nb, 'Base Color')
                    if isinstance(bc, tuple): col = list(bc[:3])
                    ec = self.socket_val(nb, 'Emission Color')
                    es = self.socket_val(nb, 'Emission Strength')
                    if isinstance(ec, tuple) and max(ec[:3]) > 0.01 and isinstance(es, float): emi = round(es, 3)
                    break
                np_ = b.get('bNode', nb, 'next')
        return {'name': name, 'col': col, 'emi': emi}

    def meshes(self):
        """[(name, [(matdict, [p0,p1,p2] world np arrays)])]"""
        b = self.b
        out = []
        for ptr, (name, o) in self.objs.items():
            if self.g('Object', o, 'type') != 1: continue   # OB_MESH
            if 'visibility_flag' in b.fields('Object') and (self.g('Object', o, 'visibility_flag') & 1): continue
            dp = self.g('Object', o, 'data')
            mblk = b.blk(dp)
            if not mblk: continue
            m = mblk[5]
            G = lambda f: b.get('Mesh', m, f)
            nv, nf, nl = G('totvert'), G('totpoly'), G('totloop')
            if nf == 0: continue
            pos = np.frombuffer(self.raw(self.layer(b.get('Mesh', m, 'vdata'), 'position')), dtype='<f4')[:nv*3].reshape(nv, 3)
            cv = np.frombuffer(self.raw(self.layer(b.get('Mesh', m, 'ldata'), '.corner_vert')), dtype='<i4')[:nl]
            offs = np.frombuffer(self.raw(b.blk(G('poly_offset_indices'))), dtype='<i4')[:nf+1]
            mil = self.layer(b.get('Mesh', m, 'pdata'), 'material_index')
            mi = np.frombuffer(self.raw(mil), dtype='<i4')[:nf] if mil else np.zeros(nf, int)
            # 재질: 메시 슬롯 (오브젝트 연결 matbits면 오브젝트 쪽)
            tot = G('totcol')
            mats = []
            mp = G('mat')
            mptrs = list(struct.unpack_from('<%dQ' % tot, b.d, b.blk(mp)[5])) if (mp and tot) else []
            otot = self.g('Object', o, 'totcol')
            optr = self.g('Object', o, 'mat'); obits = self.g('Object', o, 'matbits')
            optrs = list(struct.unpack_from('<%dQ' % otot, b.d, b.blk(optr)[5])) if (optr and otot) else []
            bits = list(b.d[b.blk(obits)[5]:b.blk(obits)[5]+otot]) if (obits and otot) else []
            for i in range(max(tot, otot)):
                p = optrs[i] if (i < len(bits) and bits[i] and i < len(optrs)) else (mptrs[i] if i < len(mptrs) else 0)
                mats.append(self.material(p))
            W = self.world(ptr)
            wp = (np.c_[pos, np.ones(nv)] @ W.T)[:, :3]
            sfl = self.layer(b.get('Mesh', m, 'pdata'), 'sharp_face')
            sharp = np.frombuffer(self.raw(sfl), dtype=np.uint8)[:nf] if sfl else np.zeros(nf, np.uint8)
            faces = [(cv[offs[f]:offs[f+1]].copy(), mats[mi[f]] if 0 <= mi[f] < len(mats) else None, not sharp[f]) for f in range(nf)]
            self.last_faces = getattr(self, 'last_faces', {})
            self.last_faces[name] = (wp, faces)
            ul = self.uv_layer(b.get('Mesh', m, 'ldata'))
            uv = np.frombuffer(self.raw(ul), dtype='<f4')[:nl*2].reshape(nl, 2) if ul else None
            self.uvs = getattr(self, 'uvs', {})
            tuv = self.uvs[name] = []
            tris = []
            for f in range(nf):
                a, e = offs[f], offs[f+1]
                idx = cv[a:e]
                mat = mats[mi[f]] if 0 <= mi[f] < len(mats) else None
                for k in range(1, len(idx) - 1):   # 볼록 면 부채꼴
                    tris.append((mat, [wp[idx[0]], wp[idx[k]], wp[idx[k+1]]]))
                    tuv.append(None if uv is None else [uv[a], uv[a+k], uv[a+k+1]])
            out.append((name, tris))
        return out
