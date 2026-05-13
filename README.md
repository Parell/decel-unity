# About Decel

**Defeat the enemies to win.** N-body orbital mechanics "no patched conics". Combat will be similar to Children of a dead earth but more reliant on skill and piloting. Technical but a small scope; a world, weapons, and a way to get around.

## Todo
- If SOI has an atmosphere use size and apply sphere drag, Add atmosphere-data as a data class in body
- Add first large structure
- Make missile track targets correctly, currently missing consistently, test without celestials
- Random evasion based on incoming damage (targeting count and missile targeting count)
- Team roles (implide by effectiveRange)
- Escort command, stay at random point near frendly

---

Write Unity C# code for a simplified spacecraft structural-destruction system. Use a graph of auto-generated chunks and connections inferred from a final art mesh. Chunks need geometric proxies (mass, area, length, thickness, COM, type). Connections need seam geometry and derived strengths (tension, compression/buckling, shear, bending). Support automatic chunk classification into frame, panel, module, appendage. Simulate thrust, spin, and impact as graph loads, accumulate damage, break failed connections, recompute connected components, and convert detached groups into rigidbodies. Optimize for low authoring cost and believable failure, not exact structural mechanics.
