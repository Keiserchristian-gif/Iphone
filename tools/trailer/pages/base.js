const clamp = (x, a, b) => Math.max(a, Math.min(b, x)), ease = x => { x = clamp(x, 0, 1); return x * x * (3 - 2 * x); };
const io = (t, a, b, fi = .3, fo = .3) => t < a || t > b ? 0 : Math.min(ease((t - a) / fi), ease((b - t) / fo));
const $ = id => document.getElementById(id), op = (id, v) => { $(id).style.opacity = clamp(v, 0, 1).toFixed(3); };
