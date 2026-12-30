"""The small photos of the common cases, made from an invented drawing. The same numbers are written whole and in passes (progressive), so
both have to give the same dots. Only the standard library: python fotos.py"""
import base64
import math

ZIG = [0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28, 35, 42, 49, 56,
       57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63]
ROUGH = [4 + (i % 8 + i // 8) * 2 for i in range(64)]


def dot(x, y):
    """A sky that gets lighter, a sun, a red wall and a dark line."""
    c = [90 + 3 * y, 150 + 2 * y, 235 - y]
    if (x - 30) ** 2 + (y - 9) ** 2 < 36:
        c = [250, 205, 50]
    if 4 <= x < 19 and 14 <= y:
        c = [200, 60 + x, 45]
    if abs(y - 26 + x // 6) < 1:
        c = [20, 20, 40]
    return c


def light(c):
    r, g, b = c
    return [.299 * r + .587 * g + .114 * b, 128 - .168736 * r - .331264 * g + .5 * b, 128 + .5 * r - .418688 * g - .081312 * b]


def planes(w, h, kind):
    """The dots of each color, and how many blocks of it each step has."""
    all_ = [[light(dot(x, y)) for x in range(w)] for y in range(h)]
    if kind == "gray":
        return [([[p[0] for p in r] for r in all_], 1, 1)]
    if kind == "inks":
        full = [[[255 - v for v in light(dot(x, y))[:3]] + [230 - x] for x in range(w)] for y in range(h)]
        return [([[p[i] for p in r] for r in full], 1, 1) for i in range(4)]
    k, m = {"444": (1, 1), "422": (2, 1), "420": (2, 2), "440": (1, 2)}[kind]
    out = [([[p[0] for p in r] for r in all_], k, m)]
    for i in (1, 2):
        small = [[sum(all_[min(h - 1, y * m + b)][min(w - 1, x * k + a)][i] for a in range(k) for b in range(m)) / (k * m)
                  for x in range(-(-w // k))] for y in range(-(-h // m))]
        out.append((small, 1, 1))
    return out


def blocks(plane, across, down):
    """The rounded numbers of each block, in the order they are written."""
    wave = [[math.cos((2 * x + 1) * u * math.pi / 16) * (math.sqrt(.5) if u == 0 else 1) / 2 for x in range(8)] for u in range(8)]
    out = []
    for by in range(down):
        for bx in range(across):
            b = [[plane[min(len(plane) - 1, by * 8 + y)][min(len(plane[0]) - 1, bx * 8 + x)] - 128 for x in range(8)] for y in range(8)]
            n = [round(sum(b[y][x] * wave[u][x] * wave[v][y] for x in range(8) for y in range(8)) / ROUGH[v * 8 + u]) for v in range(8) for u in range(8)]
            out.append([n[z] for z in ZIG])
    return out


class Scan:
    """What is written, first as symbols with the bits after them, and then with names for the symbols."""
    def __init__(self):
        self.all = []

    def say(self, table, symbol, bits=0, many=0):
        self.all.append((table, symbol, bits, many))

    def loose(self, bits, many):
        self.all.append((None, 0, bits, many))

    def mark(self):
        self.all.append(("mark", 0, 0, 0))

    def names(self):
        out = {}
        for t in {a[0] for a in self.all} - {None, "mark"}:
            used = {}
            for a in self.all:
                if a[0] == t:
                    used[a[1]] = used.get(a[1], 0) + 1
            order = sorted(used, key=lambda s: (-used[s], s))
            # The common ones have short names; the others, long ones, also of more than eight bits.
            first, rest = order[:7], order[7:]
            long = [i + 1 for i in range(len(first))]
            if rest:
                long += [7 + max(3, math.ceil(math.log2(len(rest) + 1)))] * len(rest)
            code, last, name = 0, 0, {}
            for s, n in zip(order, long):
                code <<= n - last
                name[s], code, last = (code, n), code + 1, n
            out[t] = (name, [long.count(i) for i in range(1, 17)], order)
        return out

    def bytes(self, names):
        out, had, many, turn = bytearray(), 0, 0, 0

        def put(v, n):
            nonlocal had, many
            had, many = had << n | v, many + n
            while many >= 8:
                b = had >> many - 8 & 255
                out.append(b)
                if b == 255:
                    out.append(0)
                many -= 8
                had &= (1 << many) - 1

        def close():
            if many:
                put((1 << 8 - many) - 1, 8 - many)
        for t, s, bits, n in self.all:
            if t == "mark":
                close()
                out.extend([255, 0xD0 + turn % 8])
                turn += 1
                continue
            if t is not None:
                put(*names[t][0][s])
            if n:
                put(bits, n)
        close()
        return bytes(out)


def number(v):
    n = abs(v).bit_length()
    return (v if v >= 0 else v + (1 << n) - 1), n


def part(mark, data):
    return bytes([255, mark]) + (len(data) + 2).to_bytes(2, "big") + bytes(data)


def tables(names):
    return b"".join(part(0xC4, bytes([(16 if t[0] == "a" else 0) + int(t[1])]) + bytes(many) + bytes(order)) for t, (_, many, order) in sorted(names.items()))


def photo(w, h, kind, sharper=False, stretch=0, notes=b"", low=1):
    l = planes(w, h, kind)
    mh, mv = max(p[1] for p in l), max(p[2] for p in l)
    ax, ay = -(-w // (8 * mh)), -(-h // (8 * mv))
    parts = [(blocks(p, ax * k, ay * m), k, m, len(p[0]), len(p)) for p, k, m in l]
    out = b"\xff\xd8" + notes + part(0xDB, bytes([0]) + bytes(ROUGH[z] for z in ZIG))
    out += part(0xC2 if sharper else 0xC0, bytes([8]) + h.to_bytes(2, "big") + w.to_bytes(2, "big") + bytes([len(l)]) + b"".join(bytes([i + 1, p[1] << 4 | p[2], 0]) for i, p in enumerate(parts)))
    if stretch:
        out += part(0xDD, stretch.to_bytes(2, "big"))

    def steps(which):
        """Each block of the scan: its color, its numbers and whether a mark comes before it."""
        if len(which) == 1:
            n, k, _, wide, high = parts[which[0]]
            for i in range(-(-wide // 8) * -(-high // 8)):
                y, x = divmod(i, -(-wide // 8))
                yield which[0], n[y * ax * k + x], stretch and i and i % stretch == 0
            return
        for i in range(ax * ay):
            y, x = divmod(i, ax)
            new = stretch and i and i % stretch == 0
            for c in which:
                n, k, m = parts[c][:3]
                for dy in range(m):
                    for dx in range(k):
                        yield c, n[(y * m + dy) * ax * k + x * k + dx], new
                        new = False

    def write(which, scan, band):
        names = scan.names()
        head = bytes([len(which)]) + b"".join(bytes([c + 1, (17 if c else 0)]) for c in which) + bytes(band)
        return tables(names) + part(0xDA, head) + scan.bytes(names)

    every = list(range(len(l)))
    if not sharper:
        s, was = Scan(), [0] * len(l)
        for c, b, new in steps(every):
            if new:
                s.mark()
                was = [0] * len(l)
            t = "1" if c else "0"
            v, n = number(b[0] - was[c])
            was[c] = b[0]
            s.say("d" + t, n, v, n)
            run = 0
            for v in b[1:]:
                if v == 0:
                    run += 1
                    continue
                while run > 15:
                    s.say("a" + t, 0xF0)
                    run -= 16
                v, n = number(v)
                s.say("a" + t, run << 4 | n, v, n)
                run = 0
            if run:
                s.say("a" + t, 0)
        return out + write(every, s, [0, 63, 0]) + b"\xff\xd9"

    # The mean of each block, without its last bit, and then the bit.
    s, was = Scan(), [0] * len(l)
    for c, b, new in steps(every):
        if new:
            s.mark()
            was = [0] * len(l)
        v, n = number((b[0] >> 1) - was[c])
        was[c] = b[0] >> 1
        s.say("d1" if c else "d0", n, v, n)
    out += write(every, s, [0, 0, 1])

    def cut(v, k):
        return v >> k if v >= 0 else -(-v >> k)

    def rest(c, a, z, k):
        s, none, t = Scan(), 0, "a1" if c else "a0"

        def flush():
            nonlocal none
            if none:
                n = none.bit_length() - 1
                s.say(t, n << 4, none - (1 << n), n)
            none = 0
        for _, b, new in steps([c]):
            if new:
                flush()
                s.mark()
            run = 0
            for v in b[a:z + 1]:
                v = cut(v, k)
                if v == 0:
                    run += 1
                    continue
                flush()
                while run > 15:
                    s.say(t, 0xF0)
                    run -= 16
                v, n = number(v)
                s.say(t, run << 4 | n, v, n)
                run = 0
            if run:
                none += 1
        flush()
        return write([c], s, [a, z, k])

    def sharpen(c, a, z, k):
        s, none, late, t = Scan(), 0, [], "a1" if c else "a0"

        def flush():
            nonlocal none
            if none:
                n = none.bit_length() - 1
                s.say(t, n << 4, none - (1 << n), n)
            for v in late:
                s.loose(v, 1)
            none = 0
            late.clear()
        for _, b, new in steps([c]):
            if new:
                flush()
                s.mark()
            now = [abs(v) >> k for v in b[a:z + 1]]
            end = max([i for i, v in enumerate(now) if v == 1], default=-1)
            run, mine = 0, []
            for i, v in enumerate(now):
                if v == 0:
                    run += 1
                    continue
                while run > 15 and i <= end:
                    flush()
                    s.say(t, 0xF0)
                    for x in mine:
                        s.loose(x, 1)
                    mine, run = [], run - 16
                if v > 1:
                    mine.append(v & 1)
                    continue
                flush()
                s.say(t, run << 4 | 1, int(b[a + i] > 0), 1)
                for x in mine:
                    s.loose(x, 1)
                mine, run = [], 0
            if run or mine:
                none += 1
                late.extend(mine)
        flush()
        return write([c], s, [a, z, k + 1 << 4 | k])

    for c in every:
        out += rest(c, 1, 5, low) + rest(c, 6, 63, low)
    for k in reversed(range(low)):
        for c in every:
            out += sharpen(c, 1, 63, k)
    s = Scan()
    for c, b, new in steps(every):
        if new:
            s.mark()
        s.loose(b[0] & 1, 1)
    return out + write(every, s, [0, 0, 0x10]) + b"\xff\xd9"


def turned(n, small=False):
    order = "little" if small else "big"
    note = (b"II*\0" if small else b"MM\0*") + (8).to_bytes(4, order) + (2).to_bytes(2, order)
    for tag, v in ((0x100, 40), (0x112, n)):
        note += tag.to_bytes(2, order) + (3).to_bytes(2, order) + (1).to_bytes(4, order) + v.to_bytes(2, order) + b"\0\0"
    return part(0xE1, b"Exif\0\0" + note + bytes(4))


JFIF = part(0xE0, b"JFIF\0\1\1\0\0\1\0\1\0\0")
ALL = [
    ("inteira 420", photo(43, 30, "420", notes=JFIF)),
    ("aos poucos 420", photo(43, 30, "420", sharper=True, notes=JFIF)),
    ("inteira 422 com marcas", photo(41, 27, "422", stretch=2, notes=JFIF)),
    ("aos poucos 444 com marcas", photo(41, 27, "444", sharper=True, stretch=3, low=2, notes=JFIF)),
    ("cinza", photo(33, 25, "gray", notes=JFIF)),
    ("cinza aos poucos", photo(33, 25, "gray", sharper=True, low=2, notes=JFIF)),
    ("440", photo(40, 31, "440", notes=JFIF)),
]
if __name__ == "__main__":
    for name, b in ALL:
        print(f"?\tfoto\t{base64.b64encode(b).decode()}\t{name}")
