#!/usr/bin/env python3
"""Builds the shot file of the Whoop clips v3 from planner output (Kino.cs -kinoplan) and the two FPV takes.

  build_shots_whoop3.py <plan_dir> <out.txt> [--lines v3] <planId:newId> ...

plan_dir holds <job>/plan_top.txt (written by KinoPlan); a planId is a shot id from there (for example plan3_P2_rolle_r_ground1).
Each chosen block is renamed to newId and gets adaptive sub-frames (opt adapt 3, submax 96). The leaders and the FPV takes of the
chosen line version are put in front. The FPV take skips the first 0.5 s and the last 0.2 s + handle of the CSV (the path runs out).
"""
import os, re, sys

LEADERS = {
    "v3": ("p2_schaukel_v3.csv", 20.5, "p1_wasser_v3.csv", 20.0),
    "v2": ("p2_schaukel_v2.csv", 23.1, "p1_wasser_v2.csv", 22.0),
}


def leaders(ver):
    p2, d2, p1, d1 = LEADERS[ver]
    out = []
    for n, f, d in (("zz_lead_p2", p2, d2), ("zz_lead_p1", p1, d1)):
        out.append(f"shot {n}\nnote Flugbahn {f} (CSV), wird nicht selbst gerendert\ndur {d} ; ease 0 ; sub 1\nopt csv {f} 0 0 0 0\n"
                   f"key 0 0 0 0 fov 90\nkey {d} 0 0 0 fov 90\nend\n")
    return out


def fpv(newid, leader, dur, seed):
    return (f"shot {newid}\nnote FPV der Linie ({leader}), ein Take, hell, adaptive Teilbilder\n"
            f"dur {dur} ; ease 0 ; sub 8 ; shutter 0.5 ; tilt 32\nopt leader {leader}\nopt ride\nopt tofs 0.5\n"
            "opt lens -0.42 1.18\nopt grade -8 0 0.55 0.08\nopt sun 38 200 1.0 0.9 0.92 0.95\nopt envelope 0.15 0.09\n"
            f"opt seed {seed}\nopt adapt 3\nopt submax 96\nkey 0 0 0 0 fov 128\nkey {dur} 0 0 0 fov 128\nend\n")


def block(plan_dir, pid):
    job = re.sub(r"_(fixed|ground|gimbal)\d+$", "", pid)
    txt = open(os.path.join(plan_dir, job, "plan_top.txt")).read()
    m = re.search(r"^shot " + re.escape(pid) + r"\n.*?^end\n", txt, re.S | re.M)
    if not m:
        raise SystemExit("not in plan_top: " + pid)
    return m.group(0)


def main():
    a = sys.argv[1:]
    ver = "v3"
    if "--lines" in a:
        i = a.index("--lines"); ver = a[i + 1]; del a[i:i + 2]
    plan_dir, out = a[0], a[1]
    parts = leaders(ver)
    parts.append(fpv("W_p2L3_hell" if ver == "v3" else "W_p2_hell_v2x", "zz_lead_p2", round(LEADERS[ver][1] - 1.2, 2), "Wp2"))
    parts.append(fpv("W_p1L3_hell" if ver == "v3" else "W_p1_hell_v2x", "zz_lead_p1", round(LEADERS[ver][3] - 1.0, 2), "Wp1"))
    for pair in a[2:]:
        pid, nid = pair.split(":")
        b = block(plan_dir, pid).replace("shot " + pid, "shot " + nid, 1)
        b = re.sub(r"(opt envelope [^\n]*\n)", r"\1opt adapt 3\nopt submax 96\n", b, count=1)
        parts.append(b)
    open(out, "w").write("\n".join(parts))
    print("written", out, len(parts) - 4, "planned shots")


main()
