"""保留原图，离线烘焙沿连通笔画传播的绘制时间。仅依赖 Pillow 和 numpy。"""
from pathlib import Path
import heapq
import math
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets/Art/SymbolReveal'
NAMES = ('vision', 'hearing', 'smell', 'touch', 'spirit')
NEIGHBORS = [(dy, dx, math.hypot(dx, dy)) for dy in (-1, 0, 1)
             for dx in (-1, 0, 1) if dx or dy]


def bake(name):
    rgba = np.array(Image.open(ROOT / f'Assets/Art/ui_symbol/icons/{name}.png').convert('RGBA'))
    h, w = rgba.shape[:2]
    yy, xx = np.mgrid[:h, :w]
    radius = np.hypot(xx - (w-1)/2, yy - (h-1)/2)
    ink = (rgba[:, :, 3] > 35) & (radius < 196)
    # 每个连通笔画从最上方开始，沿实际像素邻接关系延伸，不以横向擦除代替画线。
    pending = set(zip(*np.nonzero(ink)))
    components = []
    while pending:
        start = min(pending)
        pending.remove(start)
        points, stack = [], [start]
        while stack:
            y, x = stack.pop()
            points.append((y, x))
            for dy, dx, _ in NEIGHBORS:
                p = (y+dy, x+dx)
                if p in pending:
                    pending.remove(p)
                    stack.append(p)
        components.append(points)
    components.sort(key=lambda c: (-len(c), min(c)))
    field = np.full((h, w), -1.0)
    large = sum(len(c) >= 24 for c in components)
    for index, points in enumerate(components):
        allowed = set(points)
        start = min(points)
        distances, queue = {start: 0.0}, [(0.0, *start)]
        while queue:
            d, y, x = heapq.heappop(queue)
            if d > distances[(y, x)]:
                continue
            for dy, dx, cost in NEIGHBORS:
                p = (y+dy, x+dx)
                nd = d+cost
                if p in allowed and nd < distances.get(p, float('inf')):
                    distances[p] = nd
                    heapq.heappush(queue, (nd, *p))
        length = max(distances.values()) or 1
        begin = .32 + .23 * min(index/max(large-1, 1), 1)
        duration = .40 if len(points) >= 24 else .16
        for p, d in distances.items():
            field[p] = begin + duration*d/length
    # 把时间值延伸到抗锯齿与柔光像素，原图 alpha 和颜色保持不变。
    frontier = list(zip(*np.nonzero(field >= 0)))
    for _ in range(30):
        next_frontier = []
        for y, x in frontier:
            for dy, dx, _ in NEIGHBORS:
                ny, nx = y+dy, x+dx
                if 0 <= ny < h and 0 <= nx < w and field[ny, nx] < 0 and radius[ny, nx] < 196:
                    field[ny, nx] = field[y, x]
                    next_frontier.append((ny, nx))
        frontier = next_frontier
        if not frontier:
            break
    field[field < 0] = .92
    # 外圈先画：从顶部顺时针闭合，内外边缘有很轻的时差。
    angle = (np.arctan2(xx-(w-1)/2, -(yy-(h-1)/2)) + 2*np.pi) % (2*np.pi)
    ring = radius >= 196
    field[ring] = (.015 + .245*angle/(2*np.pi) + .025*np.clip((radius-196)/18, 0, 1))[ring]
    value = np.round(np.clip(field, 0, 1)*65535).astype(np.uint16)
    packed = np.zeros((h, w, 3), dtype=np.uint8)
    packed[:, :, 0] = value >> 8
    packed[:, :, 1] = value & 255
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(packed).save(OUT / f'{name}-time.png')
    print(name, 'components:', len(components), 'main strokes:', large)


if __name__ == '__main__':
    for item in NAMES:
        bake(item)
