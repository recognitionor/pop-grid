"""python3 verify/mapprep.py  (requires Pillow). Bake geometry once for both drawing and picking."""
from collections import defaultdict
import gzip
import json
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'unity/Assets/PopGrid/Resources/Map'
W, H = 1600, 2048


def project(p):
    lon, lat = p
    # Bring the outer islands closer without cutting them off on a portrait phone.
    if lon < 125.9:
        lon = 125.9 + (lon - 125.9) * .53
    if lon > 129.6:
        lon = 129.6 + (lon - 129.6) * .34
    return round(W / 2 + (lon - 127.75) * 286), round(H / 2 + (35.86 - lat) * 354)


def simplify(path):
    """Douglas-Peucker within two texels (at most half a HUD unit at overview)."""
    x, y = path[0]
    dx, dy = path[-1][0] - x, path[-1][1] - y
    norm = dx * dx + dy * dy

    def distance(p):
        u, v = p[0] - x, p[1] - y
        t = min(1, max(0, (u * dx + v * dy) / norm)) if norm else 0
        return (u - t * dx) ** 2 + (v - t * dy) ** 2

    i = max(range(len(path)), key=lambda k: distance(path[k]))
    if distance(path[i]) <= 4:
        return [path[0], path[-1]]
    return simplify(path[:i+1])[:-1] + simplify(path[i:])


def outline(ring, neighbors):
    # Split at junctions. Adjacent districts simplify each shared path in the same direction.
    cuts = [i for i, p in enumerate(ring[:-1]) if len(neighbors[tuple(p)]) != 2] or [0]
    pts = list(map(project, ring[:-1]))
    result = []
    for a, b in zip(cuts, cuts[1:] + [cuts[0] + len(pts)]):
        part = (pts + pts)[a:b+1]
        if part[0] > part[-1]:
            part = simplify(part[::-1])[::-1]
        else:
            part = simplify(part)
        result.extend(part[:-1])
    return result


def main():
    src = json.loads((ROOT / 'design/map-src/korea_map.json').read_text(encoding='utf8'))
    regions, polygons = src['regions'], src['polygons']
    assert len(regions) == len(polygons) == len({r['key'] for r in regions}) == 167
    neighbors = defaultdict(set)
    for rings in polygons:
        for ring in rings:
            for a, b in zip(ring, ring[1:]):
                neighbors[tuple(a)].add(tuple(b))
                neighbors[tuple(b)].add(tuple(a))
    mask = Image.new('L', (W, H))
    draw = ImageDraw.Draw(mask)
    vertices = count = 0
    for code, rings in enumerate(polygons, 1):
        for ring in rings:
            pts = outline(ring, neighbors)
            if len(set(pts)) < 3:
                # Keep Dokdo visible and selectable as part of Ulleung even at overview.
                if ring[0][0] > 131:
                    x, y = project(ring[0])
                    draw.ellipse((x-4, y-4, x+4, y+4), fill=code)
                continue
            draw.polygon(pts, fill=code)
            count += 1
            vertices += len(pts)
    data = []
    for code, r in enumerate(regions, 1):
        x, y = project((r['lon'], r['lat']))
        assert mask.getpixel((x, y)) == code, r['name']
        data.append(dict(key=r['key'], name=r['name'], label=r['short'], prov=r['prov'], x=x, y=y))
    OUT.mkdir(parents=True, exist_ok=True)
    table = dict(width=W, height=H, regions=data)
    (OUT / 'Towns.json').write_text(json.dumps(table, ensure_ascii=False, separators=(',', ':')), encoding='utf8')
    (OUT / 'Leaves.bytes').write_bytes(gzip.compress(mask.tobytes(), compresslevel=9, mtime=0))
    print(f'{len(data)} regions, {count} rings, {vertices} vertices, {W}x{H} R8')
    for name in ('Towns.json', 'Leaves.bytes'):
        print(name, (OUT / name).stat().st_size)


if __name__ == '__main__':
    main()
