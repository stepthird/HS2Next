# Thumbnail texture census of every Maker list (v0.3 trial 2, package G): the texture headers of every thumbnail the
# Maker can show, and the defects that make Unity 6 fail or crash when it uploads one. Read-only; texture objects are
# parsed for their header fields only (name, size, format, mip count, image sizes); no image is decoded.
#
# Thumbnails covered: the ThumbAB / ThumbTex texture of every row of every character list (vanilla abdata/list/characustom
# and every zipmod row of the zipmod cache), and the `Preset` texture of the head rows (210 / 110: the face preset grid);
# the Maker's part lists, preset grids, the clothes pattern rows and the accessory slot list load exactly these. Every
# copy of a thumbnail bundle is read (every zipmod that ships the path and the abdata file): which copy serves a row
# depends on the redirect and the load order, so a defect in any copy counts.
#
# Defect classes (a texture can have several; the first that applies is its class in the counts):
#   malformed bundle  the bundle's node table points outside the data its blocks hold: Unity opens it, but cannot read the
#                  streamed image data ("Could not open file archive ... unable to read texture data"); every texture the
#                  rows name in that copy. A node name followed by bytes past its zero byte (a writer left part of a longer
#                  name; the next record is the one whose offset continues the previous node) is read past, as the
#                  runtime's reader does: such a copy is not malformed, and UnityPy reads a copy of it with the table
#                  written cleanly (the texture check gives the names the textures stream from at the open)
#   mip < 1        m_MipCount < 1 (2018 bundles; Unity 6 asserts, the asynchronous upload removes the D3D12 device)
#   block size     a block-compressed format (DXT1 / DXT5 / BC4-BC7, crunched DXT) whose width or height is not a multiple
#                  of four: Unity 6 logs "requires multiple-of-four dimensions. Falling back to 'RGBA 32 bit'" and the
#                  asynchronous upload of the fallback crashes the player (the v0.3 trial's crash)
#   mips > chain   more mip levels than the size allows
#   data short     the image data (inline or streamed) is shorter than the mip chain the header declares (crunched
#                  formats excepted: a crunch stream is shorter by design)
#   empty size     width or height < 1
#   cpu format     a format desktop GPUs cannot sample (ETC / EAC / ASTC / PVRTC / ATC): decoded on the CPU at load
#                  (the path the fallback above takes); counted and recorded like the others
#   image size     m_CompleteImageSize is smaller than the mip chain the header declares (crunched formats excepted;
#                  a larger one is common and harmless: the upload reads the chain)
# Not defects (counted for information): missing texture (the row gets the error tile), a bundle UnityPy cannot read,
# LZMA copies (counted; the runtime reads them too).
#
#   python -I Tools/survey/thumb_guard_census.py --hs2 <HS2 root> --modcache <Cache/modlists-*.tsv> --out <dir> [--record-guard]
#          [--lzma-ref <file>] [--workers N]
# --record-guard appends every defective texture to <cache>/texguard/bad_textures.tsv (cache = the folder of the zipmod
# cache), once per (source label, texture), with the labels the runtime computes (the serving copy's GUID and the rows'
# own GUIDs); Tools/texguard_repair.py then writes repaired copies, which the lists load. Writes <out>/report.txt and
# <out>/defects.tsv. --lzma-ref writes the SHA-256 of every node of the LZMA copies, decoded with Python's lzma module: the
# reference ThumbGuardTest compares the runtime's LZMA decoder with.
# --workers N reads the bundles in N processes (default: a quarter of the logical CPUs, at most 6); the results are
# merged in bundle path order, so every output is the same for any N.
import sys, os, zipfile, argparse, collections, multiprocessing

import UnityPy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from maker_core_census import vanilla_lists   # noqa: E402

