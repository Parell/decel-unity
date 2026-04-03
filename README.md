# About Decel

**Defeat the enemies to win.** N-body orbital mechanics "no patched conics". Combat will be similar to Children of a dead earth but more reliant on skill and piloting. Technical but a small scope; a world, weapons, and a way to get around.

# TODO

- Need a working AI, very simple for robustness!!!

- Remove extra functions in mover and put in Vessel
- Make steer to velocity more like a position PID controller
- IsPdcWeapon is useless this applies to all kinetic weapons / turreted weapons
- IsWeaponUsable should just be the disabled bool as a check
- Use this to create a spiraled path tangent = Vector3.Cross(radial, transform.forward);

- need better safety vector or need constant station-keeping

- more dynamic camera
- camera on long wait times no inputs pans around the craft like in movie hail mary
- camera pixilate on zoom in based on strength
