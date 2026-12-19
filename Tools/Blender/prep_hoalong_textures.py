"""Texture Tripo của nhân vật → bản 1024 cho Unity: màu, normal, kim loại+độ bóng (URP: R = metallic, A = smoothness),
và mặt nạ phát sáng: "fire" = lửa cam/vàng sáng rực (Hoả Long), "leaf" = xanh lá nhạt sáng (quả cầu lá, làn khí của Mộc Linh).
Chạy: python3 Tools/Blender/prep_hoalong_textures.py <thư mục .fbm của Tripo> [Tên=HoaLong] [fire|leaf]"""
import os, sys, glob
from PIL import Image
src = sys.argv[1]
NAME = sys.argv[2] if len(sys.argv) > 2 else "HoaLong"
MODE = sys.argv[3] if len(sys.argv) > 3 else "fire"
dst = os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", "chars", NAME + "_tex")
os.makedirs(dst, exist_ok=True)
def find(key): return glob.glob(os.path.join(src, f"*{key}*.png"))[0]
N = 1024
base = Image.open(find("BaseColor")).convert("RGB").resize((N, N), Image.LANCZOS)
base.save(os.path.join(dst, NAME + "_Base.png"))
Image.open(find("Normal")).convert("RGB").resize((N, N), Image.LANCZOS).save(os.path.join(dst, NAME + "_Normal.png"))
metal = Image.open(find("metallic")).convert("L").resize((N, N), Image.LANCZOS)
rough = Image.open(find("roughness")).convert("L").resize((N, N), Image.LANCZOS)
smooth = rough.point(lambda v: 255 - v)
Image.merge("RGBA", (metal, metal, metal, smooth)).save(os.path.join(dst, NAME + "_MetalSmooth.png"))
# lửa: sáng, bão hoà, sắc cam→vàng
em = Image.new("RGB", (N, N))
bp, ep = base.load(), em.load()
cnt = 0
for y in range(N):
    for x in range(N):
        r, g, b = bp[x, y]
        mx, mn = max(r, g, b), min(r, g, b)
        sat = (mx - mn) / mx if mx else 0
        if MODE == "fire" and r > 200 and g > 90 and sat > 0.35 and r >= g >= b:
            k = min(1.0, (r - 200) / 40) * min(1.0, (g - 90) / 60)
            ep[x, y] = (int(r * k), int(g * k), int(b * k)); cnt += 1
        elif MODE == "all":
            ep[x, y] = (r, g, b); cnt += 1
        elif MODE == "sun" and 0.3 * r + 0.59 * g + 0.11 * b > 130:
            ep[x, y] = (r, g, b); cnt += 1
        elif MODE == "leaf" and g > 150 and g >= r and g - b > 20:
            k = min(1.0, (g - 150) / 60)
            ep[x, y] = (int(r * k), int(g * k), int(b * k)); cnt += 1
# nếu Blender đã ghi vùng UV được phát sáng (<Tên>_glow_uv.json) thì chỉ giữ trong vùng đó
uvf = os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", "chars", NAME + "_glow_uv.json")
if os.path.exists(uvf):
    import json
    from PIL import ImageDraw, ImageChops
    mask = Image.new("L", (N, N), 0); dr = ImageDraw.Draw(mask)
    for tri in json.load(open(uvf)):
        dr.polygon([(u * N, (1 - v) * N) for u, v in tri], fill=255)
    em = ImageChops.multiply(em, Image.merge("RGB", (mask, mask, mask)))
    cnt = sum(1 for p in em.getdata() if max(p) > 0)
em.save(os.path.join(dst, NAME + "_Emission.png"))
print("emission px", cnt, f"{cnt / N / N:.1%}")