# TextureFormat -> (block width, bytes per block); block width 1 = uncompressed bytes per pixel (as Tools/texguard_repair.py)
FORMATS = {
    1: (1, 1), 2: (1, 2), 3: (1, 3), 4: (1, 4), 5: (1, 4), 7: (1, 2), 9: (1, 2), 13: (1, 2), 14: (1, 4),
    15: (1, 2), 16: (1, 4), 17: (1, 8), 18: (1, 4), 19: (1, 8), 20: (1, 16), 62: (1, 2), 63: (1, 1),
    10: (4, 8), 12: (4, 16), 24: (4, 16), 25: (4, 16), 26: (4, 8), 27: (4, 16), 28: (4, 8), 29: (4, 16),
}
BLOCK = {10, 12, 24, 25, 26, 27, 28, 29}        # D3D block-compressed formats (and crunched DXT, decoded to DXT)
CRUNCHED = {28, 29, 64, 65}                     # crunch streams: shorter than the mip chain by design
CPU = set(range(30, 37)) | set(range(41, 62)) | {64, 65} | set(range(66, 72))   # PVRTC, ATC, EAC, ETC, ASTC, ETC 3DS
FMT_NAMES = {10: 'DXT1', 12: 'DXT5', 24: 'BC6H', 25: 'BC7', 26: 'BC4', 27: 'BC5', 28: 'DXT1Crunched', 29: 'DXT5Crunched',
             1: 'Alpha8', 3: 'RGB24', 4: 'RGBA32', 5: 'ARGB32', 7: 'RGB565', 13: 'RGBA4444', 2: 'ARGB4444', 34: 'ETC_RGB4',
             47: 'ETC2_RGBA8', 45: 'ETC2_RGB', 63: 'R8'}
CLASSES = ['malformed bundle', 'mip < 1', 'block size', 'mips > chain', 'data short', 'empty size', 'cpu format', 'image size']


