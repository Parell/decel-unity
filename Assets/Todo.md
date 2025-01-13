HIGH
- Fix CubeSphere triangle neighbor updating https://www.osti.gov/servlets/purl/632827
- Remove if triangle.active and triangle.visible and continue, This causes branching, instead store visable and active in seperate lists and change on the fly
- Smoothing group
- Add vertex morphing (bottom of page 6) https://www.osti.gov/servlets/purl/632827
- Have multiple subdivision on a split call so that depth is always correct
- Rework triangle creation and destruction so that there is pooling of memory
- Test moving information to the computationside with compression of data.
- Try deleting the parents of the tree maybe though precomputing? Removes realtime capabilities.

LOW
- Move PID to controls side between 0-1
- Fix guns shooting at spawned missiles / missiles spawned at zero and moved
- Fix missile explosion happening on destruction / explosion spawned at zero and moved
- Laser, explosion on hit
- AI Station keeping, pathfinding, combat
- Text typer utilities
- Quest status UI
- Docking
- Atmosphere
- Placement tools https://www.youtube.com/watch?v=Ww12q6HsmJA&t=1476s
- Shatterer destruction
- Make damaged version of ships
- Multithread Physics.BakeMesh
- Camera based heightmaps add to noise
- Rentry
- Click to zoom out to orbital view
- Gpu line drawing
- Story https://docs.google.com/document/d/18xtt89WwpkpjtPY0LMVQoaDXmvD4gSd8JeQmpYvifHE/edit?tab=t.0
