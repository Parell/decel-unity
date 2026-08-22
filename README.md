# About Decel

**Defeat the enemies to win.** N-body orbital mechanics "no patched conics". Combat will be similar to Children of a dead earth but more reliant on skill and piloting. Technical but a small scope; a world, weapons, and a way to get around.

## Todo
### Planets
- GPU planets with CPU collisions
- seamless planet LOD switching
- planetary GPU atmosphere, using LUTs
- GPU base cloud layers, using image billboards
---
### Simulator
- remove keplerian functions use pure computation for AI and editor
- without downloading burst/jobs implement SIMD and parallel computation for main simulation
- display trajectories with the predictionManager use a editor tool for design of planets
- display lines with a gpu shader
- add atmospheric drag/lift, and solar radiation pressure
---
### Standardize into API
- make a common projectile spawner to spawn any body at some state
- extract gun visuals and use spawner
- use spawner for particles etc.
- improve reference frame definition for measurments
- use single or multiple shooting method for AI movement
- see is you can make vessel and mover more distinct in their functions, possibly renaming them.
---
### Destruction
- part health and deletion and spawning of destroyed variants
- structural integrity model, spin, linear, collsions
- damage types, thermal, physical, spread values
- dialouge system for vessels based on triggers, mostly just pointless monolouge
---
### Feeling
- spawn vessels that leave/flee stations/combat
- render image through main vessel and zoom in for railgun aiming and targeting
- missile interceptor vs kill missile, missile approch pattern based on scoring
- Hollow Six (aggressive, flawless maneuvering) and Saint Vector (high-G suicide burns)
- Sound blips / audio feedback
---
### General
- Design game as a sandbox, all features unlocked from the beginning but your play style is the fun
- Design around a high score system, based on time, and execution(damage, fuel, collateral damage)
- Game boss is the decel frame around sun, generally AI will deside if they want to transfer and intercept you
  - Either you rush the boss or kill your way around for maximum score

- Get codex to trigger complilation reliably