def chain_size(w, h, fmt, n):
    bw, bpb = FORMATS[fmt]
    total = 0
    for i in range(n):
        mw, mh = max(1, w >> i), max(1, h >> i)
        total += mw * mh * bpb if bw == 1 else ((mw + 3) // 4) * ((mh + 3) // 4) * bpb
    return total


def full_chain(w, h):
    m, n = max(1, w, h), 1
    while m > 1:
        m >>= 1
        n += 1
    return n


def defects(h):
    """The defect classes of a header dict (w, h, fmt, mips, size, data, images)."""
    w, hh, fmt, mips = h['w'], h['h'], h['fmt'], h['mips']
    out = []
    if w < 1 or hh < 1: return ['empty size']
    if mips < 1: out.append('mip < 1')
    if fmt in BLOCK and (w % 4 or hh % 4): out.append('block size')
    if mips > full_chain(w, hh): out.append('mips > chain')
    if fmt in FORMATS and fmt not in CRUNCHED and 1 <= mips <= full_chain(w, hh):
        need = chain_size(w, hh, fmt, mips) * max(1, h['images'])
        if h['data'] < need: out.append('data short')
    if fmt in CPU: out.append('cpu format')
    if fmt in FORMATS and fmt not in CRUNCHED and 1 <= mips <= full_chain(w, hh) and h['size'] < chain_size(w, hh, fmt, mips) * max(1, h['images']):
        out.append('image size')
    return out


def headers(env, names):
    """name -> header dict of the Texture2D objects named in `names` (the first object of a name, as LoadAsset finds it)."""
    r = {}
    for obj in env.objects:
        if obj.type.name != 'Texture2D': continue
        try:
            nm = obj.peek_name()
            if nm is not None and nm not in names: continue
            t = obj.read_typetree()
        except Exception:
            continue
        nm = t.get('m_Name')
        if nm not in names or nm in r: continue
        sd = t.get('m_StreamData') or {}
        data = len(t.get('image data') or b'') or int(sd.get('size', 0) or 0)
        r[nm] = {'w': t.get('m_Width', 0), 'h': t.get('m_Height', 0), 'fmt': int(t.get('m_TextureFormat', 0)),
                 'mips': t.get('m_MipCount', 1 if t.get('m_MipMap') is None else (2 if t.get('m_MipMap') else 1)),
                 'size': t.get('m_CompleteImageSize', 0), 'data': data, 'images': t.get('m_ImageCount', 1),
                 'streamed': bool(sd.get('size'))}
    return r


def lzma_node_hashes(data):
    """[(node path, size, sha256)] of a UnityFS bundle with LZMA data blocks, decoded with Python's lzma module (the
    reference of the runtime's LZMA decoder: ThumbGuardTest compares its node hashes with these)."""
    import hashlib, lzma, struct
    from UnityPy.helpers.CompressionHelper import decompress_lz4
    o = data.index(b'\0') + 1
    ver = struct.unpack('>I', data[o:o + 4])[0]; o += 4
    o = data.index(b'\0', o) + 1
    o = data.index(b'\0', o) + 1
    size, ci, ui, flags = struct.unpack('>qIII', data[o:o + 20]); o += 20
    if ver >= 7: o = (o + 15) & ~15
    at_end = flags & 0x80
    raw = data[len(data) - ci:] if at_end else data[o:o + ci]
    kind = flags & 0x3F

    def dec(b, usize, k):
        if k == 0: return b
        if k in (2, 3): return decompress_lz4(b, usize)
        if k == 1:
            props, dsize = struct.unpack('<BI', b[:5])
            lc, rest = props % 9, props // 9
            f = [{'id': lzma.FILTER_LZMA1, 'dict_size': dsize, 'lc': lc, 'lp': rest % 5, 'pb': rest // 5}]
            return lzma.LZMADecompressor(format=lzma.FORMAT_RAW, filters=f).decompress(b[5:], usize)
        raise ValueError('compression %d' % k)
    info = dec(raw, ui, kind)
    start = o if at_end else o + ci
    if flags & 0x200: start = (start + 15) & ~15
    p = 16
    nb = struct.unpack('>I', info[p:p + 4])[0]; p += 4
    stream, c = bytearray(), start
    for _ in range(nb):
        us, cs, fl = struct.unpack('>IIH', info[p:p + 10]); p += 10
        stream += dec(data[c:c + cs], us, fl & 0x3F)
        c += cs
    nn = struct.unpack('>I', info[p:p + 4])[0]; p += 4
    out = []
    for _ in range(nn):
        off, sz, fl = struct.unpack('>qqI', info[p:p + 20]); p += 20
        e = info.index(b'\0', p)
        name = info[p:e].decode('utf-8', 'replace'); p = e + 1
        out.append((name, sz, hashlib.sha256(bytes(stream[off:off + sz])).hexdigest()))
    return out


def _node_table(data):
    """(header end, blocks info bytes, block table end, nodes [(offset, size, flags, name bytes)], data size, recovered,
    error) of a UnityFS bundle whose blocks info is uncompressed or LZ4; None when it is not one (or LZMA blocks info).
    A record outside the data is looked for again after the name's zero byte (at most 64 bytes on) where its offset
    continues the previous node: the runtime's reader (Hs2BundleFile) does the same."""
    import struct
    from UnityPy.helpers.CompressionHelper import decompress_lz4
    o = data.index(b'\0') + 1
    if data[:o - 1] != b'UnityFS': return None
    ver = struct.unpack('>I', data[o:o + 4])[0]; o += 4
    o = data.index(b'\0', o) + 1
    o = data.index(b'\0', o) + 1
    size, ci, ui, flags = struct.unpack('>qIII', data[o:o + 20]); o += 20
    head_end = o
    if ver >= 7: o = (o + 15) & ~15
    raw = data[len(data) - ci:] if flags & 0x80 else data[o:o + ci]
    k = flags & 0x3F
    if k == 0: info = raw
    elif k in (2, 3): info = decompress_lz4(raw, ui)
    else: return None   # LZMA blocks info: not checked here
    p = 16
    nb = struct.unpack('>I', info[p:p + 4])[0]; p += 4
    total = 0
    for _ in range(nb):
        us, cs, fl = struct.unpack('>IIH', info[p:p + 10]); p += 10
        total += us
    table_at = p
    nn = struct.unpack('>I', info[p:p + 4])[0]; p += 4
    nodes, recovered = [], 0

    def record(q):
        off, sz, fl = struct.unpack('>qqI', info[q:q + 20])
        e = info.index(b'\0', q + 20)
        return off, sz, fl, info[q + 20:e], e + 1

    def outside(off, sz):
        return off < 0 or sz < 0 or off + sz > total

    for i in range(nn):
        at = p
        off, sz, fl, name, p = record(at)
        if outside(off, sz) and i > 0 and nodes[-1][0] + nodes[-1][1] > 0:
            nxt = nodes[-1][0] + nodes[-1][1]
            for q in range(at + 1, min(at + 65, len(info) - 19)):
                if struct.unpack('>q', info[q:q + 8])[0] != nxt: continue
                try: r = record(q)
                except ValueError: continue
                if outside(r[0], r[1]): continue
                off, sz, fl, name, p = r
                recovered += 1
                break
        if outside(off, sz):
            return head_end, info, table_at, nodes, total, recovered, f'node "{name.decode("utf-8", "replace")}" outside the data ({off} + {sz} > {total})'
        nodes.append((off, sz, fl, name))
    return head_end, info, table_at, nodes, total, recovered, None


def structure_error(data):
    """Why a UnityFS bundle's structure is broken (a node outside the data its blocks hold, also after reading past a long
    name), or None. Unity opens such a bundle, but cannot read its streamed image data ("Could not open file archive ...
    unable to read texture data")."""
    try:
        t = _node_table(data)
        return t[6] if t else None
    except Exception as ex:
        return f'{type(ex).__name__}: {ex}'


def clean_table(data):
    """The bundle with its node table written cleanly (blocks info uncompressed, right after the header; the data blocks
    unchanged) when a record had to be found past a long name, else the bytes as they are: UnityPy reads only clean
    tables. Only the header fields of the textures are read from it."""
    import struct
    try:
        t = _node_table(data)
    except Exception:
        return data
    if not t or not t[5] or t[6]: return data
    head_end, info, table_at, nodes, total, _, _ = t
    o = data.index(b'\0') + 1
    ver = struct.unpack('>I', data[o:o + 4])[0]
    size, ci, ui, flags = struct.unpack('>qIII', data[head_end - 20:head_end])
    if ver >= 7 or flags & 0x80: return data   # the three copies seen are format 6 with the blocks info after the header
    # a name read twice (a resource node whose own name lost its extension in the long name) gets its ".resS" back, so the
    # two files stay apart in UnityPy's file table
    seen, named = set(), []
    for off, sz, fl, name in nodes:
        if name in seen and not fl & 4: name += b'.resS'
        seen.add(name)
        named.append((off, sz, fl, name))
    table = struct.pack('>I', len(named)) + b''.join(struct.pack('>qqI', off, sz, fl) + name + b'\0' for off, sz, fl, name in named)
    new_info = info[:table_at] + table
    rest = data[head_end + ci:]
    head = data[:head_end - 20] + struct.pack('>qIII', head_end + len(new_info) + len(rest), len(new_info), len(new_info), flags & ~0x3F)
    return head + new_info + rest


_ZCACHE = {}   # zip path -> {entry (lower, '/') -> entry}, per process


def scan_path(job):
    """Read every copy of one bundle path. job = (bundle path, texture names, copies, want LZMA hashes); returns one
    record per copy, in the copies' order: (status, label, key, shipped, compression or None, LZMA nodes, headers or
    structure error). status: 'absent' (the zip does not ship it), 'zip' (unreadable zip), 'malformed', 'bundle'
    (unreadable bundle), 'ok'. Runs in the worker processes; main() merges the records in bundle path order."""
    ab, names, copies, want_lzma = job
    out = []
    for kind, fp, g, shipped in copies:
        try:
            if kind == 'zip':
                if fp not in _ZCACHE:
                    if len(_ZCACHE) > 64: _ZCACHE.clear()
                    with zipfile.ZipFile(fp) as zf: _ZCACHE[fp] = {e.replace('\\', '/').lower(): e for e in zf.namelist()}
                ent = _ZCACHE[fp].get('abdata/' + ab)
                if ent is None:
                    out.append(('absent', None, None, shipped, None, None, None))
                    continue
                with zipfile.ZipFile(fp) as zf: data = zf.read(ent)
                shipped = ent.replace('\\', '/')[len('abdata/'):]
                label, key = f'{g}:{shipped}', f'{fp}!{shipped}'
            else:
                with open(fp, 'rb') as f: data = f.read()
                label, key = f'abdata:{shipped}', f'hs2-install:{shipped}'
        except Exception:
            out.append(('zip', None, None, shipped, None, None, None))
            continue
        se = structure_error(data)
        if se:
            out.append(('malformed', label, key, shipped, None, None, se))
            continue
        c, lz = None, []
        try:
            env = UnityPy.load(clean_table(data))
            bf = next(iter(env.files.values()))
            c = getattr(bf, '_block_info_flags', 0) & 0x3F
            if c == 1 and want_lzma:
                try:
                    for node, size, sha in lzma_node_hashes(data): lz.append((node, size, sha))
                except Exception as e:
                    lz.append(('?', -1, type(e).__name__))
            hs = headers(env, names)
        except Exception:
            out.append(('bundle', label, key, shipped, c, lz, None))
            continue
        out.append(('ok', label, key, shipped, c, lz, hs))
    return out


def default_workers():
    # a quarter of the logical CPUs, 1..6: the census shares the machine with the Unity rows of the test run
    return max(1, min(6, (os.cpu_count() or 4) // 4))


def main():
    try: sys.stdout.reconfigure(encoding='utf-8', errors='backslashreplace')
    except Exception: pass
    ap = argparse.ArgumentParser()
    ap.add_argument('--hs2', required=True)
    ap.add_argument('--modcache', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--record-guard', action='store_true', help='append the defective textures to <cache>/texguard/bad_textures.tsv')
    ap.add_argument('--lzma-ref', default=None, help='write the node hashes of the LZMA copies (cache key, node, size, sha256) for ThumbGuardTest')
    ap.add_argument('--workers', type=int, default=default_workers(),
                    help=f'processes that read the bundles (default {default_workers()}: a quarter of the logical CPUs, at most 6); '
                         'the outputs do not depend on it')
    a = ap.parse_args()
    a.workers = max(1, a.workers)
    os.makedirs(a.out, exist_ok=True)
    lines = []
    w = lines.append

    # ---- references: bundle path (lower) -> {texture: [(category, row ref, column, row GUID or None)]}
    refs = collections.defaultdict(lambda: collections.defaultdict(list))
    shown = collections.Counter()   # category -> thumbnail references
    for fn, asset, cat, dist, keys, rows in vanilla_lists(a.hs2):
        for rid, vals in rows.items():
            kv = dict(zip(keys, vals))
            for col in ('ThumbTex', 'Preset') if cat in (210, 110) else ('ThumbTex',):
                ab, tex = kv.get('ThumbAB'), kv.get(col)
                if ab in (None, '', '0', 0) or tex in (None, '', '0', 0): continue
                refs[str(ab).replace('\\', '/').lower()][str(tex)].append((cat, f'illusion.hs2#{rid}', col, None))
                shown[cat] += 1
    ships = collections.defaultdict(list)   # bundle path (lower) -> [(zip path, guid, path as shipped)]
    z = guid = None
    with open(a.modcache, encoding='utf-8') as f:
        for line in f:
            p = line.rstrip('\n').split('\t')
            if p[0] == 'Z': z, guid = p[1], (p[3] if len(p) > 3 else '')
            elif p[0] == 'B' and len(p) > 1 and z: ships[p[1].replace('\\', '/').lower()].append((z, guid, p[1].replace('\\', '/')))
            elif p[0] == 'E' and len(p) >= 3 and z:
                cat = int(p[1])
                kv = dict(zip(p[3::2], p[4::2]))
                for col in ('ThumbTex', 'Preset') if cat in (210, 110) else ('ThumbTex',):
                    ab, tex = kv.get('ThumbAB'), kv.get(col)
                    if ab in (None, '', '0') or tex in (None, '', '0'): continue
                    refs[ab.replace('\\', '/').lower()][tex].append((cat, f'{guid}#{p[2]}', col, guid))
                    shown[cat] += 1
    w('# thumbnail texture census (v0.3 trial 2, package G): every thumbnail of every character list, every copy')
    w(f'thumbnail references {sum(shown.values())} in {len(shown)} categories; bundle paths {len(refs)}; '
      f'textures named {sum(len(t) for t in refs.values())}')

    # ---- read every copy
    stat = collections.Counter()
    per_cat = collections.defaultdict(collections.Counter)
    comp = collections.Counter()
    found = []        # (class list, copy label, cache key, path, texture, header, refs)
    lzma_ref = []   # (cache key, node, size, sha256) of the LZMA copies (--lzma-ref)
    seen_copies = 0
    plan = []   # (bundle path, textures, copies), in bundle path order
    for ab, texs in sorted(refs.items()):
        copies = [('zip', zp, g, shipped) for zp, g, shipped in dict.fromkeys(ships.get(ab, []))]
        if os.path.isfile(os.path.join(a.hs2, 'abdata', ab)):
            copies.append(('abdata', os.path.join(a.hs2, 'abdata', ab), None, ab))
        plan.append((ab, texs, copies))
    jobs = [(ab, set(texs), copies, bool(a.lzma_ref)) for ab, texs, copies in plan if copies]
    pool = multiprocessing.Pool(a.workers, maxtasksperchild=50) if a.workers > 1 else None
    # ordered results: the records merge exactly as a single process reads them
    results = pool.imap(scan_path, jobs, chunksize=4) if pool else map(scan_path, jobs)
    for n, (ab, texs, copies) in enumerate(plan, 1):
        if not copies:
            stat['paths without a copy'] += 1
            continue
        for st, label, key, shipped, c, lz, hs in next(results):
            if st == 'absent': continue
            if st == 'zip':
                stat['copies unreadable (zip)'] += 1
                continue
            seen_copies += 1
            if st == 'malformed':
                # Unity opens it, but cannot read its streamed image data: every texture the rows name is a defect
                stat['copies malformed'] += 1
                for tex, rs in texs.items():
                    h = {'w': 0, 'h': 0, 'fmt': 0, 'mips': 0, 'size': 0, 'data': 0, 'images': 1, 'streamed': False, 'why': hs}
                    found.append((['malformed bundle'], label, key, shipped, tex, h, rs, -1))
                    for cat, _, _, _ in rs: per_cat[cat]['malformed bundle'] += 1
                continue
            for node, size, sha in lz: lzma_ref.append((key, node, size, sha))
            if c is not None: comp[c] += 1   # the compression is counted once it is read, as the headers may still fail
            if st == 'bundle':
                stat['copies unreadable (bundle)'] += 1
                continue
            for tex, rs in texs.items():
                h = hs.get(tex)
                if h is None:
                    stat['texture missing in a copy'] += 1
                    continue
                stat['textures read'] += 1
                if h['streamed']: stat['textures streamed (.resS)'] += 1
                d = defects(h)
                if d:
                    found.append((d, label, key, shipped, tex, h, rs, c))
                    for cat, _, _, _ in rs: per_cat[cat][d[0]] += 1
        if n % 500 == 0: print(f'... {n} of {len(refs)} bundle paths', file=sys.stderr, flush=True)
    if pool:
        pool.close()
        pool.join()
    w(f'copies read {seen_copies}; block compression of the copies: ' +
      ', '.join(f"{ {0: 'none', 1: 'LZMA', 2: 'LZ4', 3: 'LZ4HC'}.get(k, k)} {v}" for k, v in sorted(comp.items())))
    w('; '.join(f'{k} {v}' for k, v in sorted(stat.items())))

    # ---- counts
    uniq = collections.OrderedDict()   # (label, texture) -> entry
    for e in found: uniq.setdefault((e[1].lower(), e[4]), e)
    by_class = collections.Counter(e[0][0] for e in uniq.values())
    any_class = collections.Counter(c for e in uniq.values() for c in e[0])
    w('# defects: textures (unique copy label + texture) by first class; (any class)')
    for c in CLASSES: w(f'{c}\t{by_class.get(c, 0)}\t({any_class.get(c, 0)})')
    w(f'all\t{len(uniq)}\t(in LZMA copies: {sum(1 for e in uniq.values() if e[7] == 1)})')
    for cl in CLASSES:
        st = [e for e in uniq.values() if e[0][0] == cl]
        if st: w(f"{cl}: image data streamed (.resS) {sum(1 for e in st if e[5]['streamed'])}, inline {sum(1 for e in st if not e[5]['streamed'])}")
    w('# rows whose thumbnail has a defect, per list category (first class of the texture)')
    for cat in sorted(per_cat):
        w(f'{cat}\t' + ', '.join(f'{k} {v}' for k, v in per_cat[cat].most_common()) + f'\t(of {shown[cat]} references)')
    w('# the defective textures (class, copy label, texture, size, format, mips, compression, image data, rows)')
    for d, label, key, shipped, tex, h, rs, c in uniq.values():
        w(f"  {','.join(d)}\t{label}\t{tex}\t{h['w']}x{h['h']}\t{FMT_NAMES.get(h['fmt'], h['fmt'])}\tmips {h['mips']}\t"
          f"{ {0: 'none', 1: 'LZMA', 2: 'LZ4', 3: 'LZ4HC'}.get(c, c)}\t{'resS' if h['streamed'] else 'inline'}\t{len(rs)} rows: " + ' '.join(f'{r[0]}/{r[1]}' for r in rs[:6]))
    with open(os.path.join(a.out, 'defects.tsv'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('# classes\tcopy label\ttexture\tsize\tformat\tmips\tcomplete size\tdata\tcache key\trows\n')
        for d, label, key, shipped, tex, h, rs, c in uniq.values():
            f.write('\t'.join([','.join(d), label, tex, f"{h['w']}x{h['h']}", str(h['fmt']), str(h['mips']), str(h['size']),
                               str(h['data']), key, ' '.join(f'{r[0]}/{r[1]}/{r[2]}' for r in rs)]) + '\n')

    if a.record_guard:
        gl = os.path.join(os.path.dirname(os.path.abspath(a.modcache)), 'texguard', 'bad_textures.tsv')
        listed = set()
        if os.path.isfile(gl):
            for line in open(gl, encoding='utf-8', errors='replace'):
                p = line.rstrip('\n').split('\t')
                if len(p) >= 3: listed.add((p[0].lstrip('﻿').lower(), p[2]))
        added = 0
        os.makedirs(os.path.dirname(gl), exist_ok=True)
        with open(gl, 'a', encoding='utf-8', newline='\n') as f:
            for d, label, key, shipped, tex, h, rs, c in uniq.values():
                # the serving copy's label, and the rows' own labels (the runtime labels a row by its own GUID unless
                # the redirect serves another copy)
                labels = [label] + sorted({f'{g}:{shipped}' for _, _, _, g in rs if g} - {label})
                for lb in labels:
                    if (lb.lower(), tex) in listed: continue
                    listed.add((lb.lower(), tex))
                    f.write('\t'.join([lb, tex, tex, f"{h['w']}x{h['h']}", FMT_NAMES.get(h['fmt'], str(h['fmt'])), str(h['mips']),
                                       f"thumbnail: {', '.join(d)} (thumb_guard_census)", key]) + '\n')
                    added += 1
        w(f'recorded in <cache>/texguard/bad_textures.tsv: {added} line(s)')
    if a.lzma_ref:
        with open(a.lzma_ref, 'w', encoding='utf-8', newline='\n') as f:
            f.write('# cache key\tnode\tsize\tsha256 (LZMA copies, decoded with Python lzma)\n')
            for k, node, size, sha in lzma_ref: f.write(f'{k}\t{node}\t{size}\t{sha}\n')
        w(f'LZMA reference: {len(lzma_ref)} nodes of {len({x[0] for x in lzma_ref})} copies')
    with open(os.path.join(a.out, 'report.txt'), 'w', encoding='utf-8', newline='\n') as f: f.write('\n'.join(lines) + '\n')
    print('\n'.join(lines))
    return 0


if __name__ == '__main__':
    sys.exit(main())
