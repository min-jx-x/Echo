# STL(바이너리/텍스트) → OBJ 변환기 (Unity 가 STL 을 못 읽어서)
#  - 같은 위치의 꼭짓점을 하나로 합친다 (윤곽선 계산 때 면끼리 이웃을 찾기 위해 꼭 필요)
#  - Bambu Studio 의 STL 은 Z 가 위쪽(mm) → OBJ 는 Y 가 위쪽으로 바꿔 쓴다
#  - 크기는 mm → 1/100 (빌더가 어차피 원하는 높이로 다시 맞춘다)
# 사용: python3 RawModels/convert_stl.py RawModels/server_rack.stl Assets/Models/server_rack.obj
import struct, sys

def read_stl(path):
    data = open(path, 'rb').read()
    tris = []
    if len(data) >= 84:
        count = struct.unpack('<I', data[80:84])[0]
        if 84 + count * 50 == len(data):  # 바이너리
            for i in range(count):
                o = 84 + i * 50 + 12
                v = struct.unpack('<9f', data[o:o + 36])
                tris.append((v[0:3], v[3:6], v[6:9]))
            return tris
    # 텍스트 STL
    verts = []
    for line in data.decode('utf-8', 'ignore').splitlines():
        parts = line.split()
        if parts and parts[0] == 'vertex':
            verts.append(tuple(map(float, parts[1:4])))
            if len(verts) == 3:
                tris.append(tuple(verts)); verts = []
    return tris

def main(src, dst):
    tris = read_stl(src)
    index, positions, faces = {}, [], []
    for tri in tris:
        face = []
        for (x, y, z) in tri:
            key = (round(x, 4), round(y, 4), round(z, 4))
            if key not in index:
                index[key] = len(positions) + 1
                positions.append(key)
            face.append(index[key])
        if len(set(face)) == 3:
            faces.append(face)
    with open(dst, 'w') as f:
        f.write('# converted from %s\n' % src)
        for (x, y, z) in positions:
            # (x, y, z)[Z 위] → (x, z, -y)[Y 위]: X 축으로 -90도 회전 (거울 뒤집기가 아니라서 면의 앞뒤가 유지된다)
            f.write('v %.5f %.5f %.5f\n' % (x / 100.0, z / 100.0, -y / 100.0))
        for a, b, c in faces:
            f.write('f %d %d %d\n' % (a, b, c))
    print('%s: triangles %d -> %d, vertices %d' % (dst, len(tris), len(faces), len(positions)))

main(sys.argv[1], sys.argv[2])
