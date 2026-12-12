#!/usr/bin/env python3
"""Writes the planner job file for the Whoop clips v3 (Kino.cs -kinoplan 1, Runtime/Game/KinoPlan.cs).

  python3 gen_plan_whoop3.py > kplan.txt
  ci_kino/plan.sh plan_P2_splits,plan_P2_splits_r,...        (Mac; output film/tmp/plan/<job>/plan.txt, plan_top.txt, test jpgs)

One job per trick window (flight time of the whoop line, tofs = start, dur = length). Each P2 job has relaxed twins
(_r: occlusion up to 20 %, crowns 1 m deeper, chord 2 m; _rr: 40 %, 2.5 m, 4 m): the model for crowns (ellipsoids) is
conservative, the real check is the test picture (blue body pixels), which the planner makes for the best candidates.
The planner writes ready-made shots (plan_top.txt) with ids <job>_<kind><rank>; they are used as they are, renamed W3_*.
The windows are those of the v2 lines (p2_schaukel_v2.csv, p1_wasser_v2.csv); a different line is only a different job.
"""
JOBS = [  # id, leader, tofs, dur, relaxations
    ("P2_splits", "zz_lead_p2", 13.72, 1.79, ("", "r", "rr")),
    ("P2_rolle", "zz_lead_p2", 9.38, 1.75, ("", "r")),
    ("P2_dive", "zz_lead_p2", 18.22, 1.87, ("", "r", "rr")),
    ("P2_powerloop", "zz_lead_p2", 5.88, 3.27, ("", "r", "rr")),
    ("P2_kettenluecke", "zz_lead_p2", 19.80, 1.48, ("", "r")),
    ("P2_frontflip", "zz_lead_p2", 16.30, 1.67, ("", "r")),
    ("P1_dive", "zz_lead_p1", 17.95, 2.15, ("",)),
]
RELAX = {"": [], "r": ["planocc 0.2", "planleaf -1.0", "planchord 2.0"], "rr": ["planocc 0.4", "planleaf -2.5", "planchord 4.0"]}

HEAD = """shot zz_lead_p2
note Flugbahn p2_schaukel_v2.csv (CSV), wird nicht selbst gerendert
dur 23.1 ; ease 0 ; sub 1
opt csv p2_schaukel_v2.csv 0 0 0 0
key 0 0 0 0 fov 90
key 23.1 0 0 0 fov 90
end

shot zz_lead_p1
note Flugbahn p1_wasser_v2.csv (CSV), wird nicht selbst gerendert
dur 22.0 ; ease 0 ; sub 1
opt csv p1_wasser_v2.csv 0 0 0 0
key 0 0 0 0 fov 90
key 22.0 0 0 0 fov 90
end
"""

print(HEAD)
for name, leader, tofs, dur, rel in JOBS:
    for r in rel:
        print(f"shot plan_{name}{'_' + r if r else ''}")
        print("note Kameraplan")
        print(f"dur {dur} ; ease 0 ; sub 8 ; shutter 0.3")
        print(f"opt leader {leader}")
        print(f"opt tofs {tofs}")
        print("opt plan fixed,gimbal,ground")
        for o in RELAX[r]:
            print("opt " + o)
        print("opt drone meteor75pro 0 0 0")
        print("opt dronefly 10")
        print("opt grade -8 0 0.5 0.12")
        print("opt sun 38 200 1.0 0.9 0.92 0.95")
        print("opt envelope 0.5 0.09")
        print(f"key 0 0 0 0 look 0 0 0 fov 20")
        print(f"key {dur} 0 0 0 look 0 0 0 fov 20")
        print("end\n")
