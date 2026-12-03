# v046 이미 내보낸 함선 JSON(Resources/Ships)을 통째로 키움: 부품 자리 · 꼭짓점 · 박스 UV(미터) · size에 배율을 곱함
#  = 블렌더에서 그 배율로 다시 내보낸 것과 같음 (UV도 미터라 텍스처 밀도 1px = 5cm 유지)
#  실행: python ArtSource/Blend/tools/scale_ship_json.py EN03 2  (같은 파일을 덮어씀. blend_export.py SHIPS 배율도 같이 맞춰 둘 것)
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "Assets", "Resources", "Ships"))

def scale(code, s):
    p = os.path.join(OUT, code + ".json")
    d = json.load(open(p, encoding="utf-8"))
    r = lambda x: round(x * s, 4)
    d["size"] = [round(x * s, 3) for x in d["size"]]
    for part in d["parts"]:
        part["pos"] = [r(x) for x in part["pos"]]
        part["v"] = [r(x) for x in part["v"]]
        if part.get("uv"): part["uv"] = [r(x) for x in part["uv"]]
    json.dump(d, open(p, "w", encoding="utf-8"), separators=(",", ":"))
    print(code, "×%g" % s, d["size"], os.path.getsize(p), "bytes")

if __name__ == "__main__":
    scale(sys.argv[1], float(sys.argv[2]))
