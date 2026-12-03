# 블렌더 → Unity 런타임 모델 JSON (Assets/Resources/Player/player.json)
#  오브젝트마다: 이름 · 부모 · 부모 기준 위치 · 꼭짓점(면마다 나눔, 납작 음영) · 법선 · UV · 재질별 삼각형
#  좌표: 블렌더(앞 -Y, 위 Z) → Unity(앞 +Z, 위 Y): (x, y, z) → (-x, z, -y). 손잡이 방향이 바뀌어 삼각형 순서를 뒤집음
import bpy, json, os
OUTJ = r"C:\Users\sabre\Desktop\Project_D\Project_N\Assets\Resources\Player\player.json"
def U(v): return [round(-v[0], 5), round(v[2], 5), round(-v[1], 5)]
names = ['PlayerBody', 'OrionBase', 'OrionArm1', 'OrionArm2', 'OrionHead', 'OrionLens']
objs = []
for nm in names:
    ob = bpy.data.objects[nm]
    me = ob.data
    me.calc_loop_triangles()
    uvl = me.uv_layers.active.data if me.uv_layers.active else None
    V, N, UV = [], [], []
    subs = {}
    for tri in me.loop_triangles:
        poly = me.polygons[tri.polygon_index]
        mname = me.materials[poly.material_index].name.replace('PN_', '') if me.materials else 'fabric'
        base = len(V) // 3
        n = U(poly.normal)
        for li in tri.loops:
            V += U(me.vertices[me.loops[li].vertex_index].co)
            N += n
            uv = uvl[li].uv if uvl else (0, 0)
            UV += [round(uv[0], 5), round(uv[1], 5)]
        subs.setdefault(mname, []).extend([base, base + 2, base + 1])
    par = ob.parent.name if ob.parent else ''
    lp = ob.matrix_local.translation if ob.parent else ob.matrix_world.translation
    objs.append({'name': nm, 'parent': par, 'pos': U(lp), 'v': V, 'n': N, 'uv': UV,
                 'subs': [{'mat': k, 'tri': t} for k, t in subs.items()]})
os.makedirs(os.path.dirname(OUTJ), exist_ok=True)
json.dump({'objects': objs}, open(OUTJ, 'w'), separators=(',', ':'))
print({o['name']: (len(o['v']) // 3, [s['mat'] for s in o['subs']]) for o in objs}, os.path.getsize(OUTJ))
