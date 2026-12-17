# Research-only GMDL (.gmb) parser probe
import struct
import os
import json


def read_str(data, off):
    ln = struct.unpack_from("<I", data, off)[0]
    if ln > 512 or off + 4 + ln > len(data):
        raise ValueError(f"bad str {off} {ln}")
    return data[off + 4 : off + 4 + ln].decode("ascii", "replace"), off + 4 + ln


def parse_gmb(path):
    data = open(path, "rb").read()
    assert data[:10] == b"GMDL V1.00"
    off = 10
    ntex = struct.unpack_from("<I", data, off)[0]
    off += 4
    textures = []
    for _ in range(ntex):
        s, off = read_str(data, off)
        textures.append(s)
    nsh = struct.unpack_from("<I", data, off)[0]
    off += 4
    unk = struct.unpack_from("<i", data, off)[0]
    off += 4
    shaders = []
    tex_map = []
    for i in range(nsh):
        name, off = read_str(data, off)
        flag = data[off]
        off += 1
        blend, off = read_str(data, off)
        opaque = struct.unpack_from("<f", data, off)[0]
        off += 4
        shaders.append({"name": name, "flag": flag, "blend": blend, "opaque": opaque})
        if nsh == ntex + 1 and i < ntex:
            tex_map.append(struct.unpack_from("<i", data, off)[0])
            off += 4
        elif nsh == ntex:
            tex_map.append(i)
    nobj = struct.unpack_from("<I", data, off)[0]
    off += 4
    pad = struct.unpack_from("<i", data, off)[0]
    off += 4
    tot_v = struct.unpack_from("<I", data, off)[0]
    off += 4
    tot_f = struct.unpack_from("<I", data, off)[0]
    off += 4
    objects = []
    for _ in range(nobj):
        oname, off = read_str(data, off)
        vc = struct.unpack_from("<I", data, off)[0]
        off += 4
        fc = struct.unpack_from("<I", data, off)[0]
        off += 4
        verts = []
        for _ in range(vc):
            pos = struct.unpack_from("<3f", data, off)
            off += 12
            nrm = struct.unpack_from("<3f", data, off)
            off += 12
            col = struct.unpack_from("<4B", data, off)
            off += 4
            uv = struct.unpack_from("<2f", data, off)
            off += 8
            verts.append((pos, nrm, col, uv))
        faces = []
        for _ in range(fc):
            sh, i0, i1, i2 = struct.unpack_from("<4i", data, off)
            off += 16
            fn = struct.unpack_from("<3f", data, off)
            off += 12
            faces.append((sh, i0, i1, i2, fn))
        objects.append({"name": oname, "verts": verts, "faces": faces})
    return {
        "textures": textures,
        "shaders": shaders,
        "tex_map": tex_map,
        "unk": unk,
        "nobj": nobj,
        "pad": pad,
        "tot_v": tot_v,
        "tot_f": tot_f,
        "objects": objects,
        "remaining": len(data) - off,
        "off": off,
        "size": len(data),
    }


def summarize(path):
    r = parse_gmb(path)
    tv = sum(len(o["verts"]) for o in r["objects"])
    tf = sum(len(o["faces"]) for o in r["objects"])
    bad = 0
    for o in r["objects"]:
        n = len(o["verts"])
        for f in o["faces"]:
            if min(f[1], f[2], f[3]) < 0 or max(f[1], f[2], f[3]) >= n:
                bad += 1
    print(
        f"{os.path.basename(path)}: nobj={r['nobj']} tot={r['tot_v']}/{r['tot_f']} "
        f"got={tv}/{tf} rem={r['remaining']} bad={bad} tex_map={r['tex_map']}"
    )
    print("  objs:", [o["name"] for o in r["objects"][:12]])
    if r["objects"]:
        print("  first_pos:", r["objects"][0]["verts"][0][0])
    return r


if __name__ == "__main__":
    base = r"F:\流星蝴蝶剑\流星素材\01-美术\模型-场景物体\cmodel"
    for name in ["start001.gmb", "Chair01.gmb", "BBBox01.gmb", "bridge01.gmb"]:
        summarize(os.path.join(base, name))
    sn = r"F:\流星蝴蝶剑\流星素材\01-美术\关卡-场景网格与碰撞\sn01\sn01.gmb"
    r = summarize(sn)
    print("textures", len(r["textures"]), r["textures"][:5])
    print("shaders", len(r["shaders"]))
